using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using SignalWatch;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + name);
    Console.WriteLine("PASS " + name);
}

static void Reject(Action action, string name)
{
    try { action(); }
    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
    {
        Console.WriteLine("PASS " + name);
        return;
    }
    throw new Exception("Expected rejection: " + name);
}

var folder = Directory.CreateTempSubdirectory("signalwatch-store-é#%;-");
try
{
    var dbPath = Path.Combine(folder.FullName, "archive;1.sqlite");
    var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-7));
    var source = new Source("Éclair's News", "https://example.org/rss", "Technology");
    var second = source with { Url = source.Url + "2" };
    var store = new Store(dbPath, [source, second]);
    Check(store.Sources().Count == 2 && store.Settings().IntervalHours == 1, "database and preferences seeded");

    var expansionPath = Path.Combine(folder.FullName, "expansion.sqlite");
    var starter = Feeds.Defaults.TakeLast(24).ToArray();
    var previousCatalog = new Store(expansionPath, starter);
    var paused = starter[0] with {Name="My alias", Enabled=false, ETag="\"prior\"", Checked=now};
    previousCatalog.RemoveSource(paused.Url);
    previousCatalog.SaveSource(paused);
    previousCatalog.SaveSource(source);
    previousCatalog.SaveSettings(new Preferences { Automatic=false, LastRun=now });
    var upgraded = new Store(expansionPath, Feeds.Defaults);
    Check(upgraded.Sources().Count==25, "upgrade keeps the selected publishers until explicit expansion");
    var imported = upgraded.AddMissingSources(Feeds.Defaults);
    var expanded = upgraded.Sources();
    Check(imported.Count==Feeds.Defaults.Count-24 && expanded.Count==Feeds.Defaults.Count+1 &&
        expanded.Select(WithoutHealth).Contains(paused) && expanded.Select(WithoutHealth).Contains(source),
        "bulk add preserves disabled sources, names, custom feeds and cache validators");
    Check(upgraded.AddMissingSources(Feeds.Defaults).Count==0 && !upgraded.Settings().Automatic &&
        upgraded.Settings().LastRun==now, "repeat import preserves schedule and creates no duplicates");
    Reject(()=>upgraded.AddMissingSources([second,source with { Url="file:///local.xml" }]), "unsafe batch rejected");
    Check(upgraded.Sources().All(f=>f.Url!=second.Url), "rejected batch rolls back every insertion");
    upgraded.RemoveSource(starter[1].Url);
    Check(new Store(expansionPath,Feeds.Defaults).Sources().All(f=>f.Url!=starter[1].Url),
        "removed catalog entries stay removed after restart");
    var recentArticles = Enumerable.Range(0,14).Select(i => new Story($"https://example.org/recent/{i}",
        "Example", "Test", source.Name, source.Url, now.AddDays(i==13?-90:-2*i), now.AddMinutes(i), [])).ToList();
    upgraded.Ingest(new FetchResult(source, recentArticles));
    var health = upgraded.Sources().Single(f=>f.Url==source.Url);
    Check(health.LatestStory==now && health.LastArrival==now.AddMinutes(13) && health.QuietDays==6,
        "health uses latest arrival and twelve newest publication dates per source");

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
    static Source WithoutHealth(Source s) => s with { LatestStory=null, LastArrival=null, QuietDays=7 };
    Check(store.Sources().Select(WithoutHealth).Contains(checkedSource with { Enabled = false }), "stale edit preserves validators");
    var pending = item with { Url = item.Url + "disabled" };
    Check(store.Ingest(new FetchResult(checkedSource, [pending])).Count == 0, "disabled feed rejects pending fetch");
    store.SaveSource(source);
    store.RemoveSource(second.Url);
    Check(store.Ingest(new FetchResult(second, [pending])).Count == 0, "removed feed rejects pending fetch");
    var preferences = new Preferences { IntervalHours = 12, Muted = ["AI"], WatchTerms = ["ML"], LastRun = now };
    store.SaveSettings(preferences);
    store = new Store(dbPath, [source, second]);
    Check(WithoutHealth(store.Sources().Single()) == checkedSource, "removed defaults stay removed after restart");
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

    // Recreate each shipped schema on this populated test archive.
    var v3Archive = Path.Combine(folder.FullName, "v3.sqlite.gz");
    var v2Archive = Path.Combine(folder.FullName, "v2.sqlite.gz");
    using (var legacy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString()))
    {
        legacy.Open();
        using var cmd = legacy.CreateCommand();
        cmd.CommandText = """
            DROP TABLE feed_candidates;
            DROP TABLE feed_failures;
            PRAGMA user_version=3;
            """;
        cmd.ExecuteNonQuery();
        store.Backup(v3Archive);
        cmd.CommandText = """
            DROP TABLE revisions;
            DROP TABLE rating_times;
            DROP INDEX source_publications;
            PRAGMA user_version=2;
            """;
        cmd.ExecuteNonQuery();
        store.Backup(v2Archive);
        cmd.CommandText = """
            DROP TABLE workspace_stories;
            DROP TABLE workspace_terms;
            DROP TABLE workspace_categories;
            PRAGMA user_version=1;
            """;
        cmd.ExecuteNonQuery();
    }
    var oldArchive = Path.Combine(folder.FullName, "legacy.sqlite.gz");
    store.Backup(oldArchive);
    store = new Store(dbPath, [source, second]);
    Check(store.Workspace() is { Categories.Length: 0, StarredTerms.Length: 0 }
        && store.Stories().Count == 253 && store.Stories().Single(s => s.Url == item.Url).Saved
        && store.Settings().Muted.Single() == "AI" && store.Notices().Single() == alert
        && store.Sources().Count == 1, "1.2 archive migrates with stories, favorites and settings intact");
    int tech = store.SaveCategory(0, "  Énergie  ", 0);
    int extra = store.SaveCategory(0, "Editor's desk", 7);
    Reject(() => store.SaveCategory(0, "éNERGIE", 1), "case-insensitive category uniqueness");
    Reject(() => store.SaveCategory(extra, "E\u0301nergie", 1), "Unicode normalization avoids duplicate rename");
    Reject(() => store.SaveCategory(0, " \t ", 2), "blank category rejected");
    Reject(() => store.SaveCategory(0, new string('n', 61), 2), "oversized name rejected");
    Reject(() => store.SaveCategory(0, "Other", 8), "invalid color rejected");
    Reject(() => store.LinkKeyword(tech, new string('K', 121), true), "oversized keyword rejected");
    Reject(() => store.StarTerm("csv\ndata", true), "control characters rejected");
    Reject(() => store.SetMembership(tech, item.Url, 2), "invalid membership rejected");
    Reject(() => store.SetMembership(tech, "unknown", 1), "unknown story rejected");
    var term = "Énergie d'aujourd'hui";
    store.LinkKeyword(tech, term, true);
    store.LinkKeyword(tech, term.ToUpperInvariant(), true);
    store.LinkKeyword(extra, term, true);
    store.StarTerm(term, true);
    store.StarTerm(term.ToLowerInvariant(), true);
    store.LinkKeyword(extra, term.ToUpperInvariant(), false);
    var collection = store.Workspace();
    Check(collection.StarredTerms.Single() == term
        && collection.Categories.Single(c => c.Id == tech).Keywords.Single() == term
        && collection.Categories.Single(c => c.Id == extra).Keywords.Length == 0,
        "keyword links and favorites deduplicate independently and preserve spelling");
    store.StarTerm(term.ToUpperInvariant(), false);
    Check(store.Workspace().StarredTerms.Length == 0, "keyword favorite removable independent of links");
    store.StarTerm(term, true);
    store.Ingest(new FetchResult(checkedSource, [expired]));
    store.SetMembership(tech, expired.Url, 1);
    store.SetMembership(extra, expired.Url, 1);
    store.SetMembership(extra, expired.Url, -1);
    store.SetMembership(tech, item.Url, -1);
    store.Maintain();
    Check(store.Stories(0).Single(s => s.Url == expired.Url) is { Saved: false, Vote: 0 }
        && store.Workspace().Categories.Single(c => c.Id == extra).Excluded.Single() == expired.Url,
        "manual category pin survives pruning and remains independent of favorites and other exclusions");
    store.SetMembership(tech, expired.Url, 0);
    store.Maintain();
    Check(store.Stories().Count == 253 && store.Workspace().Categories.Single(c => c.Id == extra).Excluded.Length == 0,
        "cleared pin resumes retention and deleting a story removes its exclusions");
    store.SetMembership(tech, bookmark.Url, 1);
    store.SaveCategory(tech, "Energy · 健康", 5);
    store = new Store(dbPath, []);
    var kept = store.Workspace().Categories.Single(c => c.Id == tech);
    Check(kept.Name == "Energy · 健康" && kept.Color == 5 && kept.Included.Single() == bookmark.Url
        && kept.Excluded.Single() == item.Url && kept.Keywords.Single() == term, "category edits, links and overrides survive reload");

    var archive = Path.Combine(folder.FullName, "backups", "snapshot.sqlite.gz");
    store.RecordCandidates([FeedReviewChecks.Candidate(now)]);
    store.Backup(archive);
    foreach (string suffix in new[] { "", "-wal", "-shm", "-journal" })
    {
        try { store.Backup(dbPath + suffix); throw new Exception("Expected backup path rejection."); }
        catch (IOException) { }
    }
    Check(store.Stories().Count == 253, "backup protects the live database and sidecars");
    store.DeleteCategory(tech);
    Check(store.Workspace().Categories.Single().Id == extra && store.Workspace().StarredTerms.Single() == term
        && store.Stories().Any(s => s.Url == bookmark.Url && s.Saved),
        "deleting a category leaves other categories and favorites intact");
    Reject(() => store.LinkKeyword(tech, "New term", true), "stale category actions rejected");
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
    Check(restored.Workspace().Categories.Single(c => c.Id == tech).Included.Single() == bookmark.Url
        && restored.Workspace().StarredTerms.Single() == term, "backup includes workspace and favorite terms");
    store.SaveSettings(preferences with { AutoStart = true, IntervalHours = 24 });
    var safety = store.RestoreBackup(archive);
    Check(File.Exists(safety) && Path.GetDirectoryName(safety) == folder.FullName
        && store.Settings() is { AutoStart: true, IntervalHours: 12 }
        && store.Workspace().Categories.Single(c => c.Id == tech).Included.Single() == bookmark.Url
        && store.Workspace().StarredTerms.Single() == term && store.Stories().Single(s => s.Url == item.Url).Saved
        && store.Notices().Single() == alert && WithoutHealth(store.Sources().Single()) == checkedSource,
        "restore includes WAL, workspace and settings, retaining Windows sign-in preference");
    store.RestoreBackup(safety);
    Check(store.Settings().IntervalHours == 24 && store.Workspace().Categories.Single().Id == extra &&
        !store.Stories().Single(s => s.Url == item.Url).Saved, "automatic backup restores exact pre-restore state");
    foreach (var prior in new[] { v3Archive, v2Archive })
    {
        store.RecordCandidates([FeedReviewChecks.Candidate(now)]);
        store.Ingest(new(checkedSource with { Error="Unavailable", Checked=now.AddSeconds(1) }, []));
        store.RestoreBackup(prior);
        Check(store.Candidates().Length == 0 && store.FeedFailures().Length == 0 && store.Stories().Count == 253 &&
            store.Stories().Single(s => s.Url == item.Url).Saved && store.Settings().Muted.Single()=="AI" &&
            WithoutHealth(store.Sources().Single()) == checkedSource,
            "exact older snapshot clears review state and keeps prior content " + Path.GetFileName(prior));
    }
    store.RestoreBackup(oldArchive);
    Check(store.Settings().IntervalHours == 12 && store.Stories().Count == 253 &&
        store.Workspace() is { Categories.Length: 0, StarredTerms.Length: 0 } &&
        store.SaveCategory(0, "New", 1) > 0, "legacy v1 snapshot restores to a writable v4 library");

    var safetyCount = Directory.GetFiles(folder.FullName, "SignalWatch-before-restore-*.sqlite.gz").Length;
    var candidate = Path.Combine(folder.FullName, "candidate.gz");
    var scratch = Path.Combine(folder.FullName, "candidate.sqlite");
    void RejectArchive(byte[] bytes, string reason)
    {
        File.WriteAllBytes(candidate, bytes);
        try
        {
            store.RestoreBackup(candidate);
            throw new Exception("Expected restore rejection: " + reason);
        }
        catch (InvalidDataException)
        {
            Check(store.Workspace().Categories.Single().Name == "New" &&
                WithoutHealth(store.Sources().Single()) == checkedSource && store.Stories().Count == 253 &&
                store.Notices().Single() == alert && store.Settings() is { IntervalHours: 12, AutoStart: true } &&
                Directory.GetFiles(folder.FullName, "SignalWatch-before-restore-*.sqlite.gz").Length == safetyCount &&
                Directory.GetFiles(folder.FullName, ".restore-*").Length == 0,
                "restore rejects " + reason + " without changing library");
        }
    }
    void RejectEdit(string sql, string reason)
    {
        using (var input = File.OpenRead(archive))
        using (var gzip = new GZipStream(input, CompressionMode.Decompress))
        using (var output = File.Create(scratch))
            gzip.CopyTo(output);
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder
               { DataSource = scratch, Pooling = false, ForeignKeys = false }.ToString()))
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionMode.Compress, leaveOpen: true))
        using (var input = File.OpenRead(scratch))
            input.CopyTo(gzip);
        RejectArchive(buffer.ToArray(), reason);
    }
    var bytes = File.ReadAllBytes(archive);
    RejectArchive([], "an empty file");
    RejectArchive(bytes[..^1], "truncated gzip trailer");
    RejectArchive(bytes[..(bytes.Length / 2)], "partial gzip body");
    bytes[^8] ^= 1;
    RejectArchive(bytes, "bad gzip checksum");
    Array.Fill<byte>(bytes, 0xff, bytes.Length - 4, 4);
    RejectArchive(bytes, "oversized declared output");
    RejectEdit("PRAGMA user_version=5", "future schema");
    RejectEdit("UPDATE feed_candidates SET origin='https://different.org/'", "unrelated review publisher");
    RejectEdit("UPDATE feed_candidates SET origin='https://example.org/account/login'", "sensitive discovery address");
    RejectEdit("UPDATE feed_candidates SET url_key='mismatch'", "forged review key");
    RejectEdit("UPDATE feed_candidates SET status='approved'", "unsupported approval state");
    RejectEdit("UPDATE feed_candidates SET quality=101", "impossible feed quality");
    RejectEdit("UPDATE feed_candidates SET fingerprints='[\"invalid\"]'", "invalid feed fingerprint");
    RejectEdit("UPDATE feed_candidates SET headlines='[\"a\",\"b\",\"c\",\"d\"]'", "excess sample headlines");
    RejectEdit("UPDATE feed_candidates SET checked_at=3155378975999999999", "future discovery timestamp");
    RejectEdit("INSERT INTO feed_failures SELECT url,1,1,2 FROM sources", "failure for healthy source");
    RejectEdit("UPDATE sources SET error='test',checked_at=2; INSERT INTO feed_failures SELECT url,1,3,2 FROM sources",
        "failure streak in reverse chronological order");
    RejectEdit(@"UPDATE preferences SET json='{""DiscoveryCursor"":2001}'", "invalid discovery cursor");
    RejectEdit(@"UPDATE preferences SET json='{""LastDiscovery"":""9999-12-31T23:59:59Z""}'", "future discovery schedule");
    RejectEdit("""
        WITH RECURSIVE ids(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM ids WHERE n<400)
        INSERT INTO feed_candidates SELECT 'https://example.org/rss'||n,origin,name,category,quality,entries,latest,
            status,reason,headlines,checked_at,fingerprints,updated_at,'example.org/rss'||n FROM feed_candidates,ids
        """, "too many active review candidates");
    RejectEdit("CREATE TRIGGER unknown AFTER INSERT ON stories BEGIN SELECT 1; END", "unexpected trigger");
    RejectEdit("DROP INDEX stories_newest", "missing index");
    RejectEdit("UPDATE workspace_stories SET story_id=story_id+2000000", "broken foreign key");
    RejectEdit("UPDATE workspace_categories SET name_key='F' WHERE id=1", "inconsistent name keys");
    RejectEdit("UPDATE sources SET url='file:///bad'", "non-HTTPS source");
    RejectEdit("UPDATE sources SET checked_at=3155378975999999999", "future timestamp that would suppress scanning");
    RejectEdit(@"UPDATE stories SET profiles='[""javascript:void(0)""]'", "unsafe profile URL");
    RejectEdit("UPDATE notices SET time=-1", "invalid UTC ticks");
    RejectEdit("UPDATE stories SET saved=3", "invalid flags");
    RejectEdit("UPDATE stories SET profiles=zeroblob(1100000) WHERE id=1", "oversized SQLite row");
    RejectEdit("""
        WITH RECURSIVE labels(n) AS (VALUES(10000) UNION ALL SELECT n+1 FROM labels WHERE n<11999)
        INSERT INTO workspace_categories(name,name_key,color) SELECT 'X'||n,'X'||n,0 FROM labels
        """, "too many categories");
    RejectEdit("UPDATE stories SET summary_br=x'00'", "damaged Brotli data");
    using var compressed = new MemoryStream();
    using (var br = new BrotliStream(compressed, CompressionMode.Compress, leaveOpen: true))
        br.Write(new byte[65536]);
    RejectEdit($"UPDATE stories SET summary_br=x'{Convert.ToHexString(compressed.ToArray())}'", "expansion beyond summary budget");
    RejectEdit("UPDATE preferences SET json='{'", "broken settings JSON");
    RejectEdit("UPDATE preferences SET json=x'7B7D'", "incorrect preferences storage type");
    RejectEdit(@"UPDATE preferences SET json='{""Automatic"":true,""Automatic"":false}'", "duplicate settings");
    RejectEdit(@"UPDATE preferences SET json='{""WatchTerms"":null}'", "missing watch list");
    RejectEdit(@"UPDATE preferences SET json='{""IntervalHours"":-1}'", "invalid interval");
    RejectEdit(@"UPDATE preferences SET json='{""LastRun"":""9999-12-31T23:59:59Z""}'", "unusable scheduling date");
    var empty = new Store(Path.Combine(folder.FullName, "empty.sqlite"), []);
    empty.Backup(candidate);
    var lastGood = store.RestoreBackup(candidate);
    Check(store.Stories().Count == 0 && store.Sources().Count == 0 && store.Settings() is { IntervalHours: 1, AutoStart: true },
        "newly initialized archive without saved preferences restores with defaults");
    store.RestoreBackup(lastGood);
    store = new Store(dbPath, []);
    Check(store.Stories().Count == 253 && store.Workspace().Categories.Single().Name == "New" &&
        Directory.GetFiles(folder.FullName, ".restore-*").Length == 0 &&
        Directory.GetFiles(folder.FullName, ".backup-*").Length == 0,
        "restored data survives reopen and staging files are removed");
    FeedReviewChecks.Run(folder.FullName, Check);
    ProtectionChecks.Run(folder.FullName, Check);
    var securePath=Path.Combine(folder.FullName,"fresh.sqlite");
    var clean=new Store(securePath,[source],encryptNew:true);
    Check(clean.IsEncrypted && new Store(securePath,[]).IsEncrypted,"first launch uses encryption with a recoverable Windows key");
    clean.Ingest(new(checkedSource,[item]));
    clean.Feedback(item.Url,vote:1,saved:true);
    var v2=item with { Collected=now.AddSeconds(3),Title="Correction: revised report",Summary="Adjusted coverage." };
    clean.Ingest(new(checkedSource with {Checked=now.AddSeconds(3)},[v2]));
    var updated=clean.Stories().Single();
    Check(updated is { Saved:true,Vote:1,RatedAt:not null,Revision:"Correction" } &&
        clean.History(item.Url).Single().Title==item.Title,"changed report preserves votes and previous text");
    Check(clean.StoriesAt(now.AddSeconds(-1)).Count==0 && clean.StoriesAt(now).Single() is {Title:"One story",Vote:0,Saved:false} &&
        clean.StoriesAt(now.AddSeconds(4)).Single().Title==v2.Title, "historical ranking uses only collected information");
    clean.ReviewChange(item.Url,v2.Collected);
    clean.ClearRatings([item.Url]);
    Check(clean.Stories().Single() is { Revision:null,ChangedAt:not null,Vote:0,Saved:true,RatedAt:null }, "review and rating reset leave the favorite intact");
    clean.Ingest(new(checkedSource with {Checked=now.AddSeconds(5)},[v2 with {Title="Retracted report",Collected=now.AddSeconds(5)}]));
    Check(clean.Stories().Single().Revision=="Withdrawal" && clean.Sources().Single().LatestStory==item.Published,
        "retraction flag with original publication time");
}
finally
{
    SqliteConnection.ClearAllPools();
    folder.Delete(recursive: true);
}
