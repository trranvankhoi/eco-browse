using System.Diagnostics;
using System.Security.Cryptography;
using EcoBrowse.Core.Update;

namespace EcoBrowse.Core;

/// <summary>
/// Quản lý vòng đời cập nhật: tải bản exe mới, xác thực SHA256, chuẩn bị thay thế.
/// Bản exe đang chạy không thể ghi đè trực tiếp trên Windows, nên UpdateManager
/// chỉ tải về file tạm và tạo script batch để người dùng chọn khởi động lại và áp dụng.
/// </summary>
public sealed class UpdateManager : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private readonly string _currentExe;
    private readonly string _updateDir;

    public event Action<long, long>? DownloadProgressChanged;
    public event Action<string>? DownloadCompleted; // đường dẫn file mới đã xác thực
    public event Action<string>? DownloadFailed;

    public UpdateManager(string? currentExe = null, string? updateDir = null)
    {
        _currentExe = currentExe ?? Process.GetCurrentProcess().MainModule?.FileName
                      ?? AppContext.BaseDirectory;
        _updateDir = updateDir ?? Path.Combine(Path.GetTempPath(), "EcoBrowse-Update");
        Directory.CreateDirectory(_updateDir);
    }

    /// <summary>Tải bản cập nhật về file tạm và xác thực SHA256.</summary>
    public async Task DownloadUpdateAsync(UpdateInfo info, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(info.DownloadUrl))
            {
                DownloadFailed?.Invoke("URL tải xuống bị trống.");
                return;
            }

            var target = Path.Combine(_updateDir, "EcoBrowse.new.exe");
            using var response = await _http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var total = response.Content.Headers.ContentLength ?? -1L;
            using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var output = File.Create(target);
            var buffer = new byte[81920];
            long received = 0;

            int read;
            while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                await output.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                received += read;
                DownloadProgressChanged?.Invoke(received, total);
            }

            // Xác thực SHA256 nếu manifest cung cấp.
            if (!string.IsNullOrWhiteSpace(info.Sha256))
            {
                var hash = await ComputeSha256Async(target, ct).ConfigureAwait(false);
                if (!string.Equals(hash, info.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(target); } catch { }
                    DownloadFailed?.Invoke("Mã băm SHA256 không khớp — file có thể bị giả mạo hoặc hỏng.");
                    return;
                }
            }

            DownloadCompleted?.Invoke(target);
        }
        catch (OperationCanceledException)
        {
            // Người dùng hủy: không báo lỗi.
        }
        catch (Exception ex)
        {
            DownloadFailed?.Invoke(ex.Message);
        }
    }

    /// <summary>Tạo file batch tạm để thay thế exe cũ bằng bản mới và khởi động lại.</summary>
    public string PrepareApplyScript(string newExePath)
    {
        var batDir = _updateDir;
        var batPath = Path.Combine(batDir, "ApplyEcoBrowseUpdate.bat");

        // Khi chạy batch này, EcoBrowse.exe đã đóng. Chúng ta:
        // 1. Chờ đến khi tiến trình cũ thật sự thoát (để.File chưa bị khóa).
        // 2. Ghi đè exe cũ bằng bản mới.
        // 3. Khởi động lại exe mới.
        // arguments: %1 = PID cũ, %2 = file exe mới, %3 = exe cũ cần ghi đè.
        var lines = new[]
        {
            "@echo off",
            "setlocal",
            "echo Dang cap nhat EcoBrowse...",
            // Đợi tiến trình cũ thoát (tối đa 60 giây, kiểm tra mỗi 1 giây).
            "set PID=%~1",
            "set COUNT=0",
            ":wait",
            "tasklist /FI \"PID eq %PID%\" 2>nul | findstr /I \"%PID%\" >nul",
            "if not errorlevel 1 (",
            "  if %COUNT% geq 60 goto timeout",
            "  timeout /t 1 /nobreak >nul",
            "  set /a COUNT+=1",
            "  goto wait",
            ")",
            ":apply",
            "copy /Y \"%~2\" \"%~3\" >nul",
            "if errorlevel 1 goto fail",
            "start \"\" \"%~3\"",
            "goto end",
            ":timeout",
            "echo Khong the cho tien trinh cu thoat.",
            "goto end",
            ":fail",
            "echo Cap nhat that bai: khong ghi duoc file.",
            ":end",
            "del \"%~f0\" >nul 2>&1",
        };

        // Tham số: PID của tiến trình cũ, đường dẫn file mới, đường dẫn exe cũ.
        var pid = Process.GetCurrentProcess().Id;
        File.WriteAllText(batPath, string.Join(Environment.NewLine, lines));

        return batPath;
    }

    /// <summary>Chạy script áp dụng và thoát tiến trình hiện tại.</summary>
    public void ApplyAndExit(string batPath, string newExePath, string currentExePath, int pid)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = batPath,
                Arguments = $"\"{pid}\" \"{newExePath}\" \"{currentExePath}\"",
                UseShellExecute = true,
                Verb = "runas", // Yêu cầu admin nếu cần ghi đè exe trong Program Files.
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            Process.Start(psi);
        }
        catch
        {
            // Nếu không thể chạy với runas (không có admin), thử không xuống quyền.
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = batPath,
                    Arguments = $"\"{pid}\" \"{newExePath}\" \"{currentExePath}\"",
                    UseShellExecute = true,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                Process.Start(psi);
            }
            catch { /* best effort */ }
        }

        Environment.Exit(0);
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
    {
        using var sha = SHA256.Create();
        await using var stream = File.OpenRead(filePath);
        var hash = await sha.ComputeHashAsync(stream).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
