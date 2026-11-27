"""Spike S2: ranh giới phường (GeoJSON v5.2.0) sau giản lược nặng bao nhiêu, mất bao nhiêu độ chính xác.

Usage: python s2_gis.py <thư mục json/geojson> <thư mục output>
Xuất `wards_<tol>.wkb.bin` (định dạng: [int32 code][int32 len][WKB]...) cho bài đo .NET.
"""
import glob
import json
import os
import random
import struct
import sys
import time

from shapely import STRtree, to_wkb
from shapely.geometry import Point, shape

sys.stdout.reconfigure(encoding="utf-8")

TOLERANCES = [0.0001, 0.0003, 0.001]  # độ; 0.0001° ≈ 11 m


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    files = glob.glob(os.path.join(src, "*", "wards", "*.geojson"))
    t = time.perf_counter()
    codes, geoms = [], []
    for f in files:
        d = json.load(open(f, encoding="utf-8"))
        feats = d["features"] if d.get("type") == "FeatureCollection" else [d]
        g = shape(feats[0]["geometry"])
        if not g.is_valid:
            g = g.buffer(0)
        codes.append(int(os.path.basename(f).split("_")[0]))
        geoms.append(g)
    raw_bytes = sum(os.path.getsize(f) for f in files)
    nverts = lambda gs: sum(len(to_wkb(g)) for g in gs)
    print(f"Phường: {len(geoms)} · GeoJSON gốc: {raw_bytes / 1e6:.0f} MB · WKB gốc: {nverts(geoms) / 1e6:.1f} MB · đọc {time.perf_counter() - t:.0f}s\n")

    # Điểm thử: ngẫu nhiên trong phường, ưu tiên gần biên (khó nhất)
    rnd = random.Random(1)
    pts = []
    for g in rnd.sample(geoms, 1500):
        minx, miny, maxx, maxy = g.bounds
        for _ in range(8):
            p = Point(rnd.uniform(minx, maxx), rnd.uniform(miny, maxy))
            pts.append(p)
    tree0 = STRtree(geoms)

    def lookup(tree, gs, p):
        for i in tree.query(p, predicate="intersects"):
            return codes[i]
        return None

    truth = [lookup(tree0, geoms, p) for p in pts]
    print("| Tolerance | ≈ mét | WKB | Đúng (điểm trong VN) | Rơi vào khe/không thấy |\n|---|---|---|---|---|")
    for tol in TOLERANCES:
        simp = [g.simplify(tol, preserve_topology=True) for g in geoms]
        tree = STRtree(simp)
        ok = miss = n = 0
        for p, tr in zip(pts, truth):
            if tr is None:
                continue
            n += 1
            got = lookup(tree, simp, p)
            ok += got == tr
            miss += got is None
        path = os.path.join(out, f"wards_{tol}.wkb.bin")
        with open(path, "wb") as fh:
            for c, g in zip(codes, simp):
                b = to_wkb(g)
                fh.write(struct.pack("<ii", c, len(b)))
                fh.write(b)
        print(f"| {tol} | {tol * 111000:.0f} | {os.path.getsize(path) / 1e6:.1f} MB | {ok}/{n} ({ok / n:.2%}) | {miss} |")


if __name__ == "__main__":
    main()
