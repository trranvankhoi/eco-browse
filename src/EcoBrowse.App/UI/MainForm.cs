using System.Diagnostics;
using System.Drawing.Imaging;
using System.Drawing;
using System.Globalization;
using System.Text.Json;
using EcoBrowse.Core;
using EcoBrowse.Core.AdBlock;
using EcoBrowse.Core.Extensions;
using EcoBrowse.Core.Passwords;
using EcoBrowse.Core.Bookmarks;
using EcoBrowse.Core.History;
using EcoBrowse.Core.Memory;
using EcoBrowse.Core.Navigation;
using EcoBrowse.Core.Settings;
using EcoBrowse.Core.Tabs;
using Microsoft.Web.WebView2.Core;
using EcoBrowse.Core.Update;
using EcoBrowse.UI;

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

    // --- P12–P19 (đang làm) ---
    private readonly CosmeticAdBlock _cosmeticBlocker = new();
    private FlatToolButton? _readerModeButton;
    private FlatToolButton? _screenshotButton;
    private FlatToolButton? _mediaButton;
    private FlatToolButton? _verticalTabsButton;
    private FlatToolButton? _updateButton;
    private VerticalTabStrip? _verticalTabStrip;
    private bool _readerModeActive;
    private bool _customTitleBar;
    private const int VerticalTabWidth = 200;

    // Cập nhật
    private UpdateChecker? _updateChecker;
    private UpdateManager? _updateManager;
    private UpdateInfo? _pendingUpdate;
    private string? _updateDownloadPath;
    private bool _updateChecking;
    private readonly string _currentExe;

    private BrowserEnvironment? _browserEnvironment;
    private WebViewPool? _pool;
    private ExtensionManager? _extensions;
    private DownloadsForm? _downloadsForm;

    private readonly TabStrip _tabStrip = new();
    private readonly Omnibox _address = new();
    private readonly Panel _viewport = new();
    private readonly NewTabPage _newTabPage = new();
    private SettingsPage _settingsPage;
    private readonly Label _statusLabel;
    private readonly Label _metricsLabel;
    private readonly FlatToolButton _backButton;
    private readonly FlatToolButton _forwardButton;
    private readonly FlatToolButton _reloadButton;
    private readonly FlatToolButton _adblockButton;
    private readonly FlatToolButton _dataSaverButton;
    private readonly FlatToolButton _extensionButton;
    private readonly FlatToolButton _menuButton;
    private BookmarkStore _bookmarkStore;
    private BookmarksBar _bookmarksBar;
    private BookmarksPage _bookmarksPage;
    private HistoryStore _historyStore;
    private HistoryPage _historyPage;
    private FlatToolButton _bookmarkButton;
    private readonly Panel _findBar;
    private readonly TextBox _findBox;
    private readonly Label _findStatus;
    private readonly Label _zoomLabel;
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _governorTimer = new() { Interval = 2000 };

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
        _settingsPage = new SettingsPage(_settings, SaveSettings);
        _bookmarkStore = new BookmarkStore(Path.Combine(AppPaths.DataDir, "Bookmarks", "bookmarks.json"));
        _bookmarksBar = new BookmarksBar(_bookmarkStore, url => _ = NavigateAsync(url));
        _bookmarksPage = new BookmarksPage(_bookmarkStore, url => _ = NavigateAsync(url));
        _historyStore = new HistoryStore(Path.Combine(AppPaths.DataDir, "History", "history.json"));
        _historyPage = new HistoryPage(_historyStore, url => _ = NavigateAsync(url));

        _updateChecker = new UpdateChecker(_settings.UpdateCheckUrl);
        _updateManager = new UpdateManager();
        _updateManager.DownloadProgressChanged += OnUpdateDownloadProgress;
        _updateManager.DownloadCompleted += OnUpdateDownloadCompleted;
        _updateManager.DownloadFailed += OnUpdateDownloadFailed;

        _currentExe = Process.GetCurrentProcess().MainModule?.FileName
                      ?? AppContext.BaseDirectory;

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

        // P12–P19 buttons
        _readerModeButton = MakeButton(GlyphKind.Search, "Chế độ đọc sạch (reader mode)", toggle: true);
        _screenshotButton = MakeButton(GlyphKind.Close, "Chụp màn hình trang", toggle: false);
        _mediaButton = MakeButton(GlyphKind.Info, "Điều khiển phát nội dung", toggle: true);
        _verticalTabsButton = MakeButton(GlyphKind.Extensions, "Tab dọc (vertical tabs)", toggle: true);
        _updateButton = MakeButton(GlyphKind.Info, "Kiểm tra cập nhât…");
        _bookmarkButton = MakeButton(GlyphKind.Star, "Thêm bookmark (Ctrl+D)", toggle: true);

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

        _zoomLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Theme.Accent,
            Font = Theme.UiSmall,
            AutoSize = true,
            Visible = false,
            Cursor = Cursors.Hand,
            Padding = new Padding(0, 0, 8, 0),
            Text = "100%"
        };
        _zoomLabel.Click += (_, _) => SetZoom(1.0);
        _toolTip.SetToolTip(_zoomLabel, "Bấm để đặt lại zoom 100%");

        _findBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            Visible = false,
            BackColor = Theme.Toolbar,
            Padding = new Padding(8, 6, 8, 6)
        };
        _findBox = new TextBox
        {
            Width = 280,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Ui
        };
        var findNext = new Button { Text = "Tiếp", Width = 60, Height = 26 };
        var findPrev = new Button { Text = "Trước", Width = 64, Height = 26 };
        var findClose = new Button { Text = "Đóng", Width = 60, Height = 26 };
        _findStatus = new Label { AutoSize = true, ForeColor = Theme.Muted, Padding = new Padding(8, 6, 0, 0), Text = "" };
        foreach (var b in new[] { findNext, findPrev, findClose }) Theme.StyleButton(b);
        findNext.Click += (_, _) => _ = RunFindAsync(false);
        findPrev.Click += (_, _) => _ = RunFindAsync(true);
        findClose.Click += (_, _) => HideFindBar();
        _findBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _ = RunFindAsync(e.Shift); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; HideFindBar(); }
        };
        var findFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, BackColor = Theme.Toolbar };
        findFlow.Controls.AddRange(new Control[] { _findBox, findNext, findPrev, findClose, _findStatus });
        _findBar.Controls.Add(findFlow);

        _verticalTabStrip = new VerticalTabStrip();
        _verticalTabStrip.TabActivated += id =>
        {
            var tab = _tabs.Find(id);
            if (tab is not null) _ = ActivateTabAsync(tab);
        };
        _verticalTabStrip.TabCloseRequested += id => _ = CloseTabAsync(_tabs.Find(id));

        BuildLayout();
        WireEvents();
        LoadSession(startUrl);
        UpdateChrome();

        // Áp dụng VerticalTabs ngay từ khởi tạo nếu setting đã bật.
        ApplyVerticalTabs(_settings.VerticalTabs);
        _adblockButton.Checked = _settings.AdBlockEnabled;
        _dataSaverButton.Checked = _settings.DataSaver;
        _readerModeButton!.Checked = _readerModeActive;
        _verticalTabsButton!.Checked = _settings.VerticalTabs;
        _mediaButton!.Checked = _settings.MediaControls;
        UpdateZoomIndicator();

        _shortcutFilter = new ShortcutFilter(this);
        Application.AddMessageFilter(_shortcutFilter);

        ThemeManager.Changed += ApplyTheme;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        // Unsubscribed in Cleanup() too; this is a safety net.
        FormClosed += (_, _) =>
        {
            try { ThemeManager.Changed -= ApplyTheme; } catch { }
            try { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged; } catch { }
        };

        if (_settings.AutoUpdateEnabled)
            _ = CheckForUpdatesAsync(manual: false);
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
        _viewport.Controls.Add(_settingsPage);
        _viewport.Controls.Add(_bookmarksPage);
        _viewport.Controls.Add(_historyPage);
        _viewport.Controls.Add(_newTabPage);

        // Find bar overlays top of viewport area by sitting in row 2 container.
        var center = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Theme.Bg };
        center.Controls.Add(_viewport);
        center.Controls.Add(_findBar);

        root.Controls.Add(_tabStrip, 0, 0);
        root.Controls.Add(_verticalTabStrip, 0, 0);
        root.Controls.Add(BuildToolbar(), 0, 1);
        root.Controls.Add(center, 0, 2);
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
        right.Controls.AddRange(new Control[]
        {
            _adblockButton, _dataSaverButton, _extensionButton,
            _readerModeButton!, _screenshotButton!, _mediaButton!, _verticalTabsButton!,
            _updateButton!, _menuButton
        });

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
        status.ColumnCount = 3;
        status.ColumnStyles.Clear();
        status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        status.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.Controls.Add(_statusLabel, 0, 0);
        status.Controls.Add(_zoomLabel, 1, 0);
        status.Controls.Add(_metricsLabel, 2, 0);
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
        _tabStrip.TabReordered += (id, index) =>
        {
            var tab = _tabs.Find(id);
            if (tab is not null) _tabs.MoveTo(tab, index);
        };
        _tabStrip.TabContextMenuRequested += (id, screenPoint) =>
        {
            var tab = _tabs.Find(id);
            if (tab is not null) ShowTabContextMenu(tab, screenPoint);
        };

        _newTabPage.SearchRequested += text => _ = NavigateAsync(text);
        _newTabPage.ShortcutRequested += url => _ = NavigateAsync(url);

        _backButton.Click += (_, _) => GoBack();
        _forwardButton.Click += (_, _) => GoForward();
        _reloadButton.Click += (_, _) => Reload();
        _bookmarkButton.Click += (_, _) => ToggleBookmark();
        _adblockButton.Click += (_, _) => ToggleAdBlock();
        _dataSaverButton.Click += (_, _) => ToggleDataSaver();
        _extensionButton.Click += (_, _) => _ = ShowExtensionsMenuAsync();
        _menuButton.Click += (_, _) => ShowMainMenu();

        _readerModeButton!.Click += (_, _) => ToggleReaderMode();
        _screenshotButton!.Click += async (_, _) => await TakeScreenshotAsync();
        _mediaButton!.Click += async (_, _) => await ToggleMediaPlaybackAsync();
        _verticalTabsButton!.Click += (_, _) => ToggleVerticalTabs();
        _updateButton!.Click += (_, _) => _ = CheckForUpdatesAsync(manual: true);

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
        var fallback = UrlNormalizer.Normalize(startUrl, _settings.SearchUrl, _settings.HomePage, _settings.HttpsOnly, _settings.SearchEngines);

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
        webView.ContextMenuRequested += (_, e) => HandleContextMenuRequested(webView, e);
        webView.StatusBarTextChanged += (_, _) =>
        {
            if (ReferenceEquals(entry.Tab, _tabs.Active))
                ShowHoverUrl(webView.StatusBarText);
        };
        webView.DOMContentLoaded += async (_, _) => await RunUserscriptsAsync(entry);
        webView.ProcessFailed += (_, e) => HandleProcessFailed(entry, e);
        webView.ServerCertificateErrorDetected += (_, e) => HandleCertificateError(e);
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
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var target))
            {
                e.Cancel = true;
                SetStatus("Đã chặn liên kết không hợp lệ: " + e.Uri);
                return;
            }

            if (IsExternalProtocol(target))
            {
                e.Cancel = true;
                if (e.IsUserInitiated)
                {
                    var result = MessageBox.Show(this,
                        "Trang web muốn mở ứng dụng bên ngoài:\n" + e.Uri + "\n\nCho phép mở không?",
                        "Mở ứng dụng ngoài — EcoBrowse",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    if (result == DialogResult.Yes)
                    {
                        try { _ = Process.Start(new ProcessStartInfo(e.Uri) { UseShellExecute = true }); }
                        catch (Exception ex) { Log.Warn("External protocol: " + ex.Message); SetStatus("Không mở được liên kết ngoài."); }
                    }
                    else
                    {
                        SetStatus("Đã chặn mở ứng dụng ngoài.");
                    }
                }
                else
                {
                    SetStatus("Đã chặn liên kết mở ứng dụng ngoài: " + e.Uri);
                }
                return;
            }

            if (!IsAllowedScheme(e.Uri))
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

    private static bool IsExternalProtocol(Uri uri) =>
        uri.Scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase) ||
        uri.Scheme.Equals("tel", StringComparison.OrdinalIgnoreCase);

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

            // Record in global history (skip internal pages).
            if (!InternalPages.IsInternal(url))
                _historyStore.RecordVisit(url, entry.Tab.Title);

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

            if (string.IsNullOrWhiteSpace(e.Uri))
            {
                SetStatus("Đã chặn liên kết trống.");
                return;
            }

            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) && IsExternalProtocol(uri))
            {
                var result = MessageBox.Show(this,
                    "Trang web muốn mở ứng dụng bên ngoài:\n" + e.Uri + "\n\nCho phép mở không?",
                    "Mở ứng dụng ngoài — EcoBrowse",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (result == DialogResult.Yes)
                {
                    try { _ = Process.Start(new ProcessStartInfo(e.Uri) { UseShellExecute = true }); }
                    catch (Exception ex) { Log.Warn("External protocol: " + ex.Message); SetStatus("Không mở được liên kết ngoài."); }
                }
                else
                {
                    SetStatus("Đã chặn mở ứng dụng ngoài.");
                }
                return;
            }

            if (!IsAllowedScheme(e.Uri))
            {
                SetStatus("Đã chặn liên kết/giao thức không an toàn: " + e.Uri);
                return;
            }

            _ = OpenTabAsync(e.Uri);
        }
        catch (Exception ex)
        {
            Log.Warn("NewWindowRequested: " + ex.Message);
        }
    }

    private void HandleContextMenuRequested(CoreWebView2 webView, CoreWebView2ContextMenuRequestedEventArgs e)
    {
        // Replace default menu with a small custom one (Vietnamese, useful actions).
        CoreWebView2Deferral? deferral = null;
        try
        {
            deferral = e.GetDeferral();
            var menu = new ContextMenuStrip();
            Theme.StyleMenu(menu);

            var link = e.ContextMenuTarget?.LinkUri ?? "";
            var selection = e.ContextMenuTarget?.SelectionText ?? "";
            var src = e.ContextMenuTarget?.HasSourceUri == true ? (e.ContextMenuTarget.SourceUri ?? "") : "";
            var isImage = e.ContextMenuTarget?.Kind == CoreWebView2ContextMenuTargetKind.Image;
            var hasLink = !string.IsNullOrWhiteSpace(link);
            var hasSelection = !string.IsNullOrWhiteSpace(selection);
            var pageUrl = webView.Source;

            if (hasLink)
            {
                menu.Items.Add("Mở liên kết trong tab mới", null, (_, _) => _ = OpenTabAsync(link));
                menu.Items.Add("Sao chép liên kết", null, (_, _) => TryCopy(link));
            }
            if (isImage && !string.IsNullOrWhiteSpace(src))
            {
                if (hasLink) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Mở ảnh trong tab mới", null, (_, _) => _ = OpenTabAsync(src));
                menu.Items.Add("Sao chép địa chỉ ảnh", null, (_, _) => TryCopy(src));
            }
            if (hasSelection)
            {
                if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Sao chép", null, (_, _) => TryCopy(selection));
                var q = selection.Length > 200 ? selection[..200] : selection;
                var searchUrl = _settings.SearchUrl + Uri.EscapeDataString(q);
                menu.Items.Add("Tìm \"" + TrimForMenu(q) + "\"", null, (_, _) => _ = OpenTabAsync(searchUrl));
            }
            if (!hasLink && !hasSelection && !isImage)
            {
                menu.Items.Add("Quay lại", null, (_, _) => GoBack()).Enabled = webView.CanGoBack;
                menu.Items.Add("Tiến", null, (_, _) => GoForward()).Enabled = webView.CanGoForward;
                menu.Items.Add("Tải lại", null, (_, _) => Reload());
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Lưu trang...", null, async (_, _) => { try { await webView.ShowSaveAsUIAsync(); } catch { } });
            }

            if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Chọn tất cả", null, async (_, _) => { try { await webView.ExecuteScriptAsync("document.execCommand('selectAll')"); } catch { } });
            menu.Items.Add("Xem mã nguồn trang", null, (_, _) => _ = OpenTabAsync("view-source:" + pageUrl));
            menu.Items.Add("Kiểm tra (DevTools)", null, (_, _) => OpenDevTools());

            var d = deferral;
            deferral = null;
            menu.Closed += (_, _) =>
            {
                try { d.Complete(); } catch { }
                if (!menu.IsDisposed)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!menu.IsDisposed) menu.Dispose();
                    }));
                }
            };
            e.Handled = true;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    try { menu.Show(Cursor.Position); }
                    catch { try { d.Complete(); } catch { } try { menu.Dispose(); } catch { } }
                }));
            }
            catch
            {
                try { d.Complete(); } catch { }
                try { menu.Dispose(); } catch { }
            }
        }
        catch (Exception ex)
        {
            try { deferral?.Complete(); } catch { }
            Log.Warn("ContextMenuRequested: " + ex.Message);
        }
    }

    private static void TryCopy(string? text)
    {
        try { if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text); } catch { }
    }

    private static string TrimForMenu(string text)
    {
        text = text.Replace("\r", " ").Replace("\n", " ").Trim();
        return text.Length > 28 ? text[..28] + "…" : text;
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

    private void HandleCertificateError(CoreWebView2ServerCertificateErrorDetectedEventArgs e)
    {
        CoreWebView2Deferral? deferral = null;
        try
        {
            deferral = e.GetDeferral();
            var d = deferral;
            deferral = null;
            BeginInvoke(new Action(() =>
            {
                try
                {
                    var uri = Uri.TryCreate(e.RequestUri, UriKind.Absolute, out var u) ? u : null;
                    var host = uri?.Host ?? e.RequestUri;
                    var msg =
                        $"Chứng chỉ bảo mật của trang này có vấn đề.\n\n" +
                        $"Trang: {host}\n" +
                        $"Lỗi: {e.ErrorStatus}\n" +
                        $"Chứng chỉ: {e.ServerCertificate.Subject}\n" +
                        $"Cấp bởi: {e.ServerCertificate.Issuer}\n" +
                        $"Hiệu lực: {e.ServerCertificate.ValidFrom} - {e.ServerCertificate.ValidTo}\n\n" +
                        $"Nếu tiếp tục, dữ liệu có thể bị nghe lén hoặc giả mạo.\n" +
                        $"Chỉ tiếp tục khi bạn hiểu rủi ro.";

                    var result = MessageBox.Show(this, msg, "Cảnh báo chứng chỉ — EcoBrowse",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

                    e.Action = result == DialogResult.Yes
                        ? CoreWebView2ServerCertificateErrorAction.AlwaysAllow
                        : CoreWebView2ServerCertificateErrorAction.Cancel;
                    if (result != DialogResult.Yes)
                        SetStatus("Đã chặn kết nối do lỗi chứng chỉ: " + host);
                }
                catch (Exception ex)
                {
                    Log.Warn("Certificate error handling: " + ex.Message);
                    try { e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; } catch { }
                }
                finally
                {
                    try { d.Complete(); } catch { }
                }
            }));
        }
        catch (Exception ex)
        {
            try { deferral?.Complete(); } catch { }
            Log.Warn("ServerCertificateErrorDetected: " + ex.Message);
            try { e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; } catch { }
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

    private static readonly HashSet<string> DangerousExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe",".msi",".msix",".msixbundle",".bat",".cmd",".com",".scr",".ps1",".psm1",".vbs",".vbe",".js",".jse",
        ".wsf",".wsh",".hta",".reg",".inf",".lnk",".iso",".img",".cab",".jar",".dll",".sys",".gadget",".application"
    };

    private static bool IsDangerousDownload(string path)
    {
        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) && DangerousExtensions.Contains(ext);
    }

    private void HandleDownloadStarting(CoreWebView2DownloadStartingEventArgs e)
    {
        try
        {
            var suggested = Path.GetFileName(e.ResultFilePath);
            if (string.IsNullOrWhiteSpace(suggested)) suggested = "download";
            suggested = SanitizeFileName(suggested);

            if (_settings.WarnDangerousDownloads && IsDangerousDownload(suggested))
            {
                var result = MessageBox.Show(this,
                    "Tệp này có thể nguy hiểm:\n" + suggested + "\n\nChỉ mở nếu bạn tin nguồn tải. Vẫn tải xuống?",
                    "Cảnh báo tải xuống — EcoBrowse",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (result != DialogResult.Yes)
                {
                    e.Cancel = true;
                    SetStatus("Đã huỷ tải xuống: " + suggested);
                    return;
                }
            }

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

    private static string PermissionLabel(CoreWebView2PermissionKind kind) => kind switch
    {
        CoreWebView2PermissionKind.Microphone => "micro",
        CoreWebView2PermissionKind.Camera => "camera",
        CoreWebView2PermissionKind.Geolocation => "vị trí",
        CoreWebView2PermissionKind.Notifications => "thông báo",
        CoreWebView2PermissionKind.ClipboardRead => "đọc clipboard",
        CoreWebView2PermissionKind.LocalFonts => "phông chữ cục bộ",
        CoreWebView2PermissionKind.MidiSystemExclusiveMessages => "MIDI",
        CoreWebView2PermissionKind.WindowManagement => "quản lý cửa sổ",
        CoreWebView2PermissionKind.FileReadWrite => "đọc/ghi tệp",
        CoreWebView2PermissionKind.Autoplay => "tự phát",
        _ => kind.ToString()
    };

    private static string PermissionKey(string origin, CoreWebView2PermissionKind kind) => origin + "|" + kind;

    private bool TryGetSavedPermission(string origin, CoreWebView2PermissionKind kind, out CoreWebView2PermissionState state)
    {
        state = CoreWebView2PermissionState.Default;
        if (!_settings.RememberSitePermissions) return false;
        if (_settings.SitePermissions.TryGetValue(PermissionKey(origin, kind), out var value))
        {
            if (string.Equals(value, "allow", StringComparison.OrdinalIgnoreCase)) { state = CoreWebView2PermissionState.Allow; return true; }
            if (string.Equals(value, "deny", StringComparison.OrdinalIgnoreCase)) { state = CoreWebView2PermissionState.Deny; return true; }
        }
        return false;
    }

    private void SavePermissionDecision(string origin, CoreWebView2PermissionKind kind, bool allow)
    {
        if (!_settings.RememberSitePermissions) return;
        _settings.SitePermissions[PermissionKey(origin, kind)] = allow ? "allow" : "deny";
        SaveSettings();
    }

    private void HandlePermissionRequest(CoreWebView2PermissionRequestedEventArgs e)
    {
        try
        {
            var secure = Uri.TryCreate(e.Uri, UriKind.Absolute, out var originUri) &&
                         originUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            var origin = originUri is null ? e.Uri : originUri.GetLeftPart(UriPartial.Authority);

            // Clipboard read: keep the old safe default (HTTPS + user gesture) unless user explicitly saved.
            if (e.PermissionKind == CoreWebView2PermissionKind.ClipboardRead)
            {
                if (TryGetSavedPermission(origin, e.PermissionKind, out var saved))
                {
                    e.State = saved;
                    return;
                }
                e.State = (secure && e.IsUserInitiated) ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                return;
            }

            // Sensitive permissions: deny insecure origins by default.
            if (!secure)
            {
                e.State = CoreWebView2PermissionState.Deny;
                return;
            }

            if (TryGetSavedPermission(origin, e.PermissionKind, out var savedDecision))
            {
                e.State = savedDecision;
                return;
            }

            if (!_settings.AskSitePermissions)
            {
                e.State = CoreWebView2PermissionState.Deny;
                return;
            }

            var deferral = e.GetDeferral();
            BeginInvoke(new Action(() =>
            {
                try
                {
                    var label = PermissionLabel(e.PermissionKind);
                    var msg = "Trang này muốn truy cập " + label + ":\n" + origin + "\n\nCho phép không?";
                    var result = MessageBox.Show(this, msg, "Yêu cầu quyền — EcoBrowse",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);

                    var allow = result == DialogResult.Yes;
                    e.State = allow ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                    SavePermissionDecision(origin, e.PermissionKind, allow);
                    SetStatus(allow ? $"Đã cho phép {label} cho {origin}." : $"Đã từ chối {label} cho {origin}.");
                }
                catch (Exception ex)
                {
                    Log.Warn("Permission prompt: " + ex.Message);
                    try { e.State = CoreWebView2PermissionState.Deny; } catch { }
                }
                finally
                {
                    try { deferral.Complete(); } catch { }
                }
            }));
        }
        catch (Exception ex)
        {
            Log.Warn("PermissionRequested: " + ex.Message);
            try { e.State = CoreWebView2PermissionState.Deny; } catch { }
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
            {
                await WakeFromDeepSleepAsync();
                // Release managed memory after waking so the browser starts lean.
                if (_settings.CollectGcOnWake)
                {
                    try { GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized); } catch { }
                }
            }

            if (!_deepSleeping && decision.DesiredLiveViews > 0 &&
                _pool.Count > Math.Max(1, decision.DesiredLiveViews))
            {
                await _pool.ShrinkAsync(decision.DesiredLiveViews);
            }

            // Aggressive mode: evict all background views when window loses focus.
            if (!_deepSleeping && _settings.AggressiveMemoryMode && !focused && _pool.Count > 1)
            {
                await _pool.EvictAllBackgroundAsync();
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
            // Force managed GC to release WebView controller wrappers immediately.
            try { GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced); } catch { }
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
            _settingsPage.Visible = false;
            _bookmarksPage.Visible = false;
            _historyPage.Visible = false;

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

            InjectCosmeticAdBlock(view);
            ApplyReaderModeToLive(view);
            _verticalTabStrip?.SetTabs(_tabs.Tabs.Select(t => new TabViewItem(
                t.Id,
                string.IsNullOrWhiteSpace(t.Title) ? "Tab mới" : t.Title,
                _tabs.Active?.Id == t.Id,
                t.IsSuspended,
                t.IsPinned,
                t.Url)));
            _verticalTabStrip?.EnsureActiveVisible();

            SetAddress(tab.Url);
            UpdateBookmarkButton(tab);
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

    private void ShowSettingsPage(Tab tab)
    {
        _tabs.Activate(tab);

        if (_pool?.Active is ViewEntry active)
        {
            try { active.Controller.IsVisible = false; }
            catch (Exception ex) { Log.Warn("Hiding view for settings: " + ex.Message); }
        }

        _settingsPage.Visible = true;
        _settingsPage.BringToFront();

        SetAddress(InternalPages.Settings);
        UpdateChrome();
    }

    private void OpenInternalPage(string internalPage)
    {
        var tab = _tabs.Active;
        if (tab is null)
        {
            _ = OpenTabAsync(internalPage);
            return;
        }
        _ = NavigateAsync(internalPage);
    }

    private void ShowHistoryPage(Tab tab)
    {
        _tabs.Activate(tab);

        if (_pool?.Active is ViewEntry active)
        {
            try { active.Controller.IsVisible = false; }
            catch (Exception ex) { Log.Warn("Hiding view for history: " + ex.Message); }
        }

        _historyPage.Visible = true;
        _historyPage.BringToFront();

        SetAddress(InternalPages.History);
        UpdateChrome();
    }

    private async Task ShowTabSearchAsync()
    {
        using var dlg = new TabSearchForm(_tabs, id =>
        {
            var tab = _tabs.Find(id);
            if (tab is not null) _ = ActivateTabAsync(tab);
        });
        dlg.ShowDialog(this);
    }

    private void ShowBookmarksPage(Tab tab)
    {
        _tabs.Activate(tab);

        if (_pool?.Active is ViewEntry active)
        {
            try { active.Controller.IsVisible = false; }
            catch (Exception ex) { Log.Warn("Hiding view for bookmarks: " + ex.Message); }
        }

        _bookmarksPage.Visible = true;
        _bookmarksPage.BringToFront();

        SetAddress(InternalPages.Bookmarks);
        UpdateChrome();
    }

    private void ToggleBookmark()
    {
        var tab = _tabs.Active;
        if (tab is null) return;
        if (InternalPages.IsInternal(tab.Url)) return;

        var existing = _bookmarkStore.FindBookmarkByUrl(tab.Url);
        if (existing is not null)
        {
            _bookmarkStore.RemoveBookmark(existing.Id);
            _bookmarkButton.Checked = false;
            SetStatus("Đã xoá bookmark: " + tab.Title);
        }
        else
        {
            _bookmarkStore.AddBookmark(new Bookmark
            {
                Title = string.IsNullOrWhiteSpace(tab.Title) ? tab.Url : tab.Title,
                Url = tab.Url,
                Position = _bookmarkStore.GetTopLevelBookmarks().Count
            });
            _bookmarkButton.Checked = true;
            SetStatus("Đã thêm bookmark: " + tab.Title);
        }
        _bookmarksBar.Invalidate();
    }

    private void UpdateBookmarkButton(Tab tab)
    {
        if (tab is null || InternalPages.IsInternal(tab.Url))
        {
            _bookmarkButton.Checked = false;
            _bookmarkButton.Enabled = false;
            return;
        }
        _bookmarkButton.Enabled = true;
        _bookmarkButton.Checked = _bookmarkStore.FindBookmarkByUrl(tab.Url) is not null;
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

        var normalized = UrlNormalizer.Normalize(url, _settings.SearchUrl, _settings.HomePage, _settings.HttpsOnly, _settings.SearchEngines);
        var tab = _tabs.Open(normalized);
        UpdateTabStrip();

        await ActivateTabAsync(tab);
    }

    private async Task NavigateAsync(string input)
    {
        var url = UrlNormalizer.Normalize(input, _settings.SearchUrl, _settings.HomePage, _settings.HttpsOnly, _settings.SearchEngines);
        var tab = _tabs.Active;
        if (tab is null)
        {
            await OpenTabAsync(url);
            return;
        }

        try
        {
            if (InternalPages.IsInternal(url))
            {
                if (!InternalPages.IsNewTab(tab.Url) && !url.StartsWith("eco://", StringComparison.OrdinalIgnoreCase))
                {
                    // Leaving a web page for a built-in page: remember scroll, drop live view.
                    if (LiveActive is ViewEntry current) await CaptureScrollAsync(current);

                    if (_pool?.Find(tab.Id) is ViewEntry view)
                    {
                        try { await _pool.EvictAsync(view); }
                        catch (Exception ex) { Log.Warn("Evict for internal page: " + ex.Message); }
                    }

                    tab.History.Clear();
                    tab.HistoryIndex = -1;
                    tab.Url = url;
                    tab.RecordNavigation(url);
                }
                else if (InternalPages.IsNewTab(tab.Url))
                {
                    // Already on an internal page; just update URL
                    tab.Url = url;
                }

                if (InternalPages.IsNewTab(url)) ShowNewTabPage(tab);
                else if (url.Equals(InternalPages.Settings, StringComparison.OrdinalIgnoreCase)) ShowSettingsPage(tab);
                else if (url.Equals(InternalPages.Bookmarks, StringComparison.OrdinalIgnoreCase)) ShowBookmarksPage(tab);
                else if (url.Equals(InternalPages.History, StringComparison.OrdinalIgnoreCase)) ShowHistoryPage(tab);
                else { tab.Url = url; } // other internal pages (placeholder)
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
        if (tab.IsPinned)
        {
            SetStatus("Tab đã ghim — bỏ ghim trước khi đóng.");
            return;
        }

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

    private void UpdateZoomIndicator()
    {
        if (IsDisposed) return;
        var pct = (int)Math.Round(_zoom * 100);
        _zoomLabel.Text = pct + "%";
        _zoomLabel.Visible = Math.Abs(_zoom - 1.0) > 0.01;
        _zoomLabel.ForeColor = Theme.Accent;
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

        if (Math.Abs(_zoom - 1.0) > 0.01)
            SetStatus($"Zoom: {_zoom * 100:0}%");
        UpdateZoomIndicator();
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

    private void ShowFindBar()
    {
        _findBar.Visible = true;
        _findBar.BackColor = Theme.Toolbar;
        _findBox.BackColor = Theme.Input;
        _findBox.ForeColor = Theme.Text;
        _findStatus.ForeColor = Theme.Muted;
        _findBox.Focus();
        _findBox.SelectAll();
    }

    private void HideFindBar()
    {
        _findBar.Visible = false;
        _findStatus.Text = "";
        // clear highlights
        if (LiveActive is ViewEntry active)
        {
            try { _ = active.WebView.ExecuteScriptAsync("window.getSelection().removeAllRanges();"); } catch { }
        }
        FocusPage();
    }

    private async Task RunFindAsync(bool backwards)
    {
        var query = _findBox.Text;
        if (string.IsNullOrEmpty(query))
        {
            _findStatus.Text = "";
            return;
        }

        try
        {
            if (LiveActive is not ViewEntry active)
            {
                _findStatus.Text = "Không có trang web.";
                return;
            }

            var script = $"window.find({JsonSerializer.Serialize(query)}, false, {(backwards ? "true" : "false")}, true, false, true, false)";
            var result = await active.WebView.ExecuteScriptAsync(script);
            var found = string.Equals(result?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
            _findStatus.Text = found ? "" : "Không tìm thấy";
            _findStatus.ForeColor = found ? Theme.Muted : Theme.Danger;
        }
        catch (Exception ex)
        {
            _findStatus.Text = "Lỗi tìm kiếm";
            Log.Warn("Find: " + ex.Message);
        }
    }

    private Task FindAsync()
    {
        ShowFindBar();
        return Task.CompletedTask;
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

        if (_settingsPage.Visible)
        {
            return;
        }

        if (_bookmarksPage.Visible)
        {
            _bookmarksPage.FocusSearch();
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

        if (InternalPages.IsInternal(url))
        {
            _address.SetSecurityState(SecurityState.Internal);
            _address.Text = url.Equals(InternalPages.NewTab, StringComparison.OrdinalIgnoreCase) ? "" : url;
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

    private void ShowHoverUrl(string? url)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => ShowHoverUrl(url)));
            return;
        }

        if (!string.IsNullOrWhiteSpace(url))
        {
            _statusLabel.Text = url;
            _statusLabel.ForeColor = Theme.Muted;
            return;
        }

        _statusLabel.ForeColor = Theme.Muted;
        var onInternal = _newTabPage.Visible || _settingsPage.Visible || _bookmarksPage.Visible;
        SetStatus(_pool is null && onInternal
            ? "Trang mới — chưa tạo WebView2."
            : "Sẵn sàng");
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
        var items = _tabs.Tabs.Select(t => new TabViewItem(
            t.Id,
            string.IsNullOrWhiteSpace(t.Title) ? "Tab mới" : t.Title,
            activeId == t.Id,
            t.IsSuspended,
            t.IsPinned,
            t.Url)).ToList();
        _tabStrip.SetTabs(items);
        _verticalTabStrip?.SetTabs(items);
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
        SyncToolbarWithSettings();
    }

    private void SyncToolbarWithSettings()
    {
        try
        {
            _adblockButton.Checked = _settings.AdBlockEnabled;
            _dataSaverButton.Checked = _settings.DataSaver;
            _readerModeButton!.Checked = _readerModeActive;
            _verticalTabsButton!.Checked = _settings.VerticalTabs;
            _mediaButton!.Checked = _settings.MediaControls;
            ApplyVerticalTabs(_settings.VerticalTabs);
        }
        catch { /* ignore */ }
    }

    private void ApplyTheme()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(ApplyTheme)); } catch { }
            return;
        }
        BackColor = Theme.Bg;
        _viewport.BackColor = Theme.Bg;
        _statusLabel.ForeColor = Theme.Muted;
        _metricsLabel.ForeColor = Theme.Muted;
        _zoomLabel.ForeColor = Theme.Accent;
        _findBar.BackColor = Theme.Toolbar;
        _findBox.BackColor = Theme.Input;
        _findBox.ForeColor = Theme.Text;
        _findStatus.ForeColor = Theme.Muted;
        _address.BackColor = Theme.Toolbar;
        foreach (Control c in _findBar.Controls)
        {
            if (c is FlowLayoutPanel flp)
            {
                flp.BackColor = Theme.Toolbar;
                foreach (Control b in flp.Controls)
                    if (b is Button btn) Theme.StyleButton(btn);
            }
        }
        // refresh omnibox colors
        _address.Invalidate();
        ApplyThemeToControls(Controls);
        Invalidate(true);
        UpdateChrome();
        UpdateZoomIndicator();
    }

    private static void ApplyThemeToControls(Control.ControlCollection controls)
    {
        foreach (Control c in controls)
        {
            // Repaint status bar background (TableLayoutPanel built in BuildStatusBar)
            if (c is TableLayoutPanel tlp && tlp.Padding.Left == 10 && tlp.Height == 26)
                tlp.BackColor = Theme.StatusBg;
            if (c.HasChildren) ApplyThemeToControls(c.Controls);
        }
    }

    private void OnSystemPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category == Microsoft.Win32.UserPreferenceCategory.General ||
            e.Category == Microsoft.Win32.UserPreferenceCategory.VisualStyle)
        {
            if (IsHandleCreated) BeginInvoke(new Action(ThemeManager.RefreshIfSystem));
        }
    }

    private void SetThemeMode(string mode)
    {
        _settings.ThemeMode = AppSettings.NormalizeThemeMode(mode);
        SaveSettings();
        ThemeManager.Apply(_settings.ThemeMode);
    }

    private void ToggleAskSitePermissions()
    {
        _settings.AskSitePermissions = !_settings.AskSitePermissions;
        SaveSettings();
        SetStatus(_settings.AskSitePermissions ? "Sẽ hỏi trước khi cấp quyền nhạy cảm." : "Sẽ từ chối quyền nhạy cảm theo mặc định.");
    }

    private void ToggleRememberSitePermissions()
    {
        _settings.RememberSitePermissions = !_settings.RememberSitePermissions;
        SaveSettings();
        SetStatus(_settings.RememberSitePermissions ? "Sẽ nhớ quyết định quyền theo site." : "Sẽ không nhớ quyết định quyền theo site.");
    }

    private void ToggleWarnDangerousDownloads()
    {
        _settings.WarnDangerousDownloads = !_settings.WarnDangerousDownloads;
        SaveSettings();
        SetStatus(_settings.WarnDangerousDownloads ? "Đã bật cảnh báo tải file nguy hiểm." : "Đã tắt cảnh báo tải file nguy hiểm.");
    }

    private void ToggleClearDataOnExit()
    {
        _settings.ClearDataOnExit = !_settings.ClearDataOnExit;
        SaveSettings();
        SetStatus(_settings.ClearDataOnExit ? "Sẽ xoá dữ liệu duyệt web khi thoát." : "Sẽ giữ dữ liệu duyệt web khi thoát.");
    }

    private void ToggleAutoUpdate()
    {
        _settings.AutoUpdateEnabled = !_settings.AutoUpdateEnabled;
        SaveSettings();
        SetStatus(_settings.AutoUpdateEnabled
            ? "Đã bật kiểm tra cập nhật khi khởi động."
            : "Đã tắt kiểm tra cập nhật khi khởi động.");
    }

    private void ClearSavedPermissions()
    {
        _settings.SitePermissions.Clear();
        SaveSettings();
        SetStatus("Đã xoá các quyết định quyền đã lưu.");
    }

    private void ShowTabContextMenu(Tab tab, Point screenPoint)
    {
        var menu = new ContextMenuStrip();
        Theme.StyleMenu(menu);

        void Add(string text, Action action, bool enabled = true)
        {
            var item = new ToolStripMenuItem(text) { Enabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        Add(tab.IsPinned ? "Bỏ ghim tab" : "Ghim tab", () => _tabs.SetPinned(tab, !tab.IsPinned));
        Add("Nhân bản tab", () => _ = OpenTabAsync(tab.Url));
        menu.Items.Add(new ToolStripSeparator());
        Add("Đóng tab", () => _ = CloseTabAsync(tab), !tab.IsPinned);
        Add("Đóng các tab khác", () => CloseOtherTabs(tab));
        Add("Đóng tab bên phải", () => CloseTabsToRight(tab));
        menu.Items.Add(new ToolStripSeparator());
        Add("Mở lại tab vừa đóng", ReopenClosedTab, _closedUrls.Count > 0);

        menu.Closed += (_, _) =>
        {
            if (!menu.IsDisposed)
            {
                BeginInvoke(new Action(() =>
                {
                    if (!menu.IsDisposed) menu.Dispose();
                }));
            }
        };
        menu.Show(screenPoint);
    }

    private void CloseOtherTabs(Tab keep)
    {
        _ = CloseOtherTabsAsync(keep);
    }

    private async Task CloseOtherTabsAsync(Tab keep)
    {
        var pool = _pool;
        foreach (var t in _tabs.Tabs.Where(x => !ReferenceEquals(x, keep) && !x.IsPinned).ToList())
        {
            if (!string.IsNullOrWhiteSpace(t.Url)) _closedUrls.Add(t.Url);
            if (pool is not null)
            {
                var view = pool.Find(t.Id);
                if (view is not null)
                {
                    try { await pool.EvictAsync(view); } catch { }
                }
            }
        }
        _tabs.CloseOthers(keep);
        if (_tabs.Active is not null) await ActivateTabAsync(_tabs.Active);
        else UpdateChrome();
    }

    private void CloseTabsToRight(Tab from)
    {
        _ = CloseTabsToRightAsync(from);
    }

    private async Task CloseTabsToRightAsync(Tab from)
    {
        var list = _tabs.Tabs.ToList();
        var index = list.IndexOf(from);
        if (index < 0) return;
        for (var i = list.Count - 1; i > index; i--)
        {
            var t = list[i];
            if (t.IsPinned) continue;
            if (!string.IsNullOrWhiteSpace(t.Url)) _closedUrls.Add(t.Url);
            var view = _pool?.Find(t.Id);
            if (view is not null)
            {
                try { await _pool.EvictAsync(view); } catch { }
            }
            _tabs.Close(t);
        }
        if (_tabs.Active is not null) await ActivateTabAsync(_tabs.Active);
        else UpdateChrome();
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
        Add("Lọc phần tử quảng cáo (CSS)", () => { _settings.CosmeticAdBlock = !_settings.CosmeticAdBlock; SaveSettings(); SetStatus(_settings.CosmeticAdBlock ? "Bật lọc phần tử quảng cáo." : "Tắt lọc phần tử quảng cáo."); }, check: true, isChecked: _settings.CosmeticAdBlock);
        Add("Chế độ đọc sạch (reader mode)", ToggleReaderMode, check: true, isChecked: _readerModeActive);
        Add("Tab dọc (vertical tabs)", ToggleVerticalTabs, check: true, isChecked: _settings.VerticalTabs);
        Add("Tiêu đề cửa sổ tùy chỉnh", () => { _customTitleBar = !_customTitleBar; SaveSettings(); SetStatus(_customTitleBar ? "Bật tiêu đề tùy chỉnh." : "Tắt tiêu đề tùy chỉnh."); }, check: true, isChecked: _customTitleBar);
        Add("DNS-over-HTTPS (ghi chú)", () => { _settings.DnsOverHttps = !_settings.DnsOverHttps; SaveSettings(); SetStatus(_settings.DnsOverHttps ? "Bật ghi chú DNS-over-HTTPS." : "Tắt ghi chú DNS-over-HTTPS."); }, check: true, isChecked: _settings.DnsOverHttps);
        Add("Điều khiển phát nội dung", () => _ = ToggleMediaPlaybackAsync());
        Add("Chụp màn hình trang", () => _ = TakeScreenshotAsync());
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

        var themeMenu = new ToolStripMenuItem("Giao diện");
        foreach (var (label, mode) in new[] { ("Theo hệ thống", "System"), ("Sáng", "Light"), ("Tối", "Dark") })
        {
            var value = mode;
            var item = new ToolStripMenuItem(label)
            {
                Checked = string.Equals(_settings.ThemeMode, value, StringComparison.OrdinalIgnoreCase),
                CheckOnClick = false
            };
            item.Click += (_, _) => SetThemeMode(value);
            themeMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(themeMenu);

        var privacyMenu = new ToolStripMenuItem("Riêng tư & bảo mật");
        void AddPrivacy(string text, Action action, bool check = false, bool isChecked = false)
        {
            var item = new ToolStripMenuItem(text) { Checked = check && isChecked };
            item.Click += (_, _) => action();
            privacyMenu.DropDownItems.Add(item);
        }
        AddPrivacy("Hỏi trước khi cấp quyền nhạy cảm", () => ToggleAskSitePermissions(), true, _settings.AskSitePermissions);
        AddPrivacy("Nhớ quyết định quyền theo site", () => ToggleRememberSitePermissions(), true, _settings.RememberSitePermissions);
        AddPrivacy("Cảnh báo tải file nguy hiểm", () => ToggleWarnDangerousDownloads(), true, _settings.WarnDangerousDownloads);
        AddPrivacy("Xoá dữ liệu khi thoát (bật)", () => ToggleClearDataOnExit(), true, _settings.ClearDataOnExit);
        privacyMenu.DropDownItems.Add(new ToolStripSeparator());
        var clearPerm = new ToolStripMenuItem("Xoá quyết định quyền đã lưu");
        clearPerm.Click += (_, _) => ClearSavedPermissions();
        privacyMenu.DropDownItems.Add(clearPerm);
        menu.Items.Add(privacyMenu);

        Separator();
        Add("Cài đặt (eco://settings)", () => OpenInternalPage(InternalPages.Settings));
        Add("Bookmark (eco://bookmarks)", () => OpenInternalPage(InternalPages.Bookmarks));
        Add("Lịch sử (eco://history)", () => OpenInternalPage(InternalPages.History));
        Add("Quản lý mật khẩu / Nhập CSV…", OpenPasswordManager);
        Add("Xoá dữ liệu duyệt web…", () => _ = WipeDataAsync());
        Add("Mở ecobrowse.json", OpenSettingsFile);
        Add("Mở thư mục dữ liệu", () => OpenPath(AppPaths.DataDir));
        Add("Mở thư mục userscript", () => OpenPath(AppPaths.UserscriptsDir));
        Add("Chụp màn hình (Ctrl+Shift+S)", () => _ = ScreenshotAsync(), Keys.Control | Keys.Shift | Keys.S);
        Separator();
        Add("Kiểm tra cập nhật…", () => _ = CheckForUpdatesAsync(manual: true));
        Add("Tự kiểm tra cập nhật khi khởi động", () => ToggleAutoUpdate(), check: true, isChecked: _settings.AutoUpdateEnabled);
        Add("Phím tắt & giới thiệu", ShowAbout);
        Add("Thoát", Close);

        menu.Closed += (_, _) =>
        {
            if (!menu.IsDisposed)
            {
                BeginInvoke(new Action(() =>
                {
                    if (!menu.IsDisposed) menu.Dispose();
                }));
            }
        };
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

        menu.Closed += (_, _) =>
        {
            if (!menu.IsDisposed)
            {
                BeginInvoke(new Action(() =>
                {
                    if (!menu.IsDisposed) menu.Dispose();
                }));
            }
        };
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

    private async Task ScreenshotAsync()
    {
        try
        {
            var view = LiveActive;
            if (view is null)
            {
                SetStatus("Không có trang web nào để chụp.");
                return;
            }

            Directory.CreateDirectory(AppPaths.DownloadsDir);
            var fileName = $"EcoBrowse_Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            var filePath = Path.Combine(AppPaths.DownloadsDir, fileName);

            // Ưu tiên dùng WebView2 CapturePreview (chụp nội dung trang đã render).
            try
            {
                using var stream = await view.WebView.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, 0);
                using var fs = File.Create(filePath);
                await stream.CopyToAsync(fs);
                SetStatus($"Đã chụp màn hình: {filePath}");
                return;
            }
            catch (Exception ex)
            {
                Log.Warn("CapturePreview fallback: " + ex.Message);
            }

            // Fallback: vẽ bitmap từ điều khiển WinForms.
            using var bmp = new Bitmap(view.WebView.Width, view.WebView.Height);
            view.WebView.DrawToBitmap(bmp, new Rectangle(0, 0, view.WebView.Width, view.WebView.Height));
            bmp.Save(filePath, ImageFormat.Png);
            SetStatus($"Đã chụp màn hình (fallback): {filePath}");
        }
        catch (Exception ex)
        {
            Log.Error("Screenshot: " + ex.Message);
            SetStatus("Chụp màn hình thất bại: " + ex.Message);
        }
    }

    private PasswordStore? _passwordStore;

    private PasswordStore GetPasswordStore()
    {
        _passwordStore ??= new PasswordStore(Path.Combine(AppPaths.DataDir, "Passwords", "passwords.json"));
        return _passwordStore;
    }

    private void OpenPasswordManager()
    {
        using var form = new PasswordManagerForm(GetPasswordStore());
        form.ShowDialog(this);
    }

    private void TryClearDataOnExit()
    {
        if (_inPrivate || !_settings.ClearDataOnExit) return;
        try
        {
            // Clear session data in normal profile. Runs on exit; best effort.
            var profileDir = AppPaths.ProfileDir;
            // Remove common Chromium cache/storage folders but keep profile root settings.
            foreach (var name in new[] { "Cache", "Code Cache", "GPUCache", "DawnCache", "Local Storage", "IndexedDB", "Session Storage", "Service Worker", "Network" })
            {
                var p = Path.Combine(profileDir, name);
                if (Directory.Exists(p)) Directory.Delete(p, true);
            }
            foreach (var file in new[] { "History", "History-journal", "Cookies", "Cookies-journal", "Login Data", "Login Data-journal", "Web Data", "Web Data-journal" })
            {
                var p = Path.Combine(profileDir, file);
                if (File.Exists(p)) File.Delete(p);
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Clear-on-exit: " + ex.Message);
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

    // ------------------------------------------------------------------
    // P12–P19 handlers
    // ------------------------------------------------------------------

    private void ToggleReaderMode()
    {
        if (LiveActive is not ViewEntry live)
        {
            SetStatus("Chưa có trang web để áp dụng chế độ đọc.");
            return;
        }
        _readerModeActive = !_readerModeActive;
        _readerModeButton!.Checked = _readerModeActive;
        SaveSettings();
        try
        {
            var script = _readerModeActive ? ReaderMode.EnterScript : ReaderMode.ExitScript;
            _ = live.WebView.ExecuteScriptAsync(script);
            SetStatus(_readerModeActive ? "Đã bật chế độ đọc sạch (Esc để thoát)." : "Đã tắt chế độ đọc sạch.");
        }
        catch (Exception ex)
        {
            Log.Warn("Reader mode: " + ex.Message);
            SetStatus("Không áp dụng được chế độ đọc: " + ex.Message);
        }
    }

    private async Task TakeScreenshotAsync()
    {
        try
        {
            var target = _viewport;
            using var bmp = ScreenshotAndQr.CaptureViewport(target);
            var path = ScreenshotAndQr.SavePng(bmp, "ecobrowse-screenshot");
            SetStatus("Đã chụp màn hình: " + path);
        }
        catch (Exception ex)
        {
            Log.Warn("Screenshot: " + ex.Message);
            SetStatus("Chụp màn hình thất bại: " + ex.Message);
        }
        await Task.CompletedTask;
    }

    private async Task ToggleMediaPlaybackAsync()
    {
        if (LiveActive is not ViewEntry live)
        {
            SetStatus("Chưa có trang web.");
            return;
        }
        try
        {
            var status = await live.WebView.ExecuteScriptAsync(MediaControls.StatusScript);
            var playing = status != null && status.Contains("\"playing\":true");
            var script = playing ? MediaControls.StopScript : MediaControls.TogglePlayScript;
            _ = live.WebView.ExecuteScriptAsync(script);
            SetStatus(playing ? "Đã dừng phát nội dung." : "Đã bật/tắt phát nội dung.");
        }
        catch (Exception ex)
        {
            Log.Warn("Media controls: " + ex.Message);
            SetStatus("Không điều khiển được phát nội dung: " + ex.Message);
        }
        await Task.CompletedTask;
    }

    private void ToggleVerticalTabs()
    {
        _settings.VerticalTabs = !_settings.VerticalTabs;
        _verticalTabsButton!.Checked = _settings.VerticalTabs;
        SaveSettings();
        ApplyVerticalTabs(_settings.VerticalTabs);
        SetStatus(_settings.VerticalTabs ? "Đã bật tab dọc." : "Đã quay lại tab ngang.");
    }

    private void ApplyVerticalTabs(bool enable)
    {
        _tabStrip.Visible = !enable;
        _verticalTabStrip.Visible = enable;

        if (enable)
        {
            _verticalTabStrip.SetTabs(_tabs.Tabs.Select(t => new TabViewItem(
                t.Id,
                string.IsNullOrWhiteSpace(t.Title) ? "Tab mới" : t.Title,
                _tabs.Active?.Id == t.Id,
                t.IsSuspended,
                t.IsPinned,
                t.Url)));
            _verticalTabStrip.EnsureActiveVisible();
        }
    }

    private void ShowPerSiteAdBlockEditor()
    {
        var dialog = new Form
        {
            Text = "Chặn quảng cáo theo từng site",
            Size = new Size(700, 500),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Theme.Bg,
        };

        var list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
        };
        list.Columns.Add("Host", 300);
        list.Columns.Add("Trạng thái", 120);

        foreach (var kv in _settings.PerSiteAdBlock.OrderBy(k => k.Key))
        {
            var item = new ListViewItem(kv.Key);
            item.SubItems.Add(kv.Value ? "Cho phép" : "Chặn");
            list.Items.Add(item);
        }

        var btnAdd = new Button { Text = "Thêm host", Width = 100, Height = 30 };
        var btnToggle = new Button { Text = "Đổi trạng thái", Width = 120, Height = 30 };
        var btnRemove = new Button { Text = "Xoá", Width = 80, Height = 30 };
        var btnClose = new Button { Text = "Đóng", Width = 80, Height = 30 };

        btnAdd.Click += (_, _) =>
        {
            var input = ShowInputDialog("Nhập host (ví dụ: example.com):", "Thêm host");
            if (!string.IsNullOrWhiteSpace(input))
            {
                var host = input.Trim().ToLowerInvariant();
                if (!_settings.PerSiteAdBlock.ContainsKey(host))
                {
                    _settings.PerSiteAdBlock[host] = false;
                    SaveSettings();
                    var item = new ListViewItem(host);
                    item.SubItems.Add("Chặn");
                    list.Items.Add(item);
                }
            }
        };

        btnToggle.Click += (_, _) =>
        {
            if (list.SelectedItems.Count > 0)
            {
                var host = list.SelectedItems[0].Text;
                var current = _settings.PerSiteAdBlock[host];
                _settings.PerSiteAdBlock[host] = !current;
                SaveSettings();
                list.SelectedItems[0].SubItems[1].Text = _settings.PerSiteAdBlock[host] ? "Cho phép" : "Chặn";
            }
        };

        btnRemove.Click += (_, _) =>
        {
            if (list.SelectedItems.Count > 0)
            {
                var host = list.SelectedItems[0].Text;
                _settings.PerSiteAdBlock.Remove(host);
                SaveSettings();
                list.Items.Remove(list.SelectedItems[0]);
            }
        };

        btnClose.Click += (_, _) => dialog.Close();

        var btnPanel = new Panel { Dock = DockStyle.Bottom, Height = 40, BackColor = Theme.Toolbar };
        btnPanel.Controls.AddRange(new Control[] { btnAdd, btnToggle, btnRemove, btnClose });
        btnAdd.Location = new Point(10, 5);
        btnToggle.Location = new Point(120, 5);
        btnRemove.Location = new Point(250, 5);
        btnClose.Location = new Point(dialog.Width - 100, 5);

        dialog.Controls.Add(list);
        dialog.Controls.Add(btnPanel);
        dialog.ShowDialog(this);
    }

    private string? ShowInputDialog(string prompt, string title)
    {
        var inputDialog = new Form
        {
            Text = title,
            Size = new Size(400, 150),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Theme.Bg,
        };

        var label = new Label
        {
            Text = prompt,
            Location = new Point(20, 20),
            Size = new Size(360, 20),
            ForeColor = Theme.Text,
        };

        var textBox = new TextBox
        {
            Location = new Point(20, 50),
            Size = new Size(340, 25),
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
        };

        var btnOk = new Button { Text = "OK", Location = new Point(240, 90), Size = new Size(60, 25), DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "Hủy", Location = new Point(310, 90), Size = new Size(60, 25), DialogResult = DialogResult.Cancel };

        inputDialog.Controls.AddRange(new Control[] { label, textBox, btnOk, btnCancel });
        inputDialog.AcceptButton = btnOk;
        inputDialog.CancelButton = btnCancel;

        return inputDialog.ShowDialog(this) == DialogResult.OK ? textBox.Text : null;
    }

    private void InjectCosmeticAdBlock(ViewEntry entry)
    {
        if (!_settings.CosmeticAdBlock) return;
        try
        {
            var script = _cosmeticBlocker.HideScript();
            if (!string.IsNullOrEmpty(script))
                _ = entry.WebView.ExecuteScriptAsync(script);
        }
        catch (Exception ex)
        {
            Log.Warn("Cosmetic adblock inject: " + ex.Message);
        }
    }

    private void ApplyReaderModeToLive(ViewEntry entry)
    {
        if (!_settings.ReaderMode || _readerModeActive) return;
        try
        {
            _ = entry.WebView.ExecuteScriptAsync(ReaderMode.EnterScript);
            _readerModeActive = true;
            _readerModeButton!.Checked = true;
        }
        catch { /* ignore */ }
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
            case Keys.Control | Keys.Shift | Keys.S:
                _ = ScreenshotAsync();
                return true;
            case Keys.Control | Keys.R:
            case Keys.F5:
                Reload();
                return true;
            case Keys.Control | Keys.F:
                _ = FindAsync();
                return true;
            case Keys.Control | Keys.D:
                ToggleBookmark();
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
                if (_findBar.Visible)
                {
                    HideFindBar();
                    return true;
                }
                // On the built-in page Esc clears the search field instead of "stop".
                if (_newTabPage.Visible)
                {
                    _newTabPage.ClearSearch();
                    return true;
                }
                if (_settingsPage.Visible)
                {
                    return true;
                }
                if (_bookmarksPage.Visible)
                {
                    return true;
                }
                if (_historyPage.Visible)
                {
                    return true;
                }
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

        // Allow only known-safe schemes inside the browser. External schemes
        // (mailto/tel/...) are handled separately and never navigated by WebView2.
        return parsed.Scheme.ToLowerInvariant() switch
        {
            "http" or "https" or "file" or "about" or "chrome-extension" or "edge" or "view-source" or "blob" => true,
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

    // ------------------------------------------------------------------
    // Cập nhật (tùy chọn, không chạy ngầm)
    // ------------------------------------------------------------------

    private async Task CheckForUpdatesAsync(bool manual = false)
    {
        if (_updateChecking || _updateChecker is null || _updateManager is null) return;

        // Giới hạn kiểm tra tự động: không quá 1 lần/24 giờ.
        if (!manual && _settings.LastUpdateCheckUtc > DateTime.UtcNow.AddHours(-24))
            return;

        _updateChecking = true;
        try
        {
            if (manual) SetStatus("Đang kiểm tra cập nhật…");

            var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.4.2";
            var info = await _updateChecker.CheckForUpdateAsync(current, _settings.UpdateChannel);

            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            SaveSettings();

            if (info is null)
            {
                if (manual)
                {
                    if (string.IsNullOrWhiteSpace(_settings.UpdateCheckUrl))
                        MessageBox.Show(this, "Chưa cấu hình URL kiểm tra cập nhật. Vui lòng cài đặt UpdateCheckUrl trong ecobrowse.json.", "Cập nhật EcoBrowse",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else
                        MessageBox.Show(this, "Bạn đang dùng phiên bản mới nhất.", "Cập nhật EcoBrowse",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            // Bỏ qua phiên bản đã chọn (không thông báo lại cho đến khi có bản mới hơn).
            if (!string.IsNullOrWhiteSpace(_settings.IgnoredVersion) &&
                !UpdateChecker.IsNewerThan(info.Version, _settings.IgnoredVersion))
            {
                return;
            }

            _pendingUpdate = info;
            ShowUpdateNotification(info);
        }
        catch (Exception ex)
        {
            if (manual)
                MessageBox.Show(this, "Không kiểm tra được cập nhật:\n" + ex.Message, "Cập nhật EcoBrowse",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _updateChecking = false;
        }
    }

    private void ShowUpdateNotification(UpdateInfo info)
    {
        var msg =
            $"Có phiên bản mới: {info.Version}\n" +
            (string.IsNullOrWhiteSpace(info.Name) ? "" : info.Name + "\n") +
            "\n" +
            (string.IsNullOrWhiteSpace(info.Body)
                ? "(Không có ghi chú phát hành)"
                : info.Body) +
            "\n\nTải xuống và cập nhật ngay không?";

        var result = MessageBox.Show(this, msg, "Cập nhật EcoBrowse",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information,
            MessageBoxDefaultButton.Button2);

        if (result == DialogResult.Yes)
        {
            _ = DownloadAndApplyUpdateAsync(info);
        }
        else if (result == DialogResult.Cancel)
        {
            // Người dùng chọn "Hủy" → bỏ qua phiên bản này.
            _settings.IgnoredVersion = info.Version;
            SaveSettings();
        }
    }

    private async Task DownloadAndApplyUpdateAsync(UpdateInfo info)
    {
        if (_updateManager is null) return;

        using var dlg = new ProgressForm("Đang tải bản cập nhật…");

        try
        {
            // Progress đã được xử lý bởi OnUpdateDownloadProgress (đã đăng ký trong constructor).
            await _updateManager.DownloadUpdateAsync(info);

            dlg.Close();

            if (!string.IsNullOrEmpty(_updateDownloadPath))
            {
                var result = MessageBox.Show(this,
                    "Tải xuống thành công. Khởi động lại EcoBrowse để áp dụng cập nhật ngay không?",
                    "Cập nhật EcoBrowse", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button1);
                if (result == DialogResult.Yes)
                {
                    ApplyUpdate(_updateDownloadPath);
                }
            }
        }
        catch (Exception ex)
        {
            try { dlg.Close(); } catch { }
            MessageBox.Show(this, "Tải cập nhật thất bại:\n" + ex.Message, "Cập nhật EcoBrowse",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnUpdateDownloadProgress(long received, long total)
    {
        var percent = total > 0 ? (int)(received * 100 / total) : 0;
        SetStatus($"Đang tải cập nhật: {percent}%");
    }

    private void OnUpdateDownloadCompleted(string path)
    {
        _updateDownloadPath = path;
    }

    private void OnUpdateDownloadFailed(string message)
    {
        MessageBox.Show(this, "Tải cập nhật thất bại:\n" + message, "Cập nhật EcoBrowse",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void ApplyUpdate(string newExePath)
    {
        if (_updateManager is null) return;

        var batPath = _updateManager.PrepareApplyScript(newExePath);
        _updateManager.ApplyAndExit(batPath, newExePath, _currentExe, Process.GetCurrentProcess().Id);
    }

    private void Cleanup()
    {
        if (_closing) return;
        _closing = true;

        try
        {
            Application.RemoveMessageFilter(_shortcutFilter);
            ThemeManager.Changed -= ApplyTheme;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        }
        catch
        {
            // ignore
        }

        // Best-effort clear-on-exit before profile disposal.
        TryClearDataOnExit();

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
