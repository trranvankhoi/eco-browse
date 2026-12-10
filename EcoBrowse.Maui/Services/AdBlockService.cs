using System.Text;

namespace EcoBrowse.Maui.Services;

/// <summary>
/// AdBlock đơn giản cho Android: chặn request theo danh sách host.
/// Có thể tích sâu hơn với EcoBrowse.Core.AdBlock.HostBlockList sau.
/// </summary>
public sealed class AdBlockService
{
    private readonly HashSet<string> _blockedHosts = new(StringComparer.OrdinalIgnoreCase);
    private bool _enabled = true;

    public AdBlockService()
    {
        // Danh sách mặc định (có thể load từ file assets sau)
        AddDefaultHosts();
    }

    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    public int Count => _blockedHosts.Count;

    public bool ShouldBlock(string? url)
    {
        if (!_enabled || string.IsNullOrWhiteSpace(url)) return false;

        try
        {
            var uri = new Uri(url);
            var host = uri.Host;
            if (_blockedHosts.Contains(host)) return true;

            // Kiểm tra suffix matching (ví dụ: ads.example.com khớp example.com)
            var dotIndex = host.IndexOf('.');
            while (dotIndex >= 0 && dotIndex < host.Length - 1)
            {
                var suffix = host[(dotIndex + 1)..];
                if (_blockedHosts.Contains(suffix)) return true;
                dotIndex = host.IndexOf('.', dotIndex + 1);
            }
        }
        catch
        {
            // URL không hợp lệ, không chặn
        }

        return false;
    }

    public void AddHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host)) return;
        _blockedHosts.Add(host.Trim().ToLowerInvariant());
    }

    public void Clear() => _blockedHosts.Clear();

    private void AddDefaultHosts()
    {
        // Một số host quảng cáo phổ biến (ví dụ)
        AddHost("doubleclick.net");
        AddHost("googlesyndication.com");
        AddHost("googleadservices.com");
        AddHost("facebook.com/tr");
        AddHost("analytics.google.com");
    }
}
