using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace SignalWatch;

public sealed partial class Store
{
    private const int BackupLimit = 512 * 1024 * 1024;
    // Ordered so that parent keys are present before dependent records.
    private static readonly (string Name, int Limit, int Version)[] RestoreTables =
    [
        ("sources", 2_000, 1), ("stories", 500_000, 1), ("notices", 20_000, 1),
        ("workspace_categories", 2_000, 2), ("workspace_terms", 20_000, 2), ("workspace_stories", 100_000, 2),
        ("revisions", 500_000, 3), ("rating_times", 50_000, 3),
        ("feed_candidates", ActiveCandidateLimit + DismissedCandidateLimit, 4), ("feed_failures", 2_000, 4)
    ];

    /// <summary>
    /// Restores a v1–v4 snapshot, returning the absolute path of the rollback backup.
    /// Stop background work before calling and reload all caches on success.
    /// </summary>
    public string RestoreBackup(string gzipPath, string? password = null)
    {
        var directory = Path.GetDirectoryName(path)!;
        var safety = Path.Combine(directory, $"SignalWatch-before-restore-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        var deadline = Environment.TickCount64 + 120_000;
        EnsureSpace(path, 3);
        try
        {
            using var source = ReadArchive(gzipPath, password, deadline, out var protectedFile);
            var sealSafety = IsEncrypted || protectedFile;
            safety += sealSafety ? ".swr" : ".sqlite.gz";
            var version = CheckArchive(source, deadline);
            var settings = ReadPreferences(source);
            var autoStart = Settings().AutoStart;
            using var live = Open();
            using var tx = live.BeginTransaction();
            using var cmd = live.CreateCommand();
            cmd.Transaction = tx;
            // Refuse to replace a library that would exceed the row limits
            // when trying to roll back from the safety copy.
            foreach (var (table, limit, _) in RestoreTables)
            {
                cmd.CommandText = $"SELECT count(*) FROM {table}";
                if (Convert.ToInt64(cmd.ExecuteScalar()) > limit)
                    throw new InvalidDataException("The current library exceeds the safety backup's row limits.");
            }
            CheckRetainedCount(cmd);
            CheckFeedReview(cmd);
            // Only copy validated values. The archive's SQL, indexes, statistics and
            // SQLite pages must never be installed in the running database.
            cmd.CommandText = """
                DELETE FROM feed_candidates;
                DELETE FROM feed_failures;
                DELETE FROM revisions;
                DELETE FROM rating_times;
                DELETE FROM workspace_stories;
                DELETE FROM workspace_terms;
                DELETE FROM workspace_categories;
                DELETE FROM sqlite_sequence WHERE name='workspace_categories';
                DELETE FROM notices;
                DELETE FROM stories;
                DELETE FROM sources;
                DELETE FROM preferences;
                """;
            cmd.ExecuteNonQuery();
            foreach (var (table, limit, since) in RestoreTables)
                if (version >= since) ImportTable(source, cmd, table, limit, deadline);
            cmd.Parameters.Clear();
            CheckRetainedCount(cmd);
            CheckFeedReview(cmd);
            cmd.CommandText = "INSERT INTO preferences(id,json) VALUES(1,$json)";
            // The Windows sign-in preference belongs to this machine.
            cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(settings with { AutoStart = autoStart }));
            cmd.ExecuteNonQuery();

            // A separate reader sees the last committed WAL snapshot. The writer
            // transaction prevents competing writes until the safety copy is complete.
            // Disposing the transaction rolls back any validation, I/O or commit error.
            if (sealSafety) SaveVerified(safety, null, overwrite: false);
            else WriteBackup(safety, safety: true);
            tx.Commit();
            return safety;
        }
        catch (Exception e) when (e is SqliteException or ArgumentException or JsonException or FormatException or OverflowException)
        {
            throw new InvalidDataException("The backup could not be read or restored. The existing library was retained.", e);
        }
    }

    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidDataException("The backup is damaged, unsupported or exceeds the restore limits.");
    }

    private static void CheckRetainedCount(SqliteCommand cmd)
    {
        // Saved, rated and pinned articles bypass the normal 5,000-story
        // working set. Bound that additional work on the next startup too.
        cmd.CommandText = """
            SELECT count(*) FROM (
                SELECT id FROM stories WHERE saved=1 OR vote<>0
                UNION SELECT story_id FROM workspace_stories WHERE membership=1
            )
            """;
        if (Convert.ToInt64(cmd.ExecuteScalar()) > 50_000)
            throw new InvalidDataException("Restore supports up to 50,000 saved, rated or pinned articles.");
    }

    private static void Unpack(Stream input, Stream output, long deadline)
    {
        Require(input.Length is >= 18 and <= BackupLimit);
        // GZipStream can return EOF even for a missing trailer. Check ISIZE
        // independently, and cap actual output regardless of the claimed size.
        Span<byte> trailer = stackalloc byte[4];
        input.Seek(-4, SeekOrigin.End);
        input.ReadExactly(trailer);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(trailer);
        Require(size is >= 512 and <= BackupLimit);
        input.Position = 0;
        using var gzip = new GZipStream(input, CompressionMode.Decompress, leaveOpen: true);
        var buffer = new byte[65536];
        int read;
        while ((read = gzip.Read(buffer)) > 0)
        {
            Require(output.Position + read <= size && Environment.TickCount64 < deadline);
            output.Write(buffer, 0, read);
        }
        Require(output.Position == size);
        output.Flush();
        output.Position = 0;
        Span<byte> header = stackalloc byte[100];
        output.ReadExactly(header);
        Require(header.StartsWith("SQLite format 3\0"u8));
        int page = BinaryPrimitives.ReadUInt16BigEndian(header[16..]);
        if (page == 1) page = 65536;
        var pages = BinaryPrimitives.ReadUInt32BigEndian(header[28..]);
        Require(page >= 512 && (page & (page - 1)) == 0 && (long)page * pages == size);
    }

    private static int CheckArchive(SqliteConnection source, long deadline)
    {
        var handle = source.Handle!;
        raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_LENGTH, 1024 * 1024);
        raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_SQL_LENGTH, 65536);
        raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_COLUMN, 64);
        raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_EXPR_DEPTH, 32);
        raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VDBE_OP, 250_000);
        raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_ATTACHED, 0);
        raw.sqlite3_progress_handler(handle, 10000, _ => Environment.TickCount64 >= deadline ? 1 : 0, null);
        Require(raw.sqlite3_db_config(handle, raw.SQLITE_DBCONFIG_DEFENSIVE, 1, out _) == raw.SQLITE_OK);
        using var cmd = source.CreateCommand();
        cmd.CommandText = "PRAGMA trusted_schema=OFF; PRAGMA query_only=ON; PRAGMA cell_size_check=ON";
        cmd.ExecuteNonQuery();
        cmd.CommandText = "PRAGMA user_version";
        var version = Convert.ToInt32(cmd.ExecuteScalar());
        Require(version is >= 1 and <= SchemaVersion);
        using var reference = new SqliteConnection("Data Source=:memory:;Pooling=False");
        reference.Open();
        using var create = reference.CreateCommand();
        create.CommandText = BaseSchema;
        create.ExecuteNonQuery();
        if (version >= 2) CreateWorkspace(create);
        if (version >= 3) CreateHistory(create);
        if (version >= 4) CreateFeedReview(create);
        Require(Schema(reference).SequenceEqual(Schema(source)));
        cmd.CommandText = "PRAGMA integrity_check(1)";
        Require(cmd.ExecuteScalar() is "ok");
        cmd.CommandText = "PRAGMA foreign_key_check";
        Require(cmd.ExecuteScalar() is null);
        return version;
    }

    private static IEnumerable<(string, string, string, string)> Schema(SqliteConnection db)
    {
        using var cmd = db.CreateCommand();
        // Ignore SQLite's housekeeping tables. Include implicit indexes and
        // reject unexpected tables, views, virtual tables or triggers.
        cmd.CommandText = """
            SELECT type,name,tbl_name,coalesce(sql,'') FROM sqlite_schema
            WHERE NOT (type='table' AND name IN ('sqlite_stat1','sqlite_stat4','sqlite_sequence'))
            ORDER BY name LIMIT 64
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            yield return (reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3).Replace("\r\n", "\n"));
    }

    private static Preferences ReadPreferences(SqliteConnection source, SqliteTransaction? sourceTx = null)
    {
        using var cmd = source.CreateCommand();
        cmd.Transaction = sourceTx;
        cmd.CommandText = "SELECT json FROM preferences WHERE id=1";
        var value = cmd.ExecuteScalar();
        if (value is null) return new();
        if (value is not string json) throw new InvalidDataException("Invalid preferences.");
        var settings = JsonSerializer.Deserialize<Preferences>(json, new JsonSerializerOptions
        {
            AllowDuplicateProperties = false,
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("Invalid preferences.");
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);
        Require(settings.IntervalHours is 1 or 12 or 24 or 168 && settings.AlertThreshold is >= 0 and <= 100 &&
            settings.CooldownHours is 1 or 6 or 12 or 24 or 168 && settings.Updates is not null &&
            ValidTerms(settings.Muted) && ValidTerms(settings.WatchTerms) &&
            settings.ScalePercent is 100 or 115 or 130 or 150 &&
            settings.DiscoveryCursor is >= 0 and <= 2000 && !(settings.LastDiscovery > tomorrow) &&
            settings.MuteExpiry is { Count: <= 2000 } && settings.MuteExpiry.Keys.All(k=>settings.Muted.Contains(k)) &&
            NotebookEntry.Valid(settings.Notebook, Feeds.ValidUrl) &&
            !(settings.LastRun > tomorrow || settings.SnoozeUntil > tomorrow || settings.AlertsRead > tomorrow ||
              settings.Updates.Attempt > tomorrow || settings.Updates.Success > tomorrow));
        return settings;

        static bool ValidTerms(string[]? terms) => terms is { Length: <= 2000 } &&
            terms.All(term => term is { Length: > 0 and <= 120 } && term.Any(char.IsLetterOrDigit) && !term.Any(char.IsControl));
    }

    private static void ImportTable(SqliteConnection source, SqliteCommand insert, string table, int limit, long deadline,
        SqliteTransaction? sourceTx = null)
    {
        // Table names are constants from RestoreBackup, never taken from the input.
        using var read = source.CreateCommand();
        read.Transaction = sourceTx;
        read.CommandText = $"SELECT * FROM {table} NOT INDEXED";
        using var rows = read.ExecuteReader();
        var row = new object[rows.FieldCount];
        insert.Parameters.Clear();
        var names = Enumerable.Range(0, row.Length).Select(i => "$p" + i).ToArray();
        insert.CommandText = $"INSERT INTO {table} VALUES({string.Join(',', names)})";
        foreach (var name in names) insert.Parameters.AddWithValue(name, DBNull.Value);
        while (rows.Read())
        {
            Require(--limit >= 0 && Environment.TickCount64 < deadline);
            rows.GetValues(row);
            ValidateRow(table, row);
            for (int i = 0; i < row.Length; i++) insert.Parameters[i].Value = row[i];
            insert.ExecuteNonQuery();
        }
    }

    private static void ValidateRow(string table, object[] row)
    {
        bool Text(int i, int length) => row[i] is string s && !string.IsNullOrWhiteSpace(s) && s.Length <= length && !s.Contains('\0');
        bool Url(int i) => row[i] is string s && Feeds.ValidUrl(s);
        bool Time(int i) => row[i] is long n && n >= 0 && n <= DateTimeOffset.UtcNow.AddDays(1).UtcTicks;
        bool Flag(int i) => row[i] is 0L or 1L;
        bool Category(int i) => row[i] is long n && n is > 0 and < int.MaxValue;
        bool Label(int i, int limit) => row[i] is string s && WorkspaceLabel(s, limit, "label") == s &&
            row[i + 1] is string key && key == s.ToUpperInvariant();

        switch (table)
        {
            case "feed_candidates":
                ReadCandidate(row);
                break;
            case "feed_failures":
                Require(Url(0) && row[1] is long failures && failures is > 0 and <= int.MaxValue &&
                    Time(2) && Time(3) && (long)row[2] <= (long)row[3]);
                break;
            case "rating_times":
                Require(row[0] is long rid && rid > 0 && Time(1));
                break;
            case "revisions":
                Require(row[0] is long sid && sid > 0 && Time(1) && Text(2,320) &&
                    row[3] is byte[] { Length: <= 32768 } && Time(4) && Text(5,8192) &&
                    row[6] is "Updated" or "Correction" or "Withdrawal" && Flag(7));
                Require(Expand((byte[])row[3]).Length <= 2048);
                var links = JsonSerializer.Deserialize<string[]>((string)row[5]);
                Require(links is { Length: <= 16 } && links.All(Feeds.ValidUrl));
                break;
            case "sources":
                Require(Url(0) && Text(1, 80) && Text(2, 50) && Flag(3) &&
                    (row[4] is DBNull || row[4] is string tag && tag.Length <= 65536 && !tag.Any(char.IsControl)) &&
                    (row[5] is DBNull || row[5] is long modified && modified >= 0 && modified <= DateTime.MaxValue.Ticks) &&
                    (row[6] is DBNull || Time(6)) &&
                    (row[7] is DBNull or string { Length: <= 65536 }) && row[8] is long count && count is >= 0 and <= 1000);
                break;
            case "stories":
                Require(row[0] is long id && id is > 0 and < long.MaxValue && Url(1) && Text(2, 320) &&
                    row[3] is byte[] { Length: <= 32768 } && Text(4, 80) && Url(5) && Time(6) && Time(7) &&
                    Text(8, 8192) && row[9] is -1L or 0L or 1L && Flag(10) && Flag(11));
                Require(Expand((byte[])row[3]).Length <= 2048);
                var profiles = JsonSerializer.Deserialize<string[]>((string)row[8]);
                Require(profiles is { Length: <= 16 } && profiles.All(Feeds.ValidUrl));
                break;
            case "notices":
                Require(Url(0) && Text(1, 320) && Text(2, 320) && Time(3) && row[4] is long score && score is >= 0 and <= 100);
                break;
            case "workspace_categories":
                Require(Category(0) && Label(1, 60) && row[3] is long color && color is >= 0 and <= 7);
                break;
            case "workspace_terms":
                Require((row[0] is DBNull || Category(0)) && Label(1, 120));
                break;
            case "workspace_stories":
                Require(Category(0) && row[1] is long story && story > 0 && row[2] is -1L or 1L);
                break;
            default:
                throw new InvalidDataException("Unexpected table in backup.");
        }
    }
}
