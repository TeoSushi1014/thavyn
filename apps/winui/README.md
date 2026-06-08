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
- đọc metadata GitHub Releases bằng API công khai, không dùng token;
- trạng thái loading, error, empty và ready cho trang Gói cài đặt;
- phân loại gói, dung lượng và trạng thái checksum chưa đối chiếu;
- các service tải xuống/checksum/settings vẫn ở trạng thái fail-closed;
- title và tên package hiển thị là `Thavyn Installer`.

Chưa có:

- tải file, hàng đợi thật hoặc file `.partial`;
- tính/đối chiếu checksum;
- lưu cài đặt;
- tự mở hoặc chạy installer.

Ứng dụng chỉ gửi request metadata đến endpoint cố định khi người dùng mở trang
Gói cài đặt lần đầu hoặc bấm `Tải lại danh sách`. Không có request asset, ghi
file hoặc thực thi installer.

## Metadata GitHub

Nguồn duy nhất hiện được cấu hình:

```text
https://api.github.com/repos/TeoSushi1014/drivebox-assets/releases
```

Request dùng `User-Agent: ThavynInstaller/0.1`,
`Accept: application/vnd.github+json` và API version `2022-11-28`. Response
được giới hạn 4 MiB, có timeout, cancellation và thông báo lỗi tiếng Việt.
Tên, tag và content type chỉ được dùng để hiển thị sau khi loại ký tự điều
khiển và giới hạn độ dài.

GitHub hiện công bố `digest` SHA-256 cho các asset quan sát được. Ứng dụng lưu
digest này như expected metadata nhưng vẫn hiển thị `Chưa kiểm tra checksum`
vì chưa có file cục bộ để tính và đối chiếu.

Package manifest khai báo `internetClient` để cho phép kết nối HTTPS outbound
đến GitHub API. Không khai báo khả năng nhận kết nối mạng inbound.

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

`ServiceRegistry` chỉ khởi tạo các object không có side effect.
`GitHubReleaseService` thực hiện HTTP metadata theo thao tác của trang Gói cài
đặt. `DownloadService`, `ChecksumService` và `SettingsService` chưa thực hiện
ghi file, tính checksum hoặc khởi chạy process.

## Tài liệu

- [Kế hoạch triển khai](../../docs/winui-plan.md)
- [Nguồn asset](../../docs/asset-source.md)
- [Threat model](../../docs/winui-threat-model.md)
