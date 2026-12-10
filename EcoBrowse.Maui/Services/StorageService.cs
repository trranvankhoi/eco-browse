using System.IO;
using System.Text.Json;

namespace EcoBrowse.Maui.Services;

/// <summary>
/// Lưu trữ dữ liệu trên Android (thay cho AppPaths trên Windows).
/// Sử dụng FileSystem.AppDataDirectory (internal storage, không cần quyền đặc biệt).
/// </summary>
public sealed class StorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string AppDataDir { get; }
    public string SettingsFile { get; }
    public string SessionFile { get; }
    public string ProfileDir { get; }
    public string DownloadsDir { get; }
    public string LogFile { get; }

    public StorageService()
    {
        var baseDir = FileSystem.AppDataDirectory;
        AppDataDir = Path.Combine(baseDir, "EcoBrowse");
        SettingsFile = Path.Combine(AppDataDir, "ecobrowse.json");
        SessionFile = Path.Combine(AppDataDir, "session.json");
        ProfileDir = Path.Combine(AppDataDir, "Profile");
        DownloadsDir = Path.Combine(FileSystem.CacheDirectory, "Downloads");
        LogFile = Path.Combine(AppDataDir, "logs", "ecobrowse.log");

        EnsureDirectories();
    }

    private void EnsureDirectories()
    {
        Directory.CreateDirectory(AppDataDir);
        Directory.CreateDirectory(ProfileDir);
        Directory.CreateDirectory(DownloadsDir);
        Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
    }

    public T? LoadJson<T>(string path) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public void SaveJson<T>(string path, T data) where T : class
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(data, JsonOptions));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // Lưu trữ thất bại không được làm crash app
        }
    }

    public void AppendLog(string message)
    {
        try
        {
            var line = $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(LogFile, line);
        }
        catch { /* ignore */ }
    }
}
