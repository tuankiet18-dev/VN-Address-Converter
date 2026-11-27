Dataset: `dev.csv` · 2100 địa chỉ · nạp index 337 ms

| Biến thể | Đúng | Tỷ lệ | Tự tin (Resolved) | Đúng trong Resolved |
|---|---|---|---|---|
| clean | 300/300 | 100.0% | 99% | 100.0% |
| no_accent | 300/300 | 100.0% | 99% | 100.0% |
| abbrev | 300/300 | 100.0% | 99% | 100.0% |
| no_comma | 300/300 | 100.0% | 99% | 100.0% |
| no_district | 287/300 | 95.7% | 88% | 100.0% |
| typo | 295/300 | 98.3% | 91% | 100.0% |
| worst | 296/300 | 98.7% | 83% | 100.0% |
| **Tổng** | 2078/2100 | 99.0% | 94% | 100.0% |

Độ trễ (1 luồng): p50 3.228 ms · p95 7.263 ms · p99 10.114 ms

### Ví dụ sai
- [no_district] `Kiệt 12/4 Lý Thường Kiệt, Xã Hồng Phong, Tỉnh Lạng Sơn` → `Xã Hồng Phong, Tỉnh Lạng Sơn` (conf 0.48, exact); mong đợi mã 6184
- [no_district] `102/7 Phan Đình Phùng, Xã Đức Long, Tỉnh Cao Bằng` → `Xã Nam Tuấn, Tỉnh Cao Bằng` (conf 0.48, exact); mong đợi mã 1822
- [typo] `3 Hai Bà Trưng, Xã ũV Lễ, Huyện Kiến Xương, Tỉnh Thái Bình` → `Xã Kiến Xương, Tỉnh Hưng Yên` (conf 0.49, exact); mong đợi mã 13132
- [worst] `so 7 nguyen hue pan binh b tphong ngu dong thap` → `Phường Hồng Ngự, Tỉnh Đồng Tháp` (conf 0.54, fuzzy); mong đợi mã 29954
- [no_district] `88 Quang Trung, Xã Bình Thạnh, Tỉnh Đồng Tháp` → `Phường Hồng Ngự, Tỉnh Đồng Tháp` (conf 0.48, exact); mong đợi mã 30112
- [no_district] `Thôn Đông, Xã Tân Bình Thạnh, Tỉnh Tiền Giang` → `Phường Thanh Hoà, Tỉnh Đồng Tháp` (conf 0.588, exact); mong đợi mã 28603
- [no_district] `3 Hai Bà Trưng, Xã Hòa Bình, Tỉnh Lạng Sơn` → `Xã Thiện Long, Tỉnh Lạng Sơn` (conf 0.48, exact); mong đợi mã 6391
- [worst] `kiet 12/4 ly thuong kiet xphu xa hcao loc lang son` → `Phường Kỳ Lừa, Tỉnh Lạng Sơn` (conf 0.714, fuzzy); mong đợi mã 6184
- [typo] `Thôn Đông, Xã Hải nA, Huyện Hải Hậu, Tỉnh Nam Định` → `Xã Hải Hưng, Tỉnh Ninh Bình` (conf 0.5, fuzzy); mong đợi mã 14281
- [no_district] `Thôn Đông, Phường 16, Thành phố Hồ Chí Minh` → `Phường An Hội Đông, Thành phố Hồ Chí Minh` (conf 0.48, exact); mong đợi mã 27259
- [typo] `12 Lê Lợi, Xã aL Dạ, Huyện Hàm Thuận Bắc, Tỉnh Bình Thuận` → `∅, ` (conf 0, ); mong đợi mã 23065
- [no_district] `Kiệt 12/4 Lý Thường Kiệt, Xã Tân Hưng, Tỉnh Bình Phước` → `Xã Tân Hưng, Thành phố Đồng Nai` (conf 0.48, exact); mong đợi mã 25378
- [typo] `102/7 Phan Đình Phùng, Xã Mỹ àH, Thành phố Nam Định, Tỉnh Nam Định` → `∅, ` (conf 0, ); mong đợi mã 13693
- [no_district] `Tổ 5, Phường 10, Thành phố Hồ Chí Minh` → `Phường Gò Vấp, Thành phố Hồ Chí Minh` (conf 0.48, exact); mong đợi mã 27232
- [no_district] `Thôn Đông, Phường Lam Sơn, Tỉnh Thanh Hóa` → `Phường Hạc Thành, Tỉnh Thanh Hoá` (conf 0.48, exact); mong đợi mã 14812
- [worst] `kiet 12/4 ly thuong kiet pan binh a tphong ngu dong thap` → `Phường Hồng Ngự, Tỉnh Đồng Tháp` (conf 0.54, fuzzy); mong đợi mã 29954
- [worst] `kiet 12/4 ly thuong kiet pan binh tpdi an binh duong` → `Phường Tân Đông Hiệp, Thành phố Hồ Chí Minh` (conf 0.514, fuzzy); mong đợi mã 25942
- [no_district] `Ấp 3, Phường 16, Thành phố Hồ Chí Minh` → `Phường An Hội Đông, Thành phố Hồ Chí Minh` (conf 0.48, exact); mong đợi mã 27238
- [no_district] `102/7 Phan Đình Phùng, Phường 17, Thành phố Hồ Chí Minh` → `Phường Gò Vấp, Thành phố Hồ Chí Minh` (conf 0.48, exact); mong đợi mã 26944
- [no_district] `Kiệt 12/4 Lý Thường Kiệt, Phường 13, Thành phố Hồ Chí Minh` → `Phường Bình Lợi Trung, Thành phố Hồ Chí Minh` (conf 0.48, exact); mong đợi mã 27343
- [no_district] `88 Quang Trung, Xã AYun, Tỉnh Gia Lai` → `Xã Ayun, Tỉnh Gia Lai` (conf 0.48, exact); mong đợi mã 23954
- [typo] `88 Quang Trung, Xã AuYn, Huyện Chư Sê, Tỉnh Gia Lai` → `Xã Chư Sê, Tỉnh Gia Lai` (conf 0.49, exact); mong đợi mã 23954
