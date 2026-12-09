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
    public int MaxLiveViews { get; set; } = 3;

    /// <summary>Soft RAM budget for the whole process tree, in MB.</summary>
    public int MemoryBudgetMB { get; set; } = 600;

    /// <summary>Active view gets Chromium's "low" memory target after this idle time.</summary>
    public int IdleLowMemoryAfterSeconds { get; set; } = 30;

    /// <summary>Hidden window for this many minutes closes every controller (deep sleep).</summary>
    public int DeepSleepAfterMinutes { get; set; } = 3;

    public bool AutoShrink { get; set; } = true;

    public bool AdBlockEnabled { get; set; } = true;

    /// <summary>Disables images in Chromium (takes effect on next start).</summary>
    public bool DataSaver { get; set; } = false;

    /// <summary>Opt-in: merges renderer processes (extra RAM savings, weaker site isolation).</summary>
    public bool AggressiveMemoryMode { get; set; } = false;

    /// <summary>Force GC.Collect after deep sleep wake to release managed memory.</summary>
    public bool CollectGcOnWake { get; set; } = true;

    public bool ExtensionsEnabled { get; set; } = false;
    public int MaxEnabledExtensions { get; set; } = 3;

    /// <summary>Upgrade public http:// navigations to https:// when possible.</summary>
    public bool HttpsOnly { get; set; } = false;

    /// <summary>Chromium Strict tracking prevention (blocks more cross-site tracking).</summary>
    public bool StrictTrackingPrevention { get; set; } = true;

    /// <summary>Ask before allowing sensitive permissions (camera/mic/location/etc.).</summary>
    public bool AskSitePermissions { get; set; } = true;

    /// <summary>Remember per-site permission decisions in settings.</summary>
    public bool RememberSitePermissions { get; set; } = true;

    /// <summary>Show a warning for potentially dangerous downloads (.exe/.bat/...).</summary>
    public bool WarnDangerousDownloads { get; set; } = true;

    /// <summary>Clear browsing data on exit (cookies/cache/history/storage). Off by default.</summary>
    public bool ClearDataOnExit { get; set; } = false;

    /// <summary>UI theme: System, Light or Dark.</summary>
    public string ThemeMode { get; set; } = "System";

    /// <summary>Hiển thị tab theo cột dọc bên trái thay vì thanh ngang trên đầu.</summary>
    public bool VerticalTabs { get; set; } = false;

    /// <summary>DNS-over-HTTPS tuỳ chọn (ghi chú: WebView2 hiện dùng theo hệ thống, cờ này lưu ý người dùng).</summary>
    public bool DnsOverHttps { get; set; } = false;

    /// <summary>Vị trí thanh tiêu đề tùy chỉnh (custom title bar). Không áp dụng khi fullscreen.</summary>
    public bool CustomTitleBar { get; set; } = false;

    /// <summary>Bật chế độ đọc sạch (reader mode) — inject CSS ẩn phần phụ khi có thể.</summary>
    public bool ReaderMode { get; set; } = false;

    /// <summary>Bật lọc phần tử quảng cáo (CSS) ngoài việc chặn request.</summary>
    public bool CosmeticAdBlock { get; set; } = false;

    /// <summary>Bật/tắt chặn quảng cáo theo từng site (key = host, value = allow/block).</summary>
    public Dictionary<string, bool> PerSiteAdBlock { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Điều khiển phát nội dung (media) từ thanh công cụ khi trang đang phát.</summary>
    public bool MediaControls { get; set; } = false;

    public string SearchUrl { get; set; } = "https://duckduckgo.com/?q=";

    /// <summary>Search engines with keyword shortcuts.</summary>
    public List<SearchEngine> SearchEngines { get; set; } = new()
    {
        new SearchEngine { Name = "DuckDuckGo", Keyword = "ddg", UrlTemplate = "https://duckduckgo.com/?q={0}", IsDefault = true },
        new SearchEngine { Name = "Google", Keyword = "g", UrlTemplate = "https://www.google.com/search?q={0}" },
        new SearchEngine { Name = "Bing", Keyword = "b", UrlTemplate = "https://www.bing.com/search?q={0}" },
        new SearchEngine { Name = "Startpage", Keyword = "sp", UrlTemplate = "https://www.startpage.com/sp/search?q={0}" },
        new SearchEngine { Name = "Brave Search", Keyword = "bs", UrlTemplate = "https://search.brave.com/search?q={0}" },
    };

    /// <summary>Page opened on startup and in new tabs. The default is the built-in page.</summary>
    public string HomePage { get; set; } = InternalPages.NewTab;

    /// <summary>Show search suggestions while typing in address bar.</summary>
    public bool SearchSuggestions { get; set; } = false;

    /// <summary>Ask where to save each download instead of using default folder.</summary>
    public bool AskDownloadLocation { get; set; } = false;

    [JsonIgnore]
    public bool IsPrivate { get; set; } = false;

    public List<ExtensionSetting> Extensions { get; set; } = new();

    /// <summary>Saved per-site permission decisions. Key: "origin|Kind". Value: allow/deny.</summary>
    public Dictionary<string, string> SitePermissions { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Tự kiểm tra cập nhật khi khởi động (mặc định tắt, tôn trọng "không auto-update ngầm").</summary>
    public bool AutoUpdateEnabled { get; set; } = false;

    /// <summary>URL manifest JSON dùng để kiểm tra phiên bản mới. Để trắng = không kiểm tra.</summary>
    public string UpdateCheckUrl { get; set; } = "";

    /// <summary>Kênh cập nhật: stable | beta | dev.</summary>
    public string UpdateChannel { get; set; } = "stable";

    /// <summary>Phiên bản đã chọn bỏ qua (không thông báo lại cho đến khi có bản mới hơn).</summary>
    public string IgnoredVersion { get; set; } = "";

    /// <summary>Lần kiểm tra cập nhật gần nhất (UTC).</summary>
    public DateTime LastUpdateCheckUtc { get; set; }

    public void Normalize()
    {
        MaxLiveViews = Math.Clamp(MaxLiveViews, 1, 8);
        MemoryBudgetMB = Math.Clamp(MemoryBudgetMB, 200, 16384);
        IdleLowMemoryAfterSeconds = Math.Clamp(IdleLowMemoryAfterSeconds, 10, 3600);
        DeepSleepAfterMinutes = Math.Clamp(DeepSleepAfterMinutes, 1, 240);
        MaxEnabledExtensions = Math.Clamp(MaxEnabledExtensions, 0, 20);

        if (string.IsNullOrWhiteSpace(SearchUrl)) SearchUrl = "https://duckduckgo.com/?q=";
        if (string.IsNullOrWhiteSpace(HomePage)) HomePage = InternalPages.NewTab;
        ThemeMode = NormalizeThemeMode(ThemeMode);
        Extensions ??= new List<ExtensionSetting>();
        SitePermissions ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        PerSiteAdBlock ??= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    }

    public static string NormalizeThemeMode(string? mode)
    {
        if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) return "Light";
        if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase)) return "Dark";
        return "System";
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
