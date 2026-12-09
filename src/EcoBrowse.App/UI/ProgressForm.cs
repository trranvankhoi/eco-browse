using System.Drawing;
using System.Windows.Forms;

namespace EcoBrowse.UI;

/// <summary>
/// Dialog nhỏ hiển thị tiến trình tải bản cập nhật.
/// </summary>
internal sealed class ProgressForm : Form
{
    private readonly ProgressBar _bar;
    private readonly Label _label;
    private long _total;

    public ProgressForm(string title)
    {
        Text = title;
        Size = new Size(420, 120);
        MinimumSize = new Size(360, 100);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        Font = Theme.Ui;

        _label = new Label
        {
            Text = "Đang chuẩn bị…",
            AutoSize = false,
            Bounds = new Rectangle(14, 12, 392, 24),
            ForeColor = Theme.Text,
            Font = Theme.Ui,
        };

        _bar = new ProgressBar
        {
            Bounds = new Rectangle(14, 44, 392, 24),
            Style = ProgressBarStyle.Continuous,
            Minimum = 0,
            Maximum = 100,
        };

        Controls.Add(_label);
        Controls.Add(_bar);
    }

    public void Report(long received, long total)
    {
        if (IsDisposed || !IsHandleCreated) return;
        _total = total;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => Report(received, total)));
            return;
        }

        _label.Text = total > 0
            ? $"Đang tải… {received / 1024.0 / 1024.0:0.##} MB / {total / 1024.0 / 1024.0:0.##} MB"
            : $"Đang tải… {received / 1024.0 / 1024.0:0.##} MB";

        if (total > 0)
        {
            var pct = (int)(received * 100 / total);
            _bar.Value = Math.Clamp(pct, 0, 100);
        }
        else
        {
            _bar.Style = ProgressBarStyle.Marquee;
        }
    }
}
