Region: ap-southeast-2

## A. Địa danh (tọa độ tham chiếu xấp xỉ)

| Địa chỉ | Loại kết quả | Lệch (đầy đủ) | Lệch (lộn xộn) |
|---|---|---|---|
| 01 Công xã Paris, Phường Bến Nghé, Quận 1, Thành phố Hồ Chí Minh | PointAddress | 79 m (PointAddress) | 79 m (PointAddress) |
| 135 Nam Kỳ Khởi Nghĩa, Phường Bến Thành, Quận 1, Thành phố Hồ Chí Minh | PointAddress | 184 m (PointAddress) | 184 m (PointAddress) |
| 2 Công xã Paris, Phường Bến Nghé, Quận 1, Thành phố Hồ Chí Minh | PointAddress | 55 m (PointAddress) | 55 m (PointAddress) |
| 2 Hải Triều, Phường Bến Nghé, Quận 1, Thành phố Hồ Chí Minh | PointAddress | 25 m (PointAddress) | 1,037,109 m (District) |
| 58 Quốc Tử Giám, Phường Văn Miếu, Quận Đống Đa, Hà Nội | PointAddress | 178 m (PointAddress) | 135 m (PointAddress) |
| 1 Tràng Tiền, Phường Phan Chu Trinh, Quận Hoàn Kiếm, Hà Nội | PointAddress | 180 m (PointAddress) | 293 m (PointAddress) |
| 2 Hùng Vương, Phường Điện Biên, Quận Ba Đình, Hà Nội | PointOfInterest | 583 m (PointOfInterest) | 267 m (PointAddress) |
| 119 Trần Phú, Phường Hải Châu 1, Quận Hải Châu, Đà Nẵng | PointAddress | 13 m (PointAddress) | 13 m (PointAddress) |
| 2 Trần Hưng Đạo, Phường Phú Hòa, Thành phố Huế, Thừa Thiên Huế | PointAddress | 275 m (PointAddress) | 275 m (PointAddress) |

## B. 50 phường cũ bị chia: geocode cấp phường

- Điểm nằm trong bbox phường cũ: **40/50 (80%)**
- Loại kết quả: {'District': 38, 'PointOfInterest': 6, 'Locality': 1, 'Street': 5}
- MatchScore trung bình: 0.83
- Ví dụ sai:
  - `Xã Quang Trung, Huyện Thạch Thất, Thành phố Hà Nội` → Sơn Mykolor Công Duyên, ĐT.419, Xã Chàng Sơn, Huyện Thạch Thất, Hà Nội, Việt Nam (PointOfInterest)
  - `Phường Đại Bản, Quận Hồng Bàng, Thành phố Hải Phòng` → Quận Hồng Bàng, Việt Nam (Locality)
  - `Phường Thụy Khuê, Quận Tây Hồ, Thành phố Hà Nội` → Ngõ Thụy Khuê, Phường Bưởi, Quận Tây Hồ, Hà Nội, Việt Nam (Street)
  - `Xã Quảng Long, Huyện Hải Hà, Tỉnh Quảng Ninh` → Xã Quảng Long, Huyện Hải Hà, Việt Nam (District)
  - `Phường Lê Hồng Phong, Thành phố Thủy Nguyên, Thành phố Hải Phòng` → Ngõ 5 Lê Hồng Phong, Phường Nguyễn Trãi, Hải Dương, Hải Dương, Việt Nam (Street)
  - `Phường An Hải, Quận An Dương, Thành phố Hải Phòng` → Phường An Dương, Quận Lê Chân, Việt Nam (District)

## Độ trễ (68 lần gọi từ máy local)
- p50 419 ms, p95 539 ms
