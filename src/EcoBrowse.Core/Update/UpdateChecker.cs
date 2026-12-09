using System.Text.Json;
using EcoBrowse.Core.Settings;

namespace EcoBrowse.Core.Update;

/// <summary>
/// Kiểm tra xem có phiên bản mới hơn đang chạy hay không.
/// Chỉ đọc manifest JSON từ máy chủ, không tự tải về exe.
/// </summary>
public sealed class UpdateChecker
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _http;
    private readonly string _checkUrl;

    public UpdateChecker(string checkUrl, HttpClient? http = null)
    {
        _checkUrl = checkUrl;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    /// <summary>
    /// Lấy manifest từ máy chủ và so sánh với phiên bản hiện tại.
    /// Trả về null nếu không có mạng, manifest hỏng, hoặc chưa có phiên bản mới.
    /// </summary>
    public async Task<UpdateInfo?> CheckForUpdateAsync(
        string currentVersion,
        string channel = "stable",
        CancellationToken ct = default)
    {
        try
        {
            var url = _checkUrl.Contains("?")
                ? _checkUrl + $"&channel={Uri.EscapeDataString(channel)}"
                : _checkUrl + $"?channel={Uri.EscapeDataString(channel)}";

            using var response = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            var info = JsonSerializer.Deserialize<UpdateInfo>(json, JsonOptions);
            if (info is null || string.IsNullOrWhiteSpace(info.Version))
            {
                return null;
            }

            // Chỉ thông báo khi kênh phù hợp và phiên bản mới hơn thật sự.
            if (!string.Equals(info.Channel, channel, StringComparison.OrdinalIgnoreCase) &&
                info.Channel != "stable")
            {
                return null;
            }

            if (IsNewerThan(info.Version, currentVersion))
            {
                return info;
            }

            return null;
        }
        catch
        {
        // Lỗi mạng/JSON không được làm gián đoạn trình duyệt.
        return null;
        }
    }

    /// <summary>So sánh đơn giản theo semver-major.minor.patch (bỏ qua pré-release).</summary>
    public static bool IsNewerThan(string candidate, string current)
    {
        if (!Version.TryParse(candidate, out var cVer) ||
            !Version.TryParse(current, out var curVer))
        {
            // Fallback so sánh chuỗi nếu không parse được.
            return !string.Equals(candidate, current, StringComparison.Ordinal);
        }

        return cVer > curVer;
    }
}
