using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace SignalWatch;

public sealed partial class Store
{
    private static string KeyFile(string file) => file + ".dpapi";

    private static void InitializeKey(string file)
    {
        if (File.Exists(KeyFile(file)+".pending") || File.Exists(file+"-wal") || File.Exists(file+"-shm"))
            throw new InvalidDataException("An incomplete library was found. Preserve the files before restoring.");
        var secret=RandomNumberGenerator.GetBytes(32);
        var staged=KeyFile(file)+"."+Guid.NewGuid().ToString("N")+".new";
        try
        {
            var wrapped=ProtectedData.Protect(secret,null,DataProtectionScope.CurrentUser);
            using (var key=new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                key.Write(wrapped);
                key.Flush(true);
            }
            using var empty=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            File.Move(staged, KeyFile(file));
        }
        finally { CryptographicOperations.ZeroMemory(secret); File.Delete(staged); }
    }

    private string OpenLibrary(string file)
    {
        var keyFile = KeyFile(file);
        var pending = keyFile + ".pending";
        var options = new SqliteConnectionStringBuilder { DataSource = file, ForeignKeys = true };
        // Only promote an interrupted activation if the replacement was committed.
        if (!File.Exists(keyFile) && File.Exists(pending) && File.Exists(file))
        {
            using var db = File.OpenRead(file);
            Span<byte> header = stackalloc byte[16];
            db.ReadExactly(header);
            if (!header.SequenceEqual("SQLite format 3\0"u8)) File.Move(pending, keyFile);
        }
        if (!File.Exists(keyFile)) return options.ToString();
        if (!File.Exists(file) || new FileInfo(keyFile).Length is < 1 or > 4096)
            throw new InvalidDataException("The encrypted library or Windows key is missing. Preserve this folder and restore your password backup in a fresh profile.");
        try
        {
            var key = ProtectedData.Unprotect(File.ReadAllBytes(keyFile), null, DataProtectionScope.CurrentUser);
            try
            {
                Require(key.Length == 32);
                options.Password = Convert.ToHexString(key);
                options.Mode = SqliteOpenMode.ReadWrite;
                IsEncrypted = true;
                return options.ToString();
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        catch (CryptographicException)
        {
            throw new InvalidDataException("This Windows profile cannot unlock the library. Use the original Windows profile or restore a password backup in a fresh profile.");
        }
    }

    private static SqliteConnection Memory()
    {
        var db = new SqliteConnection("Data Source=:memory:;Pooling=False;Foreign Keys=True");
        try { db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

    // A row copy works across cipher formats. Never send decrypted pages to
    // a temporary disk file when making or rehearsing a protected backup.
    private static void CopyLibrary(SqliteConnection source, SqliteConnection target, long deadline, SqliteTransaction? sourceTx = null)
    {
        using var tx = target.BeginTransaction();
        using var cmd = target.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = BaseSchema;
        cmd.ExecuteNonQuery();
        CreateWorkspace(cmd);
        CreateHistory(cmd);
        CreateFeedReview(cmd);
        foreach (var (table, limit, _) in RestoreTables)
            ImportTable(source, cmd, table, limit, deadline, sourceTx);
        cmd.Parameters.Clear();
        CheckRetainedCount(cmd);
        CheckFeedReview(cmd);
        cmd.CommandText = "INSERT INTO preferences(id,json) VALUES(1,$json)";
        cmd.Parameters.AddWithValue("$json", System.Text.Json.JsonSerializer.Serialize(ReadPreferences(source, sourceTx)));
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    private MemoryStream CompressLibrary()
    {
        using var memory = Memory();
        using (var db = Open())
        using (var read = db.BeginTransaction(deferred: true))
        {
            CopyLibrary(db, memory, Environment.TickCount64 + 120_000, read);
            read.Commit();
        }
        var pages = raw.sqlite3_serialize(memory.Handle, "main", out var length, 0);
        if (pages == IntPtr.Zero) throw new IOException("Unable to serialize the backup.");
        var result = new MemoryStream();
        var buffer = new byte[65536];
        try
        {
            Require(length is >= 512 and <= BackupLimit);
            using (var gzip = new System.IO.Compression.GZipStream(result, System.IO.Compression.CompressionLevel.Optimal, true))
            {
                for (int i = 0; i < length; i += buffer.Length)
                {
                    int count = (int)Math.Min(buffer.Length, length - i);
                    Marshal.Copy(pages + i, buffer, 0, count);
                    gzip.Write(buffer, 0, count);
                }
            }
            Require(result.Length <= BackupLimit);
            return result;
        }
        catch { result.Dispose(); throw; }
        finally
        {
            raw.sqlite3_free(pages);
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    // SQLite owns the buffer after deserialize, including on failure when
    // SQLITE_DESERIALIZE_FREEONCLOSE is supplied.
    private static SqliteConnection ReadSnapshot(Stream compressed, long deadline)
    {
        using var plain = new MemoryStream();
        Unpack(compressed, plain, deadline);
        var bytes = plain.GetBuffer();
        var length = checked((int)plain.Length);
        var db = Memory();
        try
        {
            // Legacy backups may have the WAL header flag even though the
            // backup API has already copied all committed pages to main.
            Require(bytes[18] is 1 or 2 && bytes[19] is 1 or 2);
            bytes[18] = bytes[19] = 1;
            var pages = raw.sqlite3_malloc(length);
            if (pages == IntPtr.Zero) throw new IOException("Not enough memory to restore this backup.");
            Marshal.Copy(bytes, 0, pages, length);
            const int freeOnClose = 1, readOnly = 4;
            Require(raw.sqlite3_deserialize(db.Handle, "main", pages, length, length, freeOnClose | readOnly) == raw.SQLITE_OK);
            return db;
        }
        catch { db.Dispose(); throw; }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
}
