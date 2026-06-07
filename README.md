# THAVYN

Thavyn là dự án hỗ trợ học viên học lái xe tại Việt Nam.

Sản phẩm chính là **Thavyn Installer**: một ứng dụng WinUI 3 đang được xây dựng,
giúp học viên tải đúng bộ cài, làm theo hướng dẫn, kiểm tra phiên bản và xử lý
các lỗi phổ biến an toàn hơn.

## Mô hình sản phẩm

- Chỉ có một sản phẩm dự kiến: `Thavyn Installer`.
- Website hiện tại là trang giới thiệu và theo dõi trạng thái dự án.
- Ứng dụng WinUI 3 đã có shell packaged, solution và project buildable.
- Kiến trúc và threat model của ứng dụng WinUI 3 đã được cập nhật theo code.
- Chưa có bộ cài hoặc link tải chính thức.
- Backend và Supabase chưa được triển khai.

## Trạng thái

- Website React/TypeScript: đang thực hiện.
- WinUI 3 Installer: đã có shell điều hướng, service placeholder và package MSIX.
- Link tải chính thức: chưa cấu hình.
- Kiểm tra phiên bản: dự kiến.
- Xác minh checksum: dự kiến.
- Thông tin liên hệ: chưa cấu hình.

## Cấu trúc

```text
apps/
  web/          Website Vite + React + TypeScript
  winui/        Solution và ứng dụng WinUI 3 packaged
docs/
  winui-plan.md
  asset-source.md
  winui-threat-model.md
AGENTS.md       Quy tắc làm việc trong repository
README.md       Tổng quan dự án
```

## Yêu cầu

- Node.js `^20.19.0` hoặc `>=22.12.0`
- npm 10 trở lên

Máy phát triển hiện tại đã được kiểm tra với Node.js 24 và npm 11.

Toolchain desktop hiện dùng Visual Studio Community 2026, MSBuild và Windows
SDK để build project WinUI 3 do Visual Studio tạo. Project tham chiếu Windows
App SDK `2.1.3`; máy chạy bản packaged cần Windows App Runtime 2.1.

## Build ứng dụng Windows

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" `
  .\apps\winui\ThavynInstaller.sln `
  -restore -t:Build -p:Configuration=Debug -p:Platform=x64
```

App đang giữ mô hình packaged. Mở `apps/winui/ThavynInstaller.sln`, chọn
`Debug | x64` và profile package để chạy.

## Chạy website

```powershell
cd apps\web
npm install
npm run dev
```

Vite sẽ in địa chỉ truy cập trong terminal, mặc định thường là
`http://localhost:5173`.

## Kiểm tra trước khi bàn giao

```powershell
cd apps\web
npm run lint
npm run build
```

## Nguyên tắc an toàn

- Không đưa khóa API, token, mật khẩu hoặc URL riêng tư vào repository.
- Không công bố link tải khi chưa xác minh file, phiên bản và nguồn cung cấp.
- Thavyn Installer trong tương lai cần kiểm tra phiên bản và checksum trước khi
  cài.
- Nội dung hướng dẫn phải rõ ràng, tự nhiên và phù hợp với học viên Việt Nam.
