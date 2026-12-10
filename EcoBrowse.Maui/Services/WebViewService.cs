using Microsoft.Maui.Controls;

namespace EcoBrowse.Maui.Services;

public sealed class WebViewService
{
    private WebView? _webView;

    public void Initialize(WebView webView)
    {
        _webView = webView;
    }

    public void Navigate(string url)
    {
        if (_webView is null) return;
        _webView.Source = url;
    }

    public void Reload()
    {
        if (_webView is null) return;
        _webView.Reload();
    }

    public void GoBack()
    {
        if (_webView is null) return;
        _webView.GoBack();
    }

    public void GoForward()
    {
        if (_webView is null) return;
        _webView.GoForward();
    }

    public string? CurrentUrl => _webView?.Source?.ToString();
}
