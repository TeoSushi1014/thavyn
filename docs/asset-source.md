# Nguồn asset cho Thavyn Installer

## Nguồn cố định

- Repository: `TeoSushi1014/drivebox-assets`
- API: `https://api.github.com/repos/TeoSushi1014/drivebox-assets/releases`
- Binary download: `browser_download_url`
- Auth: không token, không secret

Runtime chỉ chấp nhận HTTPS URL thuộc release path của repository trên, GitHub asset API theo id, hoặc redirect cuối tới `release-assets.githubusercontent.com`.

## Hai sản phẩm

### Phần mềm 600 câu lý thuyết

Asset bắt buộc:

```text
PhamMemTuLuyen_600Cau_BCA.zip
```

Sau chuẩn bị:

```text
<ThavynRoot>\apps\600-cau\TuluyenSathachLyThuyet.exe
```

### Phần mềm mô phỏng 120 tình huống

Asset bắt buộc:

```text
app_ontapmophong_core_v1.0.zip
videos_pack_chapter1.zip
videos_pack_chapter2.zip
videos_pack_chapter3.zip
videos_pack_chapter4.zip
videos_pack_chapter5.zip
videos_pack_chapter6.zip
dependency_vc_redist_2017_x64.zip
dependency_klite_codec_1905_full.zip
```

Sau chuẩn bị:

```text
<ThavynRoot>\apps\mo-phong-120\OnTapMoPhong.exe
<ThavynRoot>\apps\mo-phong-120\videos\*.pt
<ThavynRoot>\apps\mo-phong-120\_dependencies
```

Quy tắc quan trọng: mọi `.pt` từ video packs phải nằm trong `videos`, không nằm ở root app mô phỏng.

`dependency_vc_redist_2017_x64.zip` và `dependency_klite_codec_1905_full.zip` là thành phần nội bộ bắt buộc của sản phẩm mô phỏng. Consent tại nút `Tải và cài đặt` bao gồm tải, xác minh, giải nén, cài dependency, sắp xếp video và tạo shortcut. Dependency installer exit code được capture; nếu installer lỗi, gói mô phỏng chưa được đánh dấu sẵn sàng và người dùng có thể thử cài lại thành phần phụ trợ.

## File có sẵn

Khi app mở trang `Tải phần mềm`, scanner kiểm tra:

- `<ThavynRoot>\packages`;
- layout cũ trực tiếp trong `<ThavynRoot>`.

Một ZIP được coi là hợp lệ khi:

1. tên khớp asset kỳ vọng;
2. size khớp metadata nếu có;
3. SHA-256 khớp digest nếu GitHub cung cấp;
4. ZIP central directory đọc được.

ZIP hợp lệ ở layout cũ được chuyển vào `packages` nếu target chưa tồn tại. ZIP không hợp lệ không bị xóa âm thầm.

## Resume metadata

Tải đang dở để lại:

```text
<asset>.zip.partial
<asset>.zip.partial.json
```

Metadata chứa URL gốc, host cuối, expected size, bytes downloaded, ETag, Last-Modified, SHA-256 expected và asset id/name/tag. Resume chỉ tiếp tục khi server trả `206 Partial Content` đúng offset.

## ZIP và EXE

ZIP có thể chứa `.exe`. Thavyn được phép giải nén ZIP, chạy dependency installer bắt buộc của gói mô phỏng sau khi người dùng xác nhận, và tạo shortcut sau khi chuẩn bị xong. Thavyn không tự mở `OnTapMoPhong.exe` hoặc `TuluyenSathachLyThuyet.exe`.

Dependency installer execution policy:

- chỉ chạy `.exe` nằm trong dependency ZIP đã xác minh;
- không scan hoặc chạy `.exe` ở thư mục khác;
- VC++ Redistributable chỉ dùng silent switches cho filename `vc_redist/vcredist`;
- K-Lite Codec chạy installer UI bình thường nếu chưa xác minh silent switches;
- Windows có thể hiện UAC/admin prompt;
- mã lỗi installer làm flow fail closed và cho phép retry.

Safe extraction dùng staging và chặn:

- absolute path;
- `..` traversal;
- drive-root path;
- entry thoát khỏi staging sau normalize.

## Verification commands

Local logic:

```powershell
dotnet run --project .\apps\winui\tests\ThavynInstaller.CoreChecks\ThavynInstaller.CoreChecks.csproj -c Debug
```

GitHub Range/pause:

```powershell
dotnet run --project .\apps\winui\tests\ThavynInstaller.CoreChecks\ThavynInstaller.CoreChecks.csproj -c Debug -- --real
```

Existing ZIP and prepare:

```powershell
dotnet run --project .\apps\winui\tests\ThavynInstaller.CoreChecks\ThavynInstaller.CoreChecks.csproj -c Debug -- --existing --prepare
```
