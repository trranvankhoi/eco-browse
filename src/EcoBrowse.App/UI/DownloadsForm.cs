using System.Drawing;
using EcoBrowse.Core;

namespace EcoBrowse.UI;

internal sealed class DownloadsForm : Form
{
    private readonly DownloadTracker _tracker;
    private readonly ListView _list;
    private readonly System.Windows.Forms.Timer _refresh;

    public DownloadsForm(DownloadTracker tracker)
    {
        _tracker = tracker;

        Text = "Tải xuống — EcoBrowse";
        Size = new Size(760, 420);
        MinimumSize = new Size(560, 300);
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
        _list.Columns.Add("Tên", 300);
        _list.Columns.Add("Tiến trình", 220);
        _list.Columns.Add("Kích thước", 130);
        _list.Columns.Add("Trạng thái", 110);

        var open = new Button { Text = "Mở tệp", Width = 96, Height = 30 };
        var folder = new Button { Text = "Mở thư mục", Width = 120, Height = 30 };
        var cancel = new Button { Text = "Huỷ tải", Width = 96, Height = 30 };
        var close = new Button { Text = "Đóng", Width = 90, Height = 30 };
        foreach (var button in new[] { open, folder, cancel, close }) Theme.StyleButton(button);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(8, 8, 8, 8),
            BackColor = Theme.Chrome,
            WrapContents = false
        };
        buttons.Controls.AddRange(new Control[] { open, folder, cancel, close });

        open.Click += (_, _) => WithSelected(_tracker.OpenFile);
        folder.Click += (_, _) => WithSelected(_tracker.OpenFolder);
        cancel.Click += (_, _) => WithSelected(_tracker.Cancel);
        close.Click += (_, _) => Close();

        Controls.Add(_list);
        Controls.Add(buttons);

        _refresh = new System.Windows.Forms.Timer { Interval = 700 };
        _refresh.Tick += (_, _) => RefreshList();
        _refresh.Start();
        _tracker.Changed += RefreshList;

        Shown += (_, _) =>
        {
            RefreshList();
            Theme.StyleChild(_list);
        };

        FormClosed += (_, _) =>
        {
            _refresh.Stop();
            _tracker.Changed -= RefreshList;
        };
    }

    private void WithSelected(Action<DownloadItem> action)
    {
        if (_list.SelectedItems.Count == 0) return;
        if (_list.SelectedItems[0].Tag is DownloadItem item) action(item);
    }

    private void RefreshList()
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(RefreshList));
            return;
        }

        var selected = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as DownloadItem : null;

        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            foreach (var item in _tracker.Items)
            {
                var row = new ListViewItem(item.FileName) { Tag = item };
                row.SubItems.Add(item.State == Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.InProgress
                    ? $"{item.Percent}%"
                    : "—");
                row.SubItems.Add(item.SizeText);
                row.SubItems.Add(item.StateText);
                if (item.State == Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.Completed)
                    row.ForeColor = Theme.Text;
                else if (item.State == Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.Interrupted)
                    row.ForeColor = Theme.Danger;

                _list.Items.Add(row);
                if (ReferenceEquals(selected, item)) row.Selected = true;
            }
        }
        finally
        {
            _list.EndUpdate();
        }
    }
}
