namespace EcoBrowse;

/// <summary>All writable state lives under %LOCALAPPDATA%\EcoBrowse (or ECOBROWSE_DATA).</summary>
public static class AppPaths
{
    public static string DataDir { get; } = ResolveDataDir();

    public static string SettingsFile => Path.Combine(DataDir, "ecobrowse.json");
    public static string SessionFile => Path.Combine(DataDir, "session.json");
    public static string ProfileDir => Path.Combine(DataDir, "Profile");
    public static string PrivateProfileDir => Path.Combine(DataDir, "Profile-Private");
    public static string ExtensionsDir => Path.Combine(DataDir, "extensions");
    public static string UserscriptsDir => Path.Combine(DataDir, "userscripts");
    public static string DownloadsDir { get; } = ResolveDownloadsDir();
    public static string LogFile => Path.Combine(DataDir, "logs", "ecobrowse.log");

    public static string BlockListFile
    {
        get
        {
            var local = Path.Combine(AppContext.BaseDirectory, "assets", "blocklist.txt");
            return File.Exists(local) ? local : Path.Combine(DataDir, "blocklist.txt");
        }
    }

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(Path.Combine(DataDir, "logs"));
        Directory.CreateDirectory(ExtensionsDir);
        Directory.CreateDirectory(UserscriptsDir);
        Directory.CreateDirectory(DownloadsDir);
    }

    /// <summary>
    /// Private profiles live in %TEMP% and are deleted when the window closes. If the
    /// process was killed, leftovers stay behind; remove ones old enough that no live
    /// window can still own them.
    /// </summary>
    public static void CleanupStalePrivateProfiles()
    {
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(Path.GetTempPath(), "EcoBrowse-private-*"))
            {
                try
                {
                    var age = DateTime.UtcNow - Directory.GetLastWriteTimeUtc(dir);
                    if (age < TimeSpan.FromDays(7)) continue;
                    Directory.Delete(dir, recursive: true);
                }
                catch
                {
                    // Locked/in use: leave it for the next run.
                }
            }
        }
        catch
        {
            // Temp cleanup must never stop startup.
        }
    }

    private static string ResolveDataDir()
    {
        var overrideDir = Environment.GetEnvironmentVariable("ECOBROWSE_DATA");
        if (!string.IsNullOrWhiteSpace(overrideDir)) return Path.GetFullPath(overrideDir);

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local)) local = Path.GetTempPath();
        return Path.Combine(local, "EcoBrowse");
    }

    private static string ResolveDownloadsDir()
    {
        try
        {
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(profile))
            {
                var downloads = Path.Combine(profile, "Downloads");
                if (Directory.Exists(downloads)) return downloads;
            }
        }
        catch
        {
            // fall through
        }

        return Path.Combine(DataDir, "Downloads");
    }
}

public static class Log
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : message + " :: " + ex);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.LogFile)!);
                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(AppPaths.LogFile, line);

                var info = new FileInfo(AppPaths.LogFile);
                if (info.Exists && info.Length > 2 * 1024 * 1024)
                {
                    // Keep logging bounded: rotate once past 2 MB.
                    var old = AppPaths.LogFile + ".1";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(AppPaths.LogFile, old);
                }
            }
        }
        catch
        {
            // Logging must never throw.
        }
    }
}
