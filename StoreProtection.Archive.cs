using Microsoft.Data.Sqlite;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace SignalWatch;

public sealed partial class Store
{
    // SWBK01 | type | salt(16) | nonce(12) | wrapped key length(2) |
    // optional DPAPI-wrapped key | GCM tag(16) | encrypted gzip snapshot.
    // AES-GCM authenticates the entire header and payload. Portable files
    // use a fresh salt and never include the password or a wrapped key.
    private const int HeaderSize = 37;
    private const int TagSize = 16;
    private const int WorkFactor = 600_000;
    private static byte[] DeriveKey(string password, ReadOnlySpan<byte> salt)
    {
        if (password.Length is < 12 or > 256 || string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Choose a passphrase of 12 to 256 characters.");
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, WorkFactor, HashAlgorithmName.SHA256, 32);
    }

    public static bool NeedsPassword(string archive)
    {
        using var file = File.OpenRead(archive);
        Span<byte> header = stackalloc byte[7];
        return file.ReadAtLeast(header, header.Length, false) == header.Length &&
            header.SequenceEqual("SWBK01P"u8);
    }

    private void WriteSealed(Stream output, string? password)
    {
        using var snapshot = CompressLibrary();
        var plain = snapshot.GetBuffer().AsSpan(0, checked((int)snapshot.Length));
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        byte[]? key = null;
        try
        {
            key = password == null ? RandomNumberGenerator.GetBytes(32) : DeriveKey(password, salt);
            byte[] wrapped = password == null ? ProtectedData.Protect(key, null, DataProtectionScope.CurrentUser) : [];
            var header = new byte[HeaderSize + wrapped.Length];
            "SWBK01"u8.CopyTo(header);
            header[6] = (byte)(password == null ? 'W' : 'P');
            salt.CopyTo(header, 7);
            nonce.CopyTo(header, 23);
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(35), checked((ushort)wrapped.Length));
            wrapped.CopyTo(header, HeaderSize);
            var ciphertext = new byte[plain.Length];
            using var aes = new AesGcm(key, TagSize);
            Span<byte> tag = stackalloc byte[TagSize];
            aes.Encrypt(nonce, plain, ciphertext, tag, header);
            output.Write(header);
            output.Write(tag);
            output.Write(ciphertext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            if (key != null) CryptographicOperations.ZeroMemory(key);
        }
    }

    private static SqliteConnection ReadArchive(string archive, string? password, long deadline, out bool protectedFile)
    {
        using var file = File.OpenRead(archive);
        Require(file.Length is >= 18 and <= BackupLimit + 8192);
        Span<byte> prefix = stackalloc byte[7];
        file.ReadExactly(prefix);
        file.Position = 0;
        protectedFile = prefix[..6].SequenceEqual("SWBK01"u8);
        if (!protectedFile && password == null) return ReadSnapshot(file, deadline);
        Require(protectedFile && file.Length >= HeaderSize + TagSize + 18);
        var fixedHeader = new byte[HeaderSize];
        file.ReadExactly(fixedHeader);
        int wrappedSize = BinaryPrimitives.ReadUInt16LittleEndian(fixedHeader.AsSpan(35));
        Require(prefix[6] == 'W' && wrappedSize is > 0 and <= 4096 && password == null ||
                prefix[6] == 'P' && wrappedSize == 0 && password != null);
        var header = new byte[HeaderSize + wrappedSize];
        fixedHeader.CopyTo(header, 0);
        var length = checked((int)file.Length - header.Length - TagSize);
        Require(length is >= 18 and <= BackupLimit);
        file.ReadExactly(header.AsSpan(HeaderSize));
        Span<byte> tag = stackalloc byte[TagSize];
        file.ReadExactly(tag);
        byte[]? key = null, plain = null;
        try
        {
            key = password == null ?
                ProtectedData.Unprotect(header[HeaderSize..], null, DataProtectionScope.CurrentUser) :
                DeriveKey(password, header.AsSpan(7, 16));
            Require(key.Length == 32);
            using var aes = new AesGcm(key, TagSize);
            plain = new byte[length];
            var ciphertext = new byte[length];
            file.ReadExactly(ciphertext);
            aes.Decrypt(header.AsSpan(23, 12), ciphertext, tag, plain, header);
            using var input = new MemoryStream(plain, writable: false);
            return ReadSnapshot(input, deadline);
        }
        catch (CryptographicException)
        {
            throw new InvalidDataException("The password, Windows profile or file could not be verified. Nothing was restored.");
        }
        finally
        {
            if (key != null) CryptographicOperations.ZeroMemory(key);
            if (plain != null) CryptographicOperations.ZeroMemory(plain);
        }
    }

    public void BackupPortable(string destination, string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        SaveVerified(destination, password, overwrite: true);
    }

    private void SaveVerified(string destination, string? password, bool overwrite)
    {
        var full = Path.GetFullPath(destination);
        if (!full.EndsWith(password == null ? ".swr" : ".swb", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Keep the original backup file extension.");
        EnsureSpace(full, 2);
        var temporary = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (new FileStream(temporary, FileMode.CreateNew)) { }
        try
        {
            using (var output = new FileStream(temporary, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                WriteSealed(output, password);
                output.Flush(flushToDisk: true);
            }
            // Read the actual saved bytes, then run the same validation and
            // row importer as a restore, isolated from the live library.
            var until = Environment.TickCount64 + 120_000;
            using var snapshot = ReadArchive(temporary, password, until, out var protectedFile);
            Require(protectedFile);
            CheckArchive(snapshot, until);
            using var trial = Memory();
            CopyLibrary(snapshot, trial, until);
            CheckArchive(trial, until);
            File.Move(temporary, full, overwrite);
        }
        finally { File.Delete(temporary); }
    }
}
