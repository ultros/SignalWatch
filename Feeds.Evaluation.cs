using System.Security.Cryptography;
using System.Text;

namespace SignalWatch;

// Discovery works only with a bounded text sample. No candidate stories enter the news index.
internal static class FeedEvaluation
{
    public static bool SamePublisher(string first, string second) =>
        Feeds.SamePublisher(new Uri(first),new Uri(second));

    private static string Host(Uri uri)
    {
        var host = uri.IdnHost.ToLowerInvariant().TrimEnd('.');
        return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
    }

    // Keep meaningful query values and path casing. Ignore tracking data, fragments and a final slash.
    public static string Key(string url)
    {
        var uri = new Uri(url);
        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p =>
            {
                var k = p.Split('=', 2)[0].ToLowerInvariant();
                return !k.StartsWith("utm_", StringComparison.Ordinal) &&
                    k is not ("fbclid" or "gclid" or "mc_cid" or "mc_eid" or "msclkid");
            }).Order(StringComparer.Ordinal);
        var parameters = string.Join("&", query);
        return Host(uri) + uri.AbsolutePath.TrimEnd('/') + (parameters.Length == 0 ? "" : "?" + parameters);
    }

    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string NormalTitle(Story story) =>
        new(story.Title.Normalize(NormalizationForm.FormKC).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public static string[] Fingerprints(Story story)
    {
        var url = Digest("url:" + Key(story.Url));
        var title = NormalTitle(story);
        // Don't match short labels like "Daily news" across publishers.
        return title.Length >= 24 ? [url, Digest("headline:" + title)] : [url];
    }

    internal static FeedCandidate Evaluate(string origin, FetchResult result, IEnumerable<Source> known,
        IReadOnlyDictionary<string,string> articles, IEnumerable<FeedCandidate> queued, DateTimeOffset now,
        string? ignoreUrl = null)
    {
        var feed = result.Source;
        var sample = result.Stories.Take(20).ToArray();
        var headlines = sample.Select(s => s.Title).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
        var dated = sample.Where(s => s.Published < s.Collected.AddSeconds(-3) && s.Published <= now)
            .Select(s => (DateTimeOffset?)s.Published).ToArray();
        var latest = dated.DefaultIfEmpty().Max();
        var keys = sample.Select(Fingerprints).ToArray();
        var fingerprints = keys.SelectMany(x=>x).Distinct().ToArray();
        FeedCandidate Record(string status, string why, int score = 0) =>
            new(feed.Url, origin, feed.Name, feed.Group, score, result.Stories.Count, latest,
                status, why, headlines, now, fingerprints);

        if (feed.Error != null)
            return Record("blocked","The feed could not be retrieved or parsed safely. Recheck before adding.");
        if (sample.Length == 0) return Record("weak","No usable public headlines were returned.");
        var canonical = Key(feed.Url);
        var exact = known.FirstOrDefault(s=>Key(s.Url)==canonical);
        if (exact != null) return Record("duplicate","Already in Sources as " + exact.Name + ".");
        var pending = queued.Where(c=>c.Status=="ready" && c.Url!=ignoreUrl && c.Url!=feed.Url)
            .OrderByDescending(c=>c.Quality).ToArray();
        if (pending.Any(c=>Key(c.Url)==canonical))
            return Record("duplicate","The same feed is already waiting for review.");

        var count = sample.Length;
        var unique = sample.Select(NormalTitle).Where(s=>s.Length>=8).Distinct().Count();
        var summary = sample.Count(s=>s.Summary.Length>=50 && !s.Summary.Equals(s.Title,StringComparison.OrdinalIgnoreCase));
        var direct = sample.Count(s=>SamePublisher(s.Url,feed.Url));
        var days = latest.HasValue ? (now-latest.Value).TotalDays : double.MaxValue;
        var points = (days<=7 ? 35 : days<=14 ? 28 : days<=30 ? 22 : days<=45 ? 15 : 0)
            + (20*unique + 15*summary + 15*dated.Length + 15*direct)/count;

        var matches = new List<string>();
        var pendingIndex = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var candidate in pending)
            foreach (var key in candidate.Fingerprints) pendingIndex.TryAdd(key, candidate.Name);
        foreach (var item in keys)
        {
            foreach (var key in item)
            {
                if (!articles.TryGetValue(key,out var publisher) && !pendingIndex.TryGetValue(key,out publisher)) continue;
                matches.Add(publisher);
                break;
            }
        }
        if (matches.Count >= 2 && matches.Count*5 >= count*3)
        {
            var common = matches.GroupBy(s=>s).OrderByDescending(g=>g.Count()).First().Key;
            return Record("duplicate",$"{matches.Count} of {count} stories match existing or pending coverage. Most frequent match · {common}.",points);
        }
        if (count<3 || unique*2<count) return Record("weak","Too few distinct, descriptive headlines in the sample.",points);
        if (dated.Length*2<count) return Record("weak","Fewer than half of the stories have usable publication dates.",points);
        if (days>45) return Record("weak","No dated publication in the last 45 days.",points);
        if (direct*2<count) return Record("weak","Most article links lead away from the publisher’s website.",points);
        return Record(points>=65?"ready":"weak",
            $"{dated.Length}/{count} dated · {unique} distinct headlines · {direct} publisher links · {summary} summaries · {matches.Count} overlaps.",points);
    }

    internal static bool LikelyDead(FeedFailure failure) =>
        failure.Failures >= 3 && failure.Last - failure.Since >= TimeSpan.FromHours(24);

    internal static bool FlagDead(FeedFailure failure, bool widespreadOutage) =>
        LikelyDead(failure) && !failure.Error.Contains("Windows denied",StringComparison.OrdinalIgnoreCase) &&
        (!widespreadOutage || failure.Error.Contains("HTTP 404",StringComparison.Ordinal) ||
            failure.Error.Contains("HTTP 410",StringComparison.Ordinal));

    internal static bool Due(Preferences settings, DateTimeOffset now) =>
        settings.Automatic && settings.DiscoverFeeds && settings.LastRun != null &&
        (settings.LastDiscovery == null || now - settings.LastDiscovery >= TimeSpan.FromHours(24));

    internal static string Field(string group) => group switch
    {
        "InfoSec"=>"Cybersecurity", "Public policy"=>"Policy & trust", "Privacy"=>"Identity & privacy",
        "Infrastructure"=>"Critical infrastructure", "Research"=>"Emerging tech", _=>group
    };
}
