namespace SignalWatch;

public static class Monitoring
{
    public static bool Due(Preferences config, DateTimeOffset now, DateTimeOffset? retry = null) =>
        config.Automatic && (retry is { } next ? now >= next :
            config.LastRun is not { } last || last > now.AddMinutes(5) || now - last >= TimeSpan.FromHours(config.IntervalHours));

    public static DateTimeOffset NextRetry(DateTimeOffset now, int failures) =>
        now.AddMinutes(failures switch { 1 => 5, 2 => 15, 3 => 30, _ => 60 });

    public static bool IsMuted(Ranked item, IEnumerable<string> muted)
    {
        var terms = muted.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return terms.Count != 0 && (item.Topics.Any(terms.Contains) || item.Terms.Any(terms.Contains)
            || item.Topics.Any(t => Intelligence.FieldOf(t) is { } group && terms.Contains(group))
            || terms.Contains(item.Story.Publisher.Trim()) || Intelligence.MatchesPhrase(item.Story, terms));
    }

    // A new story must independently satisfy both the urgency and personal relevance gates.
    public static IEnumerable<Notice> SelectNotices(Report report, ISet<string> inserted,
        IReadOnlyList<Notice> previous, Preferences config, DateTimeOffset now)
    {
        if (!config.Notifications) yield break;
        var muted = config.Muted.Where(t => !config.MuteExpiry.TryGetValue(t, out var expiry) || expiry > now).ToArray();
        var cooldown = TimeSpan.FromHours(config.CooldownHours);
        var recent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var headlines = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var previousTitles = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var notice in previous)
        {
            if (notice.Time > now || now - notice.Time >= cooldown) continue;
            recent.Add(notice.Topic);
            previousTitles[notice.Url] = notice.Title;
        }
        // Notices store the title only. Recover its publisher credit from the report when possible.
        if (previousTitles.Count > 0)
        {
            foreach (var row in report.Items)
                if (previousTitles.Remove(row.Story.Url, out var title))
                    headlines.Add(Intelligence.HeadlineKey(title, row.Story.Publisher));
            foreach (string title in previousTitles.Values)
                headlines.Add(Intelligence.HeadlineKey(title, ""));
        }
        var seen = previous.Select(n => n.Url).ToHashSet(StringComparer.Ordinal);
        int remaining = 3;
        foreach (var item in report.Items.OrderByDescending(i => i.Score))
        {
            var s = item.Story;
            if (!inserted.Contains(s.Url) || seen.Contains(s.Url) || !item.Urgent ||
                item.Score < config.AlertThreshold || s.Vote < 0 || s.Seen ||
                s.Published > now || now - s.Published > TimeSpan.FromDays(1) || IsMuted(item, muted)) continue;
            var primary = item.Topics.FirstOrDefault() ?? item.Terms.FirstOrDefault() ?? s.Publisher;
            // A previously discovered phrase may move behind a catalog topic on a later scan.
            if (recent.Contains(primary) || item.Topics.Any(recent.Contains) || item.Terms.Any(recent.Contains)) continue;
            var key = Intelligence.HeadlineKey(s.Title, s.Publisher);
            if (key.Length > 0 && !headlines.Add(key)) continue;
            recent.Add(primary);
            seen.Add(s.Url);
            yield return new Notice(s.Url, s.Title, primary, now, item.Score);
            if (--remaining == 0) yield break;
        }
    }
}
