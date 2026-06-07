# Nguồn asset cho Thavyn Installer

## Nguồn chính thức được cấu hình

- Repository: `TeoSushi1014/drivebox-assets`
- Releases:
  `https://github.com/TeoSushi1014/drivebox-assets/releases`
- REST endpoint:
  `https://api.github.com/repos/TeoSushi1014/drivebox-assets/releases`

Ứng dụng phải dùng GitHub REST API, không scrape HTML.

Tài liệu API:

- [GitHub REST releases](https://docs.github.com/en/rest/releases)
- [Bắt đầu với GitHub REST API](https://docs.github.com/rest/using-the-rest-api/getting-started-with-the-rest-api)

## Metadata quan sát

Kiểm tra metadata được thực hiện ngày **7 tháng 6 năm 2026** bằng request ẩn
danh, có custom `User-Agent`. Không asset nào được tải.

| Release | Tag | Asset | Kích thước |
| --- | --- | --- | ---: |
| `videos_pack_chapter6` | `videos_pack_chapter6` | `videos_pack_chapter6.zip` | 1,412,011,180 bytes, khoảng 1.32 GiB |
| `videos_pack_chapter5` | `videos_pack_chapter5` | `videos_pack_chapter5.zip` | 609,998,459 bytes, khoảng 581.7 MiB |
| `videos_pack_chapter4` | `videos_pack_chapter4` | `videos_pack_chapter4.zip` | 658,247,914 bytes, khoảng 627.8 MiB |
| `videos_pack_chapter3` | `videos_pack_chapter3` | `videos_pack_chapter3.zip` | 967,461,842 bytes, khoảng 922.6 MiB |
| `videos_pack_chapter2` | `videos_pack_chapter2` | `videos_pack_chapter2.zip` | 560,081,163 bytes, khoảng 534.1 MiB |
| `videos_pack_chapter1` | `videos_pack_chapter1` | `videos_pack_chapter1.zip` | 1,540,606,761 bytes, khoảng 1.43 GiB |
| `dependency_vc_redist_2017_x64` | `vc-redist-2017` | `dependency_vc_redist_2017_x64.zip` | 15,057,278 bytes, khoảng 14.4 MiB |
| `dependency_klite_codec_1905_full` | `klite_full-v1905` | `dependency_klite_codec_1905_full.zip` | 55,824,031 bytes, khoảng 53.2 MiB |
| `app_ontapmophong_core_v1.0` | `core-v1.0` | `app_ontapmophong_core_v1.0.zip` | 39,868,858 bytes, khoảng 38.0 MiB |
| `PhamMemTuLuyen_600Cau_BCA` | `PhamMemTuLuyen_600Cau_BCA` | `PhamMemTuLuyen_600Cau_BCA.zip` | 63,400,119 bytes, khoảng 60.5 MiB |

Metadata này có thể thay đổi. UI không được hardcode bảng trên làm nguồn dữ
liệu runtime.

## Trường API cần dùng

Release:

- `id`
- `name`
- `tag_name`
- `body`
- `draft`
- `prerelease`
- `published_at`
- `assets`

Asset:

- `id`
- `name`
- `size`
- `content_type`
- `browser_download_url`
- `download_count` nếu cần hiển thị trong tương lai

Không dùng `name` làm đường dẫn trực tiếp. Luôn lấy phần tên file an toàn và
validate lại.

## Request policy

Request metadata dự kiến gửi:

```text
User-Agent: ThavynInstaller/<app-version>
Accept: application/vnd.github+json
X-GitHub-Api-Version: 2022-11-28
```

Các yêu cầu:

- HTTPS bắt buộc.
- Timeout và `CancellationToken` bắt buộc.
- Xử lý pagination, `ETag` và conditional request khi triển khai cache.
- Hiển thị thông báo phù hợp cho `403`, `404`, `429` và lỗi mạng.
- Không tự thêm GitHub token.
- Không ghi token vào log nếu auth được cân nhắc trong tương lai.

## Phân loại hiển thị

Tên release hiện tại gợi ý các nhóm:

- video pack;
- VC++ Redistributable;
- K-Lite codec;
- app core;
- phần mềm luyện 600 câu.

Đây chỉ là nhãn UX. Runtime phải giữ tên/tag/asset gốc và có nhóm `Khác` khi
không nhận diện được. Không giả định release nào cũng có một asset.

## Checksum

Metadata quan sát hiện chưa chứng minh có checksum tin cậy cho từng asset.

Ứng dụng có thể:

1. Tính SHA-256 của file đã tải.
2. Hiển thị `Chưa có mã kiểm tra` khi expected checksum thiếu.
3. So sánh khi một format checksum được định nghĩa rõ trong release body hoặc
   asset checksum riêng.
4. Không hiển thị `Đã xác minh` chỉ vì quá trình tải hoàn tất.

