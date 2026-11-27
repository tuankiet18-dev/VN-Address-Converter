# Spike S1 + S2: Kết quả

> Ngày: 27/11/2026 · Scripts: [`eval/spikes/`](../../eval/spikes/) · Chi phí thực tế: < 0,10$ (68 lần gọi Amazon Location, 0 token Bedrock)

## S1a: Amazon Location (geo-places v2) với địa chỉ VN

**Region:** `Geocode` **không hỗ trợ ở `ap-southeast-1`** (lỗi `Operation Geocode is not supported`). Có chạy ở `ap-southeast-2`, `ap-northeast-1`, `us-east-1`.

### Địa danh (tọa độ tham chiếu xấp xỉ, sai số tham chiếu ~100 m)
| Kết quả | Đầy đủ có dấu | Viết lộn xộn không dấu |
|---|---|---|
| Ra `PointAddress` (cấp số nhà) | 8/9 | 8/9 |
| Lệch ≤ 300 m | 8/9 | 8/9 |
| Sai hoàn toàn | 0 | **1** (`2 hai trieu q1 tphcm` → lệch 1.037 km) |

→ Geocode tới **cấp số nhà** ở đô thị lớn, kể cả với địa chỉ không dấu, viết tắt. Nhưng **có ca sai rất xa**, nên **bắt buộc kiểm tra lại** kết quả: tỉnh (`SubRegion`) và quận/huyện (`Locality`) trả về phải khớp với phần đã parse, và `MatchScores.Overall` phải đủ cao.

### 50 phường cũ bị chia: geocode cấp phường
- Điểm nằm trong bbox phường cũ: **40/50 (80%)**. MatchScore trung bình 0,83.
- Dữ liệu của Location **vẫn dùng hệ thống hành chính cũ** (có "Quận Ba Đình", "Huyện Thạch Thất"). Điều này **thuận lợi**: địa chỉ cũ được geocode đúng ngữ cảnh.
- Kiểu sai: trả về POI/đường trùng tên ở phường khác (`Phường Thụy Khuê` → "Ngõ Thụy Khuê, Phường Bưởi"), hoặc chỉ ra tới cấp quận.
- Độ trễ từ máy local tới Sydney: p50 419 ms, p95 539 ms.

**Ý nghĩa cho phường bị chia:** chỉ geocode cấp phường thì **không giúp gì** (ra tâm phường cũ, giống baseline). Giá trị nằm ở **địa chỉ có số nhà + tên đường** → `PointAddress` → tra polygon phường mới. Cần bộ test `split` có số nhà thật để đo (chưa có).

## S1b: Bedrock Nova ở `ap-southeast-1`

### Cập nhật 27/11/2026: đã mở quota (case 179575980200943, "reduced quotas")
| Quota | Giá trị |
|---|---|
| Tokens per minute (Nova Micro / Lite, cross-region) | 400.000 |
| **Requests per minute** (Nova Micro / Lite / 2 Lite) | **20**: đây là giới hạn thật |
| Tokens per day | Micro 207M, Lite 564M |

→ **20 request/phút** nghĩa là bulk không thể gọi LLM từng địa chỉ một. Cần **gom nhiều địa chỉ khó vào 1 request** (VD: 20–50 địa chỉ/lần) và giới hạn tốc độ toàn hệ thống (token bucket trong DynamoDB hoặc SQS + concurrency 1).

### Kết quả chạy `s1_bedrock.py` (LLM tự do tách cấp, KHÔNG có danh sách ứng viên)
| Model | Đúng cả 3 cấp | p50 | Token vào/ra |
|---|---|---|---|
| Nova Micro | 1/6 | 550 ms | 673/46 |
| Nova Lite | 2/6 | 606 ms | 673/51 |
| Nova 2 Lite | 2/6 | 934 ms | 1105/73 |

Quan sát:
- LLM **bịa tên đơn vị** khi để tự do: "Phường Khánh Văn, Quận Khánh Hòa", "Tỉnh Phú Yên" cho một địa chỉ ở Bình Phước, "Xóm Lốc Thượng"…
- LLM **sửa sai tên đường**: "Nguyễn Trãi" → "Nguyễn Trại"/"Nguyễn Trái".
- Ca `tp hue`: nhãn mong đợi trong script ("Tỉnh Thừa Thiên Huế") có thể sai, vì Huế đã lên thành phố trực thuộc trung ương trước 07/2025. Cần sửa nhãn.
- → **Xác nhận quyết định thiết kế #3**: LLM chỉ được **chọn trong danh sách ứng viên** do tầng fuzzy đưa ra, và **không được sửa phần số nhà/đường**. Không dùng LLM để tự sinh tên đơn vị. Bước tiếp theo là đo lại với cách "chọn ứng viên" khi đã có tầng 2.

### Trạng thái ban đầu (trước khi mở quota)

- Inference profile **có sẵn**: `apac.amazon.nova-micro-v1:0`, `apac.amazon.nova-lite-v1:0`, `apac.amazon.nova-pro-v1:0`, `global.amazon.nova-2-lite-v1:0`.
- Mọi lời gọi (kể cả 5 token, kể cả `us-east-1`) đều lỗi: `ThrottlingException: Too many tokens per day`.
- Nguyên nhân: **quota của account = 0** cho toàn bộ model Bedrock (Service Quotas, cả `ap-southeast-1` và `us-east-1`):
  - `Model invocation max tokens per day for Amazon Nova Micro/Lite` = 0 (không tự điều chỉnh được)
  - `Cross-region model inference tokens per minute for Amazon Nova Micro/Lite` = 0 (điều chỉnh được)
- **Việc cần làm (chủ tài khoản):** mở **AWS Support case → Service limit increase → Bedrock**, xin quota cho Nova Micro/Lite ở `ap-southeast-1` (VD: 100.000 token/phút, 10.000.000 token/ngày), nêu mục đích "personal project, address normalization". Gói Basic support vẫn mở được loại case này. Có thể gửi thêm request cho quota tokens-per-minute trong Service Quotas.
- **Trong lúc chờ:** tầng 1–2 (luật + fuzzy) không cần LLM. Tầng 3 viết sau interface `IAddressLlm`, có bản giả lập để test. Script `s1_bedrock.py` đã sẵn để chạy lại khi có quota.

## S2: Ranh giới phường (GeoJSON v5.2.0, 3.321 phường)

### Kích thước và độ chính xác sau giản lược (shapely, `preserve_topology`)
| Tolerance | ≈ mét | WKB | Tra điểm đúng so với polygon gốc |
|---|---|---|---|
| gốc | – | 114 MB (GeoJSON 621 MB) | 100% |
| 0.0001° | 11 | 19,0 MB | 99,90% |
| **0.0003°** | **33** | **9,9 MB** | **99,67%** |
| 0.001° | 111 | 4,2 MB | 98,72% |

### .NET 8 + NetTopologySuite 2.6 (máy local, Release)
| File | Init (đọc + parse + STRtree) | Heap | Lookup |
|---|---|---|---|
| 0.0001° | 276 ms | 247 MB | 8,3 µs |
| **0.0003°** | **180 ms** | **140 MB** | **6,0 µs** |
| 0.001° | 84 ms | 74 MB | 4,8 µs |

### Quyết định
- Dùng **tolerance 0.0003° (~33 m)**: sai số nhỏ hơn nhiều so với sai số geocode (50–300 m); file 10 MB.
- Init ~180 ms local. Trên Lambda 1 GB (CPU yếu hơn) ước tính < 1 s, cộng tải 10 MB từ S3 ~ 100–300 ms. → **SnapStart không bắt buộc**. Vẫn nên bật để cold start ổn định, và đo thật khi deploy.
- Lambda memory: **1.024 MB** (heap ~140 MB cho polygon + từ điển + runtime). Có thể đóng gói file index vào package Lambda thay vì tải từ S3 (giới hạn 250 MB unzipped).
- **Không cần PostGIS/RDS.** Giả thuyết trong design được xác nhận.

## Thay đổi thiết kế
1. **Region:** hệ thống chính ở `ap-southeast-1`; client Amazon Location gọi **`ap-northeast-1` (Tokyo)** hoặc `ap-southeast-2`. Chỉ gọi cho địa chỉ thuộc phường bị chia **và có số nhà/tên đường** (< 5% request), nên độ trễ thêm chấp nhận được.
2. **Kiểm tra kết quả geocode:** `SubRegion`/`Locality` phải khớp phần đã parse; `PlaceType ∈ {PointAddress, InterpolatedAddress, Street}`; điểm phải nằm trong **một trong các phường mới ứng viên** của phường cũ. Nếu không đạt → trả nhiều ứng viên, `needsReview = true`.
3. **Bedrock:** đã mở quota nhưng chỉ **20 request/phút** → tầng 3 gom nhiều địa chỉ/lần gọi, có rate limiter toàn hệ thống; LLM chỉ chọn ứng viên, không tự sinh tên đơn vị, không sửa tên đường.
4. **Polygon:** tolerance 0.0003°, nạp vào RAM, STRtree + `PreparedGeometry`.
