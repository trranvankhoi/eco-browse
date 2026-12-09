# Changelog

Mọi thay đổi đáng chú ý của EcoBrowse được ghi ở đây.
Định dạng dựa trên [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/),
phiên bản theo [Semantic Versioning](https://semver.org/lang/vi/).

## [1.2.0] — 2026-12-08

### Thêm mới
- **Kiểm tra cập nhật qua mạng** (tùy chọn, không chạy ngầm): menu ⋯ → "Kiểm tra cập nhật…", hoặc tự kiểm tra khi khởi động nếu bật `AutoUpdateEnabled`.
- `UpdateChecker` (pure logic) lấy manifest JSON từ `UpdateCheckUrl` và so sánh phiên bản theo semver.
- `UpdateManager` tải bản exe mới về file tạm, xác thực **SHA256**, rồi chuẩn bị script batch để khởi động lại và áp dụng.
- `ProgressForm` hiển thị tiến trình tải xuống.
- Cài đặt mới trong `ecobrowse.json`: `AutoUpdateEnabled`, `UpdateCheckUrl`, `UpdateChannel`, `IgnoredVersion`, `LastUpdateCheckUtc`.
- Menu ⋯ thêm "Tự kiểm tra cập nhật khi khởi động".

### Thay đổi
- `AppSettings` bổ sung các khóa cấu hình cập nhật.
- `MainForm` bổ sung menu và dialog thông báo cập nhật.

## [1.1.0] — 2026-12-07

### Thêm mới
- **Trang mặc định native `eco://newtab`** vẽ bằng WinForms/GDI+: logo, ô tìm kiếm,
  6 shortcut, dòng gợi ý và footer riêng tư. Không tải mạng, không tạo WebView2.
- **Lazy WebView2**: khởi động và mở tab mới ở trang native không tạo
  `BrowserEnvironment`, browser process hay GPU process.
- **Tự migrate `HomePage`**: bản cài cũ dùng đúng giá trị mặc định DuckDuckGo sẽ
  được chuyển sang `eco://newtab`; URL tuỳ chỉnh của người dùng được giữ nguyên.
- **Icon ứng dụng** nhiều kích thước (16–256 px) + metadata file exe
  (product, description, copyright, ngôn ngữ `vi-VN`).
- `CHANGELOG.md` và workflow GitHub Actions build/test/publish.

### Thay đổi
- `InternalPages` nhận diện `eco://newtab` trước danh sách scheme, không cho
  `eco:` lọt vào Chromium.
- Back/Forward/Reload/Stop/Find/DevTools chỉ tác động WebView đang thực sự hiển thị.
- Chuyển đổi giữa trang native và tab web không làm lẫn lịch sử; `eco://newtab`
  không trở thành một entry lịch sử của Chromium.
- Nút `Esc` ở trang native xoá ô tìm kiếm thay vì dừng tải.
- Phiên bản ứng dụng `1.0.0` → `1.1.0`.

### Kiểm thử
- 94/94 test logic pass (thêm test cho `eco://newtab`, chuẩn hoá URL và migration
  `HomePage`).
- Build `win-x64` thành công (framework-dependent + portable self-contained).

## [1.0.0] — 2026-12-07

### Thêm mới
- Giao diện Chrome-like: `Theme`, `Glyph` (icon vector), `Omnibox`, `TabStrip`,
  `FlatToolButton`.
- Thanh công cụ một hàng, tab bo tròn, favicon chữ cái, nút `+` cố định, cuộn tab.
- Bảo mật mặc định: chặn `data:`/`javascript:` ở top-level, chặn trang remote mở
  `file://`, chặn popup không có user gesture, permission Deny mặc định,
  tắt WebMessage/host object/accelerator, HTTPS-only, Strict tracking, WebRTC
  chỉ dùng public interface.
- WebView2 pool, suspend tab nền, LRU evict, deep sleep, adblock theo request.
- Cửa sổ riêng tư dùng profile tạm và settings riêng.
- Bản nhẹ ~1,2 MB và bản portable self-contained ~64 MB.

### Sửa lỗi
- Đóng tab luôn giải phóng WebView kể cả khi có lỗi.
- Chuẩn hoá địa chỉ IPv6 đúng.
- Đồng bộ lịch sử khi back/forward.

### Kiểm thử
- 83/83 test logic pass tại thời điểm phát hành 1.0.0.
