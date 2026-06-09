# Threat model: Thavyn Installer

## Executive summary

Thavyn Installer biến metadata và ZIP từ GitHub Releases thành hai phần mềm học lái xe đã chuẩn bị trên máy người dùng. Rủi ro chính là publisher/release bị chiếm quyền, file ZIP độc hại, partial resume stale, ghi sai thư mục, Zip Slip khi giải nén, dependency installer giả mạo và shortcut trỏ sai target. App giảm rủi ro bằng allowlist URL, size/hash/ZIP validation, HTTP Range resume có metadata, staging extraction, path containment, scoped dependency installer detection, exit-code capture, backup trước khi thay app cũ và no-auto-open final app.

## Scope and assumptions

Trong phạm vi:

- `apps/winui/src/ThavynInstaller.App`;
- download/scan/prepare/shortcut của hai sản phẩm;
- filesystem dưới root người dùng chọn.

Ngoài phạm vi:

- website;
- Supabase/backend/auth;
- bảo mật tài khoản GitHub publisher;
- hành vi sau khi người dùng tự bấm `Mở phần mềm`.

Giả định:

- app chạy dưới user Windows thường;
- release repo là `TeoSushi1014/drivebox-assets`;
- metadata GitHub và ZIP là input không tin cậy;
- digest GitHub cùng trust boundary với publisher, chưa phải chữ ký độc lập.

## System model

```mermaid
flowchart LR
    U["Người dùng"] --> UI["WinUI shell"]
    UI --> SET["Settings service"]
    SET --> ROOT["Thavyn root"]
    UI --> GH["GitHub API"]
    GH --> MAP["Product mapper"]
    MAP --> SCAN["Existing scanner"]
    SCAN --> PKG["packages"]
    UI --> DL["Download service"]
    DL --> CDN["GitHub assets"]
    DL --> PKG
    PKG --> VAL["Hash and ZIP validation"]
    VAL --> PREP["Safe preparation"]
    PREP --> APP["apps folder"]
    PREP --> DESK["Desktop shortcut"]
```

## Trust boundaries

| Boundary | Data | Controls |
| --- | --- | --- |
| User -> FolderPicker | local path | reject root drive, Windows, Program Files, reparse points |
| GitHub API -> app | release JSON | fixed endpoint, response cap, DTO parsing |
| GitHub asset redirect -> app | binary stream | HTTPS, host allowlist, manual redirect validation |
| Network -> partial file | bytes | expected size, `.partial`, resume metadata, no final until validated |
| Partial -> resumed stream | byte offset | HTTP Range, require `206`, ETag/Last-Modified checks |
| ZIP -> staging | archive entries | normalize paths, reject absolute/`..`, containment check |
| Dependency ZIP -> installer process | validated dependency `.exe` | run only installer detected inside extracted dependency folder; capture exit code; no hidden UAC |
| Staging -> apps | files | backup old install, copy after validation |
| App -> Desktop shortcut | `.lnk` target | target EXE must exist; final app is not auto-opened |

## Assets

| Asset | Why it matters | Objective |
| --- | --- | --- |
| Product mapping | chọn đúng ZIP cho đúng sản phẩm | Integrity |
| Downloaded ZIP | có thể chứa EXE hoặc archive độc hại | Integrity/Availability |
| `.partial` + metadata | quyết định resume có an toàn không | Integrity |
| App folders | chứa phần mềm cuối | Integrity |
| `.pt` videos | mô phỏng cần đúng vị trí | Integrity/Availability |
| Dependency installers | VC++/K-Lite required for simulation runtime | Integrity/Availability |
| Desktop shortcut | có thể dẫn người dùng chạy sai file | Integrity |
| Diagnostics | giúp debug nhưng không lộ signed URL | Confidentiality/Integrity |

## Top threats

| ID | Threat | Existing controls | Gaps | Priority |
| --- | --- | --- | --- | --- |
| TM-001 | Publisher bị chiếm và thay asset/digest | fixed repo, user action, no auto-run, hash/ZIP validation | digest chưa độc lập | High |
| TM-002 | Asset sai được map vào sản phẩm | requirement aliases độc lập, fail closed | cần fixture tests theo release thực | Medium |
| TM-003 | Partial stale bị append sau restart | metadata asset/URL/size/hash, ETag/Last-Modified, require `206` | server không có strong validator thì phải tải lại | Medium |
| TM-004 | Zip Slip ghi ra ngoài staging | reject absolute/drive/`..`, containment check | cần fuzz thêm archive lạ | High |
| TM-005 | `.pt` nằm sai folder làm app mô phỏng lỗi | routing bắt buộc vào `videos`, harness kiểm tra | cần kiểm thử với full real package | Medium |
| TM-006 | Shortcut trỏ sai hoặc tạo khi thiếu EXE | chỉ tạo sau khi target exists | COM/policy có thể chặn shortcut | Medium |
| TM-007 | User chọn folder hệ thống | folder policy reject Windows/Program Files/root/reparse | ancestor race vẫn là local-user risk | Medium |
| TM-008 | Dependency ZIP chứa installer giả mạo hoặc path ngoài phạm vi | chỉ detect `.exe` trong dependency ZIP đã validate; filter theo requirement key; capture exit code | digest vẫn cùng trust boundary với publisher | High |
| TM-009 | Diagnostics lộ private redirect URL | redacts HTTP URLs, records host only | logs file chưa triển khai sâu | Low |
| TM-010 | Final app bị auto-open sau cài đặt | final app Process.Start chỉ nằm sau nút `Mở phần mềm` explicit | cần UI regression test thủ công | Medium |

## Abuse paths

1. Attacker kiểm soát release, đổi ZIP và digest, người dùng tải file hợp lệ theo metadata. Với dependency ZIP, app có thể chạy installer sau consent nên impact cao hơn; cần chữ ký độc lập để giảm tiếp.
2. Attacker tạo ZIP có `../AppData/...`; extractor normalize và reject trước khi ghi.
3. Local process sửa `.partial.json`; downloader phát hiện asset/URL/size/hash mismatch và không append.
4. Server bỏ qua Range và trả `200 OK`; downloader báo cần tải lại từ đầu, không nối vào partial.
5. ZIP video đặt `.pt` ở root; preparation chỉ move `.pt` vào `apps\mo-phong-120\videos`.
6. Dependency ZIP chứa nhiều `.exe`; app chỉ chọn installer theo requirement key và tên file dự kiến trong thư mục extract của ZIP đó, không scan nơi khác.
7. Shortcut creation bị policy chặn; app báo thân thiện và vẫn cho mở thư mục/app đã chuẩn bị.

## Focus paths

| Path | Reason |
| --- | --- |
| `Services/DownloadService.cs` | network, Range resume, partial finalization |
| `Services/ExistingPackageScanner.cs` | restart detection and legacy migration |
| `Services/InstallPreparationService.cs` | extraction, dependency install policy, `.pt` routing, shortcut policy |
| `Services/DependencyInstallerRunner.cs` | process invocation and exit code capture |
| `Infrastructure/SafeZipExtractor.cs` | Zip Slip controls |
| `Infrastructure/AppPaths.cs` | root validation and containment |
| `ViewModels/DownloadQueueViewModel.cs` | product state transitions |
| `Views/PackagesPage.xaml.cs` | consent dialog and no-auto-open boundary |

## Residual risk

- Không thể chứng minh publisher asset là sạch nếu digest cùng nguồn với asset.
- Dependency installer chạy theo trust boundary của GitHub publisher; cần signing/checksum độc lập để giảm rủi ro supply-chain.
- Shortcut COM phụ thuộc chính sách Windows.
- Chưa có metered-network detection.
- Cần thêm UI automation cho keyboard/high-contrast/resize.
