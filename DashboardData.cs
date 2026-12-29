using System.Text.Json;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    private bool _restoring, _backingUp;

    // Apply only the preference the user changed, independently of background scans.
    private static Preferences ApplyPreferences(Preferences current, JsonElement patch)
    {
        var next = current;
        foreach (var property in patch.EnumerateObject())
        {
            var v = property.Value;
            next = property.Name switch
            {
                "intervalHours" when v.GetInt32() is 1 or 12 or 24 or 168 => next with { IntervalHours = v.GetInt32() },
                "alertThreshold" when v.GetInt32() is 50 or 60 or 70 or 80 or 90 or 100 => next with { AlertThreshold = v.GetInt32() },
                "cooldownHours" when v.GetInt32() is 1 or 6 or 12 or 24 or 168 => next with { CooldownHours = v.GetInt32() },
                "automatic" => next with { Automatic = v.GetBoolean() },
                "scalePercent" when v.GetInt32() is 100 or 115 or 130 or 150 => next with { ScalePercent=v.GetInt32() },
                "reduceMotion" => next with { ReduceMotion=v.GetBoolean() },
                "updateChecks" => next with { UpdateChecks = v.GetBoolean() },
                "notifications" => next with { Notifications = v.GetBoolean() },
                "topmost" => next with { Topmost = v.GetBoolean() },
                "closeToTray" => next with { CloseToTray = v.GetBoolean() },
                "fullScreen" => next with { FullScreen = v.GetBoolean(), HasDisplayPreference = true },
                "startMinimized" => next with { StartMinimized = v.GetBoolean() },
                "autoStart" when !StoreEdition => next with { AutoStart = v.GetBoolean() },
                _ => throw new ArgumentException("Unsupported preference or value.")
            };
        }
        return next;
    }

    private static string[][] ExportRows(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Array || data.GetArrayLength() is 0 or > 100001)
            throw new ArgumentException("Choose a smaller set of rows.");
        int columns = data[0].GetArrayLength();
        if (columns is < 1 or > 24) throw new ArgumentException("Invalid table width.");
        foreach (var row in data.EnumerateArray())
            if (row.GetArrayLength() != columns) throw new ArgumentException("Invalid table row.");
        var rows = data.Deserialize<string[][]>()!;
        if (rows.Any(row => row.Any(cell => cell == null || cell.Length > 1048576 || cell.Contains('\0'))))
            throw new ArgumentException("Invalid table cell.");
        return rows;
    }

    private async Task RestoreAsync(bool local = false)
    {
        if (_restoring || _quitting) return;
        using var dialog = new OpenFileDialog
        {
            Title = "Restore your SignalWatch backup",
            Filter = "SignalWatch backups|*.swb;*.swr;*.gz|Password backup|*.swb|Windows recovery|*.swr|Legacy gzip|*.gz",
            InitialDirectory = local ? _store.RecoveryFolder : "", CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var protectedBackup = Store.NeedsPassword(dialog.FileName);
        var password = protectedBackup ? RequestPassword(confirm: false) : null;
        if (protectedBackup && password == null) return;
        if (MessageBox.Show(this,
            "Restore only a backup you trust. It can change the feeds contacted by this app.\n\n" +
            "This replaces your stories, workspace, rules and preferences. Your current database will be backed up first. " +
            "Your Windows startup setting will stay the same. SignalWatch will close after a successful restore.\n\n" +
            (_store.IsEncrypted ? "The local library will remain encrypted." : "The local library is unencrypted. Restored data will be stored on disk without encryption.") +
            "\n\nContinue?",
            "Restore SignalWatch", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (ProtectionBlocked)
        {
            Toast("A scan, backup or refresh is in progress. Restore after it finishes.");
            return;
        }
        _restoring = true;
        Enabled = false;
        UseWaitCursor = true;
        string safety;
        try { safety = await Task.Run(() => _store.RestoreBackup(dialog.FileName, password)); }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Restore failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            password = null;
            UseWaitCursor = false;
            Enabled = true;
            _restoring = false;
        }
        // No queued commands may write the old preferences to the restored database.
        _quitting = true;
        MessageBox.Show(this, $"Restore complete. Reopen SignalWatch to load your workspace.\n\nPrevious database saved to\n{safety}",
            "SignalWatch", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Quit();
    }
}
