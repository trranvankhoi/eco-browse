using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

internal sealed record TabViewItem(Guid Id, string Title, bool Active, bool Suspended, bool Pinned, string Url = "");

/// <summary>
/// Owner-drawn Chrome-style tab strip. No child controls are created per tab, so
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
    private Rectangle _overflowRect;
    private bool _hoverOverflow;
    private int _hoverIndex = -1;
    private bool _hoverNewTab;
    private int _hoverClose = -1;
    private int _scrollX;

    private int _dragIndex = -1;
    private int _dragTarget = -1;
    private bool _dragging;
    private Point _dragStart;
    private readonly Action _themeChanged;

    public TabStrip()
    {
        DoubleBuffered = true;
        Height = 40;
        Dock = DockStyle.Fill;
        BackColor = Theme.Chrome;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        _themeChanged = ApplyTheme;
        ThemeManager.Changed += _themeChanged;
    }

    private void ApplyTheme()
    {
        if (IsDisposed) return;
        if (InvokeRequired) { try { BeginInvoke(new Action(ApplyTheme)); } catch { } return; }
        BackColor = Theme.Chrome;
        Invalidate();
    }

    public event Action<Guid>? TabActivated;
    public event Action<Guid>? TabCloseRequested;
    public event Action? NewTabRequested;
    public event Action<Guid, Point>? TabContextMenuRequested;
    public event Action<Guid, int>? TabReordered;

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
        var (tabStart, tabEnd) = TabBounds(index);
        var right = OverflowRightEdge();
        if (tabEnd - _scrollX > right) _scrollX = tabEnd - right;
        if (tabStart - _scrollX < 4) _scrollX = tabStart - 4;
        _scrollX = Math.Max(0, _scrollX);
    }

    private int OverflowRightEdge() => Math.Max(40, Width - 72); // room for overflow + plus

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Chrome);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _tabRects.Clear();
        _closeRects.Clear();

        var tabArea = OverflowRightEdge();
        var totalWidth = TotalTabsWidth() + 6;
        var overflow = totalWidth > tabArea;
        _scrollX = Math.Clamp(_scrollX, 0, Math.Max(0, totalWidth - tabArea));

        var state = g.Save();
        using (var clip = new Region(new Rectangle(0, 0, Math.Max(0, tabArea), Height)))
        {
            g.SetClip(clip, CombineMode.Intersect);
            var x = 4 - _scrollX;

            for (var i = 0; i < _tabs.Count; i++)
            {
                var tab = _tabs[i];
                var width = TabWidth(tab);
                var rect = new Rectangle(x, 6, width, Height - 6);
                _tabRects.Add(rect);
                _closeRects.Add(Rectangle.Empty);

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

                // Pinned accent line
                if (tab.Pinned)
                {
                    using var pinPen = new Pen(Color.FromArgb(tab.Active ? 180 : 90, Theme.Accent), 2f);
                    g.DrawLine(pinPen, rect.Left + 8, rect.Bottom - 1, rect.Right - 8, rect.Bottom - 1);
                }

                var favicon = new Rectangle(rect.X + (tab.Pinned ? (rect.Width - 16) / 2 : 9),
                    rect.Y + (rect.Height - 16) / 2, 16, 16);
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

                if (!tab.Pinned)
                {
                    var closeRect = new Rectangle(rect.Right - 25, rect.Y + (rect.Height - 18) / 2, 18, 18);
                    _closeRects[i] = closeRect;

                    var textLeft = favicon.Right + 7;
                    var showClose = tab.Active || i == _hoverIndex;
                    var textRect = new Rectangle(textLeft, rect.Y,
                        Math.Max(0, (showClose ? closeRect.Left : rect.Right - 6) - textLeft - 4), rect.Height);

                    TextRenderer.DrawText(g, tab.Title, Theme.UiTab, textRect,
                        tab.Active ? Theme.Text : Theme.Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                    if (showClose)
                    {
                        if (i == _hoverClose)
                        {
                            using var hover = new SolidBrush(Theme.ChromeHover);
                            g.FillEllipse(hover, closeRect);
                        }

                        Glyph.Draw(g, GlyphKind.Close,
                            new RectangleF(closeRect.X + 4, closeRect.Y + 4, 10, 10),
                            i == _hoverClose ? Theme.Danger : Theme.Muted, 1.5f);
                    }
                }

                // Drag insertion indicator
                if (_dragging && _dragTarget == i)
                {
                    using var pen = new Pen(Theme.Accent, 2f);
                    g.DrawLine(pen, rect.Left - 1, rect.Top + 4, rect.Left - 1, rect.Bottom - 2);
                }

                x += width + 2;
            }

            if (_dragging && _dragTarget == _tabs.Count && _tabs.Count > 0)
            {
                var last = _tabRects[^1];
                using var pen = new Pen(Theme.Accent, 2f);
                g.DrawLine(pen, last.Right + 1, last.Top + 4, last.Right + 1, last.Bottom - 2);
            }
        }

        g.Restore(state);

        // Overflow button
        _overflowRect = Rectangle.Empty;
        if (overflow)
        {
            _overflowRect = new Rectangle(Width - 64, 7, 26, Height - 11);
            DrawIconButton(g, _overflowRect, GlyphKind.Menu, _hoverOverflow);
        }

        // The "+" button stays pinned at the right edge.
        _newTabRect = new Rectangle(Width - 34, 7, 28, Height - 11);
        DrawIconButton(g, _newTabRect, GlyphKind.Plus, _hoverNewTab);
    }

    private void DrawIconButton(Graphics g, Rectangle rect, GlyphKind glyph, bool hover)
    {
        if (hover)
        {
            using var hoverBrush = new SolidBrush(Theme.ChromeHover);
            using var path = Theme.RoundedRect(rect, 8);
            g.FillPath(hoverBrush, path);
        }
        Glyph.Draw(g, glyph,
            new RectangleF(rect.X + 7, rect.Y + (rect.Height - 12) / 2f, 12, 12),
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
        if (string.IsNullOrEmpty(source)) return Theme.Muted;
        unchecked
        {
            var hash = 17;
            foreach (var c in source) hash = hash * 31 + c;
            return FaviconColors[(hash & 0x7fffffff) % FaviconColors.Length];
        }
    }

    private int TabWidth(TabViewItem tab) => tab.Pinned ? 38 : TabWidthNormal();
    private int TabWidthNormal()
    {
        var normalCount = Math.Max(1, _tabs.Count(t => !t.Pinned));
        var pinnedWidth = _tabs.Count(t => t.Pinned) * 40;
        var available = Math.Max(100, Width - 76 - pinnedWidth);
        return Math.Clamp(available / normalCount - 2, 72, 240);
    }

    private int TotalTabsWidth() => _tabs.Sum(t => TabWidth(t) + 2);

    private (int start, int end) TabBounds(int index)
    {
        var x = 4;
        for (var i = 0; i < _tabs.Count; i++)
        {
            var w = TabWidth(_tabs[i]);
            if (i == index) return (x, x + w);
            x += w + 2;
        }
        return (4, 4);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragIndex >= 0 && e.Button == MouseButtons.Left)
        {
            var dx = Math.Abs(e.X - _dragStart.X);
            var dy = Math.Abs(e.Y - _dragStart.Y);
            if (!_dragging && (dx > 5 || dy > 5)) _dragging = true;
            if (_dragging)
            {
                var target = ConstrainDrop(_dragIndex, GetDropIndex(e.Location));
                if (target != _dragTarget)
                {
                    _dragTarget = target;
                    Invalidate();
                }
                return;
            }
        }

        var tabIndex = HitTab(e.Location);
        var closeIndex = -1;
        if (tabIndex >= 0 && tabIndex < _closeRects.Count && _closeRects[tabIndex].Contains(e.Location))
            closeIndex = tabIndex;

        var overNew = _newTabRect.Contains(e.Location);
        var overOverflow = _overflowRect.Contains(e.Location);
        if (tabIndex != _hoverIndex || closeIndex != _hoverClose || overNew != _hoverNewTab || overOverflow != _hoverOverflow)
        {
            _hoverIndex = tabIndex;
            _hoverClose = closeIndex;
            _hoverNewTab = overNew;
            _hoverOverflow = overOverflow;
            Cursor = tabIndex >= 0 || overNew || overOverflow ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    private int HitTab(Point p)
    {
        for (var i = 0; i < _tabRects.Count; i++)
        {
            if (!_tabRects[i].Contains(p)) continue;
            if (p.X >= OverflowRightEdge()) return -1;
            return i;
        }
        return -1;
    }

    private int GetDropIndex(Point p)
    {
        for (var i = 0; i < _tabRects.Count; i++)
        {
            var r = _tabRects[i];
            if (p.X < r.Left + r.Width / 2) return i;
        }
        return _tabs.Count;
    }

    private int ConstrainDrop(int from, int target)
    {
        if (from < 0 || from >= _tabs.Count) return target;
        var pinnedCount = _tabs.Count(t => t.Pinned);
        // if dragging a pinned tab, keep within pinned region
        if (_tabs[from].Pinned)
            return Math.Clamp(target, 0, pinnedCount);
        // unpinned cannot enter pinned region
        return Math.Clamp(target, pinnedCount, _tabs.Count);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        _hoverClose = -1;
        _hoverNewTab = false;
        _hoverOverflow = false;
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

        if (e.Button == MouseButtons.Left && _overflowRect.Contains(e.Location))
        {
            ShowOverflowMenu();
            return;
        }

        var index = HitTab(e.Location);
        if (index < 0)
        {
            base.OnMouseDown(e);
            return;
        }

        if (e.Button == MouseButtons.Middle)
        {
            if (!_tabs[index].Pinned)
                TabCloseRequested?.Invoke(_tabs[index].Id);
            return;
        }

        if (e.Button == MouseButtons.Right)
        {
            TabActivated?.Invoke(_tabs[index].Id);
            TabContextMenuRequested?.Invoke(_tabs[index].Id, PointToScreen(e.Location));
            return;
        }

        if (e.Button == MouseButtons.Left)
        {
            if (index < _closeRects.Count && _closeRects[index].Contains(e.Location))
            {
                TabCloseRequested?.Invoke(_tabs[index].Id);
                return;
            }

            TabActivated?.Invoke(_tabs[index].Id);
            _dragIndex = index;
            _dragTarget = index;
            _dragStart = e.Location;
            _dragging = false;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging && _dragIndex >= 0 && _dragTarget >= 0 && _dragIndex < _tabs.Count)
        {
            var id = _tabs[_dragIndex].Id;
            var target = ConstrainDrop(_dragIndex, _dragTarget);
            if (target > _dragIndex) target--;
            target = Math.Clamp(target, 0, _tabs.Count - 1);
            target = ConstrainDrop(_dragIndex, target > _dragIndex ? target + 1 : target); // keep region
            if (target > _dragIndex) target--;
            target = Math.Clamp(target, 0, _tabs.Count - 1);
            if (target != _dragIndex)
                TabReordered?.Invoke(id, target);
        }

        _dragIndex = -1;
        _dragTarget = -1;
        _dragging = false;
        base.OnMouseUp(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && HitTab(e.Location) < 0 && !_newTabRect.Contains(e.Location) && !_overflowRect.Contains(e.Location))
            NewTabRequested?.Invoke();
        base.OnMouseDoubleClick(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_tabs.Count > 0)
        {
            var total = TotalTabsWidth() + 6;
            var area = OverflowRightEdge();
            if (total > area)
            {
                _scrollX = Math.Clamp(_scrollX - Math.Sign(e.Delta) * 70, 0, total - area);
                Invalidate();
                return;
            }
        }
        base.OnMouseWheel(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ThemeManager.Changed -= _themeChanged;
        base.Dispose(disposing);
    }

    private void ShowOverflowMenu()
    {
        var menu = new ContextMenuStrip();
        Theme.StyleMenu(menu);
        foreach (var tab in _tabs)
        {
            var t = tab;
            var item = new ToolStripMenuItem((t.Pinned ? "📌 " : "") + (t.Title?.Length > 60 ? t.Title[..60] + "…" : t.Title ?? "Tab"))
            {
                Checked = t.Active
            };
            item.Click += (_, _) => TabActivated?.Invoke(t.Id);
            menu.Items.Add(item);
        }
        menu.Closed += (_, _) =>
        {
            if (!menu.IsDisposed)
            {
                BeginInvoke(new Action(() =>
                {
                    if (!menu.IsDisposed) menu.Dispose();
                }));
            }
        };
        menu.Show(this, new Point(Math.Max(0, _overflowRect.Left), Height));
    }
}
