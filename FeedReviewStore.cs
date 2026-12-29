using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace SignalWatch;

public sealed partial class Store
{
    private const int ActiveCandidateLimit = 400;
    private const int DismissedCandidateLimit = 1_000;

    private static void CreateFeedReview(SqliteCommand cmd)
    {
        cmd.CommandText = """
            CREATE TABLE feed_candidates(
                url TEXT NOT NULL, origin TEXT NOT NULL, name TEXT NOT NULL, category TEXT NOT NULL,
                quality INTEGER NOT NULL, entries INTEGER NOT NULL, latest INTEGER, status TEXT NOT NULL,
                reason TEXT NOT NULL, headlines TEXT NOT NULL, checked_at INTEGER NOT NULL,
                fingerprints TEXT NOT NULL, updated_at INTEGER NOT NULL, url_key TEXT NOT NULL PRIMARY KEY);
            CREATE TABLE feed_failures(
                url TEXT NOT NULL PRIMARY KEY REFERENCES sources(url) ON DELETE CASCADE,
                failures INTEGER NOT NULL, since INTEGER NOT NULL, last_check INTEGER NOT NULL);
            PRAGMA user_version=4;
            """;
        cmd.ExecuteNonQuery();
    }

    private static HashSet<string> KnownFeeds(SqliteConnection db, SqliteTransaction tx, out int count,
        bool forDiscovery = false)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT url FROM sources";
        var known = new HashSet<string>(StringComparer.Ordinal);
        count = 0;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            count++;
            var url = reader.GetString(0);
            known.Add(forDiscovery ? FeedEvaluation.Key(url) : new Uri(url).AbsoluteUri);
        }
        return known;
    }

    private static void RemovePendingCandidate(SqliteConnection db, SqliteTransaction tx, string url)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM feed_candidates WHERE url_key=$key AND status<>'dismissed'";
        cmd.Parameters.AddWithValue("$key", FeedEvaluation.Key(url));
        cmd.ExecuteNonQuery();
    }

    private static bool UnsafeFeedCharacter(char value) =>
        char.IsControl(value) || value is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069';

    private static bool FeedText(string? text, int limit) => !string.IsNullOrWhiteSpace(text) &&
        text.Length <= limit && !text.Any(UnsafeFeedCharacter);

    private static bool ValidCandidate(FeedCandidate candidate)
    {
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);
        return Feeds.DiscoveryUrl(candidate.Url) && Feeds.DiscoveryUrl(candidate.Origin) &&
            Feeds.SamePublisher(new Uri(candidate.Origin), new Uri(candidate.Url)) &&
            FeedText(candidate.Name, 80) && FeedText(candidate.Group, 50) && FeedText(candidate.Reason, 240) &&
            candidate.Quality is >= 0 and <= 100 && candidate.Entries is >= 0 and <= 1000 &&
            candidate.Status is "ready" or "duplicate" or "weak" or "blocked" or "dismissed" &&
            candidate.Checked <= tomorrow && !(candidate.Latest > tomorrow) &&
            candidate.Headlines is { Length: <= 3 } && candidate.Headlines.All(h => FeedText(h, 320)) &&
            candidate.Fingerprints is { Length: <= 40 } && candidate.Fingerprints.All(f =>
                f is { Length: 64 } && f.All(char.IsAsciiHexDigitUpper));
    }

    // Use the same limits when importing untrusted backup rows as on discovery.
    private static FeedCandidate ReadCandidate(object[] row)
    {
        Require(row is [string, string, string, string, long, long, long or DBNull, string, string,
            string { Length: <= 6144 }, long, string { Length: <= 4096 }, long, string]);
        var item = new FeedCandidate((string)row[0], (string)row[1], (string)row[2], (string)row[3],
            checked((int)(long)row[4]), checked((int)(long)row[5]), row[6] is long latest ? Utc(latest) : null,
            (string)row[7], (string)row[8], JsonSerializer.Deserialize<string[]>((string)row[9])!,
            Utc((long)row[10]), JsonSerializer.Deserialize<string[]>((string)row[11])!);
        Require(ValidCandidate(item) && (string)row[13] == FeedEvaluation.Key(item.Url) &&
            Utc((long)row[12]) <= DateTimeOffset.UtcNow.AddDays(1));
        return item;
    }

    private static void CheckFeedReview(SqliteCommand cmd)
    {
        cmd.CommandText = """
            SELECT count(*) FILTER (WHERE status<>'dismissed'), count(*) FILTER (WHERE status='dismissed')
            FROM feed_candidates
            """;
        using (var counts = cmd.ExecuteReader())
            Require(counts.Read() && counts.GetInt64(0) <= ActiveCandidateLimit && counts.GetInt64(1) <= DismissedCandidateLimit);
        cmd.CommandText = """
            SELECT s.error, s.checked_at, f.last_check FROM feed_failures f LEFT JOIN sources s ON s.url=f.url
            """;
        using var rows = cmd.ExecuteReader();
        while (rows.Read())
            Require(rows[0] is string error && FeedText(error, 240) && rows[1] is long at && at == rows.GetInt64(2));
    }

    public FeedCandidate[] Candidates()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT * FROM feed_candidates
            ORDER BY status='dismissed', status='ready' DESC, quality DESC, checked_at DESC, url
            """;
        using var rows = cmd.ExecuteReader();
        var row = new object[rows.FieldCount];
        List<FeedCandidate> items = [];
        while (rows.Read())
        {
            rows.GetValues(row);
            items.Add(ReadCandidate(row));
        }
        return items.ToArray();
    }

    public void RecordCandidates(IReadOnlyList<FeedCandidate> items)
    {
        if (items.Count == 0) return;
        using var db = Open();
        using var tx = db.BeginTransaction();
        var known = KnownFeeds(db, tx, out _, forDiscovery: true);
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO feed_candidates VALUES(
                $url,$origin,$name,$group,$quality,$entries,$latest,$status,$reason,$headlines,$checked,$hashes,$updated,$key)
            ON CONFLICT(url_key) DO UPDATE SET
                url=excluded.url, origin=excluded.origin, name=excluded.name, category=excluded.category, quality=excluded.quality,
                entries=excluded.entries, latest=excluded.latest, status=excluded.status, reason=excluded.reason,
                headlines=excluded.headlines, checked_at=excluded.checked_at, fingerprints=excluded.fingerprints,
                updated_at=excluded.updated_at
            WHERE feed_candidates.status<>'dismissed' AND feed_candidates.checked_at<=excluded.checked_at
                AND (feed_candidates.url=excluded.url OR (feed_candidates.status<>'ready' AND excluded.status='ready'))
            """;
        var updated = DateTimeOffset.UtcNow.UtcTicks;
        foreach (var item in items)
        {
            if (!ValidCandidate(item)) throw new ArgumentException("Invalid feed review data.");
            var key = FeedEvaluation.Key(item.Url);
            if (known.Contains(key)) continue;
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("$url", item.Url);
            cmd.Parameters.AddWithValue("$origin", item.Origin);
            cmd.Parameters.AddWithValue("$name", item.Name);
            cmd.Parameters.AddWithValue("$group", item.Group);
            cmd.Parameters.AddWithValue("$quality", item.Quality);
            cmd.Parameters.AddWithValue("$entries", item.Entries);
            cmd.Parameters.AddWithValue("$latest", Value(item.Latest?.UtcTicks));
            cmd.Parameters.AddWithValue("$status", item.Status);
            cmd.Parameters.AddWithValue("$reason", item.Reason);
            cmd.Parameters.AddWithValue("$headlines", JsonSerializer.Serialize(item.Headlines));
            cmd.Parameters.AddWithValue("$checked", item.Checked.UtcTicks);
            cmd.Parameters.AddWithValue("$hashes", JsonSerializer.Serialize(item.Fingerprints));
            cmd.Parameters.AddWithValue("$updated", updated);
            cmd.Parameters.AddWithValue("$key", key);
            cmd.ExecuteNonQuery();
        }
        TrimReviewQueue(cmd);
        tx.Commit();
    }

    private static void TrimReviewQueue(SqliteCommand cmd)
    {
        // Pruning fresh discoveries must never displace a dismissal.
        cmd.Parameters.Clear();
        cmd.CommandText = """
            DELETE FROM feed_candidates WHERE rowid IN (
                SELECT rowid FROM feed_candidates WHERE status<>'dismissed'
                ORDER BY updated_at DESC,status='ready' DESC,checked_at DESC,rowid DESC LIMIT -1 OFFSET $active);
            DELETE FROM feed_candidates WHERE rowid IN (
                SELECT rowid FROM feed_candidates WHERE status='dismissed'
                ORDER BY updated_at DESC,rowid DESC LIMIT -1 OFFSET $dismissed);
            """;
        cmd.Parameters.AddWithValue("$active", ActiveCandidateLimit);
        cmd.Parameters.AddWithValue("$dismissed", DismissedCandidateLimit);
        cmd.ExecuteNonQuery();
    }

    public void DismissCandidate(string url, bool dismiss)
    {
        if (!Feeds.DiscoveryUrl(url)) throw new ArgumentException("Invalid feed address.");
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE feed_candidates SET status=$status, reason=$reason, updated_at=$now
            WHERE url=$url AND (status='dismissed')<>$dismiss
            """;
        cmd.Parameters.AddWithValue("$url", url);
        cmd.Parameters.AddWithValue("$dismiss", dismiss);
        cmd.Parameters.AddWithValue("$status", dismiss ? "dismissed" : "weak");
        cmd.Parameters.AddWithValue("$reason", dismiss ? "Dismissed by you." : "Check this feed again before approving it.");
        cmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.UtcTicks);
        if (cmd.ExecuteNonQuery() != 0) TrimReviewQueue(cmd);
        tx.Commit();
    }

    public bool ApproveCandidate(FeedCandidate verified, string? replaceUrl = null)
    {
        if (verified.Status != "ready" || !ValidCandidate(verified)) return false;
        using var db = Open();
        using var tx = db.BeginTransaction();
        var known = KnownFeeds(db, tx, out var count, forDiscovery: true);
        if (known.Contains(FeedEvaluation.Key(verified.Url)) || count >= 2_000) return false;
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        // A later evaluation or another action may have won the race during the recheck.
        // An early return rolls back every change, including a proposed replacement.
        cmd.CommandText = """
            DELETE FROM feed_candidates
            WHERE url=$url AND status='ready' AND origin=$origin AND checked_at<=$checked
            """;
        cmd.Parameters.AddWithValue("$url", verified.Url);
        cmd.Parameters.AddWithValue("$origin", verified.Origin);
        cmd.Parameters.AddWithValue("$checked", verified.Checked.UtcTicks);
        if (cmd.ExecuteNonQuery() != 1) return false;
        if (replaceUrl != null)
        {
            cmd.CommandText = "UPDATE sources SET enabled=0 WHERE url=$old AND enabled=1 AND length(error)>0";
            cmd.Parameters.AddWithValue("$old", replaceUrl);
            if (cmd.ExecuteNonQuery() != 1) return false;
        }
        cmd.CommandText = "INSERT INTO sources(url,name,category,enabled,item_count) VALUES($url,$name,$group,1,0)";
        cmd.Parameters.AddWithValue("$name", verified.Name);
        cmd.Parameters.AddWithValue("$group", verified.Group);
        cmd.ExecuteNonQuery();
        tx.Commit();
        return true;
    }

    private static Source CheckedSource(Source source)
    {
        if (source.Error == null) return source;
        var error = new string(source.Error.Take(240).Select(c => UnsafeFeedCharacter(c) ? ' ' : c).ToArray()).Trim();
        if (error.Length > 0 && char.IsHighSurrogate(error[^1])) error = error[..^1];
        return source with { Checked = source.Checked ?? DateTimeOffset.UtcNow, Error = error.Length == 0 ? "Feed check failed." : error };
    }

    private static void RecordFeedHealth(SqliteConnection db, SqliteTransaction tx, Source source)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$url", source.Url);
        if (source.Error == null)
            cmd.CommandText = "DELETE FROM feed_failures WHERE url=$url";
        else
        {
            cmd.CommandText = """
                INSERT INTO feed_failures(url,failures,since,last_check) VALUES($url,1,$at,$at)
                ON CONFLICT(url) DO UPDATE SET
                    failures=min(failures+1,2147483647), last_check=excluded.last_check
                WHERE excluded.last_check>feed_failures.last_check
                """;
            cmd.Parameters.AddWithValue("$at", source.Checked!.Value.UtcTicks);
        }
        cmd.ExecuteNonQuery();
    }

    public FeedFailure[] FeedFailures()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT f.url, failures, since, last_check, error
            FROM feed_failures f JOIN sources s ON s.url=f.url WHERE s.enabled=1
            ORDER BY failures DESC, last_check DESC, f.url
            """;
        using var rows = cmd.ExecuteReader();
        List<FeedFailure> failures = [];
        while (rows.Read())
            failures.Add(new(rows.GetString(0), rows.GetInt32(1), Utc(rows.GetInt64(2)), Utc(rows.GetInt64(3)), rows.GetString(4)));
        return failures.ToArray();
    }

    public Dictionary<string, string> FeedFingerprints()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        // Read the newest articles only, without expanding summaries or loading retained favorites.
        cmd.CommandText = """
            SELECT url,title,publisher,source_url,published,collected
            FROM stories ORDER BY published DESC,id DESC LIMIT 5000
            """;
        using var rows = cmd.ExecuteReader();
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        while (rows.Read())
        {
            var story = new Story(rows.GetString(0), rows.GetString(1), "", rows.GetString(2), rows.GetString(3),
                Utc(rows.GetInt64(4)), Utc(rows.GetInt64(5)), []);
            foreach (var key in FeedEvaluation.Fingerprints(story)) keys.TryAdd(key, story.Publisher);
        }
        return keys;
    }
}
