using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace SignalWatch;

public sealed partial class Store
{
    // Only call with scans, updates, and workspace writes suspended.
    public void EnableEncryption(string destination, string password)
    {
        if (IsEncrypted) throw new InvalidOperationException("The library is already encrypted.");
        EnsureSpace(path, 3);
        BackupPortable(destination, password);
        var deadline = Environment.TickCount64 + 120_000;
        using var archive = ReadArchive(destination, password, deadline, out var protectedFile);
        Require(protectedFile);
        CheckArchive(archive, deadline);

        var keyFile = KeyFile(path);
        var pending = keyFile + ".pending";
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".encrypting";
        using (new FileStream(temp, FileMode.CreateNew)) { }
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            var wrapped = ProtectedData.Protect(key, null, DataProtectionScope.CurrentUser);
            var candidate = new SqliteConnectionStringBuilder
            {
                DataSource = temp, Password = Convert.ToHexString(key), ForeignKeys = true,
                Pooling = false, Mode = SqliteOpenMode.ReadWrite
            };
            using (var db = new SqliteConnection(candidate.ToString()))
            {
                db.Open();
                using var settings = db.CreateCommand();
                settings.CommandText = "PRAGMA temp_store=MEMORY; PRAGMA synchronous=FULL; PRAGMA journal_mode=DELETE";
                settings.ExecuteNonQuery();
                CopyLibrary(archive, db, deadline);
            }
            var recovered = ProtectedData.Unprotect(wrapped, null, DataProtectionScope.CurrentUser);
            try { candidate.Password = Convert.ToHexString(recovered); }
            finally { CryptographicOperations.ZeroMemory(recovered); }
            using (var check = new SqliteConnection(candidate.ToString()))
            {
                check.Open();
                CheckArchive(check, deadline);
            }
            using (var file = File.OpenRead(temp))
            {
                Span<byte> head = stackalloc byte[16];
                file.ReadExactly(head);
                if (head.SequenceEqual("SQLite format 3\0"u8)) throw new IOException("Encryption could not be verified.");
            }
            using (var old = new SqliteConnection(connectionString))
            {
                SqliteConnection.ClearPool(old);
                old.Open();
                using var cmd = old.CreateCommand();
                cmd.CommandText = "PRAGMA journal_mode=DELETE";
                if (cmd.ExecuteScalar() is not "delete") throw new IOException("Close other readers and try again.");
                SqliteConnection.ClearPool(old);
            }
            if (File.Exists(path + "-wal") || File.Exists(path + "-shm") || File.Exists(keyFile))
                throw new IOException("The library is busy. Reopen SignalWatch and try again.");
            var fresh = pending + "." + Guid.NewGuid().ToString("N");
            try
            {
                using (var stagedKey = new FileStream(fresh, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stagedKey.Write(wrapped);
                    stagedKey.Flush(flushToDisk: true);
                }
                File.Move(fresh, pending, true);
            }
            finally { File.Delete(fresh); }
            // Power loss before replacement leaves the old library in place.
            // Afterwards OpenLibrary promotes the pending DPAPI key if needed.
            File.Move(temp, path, true);
            candidate.DataSource = path;
            candidate.Pooling = true;
            connectionString = candidate.ToString();
            IsEncrypted = true;
            File.Move(pending, keyFile);
            using var encrypted = Open();
            using var wal = encrypted.CreateCommand();
            wal.CommandText = "PRAGMA journal_mode=WAL";
            wal.ExecuteScalar();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            File.Delete(temp);
        }
    }
}
