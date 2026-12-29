using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using SignalWatch;

internal static class ProtectionChecks
{
    public static void Run(string folder, Action<bool,string> check)
    {
        var path = Path.Combine(folder, "private.sqlite");
        var mobile = Path.Combine(folder, "portable.swb");
        var legacy = Path.Combine(folder, "legacy-test.sqlite.gz");
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        const string marker = "Long unique test term for library encryption";
        var db = new Store(path, Feeds.Defaults);
        var source = db.Sources().First();
        var now = DateTimeOffset.UtcNow;
        var item = new Story("https://example.org/privacy", marker, marker, source.Name, source.Url, now, now, []);
        db.Ingest(new FetchResult(source, [item]));
        var candidate = FeedReviewChecks.Candidate(now) with { Name=marker };
        db.RecordCandidates([candidate]);
        db.DismissCandidate(candidate.Url,true);
        db.Ingest(new(source with { Error="Unavailable", Checked=now },[]));
        db.SaveSettings(new Preferences { WatchTerms = [marker], LastDiscovery=now, DiscoveryCursor=12, DiscoverFeeds=false });
        db.SaveCategory(0, "A test category", 1);
        db.Backup(legacy);

        static bool Contains(string file)
        {
            if (!File.Exists(file)) return false;
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var testBytes = new byte[input.Length];
            input.ReadExactly(testBytes);
            return testBytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(marker)) >= 0;
        }
        check(!db.IsEncrypted && !db.Recovery().Enabled && db.Recovery().FreeBytes > db.Recovery().RequiredBytes,
            "local protection is opt-in and reports disk headroom");
        bool Rejected(Action action)
        {
            try { action(); return false; }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or InvalidOperationException or IOException)
            {
                return true;
            }
        }
        check(Rejected(() => db.EnableEncryption(mobile, "weak")) && !db.IsEncrypted && !File.Exists(mobile),
            "failed encryption leaves working database intact");
        db.EnableEncryption(mobile, secret);
        check(db.IsEncrypted && Store.NeedsPassword(mobile) && !Contains(mobile) &&
            !Contains(path) && File.Exists(path + ".dpapi"), "encrypted activation and verified portable backup");
        check(db.Candidates() is [{ Status:"dismissed", Name:marker }] && db.FeedFailures().Single().Error=="Unavailable",
            "encryption migration preserves dismissals and source failure counts");
        db.DismissCandidate(candidate.Url,false);
        db.Ingest(new(source with { Checked=now.AddMinutes(1) },[]));
        db.SaveSettings(new Preferences { WatchTerms = [marker, "After protection"] });
        check(!Contains(path) && !Contains(path + "-wal") && !Contains(path + ".dpapi"),
            "protected database and WAL contain no test marker");
        check(Rejected(() => db.Backup(legacy)), "plaintext export blocked for encrypted library");
        SqliteConnection.ClearAllPools();
        db = new Store(path, []);
        check(db.IsEncrypted && db.Settings().WatchTerms.Length == 2 && db.Stories().Single().Title == marker &&
            db.Workspace().Categories.Single().Name == "A test category", "encrypted SQLite reopens with original Windows identity");
        check(Rejected(() => db.RestoreBackup(mobile, secret + "wrong")) && db.Settings().WatchTerms.Length == 2,
            "wrong password leaves data intact");
        var changed = File.ReadAllBytes(mobile);
        changed[^1] ^= 1;
        var corrupt = Path.Combine(folder, "corrupt.swb");
        File.WriteAllBytes(corrupt, changed);
        check(Rejected(() => db.RestoreBackup(corrupt, secret)) && db.Settings().WatchTerms.Length == 2,
            "modified ciphertext refused before restore");
        var safety = db.RestoreBackup(mobile, secret);
        check(safety.EndsWith(".swr") && db.Settings().WatchTerms.Single() == marker && db.IsEncrypted,
            "password restore preserves local encryption and protects safety copy");
        check(db.Candidates() is [{ Status:"dismissed", Headlines:["A headline"] }] &&
            db.FeedFailures() is [{ Failures:1 }] && db.Settings() is { DiscoveryCursor:12,DiscoverFeeds:false } &&
            db.Settings().LastDiscovery==now, "portable backup retains feed review, scheduling and health records");
        db.RestoreBackup(safety);
        check(db.Settings().WatchTerms.Length == 2, "local protected safety copy restores earlier state");
        check(db.Candidates() is [{ Status:"weak" }] && db.FeedFailures().Length==0,
            "protected safety copy rolls back restored feed decisions and failure history");
        db.RestoreBackup(legacy);
        check(db.IsEncrypted && db.Settings().WatchTerms.Single() == marker && !Contains(path),
            "legacy restore stays encrypted");
        db.SetDailyRecovery(true);
        var local = db.CreateRecovery();
        check(!Store.NeedsPassword(local) && db.Recovery() is { Enabled: true, Count: 1, Last: not null },
            "user-bound automatic copy passes restore rehearsal");
        var userCopy = Path.Combine(db.RecoveryFolder, "automatic-mine.swr");
        File.Copy(local, userCopy);
        for (int i = 0; i < 8; i++) local = db.CreateRecovery();
        check(db.Recovery().Count == 7 && File.Exists(userCopy) && File.Exists(local), "rotation prunes only generated copies");
        db.SetDailyRecovery(false);
        check(!db.Recovery().Enabled && db.Recovery().Count == 7, "disabling recovery retains prior snapshots");
        var destination = new Store(Path.Combine(folder, "other.sqlite"), []);
        destination.RestoreBackup(mobile, secret);
        check(destination.Settings().WatchTerms.Single() == marker && !destination.IsEncrypted, "password backup portable across libraries");
        SqliteConnection.ClearAllPools();
        File.Move(path + ".dpapi", path + ".dpapi.pending");
        check(new Store(path, []).IsEncrypted && File.Exists(path + ".dpapi"), "interrupted activation recovers pending key");
    }
}
