using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

/// <summary>
/// Chrome-like light palette, kept deliberately small. Every surface has a name so the
/// UI stays consistent when someone tweaks a colour in one place.
/// </summary>
internal static class Theme
{
    public static readonly Color Window = Color.FromArgb(255, 255, 255);
    public static readonly Color Bg = Window;
    public static readonly Color Chrome = Color.FromArgb(222, 225, 230);      // tab strip
    public static readonly Color Toolbar = Color.FromArgb(255, 255, 255);     // toolbar / active tab
    public static readonly Color ChromeHover = Color.FromArgb(208, 212, 217);
    public static readonly Color ToolbarHover = Color.FromArgb(241, 243, 244);
    public static readonly Color Input = Color.FromArgb(241, 243, 244);       // omnibox
    public static readonly Color InputFocus = Color.FromArgb(255, 255, 255);
    public static readonly Color TabActive = Color.FromArgb(255, 255, 255);
    public static readonly Color Border = Color.FromArgb(218, 220, 224);
    public static readonly Color StatusBg = Color.FromArgb(248, 249, 250);
    public static readonly Color Text = Color.FromArgb(32, 33, 36);
    public static readonly Color Muted = Color.FromArgb(95, 99, 104);
    public static readonly Color Accent = Color.FromArgb(26, 115, 232);
    public static readonly Color AccentDim = Color.FromArgb(232, 240, 254);
    public static readonly Color Danger = Color.FromArgb(217, 48, 37);
    public static readonly Color Success = Color.FromArgb(24, 128, 56);

    public static readonly Font Ui = new("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font UiSmall = new("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font UiBold = new("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font UiTab = new("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);

    public static void StyleForm(Form form)
    {
        form.BackColor = Window;
        form.ForeColor = Text;
        form.Font = Ui;
    }

    public static void StyleChild(Control control)
    {
        control.BackColor = Window;
        control.ForeColor = Text;
        control.Font = Ui;
    }

    public static void StyleMenu(ContextMenuStrip menu)
    {
        menu.BackColor = Toolbar;
        menu.ForeColor = Text;
        menu.Renderer = new LightMenuRenderer();
        menu.Font = Ui;
        menu.ShowImageMargin = false;
        menu.Padding = new Padding(2);
    }

    public static void StyleButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = ToolbarHover;
        button.BackColor = Toolbar;
        button.ForeColor = Text;
        button.Font = Ui;
    }

    /// <summary>Rounded rectangle path used by the tab strip, buttons and the omnibox.</summary>
    public static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
        if (r <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }

        var d = r * 2;
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Rounded only at the top, like a Chrome tab.</summary>
    public static GraphicsPath TabShape(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Min(radius, rect.Width / 2f);
        path.AddLine(rect.Left, rect.Bottom, rect.Left, rect.Top + r);
        path.AddArc(rect.Left, rect.Top, r * 2, r * 2, 180, 90);
        path.AddLine(rect.Left + r, rect.Top, rect.Right - r, rect.Top);
        path.AddArc(rect.Right - r * 2, rect.Top, r * 2, r * 2, 270, 90);
        path.AddLine(rect.Right, rect.Top + r, rect.Right, rect.Bottom);
        path.CloseFigure();
        return path;
    }

    private sealed class LightMenuRenderer : ToolStripProfessionalRenderer
    {
        public LightMenuRenderer() : base(new LightColors()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item?.Enabled == false ? Muted : Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Border);
            var r = e.ToolStrip.ClientRectangle;
            e.Graphics.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
        }

        private sealed class LightColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected => ToolbarHover;
            public override Color MenuItemSelectedGradientBegin => ToolbarHover;
            public override Color MenuItemSelectedGradientEnd => ToolbarHover;
            public override Color MenuItemBorder => Border;
            public override Color MenuBorder => Border;
            public override Color ToolStripDropDownBackground => Toolbar;
            public override Color ImageMarginGradientBegin => Toolbar;
            public override Color ImageMarginGradientMiddle => Toolbar;
            public override Color ImageMarginGradientEnd => Toolbar;
            public override Color SeparatorDark => Border;
            public override Color SeparatorLight => Border;
        }
    }
}
