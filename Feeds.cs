using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using AngleSharp.Html.Parser;

namespace SignalWatch;

public static partial class Feeds
{
    // Shared with the local directory UI. No remote configuration is executed or imported.
    public static IReadOnlyList<Source> Defaults => Catalog.Items;

    private static class Catalog
    {
        internal static readonly IReadOnlyList<Source> Items = Load();

        private static IReadOnlyList<Source> Load()
        {
            using var stream = typeof(Feeds).Assembly.GetManifestResourceStream("UI.feed-directory.json")
                ?? throw new InvalidDataException("Missing built-in feed directory.");
            using var directory = System.Text.Json.JsonDocument.Parse(stream,
                new() { MaxDepth = 4, AllowDuplicateProperties = false });
            var urls = new HashSet<string>(StringComparer.Ordinal);
            var sources = new List<Source>();
            foreach (var row in directory.RootElement.EnumerateArray())
            {
                var name = row.GetProperty("name").GetString();
                var url = row.GetProperty("url").GetString();
                var group = row.GetProperty("group").GetString();
                if (name is not { Length: >= 1 and <= 80 } || group is not { Length: >= 1 and <= 50 }
                    || name.Any(char.IsControl) || group.Any(char.IsControl)
                    || url == null || !ValidUrl(url) || url.Contains('#') || !urls.Add(new Uri(url).AbsoluteUri))
                    throw new InvalidDataException("Invalid built-in feed.");
                sources.Add(new Source(name, url, group));
            }
            if (sources.Count is < 1 or > 2000) throw new InvalidDataException("Invalid feed directory size.");
            return sources.AsReadOnly();
        }
    }

    // Only local catalog entries can be selected in bulk. Never trust renderer-supplied feed metadata.
    internal static Source[] Selection(int[]? indexes)
    {
        if (indexes is not { Length: > 0 } || indexes.Length > Defaults.Count ||
            indexes.Any(i => i < 0 || i >= Defaults.Count) || indexes.Distinct().Count() != indexes.Length)
            throw new ArgumentException("Choose one or more distinct feeds from the directory.");
        return indexes.Select(i => Defaults[i]).ToArray();
    }

    private const int MaxFeedBytes = 4 * 1024 * 1024;
    private static readonly string Agent = $"SignalWatch/{typeof(Feeds).Assembly.GetName().Version!.ToString(3)} (RSS reader)";
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxResponseHeadersLength = 64,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 3,
        ConnectCallback = ConnectPublicAsync
    });

    // Validate links again on each redirect. Resolve and connect to the same checked
    // address, while leaving hostname validation and TLS to the HTTP stack.
    public static bool ValidUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > 4096 || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || UnsafeLinkText(url) || url.Any(char.IsWhiteSpace)
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || uri.Port != 443 || uri.UserInfo.Length > 0 || uri.IsLoopback
            || uri.HostNameType != UriHostNameType.Dns) return false;
        var authority = url.AsSpan("https://".Length);
        var delimiter = authority.IndexOfAny('/', '?', '#');
        if ((delimiter < 0 ? authority : authority[..delimiter]).Contains('@')) return false;
        string host;
        try { host = uri.IdnHost.ToLowerInvariant(); }
        catch (UriFormatException) { return false; }
        if (host.EndsWith('.')) host = host[..^1];
        if (host.Length > 253 || !host.Contains('.') || IPAddress.TryParse(host, out _)) return false;
        var labels = host.Split('.');
        return labels[^1] is not ("localhost" or "local" or "localdomain" or "internal" or "lan" or "home" or "arpa" or "onion")
            && labels[^1].Any(char.IsAsciiLetter)
            && labels.All(label => label.Length is > 0 and <= 63 && label[0] != '-' && label[^1] != '-'
                && label.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'));
    }

    private static bool UnsafeLinkText(string value) =>
        value.Any(c => char.IsControl(c) || c is '\\' or >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069');

    // Allow ordinary global unicast only. Conservatively skip special protocol,
    // transition, benchmarking and documentation ranges in the IANA registries.
    internal static bool IsPublic(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var b = ip.GetAddressBytes();
        if (b.Length == 16)
            return (b[0] & 0xe0) == 0x20 && b is not [0x20, 0x02, ..]
                and not [0x20, 0x01, 0x0d, 0xb8, ..] and not [0x20, 0x01, <= 0x01, ..]
                and not [0x3f, 0xff, <= 0x0f, ..];
        return b is not [0 or 10 or 127 or >= 224, ..]
            and not [100, >= 64 and <= 127, ..] and not [169, 254, ..]
            and not [172, >= 16 and <= 31, ..] and not [192, 168, ..]
            and not [192, 0, 0 or 2, ..] and not [192, 88, 99, ..] and not [198, 18 or 19, ..]
            and not [198, 51, 100, ..] and not [203, 0, 113, ..];
    }

    private static async ValueTask<Stream> ConnectPublicAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
        if (context.DnsEndPoint.Port != 443) throw new HttpRequestException("Only HTTPS on port 443 is allowed.");
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token).ConfigureAwait(false);
        var allowed = addresses.Where(IsPublic).ToArray();
        if (allowed.Length == 0) throw new HttpRequestException("No public address for this host.");
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, token).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch { socket.Dispose(); throw; }
    }

    private static Task<HttpResponseMessage> GetAsync(string url, Source? conditions, CancellationToken token) =>
        RequestAsync(Client, url, conditions, token);

    // Accept an explicit transport for offline redirect and cache validation tests.
    internal static async Task<HttpResponseMessage> RequestAsync(HttpClient client, string url, Source? conditions,
        CancellationToken token, bool discovery = false)
    {
        Uri? origin = null;
        for (int hop = 0; hop <= (discovery ? 2 : 4); hop++)
        {
            token.ThrowIfCancellationRequested();
            if (!ValidUrl(url)) throw new InvalidDataException("Expected a public HTTPS address on port 443.");
            if (discovery)
            {
                origin ??= new Uri(url);
                if (!DiscoveryUrl(url) || !SamePublisher(origin, new Uri(url)))
                    throw new InvalidDataException("Discovery requires a public publisher URL.");
            }
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd(Agent);
            if (conditions != null && conditions.Url == url)
            {
                request.Headers.IfModifiedSince = conditions.Modified;
                if (conditions.ETag is { Length: <= 512 } tag && EntityTagHeaderValue.TryParse(tag, out var etag)
                    && etag.Tag != "*")
                    request.Headers.IfNoneMatch.Add(etag);
            }
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            if (response.StatusCode == HttpStatusCode.NotModified
                && (request.Headers.IfModifiedSince.HasValue || request.Headers.IfNoneMatch.Count > 0)) return response;
            using (response)
            {
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)
                    || response.Headers.Location is not { } target)
                    throw new HttpRequestException($"Publisher returned HTTP {(int)response.StatusCode}.");
                if (target.OriginalString.Length > 4096 || UnsafeLinkText(target.OriginalString))
                    throw new InvalidDataException("Invalid redirect location.");
                var next = origin == null ? new Uri(request.RequestUri!, target) :
                    DiscoveryReference(request.RequestUri!, target.OriginalString)
                        ?? throw new InvalidDataException("Discovery cannot follow this redirect.");
                // Validators belong only to the resource that issued them.
                conditions = null;
                url = next.AbsoluteUri;
            }
        }
        throw new InvalidDataException("Too many redirects.");
    }

    public static async Task<FetchResult> FetchAsync(Source source, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        FetchResult Error(string message) => new(source with { Checked = DateTimeOffset.UtcNow, Error = message }, []);
        try
        {
            token.ThrowIfCancellationRequested();
            using var response = await GetAsync(source.Url, source, deadline.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotModified)
                return new(source with { Checked = DateTimeOffset.UtcNow, Error = null }, []);

            await response.Content.LoadIntoBufferAsync(MaxFeedBytes, deadline.Token).ConfigureAwait(false);
            using var body = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            var stories = Parse(source, response.RequestMessage!.RequestUri!, body, DateTimeOffset.UtcNow, deadline.Token);
            if (stories.Count > 0)
            {
                var profiles = await PublisherProfilesAsync(source, deadline.Token).ConfigureAwait(false);
                if (profiles.Length > 0)
                    for (var i = 0; i < stories.Count; i++)
                        stories[i] = stories[i] with { Profiles = stories[i].Profiles.Concat(profiles)
                            .Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToArray() };
            }
            token.ThrowIfCancellationRequested();
            var sameResource = response.RequestMessage!.RequestUri == new Uri(source.Url);
            var tag = sameResource ? response.Headers.ETag?.ToString() : null;
            return new(source with
            {
                Checked = DateTimeOffset.UtcNow, Error = null, Count = stories.Count,
                ETag = tag is { Length: <= 512 } ? tag : null,
                Modified = sameResource ? response.Content.Headers.LastModified : null
            }, stories);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return Error("Feed timed out."); }
        catch (XmlException ex) { return Error($"Invalid feed XML at line {ex.LineNumber}."); }
        catch (HttpRequestException ex) when (ex.GetBaseException() is SocketException { SocketErrorCode: SocketError.AccessDenied })
        {
            return Error("Windows denied this app network access. Check outbound network permissions (10013).");
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return Error(Shorten(ex.Message, 160));
        }
    }

    private static string Child(XElement parent, params string[] names) =>
        names.Select(name => parent.Elements().FirstOrDefault(x => x.Name.LocalName == name)?.Value.Trim())
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";

    private static IEnumerable<(XElement Node, string Value)> Links(XElement item, bool allowProfile = false)
    {
        foreach (var node in item.Elements().Where(e => e.Name.LocalName == "link"))
            if ((string?)node.Attribute("rel") is null or "alternate"
                || allowProfile && (string?)node.Attribute("rel") == "me")
                yield return (node, ((string?)node.Attribute("href") ?? node.Value).Trim());
    }

    private static XElement ReadEnvelope(Stream body, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // HttpContent buffers the decompressed bytes before parsing. Keep the same
        // limit for other callers and for streams without seek support.
        if (!body.CanSeek)
        {
            using var copy = new MemoryStream();
            var buffer = new byte[16384];
            int read;
            while ((read = body.Read(buffer)) != 0)
            {
                token.ThrowIfCancellationRequested();
                if (copy.Length + read > MaxFeedBytes) throw new InvalidDataException("Feed exceeds 4 MiB.");
                copy.Write(buffer, 0, read);
            }
            copy.Position = 0;
            return ReadEnvelope(copy, token);
        }
        var start = body.Position;
        if (body.Length - start > MaxFeedBytes) throw new InvalidDataException("Feed exceeds 4 MiB.");
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = MaxFeedBytes, IgnoreComments = true, IgnoreProcessingInstructions = true
        };
        // Byte limits alone do not bound the size of the object tree. Reject excessive
        // depth and object counts before constructing it, and honor the fetch deadline.
        using (var reader = XmlReader.Create(body, settings))
        {
            int nodes = 0;
            while (reader.Read())
            {
                token.ThrowIfCancellationRequested();
                nodes += 1 + reader.AttributeCount;
                if (reader.Depth > 64 || reader.AttributeCount > 256 || nodes > 120_000)
                    throw new InvalidDataException("Feed exceeds the XML complexity limit.");
            }
        }
        body.Position = start;
        using var xml = XmlReader.Create(body, settings);
        return XElement.Load(xml);
    }

    internal static List<Story> Parse(Source source, Uri feed, Stream body, DateTimeOffset now, CancellationToken token)
        => Parse(source, feed, body, now, token, out _, probe: false);

    private static List<Story> Parse(Source source, Uri feed, Stream body, DateTimeOffset now,
        CancellationToken token, out string name, bool probe)
    {
        var root = ReadEnvelope(body, token);
        var channel = root.Name.LocalName switch
        {
            "rss" => root.Elements().FirstOrDefault(e => e.Name.LocalName == "channel"),
            "feed" or "RDF" => root,
            _ => null
        } ?? throw new InvalidDataException("Expected an RSS or Atom feed.");

        var parser = LocalParser(token, navigationOnly: false);
        var common = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        name = source.Name;
        if (probe)
        {
            var metadata = root.Name.LocalName == "RDF"
                ? root.Elements().FirstOrDefault(e => e.Name.LocalName == "channel") ?? root : channel;
            name = DiscoveredName(FeedText(parser, metadata, null, "title"), feed);
        }
        else
        {
            foreach (var link in Links(channel, allowProfile: true).Take(64)) AddProfile(common, link.Value);
            FeedText(parser, channel, common, "description", "subtitle");
        }
        var urls = new HashSet<string>(StringComparer.Ordinal);
        var stories = new List<Story>();
        var count = 0;
        foreach (var entry in channel.Elements().Where(x => x.Name.LocalName is "item" or "entry").Take(200))
        {
            token.ThrowIfCancellationRequested();
            count++;
            var url = Links(entry).Take(64)
                .Select(link => ArticleLink(link.Node, feed, link.Value)).FirstOrDefault(x => x != null);
            if (url == null && entry.Elements().FirstOrDefault(e => e.Name.LocalName is "guid" or "id") is { } id
                && !string.Equals((string?)id.Attribute("isPermaLink"), "false", StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate(id.Value.Trim(), UriKind.Absolute, out _))
                url = ArticleLink(id, feed, id.Value.Trim());
            if (url == null || urls.Contains(url)) continue;
            var profiles = probe ? null : new HashSet<string>(common, StringComparer.OrdinalIgnoreCase);
            var title = FeedText(parser, entry, profiles, "title");
            if (title.Length == 0) continue;
            urls.Add(url);
            var summary = FeedText(parser, entry, profiles, "description", "summary", "encoded", "content");
            if (profiles != null)
            {
                foreach (var author in entry.Elements().Where(x => x.Name.LocalName == "author").Take(32))
                    AddProfile(profiles, Child(author, "uri", "url"));
                foreach (var link in Links(entry, allowProfile: true).Take(64)) AddProfile(profiles, link.Value);
            }
            var published = ParseDate(Child(entry, "pubDate", "published", "date", "updated"), now);
            stories.Add(new(url, Shorten(title, 320), Shorten(summary, 1600), name, source.Url,
                published, now, profiles?.Take(16).ToArray() ?? []));
            if (stories.Count == 80) break;
        }
        if (count > 0 && stories.Count == 0)
            throw new InvalidDataException("No entries with a title and public article link.");
        return stories;
    }

    private static string? ArticleLink(XElement item, Uri feed, string value)
    {
        if (value.Length is 0 or > 4096 || value.StartsWith('#') || UnsafeLinkText(value)) return null;
        foreach (var parent in item.AncestorsAndSelf().Reverse())
        {
            if (parent.Attribute(XNamespace.Xml + "base")?.Value is not { } xmlBase) continue;
            if (xmlBase.Length > 4096 || UnsafeLinkText(xmlBase)
                || !Uri.TryCreate(feed, xmlBase, out var relative) || relative.Scheme is not ("http" or "https")) return null;
            feed = relative;
        }
        if (!Uri.TryCreate(feed, value, out var uri) || uri.Scheme is not ("https" or "http") || !uri.IsDefaultPort)
            return null;
        var builder = new UriBuilder(uri) { Scheme = "https", Port = -1, Fragment = "" };
        builder.Query = string.Join('&', uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => !x.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)
                && x.Split('=', 2)[0].ToLowerInvariant() is not ("gclid" or "fbclid" or "mc_cid" or "mc_eid")));
        var url = builder.Uri.AbsoluteUri;
        return ValidUrl(url) ? url : null;
    }

    private static DateTimeOffset ParseDate(string value, DateTimeOffset now)
    {
        if (value.Length is 0 or > 160) return now;
        // RSS allows US time zone abbreviations that DateTimeOffset doesn't parse.
        var zone = value.Split(' ').Last();
        var offset = zone.ToUpperInvariant() switch
        {
            "EST" or "CDT" => "-0500", "EDT" => "-0400", "CST" or "MDT" => "-0600",
            "MST" or "PDT" => "-0700", "PST" => "-0800", "UT" => "+0000", _ => null
        };
        if (offset != null) value = value[..^zone.Length] + offset;
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date)
            && date <= now ? date : now;
    }

    private static string Shorten(string value, int length)
    {
        if (value.Length <= length) return value;
        var keep = length - 1; // Include the ellipsis in the storage limit.
        if (keep > 0 && char.IsHighSurrogate(value[keep - 1])) keep--;
        return value[..keep].TrimEnd() + "…";
    }

    [GeneratedRegex(@"[\s\p{Cc}\u061c\u202a-\u202e\u2066-\u2069]+")]
    private static partial Regex Space();

    private const int MaxFieldCharacters = 24_000;

    // Standalone AngleSharp parser, with no browsing context, loader or script engine.
    // The creation budget applies across all fields parsed from the same feed.
    private static HtmlParser LocalParser(CancellationToken token, bool navigationOnly)
    {
        int elements = 0;
        return new HtmlParser(new HtmlParserOptions
        {
            IsScripting = false, MaximumDepth = 96, SkipComments = true, SkipScriptText = true,
            SkipRawText = true, SkipDataText = navigationOnly, DisableElementPositionTracking = true,
            OnCreated = (_, _) =>
            {
                token.ThrowIfCancellationRequested();
                if (++elements > 100_000) throw new InvalidDataException("HTML exceeds the element limit.");
            }
        });
    }

    private const string IgnoredElements = "script,style,iframe,noscript,template,object,svg,[hidden]";

    private static string FeedText(HtmlParser parser, XElement entry, HashSet<string>? profiles, params string[] names)
    {
        foreach (var name in names)
        {
            var field = entry.Elements().FirstOrDefault(e => e.Name.LocalName == name);
            if (field == null) continue;
            var text = field.HasElements ? XhtmlText(field, profiles) : PlainText(parser, field.Value, profiles);
            if (text.Length != 0) return text;
        }
        return "";
    }

    // Atom XHTML is real XML. Keep its links and block boundaries, and avoid
    // reinterpreting its already-decoded text nodes as markup.
    private static string XhtmlText(XElement field, HashSet<string>? profiles)
    {
        var text = new StringBuilder();
        void Visit(XElement parent)
        {
            foreach (var part in parent.Nodes())
            {
                if (text.Length >= MaxFieldCharacters) break;
                if (part is XText content)
                    text.Append(content.Value.AsSpan(0, Math.Min(content.Value.Length, MaxFieldCharacters - text.Length)));
                if (part is not XElement element || element.Attribute("hidden") != null) continue;
                var tag = element.Name.LocalName.ToLowerInvariant();
                if (tag is "script" or "style" or "iframe" or "noscript" or "template" or "object" or "svg") continue;
                if (tag == "a" && profiles != null) AddProfile(profiles, (string?)element.Attribute("href"));
                var block = tag is "p" or "br" or "li" or "div" or "h1" or "h2" or "h3";
                if (block) text.Append(' ');
                Visit(element);
                if (block) text.Append(' ');
            }
        }
        Visit(field);
        return Space().Replace(text.ToString(), " ").Trim();
    }

    private static string PlainText(HtmlParser parser, string html, HashSet<string>? profiles)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        html = Shorten(html, MaxFieldCharacters);
        if (!html.Contains('<')) return Space().Replace(WebUtility.HtmlDecode(html), " ").Trim();
        using var doc = parser.ParseDocument(html);
        foreach (var node in doc.QuerySelectorAll(IgnoredElements)) node.Remove();
        if (profiles != null)
            foreach (var link in doc.QuerySelectorAll("a[href]")) AddProfile(profiles, link.GetAttribute("href"));
        foreach (var node in doc.QuerySelectorAll("p,br,li,div,h1,h2,h3"))
            node.Parent?.InsertBefore(doc.CreateTextNode(" "), node);
        return Space().Replace(doc.Body?.TextContent ?? "", " ").Trim();
    }
}
