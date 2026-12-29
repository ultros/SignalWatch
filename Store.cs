using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace SignalWatch;

/// <summary>One private SQLite connection per operation. Dates are UTC ticks.</summary>
public sealed partial class Store
{
    private readonly string path;
    private string connectionString;
    public bool IsEncrypted { get; private set; }

    public Store(string dbPath, IReadOnlyList<Source> defaults, bool encryptNew = false)
    {
        path = Path.GetFullPath(dbPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (encryptNew && !File.Exists(path) && !File.Exists(KeyFile(path)))
            InitializeKey(path);
        if (encryptNew && !File.Exists(KeyFile(path)) && new FileInfo(path) is { Exists:true,Length:0 })
            throw new InvalidDataException("An empty library was found. Preserve this file and check your recovery copies.");
        connectionString = OpenLibrary(path);
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode=WAL";
        cmd.ExecuteScalar();

        using var tx = db.BeginTransaction();
        cmd.Transaction = tx;
        cmd.CommandText = "PRAGMA user_version";
        var version = Convert.ToInt32(cmd.ExecuteScalar());
        if (version > 3) throw new InvalidDataException("This database requires a newer version of SignalWatch.");
        if (version == 0)
        {
            cmd.CommandText = BaseSchema;
            cmd.ExecuteNonQuery();
            // Seed only once. Removing a built-in feed must survive a restart.
            foreach (var source in defaults) SaveSource(db, tx, source);
        }
        if (version < 2) CreateWorkspace(cmd);
        if (version < 3) CreateHistory(cmd);
        tx.Commit();
    }

    private const string BaseSchema = """
                CREATE TABLE sources(
                    url TEXT PRIMARY KEY, name TEXT NOT NULL, category TEXT NOT NULL, enabled INTEGER NOT NULL,
                    etag TEXT, modified INTEGER, checked_at INTEGER, error TEXT, item_count INTEGER NOT NULL);
                CREATE TABLE stories(
                    id INTEGER PRIMARY KEY, url TEXT NOT NULL UNIQUE, title TEXT NOT NULL,
                    summary_br BLOB NOT NULL, publisher TEXT NOT NULL, source_url TEXT NOT NULL,
                    published INTEGER NOT NULL, collected INTEGER NOT NULL, profiles TEXT NOT NULL,
                    vote INTEGER NOT NULL CHECK(vote IN (-1,0,1)), saved INTEGER NOT NULL, seen INTEGER NOT NULL);
                CREATE INDEX stories_newest ON stories(published DESC, id DESC);
                CREATE INDEX stories_kept ON stories(id) WHERE saved=1 OR vote<>0;
                CREATE TABLE preferences(id INTEGER PRIMARY KEY CHECK(id=1), json TEXT NOT NULL);
                CREATE TABLE notices(
                    url TEXT NOT NULL, title TEXT NOT NULL, topic TEXT NOT NULL, time INTEGER NOT NULL,
                    score INTEGER NOT NULL);
                CREATE INDEX notices_newest ON notices(time DESC);
                PRAGMA user_version=1;
                """;

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(connectionString);
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "PRAGMA trusted_schema=OFF; PRAGMA temp_store=MEMORY";
            cmd.ExecuteNonQuery();
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    private static DateTimeOffset Utc(long ticks) => new(ticks, TimeSpan.Zero);
    private static object Value(object? value) => value ?? DBNull.Value;

    public IReadOnlyList<Source> Sources()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            WITH ranked AS (
                SELECT source_url, published, collected,
                    row_number() OVER (PARTITION BY source_url ORDER BY published DESC) AS n
                FROM stories
            ), health AS (
                SELECT source_url,max(published) AS latest,max(collected) AS arrival,
                    CAST((max(published)-min(published) FILTER (WHERE n<=12))*3.0 /
                        max(1,min(12,count(*))-1)/864000000000 AS INTEGER) AS cadence
                FROM ranked GROUP BY source_url
            )
            SELECT name,url,category,enabled,etag,modified,checked_at,error,item_count,latest,arrival,cadence
            FROM sources LEFT JOIN health ON health.source_url=sources.url
            ORDER BY category COLLATE NOCASE,name COLLATE NOCASE
            """;
        using var r = cmd.ExecuteReader();
        List<Source> result = [];
        while (r.Read())
            result.Add(new Source(r.GetString(0), r.GetString(1), r.GetString(2), r.GetBoolean(3),
                r.IsDBNull(4) ? null : r.GetString(4), r.IsDBNull(5) ? null : Utc(r.GetInt64(5)),
                r.IsDBNull(6) ? null : Utc(r.GetInt64(6)), r.IsDBNull(7) ? null : r.GetString(7), r.GetInt32(8),
                r.IsDBNull(9) ? null : Utc(r.GetInt64(9)), r.IsDBNull(10) ? null : Utc(r.GetInt64(10)),
                r.IsDBNull(11) ? 7 : Math.Clamp(r.GetInt32(11), 3, 30)));
        return result;
    }

    // Existing names, enabled states and HTTP validators belong to the user.
    // Reject an entire oversized selection to keep the library restorable.
    public HashSet<string> AddMissingSources(IReadOnlyList<Source> selection)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT url FROM sources";
        var known = new HashSet<string>(StringComparer.Ordinal);
        var count = 0;
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                count++;
                known.Add(new Uri(reader.GetString(0)).AbsoluteUri);
            }
        }
        var added = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in selection)
        {
            if (!Feeds.ValidUrl(source.Url)) throw new ArgumentException("Invalid public feed address.");
            if (!known.Add(new Uri(source.Url).AbsoluteUri)) continue;
            if (++count > 2000) throw new ArgumentException("This selection would exceed the 2,000 feed limit.");
            SaveSource(db, tx, source);
            added.Add(source.Url);
        }
        tx.Commit();
        return added;
    }

    public void SaveSource(Source source)
    {
        using var db = Open();
        SaveSource(db, null, source);
    }

    private static void SaveSource(SqliteConnection db, SqliteTransaction? tx, Source source)
    {
        // User edits must not roll back the latest check or conditional request headers.
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO sources(url,name,category,enabled,etag,modified,checked_at,error,item_count)
            VALUES ($url,$name,$category,$enabled,$etag,$modified,$checked,$error,$count)
            ON CONFLICT(url) DO UPDATE SET name=excluded.name,category=excluded.category,enabled=excluded.enabled
            """;
        SetStatusParameters(cmd, source);
        cmd.Parameters.AddWithValue("$name", source.Name);
        cmd.Parameters.AddWithValue("$category", source.Group);
        cmd.Parameters.AddWithValue("$enabled", source.Enabled);
        cmd.ExecuteNonQuery();
    }

    private static void SetStatusParameters(SqliteCommand cmd, Source source)
    {
        cmd.Parameters.AddWithValue("$url", source.Url);
        cmd.Parameters.AddWithValue("$etag", Value(source.ETag));
        cmd.Parameters.AddWithValue("$modified", Value(source.Modified?.UtcTicks));
        cmd.Parameters.AddWithValue("$checked", Value(source.Checked?.UtcTicks));
        cmd.Parameters.AddWithValue("$error", Value(source.Error));
        cmd.Parameters.AddWithValue("$count", source.Count);
    }

    public void RemoveSource(string url)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM sources WHERE url=$url";
        cmd.Parameters.AddWithValue("$url", url);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<Story> Ingest(FetchResult result)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var status = db.CreateCommand();
        status.Transaction = tx;
        status.CommandText = """
            UPDATE sources SET etag=$etag,modified=$modified,checked_at=$checked,error=$error,item_count=$count
            WHERE url=$url AND enabled=1 AND (checked_at IS NULL OR $checked IS NULL OR checked_at <= $checked)
            """;
        SetStatusParameters(status, result.Source);
        // A background request may have completed after the feed was deleted or disabled.
        if (status.ExecuteNonQuery() == 0) return [];

        using var add = db.CreateCommand();
        add.Transaction = tx;
        add.CommandText = """
            INSERT INTO stories(url,title,summary_br,publisher,source_url,published,collected,profiles,vote,saved,seen)
            VALUES ($url,$title,$summary,$publisher,$source,$published,$collected,$profiles,$vote,$saved,$seen)
            ON CONFLICT(url) DO NOTHING
            """;
        var url = add.Parameters.Add("$url", SqliteType.Text);
        var title = add.Parameters.Add("$title", SqliteType.Text);
        var summary = add.Parameters.Add("$summary", SqliteType.Blob);
        var publisher = add.Parameters.Add("$publisher", SqliteType.Text);
        var source = add.Parameters.Add("$source", SqliteType.Text);
        var published = add.Parameters.Add("$published", SqliteType.Integer);
        var collected = add.Parameters.Add("$collected", SqliteType.Integer);
        var profiles = add.Parameters.Add("$profiles", SqliteType.Text);
        var vote = add.Parameters.Add("$vote", SqliteType.Integer);
        var saved = add.Parameters.Add("$saved", SqliteType.Integer);
        var seen = add.Parameters.Add("$seen", SqliteType.Integer);

        using var enrich = db.CreateCommand();
        enrich.Transaction = tx;
        enrich.CommandText = """
            UPDATE stories SET profiles=$profiles WHERE url=$url AND source_url=$source AND profiles='[]'
            """;
        enrich.Parameters.Add("$profiles", SqliteType.Text);
        enrich.Parameters.Add("$url", SqliteType.Text);
        enrich.Parameters.AddWithValue("$source", result.Source.Url);

        List<Story> inserted = [];
        foreach (var item in result.Stories)
        {
            url.Value = item.Url;
            title.Value = item.Title;
            summary.Value = Compress(item.Summary);
            publisher.Value = item.Publisher;
            source.Value = item.SourceUrl;
            published.Value = item.Published.UtcTicks;
            collected.Value = item.Collected.UtcTicks;
            profiles.Value = JsonSerializer.Serialize(item.Profiles);
            vote.Value = item.Vote;
            saved.Value = item.Saved;
            seen.Value = item.Seen;
            if (add.ExecuteNonQuery() == 1) inserted.Add(item);
            else if (!RecordRevision(db, tx, item) && item.Profiles.Length > 0)
            {
                enrich.Parameters["$profiles"].Value = profiles.Value;
                enrich.Parameters["$url"].Value = item.Url;
                enrich.ExecuteNonQuery();
            }
        }
        tx.Commit();
        return inserted;
    }

    private const int SummaryByteLimit = 16 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static byte[] Compress(string text)
    {
        if (Encoding.UTF8.GetByteCount(text) > SummaryByteLimit)
            throw new InvalidDataException("The story summary exceeds the storage limit.");
        using var buffer = new MemoryStream();
        using (var stream = new BrotliStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
            stream.Write(Encoding.UTF8.GetBytes(text));
        return buffer.ToArray();
    }

    private static string Expand(byte[] bytes)
    {
        // Summaries from the collector are limited to 1,600 characters. Leave
        // room for multibyte text, but never grow a buffer from compressed data.
        Span<byte> buffer = stackalloc byte[SummaryByteLimit];
        using var decoder = new BrotliDecoder();
        if (decoder.Decompress(bytes, buffer, out var used, out var written) != System.Buffers.OperationStatus.Done ||
            used != bytes.Length)
            throw new InvalidDataException("A compressed story summary is invalid or too large.");
        return StrictUtf8.GetString(buffer[..written]);
    }

    public IReadOnlyList<Story> Stories(int limit = 5000) => ReadStories(limit, null);
    public IReadOnlyList<Story> StoriesAt(DateTimeOffset cutoff) => ReadStories(5000, cutoff);

    private IReadOnlyList<Story> ReadStories(int limit, DateTimeOffset? cutoff)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        // Keep the user's library and all learning examples in the working set.
        cmd.CommandText = cutoff.HasValue ? ReplaySql : """
            WITH selected(id) AS (
                SELECT id FROM (SELECT id FROM stories ORDER BY published DESC,id DESC LIMIT $limit)
                UNION SELECT id FROM stories WHERE saved=1 OR vote<>0
                UNION SELECT story_id FROM workspace_stories WHERE membership=1
            )
            SELECT url,s.title,s.summary_br,publisher,source_url,s.published,collected,s.profiles,vote,saved,seen,
                a.rated_at, CASE WHEN v.reviewed=0 THEN v.kind END, v.observed
            FROM stories s LEFT JOIN rating_times a ON a.story_id=s.id
            LEFT JOIN revisions v ON v.story_id=s.id AND v.observed=(
                SELECT max(observed) FROM revisions WHERE story_id=s.id)
            WHERE s.id IN selected ORDER BY s.published DESC,s.id DESC
            """;
        if (cutoff != null) cmd.Parameters.AddWithValue("$at", cutoff.Value.UtcTicks);
        cmd.Parameters.AddWithValue("$limit", Math.Max(0, limit));
        using var r = cmd.ExecuteReader();
        List<Story> result = [];
        while (r.Read())
            result.Add(new Story(r.GetString(0), r.GetString(1), Expand((byte[])r[2]), r.GetString(3), r.GetString(4),
                Utc(r.GetInt64(5)), Utc(r.GetInt64(6)), JsonSerializer.Deserialize<string[]>(r.GetString(7)) ?? [],
                r.GetInt32(8), r.GetBoolean(9), r.GetBoolean(10), r.IsDBNull(11) ? null : Utc(r.GetInt64(11)),
                r.IsDBNull(12) ? null : r.GetString(12), r.IsDBNull(13) ? null : Utc(r.GetInt64(13))));
        return result;
    }

    public void Feedback(string url, int? vote = null, bool? saved = null, bool? seen = null)
    {
        if (vote is < -1 or > 1) throw new ArgumentOutOfRangeException(nameof(vote));
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE stories SET vote=coalesce($vote,vote),saved=coalesce($saved,saved),seen=coalesce($seen,seen)
            WHERE url=$url
            """;
        cmd.Parameters.AddWithValue("$url", url);
        cmd.Parameters.AddWithValue("$vote", Value(vote));
        cmd.Parameters.AddWithValue("$saved", Value(saved));
        cmd.Parameters.AddWithValue("$seen", Value(seen));
        cmd.ExecuteNonQuery();
        if (vote != null)
        {
            cmd.CommandText = vote == 0 ? "DELETE FROM rating_times WHERE story_id=(SELECT id FROM stories WHERE url=$url)" :
                "INSERT OR REPLACE INTO rating_times SELECT id,$time FROM stories WHERE url=$url";
            cmd.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.UtcTicks);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public Preferences Settings()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT json FROM preferences WHERE id=1";
        return cmd.ExecuteScalar() is string data ? JsonSerializer.Deserialize<Preferences>(data) ?? new() : new();
    }

    public void SaveSettings(Preferences settings)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO preferences(id,json) VALUES (1,$json)";
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(settings));
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<Notice> Notices()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT url,title,topic,time,score FROM notices ORDER BY time DESC,rowid DESC";
        using var r = cmd.ExecuteReader();
        List<Notice> result = [];
        while (r.Read())
            result.Add(new Notice(r.GetString(0), r.GetString(1), r.GetString(2), Utc(r.GetInt64(3)), r.GetInt32(4)));
        return result;
    }

    public void AddNotice(Notice notice)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO notices(url,title,topic,time,score) VALUES ($url,$title,$topic,$time,$score)";
        cmd.Parameters.AddWithValue("$url", notice.Url);
        cmd.Parameters.AddWithValue("$title", notice.Title);
        cmd.Parameters.AddWithValue("$topic", notice.Topic);
        cmd.Parameters.AddWithValue("$time", notice.Time.UtcTicks);
        cmd.Parameters.AddWithValue("$score", notice.Score);
        cmd.ExecuteNonQuery();
    }

    public void Maintain()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            DELETE FROM stories WHERE published<$cutoff AND collected<$cutoff AND vote=0 AND saved=0
              AND NOT EXISTS (SELECT 1 FROM workspace_stories WHERE story_id=stories.id AND membership=1);
            DELETE FROM notices WHERE time<$cutoff;
            PRAGMA optimize;
            PRAGMA wal_checkpoint(PASSIVE);
            """;
        cmd.Parameters.AddWithValue("$cutoff", DateTimeOffset.UtcNow.AddDays(-120).UtcTicks);
        cmd.ExecuteNonQuery();
    }

    public void Backup(string gzipPath)
    {
        if (IsEncrypted) throw new InvalidOperationException("Use Password backup for an encrypted library.");
        WriteBackup(gzipPath, safety: false);
    }

    private void WriteBackup(string gzipPath, bool safety)
    {
        var target = Path.GetFullPath(gzipPath);
        if (new[] { path, path + "-wal", path + "-shm", path + "-journal" }.Contains(target, StringComparer.OrdinalIgnoreCase))
            throw new IOException("Select a backup file separate from the active database.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var snapshot = Path.Combine(Path.GetDirectoryName(path)!, $".backup-{Guid.NewGuid():N}.sqlite");
        var partial = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var createdPartial = false;
        using (new FileStream(snapshot, FileMode.CreateNew)) { }
        try
        {
            // Copy committed pages including the live WAL, then release SQLite before compression.
            using (var db = Open())
            using (var copy = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = snapshot, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()))
            {
                copy.Open();
                db.BackupDatabase(copy);
            }
            using (var input = File.OpenRead(snapshot))
            using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                createdPartial = true;
                if (safety && input.Length > BackupLimit)
                    throw new InvalidDataException("The current library is too large to create a restorable safety backup.");
                using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
                    input.CopyTo(gzip);
                if (safety && output.Length > BackupLimit)
                    throw new InvalidDataException("The safety backup exceeds the restore size limit.");
                output.Flush(flushToDisk: true);
            }
            File.Move(partial, target, overwrite: !safety);
            createdPartial = false;
        }
        finally
        {
            File.Delete(snapshot);
            if (createdPartial) File.Delete(partial);
        }
    }
}
