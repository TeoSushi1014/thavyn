# Kế hoạch triển khai Thavyn Installer

## 1. Mục tiêu

Xây dựng một ứng dụng WinUI 3 bằng C# giúp học viên:

1. Xem các gói được công bố trong GitHub Releases.
2. Chọn rõ ràng gói cần tải.
3. Theo dõi tiến độ và hủy tải.
4. Kiểm tra tính toàn vẹn của file khi có checksum đáng tin cậy.
5. Mở thư mục tải xuống và đọc hướng dẫn cài đặt.

MVP không tự tải, tự giải nén hoặc tự chạy installer.

## 2. Dữ liệu và giả định

- Owner GitHub cố định: `TeoSushi1014`.
- Repository cố định: `drivebox-assets`.
- API metadata:
  `https://api.github.com/repos/TeoSushi1014/drivebox-assets/releases`.
- Dùng API công khai, không yêu cầu token.
- Mỗi release có thể có không, một hoặc nhiều asset.
- Không suy luận loại gói chỉ từ thứ tự release.
- Kích thước asset có thể vượt 1 GB, do đó phải hiển thị dung lượng trước khi
  tải và hỗ trợ hủy.

## 3. Packaging và dependency

### Packaging

MVP hiện dùng mô hình **packaged single-project MSIX** do Visual Studio tạo:

- giữ package identity và luồng deploy/F5 chuẩn của WinUI 3;
- build local bằng solution `apps/winui/ThavynInstaller.sln`;
- chưa chuyển sang unpackaged cho đến khi có quyết định phân phối rõ ràng;
- mọi hướng dẫn chạy phải dùng profile package, không trộn hai mô hình.

### MVVM

Đề xuất dùng `CommunityToolkit.Mvvm` thông qua template chính thức:

- `ObservableObject` cho trạng thái loading/error/progress;
- `AsyncRelayCommand` cho refresh và download;
- command có thể hủy cho tác vụ mạng dài;
- giảm code lặp cho một codebase do sinh viên bảo trì.

Không thêm UI toolkit khác. `NavigationView`, `ListView`, `InfoBar`,
`ProgressBar`, `ContentDialog`, `CommandBar` và `FolderPicker` nên dùng control
WinUI gốc.

## 4. Cấu trúc dự kiến

```text
apps/winui/
  ThavynInstaller.sln
  README.md
  src/
    ThavynInstaller.App/
      App.xaml
      App.xaml.cs
      MainWindow.xaml
      MainWindow.xaml.cs
      Assets/
      Infrastructure/
        AppPaths.cs
        FileNameSanitizer.cs
        ServiceRegistration.cs
      Models/
        GitHubRelease.cs
        ReleaseAsset.cs
        DownloadJob.cs
        ChecksumResult.cs
        AppSettings.cs
      Services/
        GitHubReleaseService.cs
        DownloadService.cs
        ChecksumService.cs
        SettingsService.cs
        ErrorService.cs
      ViewModels/
        ShellViewModel.cs
        HomeViewModel.cs
        AssetsViewModel.cs
        DownloadsViewModel.cs
        SafetyViewModel.cs
        SettingsViewModel.cs
      Views/
        HomePage.xaml
        AssetsPage.xaml
        DownloadsPage.xaml
        SafetyPage.xaml
        SettingsPage.xaml
  tests/
    ThavynInstaller.Core.Tests/
```

Tách logic mạng và file khỏi XAML để có thể test mà không khởi động UI.

## 5. Shell và trải nghiệm

### MainWindow

- Một cửa sổ chính.
- `NavigationView` bên trái với các mục:
  - Tổng quan
  - Danh sách gói cài đặt
  - Hàng đợi tải xuống
  - An toàn và checksum
  - Cài đặt
- Mica làm nền dài hạn khi hệ thống hỗ trợ; fallback dùng system brush.
- Hỗ trợ light, dark và high contrast bằng theme resources.
- Không dùng custom title bar ở MVP nếu title bar mặc định đã đáp ứng.

### Home

- Tên: `Thavyn Installer`.
- Trạng thái: `Đang phát triển`.
- Mô tả ngắn bằng tiếng Việt.
- Tóm tắt số release, số asset và trạng thái mạng sau lần refresh.
- Không có nút tải nhanh gây nhầm lẫn.

### Danh sách gói cài đặt

Các trạng thái:

- loading: `Đang tải dữ liệu từ GitHub Releases`;
- empty: không có release/asset phù hợp;
- error: `Không thể tải danh sách phát hành` và
  `Vui lòng kiểm tra kết nối mạng`;
- ready: nhóm theo release, hiển thị tên/tag/ngày và asset.

Mỗi asset hiển thị:

- tên file;
- dung lượng;
- loại nội dung nếu có;
- trạng thái checksum;
- checkbox chọn gói;
- không suy luận rằng mọi release chỉ có một asset.

### Hàng đợi tải

Trạng thái job:

```text
Queued -> Downloading -> Completed
                      -> Cancelled
                      -> Failed
```

Quy tắc:

- `Bắt đầu tải` chỉ bật khi có asset được chọn.
- Không bắt đầu tải trong constructor hoặc khi page load.
- Hiển thị tổng byte và tiến độ nếu server cung cấp `Content-Length`.
- `Tạm dừng/Hủy tải` ở MVP thực hiện cancellation; resume tải là giai đoạn sau.
- File đang tải dùng hậu tố `.partial`.
- Chỉ rename sang tên cuối sau khi stream hoàn tất và flush thành công.

### An toàn/checksum

- `Kiểm tra phiên bản`
- `Xác minh checksum`
- `Chưa có mã kiểm tra`
- trạng thái: Unknown, Missing, Computing, Verified, Mismatch, Error.

MVP có thể tính SHA-256 của file cục bộ. Việc so sánh chỉ được đánh dấu
`Verified` khi checksum kỳ vọng đến từ một nguồn đã định nghĩa và parse thành
công. Checksum nằm cùng release với asset giúp phát hiện lỗi truyền tải nhưng
không bảo vệ đầy đủ trước tài khoản phát hành bị chiếm quyền.

### Cài đặt

- thư mục tải mặc định trong thư mục Downloads của người dùng;
- chọn thư mục bằng `FolderPicker`;
- `Mở thư mục tải xuống`;
- clear cache: placeholder có nhãn rõ;
- retry count: placeholder có nhãn rõ.

## 6. Thiết kế service

### GitHubReleaseService

Trách nhiệm:

- dùng một `HttpClient` được tái sử dụng;
- endpoint owner/repo là hằng số nội bộ, không nhận URL tùy ý từ UI;
- gửi `User-Agent`, `Accept: application/vnd.github+json` và API version;
- parse JSON bằng `System.Text.Json`;
- bỏ qua draft; prerelease cần hiển thị rõ hoặc bị loại theo policy;
- hỗ trợ cancellation và giới hạn response metadata 4 MiB;
- xử lý timeout, DNS, TLS, HTTP `403`, `404`, `429` và JSON lỗi;
- chuẩn hóa text hiển thị và chỉ giữ release URL HTTPS thuộc repository cố
  định;
- không log toàn bộ response hoặc URL có query nhạy cảm trong tương lai.

Trạng thái hiện tại:

- đã triển khai request metadata ẩn danh;
- tải một lần khi mở trang Gói cài đặt, không có refresh loop;
- refresh thủ công qua `Tải lại danh sách`;
- parse `digest` SHA-256 như expected metadata;
- chưa triển khai pagination, `ETag` hoặc cache;
- tuyệt đối chưa gọi `browser_download_url`.

### DownloadService

API dự kiến:

```csharp
Task<DownloadResult> DownloadAsync(
    ReleaseAsset asset,
    string destinationDirectory,
    IProgress<DownloadProgress> progress,
    CancellationToken cancellationToken);
```

Yêu cầu:

- chỉ chấp nhận asset đã parse từ repository cố định;
- URL phải là HTTPS và đúng đường dẫn release của owner/repo;
- chuẩn hóa tên file bằng `Path.GetFileName`;
- từ chối tên rỗng, reserved name và đường dẫn thoát thư mục;
- chống ghi đè ngoài ý muốn;
- kiểm tra reparse point/symlink ở thư mục đích khi phù hợp;
- stream trực tiếp ra disk, không giữ file trong memory;
- ghi file `.partial`, cleanup có kiểm soát khi cancel/fail;
- không gọi `Process.Start` sau khi tải.

### ChecksumService

```csharp
Task<ChecksumResult> ComputeSha256Async(
    string filePath,
    CancellationToken cancellationToken);
```

- dùng stream async;
- trả checksum dạng hex chuẩn hóa;
- so sánh constant-time nếu có expected checksum hợp lệ;
- không đánh dấu verified khi expected checksum thiếu.

### SettingsService

- lưu download folder và preference không nhạy cảm;
- có thể dùng storage gắn với package identity sau khi định dạng settings được
  chốt;
- ghi settings nguyên tử;
- không lưu token, cookie hoặc private URL.

### ErrorService

Chuyển lỗi kỹ thuật thành thông báo tiếng Việt:

- timeout/mất mạng;
- API rate limit;
- hết dung lượng;
- không có quyền ghi;
- checksum mismatch;
- file bị khóa;
- thao tác bị hủy.

Chi tiết exception phục vụ debug không được đưa nguyên văn vào thông báo cho
người dùng.

## 7. Luồng dữ liệu

```text
Người dùng -> chọn Refresh
Ứng dụng -> GitHub REST API -> metadata release/asset
Ứng dụng -> validate và hiển thị metadata
```

Luồng dưới đây vẫn là giai đoạn tương lai:

```text
Người dùng -> chọn asset -> xác nhận dung lượng/thư mục
Ứng dụng -> browser_download_url -> file .partial
Ứng dụng -> SHA-256 cục bộ -> đối chiếu expected digest
Người dùng -> tự quyết định bước cài đặt tiếp theo
```

## 8. Giai đoạn triển khai

### Giai đoạn 0: Toolchain

- hoàn tất: project packaged đã được tạo bằng Visual Studio;
- hoàn tất: solution đặt tại `apps/winui/ThavynInstaller.sln`;
- cần duy trì build và launch verification trên `Debug | x64`.

### Giai đoạn 1: Shell

- hoàn tất: `NavigationView`, service registry không side effect và theme resources;
- hoàn tất: năm trang với trạng thái empty/disabled rõ ràng;
- cần duy trì launch verification sau mỗi thay đổi XAML.

### Giai đoạn 2: Metadata

- hoàn tất: models và `GitHubReleaseService`;
- hoàn tất: initial load, refresh thủ công và cancellation;
- hoàn tất: loading/error/empty/ready UI;
- hoàn tất: phân loại gói, format MiB/GiB và cảnh báo dung lượng lớn;
- hoàn tất: parse expected SHA-256 từ trường `digest`;
- cần bổ sung: fixture/unit test riêng, pagination và `ETag`;
- không tải asset.

### Giai đoạn 3: Download

- queue, progress, cancellation và `.partial`;
- test bằng local HTTP fixture nhỏ, không dùng asset nhiều GB;
- xác nhận không auto-execute.

### Giai đoạn 4: Checksum/settings

- SHA-256 local;
- folder picker và open folder;
- checksum expected vẫn là optional/missing đến khi nguồn công bố rõ.

### Giai đoạn 5: Hardening

- path/reparse-point tests;
- redirect/host validation;
- disk space warning;
- retry có backoff;
- accessibility, high contrast và localized resources.

## 9. Tiêu chí xác minh

- `dotnet restore` và `dotnet build` thành công trên x64.
- App mở cửa sổ thật với title `Thavyn Installer`.
- Refresh metadata không block UI thread.
- Metadata API lỗi phải được chuyển thành thông báo tiếng Việt, không đưa raw
  exception ra UI.
- Không có download khi startup.
- Cancel để lại không có file hoàn chỉnh giả.
- File checksum mismatch không được đánh dấu an toàn.
- Không có token, secret, Supabase hoặc backend.
- Không test bằng asset lớn; dùng metadata API và fixture nhỏ.
