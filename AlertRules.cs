namespace SignalWatch;

public static class Monitoring
{
    public static bool Due(Preferences config, DateTimeOffset now) =>
        config.Automatic && (config.LastRun is not { } last || last.AddHours(config.IntervalHours) <= now);

    public static bool IsMuted(Ranked item, IEnumerable<string> muted)
    {
        var terms = muted.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return terms.Count != 0 && (item.Topics.Any(terms.Contains) || item.Terms.Any(terms.Contains)
            || terms.Contains(item.Story.Publisher) || Intelligence.MatchesPhrase(item.Story, terms));
    }

    // A new story must independently satisfy both the urgency and personal relevance gates.
    public static IEnumerable<Notice> SelectNotices(Report report, ISet<string> inserted,
        IReadOnlyList<Notice> previous, Preferences config, DateTimeOffset now)
    {
        if (!config.Notifications) yield break;
        var recent = previous.Where(n => n.Time > now.AddHours(-config.CooldownHours))
            .Select(n => n.Topic).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = previous.Select(n => n.Url).ToHashSet(StringComparer.Ordinal);
        int remaining = 3;
        foreach (var item in report.Items.OrderByDescending(i => i.Score))
        {
            var s = item.Story;
            if (!inserted.Contains(s.Url) || seen.Contains(s.Url) || !item.Urgent ||
                item.Score < config.AlertThreshold || s.Vote < 0 || s.Seen ||
                s.Published < now.AddHours(-24) || IsMuted(item, config.Muted)) continue;
            var primary = item.Topics.FirstOrDefault() ?? item.Terms.FirstOrDefault() ?? s.Publisher;
            if (item.Topics.Any(recent.Contains) || !recent.Add(primary)) continue;
            yield return new Notice(s.Url, s.Title, primary, now, item.Score);
            if (--remaining == 0) yield break;
        }
    }
}
