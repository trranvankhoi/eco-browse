using System.Drawing;
using System.Drawing.Drawing2D;
using EcoBrowse.Core.Bookmarks;

namespace EcoBrowse.UI;

/// <summary>
/// Full-page bookmarks manager (eco://bookmarks).
/// </summary>
internal sealed class BookmarksPage : Control
{
    private readonly BookmarkStore _store;
    private readonly Action<string> _onNavigate;
    private float _scale = 1f;
    private string _searchQuery = "";
    private int _hoverRow = -1;
    private readonly Font _titleFont;
    private readonly Font _rowFont;
    private readonly Font _urlFont;

    public BookmarksPage(BookmarkStore store, Action<string> onNavigate)
    {
        _store = store;
        _onNavigate = onNavigate;

        _titleFont = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Point);
        _rowFont = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
        _urlFont = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);

        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;
        Visible = false;

        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);

        ThemeManager.Changed += OnThemeChanged;
    }

    private void OnThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired) { try { BeginInvoke(new Action(OnThemeChanged)); } catch { } return; }
        BackColor = Theme.Bg;
        Invalidate();
    }

    public void SetSearch(string query) { _searchQuery = query; Invalidate(); }

    public void FocusSearch() { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        _scale = Math.Max(1f, DeviceDpi / 96f);
        var s = _scale;

        var x = 48f * s;
        var y = 40f * s;
        var contentW = ClientSize.Width - 96f * s;

        // Title
        using (var brush = new SolidBrush(Theme.Text))
        {
            g.DrawString("Bookmark", _titleFont, brush, x, y);
        }
        y += 40f * s;

        // Search hint (we don't have a text box here; user can use omnibox)
        using (var hintFont = new Font("Segoe UI", 9f * s, FontStyle.Regular, GraphicsUnit.Point))
        using (var hintBrush = new SolidBrush(Theme.Muted))
        {
            g.DrawString("Nhấn Ctrl+D để thêm trang hiện tại vào bookmark", hintFont, hintBrush, x, y + 2f * s);
        }
        y += 28f * s;

        // Separator
        using (var pen = new Pen(Theme.Border))
        {
            g.DrawLine(pen, x, y, x + contentW, y);
        }
        y += 20f * s;

        // Bookmarks list
        var bookmarks = string.IsNullOrEmpty(_searchQuery)
            ? _store.GetTopLevelBookmarks()
            : _store.Search(_searchQuery);

        var rowHeight = 44f * s;
        var mousePos = PointToClient(Cursor.Position);

        foreach (var bm in bookmarks)
        {
            var rowRect = new RectangleF(x, y, contentW, rowHeight);
            var hover = rowRect.Contains(mousePos);
            if (hover) _hoverRow = bookmarks.IndexOf(bm);

            if (hover)
            {
                using var path = Theme.RoundedRect(rowRect, 6f * s);
                using var brush = new SolidBrush(Theme.ToolbarHover);
                g.FillPath(brush, path);
            }

            // Favicon placeholder
            var iconRect = new RectangleF(x + 4f * s, y + (rowHeight - 24f * s) / 2f, 24f * s, 24f * s);
            using var iconPath = Theme.RoundedRect(iconRect, 5f * s);
            var hue = bm.Url.GetHashCode();
            var iconColor = Color.FromArgb(100 + (hue % 100), 100 + ((hue / 100) % 100), 100 + ((hue / 10000) % 100));
            using var iconBrush = new SolidBrush(iconColor);
            g.FillPath(iconBrush, iconPath);
            var letter = bm.Title.Length > 0 ? bm.Title[0].ToString() : "?";
            using var letterBrush = new SolidBrush(Color.White);
            TextRenderer.DrawText(g, letter, _rowFont, Rectangle.Round(iconRect), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // Title
            using (var tBrush = new SolidBrush(Theme.Text))
            {
                g.DrawString(bm.Title, _rowFont, tBrush, iconRect.Right + 10f * s, y + 4f * s);
            }

            // URL
            using (var uBrush = new SolidBrush(Theme.Muted))
            {
                g.DrawString(bm.Url, _urlFont, uBrush, iconRect.Right + 10f * s, y + 22f * s);
            }

            y += rowHeight;
        }

        if (bookmarks.Count == 0)
        {
            using (var emptyFont = new Font("Segoe UI", 11f * s, FontStyle.Regular, GraphicsUnit.Point))
            using (var emptyBrush = new SolidBrush(Theme.Muted))
            {
                var msg = string.IsNullOrEmpty(_searchQuery) ? "Chưa có bookmark nào." : $"Không tìm thấy bookmark cho \"{_searchQuery}\".";
                g.DrawString(msg, emptyFont, emptyBrush, x, y);
            }
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        var x = 48f * _scale;
        var y = 40f * _scale + 40f * _scale + 28f * _scale + 20f * _scale; // title + hint + separator + gap
        var contentW = ClientSize.Width - 96f * _scale;
        var rowHeight = 44f * _scale;

        var bookmarks = string.IsNullOrEmpty(_searchQuery)
            ? _store.GetTopLevelBookmarks()
            : _store.Search(_searchQuery);

        foreach (var bm in bookmarks)
        {
            var rowRect = new RectangleF(x, y, contentW, rowHeight);
            if (rowRect.Contains(e.Location))
            {
                _onNavigate(bm.Url);
                return;
            }
            y += rowHeight;
        }

        base.OnMouseDown(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _rowFont.Dispose();
            _urlFont.Dispose();
            ThemeManager.Changed -= OnThemeChanged;
        }
        base.Dispose(disposing);
    }
}
