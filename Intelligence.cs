using System.Text.RegularExpressions;

namespace SignalWatch;

public static partial class Intelligence
{
    private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);
    private const int MaxDiscoveryWords = 40;

    // Treat punctuation as a separator so "zero-day" and "zero day" match equally.
    // Keep suffixes that distinguish programming languages such as C# and C++.
    [GeneratedRegex(@"[\p{L}\p{N}]+(?:\+\+|#)?")]
    private static partial Regex WordPattern();

    private static string[] Words(string text)
    {
        var words = new List<string>();
        foreach (var match in WordPattern().EnumerateMatches(text))
            words.Add(text.Substring(match.Index, match.Length));
        return [.. words];
    }

    // Indexing on the first token keeps matching proportional to the text length
    // even with hundreds of aliases. Watch terms are always literal text.
    private sealed class PhraseIndex
    {
        private readonly Dictionary<string, List<(string[] Parts, string Label)>> _first = new(IgnoreCase);

        public void Add(string phrase, string label)
        {
            var parts = Words(phrase);
            if (parts.Length == 0) return;
            if (!_first.TryGetValue(parts[0], out var bucket)) _first[parts[0]] = bucket = [];
            bucket.Add((parts, label));
        }

        public void Find(string[] words, List<string> labels, int limit = int.MaxValue)
        {
            int length = Math.Min(limit, words.Length);
            for (int i = 0; i < length; i++)
            {
                if (!_first.TryGetValue(words[i], out var bucket)) continue;
                foreach (var (parts, label) in bucket)
                {
                    if (i + parts.Length > length) continue;
                    int j = 1;
                    while (j < parts.Length && IgnoreCase.Equals(parts[j], words[i + j])) j++;
                    if (j == parts.Length && !labels.Contains(label)) labels.Add(label);
                }
            }
        }
    }

    private sealed record Entry(Story Story, TimeSpan Age, string[] Headline, string HeadlineKey, string[] Topics,
        bool TitleMatch, string? Watch, List<string> Terms);

    // This lookup is initialized after the catalog, independent of partial class ordering.
    private static class TopicFields
    {
        internal static readonly Dictionary<string, Topic> ByTopic = Catalog.ToDictionary(t => t.Name, IgnoreCase);
    }

    internal static string? FieldOf(string topic) => TopicFields.ByTopic.GetValueOrDefault(topic)?.Group;

    internal static string HeadlineKey(string title, string publisher, string[]? words = null)
    {
        // A syndicated headline often differs only by a trailing publisher credit.
        var text = title.Trim();
        publisher = publisher.Trim();
        if (publisher.Length > 0 && text.EndsWith(publisher, StringComparison.OrdinalIgnoreCase))
        {
            var prefix = text[..^publisher.Length].TrimEnd();
            if (prefix.Length > 1 && prefix[^1] is '|' or '-' or '–' or '—')
                return string.Join(' ', Words(prefix[..^1]));
        }
        return string.Join(' ', words ?? Words(text));
    }

    internal static bool MatchesPhrase(Story story, IEnumerable<string> phrases)
    {
        var index = new PhraseIndex();
        foreach (var phrase in phrases) index.Add(phrase, phrase);
        var found = new List<string>();
        index.Find(Words(story.Title), found);
        index.Find(Words(story.Summary), found);
        return found.Count > 0;
    }

    public static Report Analyze(IReadOnlyList<Story> stories, IReadOnlyList<string> watchTerms, DateTimeOffset now)
    {
        if (stories.Count == 0) return new([], []);

        var index = new PhraseIndex();
        var watched = new HashSet<string>(IgnoreCase);
        foreach (var topic in Catalog)
            foreach (var alias in topic.Keywords)
                index.Add(alias, topic.Name);
        foreach (var term in watchTerms)
        {
            if (string.IsNullOrWhiteSpace(term) || !watched.Add(term.Trim())) continue;
            if (FieldOf(term.Trim()) == null)
                index.Add(term, term.Trim());
        }

        var entries = new List<Entry>(stories.Count);
        foreach (var story in stories)
        {
            var words = Words(story.Title);
            var matches = new List<string>();
            index.Find(words, matches);
            var titleMatch = matches.Count != 0;
            index.Find(Words(story.Summary), matches);

            // A user can watch a publisher or a whole field from its context menu.
            // Neither label is necessarily repeated in the article text.
            if (watched.Count != 0)
            {
                void IncludeWatch(string? label)
                {
                    if (label == null || !watched.TryGetValue(label, out var name) || matches.Contains(name, IgnoreCase)) return;
                    // A field and catalog topic can share a name. Keep its filter key consistent.
                    matches.Add(TopicFields.ByTopic.GetValueOrDefault(name)?.Name ?? name);
                }
                for (int i = matches.Count - 1; i >= 0; i--) IncludeWatch(FieldOf(matches[i]));
                IncludeWatch(story.Publisher.Trim());
            }

            // Keep title matches first, unless a user-selected term is present.
            string? watch = matches.Find(watched.Contains);
            if (watch != null)
            {
                matches.Remove(watch);
                matches.Insert(0, watch);
            }
            entries.Add(new(story, now - story.Published, words, HeadlineKey(story.Title, story.Publisher, words),
                [.. matches], titleMatch, watch, matches));
        }

        var trends = FindTrends(entries, watched);
        var learning = new Feedback(entries);
        var ranked = entries.Select(e => Rank(e, trends, learning))
            .OrderByDescending(r => r.Score).ThenByDescending(r => r.Story.Vote).ThenByDescending(r => r.Story.Published)
            .ThenBy(r => r.Story.Url, StringComparer.Ordinal).ToArray();
        return new(ranked, trends.Values.OrderByDescending(t => t.Score).ThenByDescending(t => t.Recent)
            .ThenBy(t => t.Name, IgnoreCase).ToArray());
    }

    // Most candidate phrases occur only once. Allocate a set only on the second distinct value.
    private struct DistinctValues
    {
        private string? _first;
        private HashSet<string>? _rest;
        public readonly int Count => _first == null ? 0 : 1 + (_rest?.Count ?? 0);
        public void Add(string value)
        {
            if (value.Length == 0) return;
            if (_first == null) _first = value;
            else if (!IgnoreCase.Equals(value, _first)) (_rest ??= new(IgnoreCase)).Add(value);
        }
    }

    private sealed class Counts(string name)
    {
        public string Name { get; } = name;
        public int Recent { get; private set; }
        public int Previous { get; private set; }
        public bool Diverse => _publishers.Count > 1 && _recentHeadlines.Count > 1;
        private DistinctValues _publishers, _recentHeadlines, _priorHeadlines;

        public void Count(Entry entry)
        {
            if (entry.Age < TimeSpan.Zero || entry.Age >= Week + Week) return;
            if (entry.Age >= Week)
            {
                Previous++;
                _priorHeadlines.Add(entry.HeadlineKey);
                return;
            }
            Recent++;
            _publishers.Add(entry.Story.Publisher.Trim());
            _recentHeadlines.Add(entry.HeadlineKey);
        }

        public Trend ToTrend()
        {
            // Display raw story counts, but require growth in distinct coverage too.
            // A few often-reposted headlines cannot manufacture a surge.
            static bool Growing(int recent, int prior) => recent >= prior + 2 && recent >= 1.5 * prior;
            int distinct = _recentHeadlines.Count, prior = _priorHeadlines.Count;
            bool emerging = Diverse && Growing(Recent, Previous) && Growing(distinct, prior);
            double growth = Math.Log2((distinct + 1d) / (prior + 1d));
            double score = 8 * Math.Log2(1 + distinct) + 5 * Math.Min(5, Math.Min(_publishers.Count, distinct))
                           + 10 * Math.Clamp(growth, -2, 3) + (emerging ? 12 : 0);
            return new(Name, Recent, Previous, _publishers.Count, Math.Clamp((int)Math.Round(score), 1, 100), emerging);
        }
    }

    private static readonly HashSet<string> StopWords = new(
        ("a an the and or with without for from under over before after along in into out of on by via " +
         "as to through near across during while within off against amid about using use uses used at " +
         "what how why where when who whose which that this these those his its their our your them " +
         "you we they it are is be have has had were was will would should could may might can must " +
         "more most much many less no not than now still just only first last next every top best big " +
         "new latest update updates breaking news report reports reported today yesterday week month " +
         "year years says say said warns warn warning reveals finds study announces launches launch " +
         "shows show open letter highlights help need know here like take get make part series video " +
         "podcast episode webinar guide roundup review read watch live blog research researchers " +
         "monday tuesday wednesday thursday friday saturday sunday january february march april june " +
         "july august september october november december").Split(' '), StringComparer.OrdinalIgnoreCase);

    private static bool IsKeyword(string word) =>
        word.Length is >= 2 and <= 32 && word.Any(char.IsLetter) && !StopWords.Contains(word);

    private static bool DistinctiveName(string word) =>
        word.Length >= 4 && IsKeyword(word) &&
        (word.Any(char.IsDigit) || (word.Skip(1).Any(char.IsUpper) && word.Any(char.IsLower)));

    private static IEnumerable<string> Candidates(string[] words, HashSet<string> names)
    {
        int run = 0;
        // Bound the possible vocabulary per headline, including malformed feeds.
        for (int i = 0; i < Math.Min(words.Length, MaxDiscoveryWords); i++)
        {
            run = IsKeyword(words[i]) ? run + 1 : 0;
            if (names.Contains(words[i])) yield return words[i];
            if (run >= 2) yield return string.Join(" ", words, i - 1, 2);
            if (run >= 3) yield return string.Join(" ", words, i - 2, 3);
        }
    }

    private static Dictionary<string, Trend> FindTrends(List<Entry> entries, HashSet<string> watched)
    {
        // A literal alias such as "data center" is already counted by its parent topic.
        var labels = new HashSet<string>(Catalog.SelectMany(t => t.Keywords)
            .Select(k => string.Join(' ', Words(k))), IgnoreCase);
        foreach (var term in watched) labels.Add(string.Join(' ', Words(term)));
        // Product names with internal capitals or digits can emerge on their own.
        // Use the same spelling-insensitive key for both weeks when counting.
        var names = entries.Where(e => e.Age >= TimeSpan.Zero && e.Age < Week)
            .SelectMany(e => e.Headline.Take(MaxDiscoveryWords)).Where(DistinctiveName)
            .ToHashSet(IgnoreCase);
        var topics = new Dictionary<string, Counts>(IgnoreCase);
        var phrases = new Dictionary<string, Counts>(IgnoreCase);
        foreach (var entry in entries)
        {
            if (entry.Age < TimeSpan.Zero || entry.Age >= Week + Week) continue;
            foreach (string topic in entry.Topics)
            {
                if (!topics.TryGetValue(topic, out var stat)) topics[topic] = stat = new(topic);
                stat.Count(entry);
            }
            foreach (var phrase in Candidates(entry.Headline, names).Distinct(IgnoreCase))
            {
                if (labels.Contains(phrase)) continue;
                if (!phrases.TryGetValue(phrase, out var stat)) phrases[phrase] = stat = new(phrase);
                stat.Count(entry);
            }
        }

        // Prefer a full phrase over its fragments when the shorter form never
        // appears independently. Counts above are per story, not per occurrence.
        var qualified = phrases.Values.Where(c => c.Diverse).ToArray();
        var skip = new HashSet<string>(IgnoreCase);
        foreach (var longer in qualified)
        {
            int start = longer.Name.IndexOf(' ');
            int end = longer.Name.LastIndexOf(' ');
            if (start < 0) continue;
            IEnumerable<string> parts = longer.Name.Split(' ');
            if (start != end) parts = parts.Append(longer.Name[..end]).Append(longer.Name[(start + 1)..]);
            foreach (var part in parts)
                if (phrases.TryGetValue(part, out var sub) && sub.Recent == longer.Recent && sub.Previous == longer.Previous)
                    skip.Add(part);
        }

        var discovered = new PhraseIndex();
        foreach (var stat in qualified)
        {
            if (skip.Contains(stat.Name)) continue;
            topics[stat.Name] = stat;
            discovered.Add(stat.Name, stat.Name);
        }
        foreach (var entry in entries)
            discovered.Find(entry.Headline, entry.Terms, MaxDiscoveryWords);

        return topics.Values.Where(c => c.Recent > 0).ToDictionary(c => c.Name, c => c.ToTrend(), IgnoreCase);
    }

    private sealed class Feedback
    {
        private readonly Dictionary<string, Votes> _publishers = new(IgnoreCase);
        private readonly Dictionary<string, Votes> _terms = new(IgnoreCase);

        private readonly record struct Votes(int Balance, int Total)
        {
            public Votes Add(int direction) => new(Balance + direction, Total + 1);
            // A neutral prior dampens a single vote. Remove the current story
            // from learned evidence because it already gets a direct adjustment.
            public double Weight(int own) => (Balance - own) / (Total - Math.Abs(own) + 2d);
        }

        public Feedback(List<Entry> entries)
        {
            foreach (var entry in entries)
            {
                var vote = Math.Sign(entry.Story.Vote);
                if (vote == 0) continue;
                var publisher = entry.Story.Publisher;
                _publishers[publisher] = _publishers.GetValueOrDefault(publisher).Add(vote);
                foreach (var term in entry.Terms)
                    _terms[term] = _terms.GetValueOrDefault(term).Add(vote);
            }
        }

        public int Adjustment(Entry entry)
        {
            int own = Math.Sign(entry.Story.Vote);
            double publisher = _publishers.GetValueOrDefault(entry.Story.Publisher).Weight(own);
            double topics = 0;
            foreach (var term in entry.Terms) topics += _terms.GetValueOrDefault(term).Weight(own);
            var learned = 4 * publisher + 18 * topics / Math.Sqrt(Math.Max(1, entry.Terms.Count));
            return Math.Clamp((int)Math.Round(learned), -16, 16);
        }
    }

    private static readonly string[] CriticalHeadlines =
    [
        "actively exploited", "active exploitation", "exploited in the wild", "emergency patch",
        "urgent security update", "emergency security patch", "emergency security update",
        "critical zero day", "critical vulnerability", "critical vulnerabilities",
        "critical security vulnerability", "critical security vulnerabilities",
        "critical security flaw", "critical security update", "emergency directive", "major data breach",
        "massive data breach", "nationwide outage", "widespread outage", "widespread blackouts",
        "declares emergency", "declares national emergency", "declares state of emergency",
        "declares an emergency", "declares a national emergency", "declares a state of emergency",
        "declares public health emergency", "declares health emergency", "public health emergency declared",
        "declares a public health emergency", "declares a health emergency",
        "emergency recall", "urgent recall", "do not drink advisory"
    ];

    private static readonly string[] Qualifiers =
    [
        "no", "not", "false", "denies", "denied", "debunked", "resolved", "restored", "ends",
        "ended", "lifts", "lifted", "declines", "avoids", "avoided", "exercise", "simulation",
        "drill", "recap", "last year", "anniversary", "lessons", "retrospective",
        "averted", "cancelled", "canceled", "wasn t", "isn t", "hasn t", "didn t", "won t", "never"
    ];

    private static readonly string[] IncidentWords =
    [
        "breach", "breached", "ransomware", "emergency", "recall", "cyberattack", "cyberattacks",
        "cyber attack", "outbreak", "zero day", "outage", "security advisory", "security alert",
        "critical flaw", "blackout", "urgent", "data leak", "stolen", "fraud", "shortage"
    ];

    private static Ranked Rank(Entry entry, Dictionary<string, Trend> trends, Feedback feedback)
    {
        var reasons = new List<string>();
        var story = entry.Story;
        var headline = " " + string.Join(' ', entry.Headline).ToLowerInvariant() + " ";
        bool Matches(string phrase) => headline.Contains(" " + phrase + " ", StringComparison.Ordinal);
        var critical = CriticalHeadlines.FirstOrDefault(Matches);
        bool current = entry.Age >= TimeSpan.Zero && entry.Age <= TimeSpan.FromHours(24);
        bool urgent = current && critical != null && !story.Title.Contains('?');
        if (urgent)
        {
            // Check negations outside the matched phrase. A "do not drink advisory"
            // is itself a warning, whereas "no do not drink advisory" is not.
            var context = headline.Replace(" " + critical + " ", " ", StringComparison.Ordinal);
            urgent = !Qualifiers.Any(word => context.Contains(" " + word + " ", StringComparison.Ordinal));
        }

        // Two-day half-life. Publication time, not import time, decides freshness.
        int score = 10 + (entry.Age < TimeSpan.Zero ? 0 : (int)Math.Round(30 * Math.Pow(0.5, entry.Age.TotalDays / 2)));
        if (urgent)
        {
            score += 40;
            reasons.Add($"Urgent headline includes “{critical}”");
        }
        else if (IncidentWords.Any(Matches))
        {
            score += 10;
            reasons.Add("Headline mentions an incident or advisory");
        }
        if (entry.Watch != null)
        {
            score += 16;
            reasons.Add($"On your watchlist · {entry.Watch}");
        }
        if (entry.Topics.Length != 0)
        {
            score += (entry.TitleMatch ? 11 : 6) + Math.Min(5, (entry.Topics.Length - 1) * 2);
            if (entry.Watch == null) reasons.Add($"Matches {entry.Topics[0]}");
        }
        if (entry.Age >= TimeSpan.Zero && entry.Age < Week)
        {
            Trend? rising = null;
            foreach (string term in entry.Terms)
                if (trends.TryGetValue(term, out var t) && t.Emerging && t.Score > (rising?.Score ?? 0)) rising = t;
            if (rising != null)
            {
                score += 5 + rising.Score / 10;
                reasons.Add($"{rising.Name} is rising across {rising.Publishers} publishers");
            }
        }
        int learned = feedback.Adjustment(entry);
        if (learned != 0)
        {
            score += learned;
            reasons.Add((learned > 0 ? "Similar to reports you rated higher" : "Similar to reports you rated lower")+
                $" · {learned:+0;-0} points");
        }
        if (story.Vote != 0)
        {
            // Apply the direct adjustment to the score the reader would see.
            // An urgent, watched article may already exceed the display ceiling.
            score = Math.Clamp(score, 0, 100) + 20 * Math.Sign(story.Vote);
            reasons.Add(story.Vote > 0 ? "You rated this higher" : "You rated this lower");
        }
        if (current) reasons.Add("Published within 24 hours");
        if (reasons.Count == 0) reasons.Add("Ranked by publication date");
        return new(story, Math.Clamp(score, 0, 100), entry.Topics, [.. entry.Terms], [.. reasons], urgent);
    }
}
