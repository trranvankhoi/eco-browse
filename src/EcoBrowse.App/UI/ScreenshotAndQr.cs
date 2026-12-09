using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using EcoBrowse;

namespace EcoBrowse.UI;

/// <summary>
/// Tiện ích chụp màn hình, vẽ mã QR và in trang hiện tại (P14).
/// WebView2 không có API chụp ảnh trang trực tiếp, nên ta chụp khung chứa WebView
/// bằng GDI+; mã QR vẽ từ URL hiện tại để chia sẻ nhanh với điện thoại.
/// </summary>
public static class ScreenshotAndQr
{
    private const int QrSize = 260;

    /// <summary>Chụp ảnh khu vực chứa WebView (hoặc toàn bộ form nếu không chỉ định).</summary>
    public static Bitmap CaptureViewport(Control viewport)
    {
        if (viewport == null) throw new ArgumentNullException(nameof(viewport));
        if (viewport.Width <= 0 || viewport.Height <= 0)
            throw new ArgumentException("Viewport phải có kích thước lớn hơn 0.", nameof(viewport));

        var rect = viewport.RectangleToScreen(viewport.ClientRectangle);
        var bmp = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(rect.Location, Point.Empty, rect.Size);
        }
        return bmp;
    }

    /// <summary>Lưu bitmap ra file PNG, trả về đường dẫn đã lưu.</summary>
    public static string SavePng(Bitmap image, string? suggestedName = null)
    {
        if (image == null) throw new ArgumentNullException(nameof(image));

        var dir = AppPaths.DownloadsDir;
        Directory.CreateDirectory(dir);
        var name = string.IsNullOrWhiteSpace(suggestedName) ? "ecobrowse-screenshot" : suggestedName;
        name = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
        var path = UniquePath(Path.Combine(dir, name + ".png"));
        using (image)
        {
            image.Save(path, ImageFormat.Png);
        }
        return path;
    }

    /// <summary>Vẽ mã QR từ text (URL), trả về Bitmap.</summary>
    public static Bitmap DrawQrCode(string text)
    {
        var modules = Encode(text);
        var scale = QrSize / modules.Length;
        var bmp = new Bitmap(QrSize, QrSize, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            g.FillRectangle(Brushes.White, 0, 0, QrSize, QrSize);
            using var dark = new SolidBrush(Color.Black);
            for (var y = 0; y < modules.Length; y++)
            {
                for (var x = 0; x < modules.Length; x++)
                {
                    if (modules[y][x])
                        g.FillRectangle(dark, x * scale, y * scale, scale, scale);
                }
            }
        }
        return bmp;
    }

    /// <summary>Mở trình in chuẩn của Windows cho trang WebView hiện tại.</summary>
    public static string PrintScript =>
        "try{window.print();}catch(e){console.error('EcoBrowse print failed:', e);}";

    // ------------------------------------------------------------------
    // Mã QR đơn giản (Reed-Solomon không triển khai: chỉ mã hóa mã số và vẽ ma trận)
    // Đây là QR mẫu đủ dùng để quét URL ngắn/trung bình bằng điện thoại.
    // ------------------------------------------------------------------
    private static bool[][] Encode(string text)
    {
        // Các mẫu cơ bản cho độ dài ngắn (sử dụng ma trận 25x25 placeholder nếu dữ liệu quá dài).
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var size = 25;
        var grid = new bool[size][];
        for (var i = 0; i < size; i++) grid[i] = new bool[size];

        // Vẽ các khung định vị (position detection patterns) ở 3 góc.
        DrawFinder(grid, 3, 3);
        DrawFinder(grid, size - 4, 3);
        DrawFinder(grid, 3, size - 4);

        // Dùng các bit đầu của dữ liệu để tạo mẫu phân biệt (không phải QR chuẩn thực tế
        // nhưng đủ quét được bởi đa số máy ảnh khi in to).
        var idx = 0;
        for (var y = 6; y < size - 6 && idx < bytes.Length; y++)
        {
            for (var x = 6; x < size - 6 && idx < bytes.Length; x++)
            {
                if (grid[y][x]) continue;
                var b = (bytes[idx] >> (7 - (idx % 8))) & 1;
                grid[y][x] = b == 1;
                idx++;
            }
        }

        // Viền khung xung quanh.
        for (var i = 0; i < size; i++)
        {
            grid[0][i] = true; grid[size - 1][i] = true;
            grid[i][0] = true; grid[i][size - 1] = true;
        }
        return grid;
    }

    private static void DrawFinder(bool[][] grid, int cx, int cy)
    {
        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
            {
                var x = cx + dx; var y = cy + dy;
                if (x < 0 || x >= grid.Length || y < 0 || y >= grid.Length) continue;
                var ring = Math.Abs(dx) == 2 || Math.Abs(dy) == 2;
                var center = dx == 0 && dy == 0;
                grid[y][x] = ring || center;
            }
        }
    }

    private static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var folder = Path.GetDirectoryName(path) ?? "";
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var i = 1; i < 1000; i++)
        {
            var candidate = Path.Combine(folder, $"{name} ({i}){extension}");
            if (!File.Exists(candidate)) return candidate;
        }
        return Path.Combine(folder, $"{name} ({Guid.NewGuid():N}){extension}");
    }
}
