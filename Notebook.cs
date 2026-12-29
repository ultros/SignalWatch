using System.Globalization;
using System.Text.Json;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    private void ChangeNotebook(JsonElement data)
    {
        int token = data.GetProperty("token").GetInt32();
        try
        {
            var entries = NotebookCommands.Apply(_config.Notebook, _report.Items, data, DateTimeOffset.Now, Feeds.ValidUrl);
            Persist(_config with { Notebook = entries });
            Send(new { type = "notebookDone", token });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
            or KeyNotFoundException or FormatException or System.Data.Common.DbException)
        {
            var error = ex is ArgumentException ? ex.Message : "Unable to save this notebook change. Check the fields and try again.";
            Send(new { type = "notebookDone", token, error });
        }
    }
}

internal static class NotebookCommands
{
    public static NotebookEntry[] Apply(NotebookEntry[] entries, IReadOnlyList<Ranked> stories,
        JsonElement data, DateTimeOffset now, Func<string, bool> validUrl)
    {
        if (data.GetRawText().Length > 65536) throw new ArgumentException("Notebook request exceeds the input limit.");
        string Read(string key, int limit, bool optional = false)
        {
            var text = data.GetProperty(key).GetString()?.Trim() ?? "";
            if ((!optional && text.Length == 0) || text.Length > limit || text.Any(char.IsControl))
                throw new ArgumentException($"Check the {key} field (up to {limit} characters).");
            return text;
        }
        DateOnly ReadDate(string key) =>
            DateOnly.TryParseExact(Read(key, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) &&
            date.Year is >= 1900 and <= 2300 ? date : throw new ArgumentException("Choose a valid calendar date.");

        // The dashboard requests a URL from the index. Only the native host supplies source metadata.
        NotebookSource Source(string key, NotebookSource? retained = null)
        {
            var url = Read(key, 4096);
            if (retained?.Url == url) return retained;
            var item = stories.FirstOrDefault(i => i.Story.Url == url)
                ?? throw new ArgumentException("This source is no longer indexed. Select another story.");
            var s = item.Story;
            static string Clean(string text) => new(text.Where(c =>
                !char.IsControl(c) && !(c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069')).ToArray());
            var topic = item.Topics.FirstOrDefault() ?? item.Terms.FirstOrDefault() ?? "Other";
            return new(url, Clean(s.Title), Clean(s.Publisher), s.Published, Clean(topic));
        }
        NotebookStep Step(NotebookSource? retained) =>
            new(Read("stage", 12), ReadDate("date"), Read("note", 400), Source("source", retained));

        var action = Read("action", 12);
        var list = entries.ToList();
        int index = -1;
        if (action != "create")
        {
            var id = data.GetProperty("id").GetGuid();
            index = list.FindIndex(e => e.Id == id);
            if (index < 0) throw new ArgumentException("The entry is no longer available.");
        }
        if (action is "create" or "edit")
        {
            var previous = index < 0 ? null : list[index];
            if (previous is { Decision: not "" } || previous?.Kind == "predictions")
                throw new ArgumentException("This entry is locked. Reopen a review or void the prediction.");
            string kind = previous?.Kind ?? Read("kind", 12);
            string title = Read("title", 320);
            var entry = previous != null ? previous with { Title = title } :
                new NotebookEntry(Guid.NewGuid(), kind, title, Source("source"), now);
            entry = kind switch
            {
                "claims" => entry with
                {
                    Claim = Read("claim", 400), Counterclaim = Read("counterclaim", 400), Second = Source("second", previous?.Second)
                },
                "promises" => entry with { Term = Read("term", 120), Due = ReadDate("due") },
                "predictions" => entry with { Due = ReadDate("due"), Probability = data.GetProperty("probability").GetInt32() },
                "hardware" when previous == null => entry with { Steps = [Step(entry.Source)] },
                "hardware" => entry,
                _ => throw new ArgumentException("Unknown notebook type.")
            };
            if (kind == "claims" && entry.Source.Url == entry.Second?.Url)
                throw new ArgumentException("Choose two different articles to compare.");
            if (kind == "predictions" && entry.Due < DateOnly.FromDateTime(now.DateTime))
                throw new ArgumentException("Choose a check-in date of today or later.");
            if (previous == null)
            {
                if (entries.Length >= 250) throw new ArgumentException("Remove an entry to make room. The notebook holds up to 250 entries.");
                list.Insert(0, entry);
            }
            else list[index] = entry;
        }
        else
        {
            var item = list[index];
            switch (action)
            {
                case "remove":
                    list.RemoveAt(index);
                    break;
                case "review" when item.Kind != "hardware" && item.Decision == "":
                    list[index] = item with
                    {
                        Decision = Read("decision", 12), Result = Read("result", 500, item.Kind != "claims"),
                        Reviewed = now, Evidence = Read("evidence", 4096, true) == "" ? null : Source("evidence")
                    };
                    break;
                case "reopen" when item.Decision != "":
                    list[index] = item with { Decision = "", Result = "", Reviewed = null, Evidence = null };
                    break;
                case "step" or "dropStep" when item.Kind == "hardware":
                    var steps = item.Steps.ToList();
                    int at = data.GetProperty("at").GetInt32();
                    if (at < -1 || at >= steps.Count) throw new ArgumentException("This milestone is no longer available.");
                    if (action == "dropStep")
                    {
                        if (at < 0 || steps.Count == 1) throw new ArgumentException("A product needs at least one milestone.");
                        steps.RemoveAt(at);
                    }
                    else if (at < 0)
                    {
                        if (steps.Count >= 48) throw new ArgumentException("A timeline holds up to 48 milestones.");
                        steps.Add(Step(null));
                    }
                    else steps[at] = Step(steps[at].Source);
                    list[index] = item with { Steps = [.. steps], Source = steps[0].Source };
                    break;
                default: throw new ArgumentException("That action is unavailable for this entry.");
            }
        }
        var result = list.ToArray();
        if (!NotebookEntry.Valid(result, validUrl))
            throw new ArgumentException("Check the entry and its source. Remove older entries if the notebook exceeds 512 KiB.");
        return result;
    }
}
