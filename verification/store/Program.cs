using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using SignalWatch;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + name);
    Console.WriteLine("PASS " + name);
}

var folder = Directory.CreateTempSubdirectory("signalwatch-store-");
try
{
    var dbPath = Path.Combine(folder.FullName, "archive;1.sqlite");
    var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-7));
    var source = new Source("Éclair's News", "https://example.org/rss", "Technology");
    var second = source with { Url = source.Url + "2" };
    var store = new Store(dbPath, [source, second]);
    Check(store.Sources().Count == 2 && store.Settings().IntervalHours == 1, "database and preferences seeded");

    var content = string.Concat(Enumerable.Repeat("Biotechnology & data privacy — 健康. ", 50));
    var item = new Story("https://example.org/story?q='", "One story", content, source.Name, source.Url, now, now, []);
    var checkedSource = source with { ETag = "W/\"test\"", Modified = now.AddMinutes(-1), Checked = now, Count = 1 };
    var batch = new FetchResult(checkedSource, [item, item]);
    Check(store.Ingest(batch).Single() == item && store.Ingest(batch).Count == 0, "dedup within/across checks");
    var article = store.Stories().Single();
    Check(article.Summary == content && article.Published == now && article.Url == item.Url, "Unicode, timestamps and URL round trip");

    using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString()))
    {
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode";
        Check(cmd.ExecuteScalar() as string == "wal", "WAL mode enabled");
        cmd.CommandText = "SELECT length(summary_br) FROM stories";
        Check(Convert.ToInt32(cmd.ExecuteScalar()) < Encoding.UTF8.GetByteCount(content), "compressed story stored");
    }

    store.Feedback(item.Url, vote: 1);
    store.Feedback(item.Url, saved: true, seen: true);
    var profile = "https://example.org/@name";
    store.Ingest(new FetchResult(checkedSource, [item with { Profiles = [profile] }]));
    store.Ingest(batch);
    article = store.Stories().Single();
    Check(article is { Vote: 1, Saved: true, Seen: true } && article.Profiles.Single() == profile,
        "refresh preserves feedback and enriches missing profiles");

    store.SaveSource(source with { Enabled = false });
    Check(store.Sources().Contains(checkedSource with { Enabled = false }), "stale edit preserves validators");
    var pending = item with { Url = item.Url + "disabled" };
    Check(store.Ingest(new FetchResult(checkedSource, [pending])).Count == 0, "disabled feed rejects pending fetch");
    store.SaveSource(source);
    store.RemoveSource(second.Url);
    Check(store.Ingest(new FetchResult(second, [pending])).Count == 0, "removed feed rejects pending fetch");
    var preferences = new Preferences { IntervalHours = 12, Muted = ["AI"], WatchTerms = ["ML"], LastRun = now };
    store.SaveSettings(preferences);
    store = new Store(dbPath, [source, second]);
    Check(store.Sources().Single() == checkedSource, "removed defaults stay removed after restart");
    Check(store.Settings() is { IntervalHours: 12, Muted: ["AI"], WatchTerms: ["ML"] } p && p.LastRun == now,
        "preferences and watch lists persist");

    try
    {
        store.Ingest(new FetchResult(checkedSource with { Count = 2 }, [pending, item with { Url = "bad", Vote = 2 }]));
        throw new Exception("Expected validation error");
    }
    catch (SqliteException ex) when (ex.SqliteErrorCode == 19) { }
    Check(store.Sources().Single().Count == 1 && store.Stories().Count == 1, "failed batch rolls back status and rows");

    var old = now.AddDays(-121);
    var expired = item with { Published = old, Collected = old, Summary = "", Url = item.Url + "expired" };
    var bookmark = expired with { Url = expired.Url + "bookmark", Saved = true };
    var training = expired with { Url = expired.Url + "training", Vote = -1 };
    store.Ingest(new FetchResult(checkedSource, [expired, bookmark, training]));
    Check(store.Stories(1).Count == 3 && store.Stories().Count == 4, "saved and voted items remain beyond working limit");
    var alert = new Notice(item.Url, "First", "Example", now, 91);
    store.AddNotice(alert with { Time = old });
    store.AddNotice(alert);
    store.Maintain();
    Check(store.Notices().Single() == alert && store.Stories().Count == 3 && store.Stories().All(s => s.Url != expired.Url),
        "retention deletes old notices and unmarked stories");

    var stories = Enumerable.Range(0, 250).Select(i => item with { Url = item.Url + i }).ToList();
    var inserted = 0;
    Parallel.For(0, 8, _ =>
    {
        var count = store.Ingest(new FetchResult(checkedSource, stories)).Count;
        Interlocked.Add(ref inserted, count);
        _ = store.Stories(10).Count;
    });
    Check(inserted == 250 && store.Stories().Count == 253, "overlapping writes insert each URL once");

    var archive = Path.Combine(folder.FullName, "backups", "snapshot.sqlite.gz");
    store.Backup(archive);
    store.Feedback(item.Url, vote: 0, saved: false);
    var copy = Path.Combine(folder.FullName, "restored.sqlite");
    using (var input = File.OpenRead(archive))
    using (var gzip = new GZipStream(input, CompressionMode.Decompress))
    using (var output = File.Create(copy))
        gzip.CopyTo(output);
    var restored = new Store(copy, []);
    Check(restored.Stories().Count == 253 && restored.Stories().Single(s => s.Url == item.Url).Saved
        && restored.Settings().IntervalHours == 12 && restored.Notices().Single() == alert,
        "gzip backup includes WAL, remains independently readable and consistent");
}
finally
{
    SqliteConnection.ClearAllPools();
    folder.Delete(recursive: true);
}
