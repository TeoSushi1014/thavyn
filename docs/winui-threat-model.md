# Threat model: Thavyn Installer

## Executive summary

Thavyn Installer hiện có shell WinUI 3 packaged và đọc metadata công khai từ
GitHub Releases. Boundary mạng hiện chỉ nhận JSON tối đa 4 MiB từ endpoint cố
định; chưa có asset download, ghi file, checksum cục bộ hoặc process
execution. Rủi ro runtime chính là metadata không tin cậy gây hiểu nhầm UI
hoặc làm cạn tài nguyên parse. Các threat liên quan asset stream, filesystem
và execution vẫn là rủi ro thiết kế tương lai.

## Scope and assumptions

Trong phạm vi:

- ứng dụng desktop dự kiến tại `apps/winui`;
- GitHub metadata và asset download;
- file local, queue, checksum, settings và thông báo lỗi;
- thiết kế trong `docs/winui-plan.md`;
- nguồn asset trong `docs/asset-source.md`.

Ngoài phạm vi:

- website `apps/web`;
- GitHub account/repository administration;
- backend, Supabase, authentication và multi-tenant service;
- installer con hoặc phần mềm học sau khi người dùng tự chạy.

Giả định:

- app chạy packaged dưới tài khoản Windows thông thường, không cần elevation ở MVP;
- người dùng là học viên trên máy cá nhân;
- metadata và file đi qua HTTPS công khai;
- không có secret/token;
- owner/repository được cố định trong binary;
- app chưa tự giải nén hoặc chạy file.

## Implementation status

- `apps/winui/src/ThavynInstaller.App/MainWindow.xaml` điều hướng giữa năm
  trang local.
- `GitHubReleaseService` chỉ gọi endpoint HTTPS cố định, dùng request ẩn danh,
  timeout, cancellation và giới hạn response 4 MiB.
- Text từ JSON được loại ký tự điều khiển và giới hạn độ dài trước khi hiển
  thị; `browser_download_url` chỉ được giữ khi thuộc đường dẫn release cố định.
- Trang Gói cài đặt gọi metadata một lần khi mở và khi người dùng bấm refresh;
  không có timer hoặc refresh loop.
- Các nút `Chọn gói`, `Tải xuống`, checksum và folder vẫn bị disable.
- `DownloadService`, `ChecksumService` và `SettingsService` vẫn fail-closed.
- Manifest giữ `runFullTrust` cho packaged WinUI desktop và `internetClient`
  cho kết nối HTTPS outbound; không khai báo server/inbound capability.
  Capability `systemAIModels` không liên quan đã bị loại bỏ.

Open questions có thể đổi xếp hạng rủi ro:

- Ai kiểm soát release repository và tài khoản đó có MFA/protected workflow hay
  không?
- Checksum kỳ vọng sẽ được ký/công bố ở trust boundary độc lập nào?
- Phiên bản sau có giải nén hoặc khởi chạy installer hay chỉ mở thư mục?

## System model

### Primary components

- WinUI shell và năm `Views`: tương tác và điều hướng local.
- `GitHubReleaseService`: tải và parse metadata JSON từ endpoint cố định.
- `DownloadService`: placeholder, chưa ghi file.
- `ChecksumService`: placeholder, chưa đọc file hoặc tính SHA-256.
- `SettingsService`: placeholder, chưa lưu dữ liệu.
- GitHub REST API và GitHub release asset CDN.
- Local filesystem.

Evidence: `apps/winui/src/ThavynInstaller.App/MainWindow.xaml`,
`apps/winui/src/ThavynInstaller.App/Infrastructure/ServiceRegistry.cs`,
`apps/winui/src/ThavynInstaller.App/Services/`, `docs/winui-plan.md`.

### Data flows and trust boundaries

- Người dùng -> WinUI: lựa chọn asset, folder, cancel và xác nhận qua UI local.
- WinUI -> GitHub API: HTTPS GET metadata sau khi mở trang hoặc refresh,
  anonymous, custom User-Agent, không auth.
- GitHub API -> app: JSON không tin cậy, được giới hạn 4 MiB, parse bằng typed
  DTO, chuẩn hóa text và validate URL.
- App -> GitHub asset delivery: HTTPS GET file có thể rất lớn và redirect.
- App -> filesystem: tên file, `.partial`, rename, settings và checksum.
- App -> người dùng: trạng thái, cảnh báo, lỗi và quyết định cài đặt thủ công.

#### Diagram

```mermaid
flowchart LR
    U["Người dùng"] --> UI["WinUI shell"]
    UI --> API["GitHub Releases API"]
    API --> RS["Release metadata"]
    RS --> UI
    UI --> DL["Download service"]
    DL --> CDN["GitHub asset delivery"]
    CDN --> DL
    DL --> FS["Local filesystem"]
    FS --> CS["Checksum service"]
    CS --> UI
```

## Assets and security objectives

| Asset | Why it matters | Security objective |
| --- | --- | --- |
| Release metadata | Điều khiển asset, tên, URL và dung lượng hiển thị | I/A |
| Downloaded files | Có thể chứa executable/archive và ảnh hưởng máy người dùng | I/A |
| Expected checksum | Quyết định file có được đánh dấu verified hay không | I |
| Download directory | Ghi sai vị trí có thể ghi đè file người dùng | I/A |
| User trust/status UI | Nhãn sai có thể khiến người dùng chạy file nguy hiểm | I |
| Settings/logs | Không được chứa token hoặc dữ liệu riêng tư trong tương lai | C/I |
| Network/disk resources | Asset lớn có thể gây mất băng thông hoặc đầy disk | A |

## Attacker model

### Capabilities

- remote attacker có thể kiểm soát mạng không tin cậy nhưng không phá TLS theo
  giả định chuẩn;
- attacker có thể chiếm quyền hoặc lạm dụng tài khoản phát hành GitHub;
- metadata/asset names và response fields được coi là input không tin cậy;
- local process khác có thể sửa file, folder hoặc tạo reparse point trong vùng
  người dùng ghi được;
- người dùng có thể chọn folder không phù hợp hoặc nhấn tải file rất lớn.

### Non-capabilities

- không giả định attacker có admin/root từ trước;
- không có server Thavyn public để tấn công;
- không có token/auth session để đánh cắp trong MVP;
- app không nhận URL tùy ý từ internet hoặc UI theo thiết kế;
- app không tự chạy downloaded file theo thiết kế.

## Entry points and attack surfaces

| Surface | How reached | Trust boundary | Notes | Evidence |
| --- | --- | --- | --- | --- |
| Navigation commands | User selects a destination | User -> app | Fixed local route tags only | `apps/winui/src/ThavynInstaller.App/MainWindow.xaml.cs` |
| Releases JSON | Page load or manual refresh | GitHub -> app | Implemented metadata-only; bounded response and typed parsing | `apps/winui/src/ThavynInstaller.App/Services/GitHubReleaseService.cs` |
| Asset stream (future) | User starts download | GitHub/CDN -> app | Not implemented; buttons disabled | `apps/winui/src/ThavynInstaller.App/Views/DownloadQueuePage.xaml` |
| Asset file name | Metadata parsing | Network -> filesystem | Traversal/reserved/collision risk | `docs/winui-plan.md` |
| Download folder | Settings/folder picker | User -> filesystem | Permission/reparse/disk risk | `docs/winui-plan.md` |
| Expected checksum | Future release body/asset | Publisher -> trust UI | Same-boundary compromise risk | `docs/asset-source.md` |
| User commands | Buttons/keyboard | User -> app | Refresh enabled; select/download/cancel/open folder remain disabled | `apps/winui/src/ThavynInstaller.App/Views/PackagesPage.xaml` |
| Settings file | App startup/save | Filesystem -> app | Corruption and unsafe path risk | `docs/winui-plan.md` |

## Top abuse paths

1. Attacker chiếm tài khoản release -> thay asset và metadata -> app hiển thị như
   gói hợp lệ -> người dùng tự chạy file độc hại.
2. Release không có checksum -> app nhầm `download completed` thành `verified` ->
   người dùng tin tưởng file chưa được xác minh.
3. Asset name chứa path/reserved name -> app nối chuỗi đường dẫn -> ghi file ra
   ngoài download directory hoặc ghi đè file.
4. Kết nối bị ngắt -> file partial vẫn mang tên cuối -> người dùng mở archive
   thiếu hoặc app đánh dấu completed sai.
5. Redirect bị lợi dụng -> downloader theo URL ngoài policy -> tải nội dung từ
   host không mong đợi.
6. Người dùng chọn nhiều video pack -> app tải hàng GB không cảnh báo -> đầy disk
   hoặc tiêu tốn mạng tính phí.
7. Local process thay file sau download nhưng trước verify/install -> UI tiếp tục
   hiển thị trạng thái cũ -> người dùng chạy file đã bị thay.
8. Retry không backoff -> GitHub rate-limit/lỗi mạng -> app tạo request storm và
   trải nghiệm lỗi kéo dài.

## Threat model table

| Threat ID | Threat source | Prerequisites | Threat action | Impact | Impacted assets | Existing controls (evidence) | Gaps | Recommended mitigations | Detection ideas | Likelihood | Impact severity | Priority |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| TM-001 | Compromised publisher | GitHub repo/account bị chiếm | Thay release metadata hoặc asset bằng nội dung độc hại | UI hiển thị metadata đáng tin giả; rủi ro tăng khi download được bật | Metadata, future files, trust UI | Endpoint cố định, không auto-download/execute; digest luôn hiển thị chưa đối chiếu (`GitHubReleaseService.cs`, `PackagesPage.xaml`) | Không có independent signature/checksum | MFA/protected release workflow; checksum/signature độc lập; hiển thị publisher/time; explicit confirmation | Log release ID, asset ID, hash và verification status | Medium | High | High |
| TM-002 | Malicious metadata | App parse asset name/URL | Dùng control characters, chuỗi lớn hoặc URL ngoài policy để gây spoofing/chuẩn bị tải sai nguồn | Hiểu nhầm UI hoặc future filesystem impact | Metadata, trust UI, future files | Text normalization, 4 MiB cap, HTTPS fixed-repo URL validation (`GitHubReleaseService.cs`) | Chưa có fixture fuzz/unit tests; redirect policy thuộc phase download | Giữ canonical path checks trong downloader; reject reserved names; test malformed JSON/Unicode/URL | Log rejected field category, không log full URL | Low | High | Medium |
| TM-003 | Missing/misleading checksum | Expected hash thiếu hoặc cùng trust boundary | App hiển thị verified sai | False assurance, unsafe execution | Checksum, trust UI | Docs định nghĩa Missing/Unknown (`docs/winui-plan.md`) | Không có parser/source policy | Fail closed; separate Computed from Verified; signed manifest hoặc independent channel | Metric checksum missing/mismatch by asset ID | High | High | High |
| TM-004 | Network failure | Unstable/weak network | Truncated file được coi là hoàn chỉnh | Corruption, failed install | Files, availability | `.partial` và atomic rename là requirement | Chưa implement fsync/length validation | Stream to unique partial; validate bytes/content length; atomic rename only on success; cleanup/retry | Log expected/actual bytes and terminal state | High | Medium | High |
| TM-005 | Local attacker/process | Writable user download folder | Swap file or reparse destination during download/verify | Verify one file, use another; overwrite | Files, folder | No implemented control | TOCTOU/reparse handling undefined | Open handles safely; reject reparse targets; verify immediately on final file handle; record size/hash | Log path identity, hash and modification time | Low | High | Medium |
| TM-006 | User/error condition | Asset từ 500 MB đến 1.5 GB | Queue nhiều file trên disk/network yếu | Disk exhaustion, cost, failure | Disk/network availability | Metadata includes size (`docs/asset-source.md`) | No preflight or metered-network check | Show total size; check free space; explicit large-download warning; concurrency limit; cancel | Download size/cancel/failure metrics, no private paths | High | Medium | High |
| TM-007 | App logic | Download completes | App auto-runs installer or elevates | Unexpected code execution/admin change | Host integrity | Explicit no auto-run requirement (`apps/winui/README.md`) | Future feature pressure | Keep download and execution separate; ContentDialog; show signer/hash; never elevate silently | Audit explicit user confirmation and process launch | Low | High | Medium |
| TM-008 | API abuse/failure | Anonymous GitHub API | Repeated refresh hoặc rate limit làm metadata unavailable | Không xem được danh sách gói | Availability | Không có refresh loop; command khóa khi đang chạy; lỗi 403/429 được map an toàn (`AsyncCommand.cs`, `GitHubReleaseService.cs`) | Chưa có ETag/cache/backoff | ETag; cache last-known-good metadata; honor retry/rate headers | Count status category and retry delay, không log response body | Medium | Medium | Medium |
| TM-009 | Secret exposure | Future developer adds token | Token stored in source/settings/log | Credential theft | Secrets, repo | MVP forbids tokens (`apps/winui/README.md`) | No secret scanning yet | Keep anonymous; secret scanning/pre-commit; redact auth headers | CI secret scan when CI exists | Low | High | Medium |

## Criticality calibration

- **Critical**: automatic pre-auth/elevation path leading directly to code execution
  on all clients; signed update mechanism compromise at scale.
- **High**: malicious or replaced release is presented as verified; path traversal
  writes outside selected directory; partial file becomes trusted complete file.
- **Medium**: large downloads exhaust disk/network; rate limiting makes metadata
  unavailable; attack requires local writable-folder race.
- **Low**: cosmetic status spoofing with no safety decision; noisy errors with
  easy recovery; non-sensitive diagnostic disclosure.

## Focus paths for security review

| Path | Why it matters | Related Threat IDs |
| --- | --- | --- |
| `apps/winui/src/ThavynInstaller.App/Services/GitHubReleaseService.cs` | Active network boundary, JSON parser, size cap and fixed-repository URL policy | TM-001, TM-002, TM-008 |
| `apps/winui/src/ThavynInstaller.App/Services/DownloadService.cs` | Future large-file and filesystem trust boundary | TM-002, TM-004, TM-005, TM-006 |
| `apps/winui/src/ThavynInstaller.App/Services/ChecksumService.cs` | Future integrity decision point | TM-001, TM-003, TM-005 |
| `apps/winui/src/ThavynInstaller.App/Services/SettingsService.cs` | Future persistence of a user-controlled folder | TM-005, TM-009 |
| `apps/winui/src/ThavynInstaller.App/Infrastructure/ServiceRegistry.cs` | Confirms startup service construction remains side-effect free | TM-007, TM-008 |
| `apps/winui/src/ThavynInstaller.App/Views/SafetyPage.xaml` | Must continue distinguishing missing and verified checksum states | TM-003 |
| `apps/winui/src/ThavynInstaller.App/Views/PackagesPage.xaml` | Must show source, size and status without false assurance | TM-001, TM-006 |
| `apps/winui/src/ThavynInstaller.App/Package.appxmanifest` | Package capabilities and full-trust desktop boundary | TM-007 |

## Quality check

- Entry points: metadata, asset stream, file name, folder, settings, checksum và
  user command đã được bao phủ.
- Mỗi trust boundary có ít nhất một threat tương ứng.
- Runtime tương lai được tách khỏi website và tooling bootstrap.
- Assumptions từ yêu cầu người dùng được ghi rõ; ba open question vẫn cần xác
  nhận trước khi checksum/execution được triển khai.
- Current runtime controls include a bounded metadata request, typed parsing,
  fixed repository policy, disabled asset actions, no automatic download and
  no process execution. Filesystem and execution controls remain future
  recommendations.
