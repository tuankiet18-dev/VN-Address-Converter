"""Spike S1: Amazon Location (geo-places v2) có geocode tốt địa chỉ VN không?

Usage:
    python s1_geocode.py <legacy_63-province-10040-ward_with_location.csv> <convert_legacy_2025_...csv> [region] [n_split]

A. Địa danh nổi tiếng (tọa độ đã biết, sai số ~100 m): độ lệch khi geocode địa chỉ đầy đủ và bản viết lộn xộn.
B. Phường cũ bị chia: geocode địa chỉ cấp phường cũ → điểm có nằm trong bbox phường cũ không.
"""
import csv
import math
import random
import sys
import time
from collections import Counter, defaultdict

import boto3

sys.stdout.reconfigure(encoding="utf-8")

# (địa chỉ đầy đủ, bản lộn xộn, lat, lon), tọa độ tham chiếu xấp xỉ
LANDMARKS = [
    ("01 Công xã Paris, Phường Bến Nghé, Quận 1, Thành phố Hồ Chí Minh", "1 cong xa paris q1 hcm", 10.7798, 106.6990),
    ("135 Nam Kỳ Khởi Nghĩa, Phường Bến Thành, Quận 1, Thành phố Hồ Chí Minh", "135 nam ky khoi nghia p ben thanh q1", 10.7770, 106.6953),
    ("2 Công xã Paris, Phường Bến Nghé, Quận 1, Thành phố Hồ Chí Minh", "2 cong xa paris ben nghe quan 1", 10.7799, 106.7000),
    ("2 Hải Triều, Phường Bến Nghé, Quận 1, Thành phố Hồ Chí Minh", "2 hai trieu q1 tphcm", 10.7717, 106.7044),
    ("58 Quốc Tử Giám, Phường Văn Miếu, Quận Đống Đa, Hà Nội", "58 quoc tu giam dong da hn", 21.0287, 105.8355),
    ("1 Tràng Tiền, Phường Phan Chu Trinh, Quận Hoàn Kiếm, Hà Nội", "1 trang tien hoan kiem ha noi", 21.0245, 105.8576),
    ("2 Hùng Vương, Phường Điện Biên, Quận Ba Đình, Hà Nội", "2 hung vuong ba dinh hn", 21.0368, 105.8347),
    ("119 Trần Phú, Phường Hải Châu 1, Quận Hải Châu, Đà Nẵng", "119 tran phu hai chau da nang", 16.0680, 108.2240),
    ("2 Trần Hưng Đạo, Phường Phú Hòa, Thành phố Huế, Thừa Thiên Huế", "2 tran hung dao phu hoa hue", 16.4733, 107.5880),
]


def haversine_m(lat1, lon1, lat2, lon2):
    r = 6371000
    p1, p2 = math.radians(lat1), math.radians(lat2)
    dp, dl = p2 - p1, math.radians(lon2 - lon1)
    a = math.sin(dp / 2) ** 2 + math.cos(p1) * math.cos(p2) * math.sin(dl / 2) ** 2
    return 2 * r * math.asin(math.sqrt(a))


def parse_bbox(s):
    # "lat1,lon1 – lat2,lon2"
    a, b = [p.strip() for p in s.split("–")]
    la1, lo1 = map(float, a.split(","))
    la2, lo2 = map(float, b.split(","))
    return min(la1, la2), min(lo1, lo2), max(la1, la2), max(lo1, lo2)


def main():
    legacy_csv, convert_csv = sys.argv[1], sys.argv[2]
    region = sys.argv[3] if len(sys.argv) > 3 else "ap-southeast-2"
    n_split = int(sys.argv[4]) if len(sys.argv) > 4 else 50
    geo = boto3.client("geo-places", region_name=region)
    latencies = []

    def geocode(q):
        t = time.perf_counter()
        r = geo.geocode(QueryText=q, Filter={"IncludeCountries": ["VNM"]}, MaxResults=1, Language="vi")
        latencies.append((time.perf_counter() - t) * 1000)
        items = r.get("ResultItems", [])
        return items[0] if items else None

    print(f"Region: {region}\n\n## A. Địa danh (tọa độ tham chiếu xấp xỉ)\n")
    print("| Địa chỉ | Loại kết quả | Lệch (đầy đủ) | Lệch (lộn xộn) |\n|---|---|---|---|")
    for full, messy, lat, lon in LANDMARKS:
        cells = []
        ptype = ""
        for q in (full, messy):
            it = geocode(q)
            if not it:
                cells.append("không có")
                continue
            lo, la = it["Position"]
            ptype = ptype or it["PlaceType"]
            cells.append(f"{haversine_m(lat, lon, la, lo):,.0f} m ({it['PlaceType']})")
        print(f"| {full} | {ptype} | {cells[0]} | {cells[1]} |")

    legacy = {(r["provinceCode"], r["wardCode"]): r for r in csv.DictReader(open(legacy_csv, encoding="utf-8"))}
    by_old = defaultdict(list)
    for r in csv.DictReader(open(convert_csv, encoding="utf-8")):
        by_old[(r["provinceCode"], r["wardCode"])].append(r)
    split_keys = [k for k, v in by_old.items() if len(v) > 1 and k in legacy]
    rnd = random.Random(7)
    sample = rnd.sample(split_keys, min(n_split, len(split_keys)))

    inside, types, scores, misses = 0, Counter(), [], []
    for k in sample:
        w = legacy[k]
        q = f"{w['ward']}, {w['district']}, {w['province']}"
        it = geocode(q)
        if not it:
            misses.append((q, "không có kết quả"))
            continue
        lo, la = it["Position"]
        a, b, c, d = parse_bbox(w["wardBounds"])
        ok = a <= la <= c and b <= lo <= d
        inside += ok
        types[it["PlaceType"]] += 1
        scores.append(it.get("MatchScores", {}).get("Overall", 0))
        if not ok:
            misses.append((q, f"{it['Address'].get('Label')} ({it['PlaceType']})"))

    n = len(sample)
    print(f"\n## B. {n} phường cũ bị chia: geocode cấp phường\n")
    print(f"- Điểm nằm trong bbox phường cũ: **{inside}/{n} ({inside / n:.0%})**")
    print(f"- Loại kết quả: {dict(types)}")
    if scores:
        print(f"- MatchScore trung bình: {sum(scores) / len(scores):.2f}")
    print("- Ví dụ sai:")
    for q, got in misses[:6]:
        print(f"  - `{q}` → {got}")

    latencies.sort()
    p = lambda x: latencies[min(len(latencies) - 1, int(len(latencies) * x))]
    print(f"\n## Độ trễ ({len(latencies)} lần gọi từ máy local)\n- p50 {p(0.5):.0f} ms, p95 {p(0.95):.0f} ms")


if __name__ == "__main__":
    main()
