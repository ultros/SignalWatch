namespace SignalWatch;

internal sealed partial class Dashboard
{
    private DateTimeOffset _nextProtectionCheck;
    private string? _protectionError;
    private bool _protectionWorking;
    private bool ProtectionBlocked => _scanning || _checking || _refreshCount > 0 || _previewing > 0 ||
        _historyBusy || _feedReviewBusy || _backingUp || _restoring || _quitting;

    private void SendProtection()
    {
        if (_quitting) return;
        RecoveryStatus? info = null;
        try { info = _store.Recovery(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _protectionError = "The local recovery folder is unavailable. Check disk space and permissions.";
        }
        Send(new { type = "protection", encrypted = _store.IsEncrypted, info,
            working = _protectionWorking, error = _protectionError });
    }

    private void ProtectionTick(DateTimeOffset now)
    {
        if (_verify || ProtectionBlocked || now < _nextProtectionCheck) return;
        _nextProtectionCheck = now.AddMinutes(15);
        try
        {
            var status = _store.Recovery();
            if (status.Enabled && (status.Last is null || status.Last > now.AddMinutes(5) || now - status.Last >= TimeSpan.FromDays(1)))
                _ = ProtectionAsync("scheduled");
            else SendProtection();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { SendProtection(); }
    }

    private async Task ProtectionAsync(string action)
    {
        if (_quitting || _restoring) return;
        if (action == "restore") { await RestoreAsync(local: true); return; }
        if (action == "status") { SendProtection(); return; }
        if (action is not ("encrypt" or "portable" or "enable" or "disable" or "scheduled" or "run"))
            throw new ArgumentException("Unknown backup action.");
        if (_backingUp) { Toast("A backup is already running."); return; }
        if (action is "enable" or "disable")
        {
            _store.SetDailyRecovery(action == "enable");
            _nextProtectionCheck = default;
            _protectionError = null;
            SendProtection();
            return;
        }

        string? output = null, password = null;
        var activate = action == "encrypt";
        if (activate || action == "portable")
        {
            if (activate && _store.IsEncrypted) return;
            using var dialog = new SaveFileDialog
            {
                FileName = $"SignalWatch-{DateTime.Now:yyyy-MM-dd-HHmm}.swb", Filter = "Password backup|*.swb",
                Title = activate ? "Save a recovery backup before encryption" : "Save a password backup"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            output = dialog.FileName;
            password = RequestPassword(confirm: true, activate);
            if (password == null) return;
        }
        // Re-check after the dialog's nested message loop.
        if (_quitting || _restoring || _backingUp) return;
        if (activate && ProtectionBlocked)
        {
            Toast("Wait for scans and updates to finish, then try again.");
            return;
        }
        _protectionWorking = _backingUp = true;
        _protectionError = null;
        SendProtection();
        if (activate)
        {
            _restoring = true;
            Enabled = false;
            UseWaitCursor = true;
        }
        try
        {
            if (activate) await Task.Run(() => _store.EnableEncryption(output!, password!));
            else if (output != null) await Task.Run(() => _store.BackupPortable(output, password!));
            else await Task.Run(_store.CreateRecovery);
            if (!_quitting)
            {
                if (activate) Toast("Database encrypted. The password backup passed a restore test.");
                else if (action != "scheduled") Toast("Backup saved and restored successfully in an isolated test.");
            }
        }
        catch (Exception ex)
        {
            if (_quitting) return;
            _protectionError = ex is IOException or ArgumentException or InvalidDataException ?
                ex.Message : "The backup could not be verified. Check disk space, database health and folder permissions.";
            if (action == "scheduled") _nextProtectionCheck = DateTimeOffset.UtcNow.AddHours(1);
            Toast("Backup needs attention. Open Settings for details.");
        }
        finally
        {
            password = null;
            _backingUp = _protectionWorking = false;
            if (activate)
            {
                _restoring = false;
                Enabled = true;
                UseWaitCursor = false;
            }
            SendProtection();
        }
    }

    // Passwords never cross the WebView boundary or enter settings, logs or command lines.
    private string? RequestPassword(bool confirm, bool activate = false)
    {
        using var dialog = new Form
        {
            Text = activate ? "Protect SignalWatch" : confirm ? "Password backup" : "Unlock SignalWatch backup",
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            AutoScaleMode = AutoScaleMode.Dpi, Font = new Font("Segoe UI", 10), ShowInTaskbar = false,
            MaximizeBox = false, MinimizeBox = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.FromArgb(9, 27, 34), ForeColor = Color.WhiteSmoke
        };
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(20) };
        dialog.Controls.Add(layout);
        void Explain(string text) => layout.Controls.Add(new Label
        {
            Text = text, MaximumSize = new Size(430, 0), AutoSize = true, UseMnemonic = false,
            Margin = new Padding(3, 4, 3, 8)
        });
        if (activate)
            Explain("Your database will be encrypted for this Windows account after a successful recovery test. Keep the password backup on a separate drive. Earlier backups and exports remain unchanged.");
        Explain(confirm ? "Use 12–256 characters. Keep your passphrase safe. There is no reset or recovery service." :
            "Enter the passphrase that was used to save this file.");
        TextBox Field(string label)
        {
            Explain(label);
            var box = new TextBox { UseSystemPasswordChar = true, MaxLength = 256, Width = 430, AccessibleName = label };
            layout.Controls.Add(box);
            return box;
        }
        var first = Field("Passphrase");
        var second = confirm ? Field("Repeat passphrase") : null;
        var actions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
        var ok = new Button { Text = activate ? "Back up and encrypt" : confirm ? "Save and verify" : "Unlock",
            AutoSize = true, BackColor = Color.Turquoise, ForeColor = Color.Black, FlatStyle = FlatStyle.Flat, Enabled = false };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel,
            AutoSize = true, BackColor = Color.DarkSlateGray, FlatStyle = FlatStyle.Flat };
        actions.Controls.AddRange([ok, cancel]);
        layout.Controls.Add(actions);
        void ValidateFields(object? sender, EventArgs args)
        {
            ok.Enabled = first.TextLength >= 12 && !string.IsNullOrWhiteSpace(first.Text) &&
                (second == null || second.Text == first.Text);
        }
        first.TextChanged += ValidateFields;
        if (second != null) second.TextChanged += ValidateFields;
        ok.Click += (_, _) => dialog.DialogResult = DialogResult.OK;
        dialog.CancelButton = cancel;
        dialog.AcceptButton = ok;
        dialog.Shown += (_, _) => first.Focus();
        var result = dialog.ShowDialog(this) == DialogResult.OK ? first.Text : null;
        first.Clear();
        second?.Clear();
        return result;
    }
}
