using System.Drawing;
using System.Text.RegularExpressions;
using EcoBrowse.Core;

namespace EcoBrowse.UI;

internal sealed class ExtensionManagerForm : Form
{
    private static readonly Regex IdInText = new("(?<id>[a-p]{32})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly ExtensionManager _manager;
    private readonly Action<string>? _openPopup;
    private readonly ListView _list;
    private readonly Label _status;
    private readonly Button _installFolder;
    private readonly Button _installStore;
    private readonly Button _toggle;
    private readonly Button _remove;
    private readonly Button _popup;
    private List<InstalledExtensionInfo> _items = new();
    private bool _busy;

    public ExtensionManagerForm(ExtensionManager manager, Action<string>? openPopup)
    {
        _manager = manager;
        _openPopup = openPopup;

        Text = "Extension — EcoBrowse";
        Size = new Size(880, 460);
        MinimumSize = new Size(640, 320);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Chrome;
        ForeColor = Theme.Text;
        Font = Theme.Ui;

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            MultiSelect = false,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            HideSelection = false
        };
        _list.Columns.Add("Tên", 240);
        _list.Columns.Add("ID", 200);
        _list.Columns.Add("Bật", 50);
        _list.Columns.Add("Quyền (manifest)", 220);
        _list.Columns.Add("Thư mục", 300);
        _list.DoubleClick += (_, _) => OpenPopup();

        _status = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            Padding = new Padding(10, 4, 10, 4),
            ForeColor = Theme.Muted,
            Text = "Extension chạy với quyền của trang — chỉ cài thứ bạn tin tưởng.",
            AutoEllipsis = true
        };

        _installFolder = MakeButton("Cài từ thư mục…", 150);
        _installStore = MakeButton("Cài từ Chrome Web Store…", 190);
        _toggle = MakeButton("Bật/Tắt", 90);
        _remove = MakeButton("Gỡ", 70);
        _popup = MakeButton("Mở popup", 100);
        var close = MakeButton("Đóng", 80);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(8, 8, 8, 8),
            BackColor = Theme.Chrome
        };
        buttons.Controls.AddRange(new Control[] { _installFolder, _installStore, _toggle, _remove, _popup, close });

        Controls.Add(_list);
        Controls.Add(buttons);
        Controls.Add(_status);

        _installFolder.Click += async (_, _) => await InstallFromFolderAsync();
        _installStore.Click += async (_, _) => await InstallFromStoreAsync();
        _toggle.Click += async (_, _) => await ToggleSelectedAsync();
        _remove.Click += async (_, _) => await RemoveSelectedAsync();
        _popup.Click += (_, _) => OpenPopup();
        close.Click += (_, _) => Close();

        Load += async (_, _) => await ReloadAsync();
    }

    private static Button MakeButton(string text, int width)
    {
        var button = new Button { Text = text, Width = width, Height = 30 };
        Theme.StyleButton(button);
        return button;
    }

    private async Task ReloadAsync()
    {
        if (!_manager.Ready)
        {
            _items = new List<InstalledExtensionInfo>();
            RefreshList();
            _status.Text = "Extension đang tắt. Đặt \"ExtensionsEnabled\": true trong ecobrowse.json rồi khởi động lại.";
            _installFolder.Enabled = _installStore.Enabled = false;
            return;
        }

        SetBusy(true);
        try
        {
            _items = (await _manager.LoadAsync()).ToList();
            _status.Text = _items.Count == 0
                ? "Chưa có extension nào. Cài từ thư mục đã giải nén hoặc từ Chrome Web Store."
                : $"{_items.Count} extension đã cài. Tối đa nên bật 3 để giữ RAM thấp.";
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
        finally
        {
            SetBusy(false);
            RefreshList();
        }
    }

    private static string ReadPermissionSummary(string folderPath)
    {
        try
        {
            var manifest = Path.Combine(folderPath ?? "", "manifest.json");
            if (!File.Exists(manifest)) return "(không đọc được)";
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifest));
            if (!doc.RootElement.TryGetProperty("permissions", out var perms) || perms.ValueKind != System.Text.Json.JsonValueKind.Array)
                return "(không khai báo)";
            var list = new List<string>();
            foreach (var p in perms.EnumerateArray())
            {
                if (p.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var v = p.GetString();
                    if (!string.IsNullOrWhiteSpace(v)) list.Add(v);
                }
                if (list.Count >= 4) break;
            }
            if (list.Count == 0) return "(không khai báo)";
            var more = perms.GetArrayLength() > list.Count ? ", …" : "";
            return string.Join(", ", list) + more;
        }
        catch { return "(không đọc được)"; }
    }

    private void RefreshList()
    {
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            foreach (var item in _items)
            {
                var row = new ListViewItem(item.Name) { Tag = item };
                row.SubItems.Add(item.Id);
                row.SubItems.Add(item.Enabled ? "Có" : "Không");
                row.SubItems.Add(ReadPermissionSummary(item.FolderPath));
                row.SubItems.Add(item.FolderPath);
                if (!item.Enabled) row.ForeColor = Theme.Muted;
                _list.Items.Add(row);
            }
        }
        finally
        {
            _list.EndUpdate();
        }
    }

    private InstalledExtensionInfo? Selected =>
        _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as InstalledExtensionInfo : null;

    private async Task InstallFromFolderAsync()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Chọn thư mục extension (phải chứa manifest.json)",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        await RunBusyAsync(async () =>
        {
            var installed = await _manager.InstallFromFolderAsync(dialog.SelectedPath);
            _status.Text = $"Đã cài: {installed.Name}";
            await ReloadCoreAsync();
        });
    }

    private async Task InstallFromStoreAsync()
    {
        var input = Prompt.ShowText(
            this,
            "Cài extension từ Chrome Web Store",
            "Dán ID (32 ký tự) hoặc URL của extension:",
            "https://chromewebstore.google.com/detail/.../");

        if (string.IsNullOrWhiteSpace(input)) return;

        var match = IdInText.Match(input);
        if (!match.Success)
        {
            MessageBox.Show(this, "Không tìm thấy Extension ID hợp lệ trong nội dung đã dán.", "EcoBrowse",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var id = match.Groups["id"].Value;

        await RunBusyAsync(async () =>
        {
            var progress = new Progress<string>(text => _status.Text = text);
            var installed = await _manager.InstallFromStoreAsync(id, progress);
            _status.Text = $"Đã cài: {installed.Name}. Tải lại trang để extension bắt đầu chạy.";
            await ReloadCoreAsync();
        });
    }

    private async Task ToggleSelectedAsync()
    {
        var selected = Selected;
        if (selected is null) return;

        await RunBusyAsync(async () =>
        {
            await _manager.SetEnabledAsync(selected.Id, !selected.Enabled);
            await ReloadCoreAsync();
        });
    }

    private async Task RemoveSelectedAsync()
    {
        var selected = Selected;
        if (selected is null) return;

        if (MessageBox.Show(this, $"Gỡ extension \"{selected.Name}\"?", "EcoBrowse",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        await RunBusyAsync(async () =>
        {
            await _manager.RemoveAsync(selected.Id);
            await ReloadCoreAsync();
        });
    }

    private void OpenPopup()
    {
        var selected = Selected;
        if (selected is null) return;
        _openPopup?.Invoke(selected.Id);
    }

    private async Task ReloadCoreAsync()
    {
        try
        {
            _items = (await _manager.LoadAsync()).ToList();
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }

        RefreshList();
    }

    private async Task RunBusyAsync(Func<Task> work)
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            await work();
        }
        catch (Exception ex)
        {
            Log.Error("Extension operation failed", ex);
            _status.Text = ex.Message;
            MessageBox.Show(this, ex.Message, "EcoBrowse", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _installFolder.Enabled = _installStore.Enabled = !busy && _manager.Ready;
        _toggle.Enabled = _remove.Enabled = _popup.Enabled = !busy;
        UseWaitCursor = busy;
    }
}
