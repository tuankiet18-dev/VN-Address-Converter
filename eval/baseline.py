"""Chạy baseline `vietnamadminunits` trên cùng dataset với `VnAddr.Cli eval`.

Usage: python eval/baseline.py <dataset.csv> [report.md]
"""
import csv
import sys
import time
from collections import Counter

from vietnamadminunits import convert_address

sys.stdout.reconfigure(encoding="utf-8")


def main():
    rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8")))
    ok, total, lat = Counter(), Counter(), []
    for r in rows:
        t = time.perf_counter()
        try:
            got = convert_address(r["address"]).ward_code
            hit = got is not None and int(got) == int(r["expected_new_ward_code"])
        except Exception:  # noqa: BLE001
            hit = False
        lat.append((time.perf_counter() - t) * 1000)
        total[r["variant"]] += 1
        ok[r["variant"]] += hit

    lat.sort()
    p = lambda q: lat[min(len(lat) - 1, int(len(lat) * q))]
    out = [f"Baseline vietnamadminunits · dataset `{sys.argv[1].split('/')[-1]}` · {len(rows)} địa chỉ", "",
           "| Biến thể | Đúng | Tỷ lệ |", "|---|---|---|"]
    for k in total:
        out.append(f"| {k} | {ok[k]}/{total[k]} | {ok[k] / total[k]:.1%} |")
    s, n = sum(ok.values()), sum(total.values())
    out += [f"| **Tổng** | {s}/{n} | {s / n:.1%} |", "", f"Độ trễ: p50 {p(0.5):.3f} ms · p95 {p(0.95):.3f} ms"]
    text = "\n".join(out)
    if len(sys.argv) > 2:
        open(sys.argv[2], "w", encoding="utf-8").write(text + "\n")
    print(text)


if __name__ == "__main__":
    main()
