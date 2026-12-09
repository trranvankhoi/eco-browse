using System.Text.Json.Serialization;

namespace EcoBrowse.Core.Update;

/// <summary>
/// Thông tin phiên bản mới lấy từ máy chủ cập nhật (manifest JSON).
/// Không phụ thuộc WinForms/WebView2, để có thể kiểm tra trên mọi OS.
/// </summary>
public sealed class UpdateInfo
{
    /// <summary>Phiên bản mới (ví dụ "1.2.0").</summary>
    [JsonPropertyName("version")]
    public string Version { get; set; } = "";

    /// <summary>Tên hiển thị (ví dụ "EcoBrowse 1.2.0").</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>URL trực tiếp đến file EcoBrowse.exe portable mới.</summary>
    [JsonPropertyName("download_url")]
    public string DownloadUrl { get; set; } = "";

    /// <summary>SHA256 của file exe (hex lowercase), dùng để xác thực sau khi tải.</summary>
    [JsonPropertyName("sha256")]
    public string? Sha256 { get; set; }

    /// <summary>Ghi chú phát hành (hiển thị trong dialog thông báo).</summary>
    [JsonPropertyName("body")]
    public string Body { get; set; } = "";

    /// <summary>Nếu true, khuyến khích cập nhật ngay (bảo mật lỗiCritical).</summary>
    [JsonPropertyName("mandatory")]
    public bool Mandatory { get; set; }

    /// <summary>Thời điểm phát hành (UTC).</summary>
    [JsonPropertyName("published_at")]
    public DateTime PublishedAt { get; set; }

    /// <summary>Kênh: "stable" | "beta" | "dev".</summary>
    [JsonPropertyName("channel")]
    public string Channel { get; set; } = "stable";
}
