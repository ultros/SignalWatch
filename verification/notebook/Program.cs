using System.Text.Json;
using SignalWatch;

int count = 0;
void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    count++;
}
void Reject(Action run)
{
    try { run(); }
    catch (ArgumentException) { count++; return; }
    throw new Exception("Invalid entry accepted.");
}

var now = new DateTimeOffset(2025, 8, 13, 23, 30, 0, TimeSpan.FromHours(-5));
const string a = "https://example.test/a", b = "https://example.test/b", c = "https://example.test/c";
Ranked StoryAt(string url, string title, string publisher) =>
    new(new Story(url, title, "", publisher, "https://example.test/feed", now.AddDays(-4), now.AddDays(-1), []),
        55, ["Solar power"], [], [], false);
var stories = new[] { StoryAt(a,"Initial figures","First"), StoryAt(b,"Other figures","Second"), StoryAt(c,"Updated release","Third") };
NotebookEntry[] entries = [];
NotebookEntry[] Apply(object change) =>
    NotebookCommands.Apply(entries, stories, JsonSerializer.SerializeToElement(change), now, Feeds.ValidUrl);
void Save(object change) => entries = Apply(change);
Save(new { action = "create", kind = "claims", source = a, second = b, title = "Output", claim = "50 units", counterclaim = "40 units", publisher = "Spoof" });
var compare = entries.Single();
Check(compare.Source.Publisher == "First" && compare.Second?.Publisher == "Second", "Source attribution comes from index.");
Reject(() => Apply(new { action = "create", kind = "claims", source = a, second = a, title = "Twice", claim = "A", counterclaim = "B" }));
Reject(() => Apply(new { action = "create", kind = "claims", source = a, second = "https://example.test/missing", title = "Unlisted", claim = "A", counterclaim = "B" }));
Reject(() => Apply(new { action = "review", id = compare.Id, decision = "resolved", result = "", evidence = c }));
Save(new { action = "review", id = compare.Id, decision = "resolved", result = "Different units", evidence = c });
Check(entries[0].Reviewed == now && entries[0].Evidence?.Url == c, "Recorded review evidence.");
Check(NotebookEntry.ContainsUrl(entries, c) && NotebookEntry.ContainsUrl(entries, b), "Evidence URLs remain available.");
Save(new { action = "reopen", id = compare.Id });
Check(entries[0].Decision == "" && entries[0].Evidence == null && entries[0].Result == "", "Reopen clears old result.");
Save(new { action = "edit", id = compare.Id, title = "Units", claim = "New detail", counterclaim = "Other detail", second = c });
Check(entries[0].Title == "Units" && entries[0].Second?.Url == c, "Comparison editing.");
Save(new { action = "create", kind = "promises", title = "Ship on time", source = a, term = "battery", due = "2025-06-01" });
var promise = entries[0];
Check(promise.Due == new DateOnly(2025,6,1), "Past-due commitments can be tracked.");
Reject(() => Apply(new { action = "review", id = promise.Id, decision = "yes", result = "", evidence = "" }));
Reject(() => Apply(new { action = "edit", id = promise.Id, title = "Ship", term = "---", due = "2025-08-13" }));
Reject(() => Apply(new { action = "edit", id = promise.Id, title = "Ship", term = "battery", due = "2025-02-29" }));
Save(new { action = "review", id = promise.Id, decision = "missed", result = "", evidence = "" });
Check(entries[0].Decision == "missed", "Track a missed milestone without an article.");

object Forecast(int probability, string due = "2025-08-13") =>
    new { action = "create", kind = "predictions", source = a, title = "Will it ship?", probability, due };
Reject(() => Apply(Forecast(50, "2025-08-12")));
Reject(() => Apply(Forecast(-1)));
Reject(() => Apply(Forecast(101)));
Save(Forecast(65));
var prediction = entries[0];
Check(prediction.Probability == 65 && prediction.Source.Topic == "Solar power", "Probability and topic saved.");
Reject(() => Apply(new { action = "edit", id = prediction.Id, probability = 75, title = "Change forecast" }));
Save(new { action = "review", id = prediction.Id, decision = "yes", result = "Delivered", evidence = b });
Check(entries[0].Decision == "yes" && entries[0].Probability == 65, "Forecast stays locked after scoring.");
Reject(() => Apply(new { action = "review", id = prediction.Id, decision = "no", result = "", evidence = b }));

Save(new { action = "create", kind = "hardware", title = "Portable panel", stage = "prototype", date = "2025-08-01", source = a, note = "Shown at fair" });
var product = entries[0];
Save(new { action = "step", id = product.Id, at = -1, stage = "review", date = "2025-08-11", source = b, note = "First review" });
Check(entries[0].Steps.Length == 2 && entries[0].Steps[1].Source.Url == b, "Add product milestone.");
Save(new { action = "step", id = product.Id, at = 1, stage = "available", date = "2025-08-12", source = c, note = "In stores" });
Check(entries[0].Steps[1].Source.Url == c, "Correct product milestone.");
Reject(() => Apply(new { action = "step", id = product.Id, at = -1, stage = "nonsense", date = "2025-08-01", source = b, note = "test" }));
Save(new { action = "dropStep", id = product.Id, at = 0 });
Check(entries[0].Steps.Length == 1 && entries[0].Source.Url == c, "Product anchor remains after deletion.");
Reject(() => Apply(new { action = "dropStep", id = product.Id, at = 0 }));

var roundTrip = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(new Preferences { Notebook = entries }))!.Notebook;
Check(NotebookEntry.Valid(roundTrip, Feeds.ValidUrl) && roundTrip.Length == 4, "Round trip preferences.");
Check(!NotebookEntry.Valid([compare,compare], Feeds.ValidUrl), "Reject duplicate ID.");
Check(!NotebookEntry.Valid([compare with { Second = null }], Feeds.ValidUrl), "Reject missing second source.");
Check(!NotebookEntry.Valid([compare with { Title = "control\u202etext" }], Feeds.ValidUrl), "Reject bidi control.");
Check(!NotebookEntry.Valid([prediction with { Probability = null }], Feeds.ValidUrl), "Reject missing probability.");
Check(!NotebookEntry.Valid([prediction with { Source = prediction.Source with { Url = "file:///test" } }], Feeds.ValidUrl), "Reject non-feed URL.");
Check(!NotebookEntry.Valid([product with { Steps = [null!] }], Feeds.ValidUrl), "Reject null step.");
Check(!NotebookEntry.Valid([null!], Feeds.ValidUrl), "Reject null entry.");
var longSource = prediction.Source with { Url = "https://example.test/" + new string('x', 4000) };
var oversized = Enumerable.Range(0, 140).Select(_ => prediction with { Id = Guid.NewGuid(), Source = longSource }).ToArray();
Check(!NotebookEntry.Valid(oversized, Feeds.ValidUrl), "Notebook byte limit.");
Save(new { action = "remove", id = product.Id });
Check(entries.Length == 3 && entries.All(e => e.Id != product.Id), "Delete one entry.");
Console.WriteLine($"{count} notebook checks passed.");

// The desktop command wrapper and URL validator are tested separately in their own suites.
namespace SignalWatch
{
    internal static class Feeds
    {
        public static bool ValidUrl(string link) => link.StartsWith("https://example.test/", StringComparison.Ordinal);
    }
    internal sealed partial class Dashboard
    {
        private Preferences _config = new();
        private readonly Report _report = new([], []);
        private void Persist(Preferences value) => _config = value;
        private void Send(object result) { }
    }
}
