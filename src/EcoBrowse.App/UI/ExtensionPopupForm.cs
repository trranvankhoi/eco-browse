using System.Drawing;
using Microsoft.Web.WebView2.Core;

namespace EcoBrowse.UI;

/// <summary>
/// WebView2 has no browser UI to host extension action popups, so we host
/// chrome-extension://&lt;id&gt;/popup.html ourselves in a tiny window that shares the profile
/// (and therefore chrome.storage) with the main views.
/// </summary>
internal sealed class ExtensionPopupForm : Form
{
    private readonly CoreWebView2Environment _environment;
    private readonly string _profileName;
    private readonly bool _inPrivate;
    private readonly string _extensionId;
    private CoreWebView2Controller? _controller;
    private bool _triedOptions;

    public ExtensionPopupForm(CoreWebView2Environment environment, string profileName, bool inPrivate, string extensionId)
    {
        _environment = environment;
        _profileName = profileName;
        _inPrivate = inPrivate;
        _extensionId = extensionId;

        Text = "Extension";
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(420, 560);
        MinimumSize = new Size(240, 180);
        BackColor = Theme.Bg;

        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(screen.Right - Width - 24, screen.Top + 90);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);

        try
        {
            var options = _environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = _profileName;
            options.IsInPrivateModeEnabled = _inPrivate;
            var controller = await _environment.CreateCoreWebView2ControllerAsync(Handle, options);

            if (IsDisposed)
            {
                // The user closed the popup while the controller was being created.
                controller.Close();
                return;
            }

            _controller = controller;
            _controller.Bounds = ClientRectangle;
            _controller.DefaultBackgroundColor = Theme.Bg;

            var webView = _controller.CoreWebView2;
            webView.Settings.AreBrowserAcceleratorKeysEnabled = false;
            webView.Settings.IsStatusBarEnabled = false;
            webView.Settings.AreDevToolsEnabled = true;

            webView.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (!string.IsNullOrWhiteSpace(args.Uri)) webView.Navigate(args.Uri);
            };

            // Extensions commonly call window.close() from their action popup.
            webView.WindowCloseRequested += (_, _) => Close();

            webView.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess || _triedOptions) return;
                _triedOptions = true;
                try
                {
                    webView.Navigate($"chrome-extension://{_extensionId}/options.html");
                }
                catch (Exception ex)
                {
                    Log.Warn("Extension options fallback failed: " + ex.Message);
                }
            };

            webView.Navigate($"chrome-extension://{_extensionId}/popup.html");
        }
        catch (Exception ex)
        {
            Log.Error("Could not open extension popup", ex);
            Close();
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_controller is not null)
        {
            try
            {
                _controller.Bounds = ClientRectangle;
            }
            catch
            {
                // ignore
            }
        }
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        try
        {
            _controller?.Close();
        }
        catch
        {
            // ignore
        }

        _controller = null;
        base.OnFormClosing(e);
    }
}
