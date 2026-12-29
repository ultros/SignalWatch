using SignalWatch;
using static SignalWatch.FeedEvaluation;
using static SignalWatch.FeedDiscoveryEngine;
int passed=0;
void Check(bool ok,string name)
{
    if (!ok) throw new Exception("Failed "+name);
    passed++;
}
var now=DateTimeOffset.UtcNow;
var origin="https://example.org/";
var source=new Source("Example News",origin+"latest.xml","Hardware");
var settings=new Preferences {LastRun=now};
var failure=new FeedFailure(source.Url,3,now.AddHours(-24),now,"Unavailable");
var broken=source with { Error=failure.Error, Checked=now };
var stories=Enumerable.Range(1,10).Select(n=>new Story(origin+"news/"+n,
    "Local manufacturers release new hardware "+n,new string('a',80),source.Name,source.Url,now.AddDays(-n),now,[])).ToArray();
var proposal=source with {Url=origin+"devices.xml"};
var articles=new Dictionary<string,string>();
FeedCandidate Rate(Story[] sample, FeedCandidate[]? pending=null, Source? proposed=null) =>
    Evaluate(origin,new FetchResult(proposed??proposal,sample),[source],articles,pending??[],now);
Check(Due(settings,now),"first run");
Check(!Due(settings with {DiscoverFeeds=false},now),"disable automatic discovery");
Check(!Due(settings with {Automatic=false},now),"pause");
Check(!Due(settings with {LastDiscovery=now.AddHours(-23)},now),"daily cooldown");
Check(Due(settings with {LastDiscovery=now.AddDays(-1)},now),"next day");
Check(LikelyDead(failure),"24h threshold");
Check(!FlagDead(failure,true),"widespread connectivity failure");
Check(!FlagDead(failure with {Error="Windows denied this app network access."},false),"local policy");
Check(FlagDead(failure with {Error="Publisher returned HTTP 410."},true),"provider confirms Gone");
Check(!LikelyDead(failure with { Since=now.AddHours(-23) }),"short outage");
Check(!LikelyDead(failure with { Failures=2 }),"two failures");
Check(Key("https://www.example.org/feed/?b=2&utm_source=a&a=1#promo")==Key(origin+"feed?a=1&b=2"),"tracking URL");
Check(Key(origin+"A")!=Key(origin+"a"),"case-sensitive path");
var good=Rate(stories);
Check(good.Status=="ready" && good.Quality==100 && good.Headlines.Length==3 && good.Fingerprints.Length==20,"good news feed");
Check(Rate(stories,proposed:source).Status=="duplicate","existing address");
Check(Rate(stories,proposed:proposal with {Error="test"}).Status=="blocked","unavailable");
Check(Rate(stories[..2]).Status=="weak","short sample");
Check(Rate(stories.Select(s=>s with { Published=now }).ToArray()).Status=="weak","missing dates");
Check(Rate(stories.Select(s=>s with { Published=now.AddDays(-46) }).ToArray()).Status=="weak","expired stories");
Check(Rate(stories.Select(s=>s with { Title="Click here" }).ToArray()).Status=="weak","repetitive pages");
Check(Rate(stories.Select(s=>s with { Url="https://other.org/story" }).ToArray()).Status=="weak","off-site aggregator");
var copy=stories.Select(s=>s with {Url=s.Url+"?utm_medium=rss",Title="Other"}).ToArray();
Check(Rate(copy,[good with { Url=origin+"second.xml" }]).Status=="duplicate","pending URL overlap");
foreach(var s in stories[..6])foreach(var key in Fingerprints(s))articles[key]=s.Publisher;
var republished=stories.Select(s=>s with {Url=s.Url+"/reprint",Title=s.Title.ToUpperInvariant()+"!"}).ToArray();
Check(Rate(republished).Status=="duplicate","60 percent headline overlap");
Check(Rate(stories.Select((s,i)=>i==0?s with {Url=origin+"new",Title="An independent launch report"}:s).ToArray()).Status=="ready","below threshold");
var other=new Source("Another local site","https://example.net/news.xml","Hardware",true,Checked:now,Count:5,LatestStory:now);
var suggestions=Suggestions(broken,[broken,other],[good],now);
Check(suggestions.Length==2 && suggestions[0].Kind=="candidate" && suggestions[1].Kind=="existing","replacement and existing alternatives");
Check(Suggestions(broken,[other with {Enabled=false}],[good with{Status="weak"}],now).Length==0,"no weak suggestions");
Check(Suggestions(broken,[other with {Error="Unavailable"}],[good with{Checked=now.AddDays(-15)}],now).Length==0,"no stale suggestions");
Check(Plan([],[],0).Pages.Length==0,"all sources paused");
var first=Plan(Feeds.Defaults,[],0);
var second=Plan(Feeds.Defaults,[],first.NextCursor);
Check(first.Pages.Length==24 && !first.Pages.SequenceEqual(second.Pages),"rotating batch");
Check(Plan([broken],[failure],0).Pages[0].Url==origin,"failing site first");
var alternatives=Alternatives(broken,[broken,other]);
Check(alternatives[0].Url==origin && alternatives.Any(s=>s.Url=="https://example.net/"),"other publishers can replace a dead domain");
Check(Alternatives(broken,[broken,other with{Enabled=false}]).All(s=>s.Url!="https://example.net/"),"disabled publishers stay skipped");
Check(Publishers.All(p=>Feeds.DiscoveryUrl(p.Url)),"starter publisher address validation");
var attempts=new List<string>();
var batch=await FindAsync([new Source("Example",origin,"Hardware")],[source],
    [good with {Status="dismissed"}],new Dictionary<string,string>(),(n,t)=>{},CancellationToken.None,
    (_,_)=>Task.FromResult(new[]{source.Url,proposal.Url,"http://bad.example/feed","https://foreign.org/rss",
        origin+"feed?token=test",origin+"blog.xml",origin+"blog.xml"}),
    (src,_)=>{attempts.Add(src.Url);return Task.FromResult(new FetchResult(src,stories));});
Check(attempts.SequenceEqual([origin+"blog.xml"]) && batch.Items.Single().Status=="ready" && batch.Skipped==6,"existing, dismissed, foreign, private and repeated links never probed");
using var stop=new CancellationTokenSource();
stop.Cancel();
try { await FindAsync(first.Pages,[],[],articles,(n,t)=>{},stop.Token); throw new Exception("Cancellation ignored"); }
catch(OperationCanceledException) { passed++; }
Console.WriteLine($"{passed} feed discovery checks passed.");
if(args.Contains("--live"))
{
 var live=await FindAsync(first.Pages,Feeds.Defaults.ToArray(),[],new Dictionary<string,string>(),(n,t)=>{},CancellationToken.None);
 Console.WriteLine($"{first.Pages.Length} pages, {live.Seen} links, {live.Skipped} skipped");
 foreach(var c in live.Items) Console.WriteLine($"{c.Status} {c.Quality} {c.Name} {c.Url} {c.Reason}");
 Check(live.Items.Any(c=>c.Status=="ready"),"live reviewable feed");
}
