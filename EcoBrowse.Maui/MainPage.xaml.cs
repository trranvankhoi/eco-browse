using EcoBrowse.Maui.Services;

namespace EcoBrowse.Maui;

public partial class MainPage : ContentPage
{
    private readonly WebViewService _webViewService;
    private readonly AdBlockService _adBlockService;
    private string _currentUrl = "eco://newtab";

    public MainPage(WebViewService webViewService, AdBlockService adBlockService)
    {
        InitializeComponent();
        _webViewService = webViewService;
        _adBlockService = adBlockService;

        // Gán WebView cho service
        _webViewService.Initialize(MainWebView);

        // Load trang mới mặc định
        LoadUrl("eco://newtab");
    }

    private void LoadUrl(string url)
    {
        _currentUrl = url;
        TabUrlLabel.Text = url;
        OmniboxEntry.Text = url;

        if (url.StartsWith("eco://", StringComparison.OrdinalIgnoreCase))
        {
            LoadInternalPage(url);
        }
        else
        {
            MainWebView.Source = url;
        }
    }

    private void LoadInternalPage(string page)
    {
        // Trang nội dung đơn giản hiển thị bằng HTML
        var html = page switch
        {
            "eco://newtab" => NewTabHtml(),
            "eco://settings" => SettingsHtml(),
            _ => $"<html><body><h1>{page}</h1><p>Trang nội bộ chưa hỗ trợ.</p></body></html>"
        };
        MainWebView.Source = html;
    }

    private static string NewTabHtml() => @"
<!DOCTYPE html>
<html><head><meta charset='utf-8'><style>
body{font-family:sans-serif;background:#f1f3f4;color:#202124;padding:20px}
h1{color:#1a73e8} input{padding:8px;width:80%;font-size:16px}
button{padding:8px 16px;background:#1a73e8;color:white;border:none;border-radius:4px}
</style></head><body>
<h1>EcoBrowse</h1>
<p>Trình duyệt tối giản cho Android</p>
<input type='text' placeholder='Nhập URL hoặc tìm kiếm' />
<button onclick='alert(""Chức năng đang phát triển"")'>Tìm kiếm</button>
</body></html>";

    private static string SettingsHtml() => @"
<!DOCTYPE html>
<html><head><meta charset='utf-8'><style>
body{font-family:sans-serif;background:#f1f3f4;color:#202124;padding:20px}
h1{color:#1a73e8} .setting{padding:12px;border-bottom:1px solid #dadce0}
</style></head><body>
<h1>Cài đặt</h1>
<div class='setting'><strong>Chặn quảng cáo:</strong> Bật</div>
<div class='setting'><strong>Tiết kiệm dữ liệu:</strong> Tắt</div>
<div class='setting'><strong>Chế độ riêng tư:</strong> Mặc định</div>
</body></html>";

    private void OnBackClicked(object sender, EventArgs e)
    {
        if (MainWebView.CanGoBack)
            MainWebView.GoBack();
    }

    private void OnForwardClicked(object sender, EventArgs e)
    {
        if (MainWebView.CanGoForward)
            MainWebView.GoForward();
    }

    private void OnReloadClicked(object sender, EventArgs e)
    {
        MainWebView.Reload();
    }

    private void OnCloseTabClicked(object sender, EventArgs e)
    {
        LoadUrl("eco://newtab");
    }

    private void OnMenuClicked(object sender, EventArgs e)
    {
        // TODO: Hiển thị menu cài đặt
    }

    private void OnOmniboxCompleted(object sender, EventArgs e)
    {
        var input = OmniboxEntry.Text;
        if (!string.IsNullOrWhiteSpace(input))
        {
            // Nếu không phải URL đầy đủ, coi là tìm kiếm
            var url = input.Contains("://") || input.Contains(".")
                ? input
                : $"https://duckduckgo.com/?q={Uri.EscapeDataString(input)}";
            LoadUrl(url);
        }
    }

    private void OnWebViewNavigating(object sender, WebNavigatingEventArgs e)
    {
        // AdBlock: chặn request quảng cáo (đơn giản hóa)
        if (_adBlockService.ShouldBlock(e.Url))
        {
            e.Cancel = true;
        }
    }

    private void OnWebViewNavigated(object sender, WebNavigatedEventArgs e)
    {
        _currentUrl = e.Url;
        TabUrlLabel.Text = e.Url;
        OmniboxEntry.Text = e.Url;
    }
}
