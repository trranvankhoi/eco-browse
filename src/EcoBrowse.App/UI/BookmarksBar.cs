using System.Drawing;
using System.Drawing.Drawing2D;
using EcoBrowse.Core.Bookmarks;

namespace EcoBrowse.UI;

/// <summary>
/// Thin bookmarks bar shown below the omnibox. Click a bookmark to navigate.
/// </summary>
internal sealed class BookmarksBar : Control
{
    private readonly BookmarkStore _store;
    private readonly Action<string> _onNavigate;
    private float _scale = 1f;

    public BookmarksBar(BookmarkStore store, Action<string> onNavigate)
    {
        _store = store;
        _onNavigate = onNavigate;

        Height = 36;
        Dock = DockStyle.Top;
        BackColor = Theme.Toolbar;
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
        BackColor = Theme.Toolbar;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Toolbar);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        _scale = Math.Max(1f, DeviceDpi / 96f);

        var bookmarks = _store.GetTopLevelBookmarks();
        if (bookmarks.Count == 0) return;

        var x = 8f * _scale;
        var y = (Height - 32f * _scale) / 2f;
        var itemHeight = 32f * _scale;
        var fontSize = 9f * _scale;

        foreach (var bm in bookmarks)
        {
            using var font = new Font("Segoe UI", fontSize, FontStyle.Regular, GraphicsUnit.Point);
            var textSize = TextRenderer.MeasureText(bm.Title, font);
            var itemWidth = textSize.Width + 44f * _scale;
            var rect = new RectangleF(x, y, itemWidth, itemHeight);

            // Favicon placeholder (colored circle with letter)
            var iconRect = new RectangleF(x + 6f * _scale, y + (itemHeight - 20f * _scale) / 2f, 20f * _scale, 20f * _scale);
            var hue = bm.Url.GetHashCode();
            var iconColor = Color.FromArgb(100 + (hue % 100), 100 + ((hue / 100) % 100), 100 + ((hue / 10000) % 100));
            using var iconPath = Theme.RoundedRect(iconRect, 4f * _scale);
            using var iconBrush = new SolidBrush(iconColor);
            g.FillPath(iconBrush, iconPath);

            var letter = bm.Title.Length > 0 ? bm.Title[0].ToString() : "?";
            using var letterBrush = new SolidBrush(Color.White);
            TextRenderer.DrawText(g, letter, font, Rectangle.Round(iconRect), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // Title text
            var textRect = new RectangleF(iconRect.Right + 8f * _scale, y, textSize.Width + 4f * _scale, itemHeight);
            TextRenderer.DrawText(g, bm.Title, font, Rectangle.Round(textRect), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            x = rect.Right + 14f * _scale;
        }

        // Bottom border
        using (var borderPen = new Pen(Theme.Border))
        {
            g.DrawLine(borderPen, 0, Height - 1, Width, Height - 1);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        var pt = e.Location;
        var bookmarks = _store.GetTopLevelBookmarks();
        var xx = 8f * _scale;
        var yy = (Height - 32f * _scale) / 2f;
        var ih = 32f * _scale;

        foreach (var bm in bookmarks)
        {
            using var font = new Font("Segoe UI", 9f * _scale, FontStyle.Regular, GraphicsUnit.Point);
            var textSize = TextRenderer.MeasureText(bm.Title, font);
            var itemWidth = textSize.Width + 44f * _scale;
            var rect = new RectangleF(xx, yy, itemWidth, ih);

            if (rect.Contains(pt))
            {
                _onNavigate(bm.Url);
                return;
            }
            xx = rect.Right + 14f * _scale;
        }

        base.OnMouseDown(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ThemeManager.Changed -= OnThemeChanged;
        }
        base.Dispose(disposing);
    }
}
