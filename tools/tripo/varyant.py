# Oyundaki bir canavar modelinden, kredi harcamadan belirgin farklı ikinci bir canavar üretir: gövde oranı, eklenen parçalar
# (boynuz, kristal, taç, tüy, diken, yaprak...) ve üç boyutlu boyama (lav çatlağı, yosun, savaş boyası).
# İskelet ve klipler aynen kalır; parçalar tek kemiğe katı bağlanır; tek malzeme kalır (ek çizim çağrısı yok).
# Tarifler: varyant_tarif.py.   python varyant.py <Canavarlar klasörü> [ad ...] [--cikti=klasör]     (numpy, scipy, Pillow)
#
# Yerler "bekleme klibinin ilk karesi" içinde, metre: X yaratığın solu, Y yukarı, Z ön.
import io, os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter, binary_dilation
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from glb_iskelet import Glb

RENK = 1024


def birim(v):
    v = np.asarray(v, float)
    return v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)


def karis(a, b, t):
    return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t


def yumusak(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def cerceve(d):
    """d yönüne dik iki eksen."""
    d = birim(d); u = np.array([0, 1, 0.0]) if abs(d[1]) < .9 else np.array([1.0, 0, 0])
    a = birim(np.cross(u, d)); return a, np.cross(d, a)


class Varyant:
    def __init__(s, yol, tohum=1):
        g = s.g = Glb(yol); s.r = np.random.default_rng(tohum)
        ch, _ = g.clip('idle'); s.M = g.fk(*g.pose(ch, 0))
        s.kemik = {g.names[n]: i for i, n in enumerate(g.joints)}
        s.UV, s.J, s.W, s.F = g.UV.astype(float).copy(), g.J.copy(), g.W.copy(), g.F.copy()
        s.V = g.skin(s.M); s.boy = np.ptp(s.V[:, 1])
        s.yer = {k: s.M[g.joints[i]][:3, 3] for k, i in s.kemik.items()}      # kemik başının yeri
        pr = g.j['meshes'][0]['primitives'][0]; s.pr = pr
        n0 = g.acc(pr['attributes']['NORMAL']).astype(float); B = (s.M[g.joints] @ g.ibm)[:, :3, :3]
        s.N = birim(np.einsum('nk,nkij,nj->ni', s.W, B[s.J], n0))
        m = g.j['materials'][0]; s.im = {}
        for ad, t in (('renk', m['pbrMetallicRoughness']['baseColorTexture']), ('normal', m.get('normalTexture')), ('orm', m['pbrMetallicRoughness'].get('metallicRoughnessTexture'))):
            if t is None: continue
            i = g.j['textures'][t['index']]['source']; v = g.j['bufferViews'][g.j['images'][i]['bufferView']]; o = v.get('byteOffset', 0)
            s.im[ad] = [i, np.asarray(Image.open(io.BytesIO(bytes(g.bin[o:o + v['byteLength']]))).convert('RGB')).astype(np.float32)]
        s.c = s.im['renk'][1]; s._raster()
        s.dolu_alan = binary_dilation(s.maske, iterations=5); s.parca = []

    # ---- doku ↔ üç boyut ----
    def _raster(s):
        """Her doku noktasının gövdedeki yeri, yönü ve kemiği."""
        n = s.c.shape[0]; s.n = n
        s.P3 = np.zeros((n, n, 3), np.float32); s.N3 = np.zeros((n, n, 3), np.float32); s.maske = np.zeros((n, n), bool); s.B3 = np.zeros((n, n), np.int16)
        ana = s.J[np.arange(len(s.J)), s.W.argmax(1)]
        for f in s.F:
            uv = s.UV[f] * n - .5; lo = np.maximum(np.floor(uv.min(0)).astype(int) - 1, 0); hi = np.minimum(np.ceil(uv.max(0)).astype(int) + 2, n)
            if (hi <= lo).any(): continue
            x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1])); a, b, c = uv
            d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
            if abs(d) < 1e-9: continue
            w0 = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / d; w1 = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / d; w2 = 1 - w0 - w1
            ok = (w0 > -.02) & (w1 > -.02) & (w2 > -.02); Y, X = y[ok], x[ok]
            if not len(Y): continue
            w = np.stack([w0[ok], w1[ok], w2[ok]], 1)
            s.P3[Y, X] = w @ s.V[f]; s.N3[Y, X] = w @ s.N[f]; s.maske[Y, X] = True; s.B3[Y, X] = ana[f[w.mean(0).argmax()]]
        ix = distance_transform_edt(~s.maske, return_distances=False, return_indices=True)     # ada kenarları taşsın
        for k in ('P3', 'N3', 'B3'): setattr(s, k, getattr(s, k)[ix[0], ix[1]])

    def isik(s): return s.c @ np.array([.3, .59, .11], np.float32)

    def doygun(s):
        mx = s.c.max(2); return (mx - s.c.min(2)) / np.maximum(mx, 1)

    def ton(s):
        """0..1 renk tonu (kırmızı 0, yeşil .33, mavi .67)"""
        r, g, b = np.moveaxis(s.c, 2, 0); mx = s.c.max(2); d = np.maximum(mx - s.c.min(2), 1e-3)
        return np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) / 6

    def gurultu(s, olcek, p=None, tohum=0):
        """Yumuşak 3B gürültü, 0..1"""
        p = (s.P3 if p is None else p) / olcek; r = np.random.default_rng(tohum + 99); top = np.zeros(p.shape[:-1], np.float32)
        for k in range(7): top += np.sin(p @ (r.normal(size=3) * (1.6 + k * .7)) + r.uniform(0, 6.28)) / (1 + k * .5)
        return np.clip(.5 + top / 5, 0, 1)

    def boya(s, renk, oran=1.0, kosul=None, ayrinti=1.0):
        """Rengi verilen renge çeker, dokunun açık-koyu ayrıntısını korur. kosul: 0..1 maske"""
        l = s.isik(); ort = max(float(np.median(l[s.maske & (kosul > .5 if kosul is not None else True)])) if kosul is None or (s.maske & (kosul > .5)).any() else 60, 12)
        k = (l / ort) ** ayrinti; y = np.asarray(renk, np.float32) * np.where(k > 1, 1 + .75 * np.tanh((k - 1) / 1.2), k)[..., None]     # açık yerler patlamasın
        a = (oran * (1 if kosul is None else kosul)); a = a[..., None] if isinstance(a, np.ndarray) else a
        s.c[:] = np.clip(s.c * (1 - a) + y * a, 0, 255)

    def ton_cevir(s, a, b, renk, min_doygun=.3, oran=1.0, ayrinti=1.0):
        """Tonu a..b arasında olan canlı bölgeleri (alev, kumaş, göz) başka renge çevirir"""
        t = s.ton(); m = ((t >= a) & (t <= b)) if a <= b else ((t >= a) | (t <= b))
        s.boya(renk, oran, gaussian_filter((m & (s.doygun() > min_doygun)).astype(np.float32), 1.0), ayrinti)

    def koyult(s, k): s.c *= k

    def catlak(s, olcek, en=.12, renkler=((255, 236, 130), (255, 130, 20), (150, 25, 5)), kosul=None, tohum=3, yayil=2.2):
        """Taş/deri üstünde parlayan çatlaklar (3B Voronoi kenarları): renkler içten dışa"""
        r = np.random.default_rng(tohum); lo, hi = s.V.min(0) - olcek, s.V.max(0) + olcek
        n = int(np.prod((hi - lo) / olcek)) + 8; t = cKDTree(r.uniform(lo, hi, (min(n, 40000), 3)))
        q = s.P3 + (np.stack([s.gurultu(olcek * .5, tohum=k) for k in range(3)], -1) - .5) * olcek * .55
        d, _ = t.query(q.reshape(-1, 3), k=2, workers=2); e = ((d[:, 1] - d[:, 0]) / olcek).reshape(s.n, s.n)
        e = e / (.35 + 1.0 * s.gurultu(olcek * 2.2, tohum=tohum))                        # kalınlığı değişsin
        ic, or_, dis = (np.asarray(x, np.float32) for x in renkler); k = 1 if kosul is None else kosul
        for renk, w, g in ((dis, en * yayil, .75), (or_, en, 1), (ic, en * .45, 1)):
            a = ((1 - yumusak(e, w * .45, w)) * g * k)[..., None]; s.c[:] = s.c * (1 - a) + renk * a

    def yosun(s, renk=(70, 105, 40), esik=.25, olcek=.25, tohum=5):
        """Yukarı bakan yüzeylerde yosun/kar/kül birikir"""
        a = yumusak(s.N3[..., 1] + (s.gurultu(olcek, tohum=tohum) - .5) * 1.3, esik, esik + .3)
        ince = .75 + .5 * s.r.random((s.n, s.n, 1)).astype(np.float32); s.c[:] = s.c * (1 - a[..., None]) + np.asarray(renk, np.float32) * ince * a[..., None]

    def nokta_boya(s, yerler, r, renkler):
        """Göz gibi küçük noktalar: içten dışa renkler, dışı koyuya erir"""
        for p in yerler:
            d = np.linalg.norm(s.P3 - p, axis=2) / r
            for k, renk in reversed(list(enumerate(renkler, 1))):
                a = (1 - yumusak(d, k / len(renkler) - .15, k / len(renkler) + .1))[..., None]; s.c[:] = s.c * (1 - a) + np.asarray(renk, np.float32) * a

    def bolge(s, *kaliplar):
        """Adında bu parçalar geçen kemiklere bağlı doku noktaları (0/1)"""
        ix = [i for k, i in s.kemik.items() if any(p in k for p in kaliplar)]
        return np.isin(s.B3, ix).astype(np.float32)

    # ---- gövde oranı ----
    def agirlik(s, *kaliplar):
        ix = [i for k, i in s.kemik.items() if any(p in k for p in kaliplar)]
        return (np.isin(s.J, ix) * s.W).sum(1)

    def kalin(s, a, b, k, *kaliplar):
        """a-b ekseni (kemik adı ya da nokta) çevresinde kalınlaştırır; boy ve eklemler aynı kalır"""
        a, b = (s.yer[x] if isinstance(x, str) else np.asarray(x, float) for x in (a, b)); d = birim(b - a); w = s.agirlik(*kaliplar)[:, None]
        t = (s.V - a) @ d; ek = a + t[:, None] * d; s.V += (s.V - ek) * (k - 1) * w

    def buyut(s, merkez, k, *kaliplar):
        """Bir uzvu (baş, el) merkezinden büyütür; k sayı ya da (x, y, z)"""
        m = s.yer[merkez] if isinstance(merkez, str) else np.asarray(merkez, float); w = s.agirlik(*kaliplar)[:, None]
        s.V += (s.V - m) * (np.asarray(k, float) - 1) * w

    def sil(s, kosul):
        """kosul(V) doğru olan köşelerin üçgenlerini siler"""
        s.F = s.F[~kosul(s.V)[s.F].all(1)]

    def yuzey(s, nokta, yon):
        """Noktadan yöne doğru giden ışının gövdeden ÇIKTIĞI son yer: parça gövdeye gömülü başlasın"""
        o = np.asarray(nokta, float); d = birim(yon); a, b, c = (s.V[s.F[:, i]] for i in range(3)); e1, e2 = b - a, c - a
        p = np.cross(d, e2); det = (e1 * p).sum(1); det = np.where(abs(det) < 1e-12, 1e-12, det); t = o - a; u = (t * p).sum(1) / det; q = np.cross(t, e1); v = (q @ d) / det; h = (e2 * q).sum(1) / det
        ok = (u >= 0) & (v >= 0) & (u + v <= 1) & (h > 0)
        return o + d * h[ok].max() if ok.any() else o

    def noktalar(s, n, kosul, aralik=0.0):
        """Gövdenin kosul(P, N) doğru yerlerinden n rastgele (yer, yön)"""
        t = s.V[s.F]; nn = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); al = np.linalg.norm(nn, axis=1); nn = nn / (al[:, None] + 1e-12); c = t.mean(1)
        ok = np.flatnonzero(kosul(c, nn)); sec = []
        if not len(ok): raise SystemExit('noktalar: uygun yer yok')
        for i in s.r.choice(ok, min(len(ok), 4000), p=None if len(ok) < 5 else al[ok] / al[ok].sum()):
            if all(np.linalg.norm(c[i] - c[j]) > aralik for j in sec): sec.append(i)
            if len(sec) == n: break
        return [(c[i], nn[i]) for i in sec]

    # ---- parçalar ----
    def renk_yeri(s, boyama, w=40, h=72):
        """Dokunun boş yerinde parça için küçük bir alan açar; boyama(u, v) → renk. uv dönüştürücüsü verir"""
        n = s.n; k = s.dolu_alan
        while True:
            t = np.pad(np.cumsum(np.cumsum(k, 0), 1), ((1, 0), (1, 0))); dolu = t[h:, w:] - t[:-h, w:] - t[h:, :-w] + t[:-h, :-w]
            y, x = np.unravel_index(dolu.argmin(), dolu.shape)
            if dolu[y, x] == 0: break
            if w <= 12: raise SystemExit('dokuda boş yer kalmadı')
            w, h = max(12, w * 3 // 4), max(16, h * 3 // 4)
        k[y:y + h, x:x + w] = True; vv, uu = np.mgrid[0:h, 0:w]; uu = uu / (w - 1); vv = vv / (h - 1)
        s.c[y:y + h, x:x + w] = np.clip(boyama(uu, vv), 0, 255)
        for ad, d in (('normal', (128, 128, 255)), ('orm', None)):
            if ad in s.im:
                im = s.im[ad][1]; o = im.shape[0] / n; im[int(y * o):int(np.ceil((y + h) * o)), int(x * o):int(np.ceil((x + w) * o))] = d or (255, 150, 0)
        pay = 3 if w > 20 else 2
        return lambda uv: (np.array([x + pay, y + pay]) + np.asarray(uv) * [w - 1 - 2 * pay, h - 1 - 2 * pay] + .5) / n

    def gecis(s, *renkler, benek=.16, tohum=0):
        """Dipten uca renk geçişi (v 0 dip, 1 uç)"""
        R = np.array(renkler, float); r = np.random.default_rng(tohum)
        def f(u, v):
            t = v * (len(R) - 1); i = np.clip(t.astype(int), 0, len(R) - 2); a = (t - i)[..., None]
            return (R[i] * (1 - a) + R[i + 1] * a) * (1 + benek * (gaussian_filter(r.normal(size=u.shape), 1.2) * 2.2))[..., None]
        return f

    def ekle(s, V, F, uv, kemik, duz=False):
        V, F, uv = np.asarray(V, float), np.asarray(F, int), np.asarray(uv, float)
        if duz: V, uv, F = V[F].reshape(-1, 3), uv[F].reshape(-1, 2), np.arange(F.size).reshape(-1, 3)
        n = np.zeros_like(V); t = V[F]; k = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
        for i in range(3): np.add.at(n, F[:, i], k)
        J = np.zeros((len(V), 4), int); W = np.zeros((len(V), 4)); J[:, 0] = s.kemik[kemik]; W[:, 0] = 1
        s.parca.append((V, birim(n), uv, J, W, F))

    def tup(s, yol, r, kemik, uv, kenar=7, basik=1.0, duz=False, yon=None):
        """Yol boyunca kalınlığı değişen dolu boru (boynuz, dal, kuyruk). r: nokta başına yarıçap (son 0 olabilir)"""
        yol = np.asarray(yol, float); n = len(yol); r = np.broadcast_to(r, n); d = birim(np.gradient(yol, axis=0)); a, _ = cerceve(d[0]) if yon is None else (birim(yon), 0); V, U = [], []
        for i in range(n):
            a = birim(a - d[i] * (a @ d[i])); b = np.cross(d[i], a); t = np.arange(kenar + 1) / kenar * 2 * np.pi
            V.append(yol[i] + r[i] * (np.cos(t)[:, None] * a + np.sin(t)[:, None] * b * basik)); U.append(np.c_[abs(np.arange(kenar + 1) / kenar * 2 - 1), np.full(kenar + 1, i / (n - 1))])
        k = kenar + 1; F = [(i * k + j + x, i * k + j + y, i * k + j + z) for i in range(n - 1) for j in range(kenar) for x, y, z in ((0, 1, k), (1, k + 1, k))]
        s.ekle(np.concatenate(V), F, uv(np.concatenate(U)), kemik, duz)

    def boynuz(s, dip, yon, boy, r, kemik, uv, kivrim=(0, 0, 0), halka=9, kenar=7, burgu=0.0, us=.8, basik=1.0):
        """Uca doğru incelen, kivrim yönüne bükülen boynuz/diken. burgu: halkalı boğumlar"""
        t = np.linspace(0, 1, halka)[:, None]; yol = np.asarray(dip, float) + birim(yon) * boy * t + np.asarray(kivrim, float) * boy * t ** 2
        rr = r * (1 - t[:, 0]) ** us * (1 + burgu * np.cos(np.arange(halka) * np.pi)); rr[-1] = r * .02
        s.tup(yol, rr, kemik, uv, kenar, basik)

    def kristal(s, dip, yon, boy, r, kemik, uv, kenar=5):
        """Kesik yüzlü sivri kristal"""
        d = birim(yon); a, b = cerceve(d); t = np.arange(kenar + 1) / kenar * 2 * np.pi + s.r.uniform(0, 6); dip = np.asarray(dip, float); V, U = [], []
        for h, k in ((0, .75), (.68, 1.0), (1, .02)):
            V.append(dip + d * boy * (h + (0 if k < .1 or h == 0 else .06) * np.cos(t)[:, None]) + r * k * (np.cos(t)[:, None] * a + np.sin(t)[:, None] * b)); U.append(np.c_[abs(np.arange(kenar + 1) / kenar * 2 - 1), np.full(kenar + 1, h)])
        k = kenar + 1; F = [(i * k + j + x, i * k + j + y, i * k + j + z) for i in range(2) for j in range(kenar) for x, y, z in ((0, 1, k), (1, k + 1, k))]
        s.ekle(np.concatenate(V), F, uv(np.concatenate(U)), kemik, True)

    def kristaller(s, yerler, boy, r, uv, yon=(0, 1, 0), egim=.5, kume=3):
        """yerler: noktalar() çıktısı; en yakın kemiğe bağlı kümeler"""
        for p, n in yerler:
            km = s.yakin_kemik(p)
            for i in range(kume):
                k = 1 if i == 0 else s.r.uniform(.4, .7); d = birim(birim(n) * egim + np.asarray(yon, float) * (1 - egim) + s.r.normal(size=3) * (.12 if i == 0 else .38))
                s.kristal(p - d * boy * k * .18 + s.r.normal(size=3) * r * (.0 if i == 0 else .7), d, boy * k * s.r.uniform(.85, 1.15), r * (k ** .6), km, uv)

    def yakin_kemik(s, p):
        """Noktaya en yakın köşenin ana kemiği"""
        i = ((s.V - p) ** 2).sum(1).argmin(); m = s.J[i, s.W[i].argmax()]
        return next(k for k, v in s.kemik.items() if v == m)

    def levha(s, dip, yon, yan, boy, en, kemik, uv, kivrim=(0, 0, 0), sekil=None, kalinlik=.0, dilim=6):
        """Yaprak, tüy, pelerin gibi ince levha: dipten uca; sekil(t) → en oranı"""
        t = np.linspace(0, 1, dilim); yol = np.asarray(dip, float) + birim(yon) * boy * t[:, None] + np.asarray(kivrim, float) * boy * t[:, None] ** 2
        e = np.array([(sekil or (lambda x: np.sin(np.pi * min(1, x * .85 + .12)) ** .7))(x) for x in t]) * en / 2; y = birim(yan); V, U = [], []; n = birim(np.cross(birim(yon), y))
        for u, kk in ((0, -1), (.5, 0), (1, 1)): V.append(yol + y * (e * kk)[:, None] + n * (kalinlik if kk == 0 else 0)); U.append(np.c_[np.full(dilim, u), t])
        F = [(c * dilim + i + x, c * dilim + i + yy, c * dilim + i + z) for c in range(2) for i in range(dilim - 1) for x, yy, z in ((0, dilim, 1), (1, dilim, dilim + 1))]
        s.ekle(np.concatenate(V), F, uv(np.concatenate(U)), kemik)

    def halka(s, merkez, eksen, r, kalin, kemik, uv, kenar=20, basik=1.0, r2=None, on=None):
        """Simit: bilezik, taç çemberi, zincir halkası. r2: ikinci eksendeki yarıçap; on: ilk eksenin yönü"""
        e = birim(eksen); a, b = cerceve(e)
        if on is not None: a = birim(np.asarray(on, float) - e * (np.asarray(on, float) @ e)); b = np.cross(e, a)
        t = np.arange(kenar + 1) / kenar * 2 * np.pi; q = np.arange(6) / 5 * 2 * np.pi; V, U = [], []; r2 = r2 or r
        for i, x in enumerate(t):
            c = np.asarray(merkez, float) + r * np.cos(x) * a + r2 * np.sin(x) * b; d = birim(np.cos(x) * a + np.sin(x) * b)
            V.append(c + kalin * (np.cos(q)[:, None] * d + np.sin(q)[:, None] * e * basik)); U.append(np.c_[np.arange(6) / 5, np.full(6, (i * 3 / kenar) % 1)])
        F = [(i * 6 + j + x, i * 6 + j + y, i * 6 + j + z) for i in range(kenar) for j in range(5) for x, y, z in ((0, 6, 1), (1, 6, 7))]
        s.ekle(np.concatenate(V), F, uv(np.concatenate(U)), kemik)

    def kopya(s, kosul, donustur, kemik=None):
        """Gövdenin kosul(V) doğru parçasını kopyalar (ikinci baş gibi); donustur(V) yeni yerleri verir. Dokusu aynı kalır"""
        F = s.F[kosul(s.V)[s.F].all(1)]; ix, F = np.unique(F, return_inverse=True); V = donustur(s.V[ix]); F = F.reshape(-1, 3); n = np.zeros_like(V); t = V[F]; k = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
        for i in range(3): np.add.at(n, F[:, i], k)
        J, W = s.J[ix].copy(), s.W[ix].copy()
        if kemik: J[:] = 0; W[:] = 0; J[:, 0] = s.kemik[kemik]; W[:, 0] = 1
        s.parca.append((V, birim(n), s.UV[ix], J, W, F))

    # ---- yazma ----
    def kaydet(s, yol, ad):
        g = s.g; kul, F0 = np.unique(s.F, return_inverse=True); V, N, UV, J, W, F = [s.V[kul]], [None], [s.UV[kul]], [s.J[kul]], [s.W[kul]], [F0.reshape(-1, 3)]
        # gövdenin normali: oranı değişen yerler doğru ışık alsın (dikişteki eş köşeler birlikte)
        t = s.V[s.F]; k = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); _, es = np.unique(np.round(s.V, 5), axis=0, return_inverse=True); es = es.ravel(); top = np.zeros((es.max() + 1, 3))
        for i in range(3): np.add.at(top, es[s.F[:, i]], k)
        N[0] = birim(top[es])[kul]; tb = len(V[0])
        for v, n, uv, j, w, f in s.parca: V.append(v); N.append(n); UV.append(uv); J.append(j); W.append(w); F.append(f + tb); tb += len(v)
        V, N, UV, J, W, F = (np.concatenate(x) for x in (V, N, UV, J, W, F))
        B = np.einsum('nk,nkij->nij', W, (s.M[g.joints] @ g.ibm)[J]); T = np.linalg.inv(B)
        P = np.einsum('nij,nj->ni', T, np.c_[V, np.ones(len(V))])[:, :3]; N = birim(np.einsum('nji,nj->ni', B[:, :3, :3], N))
        def yaz(v, tip, tur, hedef, sinir=False):
            while len(g.bin) % 4: g.bin += b'\0'
            v = np.ascontiguousarray(v); g.j['bufferViews'].append({'buffer': 0, 'byteOffset': len(g.bin), 'byteLength': v.nbytes, 'target': hedef}); g.bin += v.tobytes()
            a = {'bufferView': len(g.j['bufferViews']) - 1, 'componentType': tip, 'count': len(v), 'type': tur}
            if sinir: a['min'] = [float(x) for x in v.min(0)]; a['max'] = [float(x) for x in v.max(0)]
            g.j['accessors'].append(a); return len(g.j['accessors']) - 1
        A = s.pr['attributes']; A.clear()
        A['POSITION'] = yaz(P.astype(np.float32), 5126, 'VEC3', 34962, True); A['NORMAL'] = yaz(N.astype(np.float32), 5126, 'VEC3', 34962); A['TEXCOORD_0'] = yaz(UV.astype(np.float32), 5126, 'VEC2', 34962)
        A['JOINTS_0'] = yaz(J.astype(np.uint8), 5121, 'VEC4', 34962); A['WEIGHTS_0'] = yaz(W.astype(np.float32), 5126, 'VEC4', 34962)
        s.pr['indices'] = yaz(F.astype(np.uint16 if len(V) < 65536 else np.uint32).reshape(-1), 5123 if len(V) < 65536 else 5125, 'SCALAR', 34963)
        for tur, (i, im) in s.im.items():
            b = io.BytesIO(); Image.fromarray(np.clip(im, 0, 255).astype(np.uint8)).save(b, 'JPEG', quality=88 if tur == 'renk' else 90, subsampling=0)
            while len(g.bin) % 4: g.bin += b'\0'
            g.j['bufferViews'].append({'buffer': 0, 'byteOffset': len(g.bin), 'byteLength': len(b.getvalue())}); g.bin += b.getvalue()
            g.j['images'][i] = {'bufferView': len(g.j['bufferViews']) - 1, 'mimeType': 'image/jpeg', 'name': ad + {'renk': '', 'normal': '_normal', 'orm': '_orm'}[tur]}
        g.j['materials'][0]['name'] = ad; g.j['meshes'][0]['name'] = ad; kok = g.j['nodes'][g.j['scenes'][0]['nodes'][0]]
        if kok.get('name', '').endswith('_kok'): kok['name'] = ad + '_kok'
        g.kaydet(yol); print('YAZILDI', yol, len(F), 'üçgen', os.path.getsize(yol) // 1024, 'KB', flush=True)


if __name__ == '__main__':
    import varyant_tarif as tarif
    arg = [a for a in sys.argv[1:] if not a.startswith('--')]; cikti = next((a[8:] for a in sys.argv if a.startswith('--cikti=')), arg[0])
    for ad in arg[1:] or tarif.TARIF:
        kaynak, f = tarif.TARIF[ad]; v = Varyant(os.path.join(arg[0], kaynak + '.glb')); f(v); v.kaydet(os.path.join(cikti, ad + '.glb'), ad)
