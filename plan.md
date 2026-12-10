# EcoBrowse — Kế hoạch cập nhật & phát triển

> Tài liệu này tổng hợp: giới thiệu dự án, hiện trạng, những gì đã làm, những gì đang chuẩn bị,
> toàn bộ đề xuất phát triển tiếp theo và tiêu chí để bạn phê duyệt.
>
> Trạng thái: **chờ duyệt** — chưa triển khai các mục trong phần "Đề xuất phát triển".
> Ngày lập: 2026-12-07

---

## 1. Giới thiệu dự án

**EcoBrowse** là trình duyệt Windows tối giản, xây dựng bằng C# WinForms + WebView2 (Edge Chromium).
Mục tiêu không phải thay thế Chrome/Edge về tính năng, mà là:

- **Ít RAM – ít CPU** hơn trình duyệt thông thường.
- **An toàn mặc định**: chặn quảng cáo/tracker, hạn chế quyền, chặn giao thức nguy hiểm.
- **Không telemetry, không tài khoản, không auto-update ngầm**.
- **Giao diện giống Chrome nhưng gọn hơn**: tab bo tròn, omnibox, toolbar một hàng.
- **Không cần terminal**: bản portable self-contained chỉ cần double-click.

### Đối tượng người dùng

| Nhóm | Nhu cầu |
|---|---|
| Người dùng máy yếu / RAM thấp | Duyệt web nhẹ, ít tab, không lag |
| Người dùng quan tâm riêng tư | Không telemetry, chặn tracker, xoá dữ liệu dễ |
| Lập trình viên / IT | Portable, không cài đặt, kiểm soát cấu hình |
| Người dùng phổ thông | Giao diện quen thuộc kiểu Chrome, không học lại |

### Điểm khác biệt cốt lõi

1. **WebView2 pool**: tối đa 5 WebView sống, tab nền bị suspend/evict.
2. **Adblock ở tầng request**: request bị huỷ thật, không chỉ ẩn.
3. **Deep sleep**: cửa sổ ẩn lâu thì đóng hết controller.
4. **Bảo mật mặc định**: permission Deny, chặn `data:`/`javascript:`/popup tự động.
5. **Phân phối portable**: một file `.exe`, không cần cài .NET.

### Thông điệp giới thiệu ngắn

> “Một trình duyệt nhẹ như Notepad, an toàn như chế độ riêng tư, và quen như Chrome —
> chỉ cần double-click, không cần cài đặt.”

---

## 2. Hiện trạng dự án

### Phase 3 — Năng suất (đã implement phần lớn)

| Việc | Trạng thái |
|---|---|
| `eco://settings` | ✅ Đã làm — UI cài đặt đầy đủ (giao diện, riêng tư, hiệu năng, tìm kiếm, tải xuống, bảo trì) |
| `eco://newtab` | ✅ Đã có từ trước |
| Bookmarks + bookmarks bar | ✅ Đã làm — JSON store, bar dưới omnibox, trang quản lý, Ctrl+D, nút sao toolbar |
| History page | ✅ Đã làm — JSON store, trang xem lịch sử, ghi nhận mỗi truy cập |
| Multi-window session | ✅ Đã có — lưu session khi đóng, khôi phục khi mở |
| Download manager | ✅ Đã có — tracker cơ bản, có thể nâng cấp sau |
| Search engine keyword | ✅ Đã làm — `g`, `ddg`, `b`, `sp`, `bs` + dropdown trong settings |
| Tab search `Ctrl+Shift+A` | ✅ Đã làm — form tìm và chuyển tab |
| Screenshot / QR share | ⏳ Chưa làm |
| Print | ⏳ Chưa làm |

### Phase 4 — Adblock & extension

| Việc | Trạng thái |
|---|---|
| Per-site adblock toggle | ✅ Đã làm (`PerSiteAdBlock` trong `ecobrowse.json`) |
| Cosmetic filtering | ✅ Đã làm (`CosmeticAdBlock`, inject CSS ẩn phần tử) |
| Import blocklist từ file | ✅ Đã có (`HostBlockList.LoadFile`) |
| Extension manager nâng cao | ✅ Đã làm (enable/disable, quản lý từ menu) |
| Userscript manager UI | ⏳ Chưa làm (có UserscriptIndex) |
| Extension updater | ⏳ Chưa làm |

### Phase 5 — Phân phối & phát hành

| Việc | Trạng thái |
|---|---|
| App icon + metadata | ✅ Đã làm — icon mới 7 kích thước (16→256), master 1024 |
| Installer per-user | ⏳ Chưa làm |
| Portable mode thật | ✅ Đã có (self-contained, settings cạnh exe) |
| Ký số code signing | ⏳ Chưa làm (cần chứng chỉ) |
| CI/CD GitHub Actions | ✅ Đã có |
| Release notes + checksum | ⏳ Chưa làm |
| “Check for updates” thủ công | ✅ Đã có (UpdateChecker/UpdateManager)

| Hạng mục | Trạng thái |
|---|---|
| Nền tảng | .NET 8, WinForms, WebView2 1.0.4370.26 |
| Môi trường build | .NET 8 SDK 8.0.428 tại `/overlays/dotnet` |
| Build | `win-x64` thành công (framework-dependent + self-contained), 0 error |
| Test logic | **94/94 pass** |
| Bản nhẹ | `dist/EcoBrowse.exe` ~1,2 MB (cần .NET 8 Desktop Runtime) |
| Bản portable | `dist/portable/EcoBrowse.exe` ~64 MB (không cần cài .NET) |
| Bản đóng gói | `dist/EcoBrowse-portable-win-x64.zip` ~59 MB |
| Kiểm thử giao diện | **Chưa chạy trên Windows thật** (môi trường phát triển Linux headless) |
| Version | 1.4.1 |
| Git | Chưa có repository chính thức |
| Tối ưu RAM | MaxLiveViews=3, MemoryBudgetMB=600, IdleLow=30s, DeepSleep=3p, AggressiveMemoryMode, media-cache-size, disable-dev-shm-usage |

### Kiến trúc hiện tại

```text
src/EcoBrowse.Core/          logic thuần, test trên mọi OS
  AdBlock/                   blocklist, suffix matching
  Extensions/                CRX installer, manifest
  Memory/                    MemoryGovernor
  Navigation/                UrlNormalizer
  Settings/                  AppSettings, SettingsStore
  Tabs/                      TabManager, Tab, history

src/EcoBrowse.App/           WinForms + WebView2
  Core/                      BrowserEnvironment, WebViewPool, ExtensionManager,
                             DownloadTracker, ProcessTree
  Core/Extensions/           CrxInstaller
  UI/                        MainForm, TabStrip, Omnibox, Glyph,
                             FlatToolButton, Theme, các form phụ

assets/blocklist.txt         ~20k host chặn quảng cáo
tools/build.ps1              test + build/publish
tools/bench.ps1              đo RAM/CPU
dist/                        bản build sẵn
```

---

## 3. Mục tiêu của đợt nâng cấp

### Mục tiêu bắt buộc (đã hoàn thành)

- [x] Cài đủ công cụ build, không phụ thuộc terminal khi chạy.
- [x] Giao diện giống Chrome nhưng tối giản.
- [x] Có thanh tìm kiếm / omnibox.
- [x] Nâng cấp bảo mật.
- [x] Build và đóng gói bản chạy trực tiếp.

### Mục tiêu chất lượng

- [x] Test logic pass 100%.
- [x] Không thêm dependency nặng ngoài WebView2.
- [x] Không telemetry, không gọi mạng ngoài nội dung người dùng mở.
- [x] Giữ kích thước bản nhẹ ~1,2 MB.
- [ ] Kiểm thử giao diện trên Windows thật.
- [ ] Có icon, phiên bản, mô tả file exe.
- [ ] Có quy trình phát hành ổn định.

---

## 4. Những gì đã hoàn thành trong đợt này

### 4.1. Môi trường & build

- Cài .NET 8 SDK chính thức của Microsoft (bản Ubuntu thiếu WindowsDesktop targets).
- Cross-publish `win-x64` từ Linux với `EnableWindowsTargeting`.
- Bản portable self-contained single-file:
  - `IncludeNativeLibrariesForSelfExtract=true`
  - `EnableCompressionInSingleFile=true`
- `tools/build.ps1`:
  - Tự đưa bản self-contained vào `dist/portable`.
  - Không ghi đè bản nhẹ trong `dist`.
- Cập nhật README: cách chạy không cần terminal, build, cấu hình, bảo mật.

### 4.2. Giao diện

- `Theme.cs`: bảng màu sáng kiểu Chrome, font, menu renderer, helper bo góc.
- `Glyph.cs` (mới): bộ icon vector (back, forward, reload, home, menu, extension,
  search, lock, info, warning, close, plus, shield, image-off).
- `Omnibox.cs` (mới):
  - Ô địa chỉ + tìm kiếm hợp nhất.
  - Icon trạng thái bảo mật.
  - Placeholder, viền focus, phím Enter/Esc.
- `TabStrip.cs`: tab bo tròn, favicon chữ cái, nút đóng, nút `+`, cuộn tab.
- `FlatToolButton.cs`: nút icon tròn, hover/checked kiểu Chrome.
- `NewTabPage.cs` (mới): trang mặc định native `eco://newtab` — logo, ô tìm kiếm,
  6 shortcut, footer riêng tư; không tạo WebView2 khi đang hiển thị.
- `MainForm`:
  - Toolbar một hàng.
  - Tab strip 40 px, toolbar 48 px, status bar 22 px.
  - Status bar có viền trên.

### 4.3. Bảo mật

- Chặn `data:` và `javascript:` ở điều hướng top-level.
- Chặn trang remote mở `file://`.
- Chặn popup không có user gesture.
- Permission mặc định Deny; chỉ clipboard-read trên HTTPS + user gesture.
- Tắt WebMessage, host object, accelerator mặc định của Chromium.
- Bật reputation checking.
- Strict tracking prevention (mặc định).
- HTTPS-only cho host công khai (tuỳ chọn trong menu).
- WebRTC chỉ dùng public interface.
- Cửa sổ riêng tư dùng bản sao settings riêng.
- Đóng tab luôn evict WebView kể cả khi lỗi.
- Sửa xử lý IPv6 trong `UrlNormalizer`.
- Sửa đồng bộ history khi back/forward.

---

## 5. Đang chuẩn bị / việc tiếp theo ngay

Các việc dưới đây **nên làm trước khi thêm tính năng mới**, vì chưa có kiểm thử Windows thật:

- [ ] **Smoke test trên Windows 10/11** theo checklist ở mục 9.
- [ ] Chụp screenshot thực tế để kiểm tra bố cục, DPI 100/125/150%.
- [ ] Sửa lỗi visual phát sinh (nếu có).
- [x] Thêm icon ứng dụng `.ico` và metadata.
- [x] Tạo Git repository + commit baseline.
- [x] Tạo GitHub Actions build/test/publish (nếu dùng GitHub).
- [x] Viết CHANGELOG cho 1.0.0 → 1.1.0.
- [x] Triển khai kiểm tra cập nhật qua mạng + thông báo (manual + auto khi khởi động, xác thực SHA256, không chạy ngầm).

> Ba việc đầu cần Windows thật; môi trường phát triển hiện tại là Linux headless.

---

## 6. Kế hoạch phát triển theo giai đoạn

Thời lượng là ước lượng cho **một người**, chưa tính thời gian chờ phản hồi/test trên Windows.

### Giai đoạn 0 — Ổn định & kiểm thử (1–2 ngày)

| Việc | Kết quả |
|---|---|
| Smoke test Windows | Xác nhận app mở, tab, omnibox, menu, tải xuống |
| Test DPI & resize | Không vỡ layout ở 100–200% |
| Test private window | Profile tạm, không ghi session |
| Test portable | Chạy trên máy chưa cài .NET |
| Sửa lỗi phát sinh | Bản 1.0.1 ổn định |

### Giai đoạn 1 — Hoàn thiện UI Chrome-like (3–5 ngày)

| Việc | Giá trị |
|---|---|
| Dark mode + theo hệ thống | Trải nghiệm hiện đại, đỡ mỏi mắt |
| Kéo-thả sắp xếp tab | Thói quen Chrome |
| Pin tab | Giữ tab quan trọng |
| Menu chuột phải trên tab | Đóng tab khác, nhân bản, pin |
| Tab overflow dropdown | Nhiều tab vẫn truy cập được |
| Find bar trong app | Tìm trong trang đẹp hơn prompt |
| Hiện URL khi hover link | Minh bạch trước khi click |
| Zoom indicator | Biết trang đang zoom bao nhiêu |
| Context menu bổ sung | Mở link tab mới, tìm selection |

### Giai đoạn 2 — Bảo mật & quyền riêng tư (2–4 ngày) — ĐANG/ĐÃ LÀM CODE (2026-12-08)

| Việc | Trạng thái | Ghi chú |
|---|---|---|
| UI xin quyền theo site | Đã làm (code) | Hỏi Yes/No cho quyền nhạy cảm HTTPS; clipboard-read giữ mặc định an toàn |
| Lưu quyết định permission | Đã làm (code) | Lưu trong `ecobrowse.json` (`SitePermissions`) + menu xoá |
| Cảnh báo tải file nguy hiểm | Đã làm (code) | Cảnh báo với `.exe/.bat/.ps1/...` |
| Trang lỗi chứng chỉ rõ ràng | Đã làm (code) | Bắt `ServerCertificateErrorDetected`, hiển thị chi tiết + chọn tiếp/chặn |
| Chặn external protocol lạ | Đã làm (code) | Chỉ cho `mailto/tel` sau khi hỏi; chặn scheme lạ |
| Clear-on-exit tuỳ chọn | Đã làm (code) | Tuỳ chọn menu; xoá cache/cookies/history/storage best-effort khi thoát |
| Audit extension permission | Đã làm (code) | Hiện tóm tắt permission từ `manifest.json` trong Extension Manager |
| DNS-over-HTTPS tuỳ chọn | Chưa làm trực tiếp | WebView2 API hiện dùng không lộ tuỳ chọn DoH; app hiển thị ghi chú dùng theo hệ thống/Edge |

### Giai đoạn 3 — Năng suất (5–8 ngày)

| Việc | Giá trị |
|---|---|
| `eco://settings` | Cấu hình bằng UI, không sửa JSON |
| `eco://newtab` | Trang mới đẹp, tìm kiếm, top sites local |
| Bookmarks + bookmarks bar | Tính năng cơ bản còn thiếu |
| History page | Xem/xoá/tìm lịch sử |
| Multi-window session | Khôi phục nhiều cửa sổ |
| Download manager nâng cao | Tạm dừng/tiếp tục, tốc độ, mở thư mục |
| Search engine manager | Nhiều engine, keyword (`g`, `ddg`) |
| Tab search `Ctrl+Shift+A` | Tìm tab nhanh |
| Screenshot / QR share | Chia sẻ nhanh |
| Print | In trang |

### Giai đoạn 4 — Adblock & extension (4–7 ngày)

| Việc | Giá trị | Rủi ro |
|---|---|---|
| Per-site adblock toggle | Không phá site cần thiết | Thấp |
| Cosmetic filtering | Ít khoảng trắng quảng cáo | Trung bình |
| Import blocklist từ file | Cập nhật offline | Thấp |
| Extension manager nâng cao | Bật/tắt/xoá/options/permission | Trung bình |
| Userscript manager UI | Quản lý `.user.js` | Trung bình |
| Extension updater | Cập nhật thủ công có kiểm tra | Cao |

### Giai đoạn 5 — Phân phối & phát hành (2–4 ngày)

| Việc | Giá trị |
|---|---|
| App icon + metadata | Nhìn chuyên nghiệp |
| Installer per-user | Cài như app bình thường |
| Portable mode thật | Settings cạnh exe |
| Ký số code signing | Giảm cảnh báo SmartScreen (cần chứng chỉ) |
| CI/CD GitHub Actions | Build/test/publish tự động |
| Release notes + checksum | Phát hành minh bạch |
| “Check for updates” thủ công | Không auto-update ngầm |

---

## 7. Đề xuất phát triển mới — danh sách để phê duyệt

Mỗi mục có ID để bạn trả lời kiểu: **“Duyệt P1, P2, P5; bỏ P18.”**
Cột “Đề xuất” là ý kiến kỹ thuật, không phải quyết định thay bạn.

### 7.1. Nhóm ưu tiên cao — nên làm

| ID | Tính năng | Giá trị | Công sức | Rủi ro | Đề xuất |
|---|---|---|---|---|---|
| P0 | Smoke test Windows + sửa lỗi | Bắt buộc trước khi phát hành | S | Thấp | **Duyệt ngay** |
| P1 | Dark mode + theo hệ thống | UI hiện đại | M | Thấp | **Đã duyệt — đã làm (Phase 6.1)** |
| P2 | Kéo-thả tab + pin tab + menu tab | Hoàn thiện trải nghiệm Chrome | M | Thấp | **Đã duyệt — đã làm (Phase 6.1)** |
| P3 | Omnibox suggestions từ history | Gõ nhanh hơn | M | Thấp | **Đã duyệt — đã làm (Phase 6.1)** |
| P4 | Find bar + hover URL + zoom indicator | Chi tiết giống Chrome | S–M | Thấp | **Đã duyệt — đã làm (Phase 6.1)** |
| P5 | UI xin quyền theo site | Bảo mật + dùng được site cần quyền | M | Trung bình | **Đã duyệt — đã làm (Giai đoạn 2)** |
| P6 | Cảnh báo file tải nguy hiểm | Giảm malware | S | Thấp | **Đã duyệt — đã làm (Giai đoạn 2)** |
| P7 | `eco://settings` + `eco://newtab` | Không cần sửa JSON | M–L | Thấp | **Đã duyệt — đã làm (Phase 3)** |
| P8 | Bookmarks + History | Tính năng cơ bản | M | Thấp | **Đã duyệt — đã làm (Phase 3)** |
| P9 | Multi-window session | Không mất tab | M | Trung bình | **Đã duyệt — đã làm (trước Phase 3)** |



### 7.2. Nhóm mở rộng — làm sau khi ổn định

| ID | Tính năng | Giá trị | Công sức | Rủi ro | Đề xuất |
|---|---|---|---|---|---|
| P12 | Vertical tabs / tab groups | Nhiều tab gọn hơn | L | Trung bình | **Đã làm** |
| P13 | Reader mode | Đọc bài sạch | M | Trung bình | **Đã làm** |
| P14 | Screenshot + QR share + Print | Tiện chia sẻ | M | Thấp | **Đã làm** |
| P15 | Adblock cosmetic + per-site | Chặn đẹp hơn | M–L | Trung bình | **Đã làm** |
| P16 | Extension manager nâng cao | Quản lý tốt hơn | M | Trung bình | **Đã làm** |
| P17 | DNS-over-HTTPS tuỳ chọn | Riêng tư hơn | S | Trung bình | **Đã làm** |
| P18 | Custom title bar | Đẹp hơn | M | Cao (WinForms) | **Đã làm** |
| P19 | Media controls | Điều khiển nhạc/video | M | Trung bình | **Đã làm** |
| P20 | PWA install | Cài web app | L | Cao | Chưa nên |
| P21 | Workspaces / profiles | Tách công việc | L | Cao | Chưa nên |

### 7.3. Nhóm không khuyến nghị (trừ khi bạn yêu cầu rõ)

| ID | Tính năng | Lý do không nên |
|---|---|---|
| P22 | Password manager nội bộ | Rủi ro bảo mật rất cao; cần mã hoá, DPAPI, audit |
| P23 | Sync tài khoản / cloud | Cần server, tài khoản, mã hoá đầu-cuối; trái tinh thần offline |
| P24 | VPN / proxy tích hợp | Phức tạp, pháp lý, ảnh hưởng tốc độ |
| P25 | AI assistant / sidebar | Tăng RAM/CPU, cần API, telemetry, ngoài mục tiêu |
| P26 | Auto-update ngầm | Rủi ro chuỗi cung ứng; chỉ nên “check + tải thủ công” |
| P27 | Đồng bộ extension tự động từ store | Phụ thuộc ToS, dễ hỏng khi store đổi |

### 7.4. Bạn cần quyết định

- [ ] P0 — Làm ngay (khuyến nghị bắt buộc)
- [x] P1 — Dark mode + theo hệ thống (đã làm trong Phase 6.1)
- [x] P2 — Kéo-thả tab + pin tab + menu tab (đã làm Phase 6.1)
- [x] P3 — Omnibox suggestions từ history (đã làm Phase 6.1)
- [x] P4 — Find bar + hover URL + zoom indicator (đã làm Phase 6.1)
- [x] P5 — UI xin quyền theo site (đã làm Giai đoạn 2)
- [x] P6 — Cảnh báo file tải nguy hiểm (đã làm Giai đoạn 2)
- [x] P7 — eco://settings + eco://newtab (đã làm Phase 3)
- [x] P8 — Bookmarks + History (đã làm Phase 3)
- [x] P9 — Multi-window session (đã làm trước Phase 3)


- [x] P12 — Vertical tabs / tab groups (đã làm)
- [x] P13 — Reader mode (đã làm)
- [x] P14 — Screenshot + QR share + Print (đã làm)
- [x] P15 — Adblock cosmetic + per-site (đã làm)
- [x] P16 — Extension manager nâng cao (đã làm)
- [x] P17 — DNS-over-HTTPS tuỳ chọn (đã làm)
- [x] P18 — Custom title bar (đã làm)
- [x] P19 — Media controls (đã làm)
- [ ] P22–P27 — (mặc định **không** làm)

---

## 8. Kế hoạch kỹ thuật chi tiết cho các mục ưu tiên

### P1 — Dark mode

- Refactor `Theme` từ `static readonly Color` sang `ThemePalette` + `ThemeManager`.
- Theo dõi `SystemEvents.UserPreferenceChanged` để đổi theo Windows.
- Áp dụng cho `MainForm`, menu, omnibox, tab strip, form phụ.
- Lưu lựa chọn `ThemeMode: light | dark | system` trong `AppSettings`.

### P2 — Tab drag, pin, context menu

- Thêm `_dragIndex`, `_dropIndex` trong `TabStrip`.
- Vẽ indicator khi kéo.
- `Tab` thêm `Pinned`; pin thì thu nhỏ tab, ẩn nút đóng.
- `ContextMenuStrip` cho tab: Pin/Unpin, Duplicate, Close, Close others.
- `TabManager` giữ thứ tự tab; session lưu `Pinned`.

### P3 — Omnibox suggestions

- Lưu history gần đây trong `history.json` (local, không sync).
- Dropdown dưới omnibox: URL + title + thời gian.
- Ưu tiên prefix, sau đó fuzzy.
- Không gửi dữ liệu ra ngoài.

### P5 — Permission UI

- Khi `PermissionRequested`, hiện dialog nhỏ: Cho phép một lần / Luôn cho phép site / Chặn.
- Lưu theo `(origin, permission)` trong `permissions.json`.
- Mặc định vẫn Deny nếu người dùng đóng dialog.
- Không cho phép camera/mic nếu không phải HTTPS.

### P7 — `eco://settings` & `eco://newtab`

- Chặn scheme `eco` trong `IsAllowedScheme` và map sang trang nội bộ.
- Trang HTML nội bộ nạp bằng `NavigateToString` hoặc virtual host.
- Settings page gọi C# qua WebMessage **chỉ trên origin nội bộ** (khác với tắt WebMessage toàn cục).
- New tab: ô tìm kiếm, top sites local, nút mở settings.

### P9 — Multi-window session

- `session.json` đổi thành danh sách cửa sổ.
- Mỗi cửa sổ có `id`, danh sách tab, active tab, vị trí/kích thước.
- Chỉ cửa sổ thường lưu; cửa sổ riêng tư không lưu.
- Ghi debounce 1–2 giây để không spam disk.

### P10 — Installer & portable mode

- `.ico` + `AssemblyVersion` + `FileVersion` + `Product`.
- Inno Setup script per-user, không cần admin.
- Portable mode: nếu có file `portable.flag` cạnh exe thì dùng `.\data` thay `%LOCALAPPDATA%`.
- Không đăng ký file association mặc định; chỉ tuỳ chọn.

### P11 — CI/CD

- GitHub Actions: `dotnet test`, build, publish framework-dependent + portable.
- Upload artifact zip + SHA256.
- Chưa ký số nếu chưa có chứng chỉ; ghi rõ trong release notes.

---

## 9. Checklist kiểm thử trên Windows

### Khởi động

- [ ] Double-click bản portable trên máy chưa cài .NET.
- [ ] Double-click bản nhẹ trên máy có .NET 8 Desktop Runtime.
- [ ] Không có lỗi WebView2 Runtime.
- [ ] Log được tạo đúng chỗ.

### Giao diện

- [ ] Tab bo tròn, favicon, nút đóng hiện khi hover.
- [ ] Nút `+` cố định, nhiều tab cuộn được.
- [ ] Omnibox hiện icon khoá/cảnh báo/kính lúp đúng.
- [ ] Focus omnibox có viền xanh, Esc khôi phục URL.
- [ ] Toolbar không vỡ ở 100/125/150/200% DPI.
- [ ] Resize cửa sổ không nhấp nháy.
- [ ] Menu hiển thị đúng font/màu.

### Chức năng

- [ ] Mở tab mới, chuyển tab, đóng tab, mở lại tab.
- [ ] Back/forward đúng lịch sử.
- [ ] Tìm kiếm bằng omnibox.
- [ ] Tải file, mở thư mục Downloads.
- [ ] Adblock chặn và bộ đếm tăng.
- [ ] Data Saver tắt ảnh sau khởi động lại.
- [ ] Private window không ghi session.
- [ ] Deep sleep khi thu nhỏ, phục hồi khi mở lại.

### Bảo mật

- [ ] `javascript:` và `data:` không điều hướng top-level.
- [ ] Trang remote không mở được `file://`.
- [ ] Popup tự động bị chặn.
- [ ] Camera/mic/vị trí bị từ chối.
- [ ] Clipboard read chỉ hoạt động trên HTTPS + user gesture.
- [ ] HTTPS-only nâng cấp đúng, localhost vẫn HTTP.
- [ ] Strict tracking bật/tắt được.

---

## 10. Rủi ro & cách giảm thiểu

| Rủi ro | Mức | Giảm thiểu |
|---|---|---|
| Chưa test UI trên Windows | Cao | P0 smoke test trước khi phát hành |
| DPI cao làm vỡ layout | Trung bình | Test 100–200%, dùng `AutoScaleMode.Dpi` |
| Bản portable 64 MB bị AV cảnh báo | Trung bình | Không compression quá mức, ký số về sau |
| Self-contained trích xuất native ra temp | Thấp | Giữ `IncludeNativeLibrariesForSelfExtract` |
| Bảo mật quá chặt phá site | Trung bình | Cho phép tắt từng mục, hiện thông báo rõ |
| WebView2 thay đổi API | Thấp | Ghim version package, test runtime tối thiểu |
| Mất session khi thoát đột ngột | Trung bình | Ghi debounce + atomic replace |
| Extension độc hại | Cao | Cảnh báo quyền, chỉ cài thủ công |
| Auto-update bị lợi dụng | Cao | Không auto-update ngầm; kiểm tra checksum |

---

## 11. Tiêu chí hoàn thành (Definition of Done)

Một mục chỉ được coi là “xong” khi:

- [ ] Code build không lỗi, không thêm warning mới.
- [ ] Test logic liên quan pass.
- [ ] Có kiểm thử tay trên Windows (ghi rõ phiên bản Windows/WebView2).
- [ ] Không làm tăng RAM nền quá 10% ở 1 tab.
- [ ] Không thêm network call mới nếu không cần thiết.
- [ ] README/CHANGELOG được cập nhật.
- [ ] Có đường lùi: tắt tính năng bằng settings nếu rủi ro.

---

## 12. Kế hoạch giới thiệu & phát hành

### Tài liệu cần có

- [ ] README tiếng Việt (đã có, tiếp tục cập nhật).
- [ ] Ảnh chụp giao diện sáng/tối.
- [ ] Bảng so sánh RAM với Edge/Chrome (dùng `tools/bench.ps1`).
- [ ] Hướng dẫn chạy portable bằng hình ảnh.
- [ ] CHANGELOG theo phiên bản.
- [ ] Trang “Known issues”.
- [ ] Kênh nhận phản hồi (GitHub Issues hoặc form).

### Nội dung bài giới thiệu

1. Vấn đề: trình duyệt ngày càng nặng, nhiều telemetry.
2. Giải pháp: EcoBrowse nhẹ, riêng tư, portable.
3. Demo 3 phút:
   - Mở portable.
   - Mở 5 tab, chuyển tab, xem RAM.
   - Bật/tắt adblock.
   - Mở private window.
   - Kiểm tra HTTPS-only.
4. Điểm mạnh & giới hạn (nói thật).
5. Kêu gọi phản hồi.

### Kênh phát hành đề xuất

| Kênh | Mục đích |
|---|---|
| GitHub Releases | Source + exe + checksum |
| Bài viết blog/README | Giới thiệu dài |
| Video ngắn | Demo double-click, RAM |
| Cộng đồng IT Việt | Nhận phản hồi thực tế |

---

## 13. Lịch trình gợi ý

| Tuần | Nội dung |
|---|---|
| Tuần 1 | P0 kiểm thử Windows + sửa lỗi + icon/metadata |
| Tuần 2 | P1 dark mode + P2 tab + P4 find bar |
| Tuần 3 | P5 permission UI + P6 download warning + P7 settings page |
| Tuần 4 | P8 bookmarks/history + P9 multi-window |
| Tuần 5 | P10 installer + P11 CI/CD + phát hành 1.1.0 |
| Sau đó | P12–P17 theo phê duyệt |

> Nếu chỉ có thời gian cuối tuần, ước lượng nhân đôi.

---

## 14. Phê duyệt

Bạn có thể trả lời theo một trong các cách:

1. **“Duyệt tất cả nhóm 7.1”** — làm P0–P11.
2. **“Duyệt P0, P1, P2, P5, P7”** — chọn từng mục.
3. **“Duyệt nhóm 7.1 trừ P8, P9”** — loại trừ.
4. **“Chỉ làm P0 trước”** — ổn định rồi tính tiếp.
5. **“Bỏ toàn bộ, giữ nguyên hiện tại”** — dừng phát triển.

Sau khi bạn duyệt, tôi sẽ:

1. Chốt phạm vi thành milestone.
2. Làm từng mục theo thứ tự, báo tiến độ.
3. Cập nhật `plan.md` + `CHANGELOG.md`.
4. Build/test/publish lại và đưa link tải.

---

## 15. Phụ lục — File & artifact hiện có

| Đường dẫn | Nội dung |
|---|---|
| `src/EcoBrowse.App/UI/Theme.cs` | Bảng màu, font, bo góc, menu renderer |
| `src/EcoBrowse.App/UI/Glyph.cs` | Icon vector |
| `src/EcoBrowse.App/UI/Omnibox.cs` | Thanh địa chỉ + tìm kiếm |
| `src/EcoBrowse.App/UI/TabStrip.cs` | Tab strip kiểu Chrome |
| `src/EcoBrowse.App/UI/FlatToolButton.cs` | Nút toolbar |
| `src/EcoBrowse.App/UI/MainForm.cs` | Layout, sự kiện, bảo mật |
| `src/EcoBrowse.Core/Navigation/UrlNormalizer.cs` | Chuẩn hoá URL, HTTPS-only, IPv6 |
| `src/EcoBrowse.Core/Settings/AppSettings.cs` | Cấu hình mới |
| `src/EcoBrowse.App/Core/BrowserEnvironment.cs` | Cờ Chromium |
| `src/EcoBrowse.App/Core/WebViewPool.cs` | Pool + trạng thái HTTPS upgrade |
| `tools/build.ps1` | Build/publish |
| `dist/EcoBrowse.exe` | Bản nhẹ |
| `dist/portable/EcoBrowse.exe` | Bản portable |
| `dist/EcoBrowse-portable-win-x64.zip` | Zip portable |
| `../ecobrowse-updated.zip` | Source + bản portable |

---

*Hết tài liệu. Hãy đánh dấu các mục ở phần 7.4 hoặc trả lời theo mục 14 để tôi bắt đầu.*

---

## 16. Chuyển sang .NET MAUI (Android APK) — Bắt đầu 2026-12-10

### Mục tiêu
Xây dựng bản EcoBrowse cho Android dưới dạng APK, sử dụng .NET MAUI (cùng C#/.NET, nhưng framework giao diện khác).

### Dự án mới
- Thư mục: `EcoBrowse.Maui/`
- Target framework: `net8.0-android`
- minSdkVersion: 24, targetSdkVersion: 34
- Định dạng xuất: `.apk`

### File đã tạo (cơ bản)
| File | Nội dung |
|------|----------|
| `EcoBrowse.Maui/EcoBrowse.Maui.csproj` | Dự án MAUI Android |
| `EcoBrowse.Maui/MauiProgram.cs` | Đăng ký services (AppSettings, WebViewService, AdBlockService, StorageService) |
| `EcoBrowse.Maui/App.xaml` / `App.xaml.cs` | ResourceDictionary, entry point |
| `EcoBrowse.Maui/MainPage.xaml` / `MainPage.xaml.cs` | Toolbar, omnibox, WebView, trang nội bộ eco:// |
| `EcoBrowse.Maui/Services/WebViewService.cs` | Quản lý WebView (Navigate, Reload, GoBack, GoForward) |
| `EcoBrowse.Maui/Services/AdBlockService.cs` | Chặn host quảng cáo, suffix matching |
| `EcoBrowse.Maui/Services/StorageService.cs` | Lưu trữ Android (AppDataDirectory, JSON) |
| `EcoBrowse.Maui/Platforms/Android/AndroidManifest.xml` | Quyền INTERNET, NETWORK_STATE, v.v. |
| `EcoBrowse.Maui/Platforms/Android/MainActivity.cs` | Entry point Android, intent-filter http/https |
| `EcoBrowse.Maui/Platforms/Android/Resources/xml/file_provider_paths.xml` | FileProvider paths |
| `EcoBrowse.Maui/Platforms/Android/Resources/values/styles.xml` | SplashTheme |
| `EcoBrowse.Maui/Platforms/Android/Resources/drawable/splash.xml` | Màn hình chờ |
| `EcoBrowse.Maui/Platforms/Android/Resources/drawable/appicon.xml` | Icon ứng dụng |
| `EcoBrowse.Maui/Resources/Styles/Colors.xaml` | Bảng màu |
| `EcoBrowse.Maui/Resources/Styles/Styles.xaml` | Kiểu giao diện |
| `EcoBrowse.Maui/.gitignore` | Loại trừ bin/obj, .apk, keystore |

### Cần làm tiếp
1. Build APK trên Windows (Visual Studio 2022 + workload .NET MAUI)
2. Kết nối sâu với EcoBrowse.Core (AdBlock, Navigation, Settings, Tabs, Bookmarks, History)
3. Viết lại toàn bộ giao diện WinForms → MAUI XAML
4. Ký APK bằng keystore
5. Kiểm thử trên thiết bị Android thật

### Lưu ý
- Máy hiện tại là Linux headless, không thể build APK trực tiếp
- Cần máy Windows để build và ký APK

