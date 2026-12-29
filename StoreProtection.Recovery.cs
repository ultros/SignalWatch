using System.Text.RegularExpressions;

namespace SignalWatch;

public sealed record RecoveryStatus(bool Enabled, int Count, DateTimeOffset? Last, long FreeBytes, long RequiredBytes);

public sealed partial class Store
{
    public string RecoveryFolder => path + ".recovery";

    private long Reserve(int multiplier)
    {
        long size = new FileInfo(path).Length;
        if (new FileInfo(path + "-wal") is { Exists: true } wal) size += wal.Length;
        return checked(128L * 1024 * 1024 + size * multiplier);
    }

    private static long FreeBytes(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath);
        if (root is null || root.StartsWith(@"\\", StringComparison.Ordinal))
            throw new IOException("Save to a local drive with enough space. You can copy the protected backup afterwards.");
        return new DriveInfo(root).AvailableFreeSpace;
    }

    private void EnsureSpace(string fullPath, int multiplier)
    {
        long required = Reserve(multiplier);
        if (FreeBytes(fullPath) < required)
            throw new IOException($"Leave at least {Math.Ceiling(required / 1048576d):N0} MiB free for this operation.");
    }

    private string RotationFlag => Path.Combine(RecoveryFolder, "daily.enabled");
    private void VerifyRecoveryFolder()
    {
        if (Directory.Exists(RecoveryFolder) && (File.GetAttributes(RecoveryFolder) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The recovery directory cannot be a link or junction.");
    }

    private FileInfo[] RecoveryFiles()
    {
        VerifyRecoveryFolder();
        if (!Directory.Exists(RecoveryFolder)) return [];
        return new DirectoryInfo(RecoveryFolder).EnumerateFiles("automatic-*.swr", SearchOption.TopDirectoryOnly)
            .Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0 &&
                Regex.IsMatch(f.Name, @"^automatic-[0-9]{8}T[0-9]{6}-[a-f0-9]{32}\.swr$"))
            .OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.Name, StringComparer.Ordinal).ToArray();
    }

    public RecoveryStatus Recovery()
    {
        var copies = RecoveryFiles();
        return new RecoveryStatus(File.Exists(RotationFlag), copies.Length,
            copies.Length == 0 ? null : copies[0].LastWriteTimeUtc, FreeBytes(path), Reserve(3));
    }

    public void SetDailyRecovery(bool enable)
    {
        VerifyRecoveryFolder();
        if (!enable) { File.Delete(RotationFlag); return; }
        Directory.CreateDirectory(RecoveryFolder);
        VerifyRecoveryFolder();
        if (!File.Exists(RotationFlag)) using (File.Create(RotationFlag)) { }
    }

    public string CreateRecovery()
    {
        VerifyRecoveryFolder();
        Directory.CreateDirectory(RecoveryFolder);
        VerifyRecoveryFolder();
        var target = Path.Combine(RecoveryFolder, $"automatic-{DateTime.UtcNow:yyyyMMddTHHmmss}-{Guid.NewGuid():N}.swr");
        SaveVerified(target, null, overwrite: false);
        // Only prune our own generated local copies after a complete rehearsal.
        foreach (var old in RecoveryFiles().Where(f => !f.FullName.Equals(target, StringComparison.OrdinalIgnoreCase)).Skip(6))
            old.Delete();
        return target;
    }
}
