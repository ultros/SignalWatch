using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using AngleSharp.Html.Parser;

namespace SignalWatch;

public static partial class Feeds
{
    public static IReadOnlyList<Source> Defaults { get; } = Array.AsReadOnly<Source>([
        new("BleepingComputer", "https://www.bleepingcomputer.com/feed/", "InfoSec"),
        new("SecurityWeek", "https://www.securityweek.com/feed/", "InfoSec"),
        new("The Record", "https://therecord.media/feed", "InfoSec"),
        new("KrebsOnSecurity", "https://krebsonsecurity.com/feed/", "InfoSec"),
        new("Microsoft Security", "https://www.microsoft.com/en-us/security/blog/feed/", "InfoSec"),
        new("UK NCSC", "https://www.ncsc.gov.uk/api/1/services/v1/news-rss-feed.xml", "InfoSec"),
        new("EFF", "https://www.eff.org/rss/updates.xml", "Privacy"),
        new("European Data Protection Board", "https://www.edpb.europa.eu/feed/news_en", "Public policy"),
        new("ECDC", "https://www.ecdc.europa.eu/en/taxonomy/term/1307/feed", "Biosecurity"),
        new("UK Health Security Agency", "https://www.gov.uk/government/organisations/uk-health-security-agency.atom", "Biosecurity"),
        new("STAT", "https://www.statnews.com/feed/", "Biosecurity"),
        new("ScienceDaily · Infectious diseases", "https://www.sciencedaily.com/rss/health_medicine/infectious_diseases.xml", "Biosecurity"),
        new("Data Center Dynamics", "https://www.datacenterdynamics.com/en/rss/", "Infrastructure"),
        new("Utility Dive", "https://www.utilitydive.com/feeds/news/", "Infrastructure"),
        new("Cloudflare", "https://blog.cloudflare.com/rss/", "Infrastructure"),
        new("MIT Technology Review", "https://www.technologyreview.com/feed/", "Emerging tech"),
        new("Google AI", "https://blog.google/innovation-and-ai/technology/ai/rss/", "Emerging tech"),
        new("IEEE Spectrum", "https://spectrum.ieee.org/feeds/feed.rss", "Emerging tech"),
        new("Tom's Hardware", "https://www.tomshardware.com/feeds.xml", "Hardware"),
        new("TechCrunch · Hardware", "https://techcrunch.com/category/hardware/feed/", "Hardware"),
        new("Supply Chain Dive", "https://www.supplychaindive.com/feeds/news/", "Economic security"),
        new("NIST", "https://www.nist.gov/news-events/news/rss.xml", "Research"),
        new("MIT News", "https://news.mit.edu/rss/research", "Research"),
        new("NASA", "https://www.nasa.gov/feed/", "Research")
    ]);

    private const int MaxFeedBytes = 4 * 1024 * 1024;
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 3,
        ConnectCallback = ConnectPublicAsync
    });

    // Validate links again on each redirect. Resolve and connect to the same checked
    // address, while leaving hostname validation and TLS to the HTTP stack.
    public static bool ValidUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > 4096 || url.Any(char.IsControl)
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || uri.Port != 443 || uri.UserInfo.Length > 0 || uri.IsLoopback
            || uri.HostNameType != UriHostNameType.Dns) return false;
        var host = uri.IdnHost.TrimEnd('.');
        return host.Contains('.') && host.Split('.').Last() is not
            ("localhost" or "local" or "localdomain" or "internal" or "lan" or "home" or "arpa")
            && !IPAddress.TryParse(host, out _);
    }

    internal static bool IsPublic(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var b = ip.GetAddressBytes();
        if (b.Length == 16)
            return (b[0] & 0xe0) == 0x20 && b is not [0x20, 0x02, ..]
                and not [0x20, 0x01, 0x0d, 0xb8, ..] and not [0x20, 0x01, 0, 0, ..];
        return b is not [0 or 10 or 127 or >= 224, ..]
            and not [100, >= 64 and <= 127, ..] and not [169, 254, ..]
            and not [172, >= 16 and <= 31, ..] and not [192, 168, ..]
            and not [192, 0, 0 or 2, ..] and not [198, 18 or 19, ..]
            and not [198, 51, 100, ..] and not [203, 0, 113, ..];
    }

    private static async ValueTask<Stream> ConnectPublicAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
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

    private static async Task<HttpResponseMessage> GetAsync(string url, Source? conditions, CancellationToken token)
    {
        for (int hop = 0; hop <= 4; hop++)
        {
            if (!ValidUrl(url)) throw new InvalidDataException("Expected a public HTTPS address on port 443.");
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("SignalWatch/1.0 (RSS reader)");
            if (conditions != null)
            {
                request.Headers.IfModifiedSince = conditions.Modified;
                if (EntityTagHeaderValue.TryParse(conditions.ETag, out var etag))
                    request.Headers.IfNoneMatch.Add(etag);
            }
            var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotModified) return response;
            using (response)
            {
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)
                    || response.Headers.Location is not { } target)
                    throw new HttpRequestException($"Publisher returned HTTP {(int)response.StatusCode}.");
                var next = new Uri(request.RequestUri!, target);
                if (next.IdnHost != request.RequestUri!.IdnHost) conditions = null;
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
            return new(source with
            {
                Checked = DateTimeOffset.UtcNow, Error = null, Count = stories.Count,
                ETag = response.Headers.ETag?.ToString(), Modified = response.Content.Headers.LastModified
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

    private static IEnumerable<string> Links(XElement item, bool allowProfile = false)
    {
        foreach (var node in item.Elements().Where(e => e.Name.LocalName == "link"))
            if ((string?)node.Attribute("rel") is null or "alternate"
                || allowProfile && (string?)node.Attribute("rel") == "me")
                yield return ((string?)node.Attribute("href") ?? node.Value).Trim();
    }

    internal static List<Story> Parse(Source source, Uri feed, Stream body, DateTimeOffset now, CancellationToken token)
    {
        using var xml = XmlReader.Create(body, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = MaxFeedBytes, IgnoreComments = true
        });
        var root = XElement.Load(xml);
        var channel = root.Name.LocalName switch
        {
            "rss" => root.Elements().FirstOrDefault(e => e.Name.LocalName == "channel"),
            "feed" or "RDF" => root,
            _ => null
        } ?? throw new InvalidDataException("Expected an RSS or Atom feed.");

        var parser = new HtmlParser();
        var common = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var link in Links(channel, allowProfile: true)) AddProfile(common, link);
        PlainText(parser, Child(channel, "description", "subtitle"), common);
        var urls = new HashSet<string>(StringComparer.Ordinal);
        var stories = new List<Story>();
        var count = 0;
        foreach (var entry in channel.Elements().Where(x => x.Name.LocalName is "item" or "entry").Take(200))
        {
            token.ThrowIfCancellationRequested();
            count++;
            var id = Child(entry, "guid", "id");
            var url = Links(entry).Append(Uri.TryCreate(id, UriKind.Absolute, out _) ? id : "")
                .Select(value => ArticleLink(entry, feed, value)).FirstOrDefault(x => x != null);
            if (url == null || urls.Contains(url)) continue;
            var profiles = new HashSet<string>(common, StringComparer.OrdinalIgnoreCase);
            var title = PlainText(parser, Child(entry, "title"), profiles);
            if (title.Length == 0) continue;
            urls.Add(url);
            var description = Child(entry, "description", "summary", "encoded", "content");
            var summary = PlainText(parser, description, profiles);
            foreach (var author in entry.Elements().Where(x => x.Name.LocalName == "author"))
                AddProfile(profiles, Child(author, "uri", "url"));
            foreach (var link in Links(entry, allowProfile: true)) AddProfile(profiles, link);
            var published = ParseDate(Child(entry, "pubDate", "published", "date", "updated"), now);
            stories.Add(new(url, Shorten(title, 320), Shorten(summary, 1600), source.Name, source.Url,
                published, now, profiles.Take(16).ToArray()));
            if (stories.Count == 80) break;
        }
        if (count > 0 && stories.Count == 0)
            throw new InvalidDataException("No entries with a title and public article link.");
        return stories;
    }

    private static string? ArticleLink(XElement item, Uri feed, string value)
    {
        if (value.Length is 0 or > 4096 || value.StartsWith('#')) return null;
        var xmlBase = item.Attribute(XNamespace.Xml + "base") ?? item.Parent?.Attribute(XNamespace.Xml + "base");
        if (xmlBase != null && Uri.TryCreate(feed, xmlBase.Value, out var relative)) feed = relative;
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

    private static string Shorten(string value, int length) => value.Length <= length ? value
        : value[..(char.IsHighSurrogate(value[length - 1]) ? length - 1 : length)].TrimEnd() + "…";

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    private static string PlainText(HtmlParser parser, string html, HashSet<string> profiles)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        html = Shorten(html, 24_000);
        if (!html.Contains('<')) return Space().Replace(WebUtility.HtmlDecode(html), " ").Trim();
        using var doc = parser.ParseDocument(html);
        foreach (var link in doc.QuerySelectorAll("a[href]")) AddProfile(profiles, link.GetAttribute("href"));
        foreach (var node in doc.QuerySelectorAll("script,style,iframe,noscript,template")) node.Remove();
        foreach (var node in doc.QuerySelectorAll("p,br,li,div,h1,h2,h3"))
            node.Parent?.InsertBefore(doc.CreateTextNode(" "), node);
        return Space().Replace(doc.Body?.TextContent ?? "", " ").Trim();
    }
}
