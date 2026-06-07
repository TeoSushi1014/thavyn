# Thavyn Installer for Windows

Ứng dụng desktop WinUI 3 của dự án Thavyn. Project hiện là **packaged
single-project MSIX**, nhắm đến Windows x64 cho vòng phát triển hiện tại.

## Trạng thái

Đã có:

- solution tại `apps/winui/ThavynInstaller.sln`;
- project tại `src/ThavynInstaller.App/ThavynInstaller.App.csproj`;
- shell `NavigationView` với giao diện tiếng Việt;
- các trang Tổng quan, Gói cài đặt, Hàng đợi tải, An toàn & kiểm tra và Cài đặt;
- cấu trúc `Views`, `ViewModels`, `Models`, `Services`, `Infrastructure`, `Assets`;
- các service placeholder ở trạng thái fail-closed;
- title và tên package hiển thị là `Thavyn Installer`.

Chưa có:

- request GitHub Releases;
- tải file, hàng đợi thật hoặc file `.partial`;
- tính/đối chiếu checksum;
- lưu cài đặt;
- tự mở hoặc chạy installer.

Không có chức năng mạng hoặc tải file nào chạy khi khởi động.

## Build

Yêu cầu hiện tại:

- Visual Studio Community 2026 18.4 với workload WinUI/Windows App SDK;
- Windows SDK 10.0.26100;
- Windows App SDK `2.1.3` và Windows SDK Build Tools `10.0.26100.4654`
  (được restore qua NuGet);
- Windows App Runtime 2.1 để deploy và chạy bản packaged.

Chạy từ thư mục gốc repository:

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" `
  .\apps\winui\ThavynInstaller.sln `
  -restore -t:Build -p:Configuration=Debug -p:Platform=x64
```

Hoặc mở solution trong Visual Studio:

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\devenv.exe" `
  .\apps\winui\ThavynInstaller.sln
```

Chọn `Debug`, `x64`, profile `ThavynInstaller.App (Package)` rồi chạy bằng
`F5`. Không dùng profile `Unpackaged` trong giai đoạn này.

## Kiến trúc hiện tại

```text
apps/winui/
  ThavynInstaller.sln
  src/
    ThavynInstaller.App/
      App.xaml
      MainWindow.xaml
      Assets/
      Infrastructure/
      Models/
      Services/
      ViewModels/
      Views/
```

`ServiceRegistry` chỉ khởi tạo các object không có side effect. Mỗi service
hiện chỉ công bố `ServiceStatus` với `IsAvailable = false`; không service nào
thực hiện HTTP, ghi file, tính checksum hoặc khởi chạy process.

## Tài liệu

- [Kế hoạch triển khai](../../docs/winui-plan.md)
- [Nguồn asset](../../docs/asset-source.md)
- [Threat model](../../docs/winui-threat-model.md)
