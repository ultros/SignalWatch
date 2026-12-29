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
    private int _version, _refreshCount, _failures;
    private readonly Dictionary<(string Op, string Url), bool> _feedback = new();

    private void DeferScan()
    {
        _retryAfter = Monitoring.NextRetry(DateTimeOffset.UtcNow, ++_failures);
    }

    private void Tick()
    {
        if (!_ready || _quitting || _restoring) return;
        if (_activate.WaitOne(0)) RestoreWindow();
        var now = DateTimeOffset.UtcNow;
        if (!_verify)
        {
            if (!StoreEdition) _ = CheckUpdatesIfDueAsync(now);
            ProtectionTick(now);
            RegistrationTick(now);
            if (_config.MuteExpiry.Any(k=>k.Value<=now))
            {
                var active=_config.MuteExpiry.Where(k=>k.Value>now).ToDictionary();
                try { Persist(_config with { MuteExpiry=active, Muted=[.. _config.Muted.Where(k=>!_config.MuteExpiry.ContainsKey(k)||active.ContainsKey(k))] }); }
                catch (Exception) { Toast("Cannot save expired rules. Check storage."); }
            }
        }
        if (!_verify && !_scanning && Monitoring.Due(_config, now, _retryAfter == default ? null : _retryAfter))
            _ = ScanAsync();
        if (!_verify && !_scanning && !_sharing && !_feedReviewBusy && now>=_nextDiscoveryAttempt &&
            !ProtectionBlocked && FeedEvaluation.Due(_config,now))
            _ = RunDiscoveryAsync(automatic:true);
    }

    private async Task ScanAsync(string? only = null, IReadOnlySet<string>? added = null)
    {
        if (_scanning || _quitting || _restoring || !_ready) return;
        _scanning = true;
        var token = _shutdown.Token;
        var inserted = new HashSet<string>(StringComparer.Ordinal);
        int finished = 0, failed = 0;
        try
        {
            var fullScan = only == null && added == null;
            var sources = _store.Sources().Where(s => s.Enabled && (only == null || s.Url == only)
                && (added == null || added.Contains(s.Url))).ToArray();
            if (sources.Length == 0)
            {
                if (fullScan) _retryAfter = DateTimeOffset.MaxValue;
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
                        try
                        {
#if DEBUG
                            if (_soaking) result = SimulatedNews(source);
                            else
#endif
                            result = await Feeds.FetchAsync(source, token);
                        }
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
            try
            {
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
            }
            finally
            {
                // No worker may still hold a slot or write to SQLite when the scan ends.
                await ((Task)Task.WhenAll(pending)).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext |
                    ConfigureAwaitOptions.SuppressThrowing);
            }
            token.ThrowIfCancellationRequested();
            if (fullScan)
            {
                if (failed == sources.Length) DeferScan();
                else
                {
                    var now = DateTimeOffset.UtcNow;
                    if (_config.LastRun is not { } previous || previous.UtcDateTime.Date < now.UtcDateTime.Date)
                        await Task.Run(_store.Maintain, token);
                    Persist(_config with { LastRun = now });
                    _failures = 0;
                    _retryAfter = default;
                }
            }
            await RefreshAsync(inserted);
            var message = failed == sources.Length ? "No feeds responded. Check Sources for details."
                : $"{inserted.Count} new stories from {finished - failed} feeds" + (failed > 0 ? $" · {failed} unavailable" : "");
            Toast(message);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (only == null && added == null) DeferScan();
            Toast("Scan interrupted. " + ex.Message);
        }
        finally
        {
            _scanning = false;
            Send(new { type = "progress", active = false, finished, failed, count = inserted.Count,
                retry = _retryAfter != default && _retryAfter != DateTimeOffset.MaxValue ? _retryAfter : (DateTimeOffset?)null });
        }
    }

    // Superseded analysis is discarded. A scan still checks for alerts against the latest settings.
    private async Task RefreshAsync(HashSet<string>? inserted = null)
    {
        if (_restoring) return;
        _refreshCount++;
        try { await RefreshCoreAsync(inserted); }
        finally { if (--_refreshCount == 0) _feedback.Clear(); }
    }

    private async Task RefreshCoreAsync(HashSet<string>? inserted)
    {
        while (!_quitting)
        {
            var generation = ++_version;
            var watchTerms = _config.WatchTerms;
            var (result, sources) = await Task.Run(() =>
                (Intelligence.Analyze(_store.Stories(), watchTerms, DateTimeOffset.UtcNow), _store.Sources()));
            if (_quitting) return;
            if (generation != _version)
            {
                if (inserted == null) return;
                continue;
            }
            _report = result;
            if (inserted != null)
            {
                foreach (var ((op, url), value) in _feedback)
                    if (op == "seen" && value) inserted.Remove(url);
                var notices = Monitoring.SelectNotices(result, inserted, _store.Notices(), _config, DateTimeOffset.UtcNow).ToArray();
                foreach (var notice in notices) _store.AddNotice(notice);
                if (notices.Length > 0 && !_verify && !Snoozed)
                    Balloon(notices.Length == 1 ? notices[0].Topic : $"{notices.Length} urgent stories", notices[0].Title);
            }
            var snapshot = new
            {
                type = "snapshot", result, sources, catalog = Intelligence.Catalog,
                encrypted = _store.IsEncrypted, plus=Plus, storeEdition=StoreEdition, sharing=_sharing,
                notices = _store.Notices(), config = _config, bytes = new FileInfo(_database).Length +
                    (new FileInfo(_database + "-wal") is { Exists: true } wal ? wal.Length : 0),
                dbPath = _database
            };
            string json = await Task.Run(() => System.Text.Json.JsonSerializer.Serialize(snapshot, Json));
            if (generation == _version && !_quitting)
            {
                Post(json);
                SendFeedReview(sources);
                // Reading and favoriting do not change ranking. Replay changes made
                // during analysis so an older snapshot cannot undo the user's click.
                foreach (var ((op, url), value) in _feedback)
                    Send(new { type = "feedback", op, url, value });
                SendConfig();
            }
            return;
        }
    }
}
