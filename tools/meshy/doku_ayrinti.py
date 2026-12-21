# Oyundaki bir karakter/zırh .glb'sine kaynak modelin (Tripo FBX zip'i) ayrıntılı dokularını ekler: renk (isteğe bağlı
# daha büyük), normal (kabartma) ve metal/pürüzlülük (glTF düzeni: G pürüzlülük, B metal). Üçgenlere, UV'ye, iskelete ve
# animasyonlara dokunmaz: oyun modeli aynı kaynaktan UV'si korunarak küçültüldüğü için haritalar aynen oturur.
# Oyunda Stil.Cevir normal dokusu olan malzemeyi Stil/toon_ayrinti.gdshader ile çizer.
#
# python doku_ayrinti.py <model.glb> <doku_klasoru> [--renk=2048] [--harita=1024] [--orm=1024] [--normal=1.0]
#   doku_klasoru: *basecolor*, *normal*, *metallic*, *roughness* görselleri (Tripo .fbm klasörü)
#   --renk=0: glb'deki renk dokusu olduğu gibi kalır (elle boyanmış/düzeltilmiş dokular)
#   --ad=<ad>: renk dokusunun adı (Tripo'dan Türkçe harfli gelir; oyunda ASCII olmalı)
#   --malzeme=<ad>: gövde malzemesinin adı (yoksa en çok üçgenli yüzeyin malzemesi)
#   --guncelle: haritaları zaten olan modelde yalnız kabartmayı yeniler (zirh_yont.py çıktısı: *normal*, *ao*, *oyuk*);
#     renk ve metal kalır, AO (temas gölgesi) ORM'nin R kanalına girer, oyuklar biraz pürüzlü, çıkıntılar biraz parlak olur.
#     Doku boyutları ve ekran kartı belleği değişmez.
import glob, io, json, os, struct, sys
from PIL import Image, ImageChops

args = [a for a in sys.argv[1:] if not a.startswith('--')]
opt = dict((a[2:] + '=').split('=')[:2] for a in sys.argv[1:] if a.startswith('--'))
GLB, DIR = args[:2]
RENK, HARITA = int(opt.get('renk', 2048)), int(opt.get('harita', 1024))
ORM = int(opt.get('orm', HARITA))
NORMAL = float(opt.get('normal', 1.0))

def bul(ad):
    f = [p for p in glob.glob(os.path.join(glob.escape(DIR), '*')) if ad in os.path.basename(p).lower()]
    if not f: sys.exit(f'{ad} dokusu yok: {DIR}')
    return Image.open(sorted(f)[0])

def jpg(im, q):
    b = io.BytesIO(); im.save(b, 'JPEG', quality=q, subsampling=0); return b.getvalue()

d = open(GLB, 'rb').read()
assert d[:4] == b'glTF'
n = struct.unpack('<I', d[12:16])[0]
J = json.loads(d[20:20 + n])
BIN = bytearray(d[28 + n:28 + n + struct.unpack('<I', d[20 + n:24 + n])[0]])

prims = [p for m in J['meshes'] for p in m['primitives'] if 'material' in p]
MAL = opt.get('malzeme')
mat = next((m for m in J['materials'] if m.get('name') == MAL), None) if MAL else J['materials'][
    max(prims, key=lambda p: J['accessors'][p['indices']]['count'])['material']]
pbr = mat['pbrMetallicRoughness']
GUNCELLE = 'guncelle' in opt
if 'normalTexture' in mat and not GUNCELLE: sys.exit('Bu malzemede normal dokusu zaten var')
base = J['images'][J['textures'][pbr['baseColorTexture']['index']]['source']]
ad = base['name'] = opt.get('ad') or base.get('name') or 'renk'   # ASCII olmalı: Godot görseli <glb>_<ad>.jpg diye çıkarır

def gorsel_ekle(isim, veri):
    while len(BIN) % 4: BIN.append(0)
    J['bufferViews'].append({'buffer': 0, 'byteOffset': len(BIN), 'byteLength': len(veri)})
    BIN.extend(veri)
    J['images'].append({'name': isim, 'mimeType': 'image/jpeg', 'bufferView': len(J['bufferViews']) - 1})
    t = {'source': len(J['images']) - 1}
    if J.get('samplers'): t['sampler'] = 0
    J['textures'].append(t)
    return len(J['textures']) - 1

if RENK and not GUNCELLE:
    veri = jpg(bul('basecolor').convert('RGB').resize((RENK, RENK), Image.LANCZOS), 90)
    bv = J['bufferViews'][base['bufferView']]
    while len(BIN) % 4: BIN.append(0)
    bv['byteOffset'], bv['byteLength'] = len(BIN), len(veri)   # eski görselin yeri aşağıdaki toplamada atılır
    BIN.extend(veri)
    base['mimeType'] = 'image/jpeg'
kucult = lambda im: im.convert('L').resize((ORM, ORM), Image.LANCZOS)
if GUNCELLE:
    def degistir(tex, veri):   # var olan görselin verisini değiştirir
        while len(BIN) % 4: BIN.append(0)
        bv = J['bufferViews'][J['images'][J['textures'][tex['index']]['source']]['bufferView']]
        bv['byteOffset'], bv['byteLength'] = len(BIN), len(veri)
        BIN.extend(veri)
    bv = J['bufferViews'][J['images'][J['textures'][pbr['metallicRoughnessTexture']['index']]['source']]['bufferView']]
    _, pur, met = Image.open(io.BytesIO(BIN[bv.get('byteOffset', 0):bv.get('byteOffset', 0) + bv['byteLength']])).convert('RGB').split()
    pur, met = kucult(pur), kucult(met)
    pur = ImageChops.add(pur, kucult(bul('oyuk')).point([round((127.5 - v) * 0.5) + 128 for v in range(256)]), 1, -128)   # 0,5 = değişmez
    orm = Image.merge('RGB', (kucult(bul('ao')), pur, met))
    degistir(mat['normalTexture'], jpg(bul('normal').convert('RGB').resize((HARITA, HARITA), Image.LANCZOS), 92))
    degistir(pbr['metallicRoughnessTexture'], jpg(orm, 88))
else:
    try: ao = kucult(bul('ao'))
    except SystemExit: ao = Image.new('L', (ORM, ORM), 255)
    orm = Image.merge('RGB', (ao, kucult(bul('roughness')), kucult(bul('metallic'))))
if not GUNCELLE:
    mat['normalTexture'] = {'index': gorsel_ekle(ad + '_normal', jpg(bul('normal').convert('RGB').resize((HARITA, HARITA), Image.LANCZOS), 92)),
                          'scale': NORMAL}
    pbr['metallicRoughnessTexture'] = {'index': gorsel_ekle(ad + '_orm', jpg(orm, 88))}
    pbr['metallicFactor'] = pbr['roughnessFactor'] = 1

# ikili bölümü baştan diz (kullanılmayan eski görsel kalmasın)
yeni = bytearray()
for bv in J['bufferViews']:
    while len(yeni) % 4: yeni.append(0)
    o = bv.get('byteOffset', 0)
    bv['byteOffset'] = len(yeni)
    yeni.extend(BIN[o:o + bv['byteLength']])
while len(yeni) % 4: yeni.append(0)
J['buffers'][0]['byteLength'] = len(yeni)
js = json.dumps(J, separators=(',', ':'), ensure_ascii=False).encode()
js += b' ' * (-len(js) % 4)
with open(GLB, 'wb') as f:
    f.write(struct.pack('<4sIIII', b'glTF', 2, 20 + len(js) + 8 + len(yeni), len(js), 0x4E4F534A)[:12])
    f.write(struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(yeni), 0x004E4942) + yeni)
print('YAZILDI', GLB, len(d) // 1024, '→', os.path.getsize(GLB) // 1024, 'KB', [i['name'] for i in J['images']])
