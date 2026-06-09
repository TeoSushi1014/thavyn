# Thavyn Installer for Windows

Ứng dụng WinUI 3 unpackaged self-contained giúp học viên và phụ huynh tải, kiểm tra và chuẩn bị hai phần mềm học lái xe từ GitHub Releases. Ứng dụng không có backend, không dùng Supabase, không lưu token, không tự mở phần mềm cuối sau khi cài đặt, và chỉ tự chạy dependency installer bắt buộc của gói mô phỏng sau khi người dùng xác nhận `Tải và cài đặt`.

## Sản phẩm

Ứng dụng chỉ hiển thị hai sản phẩm người dùng:

1. `Phần mềm 600 câu lý thuyết`
2. `Phần mềm mô phỏng 120 tình huống`

Các ZIP nội bộ như video chapter, VC++ runtime và K-Lite codec chỉ xuất hiện trong `Chi tiết kỹ thuật`.

## Layout thư mục

Root mặc định:

```text
D:\Thavyn
```

Nếu không có ổ `D:\`, ứng dụng tự fallback về `%USERPROFILE%\Downloads\Thavyn`.

Layout cuối:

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

Nếu ZIP cũ nằm trực tiếp trong `<ThavynRoot>`, scanner kiểm tra kích thước, SHA-256 nếu có và ZIP central directory trước khi chuyển sang `packages`. Scanner không xóa file hợp lệ âm thầm và không ghi đè khi có xung đột.

## Luồng chính

```text
Tải và cài đặt
  -> tải ZIP vào packages
  -> kiểm tra size/hash/ZIP
  -> giải nén qua staging
  -> cài dependency bắt buộc của gói mô phỏng nếu có
  -> sắp xếp app/videos
  -> tạo shortcut Desktop
  -> Đã sẵn sàng
```

`Mở phần mềm` chỉ xuất hiện sau khi chuẩn bị xong và chỉ chạy khi người dùng bấm trực tiếp.

## Pause và resume

Download dùng `.partial` và metadata JSON cạnh file:

- URL gốc;
- host cuối tin cậy nếu có;
- tổng dung lượng dự kiến;
- số byte đã tải;
- ETag;
- Last-Modified;
- SHA-256 dự kiến nếu có;
- asset id/name/tag.

Khi tiếp tục, app gửi HTTP Range từ độ dài `.partial`. App chỉ append nếu máy chủ trả `206 Partial Content` đúng offset và metadata không đổi. Nếu server từ chối Range hoặc metadata lệch, app giữ partial và báo cần tải lại từ đầu; app không append vào partial stale.

## Chuẩn bị phần mềm

- `PhamMemTuLuyen_600Cau_BCA.zip` được giải nén vào `apps\600-cau` và phải tìm thấy `TuluyenSathachLyThuyet.exe`.
- `app_ontapmophong_core_v1.0.zip` được giải nén vào `apps\mo-phong-120` và phải tìm thấy `OnTapMoPhong.exe`.
- Mọi `.pt` từ video packs luôn được chuyển vào `apps\mo-phong-120\videos`.
- Dependency ZIP được giải nén vào `apps\mo-phong-120\_dependencies`.
- `dependency_vc_redist_2017_x64` và `dependency_klite_codec_1905_full` là thành phần bắt buộc của gói mô phỏng. Sau khi người dùng xác nhận `Tải và cài đặt`, app chỉ chạy installer `.exe` được phát hiện trong dependency ZIP đã xác minh.
- VC++ Redistributable dùng silent arguments đã biết cho `vc_redist/vcredist`; K-Lite Codec chạy installer UI bình thường nếu chưa xác minh silent switches. Windows có thể hiện UAC/admin prompt.
- Exit code của dependency installer được capture. Mã thành công hoặc đã cài sẵn được tiếp tục; mã lỗi làm gói mô phỏng chưa được đánh dấu `Đã sẵn sàng` và người dùng có thể bấm `Thử cài lại thành phần phụ trợ`.

Giải nén luôn dùng staging dưới `<ThavynRoot>\.staging\<product>`. Entry ZIP bị từ chối nếu là absolute path, chứa `..`, chứa drive-root path hoặc thoát khỏi staging sau khi normalize.

## Shortcut

Shortcut chỉ được tạo sau khi EXE đích tồn tại. Nếu Windows/policy chặn tạo shortcut, app vẫn đánh dấu phần mềm đã chuẩn bị và báo:

```text
Đã chuẩn bị xong phần mềm, nhưng không thể tạo lối tắt trên Desktop. Bạn vẫn có thể mở từ thư mục cài đặt.
```

## Build và kiểm thử

```powershell
dotnet build .\apps\winui\ThavynInstaller.sln -c Debug -p:Platform=x64
dotnet run --project .\apps\winui\tests\ThavynInstaller.CoreChecks\ThavynInstaller.CoreChecks.csproj -c Debug
```

Kiểm thử metadata/range thật:

```powershell
dotnet run --project .\apps\winui\tests\ThavynInstaller.CoreChecks\ThavynInstaller.CoreChecks.csproj -c Debug -- --real
```

Kiểm thử ZIP có sẵn trong thư mục mặc định và chuẩn bị app:

```powershell
dotnet run --project .\apps\winui\tests\ThavynInstaller.CoreChecks\ThavynInstaller.CoreChecks.csproj -c Debug -- --existing --prepare
```

## Publish production

Mô hình phát hành ưu tiên là unpackaged self-contained x64. Lệnh publish tạo thư mục chạy trực tiếp trên ổ D:

```powershell
dotnet publish .\apps\winui\src\ThavynInstaller.App\ThavynInstaller.App.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -p:PublishProfile=win-x64 -p:PublishDir=D:\ThavynPublish\win-x64\
```

File chạy chính:

```text
D:\ThavynPublish\win-x64\ThavynInstaller.App.exe
```

## Giới hạn còn lại

- Chưa có nguồn chữ ký/checksum độc lập ngoài GitHub publisher.
- Chưa có kiểm tra metered network.
- Một số kiểm thử UI như resize, keyboard-only và high contrast vẫn cần kiểm thử thủ công trên app unpackaged.
