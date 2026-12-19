# Hazır kalenin (Harita/<ad>_kale.glb) ağaç ve çalılarına arka yüz ekler: Meshy'nin ağaçları ince, yer yer delik kabuk
# (kale_meydan.py meydanı açarken bazılarını da yarıdan kesti). Malzeme tek yüz çizildiği için (Kale/meshy_detay.gdshader,
# cull_back) kabuğun arkası görünmez, ağaç "içi boş" ve arkası görünür olur. Bu araç yeşil (yaprak) ve yerden yüksek
# üçgenlerin ters yüzlü bir kopyasını aynı parçaya ekler: delikten bakınca ağacın iç yüzü (yaprak) görünür.
# Bütün kaleyi iki yüzlü çizmekten (cull_disabled) ucuz: yalnız ağaç üçgenleri iki kat (yaklaşık %5), gölgelendirici aynı.
#
#   python3 kale_yaprak.py <eski vadi_kale.glb> <yeni vadi_kale.glb>
#
# Seçim: üçgenin köşelerinde ve ortasında dokunun ortalama rengi yaprak (GB, GR) ve üçgenin en alçak köşesi YUKSEK m'den
# yüksekte. Yalnız Kale_*
# parçaları (anıt, yapılar ve meydan kapalı modeller, dokunulmaz). İki kez çalıştırılırsa ikinci kez eklemez (glb'ye işaret
# yazılır: extras.kale_yaprak). kale_kur.py ya da kale_meydan.py yeniden çalıştırılırsa bu da en sona yeniden çalıştırılır.
import sys, json, struct, io
import numpy as np
from PIL import Image

YUKSEK = 0.8      # m: bundan alçak yeşil üçgen çimen zemindir, ters yüze gerek yok
# Yaprak rengi (sRGB): Meshy ağaçları zeytin yeşili (G ≈ R, G mavinin belirgin üstünde); taş beyaz-gri, G ≈ B.
# Kale/meshy_detay.gdshader aynı ölçüyü kullanır (yaprak ayrıntısı).
GB, GR = 0.06, -0.025

src, dst = sys.argv[1], sys.argv[2]
d = open(src, 'rb').read()
jl = struct.unpack('<I', d[12:16])[0]
j = json.loads(d[20:20 + jl])
B = d[20 + jl + 8:]
if j.get('extras', {}).get('kale_yaprak'):
    sys.exit('zaten işlenmiş: ' + src)

CT = {5126: 'f4', 5125: 'u4', 5123: 'u2', 5121: 'u1'}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}

def view(i):
    v = j['bufferViews'][i]; o = v.get('byteOffset', 0)
    return B[o:o + v['byteLength']]

def acc(i):
    a = j['accessors'][i]
    assert 'byteStride' not in j['bufferViews'][a['bufferView']] and a.get('byteOffset', 0) == 0
    arr = np.frombuffer(view(a['bufferView']), dtype=CT[a['componentType']], count=a['count'] * NC[a['type']])
    return arr.reshape(-1, NC[a['type']]) if NC[a['type']] > 1 else arr

new = {}       # bufferView → yeni bayt
tex = {}
toplam = eklenen = 0
for n in j['nodes']:
    if 'mesh' not in n or not n.get('name', '').startswith('Kale_'):
        continue
    for p in j['meshes'][n['mesh']]['primitives']:
        m = j['materials'][p['material']]
        ti = j['textures'][m['pbrMetallicRoughness']['baseColorTexture']['index']]['source']
        if ti not in tex:
            tex[ti] = np.asarray(Image.open(io.BytesIO(view(j['images'][ti]['bufferView']))).convert('RGB'), np.float32) / 255
        im = tex[ti]; H, W, _ = im.shape
        at = p['attributes']
        P, N, UV = acc(at['POSITION']), acc(at['NORMAL']), acc(at['TEXCOORD_0'])
        I = acc(p['indices']).reshape(-1, 3).astype(np.int64)
        s = np.array(n.get('scale', [1, 1, 1])); t = np.array(n.get('translation', [0, 0, 0]))
        def renk(uv):
            x = np.clip((uv[..., 0] % 1) * W, 0, W - 1).astype(int); y = np.clip((uv[..., 1] % 1) * H, 0, H - 1).astype(int)
            return im[y, x]
        c = (renk(UV[I]).sum(1) + renk(UV[I].mean(1))) / 4
        yaprak = (c[:, 1] - c[:, 2] > GB) & (c[:, 1] - c[:, 0] > GR)
        hy = (P[I][:, :, 1] * s[1] + t[1]).min(1)
        sec = yaprak & (hy > YUKSEK)
        k = int(sec.sum()); toplam += len(I); eklenen += k
        print(f"{n['name']:12s} üçgen {len(I):6d}  ters yüz {k:5d}")
        if k == 0:
            continue
        T = I[sec]
        u, inv = np.unique(T.ravel(), return_inverse=True)
        base = len(P)
        P2 = np.concatenate([P, P[u]]); N2 = np.concatenate([N, -N[u]]); UV2 = np.concatenate([UV, UV[u]])
        T2 = (inv.reshape(-1, 3) + base)[:, [0, 2, 1]]     # ters sıra: ön yüz öbür yana bakar
        I2 = np.concatenate([I, T2]).astype(np.uint32)
        for name, arr in (('POSITION', P2), ('NORMAL', N2), ('TEXCOORD_0', UV2)):
            a = j['accessors'][at[name]]; a['count'] = len(arr)
            new[a['bufferView']] = arr.astype(np.float32).tobytes()
        for other in set(at) - {'POSITION', 'NORMAL', 'TEXCOORD_0'}:
            sys.exit('beklenmeyen öznitelik: ' + other)
        a = j['accessors'][p['indices']]; a['count'] = len(I2) * 3; a['componentType'] = 5125
        new[a['bufferView']] = I2.tobytes()

# İkili bölümü baştan diz (her bufferView 4 bayta hizalı).
out = bytearray()
for i, v in enumerate(j['bufferViews']):
    b = new.get(i, view(i))
    while len(out) % 4: out += b'\0'
    v['byteOffset'] = len(out); v['byteLength'] = len(b)
    out += b
while len(out) % 4: out += b'\0'
j['buffers'][0]['byteLength'] = len(out)
j.setdefault('extras', {})['kale_yaprak'] = {'yuksek': YUKSEK, 'gb': GB, 'gr': GR, 'eklenen': eklenen}
js = json.dumps(j, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
glb = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(out))
glb += struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(out), 0x004E4942) + bytes(out)
open(dst, 'wb').write(glb)
print(f'toplam {toplam} üçgen, {eklenen} ters yüz eklendi (%{100 * eklenen / max(toplam, 1):.1f}) → {dst}')
