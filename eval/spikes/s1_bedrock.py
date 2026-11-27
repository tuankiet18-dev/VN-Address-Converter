"""Spike S1b: Bedrock Nova (APAC inference profile) tách cấp địa chỉ VN qua tool use.

Usage: python s1_bedrock.py [region]
Đo: model có gọi được không, độ trễ, output có đúng schema và đúng tên phường cũ không.
"""
import json
import sys
import time

import boto3

sys.stdout.reconfigure(encoding="utf-8")

MODELS = ["apac.amazon.nova-micro-v1:0", "apac.amazon.nova-lite-v1:0", "global.amazon.nova-2-lite-v1:0"]

# (input, ward cũ mong đợi, district cũ mong đợi, province cũ mong đợi): lấy từ các ca baseline trả sai ở S4
CASES = [
    ("88 Quang Trung, Xã Tùgn Bá, Huyện Vị Xuyên, Tỉnh Hà Giang", "Xã Tùng Bá", "Huyện Vị Xuyên", "Tỉnh Hà Giang"),
    ("Số 7 Nguyễn Huệ, Xã Việt Tuhận, Huyện Vũ Thư, Tỉnh Thái Bình", "Xã Việt Thuận", "Huyện Vũ Thư", "Tỉnh Thái Bình"),
    ("12 le loi xkhanh van hyen khanh ninh binh", "Xã Khánh Vân", "Huyện Yên Khánh", "Tỉnh Ninh Bình"),
    ("45 tran hung dao xloc thuan hloc ninh binh phuoc", "Xã Lộc Thuận", "Huyện Lộc Ninh", "Tỉnh Bình Phước"),
    ("123 nguyen trai p2 q5 hcm", "Phường 2", "Quận 5", "Thành phố Hồ Chí Minh"),
    ("kiot 5 cho dong ba, p phu hoa, tp hue", "Phường Phú Hòa", "Thành phố Huế", "Tỉnh Thừa Thiên Huế"),
]

TOOL = {
    "toolSpec": {
        "name": "emit_address",
        "description": "Trả về các thành phần địa chỉ hành chính Việt Nam (theo hệ thống CŨ 63 tỉnh, có cấp huyện), viết đầy đủ có dấu và có tiền tố loại đơn vị.",
        "inputSchema": {"json": {
            "type": "object",
            "properties": {
                "street": {"type": "string", "description": "Số nhà, tên đường, giữ nguyên"},
                "ward": {"type": "string", "description": "VD: 'Phường 2', 'Xã Tùng Bá'"},
                "district": {"type": "string", "description": "VD: 'Quận 5', 'Huyện Vị Xuyên'"},
                "province": {"type": "string", "description": "VD: 'Tỉnh Hà Giang', 'Thành phố Hồ Chí Minh'"},
            },
            "required": ["ward", "district", "province"],
        }},
    }
}
SYSTEM = [{"text": "Bạn chuẩn hóa địa chỉ Việt Nam. Sửa lỗi gõ, thêm dấu, mở rộng viết tắt. Không đoán nếu không chắc: để chuỗi rỗng."}]


def norm(s):
    return (s or "").lower().replace("hoà", "hòa").replace("thuỷ", "thủy").strip()


def main():
    region = sys.argv[1] if len(sys.argv) > 1 else "ap-southeast-1"
    br = boto3.client("bedrock-runtime", region_name=region)
    print(f"Region: {region}\n\n| Model | Đúng cả 3 cấp | p50 ms | Token vào/ra TB | Lỗi |\n|---|---|---|---|---|")
    details = []
    for m in MODELS:
        ok, lats, tin, tout, errs = 0, [], 0, 0, 0
        for text, w, d, p in CASES:
            try:
                t = time.perf_counter()
                r = br.converse(
                    modelId=m, system=SYSTEM,
                    messages=[{"role": "user", "content": [{"text": text}]}],
                    toolConfig={"tools": [TOOL], "toolChoice": {"tool": {"name": "emit_address"}}},
                    inferenceConfig={"maxTokens": 300, "temperature": 0},
                )
                lats.append((time.perf_counter() - t) * 1000)
                tin += r["usage"]["inputTokens"]; tout += r["usage"]["outputTokens"]
                out = next(c["toolUse"]["input"] for c in r["output"]["message"]["content"] if "toolUse" in c)
                hit = norm(out.get("ward")) == norm(w) and norm(out.get("district")) == norm(d) and norm(out.get("province")) == norm(p)
                ok += hit
                details.append((m, text, json.dumps(out, ensure_ascii=False), hit))
            except Exception as e:  # noqa: BLE001
                errs += 1
                details.append((m, text, f"ERR {type(e).__name__}: {str(e)[:120]}", False))
        lats.sort()
        n = len(CASES)
        p50 = f"{lats[len(lats) // 2]:.0f}" if lats else "-"
        print(f"| {m} | {ok}/{n} | {p50} | {tin // max(1, n - errs)}/{tout // max(1, n - errs)} | {errs} |")
    print("\n### Chi tiết")
    for m, text, out, hit in details:
        print(f"- {'✅' if hit else '❌'} `{m.split('.')[-1]}` `{text}` → {out}")


if __name__ == "__main__":
    main()
