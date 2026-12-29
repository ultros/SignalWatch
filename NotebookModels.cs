using System.Text.Json;

namespace SignalWatch;

// Capture the article attribution at the time of entry. It survives feed edits and pruning.
public sealed record NotebookSource(string Url, string Title, string Publisher, DateTimeOffset Published, string Topic);
public sealed record NotebookStep(string Stage, DateOnly Date, string Note, NotebookSource Source);
public sealed record NotebookEntry(Guid Id, string Kind, string Title, NotebookSource Source, DateTimeOffset Created)
{
    public NotebookSource? Second { get; init; }
    public string Claim { get; init; } = "";
    public string Counterclaim { get; init; } = "";
    public string Term { get; init; } = "";
    public DateOnly? Due { get; init; }
    public int? Probability { get; init; }
    public NotebookStep[] Steps { get; init; } = [];
    public string Decision { get; init; } = "";
    public string Result { get; init; } = "";
    public NotebookSource? Evidence { get; init; }
    public DateTimeOffset? Reviewed { get; init; }

    public static bool ContainsUrl(NotebookEntry[] entries, string url) =>
        entries.Any(e => e.Source.Url == url || e.Second?.Url == url || e.Evidence?.Url == url ||
            e.Steps.Any(s => s.Source.Url == url));

    // Validate both newly written entries and deserialized backups before they reach the dashboard.
    public static bool Valid(NotebookEntry[]? entries, Func<string, bool> validUrl)
    {
        if (entries is not { Length: <= 250 }) return false;
        HashSet<Guid> ids = [];
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);

        static bool Text(string? text, int length, bool optional = false) =>
            text != null && text.Length <= length && (optional && text.Length == 0 || !string.IsNullOrWhiteSpace(text)) &&
            !text.Any(c => char.IsControl(c) || c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069');
        static bool Date(DateOnly? date) => date is { Year: >= 1900 and <= 2300 };
        bool Source(NotebookSource? s) => s != null && Text(s.Url, 4096) && validUrl(s.Url) &&
            Text(s.Title, 320) && Text(s.Publisher, 80) && Text(s.Topic, 120) && s.Published <= tomorrow;

        foreach (var e in entries)
        {
            if (e == null || e.Id == Guid.Empty || !ids.Add(e.Id) ||
                e.Created == default || e.Created > tomorrow || e.Reviewed > tomorrow ||
                !Text(e.Title, 320) || !Source(e.Source) || e.Steps is not { Length: <= 48 } ||
                !Text(e.Decision, 12, true) || !Text(e.Result, 500, true) ||
                e.Evidence != null && !Source(e.Evidence)) return false;
            if (e.Decision == "")
            {
                if (e.Reviewed != null || e.Evidence != null || e.Result != "") return false;
            }
            else if (e.Reviewed == null) return false;

            if (e.Kind != "claims" && (e.Second != null || e.Claim != "" || e.Counterclaim != "")) return false;
            if (e.Kind != "promises" && e.Term != "") return false;
            if (e.Kind != "predictions" && e.Probability != null) return false;
            if (e.Kind != "hardware" && e.Steps.Length != 0) return false;
            switch (e.Kind)
            {
                case "claims":
                    if (e.Due != null || !Source(e.Second) || e.Second!.Url == e.Source.Url ||
                        !Text(e.Claim, 400) || !Text(e.Counterclaim, 400) ||
                        e.Decision is not ("" or "resolved") || e.Decision == "resolved" && !Text(e.Result, 500)) return false;
                    break;
                case "promises":
                    if (!Date(e.Due) || !Text(e.Term, 120) || !e.Term.Any(char.IsLetterOrDigit) ||
                        e.Decision is not ("" or "met" or "missed" or "cancelled")) return false;
                    break;
                case "predictions":
                    if (!Date(e.Due) || e.Probability is not (>= 0 and <= 100) ||
                        e.Decision is not ("" or "yes" or "no" or "void")) return false;
                    break;
                case "hardware":
                    if (e.Due != null || e.Decision != "" || e.Steps.Length == 0 ||
                        e.Steps.Any(s => s == null || s.Stage is not ("prototype" or "review" or "available" or "field" or "support") ||
                            !Date(s.Date) || !Text(s.Note, 400) || !Source(s.Source)) || e.Source != e.Steps[0].Source) return false;
                    break;
                default: return false;
            }
        }
        return JsonSerializer.SerializeToUtf8Bytes(entries).Length <= 512 * 1024;
    }
}
