Dataset: `test.csv` · 2100 địa chỉ · nạp index 361 ms

| Biến thể | Đúng | Tỷ lệ | Tự tin (Resolved) | Đúng trong Resolved |
|---|---|---|---|---|
| clean | 300/300 | 100.0% | 100% | 100.0% |
| no_accent | 299/300 | 99.7% | 99% | 100.0% |
| abbrev | 300/300 | 100.0% | 100% | 100.0% |
| no_comma | 300/300 | 100.0% | 100% | 100.0% |
| no_district | 297/300 | 99.0% | 93% | 100.0% |
| typo | 292/300 | 97.3% | 91% | 100.0% |
| worst | 298/300 | 99.3% | 89% | 100.0% |
| **Tổng** | 2086/2100 | 99.3% | 96% | 100.0% |

Độ trễ (1 luồng): p50 3.216 ms · p95 11.099 ms · p99 19.091 ms

### Ví dụ sai
- [no_district] `Kiệt 12/4 Lý Thường Kiệt, Phường 8, Thành phố Hồ Chí Minh` → `Phường Thông Tây Hội, Thành phố Hồ Chí Minh` (conf 0.48, exact, split  ); mong đợi mã 27073
- [typo] `Thôn Đông, Xã Nà óB, Huyện Mai Sơn, Tỉnh Sơn La` → `∅, ` (conf 0, , split  ); mong đợi mã 4136
- [typo] `3 Hai Bà Trưng, Xã Hạ ỹM, Huyện Bố Trạch, Tỉnh Quảng Bình` → `Phường Móng Cái 1, Thành phố Quảng Ninh` (conf 0.651, fuzzy, split  ); mong đợi mã 19126
- [typo] `102/7 Phan Đình Phùng, Xã Ka ôĐ, Huyện Đơn Dương, Tỉnh Lâm Đồng` → `∅, ` (conf 0, , split  ); mong đợi mã 24943
- [worst] `45 tran hung dao xmong hoa tphoa binh hoa binh` → `Xã Thịnh Minh, Tỉnh Phú Thọ` (conf 0.525, fuzzy, split  ); mong đợi mã 4894
- [typo] `Ấp 3, Xã Hạ ễL, Huyện Ân Thi, Tỉnh Hưng Yên` → `Xã Ân Thi, Tỉnh Hưng Yên` (conf 0.49, exact, split  ); mong đợi mã 12196
- [no_district] `45 Trần Hưng Đạo, Xã Đồng Tiến, Tỉnh Bắc Giang` → `Xã Xuân Lương, Thành phố Bắc Ninh` (conf 0.48, exact, split  ); mong đợi mã 7822
- [typo] `45 Trần Hưng Đạo, Xã Mỹ Tàr, Thành phố Cao Lãnh, Tỉnh Đồng Tháp` → `Phường Mỹ Ngãi, Tỉnh Đồng Tháp` (conf 0.48, fuzzy, split  ); mong đợi mã 29888
- [typo] `88 Quang Trung, Xã áP Mỳ, Huyện Mường Nhé, Tỉnh Điện Biên` → `Xã Mường Nhé, Tỉnh Điện Biên` (conf 0.416, exact, split  ); mong đợi mã 3162
- [no_district] `Ấp 3, Phường 14, Thành phố Hồ Chí Minh` → `Phường An Hội Tây, Thành phố Hồ Chí Minh` (conf 0.48, exact, split  ); mong đợi mã 27343
- [no_accent] `so 7 nguyen hue, xa chau binh, huyen quy chau, tinh nghe an` → `Xã Châu Tiến, Tỉnh Nghệ An` (conf 0.6, exact, split  ); mong đợi mã 16804
- [typo] `Số 7 Nguyễn Huệ, Xã Châu ìBnh, Huyện Quỳ Châu, Tỉnh Nghệ An` → `Xã Châu Tiến, Tỉnh Nghệ An` (conf 0.525, fuzzy, split  ); mong đợi mã 16804
- [worst] `so 7 nguyen hue xchau binh hquy chau nghe an` → `Xã Châu Tiến, Tỉnh Nghệ An` (conf 0.507, fuzzy, split  ); mong đợi mã 16804
- [typo] `Tổ 5, Xã Trà ưDơng, Huyện Bắc Trà My, Tỉnh Quảng Nam` → `Xã Trà Liên, Thành phố Đà Nẵng` (conf 0.525, fuzzy, split  ); mong đợi mã 20900
