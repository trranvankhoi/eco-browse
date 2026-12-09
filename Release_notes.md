# EcoBrowse v1.2.0 - Release Notes

**Release Date:** 2026-12-08

## 🎉 Bản cập nhật chính

EcoBrowse 1.2.0 chính thức phát hành với các cải tiến và tính năng mới:

### Tính năng mới
- **Kiểm tra cập nhật qua mạng** (tùy chọn, không chạy ngầm): menu ⋯ → "Kiểm tra cập nhật…", hoặc tự kiểm tra khi khởi động nếu bật `AutoUpdateEnabled`.
- `UpdateChecker` (pure logic) lấy manifest JSON từ `UpdateCheckUrl` và so sánh phiên bản theo semver.
- `UpdateManager` tải bản exe mới về file tạm, xác thực **SHA256**, rồi chuẩn bị script batch để khởi động lại và áp dụng.
- `ProgressForm` hiển thị tiến trình tải xuống.
- Cài đặt mới trong `ecobrowse.json`: `AutoUpdateEnabled`, `UpdateCheckUrl`, `UpdateChannel`, `IgnoredVersion`, `LastUpdateCheckUtc`.
- Menu ⋯ thêm "Tự kiểm tra cập nhật khi khởi động".

### Thay đổi
- `AppSettings` bổ sung các khóa cấu hình cập nhật.
- `MainForm` bổ sung menu và dialog thông báo cập nhật.
- Cập nhật README.md, plan.md, CHANGELOG.md theo trạng thái mới.

### Kiểm thử
- `dotnet build win-x64 Release`: OK (0 error, warning MSB3277 cũ).
- `dotnet test logic`: 94/94 pass.

---

## 📦 Bản phân phối

| Bản phát hành | Kích thước | Yêu cầu |
|---|---|---|
| `EcoBrowse.exe` (framework-dependent) | ~1,2 MB | .NET 8 Desktop Runtime |
| `EcoBrowse-portable-win-x64.exe` (self-contained) | ~64 MB | Không cần cài .NET |
| `EcoBrowse-portable-win-x64.zip` | ~59 MB | Package cài đặt di động |

## 🚀 Cách chạy

### Bản portable (khuyến nghị)
1. Mở thư mục `dist\portable\`.
2. Double-click **`EcoBrowse.exe``.
3. Không cần PowerShell, không cần `dotnet run`, không cần cài SDK.

### Bản cài đặt
1. Cần [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).
2. WebView2 Runtime — có sẵn trên Windows 10/11. Nếu thiếu: `winget install Microsoft.EdgeWebView2Runtime`.

## 📝 Ghi chú phát hành

- **Tính năng mới trong 1.2.0**: Kiểm tra cập nhật qua mạng (tùy chọn).
- Không telemetry, không auto-update, không tài khoản.
- Dữ liệu nằm trong `%LOCALAPPDATA%\EcoBrowse`.
- Bản exe chưa ký số: SmartScreen có thể cảnh báo → *More info → Run anyway*.
- Giao diện chưa test trên Windows thật (môi trường phát triển Linux headless).

---

## 🔗 Liên hệ
- GitHub: [trranvankhoi/eco-browse](https://github.com/trranvankhoi/eco-browse)
- CHANGELOG: Xem chi tiết thay đổi từng版本 tại `CHANGELOG.md`.

# Phân phối cũ: EcoBrowse v1.1.0

Như đã đưa ra ở Release v1.1.0, bản này vẫn có sẵn nhưng đã được cập nhật cấu hình và các bản vá nhẹ. Nếu bạn chưa upgrade, v1.1.0 vẫn hoạt động tốt với các tính năng ban đầu.
