using System.Drawing;

namespace EcoBrowse.UI;

internal static class Prompt
{
    public static string? ShowText(IWin32Window? owner, string title, string label, string initial = "", bool multiline = false)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = owner is null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(470, multiline ? 230 : 140),
            BackColor = Theme.Chrome,
            ForeColor = Theme.Text,
            Font = Theme.Ui
        };

        var labelControl = new Label
        {
            Text = label,
            AutoSize = false,
            Bounds = new Rectangle(14, 12, 442, 22),
            ForeColor = Theme.Text
        };

        var box = new TextBox
        {
            Bounds = new Rectangle(14, 38, 442, multiline ? 112 : 24),
            Multiline = multiline,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Text = initial
        };

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Bounds = new Rectangle(292, multiline ? 188 : 82, 78, 28) };
        var cancel = new Button { Text = "Huỷ", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(378, multiline ? 188 : 82, 78, 28) };
        Theme.StyleButton(ok);
        Theme.StyleButton(cancel);

        form.Controls.AddRange(new Control[] { labelControl, box, ok, cancel });
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        form.Shown += (_, _) =>
        {
            box.SelectAll();
            box.Focus();
        };

        return form.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
    }
}
