using SignalWatch;
using System.Diagnostics;

var now = new DateTimeOffset(2026, 3, 10, 15, 0, 0, TimeSpan.Zero);
var sequence = 0;
var checks = 0;
void Check(bool result, string message)
{
    if (!result) throw new InvalidOperationException(message);
    checks++;
}
Story News(string title, string source = "A", int hours = 1, string summary = "") =>
    new($"https://example.test/{++sequence}", title, summary, source, "https://example.test/feed",
        now.AddHours(-hours), now, []);
Report Analyze(params Story[] news) => Intelligence.Analyze(news, [], now);
var catalog = Intelligence.Catalog;
Check(catalog.Count >= 100, "too few topics");
Check(catalog.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == catalog.Count, "duplicate topics");
Check(catalog.Select(t => t.Group).Distinct().Count() == 11, "missing groups");
Check(catalog.Count(t => t.Group == "Hardware") == 15, "missing hardware fields");
var wearable = Analyze(News("A startup claims to sell a mask that blocks AI facial recognition")).Items.Single();
Check(wearable.Topics.Contains("Privacy wearables") && wearable.Topics.Contains("Biometrics"), "privacy wearable coverage");
Check(Analyze(News("Smart glasses and fingerprint sensors")).Items.Single().Topics.Contains("Spatial displays"), "display hardware");
Check(Analyze(News("Supplier wins a contract to manufacture processors")).Items.Single().Topics.Contains("Contracts & procurement"), "contract coverage");
Check(Analyze(News("UK defence contracts announced")).Items.Single().Topics.Contains("Contracts & procurement"), "UK contracts");
Check(Analyze(News("Startup introduces fingerprint sensors")).Items.Single().Topics.Contains("Biometric devices"), "biometric hardware");
var shorthand = Analyze(News("Info-sec and biosec policy conference")).Items.Single();
Check(shorthand.Topics.Contains("Biosecurity policy") && shorthand.Topics.Contains("Information security"), "security shorthand");
Check(Analyze().Items.Count == 0, "empty DB");
var sample = News("Quantum-computing meets AI and biosecurity", summary: "C# cloud security");
var enriched = Intelligence.Analyze([sample], ["c#", "quantum computing", "AI", "c#", "   "], now).Items.Single();
Check(enriched.Topics.Contains("Biosecurity policy"), "public health classification");
Check(enriched.Topics.Contains("Artificial intelligence"), "abbreviation");
Check(enriched.Topics.Contains("Quantum computing"), "hyphen");
Check(enriched.Topics.Count(t => t == "c#") == 1, "literal summary watch term");
Check(enriched.Topics.Contains("AI"), "short watch term");
Check(enriched.Topics.Distinct(StringComparer.OrdinalIgnoreCase).Count() == enriched.Topics.Length, "labels duplicated");
Check(enriched.Score > Analyze(sample).Items.Single().Score, "watchlist boost");
Check(!Analyze(News("Spain unveils training")).Items.Single().Topics.Contains("Artificial intelligence"), "substring match");
Check(!Intelligence.Analyze([News("AI")], ["a.i."], now).Items.Single().Topics.Contains("a.i."), "literal user phrase");
var dispatch = News("Community meeting minutes", "The Wire");
var sourceWatch = Intelligence.Analyze([dispatch], ["the wire"], now).Items.Single();
Check(sourceWatch.Topics.Contains("the wire") && sourceWatch.Score > Analyze(dispatch).Items.Single().Score,
    "publisher watch independent of headline");
var fieldNews = News("Plans for endpoint protection");
var fieldWatch = Intelligence.Analyze([fieldNews], ["cybersecurity"], now).Items.Single();
Check(fieldWatch.Topics.First() == "cybersecurity" && fieldWatch.Score > Analyze(fieldNews).Items.Single().Score,
    "field watch covers child topics");
Check(Monitoring.IsMuted(Analyze(fieldNews).Items.Single(), [" Cybersecurity "]), "mute parent field");
Check(!Monitoring.IsMuted(Analyze(dispatch).Items.Single(), ["Cybersecurity"]), "mute leaves unrelated content");
var sharedName = Intelligence.Analyze([News("Trade policy"), News("Economic resilience", "B")], ["economic security"], now);
Check(sharedName.Items.All(r => r.Terms.Contains("Economic security")), "same name for field and topic");

var trended = Analyze(
    News("Cobalt Lantern today", "A", 0),
    News("COBALT-LANTERN and cobalt lantern", "B"),
    News("New Cobalt Lantern shows results", "C", 167),
    News("Cobalt lantern announces pilot", "B", 168),
    News("Cobalt Lantern project", "C", 336),
    News("Cobalt Lantern next month", "D", -1));
var example = trended.Trends.Single(t => string.Equals(t.Name, "Cobalt Lantern", StringComparison.OrdinalIgnoreCase));
Check(example is { Recent: 3, Previous: 1, Publishers: 3, Emerging: true }, "period boundaries / one mention per story");
Check(trended.Items.All(i => i.Terms.Contains(example.Name)), "consistent filter keys");
Check(!trended.Items.Any(i => i.Urgent), "emerging does not imply urgent");
Check(!Analyze(News("Cobalt Lantern launch"), News("New Cobalt lantern")).Trends.Any(t => t.Emerging), "one publisher");
Check(!Analyze(News("New Cobalt Lantern"), News("New Cobalt Lantern", "B")).Trends.Any(t => t.Emerging), "syndication");
Check(!Analyze(News("New Cobalt Lantern"), News("NEW COBALT-LANTERN!", "B")).Trends.Any(t => t.Emerging), "syndication punctuation");
var phrase = Analyze(News("Silver Arbor Project launches"), News("New Silver Arbor Project", "B"));
Check(phrase.Trends.Single().Name == "Silver Arbor Project", "prune embedded fragments");
var cool = Analyze(News("Silver Arbor launch"), News("Silver Arbor review", "B"),
    News("Silver Arbor", "C", 200), News("Silver Arbor", "D", 240));
Check(!cool.Trends.Single().Emerging, "flat trend");
var syndicated = Analyze(News("Data privacy panel", "A"), News("Data privacy panel", "B"),
    News("Data privacy panel", "C"), News("Data privacy verdict", "D"),
    News("Data privacy panel", "A", 200), News("Data privacy verdict", "B", 210));
Check(syndicated.Trends.Single(t => t.Name == "Data privacy") is
    { Recent: 4, Previous: 2, Publishers: 4, Emerging: false }, "syndicated copies preserve counts without manufacturing growth");
var credits = Analyze(News("Cloud security announcement | Wire A", "Wire A"),
    News("Cloud security announcement — Wire B", "Wire B"));
Check(!credits.Trends.Any(t => t.Emerging), "publisher credits do not distinguish republished stories");
var product = Analyze(News("MeshRelay launches"), News("New MeshRelay", "B"));
Check(product.Trends.Single() is { Name: "MeshRelay", Recent: 2, Emerging: true }, "single branded term discovery");
Check(product.Items.All(i => i.Terms.Contains("MeshRelay")), "single term remains filterable");
var previousProduct = Analyze(News("MeshRelay launches"), News("New MeshRelay", "B"),
    News("First meshrelay", "C", 210));
Check(previousProduct.Trends.Single() is { Previous: 1, Emerging: false }, "brand history counts alternate casing");
Check(Analyze(News("MeshRelay Beacon launches"), News("New MeshRelay Beacon", "B"))
    .Trends.Single().Name == "MeshRelay Beacon", "suppress redundant one-word brand");

var urgent = News("Vendor releases emergency patch for critical vulnerability");
var urgentRanked = Analyze(urgent).Items.Single();
Check(urgentRanked is { Urgent: true, Score: >= 70 }, "immediate alert");
Check(!Analyze(urgent with { Published = now.AddHours(-25) }).Items.Single().Urgent, "stale alert");
Check(!Analyze(urgent with { Published = now.AddMinutes(1) }).Items.Single().Urgent, "future alert");
Check(!Analyze(News("No emergency patch needed")).Items.Single().Urgent, "negation");
Check(!Analyze(News("Emergency patch needed?")).Items.Single().Urgent, "question");
Check(!Analyze(News("Company news", summary: "Emergency patch")).Items.Single().Urgent, "mention outside headline");
Check(Analyze(News("State declares a public health emergency")).Items.Single().Urgent, "public health");
Check(Analyze(News("County issues do-not-drink advisory")).Items.Single().Urgent, "imperative");
Check(!Analyze(News("No do-not-drink advisory issued")).Items.Single().Urgent, "imperative negation");
Check(!Analyze(News("Company hasn’t issued an emergency patch")).Items.Single().Urgent, "contracted negation");
Check(!Analyze(News("Nationwide outage averted")).Items.Single().Urgent, "averted incident");
Check(Analyze(News("Vendor issues emergency security patch")).Items.Single().Urgent, "urgent security patch");

var a = News("Privacy law under review");
var b = News("Policy vote on data privacy", "B");
var c = News("AI safety discussion", "C");
var normal = Analyze(a, b, c);
var promoted = Analyze(a with { Vote = 1 }, b, c);
var demoted = Analyze(a with { Vote = -1 }, b, c);
int Score(Report report, Story story) => report.Items.Single(r => r.Story.Url == story.Url).Score;
Check(Score(promoted, a) > Score(normal, a), "direct vote");
Check(Score(promoted, b) > Score(normal, b), "cross-source learning");
Check(Score(demoted, b) < Score(normal, b), "negative vote");
Check(Score(promoted, c) == Score(demoted, c), "unrelated votes");
Check(Score(Analyze(a, b, c), b) == Score(normal, b), "cleared votes");
var localNews = News("School budget meeting", "The Wire");
Check(Score(Analyze(dispatch with { Vote = 1 }, localNews), localNews) >
    Score(Analyze(dispatch with { Vote = -1 }, localNews), localNews), "publisher learning across unrelated headlines");
var hotStory = News("Emergency patch for critical vulnerability after nationwide outage and major data breach");
var followup = News("Critical vulnerability prompts new service bulletin", "B");
Report Watched(int rating) => Intelligence.Analyze([hotStory with { Vote = rating }, followup],
    ["critical vulnerability"], now);
Check(Score(Watched(0), hotStory) == 100 && Score(Watched(-1), hotStory) == 80, "demote a saturated score");

var defaults = new Preferences();
Check(defaults.IntervalHours == 1 && Monitoring.Due(defaults,now), "first run");
foreach (int hours in new[]{1, 12, 24, 168})
{
    var schedule = defaults with { LastRun = now, IntervalHours = hours };
    Check(!Monitoring.Due(schedule, now.AddHours(hours).AddSeconds(-1)), "early timer");
    Check(Monitoring.Due(schedule,now.AddHours(hours)), "due timer");
    Check(!Monitoring.Due(schedule with { Automatic = false }, now.AddHours(hours)), "pause timer");
}
var weekly = defaults with { LastRun = now, IntervalHours = 168 };
foreach (var (attempt, minutes) in new[] { (1,5), (2,15), (3,30), (4,60), (50,60) })
{
    var retry = Monitoring.NextRetry(now, attempt);
    Check(retry == now.AddMinutes(minutes), "progressive retry with hourly cap");
    Check(!Monitoring.Due(weekly, retry.AddSeconds(-1), retry) && Monitoring.Due(weekly, retry, retry),
        "retry before next weekly scan");
    Check(!Monitoring.Due(weekly with { Automatic = false }, retry, retry), "pause includes retries");
}
Check(Monitoring.Due(weekly with { LastRun = now.AddDays(1) }, now), "clock recovery");
var priority = Analyze(News("National rail confirms nationwide outage after data breach","Newsdesk"));
var top = priority.Items.Single();
var fresh = new HashSet<string> { top.Story.Url };
Notice[] Notices(Preferences p, params Notice[] old) =>
    Monitoring.SelectNotices(priority, fresh, old, p, now).ToArray();
var first = Notices(defaults).Single();
Check(Notices(defaults with { Notifications = false }).Length == 0, "mute all");
Check(Notices(defaults with { Muted = ["National rail"] }).Length == 0, "phrase mute");
Check(Notices(defaults with { Muted = ["National rail"], MuteExpiry=new(){["National rail"]=now.AddMinutes(1)} }).Length == 0, "timed mute active");
Check(Notices(defaults with { Muted = ["National rail"], MuteExpiry=new(){["National rail"]=now} }).Length == 1, "timed mute expires");
Check(Notices(defaults with { Muted = [first.Topic] }).Length == 0, "topic mute");
Check(Notices(defaults with { Muted = ["newsdesk"] }).Length == 0, "publisher mute");
Check(Notices(defaults with { Muted = ["AI"] }).Length == 1, "short term inside rail");
Check(Notices(defaults, first).Length == 0, "duplicate");
Check(Notices(defaults, first with { Url = "other" }).Length == 0, "cooldown");
Check(Notices(defaults, first with { Url = "other", Time=now.AddHours(-13) }).Length == 1, "cooldown expires");
fresh.Clear();
Check(Notices(defaults).Length == 0, "existing article");
Notice[] Batch(Ranked[] rows, params Notice[] old) => Monitoring.SelectNotices(
    new Report(rows, []), rows.Select(r => r.Story.Url).ToHashSet(), old, defaults, now).ToArray();
var next = top with { Story = News("Another important announcement"), Topics = ["Other"], Terms = ["Other", "MeshRelay"] };
Check(Batch([next], first with { Topic = "meshrelay" }).Length == 0, "cooldown follows a secondary discovered term");
Check(Batch([next], first with { Topic = "meshrelay", Time = now.AddHours(-12) }).Length == 1,
    "cooldown expires exactly at its boundary");
Check(Batch([top with { Story = top.Story with { Published = now.AddMinutes(1) } }]).Length == 0, "future alert guard");
Check(Batch([top with { Story = top.Story with { Vote = -1 } }]).Length == 0, "suppress demoted story");
Check(Batch([top with { Story = top.Story with { Seen = true } }]).Length == 0, "suppress read story");
Check(Batch([next, top with { Story = next.Story with { Title = "A new title" } }]).Length == 1, "same URL in a batch");
var wireA = top with { Story = News("Emergency patch issued — Wire A", "Wire A") };
var wireB = next with { Story = News("Emergency patch issued | Wire B", "Wire B") };
Check(Batch([wireA, wireB]).Length == 1, "one notice per syndicated headline");
Check(Batch([wireA, wireB], Batch([wireA]).Single()).Length == 0, "syndication cooldown across scans");
var batch = Enumerable.Range(0, 6).Select(i => top with { Story = News($"Headline {i}"), Score = 71 + i,
    Topics = [$"Topic {i}"], Terms = [$"Topic {i}"] }).ToArray();
Check(Batch(batch).Select(n => n.Score).SequenceEqual([76, 75, 74]), "cap alerts at three highest scores");
var stress = Enumerable.Range(0, 5000).Select(i => News(
    $"New {catalog[i % catalog.Count].Name} plan for enterprise {i} now open",
    $"Source {i % 21}", i % 720, string.Concat(Enumerable.Repeat("A report about project priorities and operating objectives in cloud security. ", 8)))).ToArray();
var timer = Stopwatch.StartNew();
var bulk = Analyze(stress);
timer.Stop();
Check(bulk.Items.Count == stress.Length && bulk.Items.All(r => r.Score is >= 0 and <= 100), "score bounds");
Check(bulk.Trends.All(t => bulk.Items.Count(i => i.Terms.Contains(t.Name) && now - i.Story.Published < TimeSpan.FromDays(7)) == t.Recent),
    "trend matches visible stories");
Console.WriteLine($"{checks} analysis checks passed. {catalog.Count} topics, {stress.Length} stories in {timer.ElapsedMilliseconds} ms.");
