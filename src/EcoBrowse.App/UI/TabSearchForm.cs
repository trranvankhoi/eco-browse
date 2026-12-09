using System.Drawing;
using EcoBrowse.Core.Tabs;

namespace EcoBrowse.UI;

/// <summary>
/// Tab search popup (Ctrl+Shift+A). Shows all open tabs, filterable by title/URL.
/// </summary>
internal sealed class TabSearchForm : Form
{
    private readonly TabManager _tabs;
    private readonly Action<Guid> _onSelect;
    private readonly TextBox _searchBox;
    private readonly ListView _list;
    private readonly Label _emptyLabel;

    public TabSearchForm(TabManager tabs, Action<Guid> onSelect)
    {
        _tabs = tabs;
        _onSelect = onSelect;

        Text = "Tìm tab — EcoBrowse";
        Size = new Size(700, 420);
        MinimumSize = new Size(500, 300);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        Font = Theme.Ui;

        // Search box
        var searchPanel = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(12, 8, 12, 8), BackColor = Theme.Toolbar };
        var searchIcon = new Label { Text = "🔍", AutoSize = true, Font = Theme.Ui, Location = new Point(14, 12) };
        _searchBox = new TextBox { Left = 44, Top = 8, Width = 260, Font = Theme.Ui, BackColor = Theme.Input, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
        _searchBox.TextChanged += (_, _) => RefreshList();
        var closeBtn = new Button { Text = "Đóng", Left = 560, Top = 8, Width = 70, Height = 28, DialogResult = DialogResult.Cancel };
        closeBtn.FlatStyle = FlatStyle.Flat;
        closeBtn.BackColor = Theme.Input;
        closeBtn.ForeColor = Theme.Text;
        closeBtn.FlatAppearance.BorderColor = Theme.Border;
        searchPanel.Controls.AddRange(new Control[] { searchIcon, _searchBox, closeBtn });

        // List
        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            Font = Theme.Ui
        };
        _list.Columns.Add("Tiêu đề", 300);
        _list.Columns.Add("URL", 360);
        _list.DoubleClick += (_, _) => SelectSelected();
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) SelectSelected();
            else if (e.KeyCode == Keys.Escape) Close();
        };
        _list.SelectedIndexChanged += (_, _) => { };

        // Empty label
        _emptyLabel = new Label { Text = "Không tìm thấy tab nào.", ForeColor = Theme.Muted, Font = Theme.UiSmall, AutoSize = true };
        _emptyLabel.Location = new Point(12, 60);
        _emptyLabel.Visible = false;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 8, 12, 8), BackColor = Theme.Chrome };
        var btnSwitch = new Button { Text = "Chuyển tab", Width = 100, Height = 30, DialogResult = DialogResult.OK };
        btnSwitch.FlatStyle = FlatStyle.Flat;
        btnSwitch.BackColor = Theme.Accent;
        btnSwitch.ForeColor = Color.White;
        btnSwitch.FlatAppearance.BorderSize = 0;
        btnSwitch.Click += (_, _) => SelectSelected();
        bottom.Controls.Add(btnSwitch);

        Controls.Add(_list);
        Controls.Add(_emptyLabel);
        Controls.Add(bottom);
        Controls.Add(searchPanel);

        AcceptButton = btnSwitch;
        CancelButton = closeBtn;

        RefreshList();
        _searchBox.Focus();
    }

    private void RefreshList()
    {
        _list.BeginUpdate();
        _list.Items.Clear();

        var q = _searchBox.Text?.Trim().ToLowerInvariant() ?? "";
        var tabs = _tabs.Tabs
            .Where(t => string.IsNullOrEmpty(q) ||
                        t.Title.ToLowerInvariant().Contains(q) ||
                        t.Url.ToLowerInvariant().Contains(q))
            .OrderByDescending(t => ReferenceEquals(t, _tabs.Active))
            .ThenBy(t => t.Title)
            .ToList();

        foreach (var tab in tabs)
        {
            var item = new ListViewItem(tab.Title) { Tag = tab.Id };
            item.SubItems.Add(tab.Url);
            if (ReferenceEquals(tab, _tabs.Active)) item.ForeColor = Theme.Accent;
            _list.Items.Add(item);
        }

        _list.EndUpdate();
        _emptyLabel.Visible = _list.Items.Count == 0;
    }

    private void SelectSelected()
    {
        if (_list.SelectedItems.Count > 0)
        {
            var id = (Guid)_list.SelectedItems[0].Tag!;
            _onSelect(id);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }
}
