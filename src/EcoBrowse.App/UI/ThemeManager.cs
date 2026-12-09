using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace EcoBrowse.UI;

internal static class ThemeManager
{
    public static event Action? Changed;

    public static string Mode { get; private set; } = "System";
    public static bool IsDark { get; private set; }

    public static void Apply(string? mode)
    {
        Mode = Core.Settings.AppSettings.NormalizeThemeMode(mode);
        IsDark = Mode switch
        {
            "Dark" => true,
            "Light" => false,
            _ => ReadSystemPrefersDark()
        };

        Theme.Apply(IsDark);
        Changed?.Invoke();
    }

    public static void RefreshIfSystem()
    {
        if (Mode != "System") return;
        Apply(Mode);
    }

    private static bool ReadSystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            if (value is int i) return i == 0;
        }
        catch
        {
            // Non-Windows or unavailable registry: default to light.
        }

        return false;
    }
}

internal static class Theme
{
    public static Color Window { get; private set; } = Color.FromArgb(255, 255, 255);
    public static Color Bg { get; private set; } = Window;
    public static Color Chrome { get; private set; } = Color.FromArgb(222, 225, 230);
    public static Color Toolbar { get; private set; } = Color.FromArgb(255, 255, 255);
    public static Color ChromeHover { get; private set; } = Color.FromArgb(208, 212, 217);
    public static Color ToolbarHover { get; private set; } = Color.FromArgb(241, 243, 244);
    public static Color Input { get; private set; } = Color.FromArgb(241, 243, 244);
    public static Color InputFocus { get; private set; } = Color.FromArgb(255, 255, 255);
    public static Color TabActive { get; private set; } = Color.FromArgb(255, 255, 255);
    public static Color Border { get; private set; } = Color.FromArgb(218, 220, 224);
    public static Color StatusBg { get; private set; } = Color.FromArgb(248, 249, 250);
    public static Color Text { get; private set; } = Color.FromArgb(32, 33, 36);
    public static Color Muted { get; private set; } = Color.FromArgb(95, 99, 104);
    public static Color Accent { get; private set; } = Color.FromArgb(26, 115, 232);
    public static Color AccentDim { get; private set; } = Color.FromArgb(232, 240, 254);
    public static Color Danger { get; private set; } = Color.FromArgb(217, 48, 37);
    public static Color Success { get; private set; } = Color.FromArgb(24, 128, 56);
    public static Color NewTabAccent { get; private set; } = Color.FromArgb(30, 142, 62);
    public static Color MenuSelectBorder { get; private set; } = Color.FromArgb(210, 227, 252);

    /// <summary>Background used for WebView2's DefaultBackgroundColor.</summary>
    public static Color BackgroundForWebView => Bg;

    public static readonly Font Ui = new("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font UiSmall = new("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font UiBold = new("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font UiTab = new("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);

    public static void Apply(bool dark)
    {
        if (dark)
        {
            Window = Color.FromArgb(32, 33, 36);
            Bg = Window;
            Chrome = Color.FromArgb(53, 54, 58);
            Toolbar = Color.FromArgb(32, 33, 36);
            ChromeHover = Color.FromArgb(68, 71, 76);
            ToolbarHover = Color.FromArgb(60, 64, 67);
            Input = Color.FromArgb(48, 49, 52);
            InputFocus = Color.FromArgb(41, 42, 45);
            TabActive = Color.FromArgb(32, 33, 36);
            Border = Color.FromArgb(73, 76, 80);
            StatusBg = Color.FromArgb(41, 42, 45);
            Text = Color.FromArgb(232, 234, 237);
            Muted = Color.FromArgb(154, 160, 166);
            Accent = Color.FromArgb(138, 180, 248);
            AccentDim = Color.FromArgb(48, 63, 89);
            Danger = Color.FromArgb(242, 139, 130);
            Success = Color.FromArgb(129, 201, 149);
            NewTabAccent = Color.FromArgb(129, 201, 149);
            MenuSelectBorder = Color.FromArgb(74, 93, 124);
        }
        else
        {
            Window = Color.FromArgb(255, 255, 255);
            Bg = Window;
            Chrome = Color.FromArgb(222, 225, 230);
            Toolbar = Color.FromArgb(255, 255, 255);
            ChromeHover = Color.FromArgb(208, 212, 217);
            ToolbarHover = Color.FromArgb(241, 243, 244);
            Input = Color.FromArgb(241, 243, 244);
            InputFocus = Color.FromArgb(255, 255, 255);
            TabActive = Color.FromArgb(255, 255, 255);
            Border = Color.FromArgb(218, 220, 224);
            StatusBg = Color.FromArgb(248, 249, 250);
            Text = Color.FromArgb(32, 33, 36);
            Muted = Color.FromArgb(95, 99, 104);
            Accent = Color.FromArgb(26, 115, 232);
            AccentDim = Color.FromArgb(232, 240, 254);
            Danger = Color.FromArgb(217, 48, 37);
            Success = Color.FromArgb(24, 128, 56);
            NewTabAccent = Color.FromArgb(30, 142, 62);
            MenuSelectBorder = Color.FromArgb(210, 227, 252);
        }
    }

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
        menu.Renderer = new ChromeMenuRenderer();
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

    public static void Style(Control root)
    {
        if (root is Form form) StyleForm(form);
        else
        {
            root.BackColor = Window;
            root.ForeColor = Text;
        }

        switch (root)
        {
            case Button b:
                StyleButton(b);
                break;
            case TextBox tb:
                tb.BackColor = Input;
                tb.ForeColor = Text;
                tb.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListView lv:
                lv.BackColor = Input;
                lv.ForeColor = Text;
                lv.BorderStyle = BorderStyle.None;
                break;
            case FlowLayoutPanel flp when flp.BackColor == Chrome || flp.BackColor == StatusBg || flp.BackColor == Window:
                flp.BackColor = Window;
                break;
        }

        foreach (Control child in root.Controls) Style(child);
    }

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

    private sealed class ChromeMenuRenderer : ToolStripProfessionalRenderer
    {
        public ChromeMenuRenderer() : base(new ChromeColors()) { }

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

        private sealed class ChromeColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected => ToolbarHover;
            public override Color MenuItemSelectedGradientBegin => ToolbarHover;
            public override Color MenuItemSelectedGradientEnd => ToolbarHover;
            public override Color MenuItemBorder => MenuSelectBorder;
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
