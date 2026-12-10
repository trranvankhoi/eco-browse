using System.Drawing;
using System.Windows.Forms;
using EcoBrowse.Core.Settings;

namespace EcoBrowse.UI;

/// <summary>
/// Trang cài đặt tập trung eco://settings - Dashboard kiểu Windows 11 Settings.
/// Sidebar bên trái, nội dung thiết lập bên phải.
/// </summary>
internal sealed class SettingsPage : UserControl
{
    private readonly AppSettings _settings;
    private readonly Action _saveSettings;

    // --- Sidebar ---
    private readonly FlowLayoutPanel _sidebar;
    private readonly Panel _titlePanel;
    private readonly Label _titleLabel;
    private readonly Panel _content;

    // --- Constructors ---
    public SettingsPage(AppSettings settings, Action saveSettings)
    {
        _settings = settings;
        _saveSettings = saveSettings;

        Dock = DockStyle.Fill;
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        Font = Theme.Ui;

        // --- Sidebar ---
        _sidebar = new FlowLayoutPanel
        {
            Width = 200,
            Height = ClientSize.Height - 80,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.Chrome,
            Padding = new Padding(4),
        };

        // --- Title bar ---
        _titlePanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = Theme.Chrome,
        };
        _titleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Font = Theme.UiBold,
            ForeColor = Theme.Text,
            Text = "Cài đặt",
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
        };
        _titlePanel.Controls.Add(_titleLabel);

        // --- Content area ---
        _content = new Panel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(500, 0),
            BackColor = Theme.Bg,
        };

        // Layout: TableLayoutPanel with sidebar (200px) + content (rest)
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Window,
            Padding = new Padding(0),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.Controls.Add(_titlePanel, 0, 0);
        root.SetColumnSpan(_titlePanel, 2);
        root.Controls.Add(_sidebar, 0, 1);
        root.Controls.Add(_content, 1, 1);

        Controls.Add(root);

        // Build sidebar menu
        BuildMenu();

        // Select first item (find the first Button in sidebar)
        if (_sidebar.Controls.Count > 0)
        {
            var firstBtn = _sidebar.Controls[0] as Button;
            if (firstBtn != null) SelectMenuItem(firstBtn);
        }
    }

    // --- Build sidebar menu ---
    private void BuildMenu()
    {
        // Giao diện
        var btnGiaoDien = new Button
        {
            Text = "Giao diện",
            Dock = DockStyle.Top,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderColor = Color.Empty, MouseOverBackColor = Theme.ToolbarHover },
        };
        btnGiaoDien.Click += (s, e) => { SelectMenuItem(btnGiaoDien); LoadGiaoDienSection(); _titleLabel.Text = "Giao diện"; };
        _sidebar.Controls.Add(btnGiaoDien);

        // Bảo mật & riêng tư
        var btnBaoMat = new Button
        {
            Text = "Bảo mật & Riêng tư",
            Dock = DockStyle.Top,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderColor = Color.Empty, MouseOverBackColor = Theme.ToolbarHover },
        };
        btnBaoMat.Click += (s, e) => { SelectMenuItem(btnBaoMat); LoadBaoMatSection(); _titleLabel.Text = "Bảo mật & Riêng tư"; };
        _sidebar.Controls.Add(btnBaoMat);

        // Tab & bộ nhớ
        var btnTab = new Button
        {
            Text = "Tab & Bộ nhớ",
            Dock = DockStyle.Top,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderColor = Color.Empty, MouseOverBackColor = Theme.ToolbarHover },
        };
        btnTab.Click += (s, e) => { SelectMenuItem(btnTab); LoadTabSection(); _titleLabel.Text = "Tab & Bộ nhớ"; };
        _sidebar.Controls.Add(btnTab);

        // Adblock
        var btnAdblock = new Button
        {
            Text = "Adblock & Dữ liệu",
            Dock = DockStyle.Top,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderColor = Color.Empty, MouseOverBackColor = Theme.ToolbarHover },
        };
        btnAdblock.Click += (s, e) => { SelectMenuItem(btnAdblock); LoadAdblockSection(); _titleLabel.Text = "Adblock & Dữ liệu"; };
        _sidebar.Controls.Add(btnAdblock);

        // Extension
        var btnExtension = new Button
        {
            Text = "Extension",
            Dock = DockStyle.Top,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderColor = Color.Empty, MouseOverBackColor = Theme.ToolbarHover },
        };
        btnExtension.Click += (s, e) => { SelectMenuItem(btnExtension); LoadExtensionSection(); _titleLabel.Text = "Extension"; };
        _sidebar.Controls.Add(btnExtension);

        // Riêng tư & Dữ liệu
        var btnRiënTu = new Button
        {
            Text = "Riêng tư & Dữ liệu",
            Dock = DockStyle.Top,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderColor = Color.Empty, MouseOverBackColor = Theme.ToolbarHover },
        };
        btnRiënTu.Click += (s, e) => { SelectMenuItem(btnRiënTu); LoadRiënTuSection(); _titleLabel.Text = "Riêng tư & Dữ liệu"; };
        _sidebar.Controls.Add(btnRiënTu);

        // Cập nhật
        var btnCapNhat = new Button
        {
            Text = "Cập nhật",
            Dock = DockStyle.Top,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderColor = Color.Empty, MouseOverBackColor = Theme.ToolbarHover },
        };
        btnCapNhat.Click += (s, e) => { SelectMenuItem(btnCapNhat); LoadCapNhatSection(); _titleLabel.Text = "Cập nhật"; };
        _sidebar.Controls.Add(btnCapNhat);
    }

    private void SelectMenuButton(Button selectedBtn)
    {
        // Deselect previous
        for (int i = 0; i < _sidebar.Controls.Count; i++)
        {
            var ctrl = _sidebar.Controls[i] as Button;
            if (ctrl != null)
            {
                ctrl.FlatAppearance.BorderColor = Color.Empty;
                ctrl.FlatAppearance.MouseOverBackColor = Theme.ToolbarHover;
            }
        }

        // Select current
        selectedBtn.FlatAppearance.BorderColor = Theme.Accent;
        selectedBtn.FlatAppearance.MouseOverBackColor = Theme.AccentDim;
    }

    private void LoadContent(int sectionIndex)
    {
        // Clear existing content
        _content.Controls.Clear();

        switch (sectionIndex)
        {
            case 0: // Giao diện
                LoadGiaoDienSection();
                break;
            case 1: // Bảo mật & Riêng tư
                LoadBaoMatSection();
                break;
            case 2: // Tab & Bộ nhớ
                LoadTabSection();
                break;
            case 3: // Adblock & Dữ liệu
                LoadAdblockSection();
                break;
            case 4: // Extension
                LoadExtensionSection();
                break;
            case 5: // Riêng tư & Dữ liệu
                LoadRiënTuSection();
                break;
            case 6: // Cập nhật
                LoadCapNhatSection();
                break;
        }
    }

    // --- Select menu button ---
    private void SelectMenuItem(Button selectedBtn)
    {
        // Deselect previous
        for (int i = 0; i < _sidebar.Controls.Count; i++)
        {
            var ctrl = _sidebar.Controls[i] as Button;
            if (ctrl != null)
            {
                ctrl.FlatAppearance.BorderColor = Color.Empty;
                ctrl.FlatAppearance.MouseOverBackColor = Theme.ToolbarHover;
            }
        }

        // Select current
        selectedBtn.FlatAppearance.BorderColor = Theme.Accent;
        selectedBtn.FlatAppearance.MouseOverBackColor = Theme.AccentDim;
    }

    #region Section: Giao diện
    private void LoadGiaoDienSection()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        // Theme mode
        var themeLbl = new Label { Text = "Giao diện:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(themeLbl);
        var themeCbb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        foreach (var mode in new[] { "System", "Light", "Dark" })
            themeCbb.Items.Add(mode);
        themeCbb.SelectedItem = _settings.ThemeMode;
        themeCbb.SelectedIndexChanged += (s, e) =>
        {
            _settings.ThemeMode = themeCbb.SelectedItem?.ToString() ?? "System";
            _saveSettings();
            ThemeManager.Apply(_settings.ThemeMode);
        };
        flow.Controls.Add(themeCbb);
        // DPI (read-only info)
        var dpiLbl = new Label { Text = "DPI: tự động theo Windows", Font = Theme.UiSmall, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(dpiLbl);
        _content.Controls.Add(flow);
    }
    #endregion

    #region Section: Bảo mật & Riêng tư
    private void LoadBaoMatSection()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };

        // HTTPS-only
        var httpsChk = new CheckBox { Text = "Luôn dùng HTTPS cho host công khai", Checked = _settings.HttpsOnly, Dock = DockStyle.Fill, Font = Theme.Ui };
        httpsChk.CheckedChanged += (s, e) =>
        {
            _settings.HttpsOnly = httpsChk.Checked;
            _saveSettings();
            SetStatus(_settings.HttpsOnly ? "Đã bật: Công khai sẽ nâng cấp HTTPS" : "Đã tắt chế độ chỉ HTTPS");
        };
        flow.Controls.Add(new Label { Text = "Luôn dùng HTTPS cho host công khai:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(httpsChk);

        // Strict tracking
        var strictChk = new CheckBox { Text = "Chặn theo dõi nghiêm ngặt (Strict)", Checked = _settings.StrictTrackingPrevention, Dock = DockStyle.Fill, Font = Theme.Ui };
        strictChk.CheckedChanged += (s, e) =>
        {
            _settings.StrictTrackingPrevention = strictChk.Checked;
            _saveSettings();
            SetStatus(strictChk.Checked ? "Đã bật chặn theo dõi nghiêm ngặt" : "Đã chuyển chặn theo dõi về mức cân bằng");
        };
        flow.Controls.Add(new Label { Text = "Chống theo dõi:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(strictChk);

        // Warn dangerous downloads
        var warnChk = new CheckBox { Text = "Cảnh báo tải file nguy hiểm (.exe/.bat/...)", Checked = _settings.WarnDangerousDownloads, Dock = DockStyle.Fill, Font = Theme.Ui };
        warnChk.CheckedChanged += (s, e) =>
        {
            _settings.WarnDangerousDownloads = warnChk.Checked;
            _saveSettings();
        };
        flow.Controls.Add(new Label { Text = "Cảnh báo tải file nguy hiểm:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(warnChk);

        // Clear data on exit
        var clearChk = new CheckBox { Text = "Xoá dữ liệu duyệt web khi thoát (cache/cookies/history)", Checked = _settings.ClearDataOnExit, Dock = DockStyle.Fill, Font = Theme.Ui };
        clearChk.CheckedChanged += (s, e) =>
        {
            _settings.ClearDataOnExit = clearChk.Checked;
            _saveSettings();
        };
        flow.Controls.Add(new Label { Text = "Xoá dữ liệu duyệt web khi thoát:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(clearChk);

        // Permission reset
        var resetBtn = new Button { Text = "Xoá quyết định quyền theo site", Dock = DockStyle.Fill, Height = 30, Font = Theme.Ui };
        resetBtn.Click += (s, e) =>
        {
            _settings.SitePermissions.Clear();
            _saveSettings();
            SetStatus("Đã xoá các quyết định quyền theo site.");
        };
        flow.Controls.Add(resetBtn);

        _content.Controls.Add(flow);
    }
    #endregion

    #region Section: Tab & Bộ nhớ
    private void LoadTabSection()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };

        // MaxLiveViews
        var liveLbl = new Label { Text = "Tối đa WebView sống:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(liveLbl);
        var liveCbb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        for (int i = 1; i <= 8; i++) liveCbb.Items.Add(i);
        liveCbb.SelectedItem = _settings.MaxLiveViews;
        liveCbb.SelectedIndexChanged += (s, e) =>
        {
            _settings.MaxLiveViews = (int)liveCbb.SelectedItem;
            _saveSettings();
            SetStatus($"Số WebView sống: {_settings.MaxLiveViews}");
        };
        flow.Controls.Add(liveCbb);

        // Memory budget
        var memLbl = new Label { Text = "Ngân sách RAM (MB):", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(memLbl);
        var memCbb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        for (int i = 200; i <= 1600; i += 100) memCbb.Items.Add(i);
        memCbb.SelectedItem = _settings.MemoryBudgetMB;
        memCbb.SelectedIndexChanged += (s, e) =>
        {
            _settings.MemoryBudgetMB = (int)memCbb.SelectedItem;
            _saveSettings();
        };
        flow.Controls.Add(memCbb);

        // AutoShrink
        var autoShrinkChk = new CheckBox { Text = "Tự giảm view khi vượt ngân sách", Checked = _settings.AutoShrink, Dock = DockStyle.Fill, Font = Theme.Ui };
        autoShrinkChk.CheckedChanged += (s, e) =>
        {
            _settings.AutoShrink = autoShrinkChk.Checked;
            _saveSettings();
        };
        flow.Controls.Add(new Label { Text = "Tự động giảm view khi vượt ngân sách:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(autoShrinkChk);

        _content.Controls.Add(flow);
    }
    #endregion

    #region Section: Adblock & Dữ liệu
    private void LoadAdblockSection()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };

        // AdBlock enabled
        var adChk = new CheckBox { Text = "Bật chặn quảng cáo & tracker", Checked = _settings.AdBlockEnabled, Dock = DockStyle.Fill, Font = Theme.Ui };
        adChk.CheckedChanged += (s, e) =>
        {
            _settings.AdBlockEnabled = adChk.Checked;
            _saveSettings();
            SetStatus(adChk.Checked ? "Đã bật chặn quảng cáo" : "Đã tắt chặn quảng cáo");
        };
        flow.Controls.Add(new Label { Text = "Chặn quảng cáo & tracker:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(adChk);

        // Data Saver
        var dataChk = new CheckBox { Text = "Tiết kiệm dữ liệu (tắt ảnh)", Checked = _settings.DataSaver, Dock = DockStyle.Fill, Font = Theme.Ui };
        dataChk.CheckedChanged += (s, e) =>
        {
            _settings.DataSaver = dataChk.Checked;
            _saveSettings();
            SetStatus(dataChk.Checked ? "Đã bật tiết kiệm dữ liệu - cần khởi động lại" : "Đã tắt tiết kiệm dữ liệu - cần khởi động lại");
        };
        flow.Controls.Add(new Label { Text = "Tắt ảnh (áp dụng lần khởi động sau):", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(dataChk);

        // Aggressive memory mode
        var aggChk = new CheckBox { Text = "Gộp renderer mạnh hơn (giảm site isolation)", Checked = _settings.AggressiveMemoryMode, Dock = DockStyle.Fill, Font = Theme.Ui };
        aggChk.CheckedChanged += (s, e) =>
        {
            _settings.AggressiveMemoryMode = aggChk.Checked;
            _saveSettings();
        };
        flow.Controls.Add(new Label { Text = "Gộp renderer (giảm site isolation):", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(aggChk);

        _content.Controls.Add(flow);
    }
    #endregion

    #region Section: Extension
    private void LoadExtensionSection()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };

        var infoLbl = new Label { Text = "Extension đang: " + (_settings.ExtensionsEnabled ? "Bật" : "Tắt"), Font = Theme.Ui, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(infoLbl);

        var toggleBtn = new Button { Text = _settings.ExtensionsEnabled ? "Tắt Extension" : "Bật Extension", Dock = DockStyle.Fill, Height = 30, Font = Theme.Ui };
        toggleBtn.Click += (s, e) =>
        {
            _settings.ExtensionsEnabled = !_settings.ExtensionsEnabled;
            _saveSettings();
            infoLbl.Text = $"Extension đang: {(_settings.ExtensionsEnabled ? "Bật" : "Tắt")}";
            toggleBtn.Text = _settings.ExtensionsEnabled ? "Tắt Extension" : "Bật Extension";
            SetStatus(_settings.ExtensionsEnabled ? "Đã bật extension - cần khởi động lại" : "Đã tắt extension - cần khởi động lại");
        };
        flow.Controls.Add(toggleBtn);

        var noteLbl = new Label { Text = "Lưu: Cài extension lại sau khi bật.", Font = Theme.UiSmall, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(noteLbl);

        _content.Controls.Add(flow);
    }
    #endregion

    #region Section: Riêng tư & Dữ liệu
    private void LoadRiënTuSection()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };

        var clearChk = new CheckBox { Text = "Xoá cookie, cache, lịch sử, storage khi thoát", Checked = _settings.ClearDataOnExit, Dock = DockStyle.Fill, Font = Theme.Ui };
        clearChk.CheckedChanged += (s, e) =>
        {
            _settings.ClearDataOnExit = clearChk.Checked;
            _saveSettings();
        };
        flow.Controls.Add(new Label { Text = "Xoá dữ liệu duyệt web khi thoát:", Font = Theme.Ui, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(8, 4, 0, 4) });
        flow.Controls.Add(clearChk);

        var resetBtn = new Button { Text = "Xoá tất cả dữ liệu duyệt web ngay", Dock = DockStyle.Fill, Height = 30, Font = Theme.Ui, ForeColor = Theme.Danger };
        resetBtn.Click += (s, e) =>
        {
            if (MessageBox.Show("Xoá cookie, cache, lịch sử, IndexedDB, LocalStorage, Service Workers?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                // Trigger wipe via MainForm if needed
                SetStatus("Đang xoá dữ liệu...");
            }
        };
        flow.Controls.Add(resetBtn);

        _content.Controls.Add(flow);
    }
    #endregion

    #region Section: Cập nhật
    private void LoadCapNhatSection()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };

        var infoLbl = new Label { Text = "Kiểm tra cập nhật:", Font = Theme.Ui, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(infoLbl);

        var autoChk = new CheckBox { Text = "Tự kiểm tra cập nhật khi khởi động", Checked = false, Dock = DockStyle.Fill, Font = Theme.Ui };
        autoChk.CheckedChanged += (s, e) =>
        {
            // TODO: lưu setting AutoUpdateEnabled vào AppSettings
            SetStatus(autoChk.Checked ? "Đã bật tự kiểm tra cập nhật" : "Đã tắt tự kiểm tra cập nhật");
        };
        flow.Controls.Add(autoChk);

        var manualBtn = new Button { Text = "Kiểm tra cập nhật ngay", Dock = DockStyle.Fill, Height = 30, Font = Theme.Ui };
        manualBtn.Click += (s, e) =>
        {
            // TODO: gọi hàm CheckForUpdatesAsync
            SetStatus("Đang kiểm tra cập nhật...");
        };
        flow.Controls.Add(manualBtn);

        var notesLbl = new Label { Text = "Manifest JSON được host tại UpdateCheckUrl trong ecobrowse.json", Font = Theme.UiSmall, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(8, 4, 0, 4) };
        flow.Controls.Add(notesLbl);

        _content.Controls.Add(flow);
    }
    #endregion

    // --- Helper ---
    private void SetStatus(string text)
    {
        // TODO: có thể cần signal lên MainForm để hiển thị status bar
        // For now just a no-op; or we could add a status label to SettingsPage
    }
}