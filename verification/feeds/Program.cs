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
List<Story> Parse(string xml)
{
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
    return Feeds.Parse(source, new Uri(source.Url), stream, now, CancellationToken.None);
}
Check(Feeds.Defaults.All(f => Feeds.ValidUrl(f.Url)), "A default URL failed validation");
foreach (var blocked in new[]
{
    "http://domain.org/feed", "file:///tmp/feed", "https://local/", "https://host.local/",
    "https://127.0.0.1/feed", "https://[::1]/", "https://user:secret@example.org/",
    "https://example.org:9443/feed", "https://127.1/", "https://dmz.localhost/"
}) Check(!Feeds.ValidUrl(blocked), "Allowed " + blocked);
foreach (var blocked in new[]
{
    "10.0.0.1", "172.16.0.5", "192.168.1.5", "169.254.169.254", "224.0.0.1", "127.0.0.1",
    "::", "::1", "fd00::1", "::ffff:127.0.0.1", "fe80::abcd"
}) Check(!Feeds.IsPublic(IPAddress.Parse(blocked)), "Allowed " + blocked);

var items = Parse("""
    <rss version="2.0"><channel>
    <item><title>Monitor &amp;amp; alert</title>
      <description><![CDATA[<p>Hello</p><p>world</p><script>bad()</script>
        <a href="https://twitter.com/watch?x=1"></a>
        <a href="https://x.com/example?ref=utm"></a>
        <a href="https://x.com/intent/tweet"></a>
        <a href="https://github.com/user/repo"></a>
        <a href="https://www.linkedin.com/company/hello"></a>]]></description>
      <link>https://example.org/a?utm_source=hi&amp;id=33#tracking</link>
      <pubDate>Tue, 19 May 2026 06:11:57 EDT</pubDate>
    </item>
    <item><title>Duplicate</title><link>https://example.org/a?id=33</link></item>
    <item><title>Invalid</title><link>javascript:alert(1)</link></item>
    <item><title>Missing</title><guid isPermaLink="false">opaqueid</guid></item>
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
try { Parse("<!DOCTYPE rss><rss><channel/></rss>"); throw new Exception("Accepted a DTD"); }
catch (XmlException) { }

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
    var conditional = results.FirstOrDefault(r => r.Source.ETag != null || r.Source.Modified != null);
    if (conditional != null)
    {
        var repeat = await Feeds.FetchAsync(conditional.Source, CancellationToken.None);
        Check(repeat.Source.Error == null, "Conditional request failed: " + repeat.Source.Error);
        Check(repeat.Stories.Count != 0 || repeat.Source.Count == conditional.Source.Count, "304 lost previous item count");
        Console.WriteLine($"Conditional fetch of {conditional.Source.Name} returned {repeat.Stories.Count} items.");
    }
}
