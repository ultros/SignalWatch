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

var defaults = new Preferences();
Check(defaults.IntervalHours == 1 && Monitoring.Due(defaults,now), "first run");
foreach (int hours in new[]{1, 12, 24, 168})
{
    var schedule = defaults with { LastRun = now, IntervalHours = hours };
    Check(!Monitoring.Due(schedule, now.AddHours(hours).AddSeconds(-1)), "early timer");
    Check(Monitoring.Due(schedule,now.AddHours(hours)), "due timer");
    Check(!Monitoring.Due(schedule with { Automatic = false }, now.AddHours(hours)), "pause timer");
}
var priority = Analyze(News("National rail confirms nationwide outage after data breach","Newsdesk"));
var top = priority.Items.Single();
var fresh = new HashSet<string> { top.Story.Url };
Notice[] Notices(Preferences p, params Notice[] old) =>
    Monitoring.SelectNotices(priority, fresh, old, p, now).ToArray();
var first = Notices(defaults).Single();
Check(Notices(defaults with { Notifications = false }).Length == 0, "mute all");
Check(Notices(defaults with { Muted = ["National rail"] }).Length == 0, "phrase mute");
Check(Notices(defaults with { Muted = [first.Topic] }).Length == 0, "topic mute");
Check(Notices(defaults with { Muted = ["newsdesk"] }).Length == 0, "publisher mute");
Check(Notices(defaults with { Muted = ["AI"] }).Length == 1, "short term inside rail");
Check(Notices(defaults, first).Length == 0, "duplicate");
Check(Notices(defaults, first with { Url = "other" }).Length == 0, "cooldown");
Check(Notices(defaults, first with { Url = "other", Time=now.AddHours(-13) }).Length == 1, "cooldown expires");
fresh.Clear();
Check(Notices(defaults).Length == 0, "existing article");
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
