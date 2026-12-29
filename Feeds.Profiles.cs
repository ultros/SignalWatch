namespace SignalWatch;

public static partial class Feeds
{
    private sealed record PublisherSnapshot(DateTimeOffset Until, string[] Links);
    private static readonly Dictionary<string, PublisherSnapshot> PublisherCache = new();

    // Inspect public navigation links, never crawl a social service or an article.
    // A failed optional lookup must not discard the feed. Cache even empty results.
    private static async Task<string[]> PublisherProfilesAsync(Source source, CancellationToken token)
    {
        var uri = new Uri(source.Url);
        var home = uri.GetLeftPart(UriPartial.Authority) + "/";
        if (uri.Host == "www.gov.uk" && uri.AbsolutePath.StartsWith("/government/organisations/", StringComparison.Ordinal)
            && uri.AbsolutePath.EndsWith(".atom", StringComparison.Ordinal)) home = uri.GetLeftPart(UriPartial.Path)[..^5];
        if (uri.Host == "www.microsoft.com") home += "en-us/security/blog/";
        lock (PublisherCache)
            if (PublisherCache.TryGetValue(home, out var known) && known.Until > DateTimeOffset.UtcNow)
                return known.Links;
        string[] profiles = [];
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var response = await GetAsync(home, null, budget.Token).ConfigureAwait(false);
            if (response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() is "text/html" or "application/xhtml+xml")
            {
                await response.Content.LoadIntoBufferAsync(2 * 1024 * 1024, budget.Token).ConfigureAwait(false);
                var html = await response.Content.ReadAsStringAsync(budget.Token).ConfigureAwait(false);
                profiles = NavigationProfiles(html, budget.Token);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Profile discovery is best effort, including timeouts.
        }
        if (token.IsCancellationRequested) return profiles;
        lock (PublisherCache)
        {
            if (PublisherCache.Count >= 256 && !PublisherCache.ContainsKey(home))
                PublisherCache.Remove(PublisherCache.MinBy(pair => pair.Value.Until).Key);
            PublisherCache[home] = new(DateTimeOffset.UtcNow.AddHours(profiles.Length > 0 ? 12 : 1), profiles);
        }
        return profiles;
    }

    internal static string[] NavigationProfiles(string html, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var page = LocalParser(token, navigationOnly: true).ParseDocument(html);
        foreach (var node in page.QuerySelectorAll(IgnoredElements)) node.Remove();
        var profiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var link in page.QuerySelectorAll(
            "footer a[href],header a[href],nav a[href],[rel~=me][href],[class*=social] a[href],[class*=menu] a[href]"))
        {
            token.ThrowIfCancellationRequested();
            AddProfile(profiles, link.GetAttribute("href"));
            if (profiles.Count == 12) break;
        }
        return profiles.ToArray();
    }

    // Only accept direct profile paths on recognized platforms. Drop post, search,
    // share and query links instead of treating them as accounts.
    internal static void AddProfile(HashSet<string> profiles, string? link)
    {
        if (string.IsNullOrWhiteSpace(link) || link.Length > 1024 || profiles.Count >= 16 || UnsafeLinkText(link)) return;
        link = link.Trim();
        if (link.StartsWith("//", StringComparison.Ordinal)) link = "https:" + link;
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0 || uri.Scheme is not ("http" or "https")) return;
        string host;
        try { host = uri.IdnHost.ToLowerInvariant(); }
        catch (UriFormatException) { return; }
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        if (host == "twitter.com") host = "x.com";
        var path = uri.AbsolutePath.Trim('/').Split('/');
        if (path.Any(p => p.Length is 0 or > 100 ||
            p.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_' or '@')))) return;
        var name = path[^1].ToLowerInvariant();
        if (name is "share" or "share.php" or "sharer" or "sharer.php" or "profile.php" or "intent" or "watch"
            or "posts" or "search" or "messages" or "explore" or "login" or "home" or "privacy" or "about"
            or "signup" or "groups" or "help" or "hashtag" or "i" or "reels" or "feed" or "jobs"
            or "topics" or "features" or "marketplace" or "pricing" or "settings" or "status" or "notifications"
            or "compose" or "orgs" or "reel" or "stories" or "terms" or "login.php" or "dialog" or "trending")
            return;
        var atName = path.Length == 1 && name.StartsWith('@') && name.Length > 1;
        var valid = host switch
        {
            "linkedin.com" => path is ["in" or "company" or "school" or "showcase", _],
            "bsky.app" => path is ["profile", _] && name.Contains('.'),
            "youtube.com" => atName || path is ["channel" or "user" or "c", _],
            "mastodon.social" or "infosec.exchange" or "threads.net" or "threads.com" or "tiktok.com" => atName,
            "x.com" => path.Length == 1 && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'),
            "instagram.com" or "facebook.com" or "github.com" => path.Length == 1 && !name.Contains('@'),
            _ => false
        };
        if (valid) profiles.Add($"https://{host}/{string.Join('/', path)}");
    }
}
