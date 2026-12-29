using System.Text.RegularExpressions;

namespace SignalWatch;

public static partial class Feeds
{
    // Automatic discovery has a narrower policy than manually entered subscriptions.
    // Check the original spelling before Uri normalizes a reference.
    private static bool DiscoverySpelling(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 2048 || UnsafeLinkText(value) ||
            value.Any(c => char.IsWhiteSpace(c) || c is '%' or '@' or '#') ||
            value.StartsWith("///", StringComparison.Ordinal)) return false;
        return !value.Split('?', 2)[0].Split('/').Contains("..");
    }

    internal static bool SamePublisher(Uri first, Uri next)
    {
        // Compare whole host labels, never suffixes or inferred registrable domains.
        static string Host(Uri uri)
        {
            var host = uri.IdnHost.ToLowerInvariant();
            return host.StartsWith("www.", StringComparison.Ordinal) && host.AsSpan(4).Contains('.') ? host[4..] : host;
        }
        return Host(first) == Host(next);
    }

    private static bool RestrictedSegment(string segment)
    {
        if (segment.Length > 96 || segment.StartsWith('.') ||
            segment.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_'))) return true;
        foreach (var word in segment.ToLowerInvariant().Split('.', '-', '_'))
        {
            if (word.Length > 28 || (word.Length >= 16 && word.Any(char.IsAsciiDigit)) ||
                word is "admin" or "user" or "users" or "login" or "logout" or "signin" or "signout" or
                "oauth" or "account" or "accounts" or "member" or "members" or "profile" or "personal" or
                "dashboard" or "settings" or "unsubscribe" or "payment" or "billing" or "register" or "reset" or
                "invite" or "confirm" or "draft" or "preview" or "nonce" or "key" or "jwt" or "accesskey" or
                "apikey" or "auth" or "sso" or "redirect" or "redirector" or "trackback" or
                "credential" or "credentials" or "signature" or "signed" or "secure" or "inbox" or
                "personalized" or "subscription" or "subscriptions" or "checkout" or "delete" or "remove" or
                "pingback" or "reply" or "replies" or "discussion" or "discussions" or "forum" or "forums" ||
                word.StartsWith("comment", StringComparison.Ordinal) || word.StartsWith("private", StringComparison.Ordinal) ||
                word.Contains("token", StringComparison.Ordinal) || word.Contains("password", StringComparison.Ordinal) ||
                word.Contains("secret", StringComparison.Ordinal) || word.Contains("session", StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static bool FeedQuery(string query)
    {
        if (query.Length == 0) return true;
        // Only literal public format selectors. Never replay unknown fields, IDs,
        // trackers, tokens, signing data, or nested redirect targets.
        var pair = query[1..].ToLowerInvariant().Split('=');
        return pair is ["feed" or "format" or "output" or "type" or "view", "rss" or "rss2" or "atom" or "rdf"]
            or ["type", "100"];
    }

    public static bool DiscoveryUrl(string url)
    {
        if (!ValidUrl(url) || !DiscoverySpelling(url)) return false;
        var uri = new Uri(url);
        return !uri.IdnHost.EndsWith('.') && !uri.AbsolutePath.Contains("//", StringComparison.Ordinal) &&
            !GuidSegment().IsMatch(uri.AbsolutePath) &&
            !uri.AbsolutePath.Split('/').Any(RestrictedSegment) && FeedQuery(uri.Query);
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}")]
    private static partial Regex GuidSegment();

    private static Uri? DiscoveryReference(Uri page, string? href)
    {
        if (href == null || !DiscoverySpelling(href) ||
            !Uri.TryCreate(page, href, out var target) || !DiscoveryUrl(target.AbsoluteUri) ||
            !SamePublisher(page, target)) return null;
        return target;
    }

    private static string DiscoveredName(string text, Uri feed)
    {
        var name = new string(text.Where(c => !char.IsControl(c) && c is not (>= '\u200b' and <= '\u200f' or '\ufeff')).ToArray()).Trim();
        if (DiscussionLabel().IsMatch(name)) throw new InvalidDataException("Discussion feeds are excluded.");
        if (!name.Any(char.IsLetterOrDigit)) name = feed.IdnHost;
        return Shorten(name, 80);
    }

    [GeneratedRegex(@"\b(comments?|replies|discussion|trackbacks?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DiscussionLabel();

    [GeneratedRegex(@"\b(rss2?|atom|feeds?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FeedLabel();

    private static bool ExplicitFeed(Uri uri, string label)
    {
        var path = uri.AbsolutePath.TrimEnd('/').ToLowerInvariant();
        var file = path[(path.LastIndexOf('/') + 1)..];
        // Avoid common per-post comment subscriptions, even without a label.
        if (path.Split('/').Any(p => p is "post" or "posts" or "story" or "stories" or "article" or "articles"
            || p.Length == 4 && p.All(char.IsAsciiDigit))) return false;
        if (uri.Query.Length != 0 || file is "feed" or "rss" or "atom" or "rss2" ||
            file.EndsWith(".rss", StringComparison.Ordinal) || file.EndsWith(".atom", StringComparison.Ordinal))
            return true;
        if (file.EndsWith(".xml", StringComparison.Ordinal) || file.EndsWith(".php", StringComparison.Ordinal) ||
            file.EndsWith(".aspx", StringComparison.Ordinal))
            return FeedLabel().IsMatch(file) || FeedLabel().IsMatch(label);
        return FeedLabel().IsMatch(label) && path.Split('/').Any(p => p is "rss" or "feeds" or "feed" or "atom");
    }

    internal static string[] DiscoveryLinks(string html, Uri page, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!DiscoveryUrl(page.OriginalString)) return [];
        using var doc = LocalParser(token, navigationOnly: false).ParseDocument(html);
        foreach (var node in doc.QuerySelectorAll(IgnoredElements + ",article,[aria-hidden=true]")) node.Remove();

        // A base tag cannot widen the network origin. Skip relative links entirely
        // when the effective base is ambiguous or not permitted.
        var declaredBase = doc.QuerySelector("base[href]")?.GetAttribute("href");
        var origin = declaredBase == null ? page : DiscoveryReference(page, declaredBase);
        var links = new List<string>();
        foreach (var selector in new[] { "link[href]", "a[href]" })
        {
            foreach (var element in doc.QuerySelectorAll(selector).Take(512))
            {
                token.ThrowIfCancellationRequested();
                var href = element.GetAttribute("href")?.Trim();
                if (origin == null && !Uri.TryCreate(href, UriKind.Absolute, out _)) continue;
                var target = DiscoveryReference(origin ?? page, href);
                if (target == null || target == page || !SamePublisher(page, target)) continue;
                var title = element.GetAttribute("title") ?? "";
                var type = element.GetAttribute("type")?.Split(';', 2)[0].Trim().ToLowerInvariant();
                bool recognized = type is "application/rss+xml" or "application/atom+xml" or "application/rdf+xml"
                    or "text/rss+xml" or "text/atom+xml";
                if (selector == "link[href]")
                {
                    if (!(element.GetAttribute("rel") ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                        .Contains("alternate", StringComparer.OrdinalIgnoreCase)) continue;
                    if (!recognized && (type is not ("application/xml" or "text/xml" or null) ||
                        !ExplicitFeed(target, title))) continue;
                }
                else
                {
                    title += " " + element.GetAttribute("aria-label") + " " + element.TextContent;
                    if (element.HasAttribute("download") || !ExplicitFeed(target, title)) continue;
                }
                if (DiscussionLabel().IsMatch(title) || links.Contains(target.AbsoluteUri, StringComparer.Ordinal)) continue;
                links.Add(target.AbsoluteUri);
                if (links.Count == 12) return [.. links];
            }
        }
        return [.. links];
    }

    public static Task<string[]> DiscoverAsync(string pageUrl, CancellationToken token) =>
        DiscoverAsync(Client, pageUrl, token);

    internal static async Task<string[]> DiscoverAsync(HttpClient client, string pageUrl, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!DiscoveryUrl(pageUrl)) return [];
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            using var response = await RequestAsync(client, pageUrl, null, deadline.Token, discovery: true).ConfigureAwait(false);
            if (response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() is not ("text/html" or "application/xhtml+xml"))
                return [];
            await response.Content.LoadIntoBufferAsync(2 * 1024 * 1024, deadline.Token).ConfigureAwait(false);
            var html = await response.Content.ReadAsStringAsync(deadline.Token).ConfigureAwait(false);
            var links = DiscoveryLinks(html, response.RequestMessage!.RequestUri!, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            return links;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            token.ThrowIfCancellationRequested();
            return [];
        }
    }

    public static Task<FetchResult> ProbeAsync(Source source, CancellationToken token) =>
        ProbeAsync(Client, source, token);

    internal static async Task<FetchResult> ProbeAsync(HttpClient client, Source source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        FetchResult Failure(string error) => new(source with
        {
            Count = 0, Error = error, Checked = DateTimeOffset.UtcNow, ETag = null, Modified = null
        }, []);
        try
        {
            using var response = await RequestAsync(client, source.Url, null, deadline.Token, discovery: true).ConfigureAwait(false);
            var final = response.RequestMessage!.RequestUri!;
            await response.Content.LoadIntoBufferAsync(MaxFeedBytes, deadline.Token).ConfigureAwait(false);
            using var stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            var canonical = source with { Url = final.AbsoluteUri };
            var now = DateTimeOffset.UtcNow;
            var stories = Parse(canonical, final, stream, now, deadline.Token, out var name, probe: true);
            deadline.Token.ThrowIfCancellationRequested();
            if (stories.Count == 0) return Failure("No usable entries.");
            // Do not save validators. The first subscribed scan must fetch the full body.
            return new(canonical with
            {
                Name = name, Count = stories.Count, Checked = now, Error = null, ETag = null, Modified = null
            }, stories);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            token.ThrowIfCancellationRequested();
            return Failure(ex is OperationCanceledException ? "Feed check timed out." : "No valid public RSS or Atom feed.");
        }
    }
}
