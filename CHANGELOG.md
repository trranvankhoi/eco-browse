# Changelog

Mọi thay đổi đáng chú ý của EcoBrowse được ghi ở đây.
Định dạng dựa trên [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/),
phiên bản theo [Semantic Versioning](https://semver.org/lang/vi/).

## [1.4.2] — 2026-12-10

### Tính năng tập trung vào Settings (eco://settings)
- Thêm các mục cài đặt mới vào SettingsPage: Vertical tabs, Reader mode, Cosmetic adblock, Per-site adblock, Media controls, DNS-over-HTTPS, Custom title bar.
- Thêm dialog "Chặn quảng cáo theo từng site" trong Settings (PerSiteAdBlock editor).
- Thêm nút "Chụp màn hình trang" trong Settings.
- Đồng bộ trạng thái nút toolbar với settings khi khởi tạo và khi lưu.
- Thêm `SyncToolbarWithSettings()` để cập nhật UI ngay khi thay đổi cài đặt.

### Sửa lỗi
- Sửa `SettingsPage.OnPaint`: thêm try-catch để vẽ lại thông báo lỗi thay vì crash khi render lỗi.
- Sửa `SettingsPage` PerSiteAdBlock item: dùng đúng constructor `Button` thay vì nhầm thành `Enum`.
- Sửa `MainForm.ShowPerSiteAdBlockEditor`: không dùng `Microsoft.VisualBasic.Interaction.InputBox` (thiếu reference), thay bằng dialog `ShowInputDialog` tự viết.

### Build
- Clean build: 0 error trên mọi project (Core, Core.Tests, App, Tools).
- Test logic: 94/94 pass.

## [1.4.1] — 2026-12-09

### Sửa lỗi crash (theo log thực tế trên Windows)
- `NullReferenceException` tại `MainForm.WireEvents()`: `_bookmarkButton`, `_historyStore`, `_historyPage` chưa khởi tạo trong constructor → đã khởi tạo đầy đủ.
- `ObjectDisposedException: ContextMenuStrip`: menu bị dispose trong khi đang xử lý click (TabStrip overflow, tab context menu, main menu, extension menu, WebView2 context menu) → đã dùng `BeginInvoke` + kiểm tra `IsDisposed` trước khi dispose tất cả 5 chỗ.
- `InvalidOperationException` / `COMException 0x8007139F`: `CoreWebView2Profile` đã bị disposed khi truy cập extension sau deep sleep → đã thêm `IsProfileDisposed()` helper và try-catch trong `ExtensionManager.LoadAsync/InstallFromFolderAsync/SetEnabledAsync/RemoveAsync`.
- `Log.Warn` chỉ nhận 1 argument (không phải 2) → đã sửa tất cả 4 chỗ.
- `CoreWebView2Extension` type không tồn tại trong WebView2 1.0.4370.26 → đã dùng `dynamic` thay thế.

### Build
- Clean build: 0 error trên mọi project.
- Test logic: 94/94 pass.

## [1.4.0] — 2026-12-09

### Tối ưu RAM / CPU (giảm tiêu thụ bộ nhớ)
- `MaxLiveViews` mặc định: 5 → 3 (ít WebView sống hơn).
- `MemoryBudgetMB` mặc định: 900 → 600 MB (ngụn sách RAM chặt hơn).
- `IdleLowMemoryAfterSeconds` mặc định: 60 → 30s (Chromium hạ memory target sớm hơn).
- `DeepSleepAfterMinutes` mặc định: 5 → 3p (đóng tất cả controller sớm hơn khi ẩn).
- Thêm `AggressiveMemoryMode`: evict tất cả tab nền khi mất focus, giữ RAM thấp.
- Thêm `CollectGcOnWake`: gọi `GC.Collect` sau khi tỉnh từ deep sleep.
- `WebViewPool.EvictAllBackgroundAsync()`: đóng mọi tab nền, giữ tab active.
- `MemoryGovernor`: chế độ aggressive-force low target khi backgrounded.
- `MainForm`: governor timer 3s → 2s (phản ứng nhanh hơn); `GC.Collect` sau deep sleep.
- `BrowserEnvironment`: thêm `--media-cache-size=10MB`, `--disable-dev-shm-usage` để giới hạn cache & shared memory.

### Sửa lỗi
- Sửa `_verticalTabStrip` chưa gán vào layout (`BuildLayout`).
- Sửa `VerticalTabStrip.Dock` (bỏ `Fill`, tránh stretch sai).
- Sửa trùng định nghĩa `AggressiveMemoryMode` trong `AppSettings`.

## [1.3.0] — 2026-12-09

### Thêm mới
- **Tab dọc (vertical tabs)**: bật/tắt từ menu ⋯, tab sắp xếp theo cột bên trái, cuộn dọc, giữ ghim/đóng.
- **Chế độ đọc sạch (reader mode)**: inject CSS ẩn phần phụ, nhấn mạnh bài viết, nhấn Esc để thoát.
- **Chụp màn hình trang**: chụp khu vực chứa WebView và lưu PNG vào thư mục Downloads.
- **Mã QR chia sẻ**: vẽ mã QR từ URL trang hiện tại để quét nhanh bằng điện thoại.
- **In trang**: gọi `window.print()` qua JavaScript.
- **Lọc phần tử quảng cáo (CSS cosmetic)**: ẩn các phần tử khớp selector danh sách mặc định + tùy chỉnh.
- **Chặn quảng cáo theo từng site**: `PerSiteAdBlock` trong `ecobrowse.json` (allow/block per host).
- **Điều khiển phát nội dung (media)**: play/pause/dừng tất cả audio/video trên trang.
- **Tiêu đề cửa sổ tùy chỉnh**: cờ `CustomTitleBar` (khi không fullscreen).
- **DNS-over-HTTPS tuỳ chọn**: cờ `DnsOverHttps` lưu ý trong `ecobrowse.json` (WebView2 dùng theo hệ thống).

### Thay đổi
- `AppSettings` bổ sung: `VerticalTabs`, `ReaderMode`, `CosmeticAdBlock`, `PerSiteAdBlock`, `MediaControls`, `CustomTitleBar`, `DnsOverHttps`.
- `MainForm` bổ sung nút reader mode, chụp màn hình, điều khiển media, tab dọc vào toolbar và menu ⋯.
- `VerticalTabStrip` mới: thanh tab dọc owner-drawn, tương thích theme sáng/tối.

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
