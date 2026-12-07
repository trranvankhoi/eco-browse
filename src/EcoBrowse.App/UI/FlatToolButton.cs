using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

/// <summary>
/// Compact toolbar button that draws a vector glyph (or text) with a Chrome-style
/// circular hover state and an optional checked state.
/// </summary>
internal sealed class FlatToolButton : Control
{
    private bool _hover;
    private bool _checked;

    public FlatToolButton(string text, string tooltip, int width = 32)
    {
        Text = text;
        ToolTipText = tooltip;
        Width = width;
        Height = 32;
        Cursor = Cursors.Hand;
        TabStop = false;
        SetStyle(ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint, true);
        BackColor = Theme.Toolbar;
    }

    public FlatToolButton(GlyphKind glyph, string tooltip, bool toggle = false)
        : this(string.Empty, tooltip)
    {
        GlyphKind = glyph;
        IsToggle = toggle;
    }

    public string ToolTipText { get; }
    public bool IsToggle { get; init; }
    public GlyphKind GlyphKind { get; init; } = GlyphKind.None;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var background = new SolidBrush(Theme.Toolbar))
            g.FillRectangle(background, ClientRectangle);

        var active = Enabled && (_hover || _checked);
        if (active)
        {
            var fill = _checked ? Theme.AccentDim : Theme.ToolbarHover;
            var circle = new RectangleF(2, 2, Width - 4, Height - 4);
            using var path = Theme.RoundedRect(circle, Height / 2f);
            using var brush = new SolidBrush(fill);
            g.FillPath(brush, path);
        }

        var color = !Enabled ? Theme.Muted : _checked ? Theme.Accent : Theme.Text;

        if (GlyphKind != GlyphKind.None)
        {
            var size = Math.Min(18, Math.Min(Width, Height) - 6);
            var box = new RectangleF((Width - size) / 2f, (Height - size) / 2f, size, size);
            Glyph.Draw(g, GlyphKind, box, color);
        }
        else
        {
            TextRenderer.DrawText(
                g, Text, Theme.Ui, ClientRectangle, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
