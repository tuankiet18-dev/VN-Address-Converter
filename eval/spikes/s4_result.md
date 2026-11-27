Sample: 200 phường cũ không bị chia (seed cố định). Phường bị chia bỏ qua: 471

| Biến thể | Đúng | Tỷ lệ |
|---|---|---|
| clean | 200/200 | 100.0% |
| no_accent | 198/200 | 99.0% |
| abbrev | 200/200 | 100.0% |
| no_comma | 200/200 | 100.0% |
| no_district | 0/200 | 0.0% |
| typo | 65/200 | 32.5% |
| worst | 194/200 | 97.0% |
| **Tổng** | 1057/1400 | 75.5% |

### no_district: ví dụ sai
- `88 Quang Trung, Phường Quang Vinh, Tỉnh Thái Nguyên` → mong đợi `Phường Quan Triều, Tỉnh Thái Nguyên`, nhận `None, Tỉnh Thái Nguyên`
- `88 Quang Trung, Xã Tùng Bá, Tỉnh Hà Giang` → mong đợi `Xã Tùng Bá, Tỉnh Tuyên Quang`, nhận `None, Tỉnh Tuyên Quang`
- `45 Trần Hưng Đạo, Xã Yên Lạc, Tỉnh Thanh Hóa` → mong đợi `Xã Yên Thọ, Tỉnh Thanh Hóa`, nhận `None, Tỉnh Thanh Hóa`
- `12 Lê Lợi, Xã Khánh Vân, Tỉnh Ninh Bình` → mong đợi `Xã Yên Khánh, Tỉnh Ninh Bình`, nhận `None, Tỉnh Ninh Bình`
### typo: ví dụ sai
- `88 Quang Trung, Xã Tùgn Bá, Huyện Vị Xuyên, Tỉnh Hà Giang` → mong đợi `Xã Tùng Bá, Tỉnh Tuyên Quang`, nhận `None, Tỉnh Tuyên Quang`
- `12 Lê Lợi, Xã Khánh âVn, Huyện Yên Khánh, Tỉnh Ninh Bình` → mong đợi `Xã Yên Khánh, Tỉnh Ninh Bình`, nhận `None, Tỉnh Ninh Bình`
- `Số 7 Nguyễn Huệ, Xã Việt Tuhận, Huyện Vũ Thư, Tỉnh Thái Bình` → mong đợi `Xã Thư Vũ, Tỉnh Hưng Yên`, nhận `None, Tỉnh Hưng Yên`
- `88 Quang Trung, Xã Thanh Lmâ, Huyện Ba Chẽ, Tỉnh Quảng Ninh` → mong đợi `Xã Kỳ Thượng, Tỉnh Quảng Ninh`, nhận `None, Tỉnh Quảng Ninh`
### worst: ví dụ sai
- `12 le loi xkhanh van hyen khanh ninh binh` → mong đợi `Xã Yên Khánh, Tỉnh Ninh Bình`, nhận `None, Thành phố Hà Nội`
- `12 le loi xphu thanh hphu tan an giang` → mong đợi `Xã Chợ Vàm, Tỉnh An Giang`, nhận `None, Tỉnh An Giang`
- `45 tran hung dao xloc thuan hloc ninh binh phuoc` → mong đợi `Xã Lộc Ninh, Tỉnh Đồng Nai`, nhận `None, Tỉnh Ninh Bình`
- `12 le loi xkhanh trung hyen khanh ninh binh` → mong đợi `Xã Khánh Trung, Tỉnh Ninh Bình`, nhận `None, Thành phố Hà Nội`
### no_accent: ví dụ sai
- `12 le loi, xa phu thanh, huyen phu tan, tinh an giang` → mong đợi `Xã Chợ Vàm, Tỉnh An Giang`, nhận `None, Tỉnh An Giang`
- `3 hai ba trung, xa dong thanh, thi xa binh minh, tinh vinh long` → mong đợi `Phường Đông Thành, Tỉnh Vĩnh Long`, nhận `None, Tỉnh Vĩnh Long`
