# EcoBrowse

Trình duyệt Windows tối giản, tập trung vào **ít RAM – ít CPU – an toàn – vẫn dùng được hằng ngày**.
Giao diện lấy cảm hứng từ Chrome nhưng gọn hơn: tab bo tròn, omnibox dạng viên thuốc có icon bảo mật,
thanh công cụ một hàng, menu gọn trong một nút.
Toàn bộ giao diện và logic là C# WinForms; trang web do **WebView2** (Edge Chromium có sẵn trên Windows 10/11) render.

- `dist\EcoBrowse.exe`: ~1,2 MB, cần .NET 8 Desktop Runtime
- `dist\portable\EcoBrowse.exe`: ~64 MB, **self-contained — không cần cài .NET, chỉ cần double-click**
- Không telemetry, không auto-update, không tài khoản
- Dữ liệu nằm trong `%LOCALAPPDATA%\EcoBrowse`

> **Trạng thái 1.1.0:** build thành công bản `win-x64` (framework-dependent + portable self-contained), 94/94 test logic pass.
> Thay đổi 1.0.0 → 1.1.0 xem tại [`CHANGELOG.md`](CHANGELOG.md).
> Giao diện mới chưa được chạy thử trên Windows thật (môi trường phát triển là Linux headless).
> Nếu gặp lỗi, gửi kèm `%LOCALAPPDATA%\EcoBrowse\logs\ecobrowse.log`.

---

## Vì sao tiết kiệm RAM?

| Kỹ thuật | Tác dụng |
|---|---|
| **Một** `CoreWebView2Environment` dùng chung | Chỉ 1 browser process + 1 GPU process cho cả cửa sổ, thay vì mỗi tab một bộ |
| Tối đa **5 WebView sống** (`MaxLiveViews`) | Tab thứ 6 trở đi chỉ giữ URL + lịch sử, gần như 0 MB |
| `TrySuspendAsync()` cho tab nền | Dừng JS timer/CPU, giải phóng renderer; quay lại tab là `Resume()` tức thì |
| `MemoryUsageTargetLevel = Low` | Chromium chủ động thu bộ nhớ khi tab bị ẩn / máy rảnh |
| `--enable-low-end-device-mode` | Cache, decoder, limit nội bộ của Chromium thấp hơn |
| `--process-per-site` | Gộp renderer theo site thay vì theo tab (vẫn giữ site isolation) |
| `--js-flags=--max-old-space-size=256` | Một trang lỗi không thể ngốn hết RAM |
| `--disk-cache-size=52428800` | Cache đĩa tối đa 50 MB |
| Adblock chặn ở tầng request | Quảng cáo/tracker **không được tải** → ít RAM, ít CPU, ít dữ liệu |
| Deep sleep | Cửa sổ ẩn đủ lâu → đóng toàn bộ controller, mở lại thì khôi phục tab |

### Số liệu tham khảo (Working Set)

Máy 8 GB, trang tin tức/wiki nhẹ, không video:

| Trạng thái | RAM ước tính |
|---|---|
| Tiến trình host + GPU (chưa có tab) | 40–60 MB |
| 1 tab đang xem | 120–170 MB tổng |
| 3 tab (1 active, 2 suspended) | 250–350 MB |
| 5 tab (pool đầy) | 350–500 MB |
| Thu nhỏ / deep sleep | 50–100 MB |
| Tab nền bị evict | ~0 MB |

Đây là **khoảng tham khảo**, không phải lời hứa: cùng một trang, Edge/Chrome thường tốn 200 MB+/tab.
WebView2 có sàn riêng của Chromium (renderer ~60–100 MB/trang). **Không thể xuống dưới ~20 MB mà vẫn chạy JavaScript.**
Muốn số thật trên máy bạn, dùng `tools\bench.ps1` (bên dưới).

---

## Yêu cầu

- Windows 10 1903+ hoặc Windows 11, x64
- **Bản portable**: không cần cài gì thêm (đã gồm .NET 8 runtime).
- **Bản `dist\EcoBrowse.exe`**: cần [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).
- WebView2 Runtime — có sẵn trên Windows 10/11. Nếu thiếu:
  `winget install Microsoft.EdgeWebView2Runtime`
- Extension cần WebView2 Runtime **≥ 120.0.2210.55**

---

## Chạy (không cần terminal)

1. Mở thư mục `dist\portable\`.
2. Double-click **`EcoBrowse.exe`**.

Không cần PowerShell, không cần `dotnet run`, không cần cài SDK. Giữ nguyên thư mục `assets\`
cạnh file exe (chứa blocklist quảng cáo). Muốn gọn hơn, copy cả thư mục `portable\` sang máy khác
hoặc dùng file `dist\EcoBrowse-portable-win-x64.zip`.

- Lần đầu chạy, SmartScreen có thể cảnh báo vì exe **chưa ký số**: *More info → Run anyway*.
- Mở riêng tư: thêm `--private` (hoặc `Ctrl+Shift+N` trong app).
- Mở thẳng URL: `EcoBrowse.exe https://example.com` (hoặc `EcoBrowse.exe example.com`).
- Cờ dành cho benchmark: `--bench-tabs=5`.
- Mỗi thư mục dữ liệu chỉ chạy **một cửa sổ chính** (WebView2 không cho hai tiến trình dùng chung profile).
  Cần thêm cửa sổ thì dùng `Ctrl+Shift+N` (riêng tư), không mở exe lần hai.
- Gõ `localhost:8080`, `192.168.x.x`, `[::1]:8080` hay tên miền `.local` sẽ dùng `http://` (dev server/router);
  tên miền công khai dùng `https://`.
- Ô địa chỉ kiêm ô tìm kiếm: gõ từ khoá rồi `Enter` để tìm bằng `SearchUrl`.

Dữ liệu & cấu hình:

```
%LOCALAPPDATA%\EcoBrowse\
  ecobrowse.json      cấu hình
  session.json        tab đang mở (không lưu ở cửa sổ riêng tư)
  Profile\            cookie/cache/localStorage
  extensions\<id>\    extension đã cài (unpacked)
  userscripts\        *.user.js dự phòng cho Tampermonkey
  logs\ecobrowse.log  log (tự xoay vòng ở 2 MB)
```

Đặt biến môi trường `ECOBROWSE_DATA` để dùng thư mục dữ liệu khác.

---

## Build

Yêu cầu [.NET 8 SDK](https://dot.net/download).

```powershell
# test + build
.\tools\build.ps1

# tạo bản chạy được trong dist\ (cần .NET 8 Desktop Runtime)
.\tools\build.ps1 -Publish

# bản self-contained, single-file, không cần cài .NET (~64 MB)
.\tools\build.ps1 -Publish -SelfContained -Output dist\portable
```

Hoặc gõ tay:

```powershell
dotnet run --project src/EcoBrowse.Core.Tests -c Release
dotnet publish src/EcoBrowse.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
dotnet publish src/EcoBrowse.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o dist\portable
```

Cross-build từ Linux/macOS dùng SDK chính thức của Microsoft (SDK đóng gói bởi Ubuntu **thiếu** `Microsoft.NET.Sdk.WindowsDesktop`):

```bash
dotnet publish src/EcoBrowse.App -c Release -r win-x64 --self-contained false \
  -p:PublishSingleFile=true -p:EnableWindowsTargeting=true -o dist

# bản portable self-contained
dotnet publish src/EcoBrowse.App -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:EnableWindowsTargeting=true -o dist/portable
```

`Directory.Build.props` cho phép đổi chỗ chứa `bin/obj` khi ổ đĩa nhỏ:

```bash
ECOBROWSE_ARTIFACTS=/tmp/ecobrowse-artifacts dotnet build ...
```

---

## Tính năng

### Giao diện kiểu Chrome, tối giản
- Tab **bo tròn kiểu Chrome**, favicon chữ cái màu theo tên miền, nút `×` khi rê chuột.
- Nút `+` mới **dính cố định bên phải**, tab đông sẽ cuộn bằng con lăn chuột.
- **Omnibox dạng viên thuốc**: icon khoá (HTTPS), cảnh báo (HTTP), khiên (trang nội bộ) hoặc kính lúp (chưa nhập gì);
  placeholder *“Tìm kiếm hoặc nhập URL”*, viền xanh khi focus.
- **Trang mới mặc định là trang native** (`eco://newtab`): tìm kiếm, shortcut và thống kê
  riêng tư được vẽ bằng WinForms, **không tải mạng và không tạo WebView2** khi đang đứng ở trang này.
- Thanh công cụ một hàng: `← → ↻` bên trái, omnibox ở giữa, khiên chặn quảng cáo / ảnh / extension / menu bên phải.
- Icon **trên giao diện** được vẽ bằng vector (không dùng file ảnh) nên sắc nét ở mọi mức DPI.
- **Icon ứng dụng** nhiều kích thước (16–256 px) và metadata file `.exe` đầy đủ.
- Thanh trạng thái mảnh, viền trên nhẹ; toàn bộ dùng bảng màu sáng giống Chrome.

### Tab & bộ nhớ
- Đóng tab bằng `×`, **middle-click**, hoặc `Ctrl+W`; mở tab mới bằng `+` / double-click vùng trống / `Ctrl+T`.
- Tab nền được **suspend ngay** khi chuyển tab; `Resume()` khi quay lại (nhanh, không mất state).
- Quá `MaxLiveViews` → view ít dùng nhất bị đóng (LRU), URL/lịch sử vẫn còn.
- Khôi phục tab sau khi thoát; **không** khôi phục ở cửa sổ riêng tư.
- Deep sleep: cửa sổ bị ẩn/thu nhỏ quá `DeepSleepAfterMinutes` → đóng hết view; hiện lại là mở lại tab active.

### Adblock & tiết kiệm dữ liệu
- Danh sách ~20.000 host (StevenBlack) tại `assets/blocklist.txt`; chặn theo hậu tố tên miền.
- Chặn bằng `WebResourceRequested` → request bị **huỷ thật**, không chỉ ẩn.
- Không chặn request `Document` để không biến trang bạn cố mở thành trang trắng.
- Nút **khiên** bật/tắt nhanh; bộ đếm hiển thị ở thanh trạng thái.
- Nút **ảnh gạch chéo** bật `--blink-settings=imagesEnabled=false` (Data Saver) — cần khởi động lại.
- Đây không phải uBlock: không chặn theo path, không cosmetic filtering. Cần thì thêm extension/userscript.

### Tải xuống
- Mọi file tải về `%USERPROFILE%\Downloads`, tự đổi tên nếu trùng.
- Bubble tải xuống mặc định của Edge bị tắt; chỉ dùng cửa sổ của EcoBrowse.
- Menu **⋯ → Tải xuống…**: tiến trình, mở file/thư mục, huỷ.

### Riêng tư & an toàn
- Thanh địa chỉ chỉ chấp nhận `http`, `https`, `file`, `about`, `chrome-extension`, `edge`, `view-source`.
  `javascript:`, `data:`, `ms-settings:`… bị biến thành tìm kiếm và **không thể điều hướng top-level**.
- **Chặn `data:` / `javascript:`** ngay cả khi trang web tự gọi `location = ...`.
- **Chặn `file://` từ trang web**: một trang remote không thể mở tệp cục bộ.
- **Chặn popup không có thao tác người dùng** (drive-by ad), popup hợp lệ mở thành tab mới.
- Permission mặc định **Deny**: camera, micro, vị trí, thông báo, MIDI, font cục bộ…
  Chỉ `clipboard-read` được cho phép, và chỉ trên **HTTPS + có thao tác người dùng**.
- **WebMessage và host object tắt** (`IsWebMessageEnabled = false`, `AreHostObjectsAllowed = false`),
  trang web không có cầu nối vào ứng dụng.
- Shortcut/accelerator mặc định của Chromium tắt — chỉ phím tắt của EcoBrowse hoạt động.
- **⋯ → Luôn dùng HTTPS**: nâng cấp `http://` công khai lên `https://` (bỏ qua localhost/LAN).
  Nếu site không hỗ trợ HTTPS, lần điều hướng sau sẽ quay lại HTTP thay vì lặp vô hạn.
- **⋯ → Chặn theo dõi nghiêm ngặt**: bật Chromium Strict tracking prevention (mặc định bật).
- WebRTC chỉ dùng giao diện mạng công khai, không lộ IP LAN qua ICE candidate.
- Autofill/password autosave của Chromium tắt.
- Cửa sổ riêng tư dùng profile tạm, xoá khi đóng; không ghi session; có bản sao cấu hình riêng
  để hai cửa sổ không ghi đè lên nhau.
- **⋯ → Xoá dữ liệu duyệt web…** xoá history, cookie, cache, localStorage, IndexedDB…
- Không tự cập nhật, không gọi mạng ngoài nội dung bạn mở (adblock dùng list offline).

### Khác
- DevTools `F12`, tìm trong trang `Ctrl+F`, zoom, toàn màn hình, mở lại tab vừa đóng.
- `Ctrl+Shift+N` mở cửa sổ riêng tư mới.

---

## Phím tắt

| Phím | Hành động |
|---|---|
| `Ctrl+L` | chọn thanh địa chỉ |
| `Ctrl+T` / `Ctrl+W` | tab mới / đóng tab |
| `Ctrl+Shift+T` | mở lại tab vừa đóng |
| `Ctrl+Shift+N` | cửa sổ riêng tư |
| `Ctrl+R`, `F5` | tải lại |
| `Esc` | dừng tải |
| `Alt+←` / `Alt+→` | lùi / tiến |
| `Ctrl+F` | tìm trong trang |
| `Ctrl+0` / `Ctrl++` / `Ctrl+-` | zoom 100% / phóng / thu |
| `F11` | toàn màn hình |
| `F12` | DevTools |
| `Ctrl+Tab`, `Ctrl+1..9` | *(chưa hỗ trợ)* |

---

## Cấu hình `ecobrowse.json`

File được tạo tự động. Sửa rồi khởi động lại (một số mục áp dụng ngay).

| Khoá | Mặc định | Ý nghĩa |
|---|---|---|
| `MaxLiveViews` | `5` | Số WebView sống tối đa (1–8). Giảm → ít RAM hơn, chuyển tab chậm hơn |
| `MemoryBudgetMB` | `900` | Ngân sách RAM mềm của cả cây tiến trình |
| `IdleLowMemoryAfterSeconds` | `60` | Máy rảnh bao lâu thì active tab bị hạ memory target |
| `DeepSleepAfterMinutes` | `5` | Cửa sổ ẩn bao lâu thì đóng hết view |
| `AutoShrink` | `true` | Tự giảm số view khi vượt ngân sách |
| `AdBlockEnabled` | `true` | Bật adblock |
| `DataSaver` | `false` | Tắt ảnh (áp dụng lần khởi động sau) |
| `AggressiveMemoryMode` | `false` | Gộp renderer mạnh hơn (giảm site isolation) |
| `ExtensionsEnabled` | `false` | Bật hỗ trợ extension (áp dụng lần khởi động sau) |
| `MaxEnabledExtensions` | `3` | Mềm: số extension nên bật cùng lúc |
| `SearchUrl` | DuckDuckGo | URL tìm kiếm, phải kết thúc bằng `=` hoặc `?q=` |
| `HomePage` | `eco://newtab` | Trang chủ / tab mới; đổi thành URL để dùng trang ngoài |
| `HttpsOnly` | `false` | Nâng cấp `http://` công khai lên HTTPS khi có thể |
| `StrictTrackingPrevention` | `true` | Chromium Strict tracking prevention |
| `Extensions` | `[]` | Danh sách extension đã cài (UI tự ghi) |

Các cờ Chromium nằm trong `src/EcoBrowse.App/Core/BrowserEnvironment.cs`
(`BuildArguments`) — sửa trực tiếp nếu bạn biết mình đang làm gì.

---

## Extension (Chrome/Edge)

WebView2 chỉ hỗ trợ **unpacked extension**, nên EcoBrowse cài bằng cách tải `.crx` từ Chrome Web Store rồi giải nén.

1. Mở `%LOCALAPPDATA%\EcoBrowse\ecobrowse.json`, đặt `"ExtensionsEnabled": true`, khởi động lại.
2. Nút **extension** (biểu tượng 4 ô):
   - **Cài từ thư mục…** — chọn thư mục có `manifest.json`.
   - **Cài từ Chrome Web Store…** — dán URL hoặc 32 ký tự ID.
3. Bật/tắt, gỡ, hoặc **mở popup** trong hộp thoại quản lý.

### Tampermonkey / Violentmonkey
- Cài từ Chrome Web Store bằng ID, ví dụ Tampermonkey (`dhdgffkkebhmkfjojejmpbldmpobfkfo`).
- Popup của extension được EcoBrowse host trong cửa sổ nhỏ dùng chung profile
  (nên `chrome.storage` vẫn hoạt động). Không có badge trên toolbar.
- Nếu popup trắng hoặc userscript không chạy (MV3/service worker bị suspend), dùng **fallback**:
  copy file `.user.js` vào `%LOCALAPPDATA%\EcoBrowse\userscripts\`.
  EcoBrowse tự parse `@name`, `@match`, `@include`, `@exclude` và inject khi `DOMContentLoaded`.
  Fallback **không** có `GM_*` API, không sandbox, chạy cùng quyền trang.

### Giới hạn cần biết
- Không auto-update extension; muốn cập nhật thì cài lại.
- Không có badge, side panel, context-menu API đầy đủ.
- Extension chạy code trong mọi trang bạn mở → **chỉ cài thứ bạn tin**.
- Bật extension làm tăng RAM/CPU; giữ ≤ 3 cái.

---

## Cập nhật

EcoBrowse hỗ trợ **kiểm tra phiên bản mới qua mạng** (không tự động ngầm, tôn trọng tinh thần "không telemetry"):

- **Kiểm tra thủ công**: menu ⋯ → **Kiểm tra cập nhật…**
- **Tự kiểm tra khi khởi động**: menu ⋯ → **Tự kiểm tra cập nhật khi khởi động** (mặc định tắt)
- Khi có phiên bản mới, dialog sẽ hỏi trước khi tải và khởi động lại để áp dụng.
- Bản cập nhật được xác thực bằng **SHA256** trước khi cài đặt.
- Không telemetry: chỉ gọi đến manifest JSON bạn tự cấu hình trong `ecobrowse.json` (`UpdateCheckUrl`).

Cấu hình trong `ecobrowse.json`:

| Khoá | Mặc định | Ý nghĩa |
|------|----------|---------|
| `AutoUpdateEnabled` | `false` | Kiểm tra cập nhật tự động khi khởi động |
| `UpdateCheckUrl` | GitHub Releases API | URL manifest JSON phiên bản mới |
| `UpdateChannel` | `stable` | Kênh: `stable` \| `beta` \| `dev` |
| `IgnoredVersion` | `""` | Phiên bản đã chọn bỏ qua (không thông báo lại) |
| `LastUpdateCheckUtc` | — | Lần kiểm tra gần nhất |

Manifest JSON mẫu (`UpdateCheckUrl`):

```json
{
  "version": "1.2.0",
  "name": "EcoBrowse 1.2.0",
  "download_url": "https://github.com/ecobrowse/ecobrowse/releases/download/v1.2.0/EcoBrowse-portable-win-x64.exe",
  "sha256": "abc123...",
  "body": "Sửa lỗi dark mode, thêm nút ghim tab.",
  "mandatory": false,
  "channel": "stable"
}
```

**Lưu ý kỹ thuật**: vì file `.exe` đang chạy không thể ghi đè trực tiếp trên Windows, EcoBrowse tải bản mới về file tạm, sau đó hỏi bạn có muốn khởi động lại để áp dụng không. Nếu exe nằm trong thư mục yêu cầu quyền admin (ví dụ `Program Files`), bạn sẽ thấy UAC yêu cầu quyền ghi file.

---

## Benchmark

```powershell
# 3 tab example.com
.\tools\bench.ps1

# 5 tab Wikipedia, so sánh với Edge
.\tools\bench.ps1 -Tabs 5 -Url "https://vi.wikipedia.org/wiki/Việt_Nam" -CompareEdge

# đo chi phí bật extension / data saver
.\tools\bench.ps1 -Tabs 3 -Extensions -DataSaver
```

Script tạo profile tạm (`ECOBROWSE_DATA`), mở N tab bằng `--bench-tabs=N`, đo Working Set + CPU của **cả cây tiến trình**
(app + `msedgewebview2` + GPU + renderer), lặp lại với Edge nếu có `-CompareEdge`, rồi ghi CSV vào `%TEMP%\ecobrowse-bench.csv`.

Cách đọc:
- `RAM (MB)` — tổng Working Set của cây tiến trình, gần với những gì Task Manager hiển thị
  (có thể đếm trùng một phần trang nhớ chia sẻ giữa browser/GPU/renderer, nên là cận trên).
- `CPU 1 core %` — mức dùng của một nhân; `CPU toàn máy %` chia cho số nhân.
- Mở nhiều hơn `MaxLiveViews` tab: EcoBrowse vẫn chỉ giữ 5 view, Edge giữ tất cả → không so sánh 1:1 được.

---

## Cấu trúc dự án

```
assets/blocklist.txt             20k host chặn quảng cáo
assets/EcoBrowse.ico             icon ứng dụng 16–256 px
src/EcoBrowse.Core/              logic thuần, test được trên mọi OS
  AdBlock/  Extensions/  Memory/  Navigation/  Settings/  Tabs/
src/EcoBrowse.Core.Tests/        console test runner (exit code = số fail)
src/EcoBrowse.App/               WinForms + WebView2
  Core/       BrowserEnvironment, WebViewPool, ExtensionManager, DownloadTracker, ProcessTree
  Core/Extensions/  CrxInstaller
  UI/         MainForm, TabStrip, Omnibox, Glyph, FlatToolButton, Theme, các form phụ
tools/build.ps1                  test + build/publish
tools/make-icon.py               tạo lại assets/EcoBrowse.ico
tools/bench.ps1                  đo RAM/CPU thật
```

---

## Xử lý sự cố

| Triệu chứng | Cách xử lý |
|---|---|
| “Không khởi tạo được WebView2” | Cài WebView2 Runtime: `winget install Microsoft.EdgeWebView2Runtime` |
| App không mở, không báo gì | Xem `%LOCALAPPDATA%\EcoBrowse\logs\ecobrowse.log` |
| Menu extension báo runtime cũ | Cập nhật Edge/WebView2 Runtime (cần ≥ 120.0.2210.55) |
| Video/một số site lỗi | `--process-per-site` đôi khi ảnh hưởng; sửa `BuildArguments` rồi build lại |
| RAM vẫn cao | Giảm `MaxLiveViews`, đóng tab nặng, bật Data Saver, tránh video 4K |
| Trang bị chặn trắng | Domain nằm trong blocklist nhưng mở trực tiếp vẫn được; nếu vẫn trắng, tắt nút khiên thử |
| Mở nhiều cửa sổ rồi thoát bị mất tab | Session lưu theo cửa sổ cuối đóng; hiện chưa hỗ trợ nhiều session |
| Mở exe lần hai chỉ hiện “EcoBrowse đang chạy” | Đúng thiết kế: một profile chỉ một tiến trình. Dùng `Ctrl+Shift+N` để mở cửa sổ riêng tư |
| SmartScreen chặn | Exe chưa ký: *More info → Run anyway* |

---

## Giới hạn & hướng phát triển

- Giao diện chưa được kiểm thử trên Windows thật; ưu tiên báo lỗi kèm log.
- Không có: sync, password manager, updater, kéo-thả tab, nhiều profile thường, đọc PDF nâng cao.
- Adblock không có cosmetic filtering; userscript fallback thiếu `GM_*`.
- `Ctrl+Tab`/`Ctrl+1..9`, tab pin, nhóm tab: chưa có.
- Ý tưởng tiếp: bật/tắt cờ Chromium bằng UI, import blocklist từ URL, chặn theo path, extension updater.
