# Ana haritanın yürünebilirliği: vadi.ada'yı kale_kur.py'nin çıktısından (vadi.glb + vadi_kale.glb) yeniden üretir.
# OKU.md → "Yürünebilirlik ve köprüler (vadi_yurunur.py)". Blender gerekmez:
#
#   pip install numpy scipy trimesh embreex pillow
#   python vadi_yurunur.py vadi.json ../../client-godot/Harita cikti/
#
# kale_kur.py'deki ilk yükseklik haritası modele yalnız yukarıdan bakıyordu (her noktada en üstteki yüzey). Bu yüzden:
#   - ağaçların taçlarının, kaya çıkıntılarının altı boş olduğu hâlde oraya yürünemiyordu (taç/çıkıntı "zemin" sayılıyordu),
#   - kaledeki ince şeyler (fener direği, heykel, küçük ağaç, sütun) tek bir yükseklik noktasına denk gelip çevresindeki
#     4×4 m'yi kapatıyordu: karakter boş görünen yerde takılıyordu,
#   - nehrin batısındaki topraklara geçilemiyordu (köprü yoktu).
# Burada:
#   1. Her 2 m'lik noktada modelin bütün katmanlarına bakılır: üstünde en az `bas_boslugu` metre boşluk olan en alçak
#      yukarı bakan yüzey zemin olur (taç ve çıkıntının altı yürünür; gövde, kaya, duvar dik kaldığı için yürünmez).
#   2. Düz bir yerde tek başına yükselen ince şey (çevresi düz, kendisi 1-3 nokta) zeminden silinir ve yalnız durduğu
#      2×2 m'lik kare kapatılır (4×4 m değil).
#   3. Su (nehir, göl; mini haritadaki su renginden) yürünemez.
#   4. `kopruler`: iki kıyı arası düz köprü. Köprünün üstü yürünür, iki yanı kapalı (sudan aşağı inilmez).
#      İstemci köprüyü bu dosyadan (<ad>_kopru.json) kendisi kurar (Scripts/World/Bridges.cs).
#   5. Doğuş noktasından yürünerek ulaşılamayan her yer kapalı.
# Çıktı: <ad>.ada (server/data/arazi/ ve client-godot/Harita/ altına, aynı dosya), <ad>_kopru.json (client-godot/Harita/),
#        <ad>_yurunur.png (kırmızı: kapalı, mavi: su, sarı: köprü).
import sys, os, json, struct
from collections import deque
import numpy as np
import trimesh
from scipy import ndimage
from PIL import Image

cfg_path, harita_dir, outdir = sys.argv[1:4]
cfg = json.load(open(cfg_path))
name = cfg['ad']
SIZE = float(cfg.get('boyut', 1024)); CELL = 2.0
N = int(round(SIZE / CELL)); V = N + 1
CX, CZ = cfg['kale_oyun']
Y = cfg.get('yurunur', {})
HEAD = float(Y.get('bas_boslugu', 1.8))      # bir yüzeyin altı en az bu kadar boşsa altına girilir (m)
LIM = 1.0 * CELL                               # komşu iki nokta arasında bundan fazla fark: dik (sunucuyla aynı, 45°)
SU_ESIK = int(Y.get('su_en_kucuk', 8000))      # bundan küçük mavi lekeler su sayılmaz (kristal, mavi çatı), m²
os.makedirs(outdir, exist_ok=True)


def load_glb(path):
    s = trimesh.load(path, force='scene')
    ms = []
    for nm in s.graph.nodes_geometry:
        T, g = s.graph[nm]
        m = s.geometry[g].copy(); m.apply_transform(T); ms.append(m)
    return trimesh.util.concatenate(ms)


# glb Godot (y yukarı) koordinatında: x, y, z = oyun x, yükseklik, oyun z.
mesh = trimesh.util.concatenate([load_glb(f'{harita_dir}/{name}.glb'), load_glb(f'{harita_dir}/{name}_kale.glb')])
print('üçgen', len(mesh.faces))


def surfaces(xs, zs):
    """Her (x, z) için (en üst yüzey, yürünen yüzey). Yürünen: üstünde HEAD boşluk olan en alçak yukarı bakan yüzey."""
    n = len(xs)
    o = np.stack([xs, np.full(n, 2000.0), zs], 1); d = np.tile([0, -1.0, 0], (n, 1))
    loc, ri, ti = mesh.ray.intersects_location(o, d, multiple_hits=True)
    y = loc[:, 1]; up = mesh.face_normals[ti][:, 1] > 0
    order = np.lexsort((-y, ri)); y, ri, up = y[order], ri[order], up[order]
    first = np.r_[True, ri[1:] != ri[:-1]]
    top = np.full(n, np.nan); top[ri[first]] = y[first]
    walk = top.copy()
    py = np.r_[np.nan, y[:-1]]; pup = np.r_[True, up[:-1]]
    # Altına girilebilen yüzey: yukarı bakıyor, hemen üstündeki yüzey aşağı bakıyor (bir şeyin alt yüzü) ve arada boşluk var.
    ok = (~first) & up & (~pup) & ((py - y) >= HEAD)
    idx = np.nonzero(ok)[0]  # yukarıdan aşağı sıralı: aynı noktanın en alçak adayı en son yazılır
    walk[ri[idx]] = y[idx]
    return top, walk


ii, jj = np.meshgrid(np.arange(V), np.arange(V))
top, walk = surfaces(ii.ravel() * CELL, jj.ravel() * CELL)
top = top.reshape(V, V); walk = walk.reshape(V, V)
void = np.isnan(walk)
H = np.nan_to_num(walk)
print('altına girilen nokta', int(((top - walk) > 0.5).sum()))

forced = np.zeros((N, N), bool)  # yükseklikten bağımsız kapalı kareler


def slope_block(Hh):
    b = np.zeros((N, N), bool)
    b |= np.abs(Hh[:-1, :-1] - Hh[:-1, 1:]) > LIM
    b |= np.abs(Hh[1:, :-1] - Hh[1:, 1:]) > LIM
    b |= np.abs(Hh[:-1, :-1] - Hh[1:, :-1]) > LIM
    b |= np.abs(Hh[:-1, 1:] - Hh[1:, 1:]) > LIM
    return b


# ---------------------------------------------------------------- 2. İnce engeller (direk, heykel, küçük ağaç)
# Nokta, 8 komşusunun ortancasından LIM'den fazla yüksek ve komşuları kendi aralarında düz: tek başına duran ince şey.
pad = np.pad(H, 1, mode='edge')
nb = np.stack([pad[1 + dj:V + 1 + dj, 1 + di:V + 1 + di] for dj in (-1, 0, 1) for di in (-1, 0, 1) if dj or di])
med = np.median(nb, 0); spread = nb.max(0) - nb.min(0)
spike = ((H - med) > LIM) & (spread <= LIM) & ~void
spike[0, :] = spike[-1, :] = spike[:, 0] = spike[:, -1] = False
lab, n = ndimage.label(spike, structure=np.ones((3, 3)))
sizes = ndimage.sum(spike, lab, range(1, n + 1))
thin = np.isin(lab, [k + 1 for k, s in enumerate(sizes) if s <= 3])
sj, si = np.nonzero(thin)
# Şeyin çevresine 0,5 m aralıkla bakılır (noktanın ±1,75 m'si; dört karenin her birine 16 örnek).
g = np.arange(-1.75, 1.76, 0.5)
ox, oz = [a.ravel() for a in np.meshgrid(g, g)]
tS, _ = surfaces((si[:, None] * CELL + ox[None, :]).ravel(), (sj[:, None] * CELL + oz[None, :]).ravel())
tS = np.nan_to_num(tS, nan=-1e9).reshape(len(si), -1)
kept = 0
for k in range(len(si)):
    i, j = si[k], sj[k]
    rel = tS[k] - med[j, i]
    if (rel > 0.5).sum() * 0.25 > 4.0:  # ayak izi 4 m²'den büyük (çeşme havuzu, büyük kaya): olduğu gibi kalsın
        thin[j, i] = False; kept += 1; continue
    hi = rel > 1.2
    if not hi.any(): hi = rel >= rel.max()
    for xo, zo in zip(ox[hi], oz[hi]):
        forced[j + (0 if zo > 0 else -1), i + (0 if xo > 0 else -1)] = True
H[thin] = med[thin]
print('geniş olduğu için bırakılan', kept)
print('ince engel', int(thin.sum()), 'nokta (', len(sizes), 'öbek )')

# ---------------------------------------------------------------- 3. Su
img = np.array(Image.open(f'{harita_dir}/{name}_harita.jpg').convert('RGB').resize((int(SIZE), int(SIZE)))).astype(int)
r, g, b = img[..., 0], img[..., 1], img[..., 2]
w = (b > r + 12) & (b >= g - 5)
lab, n = ndimage.label(w); sizes = ndimage.sum(w, lab, range(1, n + 1))
w = np.isin(lab, [k + 1 for k, s in enumerate(sizes) if s > SU_ESIK])
w = ndimage.binary_fill_holes(ndimage.binary_closing(w, iterations=12) | w)  # şelale köpüğü, adacıklar
px = SIZE / img.shape[0]
water = w[(np.arange(N) * CELL + 1) .astype(int)[:, None], (np.arange(N) * CELL + 1).astype(int)[None, :]]
print('su karesi', int(water.sum()))

# ---------------------------------------------------------------- 4. Köprüler
bridge_cells = np.zeros((N, N), bool)
bridges_out = []


def seg(px_, pz_, a, b_):
    d = b_ - a; L = np.hypot(*d); u = d / L
    t = ((px_ - a[0]) * u[0] + (pz_ - a[1]) * u[1])
    s = np.abs((px_ - a[0]) * u[1] - (pz_ - a[1]) * u[0])
    return t, s, L


def hat(x, z):  # o anki yükseklik (iki doğrusal)
    gx, gz = x / CELL, z / CELL; i, j = int(gx), int(gz); fx, fz = gx - i, gz - j
    return (H[j, i] * (1 - fx) + H[j, i + 1] * fx) * (1 - fz) + (H[j + 1, i] * (1 - fx) + H[j + 1, i + 1] * fx) * fz


for kb in cfg.get('kopruler', []):
    a = np.array(kb['a'], float); b_ = np.array(kb['b'], float)
    W = float(kb.get('genislik', 6)); arch = float(kb.get('kemer', 1.2))
    ha, hb = hat(*a), hat(*b_)
    # Köprü, altındaki yerden (kıyı tümseği) en az 0,4 m yukarıda; iki ucu karaya oturur.
    t_v, s_v, L = seg(ii * CELL, jj * CELL, a, b_)
    on = (t_v >= 0) & (t_v <= L) & (s_v <= W / 2 + 1.0)
    tt = np.clip(t_v / L, 0, 1)
    deck = ha + (hb - ha) * tt + arch * np.sin(np.pi * tt)
    under = np.full(int(L) + 1, -1e9)
    for k in range(int(L) + 1):
        p = a + (b_ - a) * (k / L)
        under[k] = max(hat(*(p + o)) for o in ((0, 0), (1.5, 0), (-1.5, 0), (0, 1.5), (0, -1.5)))
    base = ha + (hb - ha) * (np.arange(int(L) + 1) / L) + arch * np.sin(np.pi * np.arange(int(L) + 1) / L)
    lift = max(0.0, float(np.max(under[3:-3] + 0.4 - base[3:-3]))) if L > 8 else 0.0
    lift_v = lift * np.sin(np.pi * tt)  # uçlarda 0: kıyıya oturur
    H[on] = (deck + lift_v)[on]
    void[on] = False
    # Kareler: ortası köprünün üstündeyse yürünür; yanındaki 2,5 m'lik şerit (uçların 4 m'si hariç) kapalı.
    t_c, s_c, _ = seg((np.arange(N)[None, :] + 0.5) * CELL, (np.arange(N)[:, None] + 0.5) * CELL, a, b_)
    deck_c = (t_c >= 0) & (t_c <= L) & (s_c <= W / 2)
    side = (t_c > 4) & (t_c < L - 4) & (s_c > W / 2) & (s_c <= W / 2 + 2.5)
    bridge_cells |= deck_c
    forced |= side & ~deck_c
    forced[deck_c] = False
    ya, yb = hat(*a), hat(*b_)
    bridges_out.append({'ad': kb.get('ad', ''), 'a': [round(a[0], 2), round(ya, 3), round(a[1], 2)],
                        'b': [round(b_[0], 2), round(yb, 3), round(b_[1], 2)], 'genislik': W,
                        'kemer': round(arch + lift, 3)})
    print('köprü', kb.get('ad', ''), 'uzunluk', round(L, 1), 'uçlar', round(ha, 1), round(hb, 1), 'ek yükseklik', round(lift, 2))

# ---------------------------------------------------------------- 5. Izgara ve ulaşılabilirlik (sunucuyla aynı nicemleme)
raw = np.where(void, 0, np.clip(np.round((H + 200) * 50), 1, 65535)).astype('<u2')
Hq = raw.astype(np.float64) / 50.0 - 200.0
blk = slope_block(Hq) | forced
blk |= void[:-1, :-1] | void[:-1, 1:] | void[1:, :-1] | void[1:, 1:]
blk |= water & ~bridge_cells
blk[:2, :] = blk[-2:, :] = blk[:, :2] = blk[:, -2:] = True
dx, dz = cfg['dogus']
si0, sj0 = int((CX + dx) / CELL), int((CZ - dz) / CELL)
assert not blk[sj0, si0], 'doğuş noktası yürünemez çıktı'
reach = np.zeros((N, N), bool)
q = deque([(si0, sj0)]); reach[sj0, si0] = True
while q:
    i, j = q.popleft()
    for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ni, nj = i + di, j + dj
        if 0 <= ni < N and 0 <= nj < N and not reach[nj, ni] and not blk[nj, ni]:
            reach[nj, ni] = True; q.append((ni, nj))
for bo in bridges_out:  # her köprü iki yakayı birleştirmeli
    for e in ('a', 'b'):
        x, _, z = bo[e]
        assert reach[int(z / CELL), int(x / CELL)], f"köprü {bo['ad']} ucu {e} ulaşılamıyor"
mask = ~reach
with open(f'{outdir}/{name}.ada', 'wb') as f:
    f.write(b'ADA1'); f.write(struct.pack('<If', N, CELL))
    f.write(raw.tobytes()); f.write(mask.astype(np.uint8).tobytes())
json.dump(bridges_out, open(f'{outdir}/{name}_kopru.json', 'w'), ensure_ascii=False, indent=1)
print('yürünür', round(reach.mean(), 3))

# Önizleme: mini harita üstünde kırmızı kapalı, mavi su, sarı köprü (1 px = 1 m).
pv = img.astype(float)
k = int(CELL)
def up(m): return np.kron(m, np.ones((k, k), bool))[:img.shape[0], :img.shape[1]]
m = up(mask & ~water); pv[m] = pv[m] * 0.45 + np.array([200, 0, 0]) * 0.55
m = up(water & ~bridge_cells); pv[m] = pv[m] * 0.4 + np.array([30, 60, 220]) * 0.6
m = up(bridge_cells); pv[m] = (255, 220, 40)
Image.fromarray(pv.astype(np.uint8)).save(f'{outdir}/{name}_yurunur.png')
