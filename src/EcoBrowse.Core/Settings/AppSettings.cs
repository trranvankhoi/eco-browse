using System.Text.Json;
using System.Text.Json.Serialization;
using EcoBrowse.Core.Navigation;

namespace EcoBrowse.Core.Settings;

public sealed class ExtensionSetting
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// All user tunables. Kept plain so it round-trips through JSON without surprises.
/// </summary>
public sealed class AppSettings
{
    /// <summary>How many live WebView2 controllers may exist at the same time (1..8).</summary>
    public int MaxLiveViews { get; set; } = 5;

    /// <summary>Soft RAM budget for the whole process tree, in MB.</summary>
    public int MemoryBudgetMB { get; set; } = 900;

    /// <summary>Active view gets Chromium's "low" memory target after this idle time.</summary>
    public int IdleLowMemoryAfterSeconds { get; set; } = 60;

    /// <summary>Hidden window for this many minutes closes every controller (deep sleep).</summary>
    public int DeepSleepAfterMinutes { get; set; } = 5;

    public bool AutoShrink { get; set; } = true;
    public bool AdBlockEnabled { get; set; } = true;

    /// <summary>Disables images in Chromium (takes effect on next start).</summary>
    public bool DataSaver { get; set; } = false;

    /// <summary>Opt-in: merges renderer processes (extra RAM savings, weaker site isolation).</summary>
    public bool AggressiveMemoryMode { get; set; } = false;

    public bool ExtensionsEnabled { get; set; } = false;
    public int MaxEnabledExtensions { get; set; } = 3;

    /// <summary>Upgrade public http:// navigations to https:// when possible.</summary>
    public bool HttpsOnly { get; set; } = false;

    /// <summary>Chromium Strict tracking prevention (blocks more cross-site tracking).</summary>
    public bool StrictTrackingPrevention { get; set; } = true;

    public string SearchUrl { get; set; } = "https://duckduckgo.com/?q=";

    /// <summary>Page opened on startup and in new tabs. The default is the built-in page.</summary>
    public string HomePage { get; set; } = InternalPages.NewTab;

    [JsonIgnore]
    public bool IsPrivate { get; set; } = false;

    public List<ExtensionSetting> Extensions { get; set; } = new();

    public void Normalize()
    {
        MaxLiveViews = Math.Clamp(MaxLiveViews, 1, 8);
        MemoryBudgetMB = Math.Clamp(MemoryBudgetMB, 200, 16384);
        IdleLowMemoryAfterSeconds = Math.Clamp(IdleLowMemoryAfterSeconds, 10, 3600);
        DeepSleepAfterMinutes = Math.Clamp(DeepSleepAfterMinutes, 1, 240);
        MaxEnabledExtensions = Math.Clamp(MaxEnabledExtensions, 0, 20);

        if (string.IsNullOrWhiteSpace(SearchUrl)) SearchUrl = "https://duckduckgo.com/?q=";
        if (string.IsNullOrWhiteSpace(HomePage)) HomePage = InternalPages.NewTab;
        Extensions ??= new List<ExtensionSetting>();
    }

    /// <summary>
    /// Older builds shipped DuckDuckGo as the home page. Move only that exact value to
    /// the built-in page so an upgraded install actually sees the new default.
    /// </summary>
    public void MigrateLegacyDefaults()
    {
        if (string.Equals(HomePage, "https://duckduckgo.com/", StringComparison.OrdinalIgnoreCase))
            HomePage = InternalPages.NewTab;
    }
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.MigrateLegacyDefaults();
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch
        {
            // Corrupt or unreadable settings must never stop the browser from starting.
        }

        var fresh = new AppSettings();
        fresh.Normalize();
        return fresh;
    }

    public static void Save(string path, AppSettings settings)
    {
        settings.Normalize();
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));

        // Overwrite in one step. Delete-then-move loses settings if the process
        // dies between the two operations.
        File.Move(tmp, path, overwrite: true);
    }
}
