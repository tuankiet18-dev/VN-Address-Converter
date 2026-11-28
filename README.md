# VN Address Converter

Chuyển địa chỉ Việt Nam **cũ (63 tỉnh, có quận/huyện)** sang **mới (34 tỉnh, sau sáp nhập 01/07/2025)**. Xử lý tốt địa chỉ lộn xộn, thiếu cấp huyện và gõ sai. Viết bằng .NET 10; phần API chạy trên AWS (đang làm).

- Thiết kế: [docs/design.md](docs/design.md)
- Kết quả thử nghiệm sớm: [S3+S4](docs/spikes/s3-s4-findings.md), [S1+S2](docs/spikes/s1-s2-findings.md)

## Kết quả (tầng 1–2, chưa dùng LLM)

Bộ **test** giữ riêng (300 phường không trùng bộ dev dùng để tinh chỉnh) × 7 kiểu viết = 2.100 địa chỉ. So với thư viện [vietnamadminunits](https://github.com/tranngocminhhieu/vietnamadminunits) 1.0.4 trên **cùng** dataset:

| Kiểu địa chỉ | Ví dụ | Baseline | VnAddr |
|---|---|---|---|
| clean | `12 Lê Lợi, Phường Phúc Xá, Quận Ba Đình, Thành phố Hà Nội` | 100% | 100% |
| no_accent | `12 le loi, phuong phuc xa, quan ba dinh, ...` | 99,7% | 99,7% |
| abbrev | `12 Lê Lợi, P.Phúc Xá, Q.Ba Đình, HN` | 100% | 100% |
| no_comma | `12 Lê Lợi Phường Phúc Xá Quận Ba Đình ...` | 100% | 100% |
| **no_district** | `12 Lê Lợi, Phường Phúc Xá, Thành phố Hà Nội` | **0,3%** | **99,0%** |
| **typo** | `Xã Tùgn Bá, Huyện Vị Xuyên, Tỉnh Hà Giang` | **18,0%** | **97,3%** |
| worst | `12 le loi pphuc xa qba dinh hn` | 98,3% | 99,3% |
| **Tổng** | | **73,8%** | **99,3%** |

- Kết quả có `status = resolved` (96% số địa chỉ) **đúng 100%**; phần còn lại được đánh dấu `needsReview` kèm phương án thay thế.
- Độ trễ: p50 3,0 ms, p95 7,0 ms (1 luồng, máy local). Baseline: p50 0,4 ms.
- Báo cáo đầy đủ: [eval/reports/](eval/reports/). Hạn chế: nhiễu là **nhân tạo**; chưa có bộ địa chỉ thật và bộ phường bị chia.

## Phường bị chia (471 phường cũ, 4,7%)

Phường cũ bị chia ra nhiều phường mới thì tên phường thôi không đủ. Hệ thống geocode địa chỉ (số nhà + đường) bằng **Amazon Location**, kiểm tra kết quả (đúng loại điểm, đúng quận/huyện và phường cũ), rồi tra **ranh giới phường mới** (NetTopologySuite, polygon giản lược ~33 m) để chọn phường.

Bộ test: **70 địa chỉ có số nhà thật** trong 60 phường bị chia × 2 kiểu viết (chuẩn và `12 duong thanh liet x thanh liet h thanh tri hn`). Đáp án là phường mới chứa vị trí địa chỉ.

| | Đúng | Đánh dấu chắc chắn | Đúng trong nhóm chắc chắn |
|---|---|---|---|
| Baseline (chọn phường mặc định theo tâm gần nhất) | 60,7% | – | – |
| VnAddr không geocode | 62,9% | 0% (đều `needsReview`) | – |
| **VnAddr + geocode** | **97,1%** | 81% | **100%** |

- Các ca sai đều có `needsReview`: geocoder trả địa chỉ ở phường cũ khác (bị loại), hoặc nhà nằm sát ranh giới hai phường mới (< 40 m).
- Độ trễ khi phải geocode: p50 ~200 ms (gọi Tokyo từ máy local). Chỉ áp dụng cho phường bị chia và địa chỉ có tên đường.
- **Hạn chế**: đáp án cũng được sinh từ dữ liệu Amazon Location (reverse geocode), nên điểm số có thể lạc quan hơn so với địa chỉ thật do người dùng nhập. Bộ dữ liệu và báo cáo chi tiết không đưa lên repo vì chứa kết quả của Amazon Location; sinh lại bằng `eval/gen_split_dataset.py`.

## API trên AWS

ASP.NET Core Minimal API (.NET 10) chạy trên **Lambda (SnapStart)** sau **API Gateway REST API** có API key và usage plan (5 req/s, 1.000 req/ngày). Index (~315 KB) và ranh giới phường (~10 MB) được đóng gói cùng Lambda và nạp vào RAM lúc khởi động. Hạ tầng viết bằng **AWS CDK (C#)** trong [infra/](infra/ApiStack.cs), region `ap-southeast-1`; geocode gọi Amazon Location ở `ap-northeast-1`.

| Method | Path | Mô tả |
|---|---|---|
| `GET` | `/health` | Phiên bản dataset, geocoding bật/tắt |
| `POST` | `/v1/convert` | `{"address": "..."}` → kết quả chuyển đổi |
| `POST` | `/v1/convert/batch` | `{"addresses": [...]}` (tối đa 100) |

```powershell
$key = aws apigateway get-api-key --api-key <ApiKeyId> --include-value --query value --output text
Invoke-RestMethod -Method Post -Uri "<ApiUrl>v1/convert" -Headers @{ "x-api-key" = $key } -ContentType "application/json; charset=utf-8" -Body '{"address":"123 nguyen trai p2 q5 hcm"}'
```

Đo trên bản deploy .NET 8 đầu tiên (gọi từ Việt Nam; bản .NET 10 cho kết quả tương tự: cold start ~1,4 s tính cả mạng, request nóng 150–210 ms):
- Cold start với SnapStart: restore ~750 ms + request đầu ~550 ms; RAM dùng ~200–225 MB / 1.024 MB.
- Request nóng `/v1/convert` (không geocode): ~150–210 ms tính cả mạng và API Gateway.
- Phường bị chia (geocode sang Tokyo): ~1 s ở request đầu.

Deploy: `./scripts/deploy.ps1` (cần .NET 10 SDK, Node.js, AWS credentials, account đã `cdk bootstrap`). Gỡ: `cd infra; npx aws-cdk@2 destroy`.

## Chạy thử

```powershell
./data/fetch-sources.ps1                                    # tải dữ liệu nguồn (MIT) vào data/raw
dotnet run --project src/VnAddr.IndexBuilder -c Release     # sinh data/index/index.json.gz (~315 KB) + wards.wkb.bin (~10 MB)
dotnet run --project src/VnAddr.Cli -c Release -- convert "123 nguyen trai p2 q5 hcm"
dotnet test
```

Đánh giá lại:

```powershell
python eval/gen_dataset.py data/raw/convert_legacy_2025_with_location_and_default_ward.csv eval/datasets/dev.csv --n 300 --seed 42
python eval/gen_dataset.py data/raw/convert_legacy_2025_with_location_and_default_ward.csv eval/datasets/test.csv --n 300 --seed 2027 --exclude eval/datasets/dev.csv
dotnet run --project src/VnAddr.Cli -c Release -- eval eval/datasets/test.csv eval/reports/vnaddr_test.md
python eval/baseline.py eval/datasets/test.csv eval/reports/baseline_test.md   # cần: pip install -r eval/requirements.txt
```

Phường bị chia (cần AWS credentials; ~360 lần reverse geocode + ~140 lần geocode, có phí):

```powershell
python eval/gen_split_dataset.py data/raw eval/datasets/split.csv --wards 60 --seed 7
dotnet run --project src/VnAddr.Cli -c Release -- eval eval/datasets/split.csv eval/reports/vnaddr_split.md --geocode
```

## Cấu trúc

| Thư mục | Nội dung |
|---|---|
| `src/VnAddr.Core` | Chuẩn hóa tiếng Việt, tách token, so khớp theo cửa sổ (OSA), chấm điểm, chuyển đổi, tra ranh giới phường. Không phụ thuộc AWS. |
| `src/VnAddr.Infrastructure` | Geocoder Amazon Location (geo-places v2) |
| `src/VnAddr.IndexBuilder` | Dữ liệu nguồn → index (JSON gzip) |
| `src/VnAddr.Cli` | `convert`, `eval` |
| `tests/VnAddr.Core.Tests` | xUnit, index dựng tay cho các ca khó |
| `eval/` | Sinh dataset, chạy baseline, báo cáo, spike scripts |

## Nguồn dữ liệu

- [tranngocminhhieu/vietnamadminunits](https://github.com/tranngocminhhieu/vietnamadminunits) (MIT): danh mục 63/34 tỉnh, ánh xạ cũ → mới
- [thanglequoc/vietnamese-provinces-database](https://github.com/thanglequoc/vietnamese-provinces-database) v5.2.0 (MIT): tên hiện hành theo nghị quyết 2026
