using System.Drawing;
using System.Drawing.Drawing2D;
using EcoBrowse.Core.Settings;

namespace EcoBrowse.UI;

/// <summary>
/// Native settings page (eco://settings). No WebView2, pure WinForms.
/// </summary>
internal sealed class SettingsPage : Control
{
    private readonly AppSettings _settings;
    private readonly Action _onSave;
    private readonly List<SettingsSection> _sections = new();

    private float _scale = 1f;
    private int _hoverSection = -1;
    private int _hoverItem = -1;
    private int _hoverLink = -1;

    public event Action<string>? SearchRequested;

    public SettingsPage(AppSettings settings, Action onSave)
    {
        _settings = settings;
        _onSave = onSave;

        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);

        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;
        Visible = false;

        BuildSections();

        ThemeManager.Changed += OnThemeChanged;
    }

    private void BuildSections()
    {
        _sections.Clear();

        // Appearance
        _sections.Add(new SettingsSection("Giao diện", new[]
        {
            new SettingsItem("Chế độ giao diện", "ThemeMode",
                new List<(string Label, string Value)> { ("Hệ thống", "System"), ("Sáng", "Light"), ("Tối", "Dark") },
                _settings.ThemeMode,
                v => { _settings.ThemeMode = v; ThemeManager.Apply(v); MarkDirty(); },
                "Tự động theo Windows, hoặc ép Sáng/Tối"),

            new SettingsItem("Tab dọc (vertical tabs)", "VerticalTabs",
                _settings.VerticalTabs,
                v => { _settings.VerticalTabs = v; MarkDirty(); },
                "Sắp xếp tab theo cột bên trái thay vì thanh ngang đầu cửa sổ"),

            new SettingsItem("Chế độ đọc sạch (reader mode)", "ReaderMode",
                _settings.ReaderMode,
                v => { _settings.ReaderMode = v; MarkDirty(); },
                "Ẩn phần phụ (quảng cáo, sidebar...), chỉ hiển thị nội dung bài viết"),

            new SettingsItem("Thanh tiêu đề tùy chỉnh", "CustomTitleBar",
                _settings.CustomTitleBar,
                v => { _settings.CustomTitleBar = v; MarkDirty(); },
                "Vẽ lại thanh tiêu đề cửa sổ thay vì dùng tiêu đề Windows mặc định"),
        }));

        // Privacy & Security
        _sections.Add(new SettingsSection("Riêng tư & Bảo mật", new[]
        {
            new SettingsItem("Hỏi trước khi cấp quyền nhạy cảm", "AskSitePermissions",
                _settings.AskSitePermissions,
                v => { _settings.AskSitePermissions = v; MarkDirty(); },
                "Hiện hộp thoại Yes/No khi site xin camera/mic/vị trí..."),

            new SettingsItem("Nhớ quyết định quyền theo site", "RememberSitePermissions",
                _settings.RememberSitePermissions,
                v => { _settings.RememberSitePermissions = v; MarkDirty(); },
                "Lưu Allow/Deny vào settings, không hỏi lại"),

            new SettingsItem("Cảnh báo tải file nguy hiểm", "WarnDangerousDownloads",
                _settings.WarnDangerousDownloads,
                v => { _settings.WarnDangerousDownloads = v; MarkDirty(); },
                "Cảnh báo .exe, .bat, .ps1, .msi... trước khi tải"),

            new SettingsItem("Xoá dữ liệu khi thoát", "ClearDataOnExit",
                _settings.ClearDataOnExit,
                v => { _settings.ClearDataOnExit = v; MarkDirty(); },
                "Xoá cache/cookies/history/storage khi đóng app (chỉ profile thường)"),

            new SettingsItem("Chặn quảng cáo / tracker", "AdBlockEnabled",
                _settings.AdBlockEnabled,
                v => { _settings.AdBlockEnabled = v; MarkDirty(); },
                "Sử dụng blocklist nội bộ"),

            new SettingsItem("Lọc phần tử quảng cáo (CSS)", "CosmeticAdBlock",
                _settings.CosmeticAdBlock,
                v => { _settings.CosmeticAdBlock = v; MarkDirty(); },
                "Ẩn các phần tử quảng cáo bằng CSS selector (bên ngoài chặn request)"),

            new SettingsItem("Chặn quảng cáo theo từng site", "PerSiteAdBlock",
                () =>
                {
                    var form = FindForm() as MainForm;
                    if (form != null)
                    {
                        form.BeginInvoke(new Action(() =>
                        {
                            typeof(MainForm).GetMethod("ShowPerSiteAdBlockEditor",
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
                                .Invoke(form, null);
                        }));
                    }
                }, "Quản lý danh sách site cho phép/chặn quảng cáo riêng lẻ (hiện có " + _settings.PerSiteAdBlock.Count + " site)"),

            new SettingsItem("Chống theo dõi nghiêm ngặt", "StrictTrackingPrevention",
                _settings.StrictTrackingPrevention,
                v => { _settings.StrictTrackingPrevention = v; MarkDirty(); },
                "Chromium strict tracking prevention (chặn nhiều cross-site tracking hơn)"),

            new SettingsItem("DNS-over-HTTPS", "DnsOverHttps",
                _settings.DnsOverHttps,
                v => { _settings.DnsOverHttps = v; MarkDirty(); },
                "Mã hóa truy vấn DNS qua HTTPS (WebView2 hiện dùng theo hệ thống)"),

            new SettingsItem("Chỉ HTTPS (nâng cấp tự động)", "HttpsOnly",
                _settings.HttpsOnly,
                v => { _settings.HttpsOnly = v; MarkDirty(); },
                "Tự nâng cấp HTTP → HTTPS cho trang công cộng"),

            new SettingsItem("Xoá quyết định quyền đã lưu", "ClearSitePermissions",
                () => { _settings.SitePermissions.Clear(); _onSave?.Invoke(); MarkDirty(); },
                "Xoá toàn bộ Allow/Deny đã lưu cho các site"),
        }));

        // Performance
        _sections.Add(new SettingsSection("Hiệu năng & RAM", new[]
        {
            new SettingsItem("Số WebView sống tối đa", "MaxLiveViews",
                new List<(string Label, string Value)> { ("1","1"),("2","2"),("3","3"),("4","4"),("5","5"),("6","6"),("7","7"),("8","8") },
                _settings.MaxLiveViews.ToString(),
                v => { if (int.TryParse(v, out var n)) _settings.MaxLiveViews = Math.Clamp(n, 1, 8); MarkDirty(); },
                "Ít hơn = ít RAM hơn, tab nền reload chậm hơn"),

            new SettingsItem("Ngưỡng RAM mềm (MB)", "MemoryBudgetMB",
                new List<(string Label, string Value)> { ("256","256"),("512","512"),("768","768"),("900","900"),("1024","1024"),("1536","1536"),("2048","2048") },
                _settings.MemoryBudgetMB.ToString(),
                v => { if (int.TryParse(v, out var n)) _settings.MemoryBudgetMB = Math.Clamp(n, 128, 4096); MarkDirty(); },
                "Mục tiêu RAM cho cả tiến trình, dùng để co pool"),

            new SettingsItem("Low-memory sau idle (giây)", "IdleLowMemoryAfterSeconds",
                new List<(string Label, string Value)> { ("0","0"),("30","30"),("60","60"),("120","120"),("300","300") },
                _settings.IdleLowMemoryAfterSeconds.ToString(),
                v => { if (int.TryParse(v, out var n)) _settings.IdleLowMemoryAfterSeconds = Math.Max(0, n); MarkDirty(); },
                "0 = tắt; sau khoảng này báo cho Chromium giảm ưu tiên"),

            new SettingsItem("Deep sleep sau (phút)", "DeepSleepAfterMinutes",
                new List<(string Label, string Value)> { ("0","0"),("1","1"),("5","5"),("10","10"),("30","30") },
                _settings.DeepSleepAfterMinutes.ToString(),
                v => { if (int.TryParse(v, out var n)) _settings.DeepSleepAfterMinutes = Math.Max(0, n); MarkDirty(); },
                "0 = tắt; ẩn cửa sổ lâu → giải phóng mọi WebView"),

            new SettingsItem("Tự co pool khi vượt ngưỡng", "AutoShrink",
                _settings.AutoShrink,
                v => { _settings.AutoShrink = v; MarkDirty(); },
                "Tự động giảm số WebView sống khi RAM vượt ngưỡng"),

            new SettingsItem("Chế độ bộ nhớ agresif", "AggressiveMemoryMode",
                _settings.AggressiveMemoryMode,
                v => { _settings.AggressiveMemoryMode = v; MarkDirty(); },
                "Gộp renderer processes mạnh hơn (ít RAM hơn, kém site isolation hơn)"),

            new SettingsItem("Thu gom bộ nhớ sau khi tỉnh từ deep sleep", "CollectGcOnWake",
                _settings.CollectGcOnWake,
                v => { _settings.CollectGcOnWake = v; MarkDirty(); },
                "Gọi GC.Collect khi cửa sổ tỉnh lại từ deep sleep"),
        }));

        // Tiện ích
        _sections.Add(new SettingsSection("Tiện ích", new[]
        {
            new SettingsItem("Điều khiển phát nội dung (media)", "MediaControls",
                _settings.MediaControls,
                v => { _settings.MediaControls = v; MarkDirty(); },
                "Nút play/pause/dừng audio/video từ thanh công cụ"),

            new SettingsItem("Chụp màn hình trang", "Screenshot",
                () =>
                {
                    var form = FindForm() as MainForm;
                    if (form != null)
                    {
                        form.BeginInvoke(new Action(async () =>
                        {
                            typeof(MainForm).GetMethod("TakeScreenshotAsync",
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
                                .Invoke(form, null);
                        }));
                    }
                }, "Chụp ảnh trang web đang xem"),
        }));

        // Search & Address bar
        _sections.Add(new SettingsSection("Tìm kiếm & Thanh địa chỉ", new[]
        {
            new SettingsItem("Công cụ tìm kiếm mặc định", "SearchUrl",
                new List<(string Label, string Value)> {
                    ("DuckDuckGo", "https://duckduckgo.com/?q="),
                    ("Google", "https://www.google.com/search?q="),
                    ("Bing", "https://www.bing.com/search?q="),
                    ("Startpage", "https://www.startpage.com/sp/search?q="),
                    ("Brave Search", "https://search.brave.com/search?q="),
                },
                _settings.SearchUrl,
                v => { _settings.SearchUrl = v; MarkDirty(); },
                "Dùng khi nhập từ khóa không phải URL"),

            new SettingsItem("Gợi ý tìm kiếm khi gõ", "SearchSuggestions",
                _settings.SearchSuggestions,
                v => { _settings.SearchSuggestions = v; MarkDirty(); },
                "Gửi prefix đến search engine để lấy gợi ý (có thể gửi lịch sử gõ)"),
        }));

        // Downloads
        _sections.Add(new SettingsSection("Tải xuống", new[]
        {
            new SettingsItem("Hỏi vị trí lưu mỗi lần", "AskDownloadLocation",
                _settings.AskDownloadLocation,
                v => { _settings.AskDownloadLocation = v; MarkDirty(); },
                "Mở dialog Save As thay vì tải thẳng vào thư mục Downloads"),
        }));

        // Cập nhật
        _sections.Add(new SettingsSection("Cập nhật", new[]
        {
            new SettingsItem("URL kiểm tra phiên bản mới", "EditUpdateUrl",
                () =>
                {
                    var file = EcoBrowse.AppPaths.SettingsFile;
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "notepad.exe",
                        Arguments = $"\"{file}\"",
                        UseShellExecute = true
                    });
                }, "Mở ecobrowse.json để sửa URL manifest JSON. Ví dụ: https://mymanifest.example.com/manifest.json. Để trắng = không kiểm tra."),

            new SettingsItem("Kênh cập nhật", "UpdateChannel",
                new List<(string Label, string Value)> { ("Stable", "stable"), ("Beta", "beta"), ("Dev", "dev") },
                _settings.UpdateChannel,
                v => { _settings.UpdateChannel = v; MarkDirty(); },
                "Chỉ nhận thông báo cho kênh này."),

            new SettingsItem("Tự kiểm tra cập nhật khi khởi động", "AutoUpdateEnabled",
                _settings.AutoUpdateEnabled,
                v => { _settings.AutoUpdateEnabled = v; MarkDirty(); },
                "Mặc định tắt để tôn trọng 'không auto-update ngầm'."),
        }));

        // Advanced / Maintenance
        _sections.Add(new SettingsSection("Nâng cao & Bảo trì", new[]
        {
            new SettingsItem("Mở thư mục dữ liệu", "OpenDataDir",
                () =>
                {
                    var path = EcoBrowse.AppPaths.DataDir;
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = path,
                        UseShellExecute = true
                    });
                }, "Thư mục chứa settings, profile, cache, log..."),

            new SettingsItem("Mở file settings (ecobrowse.json)", "OpenSettingsFile",
                () =>
                {
                    var file = EcoBrowse.AppPaths.SettingsFile;
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "notepad.exe",
                        Arguments = $"\"{file}\"",
                        UseShellExecute = true
                    });
                }, "Chỉnh sửa JSON thủ công nếu cần"),

            new SettingsItem("Xoá toàn bộ dữ liệu duyệt web", "WipeData",
                () =>
                {
                    var form = FindForm() as MainForm;
                    if (form != null)
                    {
                        if (MessageBox.Show(this, "Xoá toàn bộ lịch sử, cookie, cache, mật khẩu, session...?", "Xác nhận",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                        {
                            form.BeginInvoke(new Action(() =>
                            {
                                typeof(MainForm).GetMethod("WipeDataAsync",
                                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
                                    .Invoke(form, null);
                            }));
                        }
                    }
                }, "Không thể hoàn tác"),
        }));

        // About
        _sections.Add(new SettingsSection("Giới thiệu", new[]
        {
            new SettingsItem("EcoBrowse 1.1.0", "Version", "WinForms + WebView2 · .NET 8 · Portable"),
            new SettingsItem("Chromium Engine", "WebView2Version", $"WebView2 Runtime: {GetWebView2Version()}"),
            new SettingsItem("Mã nguồn mở", "GitHub",
                () =>
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "https://github.com/lenhung55056/ecobrowse",
                        UseShellExecute = true
                    });
                }, "GitHub repository"),
        }));
    }

    private string GetWebView2Version()
    {
        try
        {
            return Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch { return "Unknown"; }
    }

    private void OnThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(OnThemeChanged)); } catch { }
            return;
        }
        BackColor = Theme.Bg;
        Invalidate();
    }

    private void MarkDirty()
    {
        _onSave?.Invoke();
    }

    public void ClearSearch()
    {
        // no search box on settings
    }

    public void FocusSearch() { }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _scale = Math.Max(1f, DeviceDpi / 96f);
        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        try
        {
            var g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            _scale = Math.Max(1f, DeviceDpi / 96f);
            var s = _scale;

            var leftMargin = 48f * s;
            var rightMargin = 48f * s;
            var topMargin = 40f * s;
            var contentWidth = Math.Min(760f * s, ClientSize.Width - leftMargin - rightMargin);
            var x = leftMargin;
            var y = topMargin;

            // Title
            using (var titleFont = new Font("Segoe UI", 24f * s, FontStyle.Bold, GraphicsUnit.Point))
            using (var brush = new SolidBrush(Theme.Text))
            {
                g.DrawString("Cài đặt", titleFont, brush, x, y);
            }
            y += 36f * s;

            // Subtitle
            using (var subFont = new Font("Segoe UI", 10.5f * s, FontStyle.Regular, GraphicsUnit.Point))
            using (var brush = new SolidBrush(Theme.Muted))
            {
                g.DrawString("Quản lý giao diện, riêng tư, hiệu năng, tìm kiếm...", subFont, brush, x, y);
            }
            y += 28f * s;

            // Separator
            using (var pen = new Pen(Theme.Border))
            {
                g.DrawLine(pen, x, y, x + contentWidth, y);
            }
            y += 20f * s;

            // Sections
            _hoverSection = -1;
            _hoverItem = -1;
            _hoverLink = -1;

            var mousePos = PointToClient(Cursor.Position);

            foreach (var section in _sections)
            {
                var sectionStartY = y;
                var sectionRect = new RectangleF(x, y, contentWidth, 0);
                var itemCount = section.Items.Count;

                // Draw section header
                using (var headerFont = new Font("Segoe UI", 11f * s, FontStyle.Bold, GraphicsUnit.Point))
                using (var brush = new SolidBrush(Theme.Accent))
                {
                    g.DrawString(section.Title, headerFont, brush, x, y);
                }
                y += 22f * s;

                for (int i = 0; i < itemCount; i++)
                {
                    var item = section.Items[i];
                    var itemRect = new RectangleF(x, y, contentWidth, 0);

                    // Hover
                    bool hover = itemRect.Contains(mousePos);
                    if (hover && item.Action != null) { _hoverSection = _sections.IndexOf(section); _hoverItem = i; }

                    if (item.IsLabel)
                    {
                        // Just a label (About section)
                        using (var font = new Font("Segoe UI", 10f * s, FontStyle.Regular, GraphicsUnit.Point))
                        using (var brush = new SolidBrush(Theme.Text))
                        {
                            g.DrawString(item.Title, font, brush, x + 4f * s, y + 2f * s);
                        }
                        if (!string.IsNullOrEmpty(item.Description))
                        {
                            using (var font = new Font("Segoe UI", 8.5f * s, FontStyle.Regular, GraphicsUnit.Point))
                            using (var brush = new SolidBrush(Theme.Muted))
                            {
                                g.DrawString(item.Description, font, brush, x + 4f * s, y + 22f * s);
                            }
                            y += 40f * s;
                        }
                        else
                        {
                            y += 22f * s;
                        }
                        continue;
                    }

                    // Item background on hover
                    var itemHeight = 56f * s;
                    if (!string.IsNullOrEmpty(item.Description)) itemHeight += 18f * s;

                    if (hover)
                    {
                        using (var path = Theme.RoundedRect(itemRect with { Height = itemHeight }, 8f * s))
                        using (var brush = new SolidBrush(Theme.ToolbarHover))
                            g.FillPath(brush, path);
                    }

                    // Title
                    using (var font = new Font("Segoe UI", 10f * s, FontStyle.Regular, GraphicsUnit.Point))
                    using (var brush = new SolidBrush(Theme.Text))
                    {
                        g.DrawString(item.Title, font, brush, x + 12f * s, y + 4f * s);
                    }

                    // Description
                    if (!string.IsNullOrEmpty(item.Description))
                    {
                        using (var font = new Font("Segoe UI", 8.5f * s, FontStyle.Regular, GraphicsUnit.Point))
                        using (var brush = new SolidBrush(Theme.Muted))
                        {
                            g.DrawString(item.Description, font, brush, x + 12f * s, y + 26f * s);
                        }
                    }

                    // Control / Value
                    var controlX = x + contentWidth - 300f * s;
                    var controlW = 280f * s;

                    if (item.Type == SettingsItemType.Bool)
                    {
                        var val = item.GetValue?.Invoke();
                        DrawToggle(g, controlX + controlW - 56f * s, y + (itemHeight - 24f * s) / 2f,
                            56f * s, 24f * s, val is bool b ? b : false);
                    }
                    else if (item.Type == SettingsItemType.Enum)
                    {
                        DrawDropdownLabel(g, controlX, y + (itemHeight - 32f * s) / 2f, controlW, 32f * s,
                            item.GetDisplayValue?.Invoke() ?? "");
                    }
                    else if (item.Type == SettingsItemType.Button)
                    {
                        DrawButtonLabel(g, controlX + controlW - 140f * s, y + (itemHeight - 30f * s) / 2f,
                            130f * s, 30f * s, item.Title);
                        _hoverLink = _sections.IndexOf(section) * 100 + i; // unique id for hit-test
                    }

                    y += itemHeight;
                }

                y += 16f * s;
            }

            // Footer
            using (var font = new Font("Segoe UI", 8f * s, FontStyle.Regular, GraphicsUnit.Point))
            using (var brush = new SolidBrush(Theme.Muted))
            {
                var footer = "Thay đổi lưu tự động · Khởi động lại app để áp dụng một số cài đặt";
                g.DrawString(footer, font, brush, x, ClientSize.Height - 30f * s);
            }
        }
        catch (Exception ex)
        {
            // Silent fallback: draw error message
            try
            {
                var g = e.Graphics;
                g.Clear(Theme.Bg);
                using var font = new Font("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Point);
                using var brush = new SolidBrush(Color.Red);
                g.DrawString("Lỗi hiển thị cài đặt: " + ex.Message, font, brush, 40f, 40f);
            }
            catch { /* ignore */ }
        }
    }

    private void DrawToggle(Graphics g, float x, float y, float w, float h, bool on)
    {
        using var path = Theme.RoundedRect(new RectangleF(x, y, w, h), h / 2f);
        using var brush = new SolidBrush(on ? Theme.Accent : Theme.Border);
        g.FillPath(brush, path);

        var knobSize = h - 4f;
        var knobX = x + (on ? w - knobSize - 2f : 2f);
        using var knobPath = Theme.RoundedRect(new RectangleF(knobX, y + 2f, knobSize, knobSize), knobSize / 2f);
        using var knobBrush = new SolidBrush(Color.White);
        g.FillPath(knobBrush, knobPath);
        g.DrawPath(new Pen(Theme.Border), knobPath);
    }

    private void DrawDropdownLabel(Graphics g, float x, float y, float w, float h, string text)
    {
        using var path = Theme.RoundedRect(new RectangleF(x, y, w, h), 6f);
        using var brush = new SolidBrush(Theme.Input);
        g.FillPath(brush, path);
        using var pen = new Pen(Theme.Border);
        g.DrawPath(pen, path);

        // Chevron
        var cx = x + w - 24f;
        var cy = y + h / 2f;
        using var chev = new Pen(Theme.Muted, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLines(chev, new[] {
            new PointF(cx - 5f, cy - 3f),
            new PointF(cx, cy + 3f),
            new PointF(cx + 5f, cy - 3f)
        });

        using var font = new Font("Segoe UI", 9f * _scale, FontStyle.Regular, GraphicsUnit.Point);
        using var brush2 = new SolidBrush(Theme.Text);
        var textRect = new RectangleF(x + 12f, y, w - 40f, h);
        TextRenderer.DrawText(g, text, font, Rectangle.Round(textRect), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private void DrawButtonLabel(Graphics g, float x, float y, float w, float h, string text)
    {
        using var path = Theme.RoundedRect(new RectangleF(x, y, w, h), 6f);
        using var brush = new SolidBrush(Theme.AccentDim);
        g.FillPath(brush, path);
        using var pen = new Pen(Theme.Accent);
        g.DrawPath(pen, path);

        using var font = new Font("Segoe UI", 9f * _scale, FontStyle.Regular, GraphicsUnit.Point);
        using var brush2 = new SolidBrush(Theme.Accent);
        var textRect = new RectangleF(x, y, w, h);
        TextRenderer.DrawText(g, text, font, Rectangle.Round(textRect), Theme.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Invalidate(); // for hover
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        var s = _scale;
        var leftMargin = 48f * s;
        var rightMargin = 48f * s;
        var topMargin = 40f * s;
        var contentWidth = Math.Min(760f * s, ClientSize.Width - leftMargin - rightMargin);
        var x = leftMargin;
        var y = topMargin + 36f * s + 28f * s + 20f * s; // title + subtitle + separator + gap

        foreach (var section in _sections)
        {
            y += 22f * s; // header
            for (int i = 0; i < section.Items.Count; i++)
            {
                var item = section.Items[i];
                if (item.IsLabel) { y += 40f * s; continue; }

                var itemHeight = 56f * s;
                if (!string.IsNullOrEmpty(item.Description)) itemHeight += 18f * s;

                var itemRect = new RectangleF(x, y, contentWidth, itemHeight);

                if (itemRect.Contains(e.Location))
                {
                    if (item.Type == SettingsItemType.Bool)
                    {
                        var curVal = item.GetValue?.Invoke();
                        var newVal = !(curVal is bool b ? b : false);
                        item.SetValue?.Invoke(newVal);
                        Invalidate();
                    }
                    else if (item.Type == SettingsItemType.Enum)
                    {
                        CycleEnumValue(item);
                        Invalidate();
                    }
                    else if (item.Type == SettingsItemType.Button)
                    {
                        item.Action?.Invoke();
                    }
                    return;
                }
                y += itemHeight;
            }
            y += 16f * s;
        }

        base.OnMouseDown(e);
    }

    private void CycleEnumValue(SettingsItem item)
    {
        if (item.EnumValues == null) return;
        var current = item.GetDisplayValue?.Invoke() ?? "";
        var idx = item.EnumValues.FindIndex(v => v.Value.Equals(current, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) idx = 0;
        var next = (idx + 1) % item.EnumValues.Count;
        item.SetValue?.Invoke(item.EnumValues[next].Value);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ThemeManager.Changed -= OnThemeChanged;
        }
        base.Dispose(disposing);
    }

    private enum SettingsItemType { Bool, Enum, Button, Label }

    private class SettingsItem
    {
        public string Title { get; }
        public string? Key { get; }
        public string Description { get; }
        public SettingsItemType Type { get; }
        public Func<object?>? GetValue { get; }
        public Action<object?>? SetValue { get; }
        public Action? Action { get; }
        public Func<string>? GetDisplayValue { get; }
        public List<(string Label, string Value)>? EnumValues { get; }
        public bool IsLabel => Type == SettingsItemType.Label;

        // Enum (dropdown)
        public SettingsItem(string title, string? key, List<(string Label, string Value)>? enumValues,
            string currentValue, Action<string> setter, string description)
        {
            Title = title; Key = key; Description = description;
            Type = SettingsItemType.Enum;
            EnumValues = enumValues;
            GetDisplayValue = () => currentValue;
            SetValue = v => setter((string)v!);
        }

        // Bool (toggle)
        public SettingsItem(string title, string key, bool currentValue, Action<bool> setter, string description)
        {
            Title = title; Key = key; Description = description;
            Type = SettingsItemType.Bool;
            GetValue = () => currentValue;
            SetValue = v => setter((bool)v!);
        }

        // Button (action)
        public SettingsItem(string title, string? key, Action action, string description)
        {
            Title = title; Key = key; Description = description;
            Type = SettingsItemType.Button;
            Action = action;
        }

        // Label (read-only, for About section)
        public SettingsItem(string title, string? key, string? description, string? subLabel = null)
        {
            Title = title; Key = key; Description = description ?? subLabel ?? "";
            Type = SettingsItemType.Label;
        }
    }

    private class SettingsSection
    {
        public string Title { get; }
        public List<SettingsItem> Items { get; } = new();

        public SettingsSection(string title, IEnumerable<SettingsItem> items)
        {
            Title = title;
            Items.AddRange(items);
        }
    }
}
