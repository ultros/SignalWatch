using Microsoft.Data.Sqlite;
using SignalWatch;

internal static class FeedReviewChecks
{
    internal static FeedCandidate Candidate(DateTimeOffset now) => new("https://example.org/new.rss",
        "https://example.org/", "Research desk", "Research", 87, 12, now.AddDays(-1),
        "ready", "Recent coverage", ["A headline"], now, [new string('A', 64)]);

    internal static void Run(string folder, Action<bool, string> check)
    {
        var path = Path.Combine(folder, "feed-review.sqlite");
        var now = DateTimeOffset.UtcNow;
        var old = new Source("Existing source", "https://example.org/news.xml", "Research");
        var store = new Store(path, [old], encryptNew: true);
        var item = Candidate(now);
        var errors = new[]
        {
            item with { Name=new string('A',81) }, item with { Group=new string('A',51) },
            item with { Reason=new string('x',241) }, item with { Headlines=[new string('x',321)] },
            item with { Url="javascript:alert(1)" }, item with { Origin="https://localhost/" },
            item with { Origin="https://different.org/" }, item with { Url="https://example.org/rss?token=secret" },
            item with { Quality=-1 }, item with { Status="approved" },
            item with { Fingerprints=[new string('b',64)] },
            item with { Fingerprints=Enumerable.Repeat(new string('B',64),41).ToArray() }
        };
        foreach (var invalid in errors)
        {
            try { store.RecordCandidates([item,invalid]); throw new Exception("Invalid candidate accepted."); }
            catch (ArgumentException) { }
        }
        check(store.Candidates().Length==0, "unsafe or oversized review metadata rejects the whole batch");
        store.RecordCandidates([item]);
        var later = item with { Checked=now.AddMinutes(1) };
        store.DismissCandidate(item.Url,true);
        store.RecordCandidates([later, later with { Url="https://www.example.org/new.rss/" }]);
        store = new Store(path, []);
        check(store.IsEncrypted && store.Candidates() is [{ Status:"dismissed" }] && !store.ApproveCandidate(later),
            "dismissal survives restart, late checks and normalized aliases");
        store.DismissCandidate(item.Url,false);
        check(store.Candidates() is [{ Status:"weak" }] && !store.ApproveCandidate(later), "undo requires a new check");
        store.RecordCandidates([later, item with { Status="blocked" }]);
        check(store.Candidates() is [{ Status:"ready" }] && !store.ApproveCandidate(item) &&
            !store.ApproveCandidate(later with { Origin="https://example.org/other" }) &&
            !store.ApproveCandidate(later with { Status="duplicate" }) && !store.ApproveCandidate(later,old.Url),
            "new checks can qualify, stale or changed approvals and healthy replacements fail");

        var article = new Story("https://example.org/story","A distinctive headline from a research publisher",
            "text",old.Name,old.Url,now.AddDays(-4),now.AddDays(-4),[]);
        store.Ingest(new(old,[article]));
        var keys = store.FeedFingerprints();
        check(keys.Count==2 && FeedEvaluation.Fingerprints(article).All(k=>keys[k]==old.Name),
            "recent story fingerprints link URLs and normalized headlines to publishers");
        var fail = old with { Error="Offline", Checked=now.AddDays(-2) };
        var latest = fail with { Checked=now, Error="Retry\n"+new string('x',300) };
        store.Ingest(new(fail,[]));
        store.Ingest(new(fail with { Checked=now.AddDays(-1) },[]));
        store.Ingest(new(latest,[]));
        store.Ingest(new(latest,[]));
        store.Ingest(new(old with { Checked=now.AddHours(-5) },[]));
        var health = store.FeedFailures().Single();
        check(health is { Failures:3, Error.Length:240 } && !health.Error.Contains('\n') && health.Last==now &&
            health.Since==fail.Checked && FeedEvaluation.LikelyDead(health),
            "failure count ignores duplicate and stale attempts and bounds diagnostic text");
        var success = old with { Checked=now.AddMinutes(1) };
        try
        {
            store.Ingest(new(success,[article with { Url=article.Url+"2", Vote=3 }]));
            throw new Exception("Expected failed story insertion.");
        }
        catch (SqliteException e) when (e.SqliteErrorCode==19) { }
        check(store.FeedFailures().Single()==health && store.Sources().Single().Error==health.Error,
            "failure streak and latest status roll back with an invalid story batch");
        store.Ingest(new(success,[]));
        check(store.FeedFailures().Length==0 && !store.ApproveCandidate(later,old.Url) &&
            store.Candidates().Length==1, "empty successful scan resets failures and prevents stale replacement");
        store.Ingest(new(fail with { Checked=now.AddMinutes(2) },[]));
        store.SaveSource(old with { Enabled=false });
        check(store.FeedFailures().Length==0 && !store.ApproveCandidate(later,old.Url),
            "disabled feed cannot be replaced or listed as failing");
        store.SaveSource(old);
        check(store.FeedFailures().Single().Failures==1 && store.ApproveCandidate(later,old.Url) &&
            store.Sources().Single(s=>s.Url==old.Url) is { Enabled:false,Error:"Offline" } &&
            store.Sources().Single(s=>s.Url==item.Url) is { Enabled:true,Checked:null } &&
            store.Candidates().Length==0 && !store.ApproveCandidate(later),
            "approval adds one source and atomically disables the failing source");
        store.RemoveSource(old.Url);
        store.SaveSource(old);
        check(store.FeedFailures().Length==0, "removing a feed discards its failure history");
        var manual = item with { Url="https://example.org/manual" };
        store.RecordCandidates([manual]);
        var alias = new Source("My publisher","https://www.example.org/manual/","My category",Enabled:false);
        store.AddMissingSources([alias]);
        store.RecordCandidates([manual,item]);
        check(store.Candidates().Length==0 && !store.ApproveCandidate(manual) && store.Sources().Contains(alias),
            "manually added sources win over pending versions including aliases");
        var race = item with { Url="https://example.org/race" };
        store.RecordCandidates([race]);
        var winners=0;
        Parallel.For(0,4,_ => { if (store.ApproveCandidate(race)) Interlocked.Increment(ref winners); });
        check(winners==1 && store.Sources().Count(s=>s.Url==race.Url)==1,
            "only one competing approval succeeds");
        var changed = item with { Url="https://example.org/alternate", Status="blocked" };
        var recovered = later with { Url="https://www.example.org/alternate/" };
        store.RecordCandidates([changed,recovered,changed with { Status="duplicate", Checked=later.Checked }]);
        check(store.Candidates().Single().Url==recovered.Url && store.ApproveCandidate(recovered),
            "a new verified address can qualify a filtered alias without displacing a ready one");
        var queue = Enumerable.Range(1,1_408).Select(i=>item with
        {
            Url="https://example.org/rss"+i, Status=i<=1004?"dismissed":"weak", Latest=null
        }).ToArray();
        store.RecordCandidates(queue);
        var bounded = store.Candidates();
        check(bounded.Length==1400 && bounded.Count(c=>c.Status=="dismissed")==1000 &&
            bounded.Any(c=>c.Url==queue[^1].Url) && bounded.All(c=>c.Url!=queue[0].Url),
            "newest 400 pending reviews and 1,000 dismissals retained independently");

        var full = new Store(Path.Combine(folder,"full-review.sqlite"),
            Enumerable.Range(1,2000).Select(i=>old with { Url="https://example.org/source"+i }).ToArray());
        var first = full.Sources()[0];
        full.Ingest(new(first with { Error="Unavailable", Checked=now }, []));
        full.RecordCandidates([item]);
        check(!full.ApproveCandidate(item,first.Url) && full.Sources().Count(s=>s.Enabled)==2000 &&
            full.Candidates().Length==1, "a full library cannot disable an existing feed to bypass the source limit");
        var examples = Enumerable.Range(1,5001).Select(i=>new Story("https://example.org/article"+i,
            "Title "+i,"Text",first.Name,first.Url,now.AddSeconds(-i),now,[],Saved:i==5001)).ToArray();
        full.Ingest(new(first with { Checked=now.AddMinutes(1) },examples));
        var recent=full.FeedFingerprints();
        check(recent.Count==5000 && recent.ContainsKey(FeedEvaluation.Fingerprints(examples[0])[0]) &&
            !recent.ContainsKey(FeedEvaluation.Fingerprints(examples[^1])[0]),
            "review fingerprints stop at the newest 5,000 articles even when older favorites exist");
    }
}
