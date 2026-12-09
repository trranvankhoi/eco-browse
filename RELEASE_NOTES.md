# 🚀 EcoBrowse 1.2.0 — Phát hành

**Ngày phát hành:** 09/12/2026  
**Công nghệ:** .NET 8, WinForms, WebView2 (Edge Chromium)  
**Kiến trúc:** Portable self-contained, 1 file `.exe`, không cần cài .NET Desktop Runtime

---

## 📌 Tóm tắt

Phiên bản 1.2.0 là bản cập nhật lớn nhất kể khi ra mắt, tập trung vào **ba chủ đề**:

1. **Bảo mật & quyền riêng tư (Giai đoạn 2)** — kiểm soát quyền theo site, cảnh báo file nguy hiểm, cảnh báo chứng chỉ, chặn giao thức ngoại, xoá dữ liệu khi thoát, audit extension.
2. **Năng suất (Phase 3)** — `eco://settings`, bookmarks, lịch sử, tìm tab, công cụ tìm kiếm theo từ khóa, biểu tượng mới.
3. **Tự động cập nhật (tùy chọn)** — kiểm tra manifest JSON, tải + xác thực SHA256, áp dụng qua restart.

---

## ✨ Tính năng mới

### 🔒 Bảo mật & quyền riêng tư

| Tính năng | Mô tả |
|-----------|-------|
| **UI xin quyền theo site** | Khi website xin quyền nhạy cảm (camera, mic, vị trí, thông báo…), EcoBrowse hiển thị hộp thoại **Yes/No** (chỉ cho nguồn HTTPS). `ClipboardRead` giữ mặc định an toàn (HTTPS + thao tác của người dùng). |
| **Lưu quyết định quyền** | Lưu Allow/Deny theo `origin|quyền` vào `ecobrowse.json` (`SitePermissions`). Có nút **Xoá quyết định quyền đã lưu** trong menu Riêng tư & Bảo mật. |
| **Cảnh báo tải file nguy hiểm** | Trước khi tải các đuôi rủi ro (`.exe`, `.msi`, `.bat`, `.cmd`, `.ps1`, `.js`, `.vbs`, `.hta`, `.reg`, `.lnk`, `.iso`, `.jar`, `.dll`…), hiện cảnh báo cho phép hủy. Tuỳ chọn bật/tắt. |
| **Cảnh báo chứng chỉ rõ ràng** | Bắt sự kiện `ServerCertificateErrorDetected` từ WebView2. Hiển thị host, lỗi, chủ thể/ch cấp chứng chỉ, thời hạn hiệu lực; người dùng chọn **Tiếp tục** hoặc **Chặn**. |
| **Chặn external protocol lạ** | Chỉ cho phép `mailto:`/`tel:` mở ứng dụng ngoài sau khi người dùng xác nhận. Các scheme lạ bị chặn hoàn toàn trong WebView2. |
| **Clear-on-exit tuỳ chọn** | Bật/tắt xoá cache/cookies/history/storage khi đóng app (chỉ profile thường, không áp dụng cửa sổ riêng tư). |
| **Audit extension permission** | Extension Manager hiển thị tóm tắt quyền đọc từ `manifest.json` của từng extension. |

### ⚡ Năng suất (Phase 3)

| Tính năng | Mô tả |
|-----------|-------|
| **`eco://settings`** | Trang cài đặt native (WinForms, không WebView2): giao diện (Sáng/Tối/Hệ thống), riêng tư & bảo mật, hiệu năng & RAM, tìm kiếm & thanh địa chỉ, tải xuống, bảo trì, giới thiệu. |
| **Bookmarks + bookmarks bar** | Lưu bookmark dưới dạng JSON (`%LOCALAPPDATA%\EcoBrowse\Bookmarks\bookmarks.json`). Hiển thị dưới thanh địa chỉ, nút sao trên toolbar, phím tắt **Ctrl+D**, trang quản lý `eco://bookmarks`. |
| **History page** | Ghi nhận mọi truy cập web thành công (URL, tiêu đề, số lần xem, thời gian). Trang quản lý `eco://history` có tìm kiếm và mở lại trang. |
| **Công cụ tìm kiếm theo từ khóa** | Nhập `g từ khóa`, `ddg từ khóa`, `b từ khóa`, `sp từ khóa`, `bs từ khóa` trong thanh địa chỉ để tìm trên Google / DuckDuckGo / Bing / Startpage / Brave Search. |
| **Tab search `Ctrl+Shift+A`** | Mở form tìm tab, lọc theo tiêu đề/URL, chuyển tab nhanh. |
| **Biểu tượng mới** | Icon app vẽ lại theo kiểu Apple-style (leaf-sail trên nền squircle xanh gradient `#22C55E → #15803D`), ICO 7 kích thước (16→256 px), master 1024×1024. |

### 🔄 Cập nhật (tùy chọn, không chạy ngầm)

| Tính năng | Mô tả |
|-----------|-------|
| **Kiểm tra cập nhật thủ công** | Menu ⋯ → "Kiểm tra cập nhật…" |
| **Tự kiểm tra khi khởi động** | Tuỳ chọn bật/tắt (`AutoUpdateEnabled`), mặc định **tắt** để tôn trọng "không auto-update ngầm". Giới hạn 1 lần/24 giờ. |
| **Xác thực SHA256** | Sau khi tải exe mới, băm file và so sánh với manifest trước khi áp dụng. |
| **Áp dụng qua restart** | Tạo script batch, đợi tiến trình cũ thoát, ghi đè exe, khởi động lại. |

---

## 🛠️ Công cụ đi kèm

| Công cụ | Mô tả |
|---------|-------|
| **EcoBrowse.PasswordTool** | CLI nhập/xuất mật khẩu CSV định dạng Chromium/Cốc Cốc (`name,url,username,password,note`). Hỗ trợ import vào store JSON của EcoBrowse. |

---

## 📦 Bản distribusi

| Bản | Kích thước | Ghi chú |
|-----|------------|---------|
| `EcoBrowse.exe` (framework-dependent) | ~1,2 MB | Cần cài .NET 8 Desktop Runtime |
| `dist/portable/EcoBrowse.exe` (self-contained) | ~100–140 MB | **Không cần cài .NET**, chỉ cần double-click |

---

## 🔧 Cách cấu hình cập nhật (nếu muốn dùng)

1. Mở `eco://settings` → mục **Cập nhật**.
2. Bấm nút mở `ecobrowse.json`, sửa `UpdateCheckUrl` trỏ đến file manifest JSON bạn tự host.
3. Bật "Tự kiểm tra cập nhật khi khởi động" nếu cần.

Ví dụ manifest JSON:
```json
{
  "version": "1.2.0",
  "name": "EcoBrowse 1.2.0",
  "download_url": "https://mymanifest.example.com/ecobrowse/dist/portable/EcoBrowse.exe",
  "sha256": "a1b2c3d4e5f6...",
  "body": "• Thêm bookmarks & lịch sử\n• Cảnh báo file nguy hiểm\n• Icon mới",
  "mandatory": false,
  "published_at": "2026-12-09T10:00:00Z",
  "channel": "stable"
}
```

---

## 🧪 Kiểm thử

- **Build:** `win-x64` Release thành công (0 lỗi, cảnh báo `MSB3277` WindowsBase cũ không ảnh hưởng).
- **Test logic:** **94/94 pass** (chạy trên Linux, không cần Windows).
- **Giao diện Windows:** Chưa smoke test thực tế vì môi trường phát triển là Linux headless. Khuyến khích người dùng Windows kiểm tra và báo lỗi.

---

## ⚠️ Lưu ý

- Bản portable lưu dữ liệu tại `%LOCALAPPDATA%\EcoBrowse` (settings, profile, cache, bookmarks, lịch sử, mật khẩu).
- Tính năng auto-update **mặc định tắt**. Nếu bật, bạn cần tự host manifest JSON theo schema trên.
- Mật khẩu hiện lưu dưới dạng JSON chưa mã hoá DPAPI (nâng cấp mã hoá được lên kế hoạch cho phiên bản sau).
- DNS-over-HTTPS tuỳ chọn trực tiếp chưa khả thi trên API WebView2 hiện tại; ứng dụng tuân theo cài đặt DNS của hệ thống/Edge.

---

## 🙏 Cảm ơn

Cảm ơn các bạn đã thử nghiệm và đóng góp ý kiến. EcoBrowse vẫn đang phát triển — hãy báo lỗi hoặc đề xuất tính năng qua GitHub Issues.
