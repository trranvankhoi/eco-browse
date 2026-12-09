using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

/// <summary>
/// Thanh tab dọc dùng khi cài đặt VerticalTabs = true. Tab được sắp xếp theo cột bên trái,
/// mỗi tab có chiều cao cố định, cuộn dọc nếu quá nhiều.
/// </summary>
internal sealed class VerticalTabStrip : Control
{
    private static readonly Color[] FaviconColors =
    {
        Color.FromArgb(26, 115, 232), Color.FromArgb(24, 128, 56), Color.FromArgb(217, 48, 37),
        Color.FromArgb(242, 153, 0), Color.FromArgb(147, 52, 230), Color.FromArgb(0, 123, 131),
        Color.FromArgb(232, 113, 10), Color.FromArgb(95, 99, 104)
    };

    private readonly List<TabViewItem> _tabs = new();
    private readonly List<Rectangle> _tabRects = new();
    private int _hoverIndex = -1;
    private int _scrollY;

    public VerticalTabStrip()
    {
        DoubleBuffered = true;
        Width = 190;
        Height = 40;
        Dock = DockStyle.None;
        BackColor = Theme.Chrome;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        ThemeManager.Changed += ApplyTheme;
    }

    public event Action<Guid>? TabActivated;
    public event Action<Guid>? TabCloseRequested;

    public void SetTabs(IEnumerable<TabViewItem> tabs)
    {
        _tabs.Clear();
        _tabs.AddRange(tabs);
        _scrollY = Math.Clamp(_scrollY, 0, Math.Max(0, TotalHeight() - Height));
        Invalidate();
    }

    public void EnsureActiveVisible()
    {
        var index = _tabs.FindIndex(t => t.Active);
        if (index < 0) return;
        var y = _tabRects[index].Top - _scrollY;
        if (y < 0) _scrollY -= -y + 4;
        if (y > Height - 8) _scrollY += (y - (Height - 8)) + 4;
        _scrollY = Math.Clamp(_scrollY, 0, Math.Max(0, TotalHeight() - Height));
        Invalidate();
    }

    private int TotalHeight() => _tabs.Count * 52;

    private void ApplyTheme()
    {
        if (IsDisposed) return;
        BackColor = Theme.Chrome;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Chrome);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _tabRects.Clear();

        var state = g.Save();
        using (var clip = new Region(new Rectangle(0, 0, Width, Height)))
        {
            g.SetClip(clip, CombineMode.Intersect);
            var y = 8 - _scrollY;

            for (var i = 0; i < _tabs.Count; i++)
            {
                var tab = _tabs[i];
                var height = 46;
                var rect = new Rectangle(6, y, Width - 12, height);
                _tabRects.Add(rect);

                using (var path = Theme.TabShape(rect, 10))
                {
                    var background = tab.Active
                        ? Theme.TabActive
                        : i == _hoverIndex ? Theme.ChromeHover : Color.Transparent;
                    if (background != Color.Transparent)
                    {
                        using var brush = new SolidBrush(background);
                        g.FillPath(brush, path);
                    }
                }

                if (tab.Pinned)
                {
                    using var pinPen = new Pen(Color.FromArgb(tab.Active ? 180 : 90, Theme.Accent), 2f);
                    g.DrawLine(pinPen, rect.Left + 6, rect.Bottom - 2, rect.Right - 6, rect.Bottom - 2);
                }

                var favicon = new Rectangle(rect.X + 8, rect.Y + (rect.Height - 18) / 2, 18, 18);
                using (var brush = new SolidBrush(FaviconColor(tab)))
                    g.FillEllipse(brush, favicon);

                var letter = SiteLetter(tab);
                TextRenderer.DrawText(g, letter, Theme.UiSmall, favicon, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                if (tab.Suspended)
                {
                    var dot = new Rectangle(favicon.Right - 6, favicon.Bottom - 6, 6, 6);
                    using var ring = new SolidBrush(tab.Active ? Theme.TabActive : Theme.Chrome);
                    g.FillEllipse(ring, dot);
                    using var dotBrush = new SolidBrush(Theme.Muted);
                    g.FillEllipse(dotBrush, dot.X + 1, dot.Y + 1, 4, 4);
                }

                var textRect = new Rectangle(favicon.Right + 8, rect.Y + 4,
                    Math.Max(0, rect.Right - 24 - favicon.Right), height);
                TextRenderer.DrawText(g, tab.Title, Theme.UiTab, textRect,
                    tab.Active ? Theme.Text : Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);

                var closeRect = new Rectangle(rect.Right - 26, rect.Y + (rect.Height - 18) / 2, 18, 18);
                if (!tab.Pinned && (tab.Active || i == _hoverIndex))
                {
                    if (i == _hoverIndex && tab.Active == false)
                    {
                        using var hover = new SolidBrush(Theme.ChromeHover);
                        g.FillEllipse(hover, closeRect);
                    }
                    Glyph.Draw(g, GlyphKind.Close,
                        new RectangleF(closeRect.X + 4, closeRect.Y + 4, 10, 10),
                        tab.Active || i == _hoverIndex ? Theme.Danger : Theme.Muted, 1.5f);
                }

                y += height + 4;
            }
        }
        g.Restore(state);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var index = HitTab(e.Location);
        if (index != _hoverIndex)
        {
            _hoverIndex = index;
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        Cursor = Cursors.Default;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) { base.OnMouseDown(e); return; }

        var index = HitTab(e.Location);
        if (index < 0) { base.OnMouseDown(e); return; }

        var closeRect = _tabRects[index];
        closeRect.X = closeRect.Right - 26;
        closeRect.Width = 26;
        if (closeRect.Contains(e.Location))
        {
            TabCloseRequested?.Invoke(_tabs[index].Id);
            return;
        }

        TabActivated?.Invoke(_tabs[index].Id);
        base.OnMouseDown(e);
    }

    private int HitTab(Point p)
    {
        for (var i = 0; i < _tabRects.Count; i++)
            if (_tabRects[i].Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        var maxScroll = Math.Max(0, TotalHeight() - Height);
        _scrollY = Math.Clamp(_scrollY - Math.Sign(e.Delta) * 50, 0, maxScroll);
        Invalidate();
        base.OnMouseWheel(e);
    }

    private static string SiteLetter(TabViewItem tab)
    {
        var source = tab.Url;
        if (Uri.TryCreate(tab.Url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            source = uri.Host;
        foreach (var c in source)
            if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
        return "?";
    }

    private static Color FaviconColor(TabViewItem tab)
    {
        var source = tab.Url;
        if (Uri.TryCreate(tab.Url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            source = uri.Host;
        if (string.IsNullOrEmpty(source)) return Theme.Muted;
        unchecked
        {
            var hash = 17;
            foreach (var c in source) hash = hash * 31 + c;
            return FaviconColors[(hash & 0x7fffffff) % FaviconColors.Length];
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ThemeManager.Changed -= ApplyTheme;
        base.Dispose(disposing);
    }
}
