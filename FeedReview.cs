using System.Text.Json;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    private bool _feedReviewBusy;
    private DateTimeOffset _nextDiscoveryAttempt;
    private CancellationTokenSource? _automaticReview;
    private int _reviewProgress, _reviewTotal;
    private string? _reviewSummary;

    private void SendFeedReview(IReadOnlyList<Source>? sources = null)
    {
        if (_quitting || _restoring || !_ready) return;
        sources ??= _store.Sources();
        var now=DateTimeOffset.UtcNow;
        var candidates=_store.Candidates();
        var sourceIndex=sources.Where(s=>s.Enabled && s.Error!=null).ToDictionary(s=>s.Url);
        var active=sources.Count(s=>s.Enabled);
        var outage=active>=3 && 4*sourceIndex.Count>=3*active;
        var failures=_store.FeedFailures().Where(f=>sourceIndex.ContainsKey(f.Url))
            .OrderByDescending(f=>FeedEvaluation.FlagDead(f,outage)).ThenByDescending(f=>f.Failures)
            .Select(f=>new { f.Url, f.Failures, f.Since, f.Last, f.Error, dead=FeedEvaluation.FlagDead(f,outage),
                suggestions=FeedDiscoveryEngine.Suggestions(sourceIndex[f.Url],sources,candidates,now) });
        Send(new { type="feedReview", enabled=_config.DiscoverFeeds, busy=_feedReviewBusy,
            lastRun=_config.LastDiscovery, processed=_reviewProgress, total=_reviewTotal,
            summary=outage && !_feedReviewBusy ? "Several publishers are unreachable. Check your connection before replacing feeds." : _reviewSummary, failures,
            candidates=candidates.OrderByDescending(c=>c.Quality).ThenByDescending(c=>c.Checked)
                .Select(c=>new {c.Url,c.Origin,c.Name,c.Group,c.Quality,c.Entries,c.Latest,
                    c.Status,c.Reason,c.Headlines,c.Checked}) });
    }

    private async Task FeedReviewCommandAsync(JsonElement data,string action)
    {
        string Address(string field)
        {
            var url=data.GetProperty(field).GetString()?.Trim();
            if (!Feeds.ValidUrl(url)) throw new ArgumentException("Enter a public HTTPS address.");
            return url!;
        }
        if (action=="automatic")
        {
            var enable=data.GetProperty("enabled").GetBoolean();
            Persist(_config with {DiscoverFeeds=enable});
            if (enable) _nextDiscoveryAttempt=default;
            SendFeedReview();
            return;
        }
        if (_feedReviewBusy) { Toast("Wait for the current feed check to finish.");return; }
        if (action=="run") { await RunDiscoveryAsync(); return; }
        var url=Address("url");
        if (action=="page")
        {
            if (!Feeds.DiscoveryUrl(url))
                throw new ArgumentException("Use a public HTTPS publisher page without tracking or account details.");
            var page=new Uri(url);
            var label=page.IdnHost.Length<=80?page.IdnHost:page.IdnHost[^80..];
            await RunDiscoveryAsync(target:new Source(label,page.AbsoluteUri,"Custom"));
            return;
        }
        if (action=="find")
        {
            var source=_store.Sources().FirstOrDefault(s=>s.Url==url && s.Enabled);
            if (source==null) { Toast("This source is no longer active.");return; }
            await RunDiscoveryAsync(target:source,alternatives:true);
            return;
        }
        if (action is "dismiss" or "undo")
        {
            _store.DismissCandidate(url,action=="dismiss");
            _reviewSummary=action=="dismiss"?"Dismissed. This feed will stay out of the inbox.":"Restored to Filtered. Recheck to review its current content.";
            SendFeedReview();
            return;
        }
        if (action is not ("recheck" or "approve")) return;
        var current=_store.Candidates().SingleOrDefault(c=>c.Url==url && c.Status!="dismissed");
        if (current==null || (action=="approve" && current.Status!="ready"))
        { Toast("That candidate changed. Review the latest results."); SendFeedReview();return; }
        var replace=data.TryGetProperty("replaceUrl",out _)?Address("replaceUrl"):null;
        await CheckCandidateAsync(current,action=="approve",replace);
    }

    private async Task RunDiscoveryAsync(bool automatic=false,Source? target=null,bool alternatives=false)
    {
        if (_feedReviewBusy || _quitting || _restoring) return;
        _feedReviewBusy=true;
        _reviewProgress=_reviewTotal=0;
        _nextDiscoveryAttempt=DateTimeOffset.UtcNow.AddHours(1);
        using var operation=CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        if (automatic) _automaticReview=operation;
        var token=operation.Token;
        try
        {
            _reviewSummary="Checking the publisher pages and their advertised feeds…";
            var sources=_store.Sources().ToArray();
            var plan=target==null ? FeedDiscoveryEngine.Plan(sources,_store.FeedFailures(),_config.DiscoveryCursor)
                : new DiscoveryPlan(alternatives ? FeedDiscoveryEngine.Alternatives(target,sources) : [target],_config.DiscoveryCursor);
            _reviewTotal=plan.Pages.Length;
            SendFeedReview(sources);
            if (_reviewTotal==0) { _reviewSummary="Enable a source or enter a publisher page to discover feeds.";return; }
            var saved=_store.Candidates();
            var progress=new Progress<(int done,int total)>(value=>
            {
                if (!_feedReviewBusy || token.IsCancellationRequested || _quitting || value.done<=_reviewProgress) return;
                _reviewProgress=value.done; _reviewTotal=value.total;
                Send(new { type="feedReview", busy=true, processed=value.done, total=value.total });
            });
            var batch=await Task.Run(()=>FeedDiscoveryEngine.FindAsync(plan.Pages,sources,saved,_store.FeedFingerprints(),
                (n,total)=>((IProgress<(int,int)>)progress).Report((n,total)),token),token);
            token.ThrowIfCancellationRequested();
            _store.RecordCandidates(batch.Items);
            if (target==null)
                Persist(_config with {LastDiscovery=DateTimeOffset.UtcNow,DiscoveryCursor=plan.NextCursor});
            var ready=batch.Items.Count(c=>c.Status=="ready");
            _reviewSummary=batch.Seen==0 ? "No eligible feed links found. A page may be unavailable or have no public feed."
                : $"{plan.Pages.Length} pages checked · {ready} ready · {batch.Items.Length-ready} filtered · {batch.Skipped} known or skipped";
            if (ready>0 && !_sharing && !_verify) Toast(ready==1?"One feed is ready for review.":$"{ready} feeds are ready for review.");
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested)
        { _reviewSummary="Automatic discovery paused."; }
        catch(Exception e) when(e is not OutOfMemoryException && !_verify)
        { _reviewSummary="Discovery could not finish. Check network access and local storage, then try again."; }
        finally
        {
            _feedReviewBusy=false;
            _automaticReview=null;
            if (!_quitting) SendFeedReview();
        }
    }

    private async Task CheckCandidateAsync(FeedCandidate candidate,bool approve,string? replaceUrl)
    {
        if (!Feeds.DiscoveryUrl(candidate.Url) || !FeedEvaluation.SamePublisher(candidate.Origin,candidate.Url))
            throw new InvalidDataException("Invalid publisher or feed address.");
        var token=_shutdown.Token;
        _feedReviewBusy=true;
        _reviewTotal=1;_reviewProgress=0;
        _reviewSummary="Checking the latest feed and comparing it with your library…";
        try
        {
            SendFeedReview();
            var source=new Source(candidate.Name,candidate.Url,candidate.Group);
            var result=await Feeds.ProbeAsync(source,token);
            token.ThrowIfCancellationRequested();
            if (result.Source.Url!=candidate.Url)
                result=new FetchResult(source with {Error="Address changed."},[]);
            var current=_store.Candidates();
            var known=_store.Sources();
            var fresh=await Task.Run(()=>FeedEvaluation.Evaluate(candidate.Origin,result,known,_store.FeedFingerprints(),
                current,DateTimeOffset.UtcNow,candidate.Url),token);
            token.ThrowIfCancellationRequested();
            if (approve && fresh.Status=="ready" && fresh.Name==candidate.Name)
            {
                if (replaceUrl!=null)
                {
                    var old=known.SingleOrDefault(s=>s.Url==replaceUrl && s.Enabled && s.Error!=null);
                    if (old==null || !FeedDiscoveryEngine.Suggestions(old,known,current,DateTimeOffset.UtcNow)
                        .Any(s=>s.Kind=="candidate" && s.Url==candidate.Url))
                    { _reviewSummary="Replacement cancelled. Check the original feed’s current status.";return; }
                }
                if (_store.ApproveCandidate(fresh,replaceUrl))
                {
                    if (_retryAfter==DateTimeOffset.MaxValue) _retryAfter=default;
                    _reviewSummary=replaceUrl==null ? "Approved and added to Sources." :
                        "Replacement approved. The previous feed is paused and its stories are retained.";
                    await RefreshAsync();
                    if (!_scanning) await ScanAsync(fresh.Url);
                    else _reviewSummary+=" New feed queued for the next scan.";
                    return;
                }
                _reviewSummary="The library changed during review. No replacement was applied.";
                return;
            }
            _store.RecordCandidates([fresh]);
            _reviewSummary=approve ? "Approval stopped. The publisher name or feed checks changed. Review the new result." :
                fresh.Status=="ready"?"Recheck complete. This feed is now in the inbox.":"Recheck complete. See Filtered for the result.";
        }
        catch (OperationCanceledException) when(token.IsCancellationRequested) { }
        finally
        {
            _feedReviewBusy=false;_reviewProgress=1;
            if (!_quitting) SendFeedReview();
        }
    }
}
