Region: ap-southeast-1

| Model | Đúng cả 3 cấp | p50 ms | Token vào/ra TB | Lỗi |
|---|---|---|---|---|
| apac.amazon.nova-micro-v1:0 | 1/6 | 550 | 673/46 | 0 |
| apac.amazon.nova-lite-v1:0 | 2/6 | 606 | 673/51 | 0 |
| global.amazon.nova-2-lite-v1:0 | 2/6 | 934 | 1105/73 | 0 |

### Chi tiết
- ✅ `nova-micro-v1:0` `88 Quang Trung, Xã Tùgn Bá, Huyện Vị Xuyên, Tỉnh Hà Giang` → {"province": "Tỉnh Hà Giang", "street": "88 Quang Trung", "district": "Huyện Vị Xuyên", "ward": "Xã Tùng Bá"}
- ❌ `nova-micro-v1:0` `Số 7 Nguyễn Huệ, Xã Việt Tuhận, Huyện Vũ Thư, Tỉnh Thái Bình` → {"province": "Tỉnh Thái Bình", "street": "Số 7 Nguyễn Huệ", "district": "Huyện Vũ Thư", "ward": "Xã Việt Tuhận"}
- ❌ `nova-micro-v1:0` `12 le loi xkhanh van hyen khanh ninh binh` → {"province": "Thành phố Hồ Chí Minh", "district": "Quận 1", "ward": "Phường 2"}
- ❌ `nova-micro-v1:0` `45 tran hung dao xloc thuan hloc ninh binh phuoc` → {"province": "Thành phố Hồ Chí Minh", "street": "45 Trần Hưng Đạo", "district": "Quận 5", "ward": "Phường 2"}
- ❌ `nova-micro-v1:0` `123 nguyen trai p2 q5 hcm` → {"province": "Thành phố Hồ Chí Minh", "street": "123 Nguyễn Trái", "district": "Q5", "ward": "P2"}
- ❌ `nova-micro-v1:0` `kiot 5 cho dong ba, p phu hoa, tp hue` → {"province": "Thành phố Huế", "district": "Phú Hòa", "ward": "Kiot 5"}
- ✅ `nova-lite-v1:0` `88 Quang Trung, Xã Tùgn Bá, Huyện Vị Xuyên, Tỉnh Hà Giang` → {"province": "Tỉnh Hà Giang", "street": "88 Quang Trung", "district": "Huyện Vị Xuyên", "ward": "Xã Tùng Bá"}
- ❌ `nova-lite-v1:0` `Số 7 Nguyễn Huệ, Xã Việt Tuhận, Huyện Vũ Thư, Tỉnh Thái Bình` → {"province": "Tỉnh Thái Bình", "street": "Số 7 Nguyễn Huệ", "district": "Huyện Vũ Thư", "ward": "Xã Việt Tự"}
- ❌ `nova-lite-v1:0` `12 le loi xkhanh van hyen khanh ninh binh` → {"province": "Tỉnh Ninh Bình", "street": "12 Lê Lợi", "district": "Quận Khánh Hòa", "ward": "Phường Khánh Văn"}
- ❌ `nova-lite-v1:0` `45 tran hung dao xloc thuan hloc ninh binh phuoc` → {"province": "Tỉnh Bình Phước", "street": "45 Trần Hưng Đạo", "district": "Huyện Lộc Ninh", "ward": "Xóm Lốc Thượng"}
- ✅ `nova-lite-v1:0` `123 nguyen trai p2 q5 hcm` → {"province": "Thành phố Hồ Chí Minh", "street": "123 Nguyễn Trại", "district": "Quận 5", "ward": "Phường 2"}
- ❌ `nova-lite-v1:0` `kiot 5 cho dong ba, p phu hoa, tp hue` → {"province": "Tỉnh Huế", "district": "Phường Phú Hòa", "ward": "Kiot 5 cho đồng ba"}
- ✅ `nova-2-lite-v1:0` `88 Quang Trung, Xã Tùgn Bá, Huyện Vị Xuyên, Tỉnh Hà Giang` → {"ward": "Xã Tùng Bá", "district": "Huyện Vị Xuyên", "province": "Tỉnh Hà Giang", "street": "88 Quang Trung"}
- ❌ `nova-2-lite-v1:0` `Số 7 Nguyễn Huệ, Xã Việt Tuhận, Huyện Vũ Thư, Tỉnh Thái Bình` → {"ward": "Xã Việt Tuhận", "district": "Huyện Vũ Thư", "province": "Tỉnh Thái Bình", "street": "Số 7 Nguyễn Huệ"}
- ❌ `nova-2-lite-v1:0` `12 le loi xkhanh van hyen khanh ninh binh` → {"street": "12 Lê Lợi", "ward": "Phường Xã Khánh", "district": "Huyện Văn Huyên", "province": "Tỉnh Khánh Hòa"}
- ❌ `nova-2-lite-v1:0` `45 tran hung dao xloc thuan hloc ninh binh phuoc` → {"ward": "Phường Thuan Hloc", "district": "Huyện Ninh Bình", "province": "Tỉnh Phú Yên", "street": "45 Trần Hưng Đạo"}
- ✅ `nova-2-lite-v1:0` `123 nguyen trai p2 q5 hcm` → {"ward": "Phường 2", "district": "Quận 5", "province": "Thành phố Hồ Chí Minh", "street": "123 Nguyễn Trãi"}
- ❌ `nova-2-lite-v1:0` `kiot 5 cho dong ba, p phu hoa, tp hue` → {"ward": "Phường Phú Hòa", "district": "Quận Phú Hội", "province": "Thành phố Huế", "street": "Kiốt 5 Chợ Đồng Bà"}
