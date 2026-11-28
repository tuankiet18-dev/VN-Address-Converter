"""Sinh bộ test cho phường bị chia bằng reverse geocoding (Amazon Location).

Ý tưởng: với mỗi phường cũ bị chia và mỗi phường mới nhận một phần của nó,
  1. lấy điểm ngẫu nhiên trong polygon phường mới ∩ bbox phường cũ,
  2. reverse geocode → địa chỉ có số nhà (PointAddress) + vị trí của chính địa chỉ đó,
  3. chỉ giữ nếu Location nói địa chỉ thuộc đúng phường cũ (Address.District) và vị trí rơi vào một phường mới ứng viên,
  4. đáp án = phường mới chứa vị trí địa chỉ (theo polygon).
Gọi API với IntendedUse=Storage vì kết quả được lưu lại.
Hạn chế: đáp án và bước geocode của hệ thống cùng dựa vào dữ liệu Amazon Location (xem docs).

Usage:
    python eval/gen_split_dataset.py data/raw out.csv --wards 60 --seed 7 [--region ap-northeast-1]
"""
import argparse
import csv
import json
import os
import random
import sys
import unicodedata
import zipfile
from collections import defaultdict

import boto3
from shapely.geometry import Point, box, shape

sys.stdout.reconfigure(encoding="utf-8")


def fold(s):
    s = (s or "").lower().replace("đ", "d")
    return "".join(c for c in unicodedata.normalize("NFD", s) if unicodedata.category(c) != "Mn").strip()


def short(full, typ):
    return full[len(typ) + 1:] if typ and full.startswith(typ + " ") else full


def worst(addr_parts, r):
    """Kiểu viết lộn xộn: không dấu, viết tắt, không dấu phẩy."""
    street, ward, district, province = addr_parts
    ws, ds = short(ward, r["wardType"]), short(district, r["districtType"])
    w = f"p{ws}" if ws.isdigit() else {"Phường": "p ", "Xã": "x ", "Thị trấn": "tt "}.get(r["wardType"], "") + ws
    d = f"q{ds}" if ds.isdigit() else {"Quận": "q ", "Huyện": "h ", "Thị xã": "tx ", "Thành phố": "tp "}.get(r["districtType"], "") + ds
    p = {"Hồ Chí Minh": "hcm", "Hà Nội": "hn"}.get(r["provinceShort"], r["provinceShort"])
    return fold(f"{street} {w} {d} {p}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("raw_dir")
    ap.add_argument("out")
    ap.add_argument("--wards", type=int, default=60)
    ap.add_argument("--seed", type=int, default=7)
    ap.add_argument("--region", default="ap-northeast-1")
    ap.add_argument("--tries", type=int, default=4, help="số lần reverse geocode tối đa cho mỗi cặp (phường cũ, phường mới)")
    a = ap.parse_args()
    rnd = random.Random(a.seed)
    geo = boto3.client("geo-places", region_name=a.region)

    by_old = defaultdict(list)
    for r in csv.DictReader(open(os.path.join(a.raw_dir, "convert_legacy_2025_with_location_and_default_ward.csv"), encoding="utf-8")):
        if r["wardCode"]:
            by_old[r["wardCode"]].append(r)
    split = sorted((v for v in by_old.values() if len(v) > 1), key=lambda v: float(v[0]["wardCode"]))
    sample = rnd.sample(split, a.wards)

    need = {int(r["newWardCode"]) for v in sample for r in v}
    polys = {}
    with zipfile.ZipFile(os.path.join(a.raw_dir, "vpd_v5.2.0_json.zip")) as z:
        for name in z.namelist():
            if "/wards/" in name and name.endswith(".geojson"):
                code = int(os.path.basename(name).split("_")[0])
                if code in need:
                    d = json.loads(z.read(name))
                    polys[code] = shape(d["features"][0]["geometry"]).buffer(0)

    calls = kept = 0
    rows = []
    for v in sample:
        r0 = v[0]
        la1, lo1, la2, lo2 = [float(x) for p in r0["wardBounds"].split("–") for x in p.strip().split(",")]
        old_bbox = box(min(lo1, lo2), min(la1, la2), max(lo1, lo2), max(la1, la2))
        targets = [int(r["newWardCode"]) for r in v]
        for t in targets:
            region = polys[t].intersection(old_bbox)
            if region.is_empty:
                continue
            minx, miny, maxx, maxy = region.bounds
            for _ in range(a.tries):
                pt = None
                for _ in range(200):
                    cand = Point(rnd.uniform(minx, maxx), rnd.uniform(miny, maxy))
                    if region.contains(cand):
                        pt = cand
                        break
                if pt is None:
                    break
                calls += 1
                # IntendedUse="Storage": kết quả được lưu vào file dataset (SingleUse không cho phép lưu)
                res = geo.reverse_geocode(QueryPosition=[pt.x, pt.y], MaxResults=1, Language="vi", IntendedUse="Storage",
                                          Filter={"IncludePlaceTypes": ["PointAddress"]})
                items = res.get("ResultItems", [])
                if not items:
                    continue
                it, addr = items[0], items[0].get("Address", {})
                if not addr.get("AddressNumber") or not addr.get("Street"):
                    continue
                if fold(addr.get("District")) != fold(r0["ward"]) and fold(addr.get("District")) != fold(r0["wardShort"]):
                    continue  # Location cho rằng địa chỉ thuộc phường cũ khác
                pos = Point(it["Position"])
                truth = next((c for c in targets if polys[c].covers(pos)), None)
                if truth is None:
                    continue
                street = f"{addr['AddressNumber']} {addr['Street']}"
                parts = (street, r0["ward"], r0["district"], r0["province"])
                rows.append(("clean", ", ".join(parts), r0, truth))
                rows.append(("worst", worst(parts, r0), r0, truth))
                kept += 1
                break

    with open(a.out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["id", "variant", "address", "old_ward_code", "expected_new_ward_code"])
        for i, (variant, address, r0, truth) in enumerate(rows, 1):
            w.writerow([i, variant, address, int(float(r0["wardCode"])), truth])

    default_hits = sum(1 for _, _, r0, truth in rows[::2]
                       if any(int(r["newWardCode"]) == truth and r["isDefaultNewWard"] == "True" for r in by_old[r0["wardCode"]]))
    print(f"{a.out}: {kept} địa chỉ thật × 2 kiểu viết, từ {a.wards} phường bị chia; {calls} lần reverse geocode")
    print(f"Đáp án trùng phường mặc định (cách baseline chọn): {default_hits}/{kept}")


if __name__ == "__main__":
    main()
