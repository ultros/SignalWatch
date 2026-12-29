namespace SignalWatch;

internal sealed partial class Dashboard
{
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Store _store;
    private readonly string _database;
    private Preferences _config;
    private Report _report = new([], []);
    private bool _scanning;
    private DateTimeOffset _retryAfter;
    private int _version;

    private void Tick()
    {
        if (!_ready || _quitting) return;
        if (_activate.WaitOne(0)) RestoreWindow();
        var now = DateTimeOffset.UtcNow;
        if (!_verify) _ = CheckUpdatesIfDueAsync(now);
        if (!_verify && !_scanning && now >= _retryAfter && Monitoring.Due(_config, now))
            _ = ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (_scanning || _quitting) return;
        _scanning = true;
        var token = _shutdown.Token;
        var inserted = new HashSet<string>(StringComparer.Ordinal);
        int finished = 0, failed = 0;
        try
        {
            var sources = _store.Sources().Where(s => s.Enabled).ToArray();
            if (sources.Length == 0)
            {
                _retryAfter = DateTimeOffset.UtcNow.AddMinutes(5);
                Toast("Enable a source to start collecting stories.");
                return;
            }
            void Progress() => Send(new { type = "progress", active = true, finished, total = sources.Length, count = inserted.Count });
            Progress();
            using var slots = new SemaphoreSlim(6);
            // These tasks fetch in parallel. The UI thread consumes results in completion order.
            var pending = sources.Select(async source =>
            {
                await slots.WaitAsync(token);
                try
                {
                    return await Task.Run(async () =>
                    {
                        FetchResult result;
                        try { result = await Feeds.FetchAsync(source, token); }
                        catch (Exception e) when (!token.IsCancellationRequested)
                        {
                            result = new(source with { Error = e.Message, Checked = DateTimeOffset.UtcNow }, []);
                        }
                        token.ThrowIfCancellationRequested();
                        return (result.Source.Error, fresh: _store.Ingest(result));
                    }, token);
                }
                finally { slots.Release(); }
            }).ToList();
            var previewed = _report.Items.Count != 0;
            while (pending.Count > 0)
            {
                var next = await Task.WhenAny(pending);
                pending.Remove(next);
                var (error, fresh) = await next;
                if (error != null) failed++;
                foreach (var story in fresh) inserted.Add(story.Url);
                finished++;
                Progress();
                if (!previewed && inserted.Count >= 10 && pending.Count > 0)
                {
                    previewed = true;
                    await RefreshAsync();
                }
            }
            var now = DateTimeOffset.UtcNow;
            if (_config.LastRun is not { } previous || previous.UtcDateTime.Date < now.UtcDateTime.Date)
                await Task.Run(_store.Maintain, token);
            Persist(_config with { LastRun = now });
            await RefreshAsync(inserted);
            var message = failed == sources.Length ? "No feeds responded. Check Sources for details."
                : $"{inserted.Count} new stories from {finished - failed} feeds" + (failed > 0 ? $" · {failed} unavailable" : "");
            Toast(message);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _retryAfter = DateTimeOffset.UtcNow.AddMinutes(5);
            Toast("Scan interrupted. " + ex.Message);
        }
        finally
        {
            _scanning = false;
            Send(new { type = "progress", active = false, finished, failed, count = inserted.Count });
        }
    }

    // Superseded analysis is discarded. A scan still checks for alerts against the latest settings.
    private async Task RefreshAsync(HashSet<string>? inserted = null)
    {
        while (!_quitting)
        {
            var generation = ++_version;
            var watchTerms = _config.WatchTerms;
            var result = await Task.Run(() => Intelligence.Analyze(_store.Stories(), watchTerms, DateTimeOffset.UtcNow));
            if (_quitting) return;
            if (generation != _version)
            {
                if (inserted == null) return;
                continue;
            }
            _report = result;
            if (inserted != null)
            {
                var notices = Monitoring.SelectNotices(result, inserted, _store.Notices(), _config, DateTimeOffset.UtcNow).ToArray();
                foreach (var notice in notices) _store.AddNotice(notice);
                if (notices.Length > 0 && !_verify)
                    Balloon(notices.Length == 1 ? notices[0].Topic : $"{notices.Length} urgent stories", notices[0].Title);
            }
            var snapshot = new
            {
                type = "snapshot", result, sources = _store.Sources(), catalog = Intelligence.Catalog,
                notices = _store.Notices(), config = _config, bytes = new FileInfo(_database).Length +
                    (new FileInfo(_database + "-wal") is { Exists: true } wal ? wal.Length : 0),
                dbPath = _database
            };
            string json = await Task.Run(() => System.Text.Json.JsonSerializer.Serialize(snapshot, Json));
            if (generation == _version && !_quitting)
            {
                Post(json);
                SendConfig();
            }
            return;
        }
    }
}
