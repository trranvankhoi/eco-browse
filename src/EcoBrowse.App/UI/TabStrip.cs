using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

internal sealed record TabViewItem(Guid Id, string Title, bool Active, bool Suspended, string Url = "");

/// <summary>
/// Owner-drawn Chrome-style tab strip. Tabs have rounded tops, a small letter favicon,
/// a close button and a pinned "+" button. No child controls are created per tab, so
/// opening dozens of tabs stays cheap.
/// </summary>
internal sealed class TabStrip : Control
{
    private static readonly Color[] FaviconColors =
    {
        Color.FromArgb(26, 115, 232),
        Color.FromArgb(24, 128, 56),
        Color.FromArgb(217, 48, 37),
        Color.FromArgb(242, 153, 0),
        Color.FromArgb(147, 52, 230),
        Color.FromArgb(0, 123, 131),
        Color.FromArgb(232, 113, 10),
        Color.FromArgb(95, 99, 104)
    };

    private readonly List<TabViewItem> _tabs = new();
    private readonly List<Rectangle> _tabRects = new();
    private readonly List<Rectangle> _closeRects = new();
    private Rectangle _newTabRect;
    private int _hoverIndex = -1;
    private bool _hoverNewTab;
    private int _hoverClose = -1;
    private int _scrollX;

    public TabStrip()
    {
        DoubleBuffered = true;
        Height = 40;
        Dock = DockStyle.Fill;
        BackColor = Theme.Chrome;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
    }

    public event Action<Guid>? TabActivated;
    public event Action<Guid>? TabCloseRequested;
    public event Action? NewTabRequested;

    public void SetTabs(IEnumerable<TabViewItem> tabs)
    {
        var previousActive = _tabs.FirstOrDefault(t => t.Active)?.Id;
        var previousCount = _tabs.Count;

        _tabs.Clear();
        _tabs.AddRange(tabs);

        var active = _tabs.FirstOrDefault(t => t.Active);
        if (active is not null && (previousCount != _tabs.Count || previousActive != active.Id))
            EnsureActiveVisible();

        Invalidate();
    }

    private void EnsureActiveVisible()
    {
        if (Width <= 0) return;

        var index = _tabs.FindIndex(t => t.Active);
        if (index < 0) return;

        var tabWidth = TabWidth(Math.Max(1, _tabs.Count));
        var tabStart = 4 + index * (tabWidth + 2);
        var tabEnd = tabStart + tabWidth;
        var right = Math.Max(40, Width - 40);

        if (tabEnd - _scrollX > right) _scrollX = tabEnd - right;
        if (tabStart - _scrollX < 4) _scrollX = tabStart - 4;
        _scrollX = Math.Max(0, _scrollX);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Chrome);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _tabRects.Clear();
        _closeRects.Clear();

        var count = Math.Max(1, _tabs.Count);
        var tabWidth = TabWidth(count);
        var tabArea = Math.Max(40, Width - 40);
        var totalWidth = _tabs.Count * (tabWidth + 2) + 6;
        _scrollX = Math.Clamp(_scrollX, 0, Math.Max(0, totalWidth - tabArea));

        var state = g.Save();
        using (var clip = new Region(new Rectangle(0, 0, Math.Max(0, Width - 38), Height)))
        {
            g.SetClip(clip, CombineMode.Intersect);

            var height = Height - 6;
            var x = 4 - _scrollX;

            for (var i = 0; i < _tabs.Count; i++)
            {
                var tab = _tabs[i];
                var rect = new Rectangle(x, 6, tabWidth, height);
                _tabRects.Add(rect);

                using (var path = Theme.TabShape(rect, 8))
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

                // Favicon: a coloured circle with the first letter of the site.
                var favicon = new Rectangle(rect.X + 9, rect.Y + (rect.Height - 15) / 2, 15, 15);
                using (var brush = new SolidBrush(FaviconColor(tab)))
                    g.FillEllipse(brush, favicon);

                var letter = SiteLetter(tab);
                TextRenderer.DrawText(g, letter, Theme.UiSmall, favicon, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                if (tab.Suspended)
                {
                    var dot = new Rectangle(favicon.Right - 5, favicon.Bottom - 5, 6, 6);
                    using var ring = new SolidBrush(tab.Active ? Theme.TabActive : Theme.Chrome);
                    g.FillEllipse(ring, dot);
                    using var dotBrush = new SolidBrush(Theme.Muted);
                    g.FillEllipse(dotBrush, dot.X + 1, dot.Y + 1, 4, 4);
                }

                var closeRect = new Rectangle(rect.Right - 25, rect.Y + (rect.Height - 18) / 2, 18, 18);
                _closeRects.Add(closeRect);

                var textLeft = favicon.Right + 7;
                var textRect = new Rectangle(textLeft, rect.Y, Math.Max(0, closeRect.Left - textLeft - 4), rect.Height);

                TextRenderer.DrawText(
                    g, tab.Title, Theme.UiTab, textRect,
                    tab.Active ? Theme.Text : Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                if (i == _hoverClose)
                {
                    using var hover = new SolidBrush(Theme.ChromeHover);
                    g.FillEllipse(hover, closeRect);
                }

                Glyph.Draw(g, GlyphKind.Close,
                    new RectangleF(closeRect.X + 4, closeRect.Y + 4, 10, 10),
                    i == _hoverClose ? Theme.Danger : Theme.Muted, 1.5f);

                x += tabWidth + 2;
            }
        }

        g.Restore(state);

        // The "+" button stays pinned at the right edge so it never scrolls away.
        _newTabRect = new Rectangle(Width - 34, 7, 28, Height - 11);
        if (_hoverNewTab)
        {
            using var hover = new SolidBrush(Theme.ChromeHover);
            using var path = Theme.RoundedRect(_newTabRect, 8);
            g.FillPath(hover, path);
        }

        Glyph.Draw(g, GlyphKind.Plus,
            new RectangleF(_newTabRect.X + 8, _newTabRect.Y + 7, 12, 12),
            Theme.Muted, 1.8f);
    }

    private static string SiteLetter(TabViewItem tab)
    {
        var source = tab.Url;
        if (Uri.TryCreate(tab.Url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            source = uri.Host;

        foreach (var c in source)
            if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();

        foreach (var c in tab.Title)
            if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();

        return "?";
    }

    private static Color FaviconColor(TabViewItem tab)
    {
        var source = tab.Url;
        if (Uri.TryCreate(tab.Url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            source = uri.Host;

        if (string.IsNullOrEmpty(source))
            return Theme.Muted;

        unchecked
        {
            var hash = 17;
            foreach (var c in source) hash = hash * 31 + c;
            return FaviconColors[(hash & 0x7fffffff) % FaviconColors.Length];
        }
    }

    private int TabWidth(int count) =>
        Math.Clamp(Math.Max(120, Width - 44) / Math.Max(1, count) - 2, 64, 240);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var tabIndex = -1;
        var closeIndex = -1;
        for (var i = 0; i < _tabRects.Count; i++)
        {
            if (!_tabRects[i].Contains(e.Location)) continue;
            if (e.X >= Width - 38) break;
            tabIndex = i;
            if (_closeRects[i].Contains(e.Location)) closeIndex = i;
            break;
        }

        var overNew = _newTabRect.Contains(e.Location);
        if (tabIndex != _hoverIndex || closeIndex != _hoverClose || overNew != _hoverNewTab)
        {
            _hoverIndex = tabIndex;
            _hoverClose = closeIndex;
            _hoverNewTab = overNew;
            Cursor = tabIndex >= 0 || overNew ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        _hoverClose = -1;
        _hoverNewTab = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _newTabRect.Contains(e.Location))
        {
            NewTabRequested?.Invoke();
            return;
        }

        for (var i = 0; i < _tabRects.Count; i++)
        {
            if (!_tabRects[i].Contains(e.Location)) continue;
            if (e.X >= Width - 38) return;

            if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && _closeRects[i].Contains(e.Location)))
                TabCloseRequested?.Invoke(_tabs[i].Id);
            else if (e.Button == MouseButtons.Left)
                TabActivated?.Invoke(_tabs[i].Id);

            return;
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && !_tabRects.Any(r => r.Contains(e.Location)))
            NewTabRequested?.Invoke();

        base.OnMouseDoubleClick(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_tabs.Count > 0)
        {
            var tabWidth = TabWidth(_tabs.Count);
            var total = _tabs.Count * (tabWidth + 2) + 6;
            var area = Math.Max(40, Width - 40);
            if (total > area)
            {
                _scrollX = Math.Clamp(_scrollX - Math.Sign(e.Delta) * 70, 0, total - area);
                Invalidate();
                return;
            }
        }

        base.OnMouseWheel(e);
    }
}
