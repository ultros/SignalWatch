namespace SignalWatch;

internal sealed partial class Dashboard
{
    private const string Project = "https://github.com/ultros/SignalWatch";
    private bool _checking, _updateBalloon;
    private DateTimeOffset _updateRetryAfter;
    private string? _saveUpdateError;

    private void OpenProjectLink(string page)
    {
        // Only known project URLs are permitted. No address from the API is opened.
        string path = page switch
        {
            "update" when _config.Updates.Latest is { } version && version > ReleaseCheck.Installed =>
                "/releases/tag/v" + version,
            "releases" => "/releases",
            "license" => "/blob/main/LICENSE",
            "privacy" => "/blob/main/PRIVACY.md",
            "notices" => "/blob/main/THIRD-PARTY-NOTICES.md",
            "guide" => "#readme",
            "project" => "",
            _ => throw new ArgumentException("Unknown SignalWatch page.")
        };
        Program.Open(Project + path);
    }

    private void SendUpdateState(bool show = false)
    {
        var history = _config.Updates;
        bool available = history.Latest > ReleaseCheck.Installed;
        _updateLink.Visible = available;
        _updateLink.Text = available ? $"Update available · {history.Latest}" : "";
        Send(new
        {
            type = "updates", show, checking = _checking, available,
            installed = ReleaseCheck.Installed.ToString(),
            latest = history.Latest?.ToString(), history.Attempt, history.Success,
            error = _saveUpdateError ?? history.Error
        });
    }

    private Task CheckUpdatesIfDueAsync(DateTimeOffset now) =>
        !_checking && now >= _updateRetryAfter && ReleaseCheck.Due(_config.UpdateChecks, _config.Updates.Attempt, now)
            ? CheckUpdatesAsync(manual: false)
            : Task.CompletedTask;

    private async Task CheckUpdatesAsync(bool manual)
    {
        if (StoreEdition) { Toast("Updates are managed by Microsoft Store."); return; }
        if (_quitting || _restoring) return;
        if (_checking)
        {
            if (manual) SendUpdateState(show: true);
            return;
        }
        _checking = true;
        _saveUpdateError = null;
        SendUpdateState(show: manual);
        var token = _shutdown.Token;
        var history = _config.Updates;
        try
        {
            Version? latest = null;
            string? error = null;
            try { latest = await ReleaseCheck.LatestAsync(token); }
            catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or TimeoutException)
            {
                error = ex.Message;
            }
            if (_quitting || token.IsCancellationRequested) return;
            var now = DateTimeOffset.UtcNow;
            bool announce = !manual && _config.UpdateChecks && _config.Notifications && !Snoozed &&
                latest > ReleaseCheck.Installed && latest != history.Announced;
            var result = history with
            {
                Attempt = now, Error = error, Latest = latest ?? history.Latest,
                Success = latest == null ? history.Success : now,
                Announced = announce || (manual && latest > ReleaseCheck.Installed) ? latest : history.Announced
            };
            // Use current preferences in case a feed scan or edit finished while waiting.
            var updated = _config with { Updates = result };
            _store.SaveSettings(updated);
            _config = updated;
            if (announce && !_verify && !_sharing)
            {
                _updateBalloon = true;
                _tray.ShowBalloonTip(9000, $"SignalWatch {latest} is available",
                    "Click to review the update. Nothing has been downloaded.", ToolTipIcon.Info);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // Avoid retrying every clock tick if storage or an unexpected dependency fails.
            _updateRetryAfter = DateTimeOffset.UtcNow.AddHours(1);
            _saveUpdateError = "Could not complete the update check. " + ex.Message;
        }
        finally
        {
            _checking = false;
            if (!_quitting) SendUpdateState();
        }
    }
}
