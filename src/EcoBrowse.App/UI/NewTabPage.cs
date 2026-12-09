using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

/// <summary>
/// The built-in "new tab" page. It is a plain WinForms control, not a web page:
/// showing it never creates a WebView2 renderer, never opens a network connection
/// and therefore keeps the idle footprint of the browser low.
/// </summary>
internal sealed class NewTabPage : Control
{
    private sealed record QuickLink(string Label, string Url, Color Color, string Letter);

    private static readonly QuickLink[] Links =
    {
        new("Google", "https://www.google.com/", Color.FromArgb(66, 133, 244), "G"),
        new("YouTube", "https://www.youtube.com/", Color.FromArgb(234, 67, 53), "Y"),
        new("Facebook", "https://www.facebook.com/", Color.FromArgb(24, 119, 242), "F"),
        new("Wikipedia", "https://vi.wikipedia.org/", Color.FromArgb(99, 100, 102), "W"),
        new("GitHub", "https://github.com/", Color.FromArgb(36, 41, 47), "G"),
        new("Zalo", "https://chat.zalo.me/", Color.FromArgb(0, 104, 255), "Z")
    };

    private static Color Brand => Theme.NewTabAccent;

    private readonly TextBox _search;
    private readonly Font _wordmarkFont = new("Segoe UI", 22f, FontStyle.Bold, GraphicsUnit.Point);
    private readonly Font _taglineFont = new("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _searchFont = new("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _hintFont = new("Segoe UI", 8.75f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _linkFont = new("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _linkIconFont = new("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point);
    private readonly Font _footerFont = new("Segoe UI", 8.75f, FontStyle.Regular, GraphicsUnit.Point);

    private readonly List<RectangleF> _linkRects = new();
    private int _hoverLink = -1;
    private float _scale = 1f;
    private RectangleF _searchRect;
    private bool _searchFocused;

    public NewTabPage()
    {
        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);

        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;
        Visible = false;

        _search = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = _searchFont,
            PlaceholderText = "Tìm kiếm hoặc nhập địa chỉ…",
            TabStop = true,
            CausesValidation = false
        };

        _search.KeyDown += OnSearchKeyDown;
        _search.GotFocus += (_, _) =>
        {
            _searchFocused = true;
            _search.BackColor = Theme.InputFocus;
            Invalidate();
        };
        _search.LostFocus += (_, _) =>
        {
            _searchFocused = false;
            _search.BackColor = Theme.Input;
            Invalidate();
        };

        Controls.Add(_search);

        ThemeManager.Changed += OnThemeChanged;
    }

    private void OnThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(OnThemeChanged)); } catch { }
            return;
        }
        BackColor = Theme.Bg;
        _search.BackColor = _searchFocused ? Theme.InputFocus : Theme.Input;
        _search.ForeColor = Theme.Text;
        Invalidate();
    }

    public event Action<string>? SearchRequested;
    public event Action<string>? ShortcutRequested;

    public void ClearSearch()
    {
        _search.Text = string.Empty;
        _searchFocused = false;
        Invalidate();
    }

    public void FocusSearch()
    {
        _search.Focus();
        _search.SelectAll();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            LayoutContent();
            Invalidate();
        }
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        LayoutContent();
        Invalidate();
    }

    private void LayoutContent()
    {
        if (_search is null) return;
        _scale = Math.Max(1f, DeviceDpi / 96f);
        var layout = ComputeLayout();
        _searchRect = layout.Search;

        var left = layout.Search.Left + 50f * _scale;
        var width = Math.Max(40f, layout.Search.Width - 50f * _scale - 18f * _scale);
        var height = _searchFont.Height;
        var top = layout.Search.Top + (layout.Search.Height - height) / 2f;

        _search.SetBounds((int)left, (int)top, (int)width, height);
    }

    private LayoutMetrics ComputeLayout()
    {
        var s = _scale;
        var width = ClientSize.Width;
        var height = ClientSize.Height;

        var columnWidth = Math.Min(620f * s, width - 72f * s);
        if (columnWidth < 240f) columnWidth = Math.Max(200f, width - 32f);

        var top = Math.Max(40f * s, height * 0.16f);
        var logo = Math.Clamp(64f * s, 48f, 80f);
        var wordTop = top + logo + 12f * s;
        var tagTop = wordTop + _wordmarkFont.Height + 2f * s;
        var searchTop = tagTop + _taglineFont.Height + 26f * s;
        var searchHeight = Math.Clamp(50f * s, 42f, 60f);
        var search = new RectangleF((width - columnWidth) / 2f, searchTop, columnWidth, searchHeight);
        var hintTop = search.Bottom + 9f * s;
        var linksTop = hintTop + _hintFont.Height + 26f * s;

        return new LayoutMetrics(
            top,
            logo,
            wordTop,
            tagTop,
            search,
            hintTop,
            linksTop,
            height - 42f * s,
            columnWidth);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        _scale = Math.Max(1f, DeviceDpi / 96f);
        var layout = ComputeLayout();
        _searchRect = layout.Search;

        DrawLogo(g, new RectangleF(ClientSize.Width / 2f - layout.Logo / 2f, layout.LogoTop, layout.Logo, layout.Logo));

        DrawCentered(g, "EcoBrowse", _wordmarkFont, layout.WordTop, Theme.Text);
        DrawCentered(g, "Tìm kiếm riêng tư. Nhẹ, nhanh, không theo dõi.",
            _taglineFont, layout.TagTop, Theme.Muted);

        DrawSearch(g, layout.Search);
        DrawCentered(g, "Enter để tìm kiếm · Ctrl+L để nhập địa chỉ",
            _hintFont, layout.HintTop, Theme.Muted);

        DrawLinks(g, layout);
        DrawFooter(g, layout.FooterTop);
    }

    private static void DrawLogo(Graphics g, RectangleF box)
    {
        using (var background = Theme.RoundedRect(box, box.Width * 0.28f))
        using (var fill = new SolidBrush(Brand))
            g.FillPath(fill, background);

        float X(float f) => box.Left + box.Width * f;
        float Y(float f) => box.Top + box.Height * f;

        using var leaf = new GraphicsPath();
        leaf.AddBezier(X(0.26f), Y(0.74f), X(0.31f), Y(0.34f), X(0.58f), Y(0.16f), X(0.80f), Y(0.20f));
        leaf.AddBezier(X(0.80f), Y(0.20f), X(0.78f), Y(0.57f), X(0.55f), Y(0.80f), X(0.26f), Y(0.74f));
        leaf.CloseFigure();

        using (var leafBrush = new SolidBrush(Color.White))
            g.FillPath(leafBrush, leaf);

        using var stem = new Pen(Color.FromArgb(200, Brand), box.Width * 0.045f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(stem, X(0.30f), Y(0.73f), X(0.58f), Y(0.45f));
    }

    private void DrawSearch(Graphics g, RectangleF rect)
    {
        using var path = Theme.RoundedRect(rect, rect.Height / 2f);
        using (var fill = new SolidBrush(_searchFocused ? Theme.InputFocus : Theme.Input))
            g.FillPath(fill, path);

        if (_searchFocused)
        {
            using var border = new Pen(Theme.Accent, 2f);
            g.DrawPath(border, path);
        }

        var iconSize = 17f * _scale;
        Glyph.Draw(g, GlyphKind.Search,
            new RectangleF(rect.Left + 19f * _scale, rect.Top + (rect.Height - iconSize) / 2f, iconSize, iconSize),
            Theme.Muted, 1.7f);
    }

    private void DrawLinks(Graphics g, LayoutMetrics layout)
    {
        _linkRects.Clear();

        var s = _scale;
        var count = Links.Length;
        var gap = 10f * s;
        var cellWidth = Math.Min(92f * s, (layout.ColumnWidth - gap * (count - 1)) / count);
        var cellHeight = 80f * s;
        var rowWidth = cellWidth * count + gap * (count - 1);
        var startX = (ClientSize.Width - rowWidth) / 2f;

        for (var i = 0; i < count; i++)
        {
            var link = Links[i];
            var cell = new RectangleF(startX + i * (cellWidth + gap), layout.LinksTop, cellWidth, cellHeight);
            _linkRects.Add(cell);

            if (i == _hoverLink)
            {
                using var hoverPath = Theme.RoundedRect(cell, 12f * s);
                using var hover = new SolidBrush(Theme.ToolbarHover);
                g.FillPath(hover, hoverPath);
            }

            var iconSize = 46f * s;
            var icon = new RectangleF(cell.Left + (cell.Width - iconSize) / 2f, cell.Top + 3f * s, iconSize, iconSize);
            using (var iconPath = Theme.RoundedRect(icon, 13f * s))
            using (var tint = new SolidBrush(Color.FromArgb(26, link.Color)))
            using (var edge = new Pen(Color.FromArgb(36, link.Color)))
            {
                g.FillPath(tint, iconPath);
                g.DrawPath(edge, iconPath);
            }

            var iconBounds = Rectangle.Round(icon);
            TextRenderer.DrawText(g, link.Letter, _linkIconFont, iconBounds, link.Color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            var labelRect = new RectangleF(cell.Left, icon.Bottom + 7f * s, cell.Width, _linkFont.Height + 2f);
            var labelBounds = Rectangle.Round(labelRect);
            TextRenderer.DrawText(g, link.Label, _linkFont, labelBounds, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    private void DrawFooter(Graphics g, float top)
    {
        const string text = "Riêng tư mặc định · Không telemetry · Chặn quảng cáo và tracker";
        var s = _scale;
        var textSize = TextRenderer.MeasureText(text, _footerFont);
        var iconSize = 13f * s;
        var totalWidth = textSize.Width + iconSize + 7f * s;
        var x = (ClientSize.Width - totalWidth) / 2f;

        Glyph.Draw(g, GlyphKind.Shield,
            new RectangleF(x, top + (textSize.Height - iconSize) / 2f, iconSize, iconSize),
            Theme.Muted, 1.4f);

        TextRenderer.DrawText(g, text, _footerFont,
            new Point((int)(x + iconSize + 7f * s), (int)top), Theme.Muted,
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    private void DrawCentered(Graphics g, string text, Font font, float top, Color color)
    {
        TextRenderer.DrawText(g, text, font,
            new Rectangle(0, (int)top, ClientSize.Width, font.Height + 4), color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var hover = HitTestLink(e.Location);

        if (hover != _hoverLink)
        {
            _hoverLink = hover;
            Invalidate();
        }

        Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
        base.OnMouseMove(e);
    }

    private int HitTestLink(Point point)
    {
        for (var i = 0; i < _linkRects.Count; i++)
        {
            if (_linkRects[i].Contains(point)) return i;
        }

        return -1;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoverLink != -1)
        {
            _hoverLink = -1;
            Invalidate();
        }

        Cursor = Cursors.Default;
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            var link = HitTestLink(e.Location);
            if (link >= 0 && link < Links.Length)
            {
                ShortcutRequested?.Invoke(Links[link].Url);
                return;
            }

            if (_searchRect.Contains(e.Location))
            {
                _search.Focus();
                return;
            }
        }

        base.OnMouseDown(e);
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;

            var text = _search.Text.Trim();
            if (text.Length > 0) SearchRequested?.Invoke(text);
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            _search.Clear();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ThemeManager.Changed -= OnThemeChanged;
            _wordmarkFont.Dispose();
            _taglineFont.Dispose();
            _searchFont.Dispose();
            _hintFont.Dispose();
            _linkFont.Dispose();
            _linkIconFont.Dispose();
            _footerFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private readonly record struct LayoutMetrics(
        float LogoTop,
        float Logo,
        float WordTop,
        float TagTop,
        RectangleF Search,
        float HintTop,
        float LinksTop,
        float FooterTop,
        float ColumnWidth);
}
