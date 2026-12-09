using System.Drawing;
using EcoBrowse.Core.Tabs;
using Microsoft.Web.WebView2.Core;

namespace EcoBrowse.Core;

public sealed class ViewEntry
{
    public required Tab Tab { get; init; }
    public required CoreWebView2Controller Controller { get; init; }
    public CoreWebView2 WebView => Controller.CoreWebView2;
    public bool Suspended { get; set; }
    public bool Dead { get; set; }
    public DateTime LastUsedUtc { get; set; } = DateTime.UtcNow;
    public double PendingScrollY { get; set; }

    /// <summary>Kind reported by the last NavigationStarting, used to keep tab history in sync.</summary>
    public CoreWebView2NavigationKind NavigationKind { get; set; } = CoreWebView2NavigationKind.NewDocument;

    /// <summary>True after we upgraded an http:// navigation to https:// for this view.</summary>
    public bool HttpsUpgradeTried { get; set; }
}

/// <summary>
/// Keeps up to MaxLive live WebView2 controllers ("hot" tabs) and suspends the rest.
/// Suspended views release renderer memory and stop timers, but switching back is instant
/// (no reload). Tabs beyond the pool are "cold": only their URL/history remains in memory.
/// </summary>
public sealed class WebViewPool : IAsyncDisposable
{
    // Match the startup UI theme to avoid a flash on first paint.
    private static readonly Color DefaultBackground = Color.FromArgb(255, 32, 33, 36);

    private readonly CoreWebView2Environment _environment;
    private readonly IntPtr _parentHwnd;
    private readonly Func<Rectangle> _boundsProvider;
    private readonly string _profileName;
    private readonly bool _inPrivate;
    private readonly Dictionary<Guid, ViewEntry> _views = new();
    private readonly object _gate = new();

    public WebViewPool(
        CoreWebView2Environment environment,
        IntPtr parentHwnd,
        Func<Rectangle> boundsProvider,
        string profileName,
        bool inPrivate,
        int maxLive)
    {
        _environment = environment;
        _parentHwnd = parentHwnd;
        _boundsProvider = boundsProvider;
        _profileName = profileName;
        _inPrivate = inPrivate;
        MaxLive = Math.Clamp(maxLive, 1, 8);
    }

    public int MaxLive { get; set; }
    public ViewEntry? Active { get; private set; }
    public int Count => _views.Count;

    /// <summary>Raised after a controller exists but before navigation starts.</summary>
    public event Action<ViewEntry>? ViewCreated;
    public event Action<ViewEntry>? ViewActivated;
    public event Action<ViewEntry>? ViewEvicted;

    public IReadOnlyList<ViewEntry> Snapshot()
    {
        lock (_gate) return _views.Values.ToList();
    }

    public ViewEntry? Find(Guid tabId)
    {
        lock (_gate) return _views.TryGetValue(tabId, out var view) ? view : null;
    }

    private CoreWebView2ControllerOptions CreateControllerOptions()
    {
        var options = _environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = _profileName;
        options.IsInPrivateModeEnabled = _inPrivate;
        return options;
    }

    public async Task<ViewEntry> ActivateAsync(Tab tab, double restoreScrollY = 0)
    {
        var existing = Find(tab.Id);
        if (existing is not null && !existing.Dead)
        {
            await ShowAsync(existing);
            return existing;
        }

        if (existing is not null)
        {
            // Renderer died earlier (crashed/OOM): drop the husk and start clean.
            await EvictAsync(existing);
        }

        while (Count >= Math.Max(1, MaxLive))
        {
            // The previous active view is about to become a background tab, so it is
            // a valid eviction candidate here. Excluding it would let the pool grow
            // one view past MaxLive every time a brand-new tab is opened.
            var victim = Snapshot()
                .Where(v => v.Tab.Id != tab.Id)
                .OrderBy(v => v.LastUsedUtc)
                .FirstOrDefault();

            if (victim is null) break;
            await EvictAsync(victim);
        }

        CoreWebView2Controller controller;
        try
        {
            controller = await _environment
                .CreateCoreWebView2ControllerAsync(_parentHwnd, CreateControllerOptions())
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Log.Error("Could not create WebView2 controller", ex);
            throw;
        }

        var entry = new ViewEntry { Tab = tab, Controller = controller };

        // Only a freshly created view needs its scroll position restored: a live
        // (possibly suspended) view kept it on its own. Set it before Navigate so
        // NavigationCompleted cannot beat us to it.
        entry.PendingScrollY = restoreScrollY;

        try
        {
            // Use the current UI background so the web page doesn't flash the
            // opposite theme before it paints.
            try
            {
                controller.DefaultBackgroundColor = UI.Theme.BackgroundForWebView;
            }
            catch
            {
                controller.DefaultBackgroundColor = DefaultBackground;
            }
            controller.Bounds = _boundsProvider();
            controller.IsVisible = false;
            controller.AllowExternalDrop = false;
        }
        catch (Exception ex)
        {
            Log.Warn("Controller setup: " + ex.Message);
        }

        lock (_gate)
        {
            _views[tab.Id] = entry;
        }

        ViewCreated?.Invoke(entry);

        try
        {
            entry.WebView.Navigate(string.IsNullOrWhiteSpace(tab.Url) ? "about:blank" : tab.Url);
        }
        catch (Exception ex)
        {
            Log.Error("Initial navigation failed: " + tab.Url, ex);
        }

        await ShowAsync(entry);
        return entry;
    }

    private async Task ShowAsync(ViewEntry entry)
    {
        // Mark the new view active before suspending the others. SuspendAsync()
        // deliberately refuses to suspend the active view, and the previous active
        // view is exactly the one that now has to be suspended.
        Active = entry;

        foreach (var other in Snapshot())
        {
            if (ReferenceEquals(other, entry)) continue;
            try
            {
                other.Controller.IsVisible = false;
                other.WebView.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            }
            catch (Exception ex)
            {
                Log.Warn("Hiding view: " + ex.Message);
            }

            if (!other.Suspended) await SuspendAsync(other);
        }

        try
        {
            if (entry.Suspended)
            {
                entry.Controller.IsVisible = true;
                try
                {
                    entry.WebView.Resume();
                }
                catch (Exception ex)
                {
                    Log.Warn("Resume failed, reloading instead: " + ex.Message);
                    entry.WebView.Reload();
                }

                entry.Suspended = false;
            }

            entry.Controller.Bounds = _boundsProvider();
            entry.Controller.IsVisible = true;
            entry.WebView.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
            entry.LastUsedUtc = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            Log.Error("Activating view failed", ex);
            return;
        }

        try
        {
            entry.Controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
        }
        catch
        {
            // Focus is cosmetic; never fatal.
        }

        ViewActivated?.Invoke(entry);
        await Task.CompletedTask;
    }

    public async Task SuspendAsync(ViewEntry entry)
    {
        if (ReferenceEquals(entry, Active) || entry.Suspended || entry.Dead) return;

        try
        {
            entry.Controller.IsVisible = false;
            entry.WebView.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            entry.Suspended = await entry.WebView.TrySuspendAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Log.Warn("Suspend failed (runtime may not support it): " + ex.Message);
            entry.Suspended = false;
        }
    }

    public async Task EvictAsync(ViewEntry entry)
    {
        lock (_gate)
        {
            _views.Remove(entry.Tab.Id);
        }

        if (ReferenceEquals(Active, entry)) Active = null;

        try
        {
            entry.Controller.Close();
        }
        catch (Exception ex)
        {
            Log.Warn("Closing controller: " + ex.Message);
        }

        ViewEvicted?.Invoke(entry);
        await Task.CompletedTask;
    }

    /// <summary>Evict least-recently-used background views until 'desired' remain.</summary>
    public async Task ShrinkAsync(int desired)
    {
        desired = Math.Max(1, desired);
        while (Count > desired)
        {
            var victim = Snapshot()
                .Where(v => !ReferenceEquals(v, Active))
                .OrderBy(v => v.LastUsedUtc)
                .FirstOrDefault();

            if (victim is null) break;
            await EvictAsync(victim);
        }
    }

    /// <summary>Evict every background view, keeping only the active one alive.
    /// Used for aggressive memory saving and deep-sleep wake preparation.</summary>
    public async Task EvictAllBackgroundAsync()
    {
        foreach (var view in Snapshot().Where(v => !ReferenceEquals(v, Active)).ToList())
        {
            await EvictAsync(view);
        }
    }

    public void SetMemoryTarget(bool low)
    {
        var target = low
            ? CoreWebView2MemoryUsageTargetLevel.Low
            : CoreWebView2MemoryUsageTargetLevel.Normal;

        foreach (var view in Snapshot())
        {
            try
            {
                if (ReferenceEquals(view, Active) || low)
                    view.WebView.MemoryUsageTargetLevel = target;
            }
            catch
            {
                // ignore
            }
        }
    }

    public void UpdateBounds()
    {
        if (Active is null) return;
        try
        {
            Active.Controller.Bounds = _boundsProvider();
        }
        catch
        {
            // ignore
        }
    }

    public async Task CloseAllAsync()
    {
        foreach (var view in Snapshot())
        {
            await EvictAsync(view);
        }

        Active = null;
    }

    public async ValueTask DisposeAsync() => await CloseAllAsync();
}
