# VN Address Converter: Tài liệu thiết kế

> Trạng thái: **Bản nháp v0.1** · Ngày: 27/11/2026
> Mục tiêu: project portfolio (backend .NET + AWS), chạy bằng AWS credit (~160$)

---

## 1. Bối cảnh

Từ 01/07/2025 Việt Nam sắp xếp lại đơn vị hành chính: **63 → 34 tỉnh**, **bỏ cấp huyện**, còn khoảng **3.321 xã/phường**. Năm 2026 tiếp tục có các nghị quyết điều chỉnh (30/2026/QH16, 36/2026/QH16, 39/2026/QH16, 388/NQ-UBTVQH16…).

Hệ quả: địa chỉ trong database của các hệ thống giao vận, thương mại điện tử, CRM, ngân hàng… bị lỗi thời. Hiện có:

| Giải pháp sẵn có | Hạn chế |
|---|---|
| Web tra cứu thủ công | Không xử lý hàng loạt, không có API |
| `vietnamadminunits` (Python, MIT) | Xử lý tốt bỏ dấu/viết tắt/không dấu phẩy (≥ 97%), nhưng **thiếu cấp huyện: 0%**, **lỗi chính tả: 32,5%**; phường bị chia chọn theo tâm gần nhất; dữ liệu 10/2025; chỉ là thư viện. Chi tiết: [spike S3+S4](spikes/s3-s4-findings.md) |
| `vietnamese-provinces-database` (MIT) | Dữ liệu hiện hành + GIS, **không có ánh xạ cũ → mới** |

## 2. Mục tiêu và ngoài phạm vi

### Mục tiêu
1. **Chuyển đổi địa chỉ cũ → mới bền với dữ liệu thiếu/sai**: thiếu cấp huyện, sai chính tả, ngoài các kiểu lộn xộn mà baseline đã xử lý tốt (không được kém hơn baseline).
2. **Giải quyết phường bị chia** (471 phường cũ, 4,7%): dùng tên đường + tọa độ + ranh giới GIS để chọn phường mới đúng, kèm độ tin cậy.
3. **Dữ liệu luôn mới**: cập nhật theo nghị quyết 2026 (đổi tên, xã lên phường, sửa mã); kết quả kèm `datasetVersion`. *(Spike S3: năm 2026 không có sáp nhập mới, nên bỏ tính năng `asOf` nhiều tầng khỏi v1.)*
4. **Sản phẩm dùng được**: REST API có API key, giới hạn request, xử lý CSV hàng trăm nghìn dòng.
5. **Có số liệu đánh giá** so với baseline `vietnamadminunits`: độ chính xác, độ trễ, chi phí.

### Ngoài phạm vi
- Chuẩn hóa số nhà/tên đường tới mức "địa chỉ giao hàng chuẩn" (chỉ giữ nguyên phần đường, không sửa).
- Geocoding tới mức tòa nhà; địa chỉ nước ngoài.
- Giao diện quản trị đầy đủ, thanh toán.

## 3. Yêu cầu phi chức năng (mục tiêu)

| Chỉ số | Mục tiêu |
|---|---|
| Độ chính xác cấp phường, bộ test "lộn xộn" | ≥ 90% (và cao hơn baseline có ý nghĩa) |
| Độ trễ p95 `/convert` khi không cần LLM | < 150 ms (warm) |
| Độ trễ p95 khi cần LLM | < 2 s |
| Tỷ lệ request phải gọi LLM | < 10% |
| Bulk 100.000 dòng | < 10 phút |
| Chi phí | < 0,50$ / 1.000 địa chỉ (ca xấu nhất), tổng project < 30$ |

## 4. Kiến trúc tổng thể

```
                       ┌──────────────────────────── Data pipeline (offline) ───────────────────────────┐
                       │  Nguồn MIT (CSV/JSON/GIS) ──► IndexBuilder (console C#) ──► index-<version>.bin ──► S3 │
                       └────────────────────────────────────────────────────────────────────────────┘
                                                                         │ (nạp khi init, SnapStart)
Client ──► API Gateway (REST, API key, usage plan) ──► Lambda "Api" (ASP.NET Core Minimal API, .NET 10, SnapStart)
                                                          │   MatchingEngine (in-memory)
                                                          │    ├─ Tầng 1: chuẩn hóa + tra từ điển
                                                          │    ├─ Tầng 2: fuzzy (FuzzySharp)
                                                          │    ├─ Phường bị chia: Amazon Location → NetTopologySuite STRtree
                                                          │    └─ Tầng 3: Bedrock Converse (Nova) ── chỉ ca khó
                                                          ├──► DynamoDB (api keys, cache, jobs, idempotency)
                                                          └──► CloudWatch / X-Ray (Powertools)

Bulk:  POST /jobs ──► presigned URL ──► S3 input/ ──(EventBridge)──► Step Functions
         Distributed Map (đọc CSV từ S3, lô 500 dòng) ──► Lambda "Worker" (cùng MatchingEngine)
         ──► S3 output/ (kết quả + file lỗi) ──► cập nhật job trong DynamoDB

Demo:  S3 + CloudFront (trang tĩnh: dán địa chỉ / upload CSV)
Eval:  Python script ──► gọi API + vietnamadminunits trên cùng bộ test ──► báo cáo Markdown
```

**Region**: `ap-southeast-1` (Singapore), gần người dùng Việt Nam. Bedrock gọi qua cross-region inference profile `apac.*` (có sẵn, nhưng quota account đang = 0). Amazon Location `Geocode` **không có ở Singapore** → client gọi `ap-northeast-1`. Xem [spike S1+S2](spikes/s1-s2-findings.md).

## 5. Dữ liệu

### 5.1 Nguồn

| Nguồn | Dùng cho | Giấy phép |
|---|---|---|
| `tranngocminhhieu/vietnamadminunits`: `data/processed/` | Danh mục 63 tỉnh, ánh xạ 63 → 34 cấp phường | MIT |
| `ThangLeQuoc/vietnamese-provinces-database` v5.x | Danh mục hiện hành, GIS ranh giới phường, mã bưu chính | MIT |
| Văn bản nghị quyết 2026 | Ánh xạ cho các thay đổi sau 10/2025 | Văn bản nhà nước |

Ghi nguồn đầy đủ trong `README` và `NOTICE`.

### 5.2 Mô hình dữ liệu theo thời gian

```
AdminUnit      { code, level (province|district|ward), name, type, parentCode,
                 validFrom, validTo (null = còn hiệu lực), aliases[] }

Transition     { fromCode, toCode, effectiveDate, decree,
                 kind: Whole | Partial | Rename,
                 hint?: { streets[]?, note? } }      // cho Partial (phường bị chia)
```

- Mỗi lần có nghị quyết mới = thêm bản ghi `Transition`, đóng `validTo` của đơn vị cũ.
- **Chuyển đổi** = duyệt đồ thị `Transition` từ đơn vị khớp ở thời điểm nguồn đến thời điểm `asOf`. Gặp nhánh `Partial` → cần bước giải quyết phường bị chia (mục 6.4).
- Ánh xạ 2026: đối chiếu các phiên bản v3.0.2 → v5.2.0 của `vietnamese-provinces-database` để tìm đơn vị thay đổi, rồi đọc nghị quyết để gán `kind`. ⚠️ Việc này làm thủ công, cần ước lượng khối lượng (Spike S3).

### 5.3 Index artifact

`IndexBuilder` (console C#) sinh một file nhị phân có phiên bản:

- Từ điển tên đã chuẩn hóa → danh sách mã (gồm alias: "HCM", "TP.HCM", "Sài Gòn", "Q5", "P.2"…).
- Bảng `AdminUnit`, `Transition`.
- Đa giác ranh giới phường **đã giản lược** (Douglas-Peucker), mục tiêu < 30 MB.
- Metadata: `datasetVersion`, `builtAt`, checksum.

Lưu ở `s3://<bucket>/index/<version>/index.bin`. Lambda nạp phiên bản ghi trong biến môi trường/SSM. **Cập nhật dữ liệu không cần deploy code.**

## 6. Bộ xử lý địa chỉ (MatchingEngine)

### 6.1 Chuẩn hóa
1. Unicode NFC, chữ thường, chuẩn hóa khoảng trắng và dấu câu.
2. Bản có dấu + bản không dấu (đối chiếu cả hai).
3. Mở rộng viết tắt: `p.`/`p` → phường, `q.` → quận, `tx` → thị xã, `tp` → thành phố, `h.` → huyện…
4. Tách token số: "p2", "phuong 02", "P.2" → `phường 2`.

### 6.2 Tách cấp (parse)
Duyệt **từ phải sang trái** (tỉnh → huyện → phường), vì phía cuối địa chỉ ổn định hơn:
- Tìm tỉnh bằng từ điển alias; không có thì suy ra từ các cấp dưới.
- Tìm cấp huyện/phường **trong phạm vi** tỉnh đã tìm thấy (giảm nhầm do trùng tên: có rất nhiều "Phường 1").
- Phần còn lại bên trái = số nhà/đường (giữ nguyên).

### 6.3 Các tầng khớp
| Tầng | Cách làm | Khi nào chuyển tầng |
|---|---|---|
| 1. Exact | Tra từ điển sau chuẩn hóa | Không tìm thấy hoặc mơ hồ |
| 2. Fuzzy | FuzzySharp (token set ratio) trong phạm vi cha; điểm ≥ ngưỡng | Điểm < ngưỡng, hoặc 2 ứng viên điểm sát nhau |
| 3. LLM | Bedrock Converse, Nova Micro → Lite; **tool use** ép JSON `{province, district, ward, street}`; gửi kèm danh sách ứng viên từ tầng 2 để LLM **chọn** chứ không tự bịa | Kết quả LLM phải tồn tại trong từ điển, nếu không → `unresolved` |

Kết quả LLM được cache theo chuỗi đã chuẩn hóa (DynamoDB, TTL 30 ngày).

### 6.4 Phường bị chia (`Partial`)
1. Nếu `Transition.hint.streets` khớp tên đường → chọn luôn.
2. Ngược lại: geocode địa chỉ đầy đủ bằng **Amazon Location Places** → điểm (lat, lng).
3. `STRtree.Query(point)` → phường mới chứa điểm. Kiểm tra phường đó có nằm trong tập đích của `Transition` không.
4. Không geocode được → trả **tất cả ứng viên** kèm `confidence` thấp, `needsReview = true`.

**Đã triển khai** (`SplitWardResolver`): bỏ qua nếu không có tên đường; chỉ nhận `PointAddress`/`InterpolatedAddress`/`Street`; quận/huyện **và phường cũ** do geocoder trả về phải khớp; điểm cách phường ứng viên khác < 40 m → `NearBoundary` (needsReview); nằm ngoài ≤ 150 m → `Snapped`. Lưu/cache kết quả geocode phải gọi với `IntendedUse=Storage`. Kết quả: 97,1% trên 70 địa chỉ thật (baseline 60,7%), xem README.

### 6.5 Độ tin cậy
`confidence ∈ [0,1]`, kết hợp: tầng khớp (exact > fuzzy > LLM), điểm fuzzy, độ chênh với ứng viên thứ 2, loại transition (Whole > Partial-có-tọa-độ > Partial-không-tọa-độ). Ngưỡng `needsReview` cấu hình được. **Hiệu chỉnh ngưỡng bằng bộ test** (mục 10).

## 7. Hợp đồng API (v1)

Xác thực: header `x-api-key` (API Gateway usage plan: Free 1.000 req/ngày, Pro…). Mọi lỗi trả về theo `application/problem+json`.

### `POST /v1/convert`
```json
// request
{ "address": "123 nguyen trai p2 q5 hcm",
  "asOf": "2026-11-27",            // tùy chọn, mặc định hôm nay
  "sourceDate": "2025-06-30",      // tùy chọn, mặc định: tự đoán
  "allowLlm": true }

// response 200
{ "input": "123 nguyen trai p2 q5 hcm",
  "parsed":  { "street": "123 Nguyễn Trãi", "ward": "Phường 2", "district": "Quận 5",
               "province": "Thành phố Hồ Chí Minh", "validAt": "2025-06-30" },
  "result":  { "street": "123 Nguyễn Trãi", "ward": "Phường Chợ Quán", "wardCode": "…",
               "province": "Thành phố Hồ Chí Minh", "provinceCode": "79",
               "formatted": "123 Nguyễn Trãi, Phường Chợ Quán, Thành phố Hồ Chí Minh" },
  "confidence": 0.97,
  "needsReview": false,
  "alternatives": [],
  "trace": { "tier": "exact", "transitions": [ { "decree": "…", "kind": "Whole", "effectiveDate": "2025-07-01" } ],
             "geocoded": false, "llmUsed": false },
  "datasetVersion": "2026.09.20" }
```
*(Giá trị trong ví dụ chỉ minh họa, không phải ánh xạ thật.)*

### Các endpoint khác
| Method | Path | Mô tả |
|---|---|---|
| `POST` | `/v1/convert:batch` | Tối đa 100 địa chỉ, đồng bộ |
| `POST` | `/v1/parse` | Chỉ tách cấp, không chuyển đổi |
| `POST` | `/v1/jobs` | Tạo job bulk → trả `jobId` + presigned PUT URL; header `Idempotency-Key` |
| `GET` | `/v1/jobs/{id}` | Trạng thái, tiến độ, presigned GET URL kết quả và file lỗi |
| `GET` | `/v1/units?level=ward&parent=79&asOf=` | Tra danh mục đơn vị |
| `GET` | `/v1/units/{code}/history` | Lịch sử thay đổi của một đơn vị |
| `GET` | `/health` | Phiên bản dataset, trạng thái nạp index |

## 8. Xử lý hàng loạt

1. `POST /v1/jobs` → tạo bản ghi `JOB#id` (status `PendingUpload`), trả presigned URL (hết hạn 15 phút, giới hạn 50 MB).
2. Client PUT CSV lên `s3://…/jobs/{id}/input.csv` → EventBridge (S3 Object Created) → Step Functions.
3. State machine: `Validate header` → **Distributed Map** (ItemReader CSV, `ItemBatcher` 500 dòng, MaxConcurrency 20, ToleratedFailurePercentage 1) → `Worker` Lambda → `ResultWriter` ghi lên S3 → Lambda `Finalize` gộp file kết quả + file lỗi, cập nhật job `Succeeded`/`PartiallySucceeded`/`Failed`.
4. Worker dùng chung `MatchingEngine`; ca cần LLM gom lại và gọi tuần tự có giới hạn tốc độ để tránh throttling của Bedrock.
5. Retry kèm backoff cho lỗi tạm thời; lỗi dữ liệu ghi vào file lỗi chứ không làm hỏng cả job.

## 9. DynamoDB (single-table `vnaddr`)

| PK | SK | Thuộc tính | Ghi chú |
|---|---|---|---|
| `TENANT#<id>` | `META` | name, plan, createdAt | |
| `TENANT#<id>` | `JOB#<jobId>` | status, total, processed, failed, inputKey, outputKey, createdAt | GSI1 để liệt kê job theo thời gian |
| `CACHE#<sha256(normalized)>` | `V#<datasetVersion>` | result JSON | TTL 30 ngày |
| `IDEMP#<key>` | `-` | (Powertools Idempotency) | TTL 24 giờ |

API key quản lý bởi API Gateway; map `apiKeyId → tenantId` qua usage plan tag hoặc bảng phụ.

## 10. Đánh giá (phần quan trọng nhất cho portfolio)

### 10.1 Bộ test (`eval/datasets/`)
| Tập | Cách tạo | Kích thước |
|---|---|---|
| `clean` | Sinh từ danh mục cũ, định dạng chuẩn có dấu phẩy | 500 |
| `messy` | Từ `clean` + **nhiễu có kiểm soát**: bỏ dấu, viết tắt, bỏ dấu phẩy, đảo cấp, lỗi gõ phím, thừa/thiếu "TP", tên cũ ("Sài Gòn") | 1.000 |
| `real` | Tự thu thập ~200 địa chỉ **công khai của doanh nghiệp** (website, Google Maps), tự gán nhãn | 200 |
| `split` | Địa chỉ thuộc phường bị chia, gán nhãn bằng tay qua bản đồ | 100 |

Không dùng địa chỉ cá nhân (Nghị định 13/2023). Số nhà/tên đường trong tập sinh là giả lập.

### 10.2 Chỉ số
- Accuracy cấp tỉnh / cấp phường; riêng cho từng tập.
- Phân bố tầng xử lý (% exact / fuzzy / LLM / unresolved).
- **Calibration** của `confidence`: trong số kết quả có `needsReview = false`, bao nhiêu % đúng (mục tiêu ≥ 98%).
- Độ trễ p50/p95 (warm và cold), chi phí/1.000 địa chỉ.
- So sánh model: Nova Micro, Nova Lite, (tùy chọn) Claude Haiku.

### 10.3 Baseline
`eval/run_eval.py` chạy **cùng bộ test** qua `vietnamadminunits.convert_address()` và qua API → xuất `eval/reports/<date>.md` (bảng + biểu đồ). Kết quả đưa vào README.

## 11. Bảo mật, độ tin cậy, quan sát

- **IAM tối thiểu**: mỗi Lambda một role; Worker chỉ đọc `jobs/*/input` và ghi `jobs/*/output`.
- S3 chặn public access, mã hóa SSE-S3; CloudFront dùng OAC cho trang demo.
- Không log địa chỉ đầy đủ ở mức INFO (chỉ hash); bật log đầy đủ ở DEBUG khi cần.
- WAF: **không bật** (tốn phí cố định); dựa vào usage plan + throttling.
- Powertools: log JSON có `correlationId`, metric EMF (`TierUsed`, `LlmCalls`, `GeocodeCalls`, `Unresolved`), X-Ray tracing.
- CloudWatch Alarms: lỗi 5xx > 1%, p95 > ngưỡng, Step Functions thất bại, chi phí Bedrock bất thường.
- **AWS Budgets**: cảnh báo 20$ / 40$ / 60$.

## 12. Ước tính chi phí (cho cả quá trình làm project)

| Dịch vụ | Giả định | Ước tính |
|---|---|---|
| Lambda + API Gateway | Vài trăm nghìn request khi test | < 2$ |
| Step Functions Distributed Map | ~20 job × 100k dòng | 1–3$ |
| Bedrock Nova Micro/Lite | ≤ 10% request, ~500 token/lần | 1–3$ |
| Amazon Location Places | Chỉ dùng cho ca phường bị chia, vài nghìn lần | 1–5$ ⚠️ cần kiểm tra bảng giá |
| DynamoDB, S3, CloudFront, CloudWatch | On-demand, dung lượng nhỏ | < 3$ |
| **Tổng** | | **~10–20$** |

## 13. Cấu trúc repo

```
vn-address-converter/
├─ src/
│  ├─ VnAddr.Core/            # MatchingEngine, chuẩn hóa, model, đọc index (không phụ thuộc AWS)
│  ├─ VnAddr.Api/             # ASP.NET Core Minimal API → Lambda
│  ├─ VnAddr.Worker/          # Lambda cho Distributed Map + Finalize
│  ├─ VnAddr.Infrastructure/  # Bedrock, Location, DynamoDB, S3 adapters
│  └─ VnAddr.IndexBuilder/    # Console: nguồn MIT → index.bin
├─ tests/
│  ├─ VnAddr.Core.Tests/      # xUnit, test bảng (table-driven) cho chuẩn hóa/khớp
│  └─ VnAddr.Api.Tests/       # integration (Testcontainers DynamoDB Local)
├─ infra/                     # AWS CDK (C#)
├─ eval/                      # Python: sinh bộ test, chạy baseline, báo cáo
├─ web/                       # Trang demo tĩnh
├─ data/                      # Script tải nguồn (không commit dữ liệu thô lớn)
├─ docs/  (design.md, adr/)
└─ .github/workflows/         # build, test, deploy (OIDC)
```

`VnAddr.Core` không phụ thuộc AWS → test nhanh, và có thể đóng gói thành **NuGet package** (điểm cộng nữa cho portfolio).

## 14. Lộ trình

| Tuần | Việc | Kết quả |
|---|---|---|
| **0 (2–3 ngày)** | **Spikes** (mục 15) | Quyết định chốt về geocoding, GIS, ánh xạ 2026 |
| 1 | IndexBuilder; `VnAddr.Core`: chuẩn hóa, parse, tầng 1–2; unit test | Chạy local, khớp được bộ `clean` |
| 2 | Sinh bộ `messy`; eval harness + baseline; tầng 3 Bedrock + cache | Báo cáo eval đầu tiên |
| 3 | CDK: API Gateway + Lambda (SnapStart) + DynamoDB; API key; observability | API public chạy trên AWS |
| 4 | Phường bị chia (Location + STRtree); cập nhật dữ liệu 2026; bộ `split` | Tính năng khác biệt hoàn chỉnh |
| 5 | Bulk: jobs API + Step Functions; trang demo; CI/CD | Upload CSV 100k dòng chạy được |
| 6 | Hiệu chỉnh ngưỡng, tối ưu; README, sơ đồ, video demo, bài blog | Sẵn sàng đưa vào CV |

Nếu bị gấp thời gian: bỏ tuần 6 xuống mức tối thiểu và làm `asOf` chỉ cho mốc 01/07/2025.

## 15. Spikes cần làm trước (rủi ro cao nhất)

| # | Câu hỏi | Cách kiểm tra | Nếu thất bại |
|---|---|---|---|
| S1 ✅/⚠️ | Amazon Location có geocode tốt địa chỉ VN không? Nova có ở `ap-southeast-1` (qua `apac.*`) không? | Geocode 9 địa danh + 50 phường bị chia; gọi Nova | **Location**: tới cấp số nhà, nhưng **không có ở `ap-southeast-1`** → gọi Tokyo/Sydney; bắt buộc kiểm tra kết quả. **Bedrock: quota account = 0**, cần mở support case. [Chi tiết](spikes/s1-s2-findings.md) |
| S2 ✅ | Dữ liệu GIS sau khi giản lược nặng bao nhiêu? Init mất bao lâu? | Build index, đo RAM/thời gian | **Xong**: tolerance 0.0003° → 9,9 MB, đúng 99,67%; .NET init 180 ms, 6 µs/lookup, heap 140 MB. [Chi tiết](spikes/s1-s2-findings.md) |
| S3 ✅ | Ánh xạ 63→34 của `vietnamadminunits` có đánh dấu phường bị chia không? Thay đổi 2026 nhiều không? | Đọc `data/processed/`, diff các phiên bản dataset | **Xong**: có đánh dấu (471 phường); 2026 chỉ đổi tên/loại → bỏ `asOf` nhiều tầng. [Chi tiết](spikes/s3-s4-findings.md) |
| S4 ✅ | Baseline đạt bao nhiêu trên bộ `messy`? | Chạy 1.400 mẫu | **Xong**: ≥ 97% với bỏ dấu/viết tắt/không phẩy; 0% thiếu huyện; 32,5% sai chính tả. [Chi tiết](spikes/s3-s4-findings.md) |

## 16. Câu hỏi mở

- Có cần hỗ trợ **địa chỉ đã là địa chỉ mới** (chỉ chuẩn hóa, không chuyển đổi)? Đề xuất: có, tự nhận diện qua `sourceDate` tự đoán.
- Tên đường có đổi theo sáp nhập không? → Ngoài phạm vi v1.
- Có công khai API cho người khác dùng thử không? Nếu có → cần quota chặt và trang điều khoản sử dụng.

## 17. Quyết định kiến trúc (tóm tắt, ADR chi tiết trong `docs/adr/`)

1. **Dữ liệu tra cứu nằm trong RAM, không dùng database**: dữ liệu nhỏ, đọc nhiều, cập nhật hiếm; tránh RDS/OpenSearch tính phí theo giờ.
2. **Lambda + SnapStart thay vì ECS**: lưu lượng thấp và thất thường; SnapStart xử lý được chi phí nạp index.
3. **LLM chỉ chọn trong danh sách ứng viên**: tránh LLM bịa tên phường; kết quả luôn kiểm tra lại với từ điển.
4. **Index có phiên bản trên S3**: cập nhật dữ liệu theo nghị quyết mới không cần deploy code.
5. **C# cho hệ thống, Python cho eval**: eval cần chạy baseline Python; phần chạy production thể hiện kỹ năng .NET.
