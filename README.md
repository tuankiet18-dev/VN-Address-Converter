# VN Address Converter

Chuyển địa chỉ Việt Nam **cũ (63 tỉnh, có quận/huyện)** sang **mới (34 tỉnh, sau sáp nhập 01/07/2025)**. Xử lý tốt địa chỉ lộn xộn, thiếu cấp huyện và gõ sai. Viết bằng .NET 8; phần API chạy trên AWS (đang làm).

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

## Chạy thử

```powershell
./data/fetch-sources.ps1                                    # tải dữ liệu nguồn (MIT) vào data/raw
dotnet run --project src/VnAddr.IndexBuilder -c Release     # sinh data/index/index.json.gz (~315 KB)
dotnet run --project src/VnAddr.Cli -c Release -- convert "123 nguyen trai p2 q5 hcm"
dotnet test
```

Đánh giá lại:

```powershell
python eval/gen_dataset.py data/raw/convert_legacy_2025_with_location_and_default_ward.csv eval/datasets/dev.csv --n 300 --seed 42
python eval/gen_dataset.py data/raw/convert_legacy_2025_with_location_and_default_ward.csv eval/datasets/test.csv --n 300 --seed 2027 --exclude eval/datasets/dev.csv
dotnet run --project src/VnAddr.Cli -c Release -- eval eval/datasets/test.csv eval/reports/vnaddr_test.md
python eval/baseline.py eval/datasets/test.csv eval/reports/baseline_test.md   # cần: pip install vietnamadminunits
```

## Cấu trúc

| Thư mục | Nội dung |
|---|---|
| `src/VnAddr.Core` | Chuẩn hóa tiếng Việt, tách token, so khớp theo cửa sổ (OSA), chấm điểm, chuyển đổi. Không phụ thuộc AWS. |
| `src/VnAddr.IndexBuilder` | Dữ liệu nguồn → index (JSON gzip) |
| `src/VnAddr.Cli` | `convert`, `eval` |
| `tests/VnAddr.Core.Tests` | xUnit, index dựng tay cho các ca khó |
| `eval/` | Sinh dataset, chạy baseline, báo cáo, spike scripts |

## Nguồn dữ liệu

- [tranngocminhhieu/vietnamadminunits](https://github.com/tranngocminhhieu/vietnamadminunits) (MIT): danh mục 63/34 tỉnh, ánh xạ cũ → mới
- [thanglequoc/vietnamese-provinces-database](https://github.com/thanglequoc/vietnamese-provinces-database) v5.2.0 (MIT): tên hiện hành theo nghị quyết 2026
