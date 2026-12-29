using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Antigravity.Connect;

public enum GeminiPreference { Absent, Disabled, Enabled, Unreadable }
public enum GeminiBackup { None, Available, Conflict }
public record GeminiConfig(bool Installed, string? Version, GeminiPreference Preference,
    GeminiBackup Backup, DateTimeOffset? ModifiedAt);

// Only these paths can be affected. Neither a report nor a backup supplies a destination path.
public sealed class GeminiPreferences
{
    public const string Key = "EnableProxyResolver";
    public const string DisplayPath = @"%LOCALAPPDATA%\Google\Gemini\Config\sys_preferences.json";
    public string Root { get; }
    public string Exe => Path.Combine(Root, "Gemini.exe");
    public string Log => Path.Combine(Root, "logs", "gemini.log");
    public string ConfigPath => Path.Combine(Root, "Config", "sys_preferences.json");
    public string BackupPath { get; }
    private const int MaxBytes = 1024 * 1024;
    private sealed record Backup(byte[]? Original, string AppliedHash);

    public GeminiPreferences(string? local = null)
    {
        local ??= Discovery.Local;
        Root = Path.Combine(local, "Google", "Gemini");
        BackupPath = Path.Combine(local, "AntigravityConnect", "gemini-backup.json");
    }

    private static void CheckPath(string path)
    {
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("路径包含链接，已停止操作。");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    private void CheckPaths()
    {
        foreach (var path in new[] { Path.GetDirectoryName(Root)!, Root, Exe,
            Path.GetDirectoryName(ConfigPath)!, ConfigPath, Path.GetDirectoryName(BackupPath)!, BackupPath })
            CheckPath(path);
    }

    private static byte[]? Read(string path, int limit)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > limit) throw new IOException("文件过大，已保留原文件。");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static JsonObject Parse(byte[]? bytes)
    {
        if (bytes == null) return new();
        ReadOnlySpan<byte> data = bytes;
        if (data.StartsWith(Encoding.UTF8.Preamble)) data = data[Encoding.UTF8.Preamble.Length..];
        var obj = JsonNode.Parse(data, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject
            ?? throw new JsonException();
        if (obj.Any(p => p.Key != Key && p.Key.Equals(Key, StringComparison.OrdinalIgnoreCase))
            || (obj.TryGetPropertyValue(Key, out var value) && value?.GetValueKind() is not
                (JsonValueKind.True or JsonValueKind.False)))
            throw new JsonException();
        return obj;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static bool Same(byte[]? a, byte[]? b) =>
        (a == null && b == null) || (a != null && b != null && a.AsSpan().SequenceEqual(b));

    private Backup? Journal()
    {
        var data = Read(BackupPath, MaxBytes * 2);
        if (data == null) return null;
        var backup = JsonSerializer.Deserialize<Backup>(data) ?? throw new JsonException();
        if (backup.Original?.Length > MaxBytes || backup.AppliedHash?.Length != 64)
            throw new JsonException();
        // Check that this backup corresponds to the exact one-key transformation.
        if (Hash(EnabledBytes(Parse(backup.Original))) != backup.AppliedHash) throw new JsonException();
        return backup;
    }

    public GeminiConfig Inspect()
    {
        bool installed = File.Exists(Exe);
        string? version = null;
        try
        {
            CheckPaths();
            if (installed)
            {
                version = Directory.EnumerateDirectories(Root, "app-*")
                    .Where(dir => File.Exists(Path.Combine(dir, "Gemini.exe")))
                    .Select(dir => Version.TryParse(Path.GetFileName(dir)[4..], out var v) ? v : null)
                    .Max()?.ToString();
            }
            var bytes = Read(ConfigPath, MaxBytes);
            var obj = Parse(bytes);
            var state = !obj.ContainsKey(Key) ? GeminiPreference.Absent :
                obj[Key]!.GetValue<bool>() ? GeminiPreference.Enabled : GeminiPreference.Disabled;
            var journal = Journal();
            var backup = journal == null || Same(bytes, journal.Original) ? GeminiBackup.None :
                bytes != null && Hash(bytes) == journal.AppliedHash ? GeminiBackup.Available : GeminiBackup.Conflict;
            return new(installed, version, state, backup, bytes == null ? null : File.GetLastWriteTimeUtc(ConfigPath));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return new(installed, version, GeminiPreference.Unreadable,
                File.Exists(BackupPath) ? GeminiBackup.Conflict : GeminiBackup.None, null);
        }
    }

    private static byte[] EnabledBytes(JsonObject obj)
    {
        obj[Key] = true;
        var result = JsonSerializer.SerializeToUtf8Bytes(obj);
        if (result.Length > MaxBytes) throw new IOException("配置过大，无法安全更新。");
        return result;
    }

    // Stage beside the destination; recheck the original immediately before committing.
    private static void Replace(string path, byte[]? before, byte[]? after)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (after != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                output.Write(after);
                output.Flush(true);
            }
            CheckPath(path);
            if (!Same(before, Read(path, MaxBytes * 2)))
                throw new IOException("文件已有变更，已保留新版。请重新检测。");
            if (after == null) File.Delete(path);
            else if (before == null) File.Move(temp, path);
            else File.Replace(temp, path, null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private bool Change(bool restore)
    {
        using var guard = new Mutex(false, @"Local\AntigravityConnect.GeminiPreferences");
        try { if (!guard.WaitOne(0)) throw new IOException("另一窗口正在操作，请稍后重试。"); }
        catch (AbandonedMutexException) { /* ownership transferred; validate journal below */ }
        try
        {
            CheckPaths();
            var bytes = Read(ConfigPath, MaxBytes);
            var journal = Journal();
            // Recover a write interrupted after the journal or after restoring the original.
            if (journal != null && Same(bytes, journal.Original))
            {
                File.Delete(BackupPath);
                journal = null;
            }
            if (journal != null && (bytes == null || Hash(bytes) != journal.AppliedHash))
                throw new IOException("配置已被其他程序修改，已保留现有文件及备份。");
            if (restore)
            {
                if (journal == null) return false;
                Replace(ConfigPath, bytes, journal.Original);
                File.Delete(BackupPath);
                return true;
            }
            if (!File.Exists(Exe)) throw new IOException("找不到 Windows 版 Gemini。");
            var obj = Parse(bytes);
            if (obj[Key]?.GetValue<bool>() == true) return false;
            var next = EnabledBytes(obj);
            Replace(BackupPath, null, JsonSerializer.SerializeToUtf8Bytes(new Backup(bytes, Hash(next))));
            Replace(ConfigPath, bytes, next);
            return true;
        }
        finally { guard.ReleaseMutex(); }
    }

    public bool Enable() => Change(false);
    public bool Restore() => Change(true);
}
