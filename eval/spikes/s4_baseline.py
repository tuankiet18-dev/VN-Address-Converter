"""Spike S4: đo baseline `vietnamadminunits` trên địa chỉ cũ có nhiễu.

Usage:
    python s4_baseline.py <convert_legacy_2025_with_location_and_default_ward.csv> [n_wards] [seed]

Chỉ lấy phường cũ KHÔNG bị chia (đáp án duy nhất). Mỗi phường sinh nhiều biến thể nhiễu,
so sánh ward_code trả về với newWardCode trong bảng ánh xạ.
"""
import csv
import random
import sys
import unicodedata
from collections import Counter, defaultdict

from vietnamadminunits import convert_address

sys.stdout.reconfigure(encoding="utf-8")

STREETS = ["12 Lê Lợi", "45 Trần Hưng Đạo", "Số 7 Nguyễn Huệ", "88 Quang Trung", "3 Hai Bà Trưng"]
PROVINCE_ALIAS = {"Hồ Chí Minh": "HCM", "Hà Nội": "HN", "Đà Nẵng": "DN"}
WARD_ABBR = {"Phường": "P.", "Xã": "X.", "Thị trấn": "TT."}
DIST_ABBR = {"Quận": "Q.", "Huyện": "H.", "Thị xã": "TX.", "Thành phố": "TP."}


def strip_accents(s: str) -> str:
    s = s.replace("đ", "d").replace("Đ", "D")
    return "".join(c for c in unicodedata.normalize("NFD", s) if unicodedata.category(c) != "Mn")


def abbr(r):
    ws, ds = r["wardShort"], r["districtShort"]
    w = f"{WARD_ABBR.get(r['wardType'], '')}{ws}" if not ws.isdigit() else f"P{ws}"
    d = f"{DIST_ABBR.get(r['districtType'], '')}{ds}" if not ds.isdigit() else f"Q{ds}"
    p = PROVINCE_ALIAS.get(r["provinceShort"], r["provinceShort"])
    return w, d, p


def typo(s: str, rnd: random.Random) -> str:
    letters = [i for i, c in enumerate(s) if c.isalpha()]
    if len(letters) < 4:
        return s
    i = rnd.choice(letters[1:-1])
    return s[:i] + s[i + 1] + s[i] + s[i + 2:]  # đảo 2 ký tự liền kề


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
    path = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 200
    rnd = random.Random(int(sys.argv[3]) if len(sys.argv) > 3 else 42)

    rows = list(csv.DictReader(open(path, encoding="utf-8")))
    by_old = defaultdict(list)
    for r in rows:
        by_old[(r["provinceCode"], r["wardCode"])].append(r)
    single = [v[0] for v in by_old.values() if len(v) == 1]
    split = [v for v in by_old.values() if len(v) > 1]
    sample = rnd.sample(single, n)

    ok, total, fails = Counter(), Counter(), defaultdict(list)
    for r in sample:
        street = rnd.choice(STREETS)
        for kind, addr in variants(r, street, rnd):
            total[kind] += 1
            try:
                got = convert_address(addr)
                hit = got.ward_code is not None and int(got.ward_code) == int(r["newWardCode"])
                gotname = f"{got.ward}, {got.province}"
            except Exception as e:  # noqa: BLE001
                hit, gotname = False, f"EXC {type(e).__name__}: {e}"[:80]
            ok[kind] += hit
            if not hit:
                fails[kind].append((addr, f"{r['newWard']}, {r['newProvince']}", gotname))

    print(f"Sample: {n} phường cũ không bị chia (seed cố định). Phường bị chia bỏ qua: {len(split)}\n")
    print(f"| Biến thể | Đúng | Tỷ lệ |\n|---|---|---|")
    for k in total:
        print(f"| {k} | {ok[k]}/{total[k]} | {ok[k] / total[k]:.1%} |")
    allok, alltot = sum(ok.values()), sum(total.values())
    print(f"| **Tổng** | {allok}/{alltot} | {allok / alltot:.1%} |\n")
    for k, fs in fails.items():
        print(f"### {k}: ví dụ sai")
        for addr, exp, got in fs[:4]:
            print(f"- `{addr}` → mong đợi `{exp}`, nhận `{got}`")


if __name__ == "__main__":
    main()
