using System.Diagnostics;
using System.Net;
using System.Text;
using System.Xml;
using SignalWatch;

static void Check(bool condition, string reason)
{
    if (!condition) throw new InvalidOperationException(reason);
}

var source = new Source("Feed checks", "https://example.org/feed", "Tests");
var now = DateTimeOffset.Parse("2026-06-01T12:00Z");
List<Story> Parse(string xml, CancellationToken token = default)
{
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
    return Feeds.Parse(source, new Uri(source.Url), stream, now, token);
}
Check(Feeds.Defaults.All(f => Feeds.ValidUrl(f.Url)), "A default URL failed validation");
Check(Feeds.Defaults.Count == 208 && Feeds.Defaults.All(f => f.Enabled)
    && Feeds.Defaults.Select(f=>f.Url).Distinct().Count()==Feeds.Defaults.Count,
    "Expected distinct enabled catalog sources");
Check(Feeds.Selection([0,Feeds.Defaults.Count-1]).SequenceEqual([Feeds.Defaults[0],Feeds.Defaults[^1]]), "Catalog selection mismatch");
foreach (int[]? bad in new int[]?[] { null, [], [-1], [0,0], [Feeds.Defaults.Count] })
{
    try { Feeds.Selection(bad); throw new Exception("Accepted invalid feed selection"); }
    catch (ArgumentException) { }
}
Check(Feeds.ValidUrl("HTTPS://münchen.example:443/a%20b"), "Valid internationalized host");
foreach (var blocked in new[]
{
    "http://domain.org/feed", "file:///tmp/feed", "https://local/", "https://host.local/",
    "https://127.0.0.1/feed", "https://[::1]/", "https://user:secret@example.org/",
    "https://example.org:9443/feed", "https://127.1/", "https://dmz.localhost/",
    "https://@example.org/feed", "https://_name.example.org/feed", "https://abc.onion/",
    "https://example.org/bad path", "https://example.org/\u202e", "https://example.org\\bad",
    "https://example.org/feed\n", "https://example.org/?from=\tanywhere"
}) Check(!Feeds.ValidUrl(blocked), "Allowed " + blocked);
foreach (var blocked in new[]
{
    "10.0.0.1", "172.16.0.5", "192.168.1.5", "169.254.169.254", "224.0.0.1", "127.0.0.1",
    "::", "::1", "fd00::1", "::ffff:127.0.0.1", "fe80::abcd", "192.88.99.1", "100.127.255.254",
    "198.18.1.1", "2001:2::1", "2001:db8::1", "2002::1", "3fff:fff::1"
}) Check(!Feeds.IsPublic(IPAddress.Parse(blocked)), "Allowed " + blocked);
foreach (var ordinary in new[] { "1.1.1.1", "2606:4700:4700::1111", "2001:4860:4860::8888" })
    Check(Feeds.IsPublic(IPAddress.Parse(ordinary)), "Refused global address " + ordinary);

var items = Parse("""
    <rss version="2.0"><channel>
    <item><title>Monitor &amp;amp; alert</title>
      <description><![CDATA[<p>Hello</p><p>world</p><script>bad()</script>
        <a href="https://twitter.com/watch?x=1"></a>
        <a href="https://x.com/example?ref=utm"></a>
        <a href="https://x.com/intent/tweet"></a>
        <a href="https://github.com/user/repo"></a>
        <div hidden><a href="https://github.com/invisible">Hidden</a></div>
        <a href="https://www.linkedin.com/company/hello"></a>]]></description>
      <link>https://example.org/a?utm_source=hi&amp;id=33#tracking</link>
      <pubDate>Tue, 19 May 2026 06:11:57 EDT</pubDate>
    </item>
    <item><title>Duplicate</title><link>https://example.org/a?id=33</link></item>
    <item><title>Invalid</title><link>javascript:alert(1)</link></item>
    <item><title>Missing</title><guid isPermaLink="false">opaqueid</guid></item>
    <item><title>Identifier only</title><guid isPermaLink="false">https://example.org/id</guid></item>
    </channel></rss>
    """);
Check(items.Count == 1, $"RSS item count was {items.Count}");
var story = items.Single();
Check(story.Title == "Monitor & alert" && story.Summary == "Hello world", "HTML text cleanup");
Check(story.Url == "https://example.org/a?id=33", "Link cleanup");
Check(story.Published == DateTimeOffset.Parse("2026-05-19T10:11:57Z"), "RSS timezone");
Check(story.Profiles.SequenceEqual(["https://x.com/example", "https://linkedin.com/company/hello"]), "Profiles");
var atom = Parse("""
    <feed xmlns="http://www.w3.org/2005/Atom" xml:base="https://example.org/news/">
      <entry><title>Relative</title>
        <link rel="self" href="https://example.org/self"/>
        <link rel="me" href="https://bsky.app/profile/example.org"/>
        <link rel="alternate" href="relative"/>
        <author><uri>https://bsky.app/profile/example.org</uri></author>
        <summary type="html">&lt;div&gt;Body&lt;/div&gt;</summary>
        <published>2026-05-10T11:28:28+03:00</published>
      </entry>
    </feed>
    """).Single();
Check(atom.Url == "https://example.org/news/relative" && atom.Summary == "Body", "Atom links and summary");
Check(atom.Profiles.Single() == "https://bsky.app/profile/example.org", "Atom author");
Check(atom.Published == DateTimeOffset.Parse("2026-05-10T08:28:28Z"), "Atom timezone");

var xhtml = Parse("""
    <feed xmlns="http://www.w3.org/2005/Atom" xml:base="/updates/">
      <entry xml:base="weekly/">
        <title>Weekly&#x202e;release</title>
        <link xml:base="2026/" href="may"/>
        <content type="xhtml"><div xmlns="http://www.w3.org/1999/xhtml">
          <p>Weekly <a href="https://github.com/newsroom">news</a></p><p>Score &lt; 5</p>
          <script>ignored()</script><div hidden=""><a href="https://x.com/invisible">Hidden</a></div>
        </div></content>
      </entry>
    </feed>
    """).Single();
Check(xhtml.Url == "https://example.org/updates/weekly/2026/may", "Nested XML base");
Check(xhtml.Title == "Weekly release" && xhtml.Summary == "Weekly news Score < 5", "XHTML content");
Check(xhtml.Profiles.SequenceEqual(["https://github.com/newsroom"]), "XHTML social links");
var profiles = Feeds.NavigationProfiles("""
    <html><head><link rel="me" href="https://infosec.exchange/@news"></head>
    <body>
      <header><a href="//twitter.com/newsroom?ref=nav">News</a></header>
      <article><a href="https://github.com/unrelated">Author</a></article>
      <footer>
        <a href="https://x.com/compose">Share</a><a href="https://x.com/Newsroom">Follow</a>
        <a href="https://github.com/orgs">Explore</a><a hidden href="https://github.com/hidden">Hidden</a>
        <a href="https://github.com/newsroom?from=home">Projects</a>
        <a href="https://www.youtube.com/@newsroom">Channel</a>
      </footer>
    </body></html>
    """, CancellationToken.None);
Check(profiles.SequenceEqual(["https://infosec.exchange/@news", "https://x.com/newsroom",
    "https://github.com/newsroom", "https://youtube.com/@newsroom"]), "Navigation profiles");
var many = string.Concat(Enumerable.Range(1, 100).Select(i => $"<item><title>{i}</title><link>/{i}</link></item>"));
Check(Parse($"<rss><channel>{many}</channel></rss>").Count == 80, "Per-feed story cap");
var longStory = Parse($"<feed><entry><title>{new string('a', 322)}</title><summary>{new string('a', 1598)}🌐 extra</summary>" +
    "<link href='/news'/></entry></feed>").Single();
Check(longStory.Title == new string('a', 319) + "…" && longStory.Summary == new string('a', 1598) + "…",
    "Stored story bounds or truncated surrogate pair");
var encodedControl = Parse("<feed><entry><title>Report&amp;#1;ready</title><link href='/today'/></entry></feed>").Single();
Check(!encodedControl.Title.Any(char.IsControl), "Decoded control character in stored headline");
foreach (var excessive in new[] {
    "<feed>" + new string(' ', 4 * 1024 * 1024) + "</feed>",
    "<feed>" + string.Concat(Enumerable.Repeat("<a>", 70)) + string.Concat(Enumerable.Repeat("</a>", 70)) + "</feed>",
    "<feed>" + string.Concat(Enumerable.Repeat("<a/>", 120_001)) + "</feed>"
})
{
    try { Parse(excessive); throw new Exception("Accepted an oversized or complex feed"); }
    catch (InvalidDataException) { }
}
try { Parse("<feed/>", new CancellationToken(true)); throw new Exception("Ignored cancellation"); }
catch (OperationCanceledException) { }
try { Parse("<!DOCTYPE rss><rss><channel/></rss>"); throw new Exception("Accepted a DTD"); }
catch (XmlException) { }

// All transport checks below use an in-memory handler, never DNS or a socket.
using (var transport = new HttpClient(new FakePublisher(request =>
{
    if (request.RequestUri!.AbsolutePath == "/feed")
    {
        Check(request.Headers.IfNoneMatch.Single().Tag == "\"edition\"" && request.Headers.IfModifiedSince == now,
            "Missing conditional request validators");
        return new(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://other.example/news") } };
    }
    Check(request.RequestUri.AbsoluteUri == "https://other.example/news", "Redirect destination");
    Check(request.Headers.IfNoneMatch.Count == 0 && request.Headers.IfModifiedSince == null,
        "Validators carried across redirect");
    return new(HttpStatusCode.OK);
})))
{
    var conditional = source with { ETag = "\"edition\"", Modified = now };
    using var ok = await Feeds.RequestAsync(transport, source.Url, conditional, CancellationToken.None);
    Check(ok.StatusCode == HttpStatusCode.OK, "Redirect lost response");
}
foreach (var redirect in new[] { "http://example.org/plain", "https://localhost/", "/loop" })
{
    var calls = 0;
    using var transport = new HttpClient(new FakePublisher(_ =>
    {
        calls++;
        return new(HttpStatusCode.Redirect) { Headers = { Location = new Uri(redirect, UriKind.RelativeOrAbsolute) } };
    }));
    try
    {
        using var ignored = await Feeds.RequestAsync(transport, source.Url, null, CancellationToken.None);
        throw new Exception("Accepted unsafe or excessive redirects");
    }
    catch (InvalidDataException) { }
    Check(calls == (redirect == "/loop" ? 5 : 1), "Unexpected redirect count");
}
using (var transport = new HttpClient(new FakePublisher(_ => new(HttpStatusCode.NotModified))))
{
    using var valid = await Feeds.RequestAsync(transport, source.Url, source with { Modified = now }, CancellationToken.None);
    Check(valid.StatusCode == HttpStatusCode.NotModified, "Valid conditional response");
    try
    {
        using var ignored = await Feeds.RequestAsync(transport, source.Url, source with { ETag = "*" }, CancellationToken.None);
        throw new Exception("Accepted unsolicited 304");
    }
    catch (HttpRequestException) { }
}
await DiscoveryChecks.RunAsync();
Console.WriteLine("Offline feed checks passed.");
if (args.Contains("--live"))
{
    var timer = Stopwatch.StartNew();
    var results = new List<FetchResult>();
    await Parallel.ForEachAsync(Feeds.Defaults, new ParallelOptions { MaxDegreeOfParallelism = 6 },
        async (feed, ct) =>
    {
        var result = await Feeds.FetchAsync(feed, ct);
        var latest = result.Stories.Select(s => s.Published).DefaultIfEmpty().Max();
        var profiles = result.Stories.SelectMany(i => i.Profiles).Distinct();
        lock (results)
        {
            results.Add(result);
            Console.WriteLine($"{timer.Elapsed.TotalSeconds,5:F1}s {feed.Name} {result.Source.Count} entries, latest {latest:u} {profiles.Count()} profiles {result.Source.Error}");
        }
    });
    Console.WriteLine($"{results.Count(r => r.Source.Error is null)}/{results.Count} sources OK, {results.Sum(r => r.Stories.Count)} stories, {results.SelectMany(r => r.Stories).SelectMany(s => s.Profiles).Distinct().Count()} profiles");
    Check(results.Any(r => r.Stories.Count > 0), "No feeds returned articles");
    if (args.Contains("--require-all"))
    {
        var deadline = DateTimeOffset.UtcNow.AddDays(-30);
        var rejected = results.Where(r => r.Source.Error != null || r.Stories.Count == 0 ||
            !r.Stories.Any(s => s.Published >= deadline && s.Published < s.Collected.AddSeconds(-3)) ||
            r.Stories.Any(s => !Feeds.ValidUrl(s.Url) || s.SourceUrl != r.Source.Url)).Select(r => r.Source.Name).ToList();
        Check(rejected.Count == 0, "Check failed, undated or stale feeds: " + string.Join(", ", rejected));
        Console.WriteLine($"All {results.Count} returned recent dated entries and public HTTPS article URLs. " +
            $"{results.SelectMany(r=>r.Stories).Select(s=>s.Url).Distinct().Count()} unique articles.");
    }
    var conditional = results.FirstOrDefault(r => r.Source.ETag != null || r.Source.Modified != null);
    if (conditional != null)
    {
        var repeat = await Feeds.FetchAsync(conditional.Source, CancellationToken.None);
        Check(repeat.Source.Error == null, "Conditional request failed: " + repeat.Source.Error);
        Check(repeat.Stories.Count != 0 || repeat.Source.Count == conditional.Source.Count, "304 lost previous item count");
        Console.WriteLine($"Conditional fetch of {conditional.Source.Name} returned {repeat.Stories.Count} items.");
    }
}

sealed class FakePublisher(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
        Task.FromResult(respond(request));
}
