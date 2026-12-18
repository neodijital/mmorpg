#!/usr/bin/env python3
"""Yer tutucu yay modeli (Okçu yolu, 18.12.2026): gerçek yay modelleri gelene kadar elde görünen basit yay.

Kullanım:
    python3 tools/meshy/yay_yer_tutucu.py client-godot/Silahlar/yay_yer_tutucu.glb

Biçim silah_hazirla.py ile aynı: uzun eksen +Y, bir uç y=0, öbür uç y=1 (boy 1 birim), tutulan yer ortada (y=0,5).
Kollar X ekseninde geriye kıvrılır, kiriş iki ucu birleştirir. Üç malzeme: ahşap kollar, deri sap, kiriş.
Renkler 4×1 piksellik gömülü dokuda (oyundaki silah gölgelendiricisi rengi dokudan okur), ~300 üçgen.
Düz Python (zlib ile PNG); glTF 2.0 ikili (.glb) yazar.
"""
import json
import math
import struct
import sys
import zlib

SEG = 24          # kol boyunca dilim sayısı
BEND = 0.16       # uçların sapa göre geriye kıvrılması (birim)


def limb_center(y):
    u = (y - 0.5) / 0.5
    return -BEND * u * u


def box_between(a, b, w, t):
    """a'dan b'ye uzanan, kesiti w (Z) × t (X yönünde, a-b'ye dik) olan kutunun üçgenleri."""
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    ln = math.hypot(dx, dy) or 1
    nx, ny = -dy / ln * t / 2, dx / ln * t / 2  # XY düzleminde dik
    c = [(ax + nx, ay + ny), (ax - nx, ay - ny), (bx - nx, by - ny), (bx + nx, by + ny)]
    v = []
    for (x, y) in c:
        v.append((x, y, -w / 2))
    for (x, y) in c:
        v.append((x, y, w / 2))
    q = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    tris = []
    for i0, i1, i2, i3 in q:
        tris.append((v[i0], v[i1], v[i2]))
        tris.append((v[i0], v[i2], v[i3]))
    return tris


def limbs():
    tris = []
    for i in range(SEG):
        y0, y1 = i / SEG, (i + 1) / SEG
        # Uçlara doğru incelir.
        th = 0.012 + 0.016 * (1 - abs((y0 + y1) / 2 - 0.5) * 2)
        tris += box_between((limb_center(y0), y0), (limb_center(y1), y1), 0.032, th)
    return tris


def grip():
    return box_between((0.0, 0.43), (0.0, 0.57), 0.045, 0.05)


def string():
    x = limb_center(0.0)
    return box_between((x, 0.005), (x, 0.995), 0.006, 0.006)


def flat(tris):
    pos, nor = [], []
    for a, b, c in tris:
        ux, uy, uz = (b[i] - a[i] for i in range(3))
        vx, vy, vz = (c[i] - a[i] for i in range(3))
        n = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx)
        ln = math.sqrt(sum(k * k for k in n)) or 1
        n = tuple(k / ln for k in n)
        for p in (a, b, c):
            pos.append(p)
            nor.append(n)
    return pos, nor


def png(pixels):
    """Tek satırlık RGB PNG."""
    raw = b"\0" + bytes(c for px in pixels for c in px)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", len(pixels), 1, 8, 2, 0, 0, 0)) +
            chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "yay_yer_tutucu.glb"
    parts = [("Kol", limbs(), (122, 78, 38), 0.7),
             ("Sap", grip(), (58, 34, 20), 0.9),
             ("Kiris", string(), (232, 226, 206), 0.6)]
    buf = bytearray()
    img = png([p[2] for p in parts] + [(0, 0, 0)])
    buf += img
    buf += b"\0" * (-len(buf) % 4)
    views, accs, prims, mats = [{"buffer": 0, "byteOffset": 0, "byteLength": len(img)}], [], [], []
    for mi, (name, tris, color, rough) in enumerate(parts):
        pos, nor = flat(tris)
        off = len(buf)
        for _ in pos:
            buf += struct.pack("<2f", (mi + 0.5) / 4, 0.5)
        views.append({"buffer": 0, "byteOffset": off, "byteLength": len(buf) - off, "target": 34962})
        accs.append({"bufferView": len(views) - 1, "componentType": 5126, "count": len(pos), "type": "VEC2"})
        uv = len(accs) - 1
        for data, typ in ((pos, "POSITION"), (nor, "NORMAL")):
            off = len(buf)
            for p in data:
                buf += struct.pack("<3f", *p)
            views.append({"buffer": 0, "byteOffset": off, "byteLength": len(buf) - off, "target": 34962})
            acc = {"bufferView": len(views) - 1, "componentType": 5126, "count": len(data), "type": "VEC3"}
            if typ == "POSITION":
                acc["min"] = [min(p[i] for p in data) for i in range(3)]
                acc["max"] = [max(p[i] for p in data) for i in range(3)]
            accs.append(acc)
        prims.append({"attributes": {"POSITION": len(accs) - 2, "NORMAL": len(accs) - 1, "TEXCOORD_0": uv},
                      "material": mi})
        mats.append({"name": name, "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicFactor": 0.0,
                                                             "roughnessFactor": rough}})
    gltf = {"asset": {"version": "2.0", "generator": "tools/meshy/yay_yer_tutucu.py"},
            "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"name": "Yay", "mesh": 0}],
            "meshes": [{"name": "Yay", "primitives": prims}], "materials": mats,
            "images": [{"bufferView": 0, "mimeType": "image/png"}],
            "samplers": [{"magFilter": 9728, "minFilter": 9728}], "textures": [{"sampler": 0, "source": 0}],
            "buffers": [{"byteLength": len(buf)}], "bufferViews": views, "accessors": accs}
    js = json.dumps(gltf, separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    buf += b"\0" * (-len(buf) % 4)
    total = 12 + 8 + len(js) + 8 + len(buf)
    with open(out, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(js), b"JSON") + js)
        f.write(struct.pack("<I4s", len(buf), b"BIN\0") + bytes(buf))
    print(out, sum(len(p[1]) for p in parts), "üçgen")


if __name__ == "__main__":
    main()
