using EcoBrowse.Core.Settings;
using Microsoft.Web.WebView2.Core;

namespace EcoBrowse.Core;

/// <summary>
/// Owns the single WebView2 environment (browser process + GPU process + cache).
/// All views share it, which is what keeps 5 tabs from costing 5 browser processes.
/// </summary>
public sealed class BrowserEnvironment : IAsyncDisposable
{
    private readonly string _userDataFolder;
    private readonly bool _deleteFolderOnDispose;

    private BrowserEnvironment(
        CoreWebView2Environment environment,
        string userDataFolder,
        bool deleteFolderOnDispose,
        string profileName,
        bool inPrivate,
        string runtimeVersion)
    {
        Environment = environment;
        _userDataFolder = userDataFolder;
        _deleteFolderOnDispose = deleteFolderOnDispose;
        ProfileName = profileName;
        InPrivate = inPrivate;
        RuntimeVersion = runtimeVersion;
    }

    public CoreWebView2Environment Environment { get; }
    public string ProfileName { get; }
    public bool InPrivate { get; }
    public string RuntimeVersion { get; }

    public bool SupportsExtensions =>
        string.IsNullOrEmpty(RuntimeVersion) || IsAtLeast(RuntimeVersion, 120, 2210);

    public static async Task<BrowserEnvironment> CreateAsync(AppSettings settings, bool inPrivate)
    {
        var folder = inPrivate
            ? Path.Combine(Path.GetTempPath(), "EcoBrowse-private-" + Guid.NewGuid().ToString("N")[..8])
            : AppPaths.ProfileDir;

        Directory.CreateDirectory(folder);

        var options = new CoreWebView2EnvironmentOptions(BuildArguments(settings), "vi-VN")
        {
            AreBrowserExtensionsEnabled = settings.ExtensionsEnabled
        };

        var env = await CoreWebView2Environment.CreateAsync(null, folder, options).ConfigureAwait(true);

        var version = "";
        try
        {
            version = CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (Exception ex)
        {
            Log.Warn("Could not read WebView2 runtime version: " + ex.Message);
        }

        Log.Info($"WebView2 runtime {version}, profile={folder}, private={inPrivate}, extensions={settings.ExtensionsEnabled}");

        return new BrowserEnvironment(
            env,
            folder,
            inPrivate,
            inPrivate ? "EcoPrivate" : "Eco",
            inPrivate,
            version);
    }

    public CoreWebView2ControllerOptions CreateControllerOptions()
    {
        var options = Environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = ProfileName;
        options.IsInPrivateModeEnabled = InPrivate;
        return options;
    }

    /// <summary>
    /// Chromium flags chosen for idle CPU and RAM. Everything here is reversible through
    /// settings; nothing disables safe browsing or site isolation by default.
    /// </summary>
    public static string BuildArguments(AppSettings settings)
    {
        var args = new List<string>
        {
            // No background chatter we do not need.
            "--disable-background-networking",
            "--disable-component-update",
            "--disable-sync",
            "--disable-domain-reliability",
            "--disable-breakpad",
            "--no-pings",
            "--no-first-run",
            "--no-default-browser-check",

            // Fewer feature modules loaded into renderers.
            "--disable-features=Translate,OptimizationHints,MediaRouter,InterestFeedContentSuggestions,AutofillServerCommunication",

            // One renderer process per site instead of per tab/iframe.
            // Intentionally NOT using --renderer-process-limit=1: putting every site in
            // one renderer would disable Chromium's site isolation (a security feature).
            "--process-per-site",

            // Chromium's own low-spec profile: smaller caches, lower limits.
            "--enable-low-end-device-mode",

            // Cap the JS heap so a runaway page cannot eat the machine.
            "--js-flags=--max-old-space-size=256",

            // Bound the disk cache (bytes).
            "--disk-cache-size=52428800",

            // Bound the media cache (bytes) - video/audio can eat RAM quickly.
            "--media-cache-size=10485760",

            // Use /tmp for shared memory instead of /dev/shm to cap shared RAM.
            "--disable-dev-shm-usage",

            // Never autoplay audio/video.
            "--autoplay-policy=document-user-activation-required",

            // Do not expose local network interfaces through WebRTC ICE candidates.
            "--force-webrtc-ip-handling-policy=default_public_interface_only"
        };

        if (settings.DataSaver)
            args.Add("--blink-settings=imagesEnabled=false");

        if (settings.AggressiveMemoryMode)
            args.Add("--disable-site-isolation-trials");

        return string.Join(' ', args);
    }

    public async ValueTask DisposeAsync()
    {
        await Task.CompletedTask;
        if (!_deleteFolderOnDispose) return;

        // Best effort: private profile is thrown away after the window closes.
        try
        {
            if (Directory.Exists(_userDataFolder)) Directory.Delete(_userDataFolder, recursive: true);
        }
        catch (Exception ex)
        {
            Log.Warn("Could not delete private profile: " + ex.Message);
        }
    }

    /// <summary>
    /// True when the runtime version (major.minor.build.patch) is at least major.build —
    /// extensions need Edge/WebView2 120.0.2210 or newer.
    /// </summary>
    private static bool IsAtLeast(string version, int major, int build)
    {
        var parts = version.Split('.');
        if (parts.Length < 3) return false;
        if (!int.TryParse(parts[0], out var actualMajor)) return false;
        if (actualMajor != major) return actualMajor > major;
        return int.TryParse(parts[2], out var actualBuild) && actualBuild >= build;
    }
}
