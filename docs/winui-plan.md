# Kế hoạch WinUI: Thavyn Installer

## Mục tiêu

Thavyn Installer là app WinUI 3 unpackaged self-contained cho học viên lái xe và phụ huynh. App chỉ có hai mục điều hướng:

- `Tải phần mềm`
- `Cài đặt`

App chỉ có hai sản phẩm người dùng:

1. `Phần mềm 600 câu lý thuyết`
2. `Phần mềm mô phỏng 120 tình huống`

Các component nội bộ không trở thành sản phẩm riêng.

## Mô hình thư mục

Root mặc định là `D:\Thavyn` khi ổ `D:\` sẵn sàng; nếu không có ổ D, app fallback về `%USERPROFILE%\Downloads\Thavyn`. Người dùng có thể đổi root trong `Cài đặt`; lựa chọn được lưu qua local settings và fallback file trong `%LOCALAPPDATA%\ThavynInstaller`.

Root được từ chối nếu là:

- root ổ đĩa;
- `C:\Windows` hoặc thư mục con;
- `Program Files` hoặc thư mục con;
- reparse point hoặc nằm dưới reparse point.

Layout:

```text
<ThavynRoot>
├── packages
├── apps
│   ├── 600-cau
│   └── mo-phong-120
│       ├── videos
│       └── _dependencies
└── logs
```

## Tải xuống và resume

`DownloadService` dùng:

- HTTPS allowlist cho `github.com`, GitHub asset API và `release-assets.githubusercontent.com`;
- `ResponseHeadersRead`;
- buffer 256 KiB;
- `.partial`;
- `.partial.json` cho resume metadata;
- HTTP Range khi tiếp tục;
- `206 Partial Content` bắt buộc khi resume;
- ETag/Last-Modified để phát hiện partial stale;
- final move chỉ sau khi byte count hợp lệ.

Nếu partial không khớp metadata hoặc server không hỗ trợ resume, app báo cần tải lại từ đầu và không append.

## Quét file có sẵn

Khi mở `Tải phần mềm` hoặc bấm `Quét lại tệp đã có`, app:

1. đọc GitHub Releases;
2. map đúng hai sản phẩm;
3. scan `<root>` và `<root>\packages`;
4. so tên file kỳ vọng;
5. so size nếu metadata có size;
6. so SHA-256 nếu metadata có digest;
7. đọc ZIP central directory;
8. chuyển ZIP hợp lệ từ root cũ vào `packages` nếu không có xung đột.

File hợp lệ được đánh dấu `Đã tải`. File không hợp lệ không bị xóa âm thầm.

## Chuẩn bị/cài đặt

Flow của product card:

```text
Chưa tải -> Đang tải -> Tạm dừng -> Đã tải -> Đang giải nén -> Đang cài thành phần phụ trợ -> Đang sắp xếp dữ liệu video -> Đang tạo lối tắt -> Đã sẵn sàng -> Lỗi
```

`InstallPreparationService`:

- giải nén vào `.staging`;
- chặn Zip Slip;
- backup thư mục app cũ vào `_backups` trước khi thay;
- với gói mô phỏng, giải nén `dependency_vc_redist_2017_x64` và `dependency_klite_codec_1905_full` vào `_dependencies`;
- phát hiện installer `.exe` chỉ bên trong dependency ZIP đã xác minh;
- chạy VC++ Redistributable bằng silent switches đã biết, chạy K-Lite Codec bằng UI bình thường khi chưa xác minh silent switches;
- chờ từng dependency installer kết thúc, capture exit code, và fail closed nếu không thể chạy an toàn;
- copy app core vào final folder;
- chuyển mọi `.pt` vào `apps\mo-phong-120\videos`;
- tạo Desktop shortcut sau khi EXE đích tồn tại;
- không tự mở `OnTapMoPhong.exe` hoặc `TuluyenSathachLyThuyet.exe`.

## Shortcut và mở phần mềm

Shortcut Desktop dùng Windows Script Host COM nếu khả dụng. Thất bại shortcut không làm hỏng quá trình chuẩn bị: app báo người dùng có thể mở từ thư mục cài đặt.

`Mở phần mềm` dùng `Process.Start` chỉ trong handler của nút người dùng bấm, sau khi trạng thái là `Đã sẵn sàng`.

## Diagnostics

Diagnostics ghi:

- product/component;
- stage: `ScanningExistingFiles`, `Downloading`, `Paused`, `Resuming`, `ValidatingZip`, `Extracting`, `MovingVideoFiles`, `CreatingShortcut`;
- source ZIP path;
- target path;
- bytes, expected size;
- checksum expected/computed;
- ZIP entry count;
- exception type/message.

Thông báo ngắn tiếng Việt hiển thị trên card; chi tiết nằm sau `Xem chi tiết lỗi`.

## Verification

Harness local kiểm tra:

- filename sanitization;
- path containment;
- root layout;
- ZIP validation;
- Zip Slip rejection;
- scanner/migration file cũ;
- `.pt` routing vào `videos`;
- dependency folder;
- dependency installer detection từ ZIP đã xác minh;
- controlled dependency runner invocation và exit code capture;
- product preparation không tự mở final app.

Nhánh `--real` kiểm tra GitHub metadata, Range probe và pause giữ `.partial` + metadata. Nhánh `--existing --prepare` dùng ZIP có sẵn trong thư mục mặc định để chuẩn bị hai sản phẩm.

## Giới hạn

- Chưa có kiểm tra metered network.
- Chưa có checksum/signature độc lập ngoài metadata GitHub.
- Shortcut phụ thuộc chính sách Windows/COM của máy người dùng.
