using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

internal enum SecurityState
{
    Unknown,
    Secure,
    Insecure,
    Local,
    Internal
}

/// <summary>
/// Chrome-style rounded omnibox: one field for both addresses and searches.
/// A small security glyph on the left tells the user whether the current page is HTTPS.
/// </summary>
internal sealed class Omnibox : Control
{
    private readonly TextBox _input;

    public Omnibox()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);

        BackColor = Theme.Toolbar;
        Margin = new Padding(8, 7, 8, 7);
        Cursor = Cursors.IBeam;
        AccessibleName = "Thanh địa chỉ";

        _input = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Ui,
            AutoSize = false,
            Height = 20,
            PlaceholderText = "Tìm kiếm hoặc nhập URL",
            TabStop = true
        };

        _input.KeyDown += OnInputKeyDown;
        _input.GotFocus += (_, _) => ApplyFocusVisual();
        _input.LostFocus += (_, _) => ApplyFocusVisual();
        _input.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);

        Controls.Add(_input);
        Height = 34;
        LayoutInput();
    }

    public event Action<string>? Submitted;
    public event Action? Cancelled;

    public SecurityState Security { get; private set; } = SecurityState.Unknown;

    public bool IsEditing => _input.Focused || Focused;

    [AllowNull]
    public override string Text
    {
        get => _input.Text;
        set
        {
            if (_input.Text == value) return;
            _input.Text = value ?? string.Empty;
        }
    }

    public void SetSecurityState(SecurityState state)
    {
        if (Security == state) return;
        Security = state;
        Invalidate();
    }

    public void FocusInput()
    {
        _input.Focus();
        _input.SelectAll();
    }

    public void SelectAll() => _input.SelectAll();

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutInput();
    }

    private void LayoutInput()
    {
        if (_input is null) return;
        var left = 34;
        var top = Math.Max(0, (Height - _input.Height) / 2);
        _input.SetBounds(left, top, Math.Max(20, Width - left - 12), _input.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var background = new SolidBrush(Theme.Toolbar))
            g.FillRectangle(background, ClientRectangle);

        var focused = _input?.Focused == true;
        var rect = new RectangleF(1, 1, Width - 2, Height - 2);
        using var path = Theme.RoundedRect(rect, rect.Height / 2f);

        using (var fill = new SolidBrush(focused ? Theme.InputFocus : Theme.Input))
            g.FillPath(fill, path);

        if (focused)
        {
            using var border = new Pen(Theme.Accent, 2f);
            g.DrawPath(border, path);
        }

        var iconSize = 16f;
        var icon = new RectangleF(11, (Height - iconSize) / 2f, iconSize, iconSize);
        var (kind, color) = Security switch
        {
            SecurityState.Secure => (GlyphKind.Lock, Theme.Success),
            SecurityState.Insecure => (GlyphKind.Warning, Theme.Danger),
            SecurityState.Local => (GlyphKind.Info, Theme.Muted),
            SecurityState.Internal => (GlyphKind.Shield, Theme.Muted),
            _ => (GlyphKind.Search, Theme.Muted)
        };

        Glyph.Draw(g, kind, icon, color, 1.6f);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _input.Focus();
    }

    private void ApplyFocusVisual()
    {
        if (_input is null) return;
        BackColor = Theme.Toolbar;
        _input.BackColor = _input.Focused ? Theme.InputFocus : Theme.Input;
        _input.ForeColor = Theme.Text;
        Invalidate();
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            Submitted?.Invoke(_input.Text);
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            Cancelled?.Invoke();
        }
    }
}
