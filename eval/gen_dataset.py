"""Sinh bộ test địa chỉ cũ có nhiễu, dùng chung cho hệ thống và baseline.

Usage:
    python eval/gen_dataset.py <convert_legacy_2025_...csv> <out.csv> --n 300 --seed 42 [--exclude other.csv]

Chỉ lấy phường cũ KHÔNG bị chia (đáp án duy nhất). Cột: id,variant,address,expected_new_ward_code
Dùng --exclude để tập test không trùng phường với tập dev (tránh tinh chỉnh quá khớp).
"""
import argparse
import csv
import random
import sys
import unicodedata
from collections import defaultdict

sys.stdout.reconfigure(encoding="utf-8")

STREETS = ["12 Lê Lợi", "45 Trần Hưng Đạo", "Số 7 Nguyễn Huệ", "88 Quang Trung", "3 Hai Bà Trưng",
           "Tổ 5", "Thôn Đông", "Kiệt 12/4 Lý Thường Kiệt", "Ấp 3", "102/7 Phan Đình Phùng"]
PROVINCE_ALIAS = {"Hồ Chí Minh": "HCM", "Hà Nội": "HN"}
WARD_ABBR = {"Phường": "P.", "Xã": "X.", "Thị trấn": "TT."}
DIST_ABBR = {"Quận": "Q.", "Huyện": "H.", "Thị xã": "TX.", "Thành phố": "TP."}


def strip_accents(s):
    s = s.replace("đ", "d").replace("Đ", "D")
    return "".join(c for c in unicodedata.normalize("NFD", s) if unicodedata.category(c) != "Mn")


def short(full, typ):
    return full[len(typ) + 1:] if typ and full.startswith(typ + " ") else full


def abbr(r):
    ws, ds = short(r["ward"], r["wardType"]), short(r["district"], r["districtType"])
    w = f"P{ws}" if ws.isdigit() else f"{WARD_ABBR.get(r['wardType'], '')}{ws}"
    d = f"Q{ds}" if ds.isdigit() else f"{DIST_ABBR.get(r['districtType'], '')}{ds}"
    return w, d, PROVINCE_ALIAS.get(r["provinceShort"], r["provinceShort"])


def typo(s, rnd):
    idx = [i for i, c in enumerate(s) if c.isalpha()]
    # chỉ đảo trong phần tên (bỏ qua loại đơn vị ở đầu)
    idx = [i for i in idx if i > s.find(" ")]
    if len(idx) < 4:
        return s
    i = rnd.choice(idx[:-1])
    if not s[i + 1].isalpha():
        return s
    return s[:i] + s[i + 1] + s[i] + s[i + 2:]


def variants(r, street, rnd):
    full = (r["ward"], r["district"], r["province"])
    w, d, p = abbr(r)
    yield "clean", f"{street}, {full[0]}, {full[1]}, {full[2]}"
    yield "no_accent", strip_accents(f"{street}, {full[0]}, {full[1]}, {full[2]}").lower()
    yield "abbrev", f"{street}, {w}, {d}, {p}"
    yield "no_comma", f"{street} {full[0]} {full[1]} {full[2]}"
    yield "no_district", f"{street}, {full[0]}, {full[2]}"
    yield "typo", f"{street}, {typo(r['ward'], rnd)}, {full[1]}, {full[2]}"
    yield "worst", strip_accents(f"{street} {w} {d} {p}").lower().replace(".", "")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("convert_csv")
    ap.add_argument("out")
    ap.add_argument("--n", type=int, default=300)
    ap.add_argument("--seed", type=int, default=42)
    ap.add_argument("--exclude")
    a = ap.parse_args()
    rnd = random.Random(a.seed)

    by_old = defaultdict(list)
    for r in csv.DictReader(open(a.convert_csv, encoding="utf-8")):
        if r["wardCode"]:
            by_old[r["wardCode"]].append(r)
    single = sorted((v[0] for v in by_old.values() if len(v) == 1), key=lambda r: float(r["wardCode"]))

    excluded = set()
    if a.exclude:
        excluded = {row["old_ward_code"] for row in csv.DictReader(open(a.exclude, encoding="utf-8"))}
    pool = [r for r in single if str(int(float(r["wardCode"]))) not in excluded]
    sample = rnd.sample(pool, a.n)

    with open(a.out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["id", "variant", "address", "old_ward_code", "expected_new_ward_code"])
        i = 0
        for r in sample:
            street = rnd.choice(STREETS)
            for kind, addr in variants(r, street, rnd):
                i += 1
                w.writerow([i, kind, addr, int(float(r["wardCode"])), int(r["newWardCode"])])
    print(f"{a.out}: {i} địa chỉ từ {a.n} phường (seed {a.seed}, loại trừ {len(excluded)})")


if __name__ == "__main__":
    main()
