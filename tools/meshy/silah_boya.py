"""Hazır bir silah modelinin (client-godot/Silahlar/<kaynak>.glb) renk dokusunu başka renge çevirip yeni model yazar.

Kullanım: python tools/meshy/silah_boya.py <kaynak_model> <yeni_model> [--ton=165] [--doygunluk=0.6] [--koyu=0.8]
  Metal ve taş koyulaşır, ahşap ve altın koyu metale döner; soğuk renkli yerler (mavi/mor taş, rün, kristal) --ton
  rengini alır. Şekil, kabartma ve pürüzlülük haritaları aynen kalır.
Unutulmuş Mahzen silahları böyle yapıldı (25.12.2026, --ton=165): kilic_mor, hancer_mor, asa_demir, yay_runlu ve
topuz_altin → <tür>_mahzen.
"""
import io
import json
import os
import struct
import sys

import numpy as np
from PIL import Image

SILAHLAR = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'client-godot', 'Silahlar')


def boya(im, ton, doygunluk, koyu):
    a = np.asarray(im.convert('HSV'), dtype=np.float32) / 255
    h, s, v = a[..., 0] * 360, a[..., 1], a[..., 2]
    renkli = np.clip((s - 0.18) / 0.25, 0, 1)  # 0: metal/taş, 1: renkli yer
    soguk = np.clip((h - 75) / 40, 0, 1) * np.clip((345 - h) / 20, 0, 1)  # 1: taş, rün, kristal; 0: ahşap, deri, altın
    isik = renkli * soguk
    a[..., 0] = ton / 360
    a[..., 1] = s * 0.3 * (1 - isik) + np.maximum(s, doygunluk) * isik
    a[..., 2] = np.clip(v * (koyu + (1 - koyu) * isik), 0, 1)
    return Image.fromarray((a * 255).round().astype(np.uint8), 'HSV').convert('RGB')


def main():
    pos = [a for a in sys.argv[1:] if not a.startswith('--')]
    opt = dict(a[2:].split('=', 1) for a in sys.argv[1:] if a.startswith('--'))
    kaynak, yeni = pos
    b = open(os.path.join(SILAHLAR, kaynak + '.glb'), 'rb').read()
    n = struct.unpack('<I', b[12:16])[0]
    j, bin_ = json.loads(b[20:20 + n]), b[28 + n:]
    renk = j['materials'][0]['pbrMetallicRoughness']['baseColorTexture']['index']
    img = j['textures'][renk]['source']
    parcalar = []
    for i, bv in enumerate(j['bufferViews']):
        d = bin_[bv.get('byteOffset', 0):bv.get('byteOffset', 0) + bv['byteLength']]
        if i == j['images'][img]['bufferView']:
            o = io.BytesIO()
            boya(Image.open(io.BytesIO(d)), float(opt.get('ton', 165)), float(opt.get('doygunluk', 0.6)),
                 float(opt.get('koyu', 0.8))).save(o, 'JPEG', quality=90)
            d = o.getvalue()
        parcalar.append(d)
    for k, im in enumerate(j['images']):  # Godot dokuları bu adla çıkarır
        im['name'] = ['0', '0_normal', '0_orm'][k]
    veri = b''
    for bv, d in zip(j['bufferViews'], parcalar):
        bv['byteOffset'], bv['byteLength'] = len(veri), len(d)
        veri += d + b'\0' * (-len(d) % 4)
    j['buffers'][0]['byteLength'] = len(veri)
    js = json.dumps(j, separators=(',', ':')).encode()
    js += b' ' * (-len(js) % 4)
    with open(os.path.join(SILAHLAR, yeni + '.glb'), 'wb') as f:
        f.write(struct.pack('<4sII', b'glTF', 2, 28 + len(js) + len(veri)))
        f.write(struct.pack('<I4s', len(js), b'JSON') + js + struct.pack('<I4s', len(veri), b'BIN\0') + veri)


if __name__ == '__main__':
    main()
