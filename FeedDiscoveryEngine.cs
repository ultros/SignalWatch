namespace SignalWatch;

internal record FeedSuggestion(string Url, string Name, string Reason, string Kind);
internal record DiscoveryPlan(Source[] Pages, int NextCursor);
internal record DiscoveryBatch(FeedCandidate[] Items, int Seen, int Skipped);

internal static class FeedDiscoveryEngine
{
    // A small fixed set of publisher pages brings in authors outside the current subscriptions.
    // New endpoints must still be advertised on those pages. Never follow story or profile links.
    internal static readonly Source[] Publishers =
    [
        new(".NET Blog", "https://devblogs.microsoft.com/dotnet/", "Software & cloud"),
        new("WebKit", "https://webkit.org/blog/", "Software & cloud"),
        new("MIT News", "https://news.mit.edu/", "Emerging tech"),
        new("Google Research", "https://research.google/blog/", "AI & autonomy"),
        new("Windows Blog", "https://blogs.windows.com/", "Hardware"),
        new("Mozilla Hacks", "https://hacks.mozilla.org/", "Software & cloud"),
        new("Internet Society", "https://www.internetsociety.org/blog/", "Policy & trust"),
        new("Microsoft Research", "https://www.microsoft.com/en-us/research/blog/", "Emerging tech"),
        new("Google Security Blog", "https://security.googleblog.com/", "Cybersecurity"),
        new("Stanford HAI", "https://hai.stanford.edu/news", "AI & autonomy"),
        new("Wikimedia Foundation", "https://wikimediafoundation.org/news/", "Policy & trust"),
        new("Electronic Frontier Foundation", "https://www.eff.org/deeplinks", "Identity & privacy"),
        new("Kotlin Blog", "https://blog.jetbrains.com/kotlin/", "Software & cloud"),
        new("Engineering at Meta", "https://engineering.fb.com/", "Critical infrastructure"),
        new("Apache Software Foundation", "https://news.apache.org/", "Software & cloud"),
        new("Google Cloud Blog", "https://cloud.google.com/blog/", "Software & cloud"),
        new("UK Health Security Agency Blog", "https://ukhsa.blog.gov.uk/", "Biosecurity"),
        new("Health and Care", "https://healthmedia.blog.gov.uk/", "Public health"),
        new("Federal Trade Commission", "https://www.ftc.gov/news-events/news/press-releases", "Economic security"),
        new("UK Competition and Markets Authority", "https://competitionandmarkets.blog.gov.uk/", "Economic security"),
        new("Mozilla Security Blog", "https://blog.mozilla.org/security/", "Cybersecurity"),
        new("RISC-V International", "https://riscv.org/blog/", "Hardware"),
        new("Cloud Native Computing Foundation", "https://www.cncf.io/blog/", "Critical infrastructure"),
        new("ICO Blog", "https://ico.org.uk/about-the-ico/media-centre/", "Identity & privacy")
    ];

    internal static Source LandingPage(Source feed) => new(feed.Name,
        new Uri(feed.Url).GetLeftPart(UriPartial.Authority) + "/", FeedEvaluation.Field(feed.Group));

    internal static Source[] Alternatives(Source target, IReadOnlyList<Source> sources)
    {
        var field=FeedEvaluation.Field(target.Group);
        // When the entire original domain is offline, also try related publishers.
        var related=Publishers.Where(p=>p.Group==field &&
            !sources.Any(s=>!s.Enabled && FeedEvaluation.SamePublisher(s.Url,p.Url)));
        var active=sources.Where(s=>s.Enabled && s.Error==null && field!="Custom" &&
            FeedEvaluation.Field(s.Group)==field).OrderByDescending(s=>s.LatestStory).Select(LandingPage);
        return new[] { LandingPage(target) }.Concat(related).Concat(active)
            .DistinctBy(s=>FeedEvaluation.Key(s.Url)).Take(6).ToArray();
    }

    internal static DiscoveryPlan Plan(IReadOnlyList<Source> sources, IEnumerable<FeedFailure> failures, int cursor)
    {
        var active = sources.Where(s=>s.Enabled).ToArray();
        if (active.Length==0) return new([],0);
        var pages = active.Select(LandingPage).DistinctBy(s=>s.Url).OrderBy(s=>s.Url,StringComparer.Ordinal).ToArray();
        var selected = new List<Source>();
        var prioritized = failures.OrderByDescending(FeedEvaluation.LikelyDead).ThenByDescending(f=>f.Failures)
            .Select(f=>active.FirstOrDefault(s=>s.Url==f.Url)).OfType<Source>().Select(LandingPage).DistinctBy(s=>s.Url).Take(4);
        selected.AddRange(prioritized);
        // Advance across a combined list, so small libraries also rotate through the publisher pages.
        var discoverable = Publishers.Where(p=>!sources.Any(s=>!s.Enabled && FeedEvaluation.SamePublisher(s.Url,p.Url)));
        var all = pages.Chunk(5).SelectMany((chunk,i)=>chunk.Concat(discoverable.Skip(i).Take(1)))
            .Concat(discoverable.Skip((pages.Length+4)/5)).DistinctBy(s=>s.Url).Take(2000).ToArray();
        var offset = Math.Clamp(cursor,0,2000) % all.Length;
        var consumed = 0;
        while (consumed<all.Length && selected.Count<24)
        {
            var page = all[(offset+consumed++) % all.Length];
            if (!selected.Any(p=>p.Url==page.Url)) selected.Add(page);
        }
        return new(selected.ToArray(), (offset+consumed)%all.Length);
    }

    internal static async Task<DiscoveryBatch> FindAsync(Source[] pages, Source[] sources, FeedCandidate[] saved,
        IReadOnlyDictionary<string,string> existing, Action<int,int> progress, CancellationToken token,
        Func<string,CancellationToken,Task<string[]>>? discover = null,
        Func<Source,CancellationToken,Task<FetchResult>>? probe = null)
    {
        discover ??= Feeds.DiscoverAsync;
        probe ??= Feeds.ProbeAsync;
        if (pages.Length>24) throw new ArgumentException("Choose up to 24 publisher pages.");
        var options = new ParallelOptions { MaxDegreeOfParallelism=3, CancellationToken=token };
        var known = sources.Select(s=>FeedEvaluation.Key(s.Url)).ToHashSet(StringComparer.Ordinal);
        // A dismissed, subscribed, recently checked or already queued address costs no probe.
        var seen = new HashSet<string>(known,StringComparer.Ordinal);
        foreach (var prior in saved)
            if (prior.Status=="dismissed" || DateTimeOffset.UtcNow-prior.Checked<TimeSpan.FromDays(2))
                seen.Add(FeedEvaluation.Key(prior.Url));

        int completed=0, found=0, skipped=0;
        var links = new string[pages.Length][];
        await Parallel.ForEachAsync(Enumerable.Range(0,pages.Length),options,async (i,ct) =>
        {
            var page = pages[i];
            links[i] = Feeds.DiscoveryUrl(page.Url) ? await discover(page.Url,ct) : [];
            progress(Interlocked.Increment(ref completed), pages.Length);
        });
        List<(Source Feed,string Origin)> candidates=[];
        for (var i=0;i<pages.Length;i++)
        {
            var page=pages[i];
            int accepted=0;
            foreach (var url in links[i].Take(12))
            {
                found++;
                if (!Feeds.DiscoveryUrl(url) || !FeedEvaluation.SamePublisher(page.Url,url) ||
                    !seen.Add(FeedEvaluation.Key(url)) || candidates.Count>=36 || accepted>=4)
                { skipped++; continue; }
                accepted++;
                candidates.Add((new Source(page.Name,url,page.Group),page.Url));
            }
        }

        var probes = new FetchResult[candidates.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0,candidates.Count),options,async(i,ct)=>
        {
            probes[i]=await probe(candidates[i].Feed,ct);
            progress(Interlocked.Increment(ref completed),pages.Length+candidates.Count);
        });
        var retained = saved.ToList();
        List<FeedCandidate> results=[];
        var destinations=new HashSet<string>(StringComparer.Ordinal);
        for (int i=0;i<probes.Length;i++)
        {
            token.ThrowIfCancellationRequested();
            var result=probes[i];
            var final=result.Source.Url;
            var origin=candidates[i].Origin;
            if (!Feeds.DiscoveryUrl(final) || !FeedEvaluation.SamePublisher(origin,final)) { skipped++;continue; }
            var key=FeedEvaluation.Key(final);
            if (!destinations.Add(key) || known.Contains(key) ||
                saved.Any(c=>c.Status=="dismissed" && FeedEvaluation.Key(c.Url)==key))
            { skipped++; continue; }
            var item=FeedEvaluation.Evaluate(origin,result,sources,existing,retained,DateTimeOffset.UtcNow);
            results.Add(item);
            retained.RemoveAll(c=>c.Url==item.Url);
            retained.Add(item);
        }
        return new(results.ToArray(), found, skipped);
    }

    internal static FeedSuggestion[] Suggestions(Source failed, IEnumerable<Source> known, IEnumerable<FeedCandidate> candidates,
        DateTimeOffset now)
    {
        var field=FeedEvaluation.Field(failed.Group);
        bool Related(string url,string group) => (field!="Custom" &&
            string.Equals(FeedEvaluation.Field(group),field,StringComparison.OrdinalIgnoreCase)) ||
            FeedEvaluation.SamePublisher(url,failed.Url);
        var subscriptions=known.Select(s=>s.Url).ToHashSet(StringComparer.Ordinal);
        var pending=candidates.Where(c=>c.Status=="ready" && now-c.Checked<=TimeSpan.FromDays(14)
                && c.Quality>=65 && Related(c.Url,c.Group) && !subscriptions.Contains(c.Url))
            .OrderByDescending(c=>FeedEvaluation.SamePublisher(c.Url,failed.Url)).ThenByDescending(c=>c.Quality)
            .Take(3).Select(c=>new FeedSuggestion(c.Url,c.Name,
                (FeedEvaluation.SamePublisher(c.Url,failed.Url)?"Same publisher":"Same field")+$" · {c.Quality}/100", "candidate"));
        var healthy = known.Where(s=>s.Enabled && s.Url!=failed.Url && s.Error==null && s.Count>0
                && s.Checked>=now.AddDays(-8) && s.LatestStory>=now.AddDays(-30) && Related(s.Url,s.Group))
            .OrderByDescending(s=>FeedEvaluation.SamePublisher(s.Url,failed.Url)).ThenByDescending(s=>s.LatestStory)
            .Take(2).Select(s=>new FeedSuggestion(s.Url,s.Name,
                FeedEvaluation.SamePublisher(s.Url,failed.Url)?"Active at the same publisher":"Active in the same field","existing"));
        return pending.Concat(healthy).Take(4).ToArray();
    }
}
