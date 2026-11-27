# Spike S3 + S4: Kết quả

> Ngày: 27/11/2026 · Script: [`eval/spikes/s4_baseline.py`](../../eval/spikes/s4_baseline.py) · Kết quả thô: [`eval/spikes/s4_result.md`](../../eval/spikes/s4_result.md)

## S3: Dữ liệu ánh xạ

### Nguồn `vietnamadminunits` (`data/processed/`, MIT)
| File | Dòng | Nội dung |
|---|---|---|
| `legacy_63-province-10040-ward_with_location.csv` | 10.040 | Phường cũ, có tọa độ tâm + bounding box |
| `2025_34-province-3221-ward_with_location.csv` | 3.321 | Phường mới, tọa độ tâm, diện tích |
| `convert_legacy_2025_with_location_and_default_ward.csv` | 10.602 | Ánh xạ cũ → mới |

Ánh xạ **có đánh dấu phường bị chia** qua các cột `isDividedWard`, `isDefaultNewWard`, `isNearestNewWard`, `isNewWardPolygonContainsWard`.

### Phường bị chia
- **471/10.040 phường cũ (4,7%)** ánh xạ tới nhiều phường mới: 397 tới 2 phường, 58 tới 3, 15 tới 4, 1 tới 5.
- Với mỗi phường bị chia, thư viện chọn **1 phường "mặc định"**. Cột `isDefaultNewWard` trùng hoàn toàn với `isNearestNewWard` (471/471), tức là chọn **phường mới có tâm gần tâm phường cũ nhất**. Thư viện không dùng tên đường hay tọa độ của chính địa chỉ.
- → Với địa chỉ thuộc 4,7% phường này, baseline **có thể sai** khi nhà nằm ở phần không phải "mặc định". Tính năng giải quyết phường bị chia **có giá trị thật**. Chưa đo được tỷ lệ sai vì cần bộ test có nhãn theo bản đồ (bộ `split`).

### Thay đổi năm 2026 (diff `vietnamese-provinces-database` v3.0.2 → v5.2.0)
| Phiên bản | Thay đổi |
|---|---|
| v3.0.2 → v3.1.0 | 201 phường **đổi cách đặt dấu**: "Hòa" → "Hoà", "Thủy" → "Thuỷ"… Không đổi mã. |
| v3.1.0 → v5.1.0 | 1 sửa mã (Xã Ba Chẽ 06978 → 06970), 1 sửa tên (Phó Bảng → Phố Bảng) |
| v5.1.0 → v5.2.0 | 12 xã **lên phường** (VD: Xã Bố Hạ → Phường Bố Hạ, tỉnh Bắc Ninh), giữ mã |

Số lượng vẫn là 3.321 phường. **Không có sáp nhập hay chia tách mới**, chỉ đổi tên, đổi loại đơn vị và một lần sửa mã.

**Hệ quả cho thiết kế:**
- Tính năng `asOf` nối chuỗi thay đổi **giá trị thấp**. Hạ xuống mức đơn giản: mỗi kết quả kèm `datasetVersion`, đơn vị hành chính có `aliases` (tên cũ, kiểu cũ), mã ổn định. Bỏ đồ thị `Transition` nhiều tầng khỏi v1.
- **Cách đặt dấu thanh** ("Hòa"/"Hoà") phải được chuẩn hóa ở bước so khớp, vì hai nguồn dữ liệu đang dùng hai kiểu khác nhau.
- Kết quả của baseline (dữ liệu 10/2025) đã lỗi thời ở 12 phường (vẫn trả "Xã" thay vì "Phường").

## S4: Baseline `vietnamadminunits` 1.0.4

200 phường cũ **không bị chia** (seed 42) × 7 biến thể = 1.400 địa chỉ. Đúng = `ward_code` trùng phường mới.

| Biến thể | Ví dụ | Đúng |
|---|---|---|
| clean | `12 Lê Lợi, Phường Phúc Xá, Quận Ba Đình, Thành phố Hà Nội` | **100%** |
| no_accent | `12 le loi, phuong phuc xa, quan ba dinh, thanh pho ha noi` | 99,0% |
| abbrev | `12 Lê Lợi, P.Phúc Xá, Q.Ba Đình, HN` | **100%** |
| no_comma | `12 Lê Lợi Phường Phúc Xá Quận Ba Đình Thành phố Hà Nội` | **100%** |
| worst | `12 le loi pphuc xa qba dinh hn` | 97,0% |
| typo (đảo 2 ký tự trong tên phường) | `Xã Tùgn Bá, Huyện Vị Xuyên, Tỉnh Hà Giang` | **32,5%** |
| no_district (bỏ cấp huyện) | `88 Quang Trung, Phường Quang Vinh, Tỉnh Thái Nguyên` | **0%** |
| **Tổng** | | 75,5% |

Bổ sung: **96,0%** phường cũ có tên **duy nhất trong tỉnh**. Nghĩa là gần như mọi địa chỉ thiếu cấp huyện đều xác định được, nhưng baseline trả `ward = None` cho toàn bộ.

Chạy rất nhanh: khoảng 2 ms/địa chỉ.

### Đánh giá
- **Baseline mạnh hơn dự đoán ở các trường hợp "lộn xộn" thông thường**: bỏ dấu, viết tắt, không dấu phẩy đều ≥ 97%. Câu chuyện "thư viện cũ cần dấu phẩy" trong design **không đúng**. Cần sửa.
- **Điểm yếu rõ ràng, đo được:**
  1. **Thiếu cấp huyện**: 0%, trong khi 96% có thể giải được. Kiểu địa chỉ này rất phổ biến ("Phường Bến Nghé, TP.HCM").
  2. **Lỗi chính tả** trong tên phường: 32,5%.
  3. **Phường bị chia** (4,7%): chọn theo tâm gần nhất, không dùng vị trí thật của địa chỉ.
  4. **Dữ liệu cũ**: không có thay đổi 2026.
- Đây đúng là kịch bản dự phòng trong design (S4): trọng tâm chuyển sang **độ bền với dữ liệu thiếu/sai + phường bị chia + sản phẩm hóa (API, bulk)**, thay vì "xử lý địa chỉ lộn xộn" nói chung.

### Giới hạn của spike
- Nhiễu là **nhân tạo**. Cần bộ `real` (~200 địa chỉ doanh nghiệp công khai) để xác nhận phân bố lỗi thực tế.
- Biến thể `typo` chỉ đảo 2 ký tự. Lỗi thật còn có thiếu dấu một phần, gõ Telex sót ("Hoaf"), nhầm âm.
- Chưa đo phường bị chia (cần nhãn theo bản đồ).

## Mục tiêu mới cho v1 (đề xuất)
| Tập | Baseline | Mục tiêu |
|---|---|---|
| clean / no_accent / abbrev / no_comma / worst | 97–100% | ≥ baseline (không được kém hơn) |
| no_district | 0% | ≥ 90% |
| typo | 32,5% | ≥ 85% |
| split (cần tạo) | ? | cao hơn baseline có ý nghĩa |
| real (cần tạo) | ? | ≥ baseline + 10 điểm |
