using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text.Json;
using EcoBrowse.Core;
using EcoBrowse.Core.AdBlock;
using EcoBrowse.Core.Extensions;
using EcoBrowse.Core.Memory;
using EcoBrowse.Core.Navigation;
using EcoBrowse.Core.Settings;
using EcoBrowse.Core.Tabs;
using Microsoft.Web.WebView2.Core;

namespace EcoBrowse.UI;

public sealed class MainForm : Form
{
    private readonly AppSettings _settings;
    private readonly bool _inPrivate;
    private readonly int _benchTabs;
    private readonly TabManager _tabs = new();
    private readonly AdBlocker _blocker;
    private readonly MemoryGovernor _governor = new();
    private readonly DownloadTracker _downloads = new();
    private readonly List<string> _closedUrls = new();
    private UserscriptIndex _userscripts;

    private BrowserEnvironment? _browserEnvironment;
    private WebViewPool? _pool;
    private ExtensionManager? _extensions;
    private DownloadsForm? _downloadsForm;

    private readonly TabStrip _tabStrip = new();
    private readonly Omnibox _address = new();
    private readonly Panel _viewport = new();
    private readonly NewTabPage _newTabPage = new();
    private readonly Label _statusLabel;
    private readonly Label _metricsLabel;
    private readonly FlatToolButton _backButton;
    private readonly FlatToolButton _forwardButton;
    private readonly FlatToolButton _reloadButton;
    private readonly FlatToolButton _adblockButton;
    private readonly FlatToolButton _dataSaverButton;
    private readonly FlatToolButton _extensionButton;
    private readonly FlatToolButton _menuButton;
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _governorTimer = new() { Interval = 3000 };

    private DateTime _lastActivityUtc = DateTime.UtcNow;
    private bool _deepSleeping;
    private bool _governorBusy;
    private double _zoom = 1.0;
    private bool _closing;
    private readonly ShortcutFilter _shortcutFilter;

    public MainForm(AppSettings settings, bool inPrivate, string? startUrl, int benchTabs = 0)
    {
        _settings = settings;
        _inPrivate = inPrivate;
        _benchTabs = benchTabs;
        _blocker = new AdBlocker(HostBlockList.LoadFile(AppPaths.BlockListFile), settings.AdBlockEnabled);
        _userscripts = UserscriptIndex.Load(AppPaths.UserscriptsDir);

        Text = inPrivate ? "EcoBrowse — Riêng tư" : "EcoBrowse";
        Theme.StyleForm(this);

        try
        {
            // WinForms does not automatically use the executable icon for the title bar.
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? Icon;
        }
        catch
        {
            // keep the default icon if the executable has no associated icon
        }
        Size = new Size(1280, 820);
        MinimumSize = new Size(840, 520);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        _backButton = MakeButton(GlyphKind.Back, "Quay lại (Alt+←)");
        _forwardButton = MakeButton(GlyphKind.Forward, "Tiến (Alt+→)");
        _reloadButton = MakeButton(GlyphKind.Reload, "Tải lại (Ctrl+R)");
        _adblockButton = MakeButton(GlyphKind.Shield, "Chặn quảng cáo / tracker", toggle: true);
        _dataSaverButton = MakeButton(GlyphKind.ImageOff, "Tiết kiệm dữ liệu: tắt ảnh (cần khởi động lại)", toggle: true);
        _extensionButton = MakeButton(GlyphKind.Extensions, "Extension");
        _menuButton = MakeButton(GlyphKind.Menu, "Menu");

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Muted,
            Font = Theme.UiSmall,
            AutoEllipsis = true,
            Text = "Sẵn sàng"
        };

        _metricsLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Theme.Muted,
            Font = Theme.UiSmall,
            AutoSize = true,
            Text = ""
        };

        BuildLayout();
        WireEvents();
        LoadSession(startUrl);
        UpdateChrome();
        _adblockButton.Checked = _settings.AdBlockEnabled;
        _dataSaverButton.Checked = _settings.DataSaver;

        _shortcutFilter = new ShortcutFilter(this);
        Application.AddMessageFilter(_shortcutFilter);
    }

    private FlatToolButton MakeButton(GlyphKind glyph, string tooltip, bool toggle = false)
    {
        var button = new FlatToolButton(glyph, tooltip, toggle);
        _toolTip.SetToolTip(button, tooltip);
        return button;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.Bg,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

        _viewport.Dock = DockStyle.Fill;
        _viewport.BackColor = Theme.Bg;
        _viewport.Margin = new Padding(0);
        _viewport.Controls.Add(_newTabPage);

        root.Controls.Add(_tabStrip, 0, 0);
        root.Controls.Add(BuildToolbar(), 0, 1);
        root.Controls.Add(_viewport, 0, 2);
        root.Controls.Add(BuildStatusBar(), 0, 3);

        Controls.Add(root);
    }

    private Control BuildToolbar()
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Toolbar,
            Padding = new Padding(6, 2, 6, 2),
            Margin = new Padding(0)
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var left = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            BackColor = Theme.Toolbar
        };
        left.Controls.AddRange(new Control[] { _backButton, _forwardButton, _reloadButton });

        _address.Dock = DockStyle.Fill;
        _address.Margin = new Padding(8, 7, 8, 7);
        _address.BackColor = Theme.Toolbar;

        var right = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            BackColor = Theme.Toolbar
        };
        right.Controls.AddRange(new Control[] { _adblockButton, _dataSaverButton, _extensionButton, _menuButton });

        bar.Controls.Add(left, 0, 0);
        bar.Controls.Add(_address, 1, 0);
        bar.Controls.Add(right, 2, 0);
        return bar;
    }

    private Control BuildStatusBar()
    {
        var status = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.StatusBg,
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(0)
        };
        status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        status.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.Controls.Add(_statusLabel, 0, 0);
        status.Controls.Add(_metricsLabel, 1, 0);
        status.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, 0, 0, status.Width, 0);
        };
        return status;
    }

    private void WireEvents()
    {
        _tabStrip.TabActivated += id =>
        {
            var tab = _tabs.Find(id);
            if (tab is not null) _ = ActivateTabAsync(tab);
        };
        _tabStrip.TabCloseRequested += id => _ = CloseTabAsync(_tabs.Find(id));
        _tabStrip.NewTabRequested += () => _ = OpenTabAsync(_settings.HomePage);

        _newTabPage.SearchRequested += text => _ = NavigateAsync(text);
        _newTabPage.ShortcutRequested += url => _ = NavigateAsync(url);

        _backButton.Click += (_, _) => GoBack();
        _forwardButton.Click += (_, _) => GoForward();
        _reloadButton.Click += (_, _) => Reload();
        _adblockButton.Click += (_, _) => ToggleAdBlock();
        _dataSaverButton.Click += (_, _) => ToggleDataSaver();
        _extensionButton.Click += (_, _) => _ = ShowExtensionsMenuAsync();
        _menuButton.Click += (_, _) => ShowMainMenu();

        _address.Submitted += text => _ = NavigateAsync(text);
        _address.Cancelled += () =>
        {
            SetAddress(_tabs.Active?.Url ?? "");
            FocusPage();
        };

        _tabs.Changed += UpdateChrome;

        _governorTimer.Tick += OnGovernorTick;
        Shown += OnShown;
        Activated += (_, _) =>
        {
            _lastActivityUtc = DateTime.UtcNow;
            if (_deepSleeping) _ = WakeFromDeepSleepAsync();
        };
        Resize += (_, _) =>
        {
            _pool?.UpdateBounds();
            if (WindowState != FormWindowState.Minimized && _deepSleeping)
                _ = WakeFromDeepSleepAsync();
        };
        DpiChanged += (_, _) => _pool?.UpdateBounds();
        FormClosing += (_, _) => Cleanup();
    }

    private void LoadSession(string? startUrl)
    {
        var fallback = UrlNormalizer.Normalize(startUrl, _settings.SearchUrl, _settings.HomePage, _settings.HttpsOnly);

        if (_inPrivate)
        {
            _tabs.LoadFrom(null, fallback);
            return;
        }

        Session? session = null;
        try
        {
            if (File.Exists(AppPaths.SessionFile))
                session = JsonSerializer.Deserialize<Session>(File.ReadAllText(AppPaths.SessionFile));
        }
        catch (Exception ex)
        {
            Log.Warn("Could not read session: " + ex.Message);
        }

        _tabs.LoadFrom(session, fallback);

        if (startUrl is not null && session is not null)
        {
            _tabs.Open(fallback);
        }
    }

    private async void OnShown(object? sender, EventArgs e)
    {
        _governorTimer.Start();

        if (_tabs.Active is null) return;

        // The built-in page needs no engine at all: this is what keeps startup light.
        if (InternalPages.IsNewTab(_tabs.Active.Url))
        {
            ShowNewTabPage(_tabs.Active);
            return;
        }

        try
        {
            await EnsureEngineAsync();
            await ActivateTabAsync(_tabs.Active);
        }
        catch (Exception ex)
        {
            Log.Error("Engine startup failed", ex);
            MessageBox.Show(this,
                "Không khởi tạo được WebView2.\n\n" + ex.Message +
                "\n\nHãy cài Microsoft Edge WebView2 Runtime:\n" +
                "  winget install Microsoft.EdgeWebView2Runtime\n\n" +
                "Log: " + AppPaths.LogFile,
                "EcoBrowse", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task EnsureEngineAsync()
    {
        if (_browserEnvironment is not null) return;

        _browserEnvironment = await BrowserEnvironment.CreateAsync(_settings, _inPrivate);

        _pool = new WebViewPool(
            _browserEnvironment.Environment,
            _viewport.Handle,
            () => _viewport.ClientRectangle,
            _browserEnvironment.ProfileName,
            _inPrivate,
            _settings.MaxLiveViews);

        _pool.ViewCreated += OnViewCreated;

        _extensions = new ExtensionManager(_settings);

        if (_settings.ExtensionsEnabled && !_browserEnvironment.SupportsExtensions)
        {
            SetStatus("WebView2 runtime quá cũ để dùng extension — hãy cập nhật Edge WebView2 Runtime.");
        }
        else
        {
            SetStatus("WebView2 " + _browserEnvironment.RuntimeVersion);
        }

        // Benchmark helper: --bench-tabs=N pre-opens N live views of the start URL.
        if (_benchTabs > 1)
        {
            var url = _tabs.Active?.Url ?? _settings.HomePage;
            var count = Math.Min(_benchTabs, 12);
            for (var i = 1; i < count; i++)
            {
                var extra = _tabs.Open(url);
                await ActivateTabAsync(extra);
            }

            if (_tabs.Tabs.Count > 0) await ActivateTabAsync(_tabs.Tabs[0]);
            SetStatus($"Bench: {_tabs.Tabs.Count} tab · {_pool?.Count ?? 0} view");
        }
    }

    private void OnViewCreated(ViewEntry entry)
    {
        var webView = entry.WebView;

        _extensions ??= new ExtensionManager(_settings);
        try
        {
            _extensions.Attach(webView.Profile);
        }
        catch (Exception ex)
        {
            Log.Warn("Attach profile: " + ex.Message);
        }

        try
        {
            var settings = webView.Settings;
            settings.AreDevToolsEnabled = true;
            settings.AreDefaultContextMenusEnabled = true;
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = true;
            settings.IsPasswordAutosaveEnabled = false;
            settings.IsGeneralAutofillEnabled = false;
            settings.IsSwipeNavigationEnabled = false;

            // Hardening: we never bridge native objects or post web messages, so turn
            // those channels off. Chromium's own shortcut handling is also disabled so
            // only the shortcuts implemented by EcoBrowse fire.
            settings.IsWebMessageEnabled = false;
            settings.AreHostObjectsAllowed = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
            settings.IsReputationCheckingRequired = true;
        }
        catch (Exception ex)
        {
            Log.Warn("Settings: " + ex.Message);
        }

        try
        {
            webView.Profile.PreferredTrackingPreventionLevel = _settings.StrictTrackingPrevention
                ? CoreWebView2TrackingPreventionLevel.Strict
                : CoreWebView2TrackingPreventionLevel.Balanced;
        }
        catch (Exception ex)
        {
            Log.Warn("Tracking prevention: " + ex.Message);
        }

        try
        {
            webView.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        }
        catch (Exception ex)
        {
            Log.Warn("AddWebResourceRequestedFilter: " + ex.Message);
        }

        webView.WebResourceRequested += (_, e) => HandleResourceRequest(webView, e);
        webView.NavigationStarting += (_, e) => HandleNavigationStarting(entry, e);
        webView.SourceChanged += (_, _) => HandleSourceChanged(entry);
        webView.DocumentTitleChanged += (_, _) => HandleTitleChanged(entry);
        webView.HistoryChanged += (_, _) => UpdateNavButtons();
        webView.NavigationCompleted += async (_, e) => await HandleNavigationCompletedAsync(entry, e);
        webView.NewWindowRequested += (_, e) => HandleNewWindow(e);
        webView.DOMContentLoaded += async (_, _) => await RunUserscriptsAsync(entry);
        webView.ProcessFailed += (_, e) => HandleProcessFailed(entry, e);
        webView.DownloadStarting += (_, e) => HandleDownloadStarting(e);
        webView.PermissionRequested += (_, e) => HandlePermissionRequest(e);

        try
        {
            entry.Controller.ZoomFactor = _zoom;
        }
        catch
        {
            // ignore
        }
    }

    private void HandleResourceRequest(CoreWebView2 webView, CoreWebView2WebResourceRequestedEventArgs e)
    {
        try
        {
            if (e.ResourceContext == CoreWebView2WebResourceContext.Document) return;
            if (!_blocker.ShouldBlock(e.Request.Uri)) return;

            e.Response = webView.Environment.CreateWebResourceResponse(
                new MemoryStream(Array.Empty<byte>()), 403, "Blocked", "content-type: text/plain");
        }
        catch (Exception ex)
        {
            Log.Warn("Adblock request handling: " + ex.Message);
        }
    }

    private void HandleNavigationStarting(ViewEntry entry, CoreWebView2NavigationStartingEventArgs e)
    {
        try
        {
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var target) || !IsAllowedScheme(e.Uri))
            {
                e.Cancel = true;
                SetStatus("Đã chặn giao thức không an toàn: " + e.Uri);
                return;
            }

            // A remote page must never be able to open a local file:// path.
            if (target.Scheme.Equals(Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase) &&
                Uri.TryCreate(entry.WebView.Source, UriKind.Absolute, out var currentSource) &&
                IsRemote(currentSource))
            {
                e.Cancel = true;
                SetStatus("Đã chặn trang web mở tệp cục bộ.");
                return;
            }

            // Optional HTTPS-only mode. Try once per view so a site that truly has no
            // HTTPS support falls back instead of looping between http and https.
            if (_settings.HttpsOnly &&
                target.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !UrlNormalizer.IsLocalOrPrivate(target.Host))
            {
                if (!entry.HttpsUpgradeTried)
                {
                    entry.HttpsUpgradeTried = true;
                    e.Cancel = true;
                    SetStatus("Đang nâng cấp lên HTTPS: " + target.Host);

                    var secure = UrlNormalizer.UpgradeToHttps(target);
                    BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            entry.WebView.Navigate(secure);
                        }
                        catch (Exception ex)
                        {
                            Log.Warn("HTTPS upgrade: " + ex.Message);
                        }
                    }));

                    return;
                }

                entry.HttpsUpgradeTried = false;
            }

            entry.Tab.IsSuspended = false;
            entry.NavigationKind = e.NavigationKind;
            if (ReferenceEquals(entry.Tab, _tabs.Active)) SetAddress(e.Uri);
        }
        catch (Exception ex)
        {
            Log.Warn("NavigationStarting: " + ex.Message);
        }
    }

    private static bool IsRemote(Uri uri) =>
        uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
        uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    private void HandleSourceChanged(ViewEntry entry)
    {
        try
        {
            if (ReferenceEquals(entry.Tab, _tabs.Active) && !InternalPages.IsNewTab(entry.Tab.Url))
                SetAddress(entry.WebView.Source);
        }
        catch
        {
            // ignore
        }
    }

    private void HandleTitleChanged(ViewEntry entry)
    {
        try
        {
            var title = entry.WebView.DocumentTitle;
            entry.Tab.Title = string.IsNullOrWhiteSpace(title) ? "Tab mới" : title;
            UpdateTabStrip();
        }
        catch
        {
            // ignore
        }
    }

    private async Task HandleNavigationCompletedAsync(ViewEntry entry, CoreWebView2NavigationCompletedEventArgs e)
    {
        try
        {
            if (!e.IsSuccess)
            {
                if (e.WebErrorStatus is not CoreWebView2WebErrorStatus.OperationCanceled
                    and not CoreWebView2WebErrorStatus.ConnectionAborted)
                {
                    SetStatus("Lỗi tải trang: " + e.WebErrorStatus);
                }

                return;
            }

            var url = entry.WebView.Source;
            var tab = entry.Tab;

            // Back/forward must move the index, not append a new entry, otherwise the
            // tab's own history (used after its view is evicted) gets corrupted.
            var moved = false;
            if (entry.NavigationKind == CoreWebView2NavigationKind.BackOrForward)
            {
                if (tab.HistoryIndex > 0 &&
                    string.Equals(tab.History[tab.HistoryIndex - 1], url, StringComparison.Ordinal))
                {
                    moved = tab.StepBack();
                }
                else if (tab.HistoryIndex >= 0 &&
                         tab.HistoryIndex + 1 < tab.History.Count &&
                         string.Equals(tab.History[tab.HistoryIndex + 1], url, StringComparison.Ordinal))
                {
                    moved = tab.StepForward();
                }
            }

            if (moved)
            {
                if (!string.Equals(tab.CurrentHistoryUrl, url, StringComparison.Ordinal))
                    tab.RecordNavigation(url);
                tab.Url = url;
            }
            else
            {
                tab.RecordNavigation(url);
            }

            entry.HttpsUpgradeTried = false;

            if (!string.IsNullOrWhiteSpace(entry.WebView.DocumentTitle))
                entry.Tab.Title = entry.WebView.DocumentTitle;

            if (ReferenceEquals(entry.Tab, _tabs.Active)) SetAddress(url);
            UpdateChrome();

            if (entry.PendingScrollY > 0)
            {
                var y = entry.PendingScrollY.ToString(CultureInfo.InvariantCulture);
                entry.PendingScrollY = 0;
                await entry.WebView.ExecuteScriptAsync($"window.scrollTo(0,{y});");
            }

            SetStatus(url);
        }
        catch (Exception ex)
        {
            Log.Warn("NavigationCompleted: " + ex.Message);
        }
    }

    private void HandleNewWindow(CoreWebView2NewWindowRequestedEventArgs e)
    {
        try
        {
            e.Handled = true;

            // Popups without a user gesture are the classic drive-by ad vector.
            if (!e.IsUserInitiated)
            {
                SetStatus("Đã chặn cửa sổ bật lên tự động.");
                return;
            }

            if (string.IsNullOrWhiteSpace(e.Uri) || !IsAllowedScheme(e.Uri)) return;
            _ = OpenTabAsync(e.Uri);
        }
        catch (Exception ex)
        {
            Log.Warn("NewWindowRequested: " + ex.Message);
        }
    }

    private async Task RunUserscriptsAsync(ViewEntry entry)
    {
        try
        {
            var url = entry.WebView.Source;
            foreach (var script in _userscripts.Matching(url))
            {
                try
                {
                    await entry.WebView.ExecuteScriptAsync(script.Code);
                }
                catch (Exception ex)
                {
                    Log.Warn($"Userscript '{script.Name}' failed: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Userscript pass: " + ex.Message);
        }
    }

    private void HandleProcessFailed(ViewEntry entry, CoreWebView2ProcessFailedEventArgs e)
    {
        Log.Warn($"ProcessFailed: kind={e.ProcessFailedKind} reason={e.Reason}");
        entry.Dead = true;

        if (ReferenceEquals(entry.Tab, _tabs.Active))
        {
            SetStatus("Tiến trình trang gặp sự cố — đang tải lại…");
            try
            {
                entry.WebView.Reload();
                entry.Dead = false;
            }
            catch (Exception ex)
            {
                Log.Error("Reload after process failure", ex);
            }
        }
        else
        {
            SetStatus("Một tab nền gặp sự cố; sẽ tải lại khi bạn mở.");
        }
    }

    private void HandleDownloadStarting(CoreWebView2DownloadStartingEventArgs e)
    {
        try
        {
            var suggested = Path.GetFileName(e.ResultFilePath);
            if (string.IsNullOrWhiteSpace(suggested)) suggested = "download";
            suggested = SanitizeFileName(suggested);

            e.ResultFilePath = UniquePath(Path.Combine(AppPaths.DownloadsDir, suggested));

            // Handled=true only suppresses Edge's own download bubble; the download
            // still runs. Our tracker is the single download UI.
            e.Handled = true;

            var item = _downloads.Track(e.DownloadOperation);
            SetStatus("Đang tải: " + item.FileName);
        }
        catch (Exception ex)
        {
            Log.Error("DownloadStarting", ex);
            e.Cancel = true;
        }
    }

    private void HandlePermissionRequest(CoreWebView2PermissionRequestedEventArgs e)
    {
        try
        {
            var secure = Uri.TryCreate(e.Uri, UriKind.Absolute, out var origin) &&
                         origin.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

            // Clipboard read is the only permission we allow, and only for a real user
            // gesture on an HTTPS origin. Everything else is denied by default.
            e.State = e.PermissionKind switch
            {
                CoreWebView2PermissionKind.ClipboardRead when secure && e.IsUserInitiated
                    => CoreWebView2PermissionState.Allow,
                _ => CoreWebView2PermissionState.Deny
            };
        }
        catch (Exception ex)
        {
            Log.Warn("PermissionRequested: " + ex.Message);
            try
            {
                e.State = CoreWebView2PermissionState.Deny;
            }
            catch
            {
                // ignore
            }
        }
    }

    private async void OnGovernorTick(object? sender, EventArgs e)
    {
        // The timer does not wait for an async handler. Skip overlapping ticks so the
        // pool is never mutated while the previous decision is still being applied.
        if (_governorBusy) return;
        _governorBusy = true;

        try
        {
            if (_pool is null || _browserEnvironment is null) return;

            var minimized = WindowState == FormWindowState.Minimized || !Visible;
            var focused = ContainsFocus;
            if (!minimized && focused) _lastActivityUtc = DateTime.UtcNow;

            long totalMb = 0;
            var processCount = 0;
            try
            {
                totalMb = ProcessTree.TotalWorkingSetMB(Environment.ProcessId, out processCount);
            }
            catch (Exception ex)
            {
                Log.Warn("Memory measurement: " + ex.Message);
            }

            var decision = _governor.Evaluate(
                _settings,
                DateTime.UtcNow,
                _lastActivityUtc,
                !minimized,
                focused,
                Math.Max(1, _pool.Count),
                totalMb);

            if (decision.DeepSleep && !_deepSleeping)
                await DeepSleepAsync();
            else if (_deepSleeping && !minimized && Visible)
                await WakeFromDeepSleepAsync();

            if (!_deepSleeping && decision.DesiredLiveViews > 0 &&
                _pool.Count > Math.Max(1, decision.DesiredLiveViews))
            {
                await _pool.ShrinkAsync(decision.DesiredLiveViews);
            }

            if (!_deepSleeping) _pool.SetMemoryTarget(decision.UseLowMemoryTarget);

            _metricsLabel.Text =
                $"{totalMb} MB · {processCount} proc · {_pool.Count}/{Math.Max(1, _settings.MaxLiveViews)} view · chặn {_blocker.BlockedCount}";
            _adblockButton.Checked = _blocker.Enabled;
            _dataSaverButton.Checked = _settings.DataSaver;
        }
        catch (Exception ex)
        {
            Log.Warn("Governor tick: " + ex.Message);
        }
        finally
        {
            _governorBusy = false;
        }
    }

    private async Task DeepSleepAsync()
    {
        if (_pool is null || _deepSleeping) return;
        _deepSleeping = true;

        try
        {
            foreach (var tab in _tabs.Tabs) tab.IsSuspended = true;
            if (LiveActive is ViewEntry live) await CaptureScrollAsync(live);
            await _pool.CloseAllAsync();
            UpdateTabStrip();
            SetStatus("Deep sleep: đã giải phóng bộ nhớ. Mở lại cửa sổ để khôi phục tab.");
        }
        catch (Exception ex)
        {
            Log.Warn("Deep sleep: " + ex.Message);
        }
    }

    private async Task WakeFromDeepSleepAsync()
    {
        if (!_deepSleeping || _closing) return;
        _deepSleeping = false;

        var tab = _tabs.Active;
        if (tab is null) return;

        try
        {
            await ActivateTabAsync(tab);
        }
        catch (Exception ex)
        {
            Log.Error("Wake from deep sleep", ex);
        }
    }

    private async Task ActivateTabAsync(Tab tab)
    {
        try
        {
            var previous = _pool?.Active;
            if (previous is not null &&
                !_newTabPage.Visible &&
                !ReferenceEquals(previous.Tab, tab))
                await CaptureScrollAsync(previous);

            _tabs.Activate(tab);

            if (InternalPages.IsNewTab(tab.Url))
            {
                ShowNewTabPage(tab);
                return;
            }

            await EnsureEngineAsync();
            if (_pool is null) return;

            _newTabPage.Visible = false;

            var view = await _pool.ActivateAsync(tab, tab.ScrollY);

            tab.IsSuspended = false;

            _extensions?.Attach(view.WebView.Profile);

            // Zoom is a browser-wide setting; reapply it so a view that kept an old
            // factor from an earlier session does not "jump" when re-activated.
            try
            {
                view.Controller.ZoomFactor = _zoom;
            }
            catch
            {
                // ignore
            }

            SetAddress(tab.Url);
            UpdateChrome();
        }
        catch (Exception ex)
        {
            Log.Error("Activate tab failed: " + tab.Url, ex);
            SetStatus("Không mở được tab: " + ex.Message);
        }
    }

    /// <summary>
    /// Shows the native new tab page and hides any live WebView behind it. The hidden
    /// controller is kept alive by the pool so returning to that tab stays instant.
    /// </summary>
    private void ShowNewTabPage(Tab tab)
    {
        _tabs.Activate(tab);

        if (_pool?.Active is ViewEntry active)
        {
            try
            {
                active.Controller.IsVisible = false;
            }
            catch (Exception ex)
            {
                Log.Warn("Hiding view for new tab: " + ex.Message);
            }
        }

        _newTabPage.Visible = true;
        _newTabPage.BringToFront();
        _newTabPage.FocusSearch();

        SetAddress(InternalPages.NewTab);
        UpdateChrome();
    }

    /// <summary>The live view, but only when it belongs to the tab that is actually shown.</summary>
    private ViewEntry? LiveActive =>
        _pool?.Active is ViewEntry view && ReferenceEquals(view.Tab, _tabs.Active) ? view : null;

    private async Task CaptureScrollAsync(ViewEntry entry)
    {
        try
        {
            var json = await entry.WebView.ExecuteScriptAsync("window.scrollY");
            if (double.TryParse(json, NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                entry.Tab.ScrollY = y;
        }
        catch
        {
            // ignore
        }
    }

    private async Task OpenTabAsync(string url)
    {
        if (_tabs.Tabs.Count >= _tabs.MaxTabs)
        {
            // Trim through the normal close path so its live view is evicted too;
            // silently dropping the tab in TabManager would leave an orphan view.
            var victim = _tabs.Tabs.FirstOrDefault(t => !ReferenceEquals(t, _tabs.Active));
            if (victim is not null) await CloseTabAsync(victim);
        }

        var normalized = UrlNormalizer.Normalize(url, _settings.SearchUrl, _settings.HomePage, _settings.HttpsOnly);
        var tab = _tabs.Open(normalized);
        UpdateTabStrip();

        await ActivateTabAsync(tab);
    }

    private async Task NavigateAsync(string input)
    {
        var url = UrlNormalizer.Normalize(input, _settings.SearchUrl, _settings.HomePage, _settings.HttpsOnly);
        var tab = _tabs.Active;
        if (tab is null)
        {
            await OpenTabAsync(url);
            return;
        }

        try
        {
            if (InternalPages.IsNewTab(url))
            {
                if (!InternalPages.IsNewTab(tab.Url))
                {
                    // Leaving a web page for the built-in page: remember its scroll
                    // position, then drop the live view instead of loading the
                    // internal address into Chromium.
                    if (LiveActive is ViewEntry current) await CaptureScrollAsync(current);

                    if (_pool?.Find(tab.Id) is ViewEntry view)
                    {
                        try
                        {
                            await _pool.EvictAsync(view);
                        }
                        catch (Exception ex)
                        {
                            Log.Warn("Evict for new tab: " + ex.Message);
                        }
                    }

                    tab.History.Clear();
                    tab.HistoryIndex = -1;
                    tab.Url = url;
                    tab.RecordNavigation(url);
                }

                ShowNewTabPage(tab);
                return;
            }

            // The built-in page is not a real history entry: make the first web page
            // replace it so "back" never tries to load eco://newtab in Chromium.
            if (InternalPages.IsNewTab(tab.Url))
            {
                tab.History.Clear();
                tab.HistoryIndex = -1;
                tab.Url = url;
            }

            if (LiveActive is ViewEntry active)
                active.WebView.Navigate(url);
            else
            {
                if (!InternalPages.IsNewTab(url)) tab.Url = url;
                await ActivateTabAsync(tab);
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Navigate: " + ex.Message);
        }

        SetAddress(url);
        FocusPage();
    }

    private async Task CloseTabAsync(Tab? tab)
    {
        if (tab is null) return;

        var wasActive = ReferenceEquals(tab, _tabs.Active);

        if (_pool is not null)
        {
            var view = _pool.Find(tab.Id);
            if (view is not null)
            {
                try
                {
                    await _pool.EvictAsync(view);
                }
                catch (Exception ex)
                {
                    // A broken controller must not prevent the tab from closing.
                    Log.Warn("Evict on close: " + ex.Message);
                }
            }
        }

        _closedUrls.Add(tab.Url);
        if (_closedUrls.Count > 20) _closedUrls.RemoveAt(0);

        _tabs.Close(tab);

        if (_tabs.Tabs.Count == 0)
        {
            await OpenTabAsync(_settings.HomePage);
            return;
        }

        if (wasActive && _tabs.Active is not null)
            await ActivateTabAsync(_tabs.Active);
        else
            UpdateTabStrip();
    }

    private void ReopenClosedTab()
    {
        if (_closedUrls.Count == 0) return;
        var url = _closedUrls[^1];
        _closedUrls.RemoveAt(_closedUrls.Count - 1);
        _ = OpenTabAsync(url);
    }

    private void GoBack()
    {
        if (LiveActive is ViewEntry active && active.WebView.CanGoBack)
        {
            active.WebView.GoBack();
            return;
        }

        var tab = _tabs.Active;
        if (tab is not null && tab.StepBack()) _ = ActivateTabAsync(tab);
    }

    private void GoForward()
    {
        if (LiveActive is ViewEntry active && active.WebView.CanGoForward)
        {
            active.WebView.GoForward();
            return;
        }

        var tab = _tabs.Active;
        if (tab is not null && tab.StepForward()) _ = ActivateTabAsync(tab);
    }

    private void Reload()
    {
        if (LiveActive is ViewEntry active)
        {
            try
            {
                active.WebView.Reload();
                SetStatus("Đang tải lại…");
            }
            catch (Exception ex)
            {
                Log.Warn("Reload: " + ex.Message);
            }

            return;
        }

        var tab = _tabs.Active;
        if (tab is not null) _ = ActivateTabAsync(tab);
    }

    private void Stop()    {
        try
        {
            LiveActive?.WebView.Stop();
            SetStatus("Đã dừng.");
        }
        catch
        {
            // ignore
        }
    }

    private void SetZoom(double factor)
    {
        _zoom = Math.Clamp(Math.Round(factor, 2), 0.5, 2.0);

        if (_pool is not null)
        {
            foreach (var view in _pool.Snapshot())
            {
                try
                {
                    view.Controller.ZoomFactor = _zoom;
                }
                catch
                {
                    // ignore
                }
            }
        }

        SetStatus($"Zoom: {_zoom * 100:0}%");
    }

    private void ToggleFullscreen()
    {
        if (FormBorderStyle == FormBorderStyle.None)
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = FormWindowState.Normal;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
    }

    private void OpenDevTools()
    {
        try
        {
            LiveActive?.WebView.OpenDevToolsWindow();
        }
        catch (Exception ex)
        {
            Log.Warn("DevTools: " + ex.Message);
        }
    }

    private async Task FindAsync()
    {
        var query = Prompt.ShowText(this, "Tìm trong trang", "Nhập nội dung cần tìm:");
        if (string.IsNullOrWhiteSpace(query)) return;

        try
        {
            if (LiveActive is ViewEntry active)
                await active.WebView.ExecuteScriptAsync(
                    $"window.find({JsonSerializer.Serialize(query)}, false, false, true);");
        }
        catch (Exception ex)
        {
            Log.Warn("Find: " + ex.Message);
        }
    }

    private void FocusAddress()
    {
        _address.FocusInput();
    }

    private void FocusPage()
    {
        if (_newTabPage.Visible)
        {
            _newTabPage.FocusSearch();
            return;
        }

        try
        {
            LiveActive?.Controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
        }
        catch
        {
            // ignore
        }
    }

    private void SetAddress(string url)
    {
        if (_address.IsEditing) return;

        if (InternalPages.IsNewTab(url))
        {
            _address.SetSecurityState(SecurityState.Internal);
            _address.Text = "";
            return;
        }

        _address.SetSecurityState(ClassifySecurity(url));
        if (_address.Text == url) return;
        _address.Text = url;
    }

    private static SecurityState ClassifySecurity(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return SecurityState.Unknown;

        return uri.Scheme.ToLowerInvariant() switch
        {
            "https" => SecurityState.Secure,
            "http" => SecurityState.Insecure,
            "file" => SecurityState.Local,
            "about" or "chrome-extension" or "edge" or "eco" or "view-source" or "data" or "blob"
                => SecurityState.Internal,
            _ => SecurityState.Unknown
        };
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => SetStatus(text)));
            return;
        }

        _statusLabel.Text = text;
    }

    private void UpdateChrome()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(UpdateChrome));
            return;
        }

        UpdateTabStrip();
        UpdateNavButtons();
        if (_tabs.Active is not null) SetAddress(_tabs.Active.Url);
    }

    private void UpdateTabStrip()
    {
        var activeId = _tabs.Active?.Id;
        _tabStrip.SetTabs(_tabs.Tabs.Select(t => new TabViewItem(
            t.Id,
            string.IsNullOrWhiteSpace(t.Title) ? "Tab mới" : t.Title,
            activeId == t.Id,
            t.IsSuspended,
            t.Url)));
    }

    private void UpdateNavButtons()
    {
        var tab = _tabs.Active;
        var live = LiveActive;
        _backButton.Enabled = (live?.WebView.CanGoBack ?? false) || (tab?.CanGoBack ?? false);
        _forwardButton.Enabled = (live?.WebView.CanGoForward ?? false) || (tab?.CanGoForward ?? false);
    }

    private void ToggleAdBlock()
    {
        _blocker.Enabled = !_blocker.Enabled;
        _settings.AdBlockEnabled = _blocker.Enabled;
        _adblockButton.Checked = _blocker.Enabled;
        SaveSettings();
        SetStatus(_blocker.Enabled
            ? $"Đã bật chặn quảng cáo ({_blocker.List.Count:N0} tên miền)."
            : "Đã tắt chặn quảng cáo.");
    }

    private void ToggleDataSaver()
    {
        _settings.DataSaver = !_settings.DataSaver;
        _dataSaverButton.Checked = _settings.DataSaver;
        SaveSettings();
        SetStatus(_settings.DataSaver
            ? "Đã bật tiết kiệm dữ liệu (tắt ảnh) — cần khởi động lại EcoBrowse."
            : "Đã tắt tiết kiệm dữ liệu — cần khởi động lại EcoBrowse.");
    }

    private void ToggleHttpsOnly()
    {
        _settings.HttpsOnly = !_settings.HttpsOnly;
        SaveSettings();
        SetStatus(_settings.HttpsOnly
            ? "Đã bật: địa chỉ công khai sẽ được nâng cấp lên HTTPS khi có thể."
            : "Đã tắt chế độ chỉ HTTPS.");
    }

    private void ToggleStrictTracking()
    {
        _settings.StrictTrackingPrevention = !_settings.StrictTrackingPrevention;
        ApplyTrackingPrevention();
        SaveSettings();
        SetStatus(_settings.StrictTrackingPrevention
            ? "Đã bật chặn theo dõi nghiêm ngặt."
            : "Đã chuyển chặn theo dõi về mức cân bằng.");
    }

    private void ApplyTrackingPrevention()
    {
        if (_pool is null) return;
        var level = _settings.StrictTrackingPrevention
            ? CoreWebView2TrackingPreventionLevel.Strict
            : CoreWebView2TrackingPreventionLevel.Balanced;

        foreach (var view in _pool.Snapshot())
        {
            try
            {
                view.WebView.Profile.PreferredTrackingPreventionLevel = level;
            }
            catch
            {
                // Older runtimes may not expose this on every profile.
            }
        }
    }

    private void SaveSettings()
    {
        try
        {
            SettingsStore.Save(AppPaths.SettingsFile, _settings);
        }
        catch (Exception ex)
        {
            Log.Warn("Save settings: " + ex.Message);
        }
    }

    private void ShowMainMenu()
    {
        var menu = new ContextMenuStrip();
        Theme.StyleMenu(menu);

        void Add(string text, Action action, Keys keys = Keys.None, bool check = false, bool isChecked = false)
        {
            var item = new ToolStripMenuItem(text);
            if (check) item.Checked = isChecked;
            if (keys != Keys.None)
                item.ShortcutKeyDisplayString = new KeysConverter().ConvertToString(keys);
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        void Separator() => menu.Items.Add(new ToolStripSeparator());

        Add("Tab mới", () => _ = OpenTabAsync(_settings.HomePage), Keys.Control | Keys.T);
        Add("Mở lại tab vừa đóng", ReopenClosedTab, Keys.Control | Keys.Shift | Keys.T);
        Add("Cửa sổ riêng tư", OpenPrivateWindow, Keys.Control | Keys.Shift | Keys.N);
        Separator();
        Add("Tải xuống…", ShowDownloads);
        Add("Extension…", ShowExtensions);
        Separator();
        Add("Chặn quảng cáo / tracker", ToggleAdBlock, check: true, isChecked: _blocker.Enabled);
        Add("Tiết kiệm dữ liệu (tắt ảnh)", ToggleDataSaver, check: true, isChecked: _settings.DataSaver);
        Separator();
        Add("Luôn dùng HTTPS", ToggleHttpsOnly, check: true, isChecked: _settings.HttpsOnly);
        Add("Chặn theo dõi nghiêm ngặt", ToggleStrictTracking, check: true, isChecked: _settings.StrictTrackingPrevention);

        var liveMenu = new ToolStripMenuItem("Số WebView sống (RAM ↔ tốc độ)");
        for (var n = 1; n <= 8; n++)
        {
            var value = n;
            var item = new ToolStripMenuItem(value.ToString())
            {
                Checked = _settings.MaxLiveViews == value,
                CheckOnClick = false
            };
            item.Click += (_, _) => SetMaxLiveViews(value);
            liveMenu.DropDownItems.Add(item);
        }

        menu.Items.Add(liveMenu);

        Separator();
        Add("Xoá dữ liệu duyệt web…", () => _ = WipeDataAsync());
        Add("Mở ecobrowse.json", OpenSettingsFile);
        Add("Mở thư mục dữ liệu", () => OpenPath(AppPaths.DataDir));
        Add("Mở thư mục userscript", () => OpenPath(AppPaths.UserscriptsDir));
        Separator();
        Add("Phím tắt & giới thiệu", ShowAbout);
        Add("Thoát", Close);

        menu.Closed += (_, _) => menu.Dispose();
        menu.Show(_menuButton, new Point(0, _menuButton.Height));
    }

    private async Task ShowExtensionsMenuAsync()
    {
        _extensions ??= new ExtensionManager(_settings);

        var menu = new ContextMenuStrip();
        Theme.StyleMenu(menu);

        var manage = new ToolStripMenuItem("Quản lý extension…");
        manage.Click += (_, _) => ShowExtensions();
        menu.Items.Add(manage);
        menu.Items.Add(new ToolStripSeparator());

        try
        {
            if (!_extensions.Ready)
            {
                menu.Items.Add(new ToolStripMenuItem("Extension đang tắt (bật trong ecobrowse.json)") { Enabled = false });
            }
            else
            {
                var list = await _extensions.LoadAsync();
                if (list.Count == 0)
                {
                    menu.Items.Add(new ToolStripMenuItem("Chưa cài extension nào") { Enabled = false });
                }
                else
                {
                    foreach (var extension in list)
                    {
                        var item = new ToolStripMenuItem(extension.Name + (extension.Enabled ? "" : " (tắt)"))
                        {
                            Enabled = extension.Enabled
                        };
                        var id = extension.Id;
                        item.Click += (_, _) => OpenExtensionPopup(id);
                        menu.Items.Add(item);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            menu.Items.Add(new ToolStripMenuItem(ex.Message) { Enabled = false });
        }

        menu.Closed += (_, _) => menu.Dispose();
        menu.Show(_extensionButton, new Point(0, _extensionButton.Height));
    }

    private void ShowExtensions()
    {
        _extensions ??= new ExtensionManager(_settings);

        using var form = new ExtensionManagerForm(_extensions, OpenExtensionPopup);
        form.ShowDialog(this);

        // Extension list may have changed: refresh userscripts/extensions state.
        _userscripts = UserscriptIndex.Load(AppPaths.UserscriptsDir);
    }

    private void OpenExtensionPopup(string extensionId)
    {
        if (_browserEnvironment is null)
        {
            SetStatus("Chưa khởi tạo WebView2.");
            return;
        }

        try
        {
            var form = new ExtensionPopupForm(
                _browserEnvironment.Environment,
                _browserEnvironment.ProfileName,
                _inPrivate,
                extensionId);
            form.Show(this);
        }
        catch (Exception ex)
        {
            Log.Error("Extension popup", ex);
            SetStatus("Không mở được popup extension: " + ex.Message);
        }
    }

    private void ShowDownloads()
    {
        if (_downloadsForm is { IsDisposed: false })
        {
            _downloadsForm.Activate();
            return;
        }

        _downloadsForm = new DownloadsForm(_downloads);
        _downloadsForm.Show(this);
    }

    private async Task WipeDataAsync()
    {
        if (LiveActive is not ViewEntry active)
        {
            SetStatus("Chưa có dữ liệu để xoá.");
            return;
        }

        if (MessageBox.Show(this, "Xoá cookie, cache, lịch sử và dữ liệu trang?", "EcoBrowse",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        try
        {
            const CoreWebView2BrowsingDataKinds kinds =
                CoreWebView2BrowsingDataKinds.BrowsingHistory
                | CoreWebView2BrowsingDataKinds.Cookies
                | CoreWebView2BrowsingDataKinds.DownloadHistory
                | CoreWebView2BrowsingDataKinds.DiskCache
                | CoreWebView2BrowsingDataKinds.CacheStorage
                | CoreWebView2BrowsingDataKinds.LocalStorage
                | CoreWebView2BrowsingDataKinds.IndexedDb
                | CoreWebView2BrowsingDataKinds.WebSql
                | CoreWebView2BrowsingDataKinds.ServiceWorkers
                | CoreWebView2BrowsingDataKinds.AllDomStorage
                | CoreWebView2BrowsingDataKinds.FileSystems
                | CoreWebView2BrowsingDataKinds.GeneralAutofill
                | CoreWebView2BrowsingDataKinds.PasswordAutosave
                | CoreWebView2BrowsingDataKinds.Settings;

            await active.WebView.Profile.ClearBrowsingDataAsync(kinds);
            _blocker.ResetCounters();
            active.WebView.Reload();
            SetStatus("Đã xoá dữ liệu duyệt web.");
        }
        catch (Exception ex)
        {
            Log.Error("Wipe data", ex);
            SetStatus("Xoá dữ liệu thất bại: " + ex.Message);
        }
    }

    private void SetMaxLiveViews(int value)
    {
        _settings.MaxLiveViews = Math.Clamp(value, 1, 8);
        if (_pool is not null)
        {
            _pool.MaxLive = _settings.MaxLiveViews;
            if (_pool.Count > _settings.MaxLiveViews)
                _ = _pool.ShrinkAsync(_settings.MaxLiveViews);
        }

        SaveSettings();
        SetStatus("Số WebView sống: " + _settings.MaxLiveViews);
    }

    private void OpenSettingsFile()
    {
        SaveSettings();
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "notepad.exe",
                Arguments = '"' + AppPaths.SettingsFile + '"',
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Warn("Open settings: " + ex.Message);
        }
    }

    private static void OpenPath(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn("Open path: " + ex.Message);
        }
    }

    private void OpenPrivateWindow()
    {
        // Give the private window its own settings object so two windows saving at the
        // same time cannot overwrite each other's toggles.
        var form = new MainForm(CloneSettings(), inPrivate: true, startUrl: null) { Owner = this };
        form.Show();
    }

    private AppSettings CloneSettings()
    {
        try
        {
            var json = JsonSerializer.Serialize(_settings);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? _settings;
        }
        catch
        {
            return _settings;
        }
    }

    private void ShowAbout()
    {
        MessageBox.Show(this,
            "EcoBrowse — trình duyệt tối giản trên WebView2\n\n" +
            "Phím tắt:\n" +
            "  Ctrl+L        chọn thanh địa chỉ\n" +
            "  Ctrl+T        tab mới        Ctrl+W  đóng tab\n" +
            "  Ctrl+Shift+T  mở lại tab     Ctrl+Shift+N  cửa sổ riêng tư\n" +
            "  Ctrl+R / F5   tải lại        Esc  dừng\n" +
            "  Alt+← / →     lùi / tiến     Ctrl+F  tìm trong trang\n" +
            "  Ctrl+0 / + / -  zoom         F11  toàn màn hình\n" +
            "  F12           DevTools\n\n" +
            "Tiết kiệm RAM/CPU:\n" +
            "  • Tối đa " + _settings.MaxLiveViews + " WebView sống, tab nền bị suspend\n" +
            "  • Chromium low-end mode, process-per-site, JS heap 256 MB\n" +
            "  • Deep sleep khi cửa sổ ẩn lâu, adblock chặn request thật\n\n" +
            "Bảo mật:\n" +
            "  • Quyền camera/micro/vị trí/thông báo mặc định bị chặn\n" +
            "  • Chặn javascript:/data:, chặn file:// từ trang web và popup tự động\n" +
            "  • HTTPS-only và chặn theo dõi nghiêm ngặt (bật trong menu ⋯)\n\n" +
            "Dữ liệu: " + AppPaths.DataDir,
            "EcoBrowse", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (TryHandleShortcut(keyData)) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>
    /// Handles our browser shortcuts. Called both from ProcessCmdKey (WinForms controls
    /// focused) and from a message filter (WebView2 content focused, where WinForms never
    /// sees the key because the key goes straight to the controller's child HWND).
    /// </summary>
    private bool TryHandleShortcut(Keys keyData)
    {
        _lastActivityUtc = DateTime.UtcNow;

        switch (keyData)
        {
            case Keys.Control | Keys.L:
                FocusAddress();
                return true;
            case Keys.Control | Keys.T:
                _ = OpenTabAsync(_settings.HomePage);
                return true;
            case Keys.Control | Keys.W:
                _ = CloseTabAsync(_tabs.Active);
                return true;
            case Keys.Control | Keys.Shift | Keys.T:
                ReopenClosedTab();
                return true;
            case Keys.Control | Keys.Shift | Keys.N:
                OpenPrivateWindow();
                return true;
            case Keys.Control | Keys.R:
            case Keys.F5:
                Reload();
                return true;
            case Keys.Control | Keys.F:
                _ = FindAsync();
                return true;
            case Keys.Control | Keys.D0:
            case Keys.Control | Keys.NumPad0:
                SetZoom(1.0);
                return true;
            case Keys.Control | Keys.Oemplus:
            case Keys.Control | Keys.Add:
                SetZoom(_zoom + 0.1);
                return true;
            case Keys.Control | Keys.OemMinus:
            case Keys.Control | Keys.Subtract:
                SetZoom(_zoom - 0.1);
                return true;
            case Keys.F11:
                ToggleFullscreen();
                return true;
            case Keys.F12:
                OpenDevTools();
                return true;
            case Keys.Escape:
                // Let the address bar's own Esc handling cancel editing.
                if (_address.IsEditing) return false;
                // On the built-in page Esc clears the search field instead of "stop".
                if (_newTabPage.Visible) return false;
                Stop();
                return true;
            case Keys.Alt | Keys.Left:
                GoBack();
                return true;
            case Keys.Alt | Keys.Right:
                GoForward();
                return true;
        }

        return false;
    }

    /// <summary>
    /// WebView2 content runs in a child HWND, so keys never reach ProcessCmdKey.
    /// An app message filter sees WM_KEYDOWN before it is dispatched and lets us
    /// own the browser shortcuts while the page has focus.
    /// </summary>
    private sealed class ShortcutFilter : IMessageFilter
    {
        private const int WmKeyDown = 0x0100;
        private const int WmSysKeyDown = 0x0104;

        private readonly MainForm _form;

        public ShortcutFilter(MainForm form) => _form = form;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is not (WmKeyDown or WmSysKeyDown)) return false;
            if (!_form.Visible || Form.ActiveForm != _form) return false;

            var key = (Keys)(int)m.WParam & Keys.KeyCode;
            if (key == Keys.None) return false;

            var keyData = key | Control.ModifierKeys;
            return _form.TryHandleShortcut(keyData);
        }
    }

    private static bool IsAllowedScheme(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return false;
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed)) return false;

        return parsed.Scheme.ToLowerInvariant() switch
        {
            "http" or "https" or "file" or "about" or "chrome-extension" or "edge"
                or "blob" or "view-source" => true,
            _ => false
        };
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');

        return string.IsNullOrWhiteSpace(name) ? "download" : name;
    }

    private static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;

        var folder = Path.GetDirectoryName(path) ?? "";
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);

        for (var i = 1; i < 1000; i++)
        {
            var candidate = Path.Combine(folder, $"{name} ({i}){extension}");
            if (!File.Exists(candidate)) return candidate;
        }

        return Path.Combine(folder, $"{name} ({Guid.NewGuid():N}){extension}");
    }

    private void Cleanup()
    {
        if (_closing) return;
        _closing = true;

        try
        {
            Application.RemoveMessageFilter(_shortcutFilter);
        }
        catch
        {
            // ignore
        }

        try
        {
            _governorTimer.Stop();
            _governorTimer.Dispose();
            _toolTip.Dispose();
        }
        catch
        {
            // ignore
        }

        try
        {
            if (!_inPrivate && _benchTabs <= 1 && _tabs.Tabs.Count > 0)
            {
                File.WriteAllText(AppPaths.SessionFile, JsonSerializer.Serialize(_tabs.ToSession()));
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Save session: " + ex.Message);
        }

        SaveSettings();

        try
        {
            _pool?.CloseAllAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Log.Warn("Close views: " + ex.Message);
        }

        try
        {
            _browserEnvironment?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Log.Warn("Dispose environment: " + ex.Message);
        }

        Log.Info("EcoBrowse closed.");
    }
}
