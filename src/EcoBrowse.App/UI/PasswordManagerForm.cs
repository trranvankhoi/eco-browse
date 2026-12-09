using System.Drawing;
using EcoBrowse.Core.Passwords;

namespace EcoBrowse.UI;

/// <summary>
/// Simple password manager UI (eco://passwords equivalent).
/// </summary>
internal sealed class PasswordManagerForm : Form
{
    private readonly PasswordStore _store;
    private readonly ListView _list;
    private readonly TextBox _searchBox;
    private readonly Button _btnImport, _btnExport, _btnAdd, _btnEdit, _btnDelete, _btnCopyUser, _btnCopyPass, _btnClose;

    public PasswordManagerForm(PasswordStore store)
    {
        _store = store;

        Text = "Quản lý mật khẩu — EcoBrowse";
        Size = new Size(900, 500);
        MinimumSize = new Size(700, 400);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        Font = Theme.Ui;

        // Search bar
        var searchPanel = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(12, 8, 12, 8), BackColor = Theme.Toolbar };
        var searchLabel = new Label { Text = "Tìm kiếm:", AutoSize = true, ForeColor = Theme.Text, Location = new Point(12, 14) };
        _searchBox = new TextBox { Left = 100, Top = 10, Width = 300, Font = Theme.Ui };
        _searchBox.TextChanged += (_, _) => RefreshList();
        var searchClear = new Button { Text = "X", Left = 410, Top = 9, Width = 28, Height = 26 };
        searchClear.Click += (_, _) => { _searchBox.Clear(); _searchBox.Focus(); };
        searchPanel.Controls.AddRange(new Control[] { searchLabel, _searchBox, searchClear });

        // List view
        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            MultiSelect = false,
            HideSelection = false,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            Font = Theme.Ui
        };
        _list.Columns.Add("Tên", 200);
        _list.Columns.Add("URL", 300);
        _list.Columns.Add("Tên đăng nhập", 180);
        _list.Columns.Add("Cập nhật", 120);
        _list.DoubleClick += (_, _) => CopyPassword();
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) CopyPassword();
            else if (e.KeyCode == Keys.Delete) DeleteSelected();
        };

        // Buttons
        _btnImport = MakeButton("Nhập CSV…", 110);
        _btnExport = MakeButton("Xuất CSV…", 110);
        _btnAdd = MakeButton("Thêm", 90);
        _btnEdit = MakeButton("Sửa", 90);
        _btnDelete = MakeButton("Xoá", 90);
        _btnCopyUser = MakeButton("Copy User", 110);
        _btnCopyPass = MakeButton("Copy Pass", 110);
        _btnClose = MakeButton("Đóng", 90);

        _btnImport.Click += async (_, _) => await ImportCsvAsync();
        _btnExport.Click += (_, _) => ExportCsv();
        _btnAdd.Click += (_, _) => AddEditEntry(null);
        _btnEdit.Click += (_, _) => EditSelected();
        _btnDelete.Click += (_, _) => DeleteSelected();
        _btnCopyUser.Click += (_, _) => CopyUsername();
        _btnCopyPass.Click += (_, _) => CopyPassword();
        _btnClose.Click += (_, _) => Close();

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12, 8, 12, 8),
            BackColor = Theme.Chrome,
            WrapContents = false
        };
        buttonPanel.Controls.AddRange(new Control[] 
        { 
            _btnClose, _btnCopyPass, _btnCopyUser, _btnDelete, _btnEdit, _btnAdd, _btnExport, _btnImport 
        });

        Controls.Add(_list);
        Controls.Add(buttonPanel);
        Controls.Add(searchPanel);

        RefreshList();
    }

    private Button MakeButton(string text, int width)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = 30,
            Font = Theme.Ui,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = Theme.Border;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.MouseOverBackColor = Theme.ToolbarHover;
        return btn;
    }

    private void RefreshList()
    {
        var query = _searchBox.Text?.Trim() ?? "";
        var entries = string.IsNullOrEmpty(query) ? _store.Entries : _store.Search(query);

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var e in entries.OrderBy(x => x.Url))
        {
            var item = new ListViewItem(e.Name) { Tag = e };
            item.SubItems.Add(e.Url);
            item.SubItems.Add(e.Username);
            item.SubItems.Add(e.UpdatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
            _list.Items.Add(item);
        }
        _list.EndUpdate();

        UpdateButtonStates();
    }

    private void UpdateButtonStates()
    {
        var hasSelection = _list.SelectedItems.Count > 0;
        _btnEdit.Enabled = hasSelection;
        _btnDelete.Enabled = hasSelection;
        _btnCopyUser.Enabled = hasSelection;
        _btnCopyPass.Enabled = hasSelection;
    }

    private PasswordEntry? GetSelectedEntry()
    {
        return _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as PasswordEntry : null;
    }

    private async Task ImportCsvAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Chọn file CSV mật khẩu (Chromium format)",
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var existing = _store.Entries;
            var result = CsvPasswordImporter.Import(dlg.FileName, existing);

            if (result.Imported > 0)
            {
                _store.UpsertRange(result.Entries);
                _store.Save();
            }

            RefreshList();

            var msg = $"Đã nhập: {result.Imported}\n" +
                      $"Bỏ qua (trống): {result.SkippedEmpty}\n" +
                      $"Bỏ qua (trùng): {result.SkippedDuplicate}\n" +
                      $"Lỗi: {result.Errors}";
            if (result.ErrorMessages.Count > 0)
                msg += "\n\nChi tiết lỗi:\n" + string.Join("\n", result.ErrorMessages.Take(5));

            MessageBox.Show(this, msg, "Kết quả nhập CSV", MessageBoxButtons.OK, 
                result.Errors > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Lỗi nhập CSV: " + ex.Message, "Lỗi", 
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExportCsv()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "Xuất mật khẩu ra CSV",
            Filter = "CSV files (*.csv)|*.csv",
            FileName = $"EcoBrowse_Passwords_{DateTime.Now:yyyyMMdd}.csv"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            CsvPasswordImporter.Export(dlg.FileName, _store.Entries);
            MessageBox.Show(this, $"Đã xuất {_store.Count} mật khẩu ra:\n{dlg.FileName}", 
                "Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Lỗi xuất CSV: " + ex.Message, "Lỗi", 
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AddEditEntry(PasswordEntry? existing)
    {
        using var dlg = new PasswordEntryDialog(existing);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _store.Upsert(dlg.Entry);
            _store.Save();
            RefreshList();
        }
    }

    private void EditSelected()
    {
        var entry = GetSelectedEntry();
        if (entry != null) AddEditEntry(entry);
    }

    private void DeleteSelected()
    {
        var entry = GetSelectedEntry();
        if (entry == null) return;

        var result = MessageBox.Show(this,
            $"Xoá mật khẩu cho:\n{entry.Url}\nUser: {entry.Username}\n\nTiếp tục?",
            "Xác nhận xoá", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);

        if (result == DialogResult.Yes)
        {
            _store.Remove(entry.Key);
            _store.Save();
            RefreshList();
        }
    }

    private void CopyUsername()
    {
        var entry = GetSelectedEntry();
        if (entry != null)
        {
            try { Clipboard.SetText(entry.Username); SetStatus("Đã copy username"); } catch { }
        }
    }

    private void CopyPassword()
    {
        var entry = GetSelectedEntry();
        if (entry != null)
        {
            try { Clipboard.SetText(entry.Password); SetStatus("Đã copy password"); } catch { }
        }
    }

    private void SetStatus(string msg)
    {
        // Could show in a status label if needed
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }
}

/// <summary>
/// Dialog for adding/editing a password entry.
/// </summary>
internal sealed class PasswordEntryDialog : Form
{
    public PasswordEntry Entry { get; private set; }

    private readonly TextBox _txtName, _txtUrl, _txtUser, _txtPass, _txtNote;
    private readonly CheckBox _chkShowPass;

    public PasswordEntryDialog(PasswordEntry? existing)
    {
        Entry = existing ?? new PasswordEntry();

        Text = existing == null ? "Thêm mật khẩu" : "Sửa mật khẩu";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(500, 320);
        BackColor = Theme.Bg;
        Font = Theme.Ui;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 6,
            AutoSize = true
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void AddRow(string label, Control control, int row)
        {
            panel.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Theme.Text, Anchor = AnchorStyles.Left }, 0, row);
            panel.Controls.Add(control, 1, row);
        }

        _txtName = new TextBox { Dock = DockStyle.Fill, Font = Theme.Ui, Text = Entry.Name };
        _txtUrl = new TextBox { Dock = DockStyle.Fill, Font = Theme.Ui, Text = Entry.Url };
        _txtUser = new TextBox { Dock = DockStyle.Fill, Font = Theme.Ui, Text = Entry.Username };
        
        var passPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        _txtPass = new TextBox { Width = 300, Font = Theme.Ui, Text = Entry.Password, UseSystemPasswordChar = true };
        _chkShowPass = new CheckBox { Text = "Hiện", AutoSize = true, Margin = new Padding(8, 4, 0, 0) };
        _chkShowPass.CheckedChanged += (_, _) => _txtPass.UseSystemPasswordChar = !_chkShowPass.Checked;
        passPanel.Controls.AddRange(new Control[] { _txtPass, _chkShowPass });

        _txtNote = new TextBox { Dock = DockStyle.Fill, Font = Theme.Ui, Text = Entry.Note };

        AddRow("Tên:", _txtName, 0);
        AddRow("URL:", _txtUrl, 1);
        AddRow("Username:", _txtUser, 2);
        AddRow("Password:", passPanel, 3);
        AddRow("Ghi chú:", _txtNote, 4);

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var btnOk = new Button { Text = "Lưu", Width = 90, Height = 32, DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "Huỷ", Width = 90, Height = 32, DialogResult = DialogResult.Cancel };
        void Style(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Theme.Input;
            b.ForeColor = Theme.Text;
            b.FlatAppearance.BorderColor = Theme.Border;
            b.FlatAppearance.MouseOverBackColor = Theme.ToolbarHover;
        }
        Style(btnOk);
        Style(btnCancel);
        btnPanel.Controls.AddRange(new Control[] { btnCancel, btnOk });
        panel.Controls.Add(btnPanel, 1, 5);

        Controls.Add(panel);

        btnOk.Click += (_, _) =>
        {
            Entry.Name = _txtName.Text.Trim();
            Entry.Url = _txtUrl.Text.Trim();
            Entry.Username = _txtUser.Text.Trim();
            Entry.Password = _txtPass.Text;
            Entry.Note = _txtNote.Text.Trim();
            Entry.UpdatedUtc = DateTime.UtcNow;
        };

        AcceptButton = btnOk;
        CancelButton = btnCancel;
    }
}
