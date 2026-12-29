using System.Net;
using System.Text;
using SignalWatch;

internal static class DiscoveryChecks
{
    private const string Home = "https://example.org/";
    private static readonly Source Candidate = new("Original", Home + "feed", "Tests",
        ETag: "\"stale\"", Modified: DateTimeOffset.UtcNow);
    private static void Check(bool pass, string reason)
    {
        if (!pass) throw new InvalidOperationException(reason);
    }

    private static HttpResponseMessage Ok(HttpRequestMessage request, string body, string type = "text/html") =>
        new(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent(body, Encoding.UTF8, type) };

    private static HttpResponseMessage Redirect(string destination) =>
        new(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri(destination, UriKind.RelativeOrAbsolute) } };

    public static async Task RunAsync()
    {
        foreach (var suffix in new[] { "", "news/rss.xml", "?feed=rss2", "?format=atom", "?type=100", "press/2026-01/feeds" })
            Check(Feeds.DiscoveryUrl(Home + suffix), "Rejected public feed " + suffix);
        foreach (var url in new[] { "javascript:void(0)", "https://localhost/", "https://10.1.1.1/", "http://example.org/",
            "https://user@example.org/", "https://example.org:8443/", "https://example.org./", Home + "rss#private",
            Home + "newsletter%2Ffeed", Home + "login/../rss", Home + "member-only/feed", Home + "comment-feed.xml",
            Home + "feedback/comments/rss", Home + "private-feed", Home + "feed/api_token/abc", Home + "?feed=comments-rss2",
            Home + "?feed=rss2&token=test", Home + "?user=45", Home + "?utm_source=test", Home + "?feed=atom;",
            Home + "feed/1dd9d9e930376c62", Home + "feed/47988760-8efb-46fa-b909-53181e0dcd8f" })
            Check(!Feeds.DiscoveryUrl(url), "Accepted private or invalid feed " + url);

        string[] Discover(string html) => Feeds.DiscoveryLinks(html, new Uri(Home), default);
        var links = Discover("""
            <link rel="alternate" type="application/rss+xml; charset=utf-8" href="/updates">
            <link rel="ALTERNATE" type="application/atom+xml" href="//www.example.org/news.xml">
            <link rel="alternate" type="application/rss+xml" href="/updates">
            <link rel="alternate" type="application/rss+xml" href="/activity" title="Comments Feed">
            <link rel="alternate" type="application/rss+xml" href="https://feeds.example.org/rss">
            <link rel="alternate" type="application/rss+xml" href="https://example.org.bad.example/rss">
            <link rel="alternate" type="text/html" href="/html/feed">
            <link rel="stylesheet" href="/css/feed">
            <script><a href="/script/rss">RSS</a></script>
            <a href="./feed/">RSS</a><a href="/updates.xml">Atom</a>
            <a href="/page">A story about RSS</a><a href="/posts/an-article/feed">RSS</a>
            <a href="/?feed=rss2">RSS</a><a href="/?feed=rss2&amp;sid=1">RSS</a>
            <a href="/comments/">RSS</a><a href="/chat/feed">Comments feed</a>
            <a href="http://example.org/rss">RSS</a><a href="javascript:alert(1)">RSS</a>
            <a href="/private/rss">RSS</a><a href="/hidden/feed" hidden>RSS</a>
            <article><a href="/inside/feed">RSS</a></article>
            """);
        Check(links.SequenceEqual([Home + "updates", "https://www.example.org/news.xml", Home + "feed/",
            Home + "updates.xml", Home + "?feed=rss2"]), "Unexpected discovery links " + string.Join(", ", links));
        Check(Discover("<base href='https://other.example/'><a href='/rss'>RSS</a>").Length == 0, "Unsafe base");
        Check(Discover("<base href='/press/'><a href='rss'>RSS</a>").Single() == Home + "press/rss", "Local base");
        Check(Discover("<a href='/news'>News</a>").Length == 0, "Guessed feeds");
        Check(Discover(string.Concat(Enumerable.Range(0, 50).Select(i => $"<a href='/{i}/rss'>RSS</a>"))).Length == 12,
            "Unbounded discovery");

        int calls = 0;
        using (var client = new HttpClient(new FakePublisher(req => { calls++; return Ok(req, ""); })))
        {
            await Feeds.ProbeAsync(client, Candidate with { Url = Home + "?token=key" }, default);
            await Feeds.DiscoverAsync(client, Home + "?token=key", default);
            var cancelled = new CancellationToken(true);
            try { await Feeds.ProbeAsync(client, Candidate, cancelled); throw new Exception("Ignored probe cancellation"); }
            catch (OperationCanceledException) { }
            try { await Feeds.DiscoverAsync(client, Home, cancelled); throw new Exception("Ignored discovery cancellation"); }
            catch (OperationCanceledException) { }
            Check(calls == 0, "Sent a rejected or cancelled request");
        }

        foreach (var target in new[] { "https://elsewhere.example/rss", "//other.example.org/feed", Home + "comments/",
            "http://example.org/", "https://example.org:444/", "https://user@example.org/rss", "/me?token=sensitive",
            "/private/rss", "/%70rivate/rss", "/feed#key", "/login/../feed", "/loop" })
        {
            calls = 0;
            using var client = new HttpClient(new FakePublisher(_ => { calls++; return Redirect(target); }));
            var expected = target == "/loop" ? 3 : 1;
            var urls = await Feeds.DiscoverAsync(client, Home, default);
            Check(urls.Length == 0 && calls == expected, "Discovery followed forbidden redirect " + target);
            calls = 0;
            var result = await Feeds.ProbeAsync(client, Candidate, default);
            Check(result.Source.Error != null && result.Stories.Count == 0 && calls == expected,
                "Probe followed forbidden redirect " + target);
        }

        calls = 0;
        using (var client = new HttpClient(new FakePublisher(req =>
        {
            calls++;
            return calls == 1 ? Redirect("https://www.example.org/news/") :
                Ok(req, "<a href='rss'>RSS</a><a href='/articles/a'>Read</a><img src='/other.jpg'>");
        })))
        {
            var result = await Feeds.DiscoverAsync(client, Home, default);
            Check(calls == 2 && result.SequenceEqual(["https://www.example.org/news/rss"]), "Homepage redirect or extra loads");
        }

        calls = 0;
        using (var client = new HttpClient(new FakePublisher(req =>
        {
            calls++;
            Check(req.Headers.IfNoneMatch.Count == 0 && req.Headers.IfModifiedSince == null, "Probe used validators");
            return calls switch
            {
                1 => Redirect("https://www.example.org/press/latest"),
                2 => Redirect("rss"),
                _ => Ok(req, """
                    <rss><channel><title><![CDATA[<b>Daily &amp; Weekly</b><script>bad()</script>]]></title>
                    <link>https://github.com/press</link>
                    <item><title>News</title><link>today</link>
                    <description><![CDATA[<a href="https://x.com/news">More</a>]]></description></item>
                    </channel></rss>
                    """, "application/rss+xml")
            };
        })))
        {
            var result = await Feeds.ProbeAsync(client, Candidate, default);
            Check(calls == 3 && result.Source is { Name: "Daily & Weekly", Url: "https://www.example.org/press/rss",
                ETag: null, Modified: null, Error: null, Count: 1 }, "Probe failed to identify canonical channel");
            var story = result.Stories.Single();
            Check(story.Url == "https://www.example.org/press/today" && story.SourceUrl == result.Source.Url &&
                story.Profiles.Length == 0, "Probed story metadata");
        }

        foreach (var title in new[] { "", new string('a', 78) + "🌐" + "extra" })
        {
            using var client = new HttpClient(new FakePublisher(req => Ok(req,
                $"<feed><title>{title}</title><entry><title>Test</title><link href='/one'/></entry></feed>", "application/atom+xml")));
            var result = await Feeds.ProbeAsync(client, Candidate, default);
            Check(result.Source.Error == null && result.Source.Name == (title.Length == 0 ? "example.org" : new string('a', 78) + "…"),
                "Feed name fallback or truncation");
        }

        foreach (var body in new[] { "<html/>", "<feed>", "<!DOCTYPE rss><rss><channel/></rss>", "<feed/>",
            "<feed><title>Comments on news</title><entry><title>Fake</title><link href='/news'/></entry></feed>",
            new string(' ', 4 * 1024 * 1024 + 1) })
        {
            using var client = new HttpClient(new FakePublisher(req => Ok(req, body)));
            var result = await Feeds.ProbeAsync(client, Candidate, default);
            Check(result.Source.Error != null && result.Stories.Count == 0, "Probe accepted invalid feed");
        }
        foreach (var oversized in new[] { false, true })
        {
            var body = "<a href='/feed'>RSS</a>" + (oversized ? new string(' ', 2 * 1024 * 1024) : "");
            using var client = new HttpClient(new FakePublisher(req => Ok(req, body, oversized ? "text/html" : "text/plain")));
            Check((await Feeds.DiscoverAsync(client, Home, default)).Length == 0, "Accepted oversized or non-HTML page");
        }
        Console.WriteLine("Offline discovery and probe checks passed.");
    }
}
