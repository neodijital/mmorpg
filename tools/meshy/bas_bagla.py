#!/usr/bin/env python3
"""Tam karakter zırhında (Giyim/zirh_*.glb) modelin kendi çenesini, boynunu ve saçını baş kemiğine bağlar.

Zırh takılıyken modelin başı kesilir, karakterin kendi başı görünür. Tripo modellerinde çenenin altı, boynun teni ve
omza inen saç boyun ya da omurga kemiğine bağlı kaldığı için kesilmiyor, yüzde ikinci bir çene, ensede ikinci bir saç
duruyordu. Bu betik o köşelerin ağırlığını Head yapar: baş kesilince onlar da gider, baş görünürken başla birlikte döner.
Yalnız JOINTS_0/WEIGHTS_0 değişir; geometri, UV ve dokular aynı kalır.

  python3 bas_bagla.py <girdi.glb> <cikti.glb> [--ayar=ayar.json] [--doku=renk.jpg] [--onizleme=resim.jpg]

Seçim: başa bağlı köşelerin renkleri (ten, saç) ile gövdenin renkleri karşılaştırılır; boyun çevresinde başın rengine
daha yakın olan köşeler alınır, sonuç komşularla yumuşatılır. Ayar (bas_bagla/ayarlar.json, model adına göre; hepsi isteğe bağlı, metre):
  "kip": "ten" (varsayılan; yalnız ten rengi) | "bas" (ten ve saç: başı açık modeller)
  "alt": boyun kemiğinden bu kadar aşağısına bakılmaz (0.10), "yan": gövde ekseninden uzaklık sınırı (0.13)
  "ic": boyun kemiği ekseninden bu yarıçapta gölgedeki koyu ten de sayılır (0.07); "cene": çene kutusunun altı (0.05)
  "ten_dis": 0 → ten aranmaz, yalnız iç silindir ve kutular (giysisi ten renginde olan modeller)
  "sac": {"hedef":[r,g,b], "kutu":[...], "ton":[ton0,ton1,kroma0,kroma1]} omza inen saçı karakterin saç rengine boyar (kesilirse sırtta delik kalır)
  "ekle": [[xmin,xmax,ymin,ymax,zmin,zmax], ...] her durumda başa bağlanan kutular (boyun kemiğine göre; +y yukarı, +z ön)
  "cek": {"alt":y0, "ust":y1, "arka":z, "ileri":m, "en":oran} sırttaki uzun saçın kesilen ucunu enseye yaklaştırır: z'den gerideki
     açık renkli köşeler y0'dan y1'e doğru artarak "ileri" kadar öne gelir ve "en" oranında daralır (düz kesik basamak kalmaz)
  "cikar": aynı biçimde, hiç dokunulmayan kutular
"""
import io, json, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

TIP = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
BOY = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    def __init__(self, yol):
        b = open(yol, "rb").read()
        n = struct.unpack("<I", b[12:16])[0]
        self.j = json.loads(b[20:20 + n])
        self.bin = bytearray(b[20 + n + 8:])
        self.p = self.j["meshes"][0]["primitives"][0]

    def yer(self, i):
        a = self.j["accessors"][i]
        v = self.j["bufferViews"][a["bufferView"]]
        k, t = BOY[a["type"]], TIP[a["componentType"]]
        adim = v.get("byteStride", 0) or k * np.dtype(t).itemsize
        return v.get("byteOffset", 0) + a.get("byteOffset", 0), a["count"], k, t, adim

    def oku(self, i):
        o, n, k, t, adim = self.yer(i)
        ham = np.ndarray((n, k), t, self.bin, o, (adim, np.dtype(t).itemsize))
        return ham.copy()

    def yaz(self, i, d):
        o, n, k, t, adim = self.yer(i)
        np.ndarray((n, k), t, self.bin, o, (adim, np.dtype(t).itemsize))[:] = d

    def ozellik(self, ad):
        return self.oku(self.p["attributes"][ad])

    def kemikler(self):
        s = self.j["skins"][0]
        ters = self.oku(s["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
        return {self.j["nodes"][d]["name"].lower(): (i, np.linalg.inv(ters[i])[:3, 3]) for i, d in enumerate(s["joints"])}

    def doku_no(self, hangi):
        """Malzemenin dokusu: renk, normal ya da orm (yoksa None)."""
        m = self.j["materials"][self.p.get("material", 0)]
        d = m.get("normalTexture") if hangi == "normal" else m["pbrMetallicRoughness"].get(
            "baseColorTexture" if hangi == "renk" else "metallicRoughnessTexture")
        return d and d["index"]

    def renk(self, hangi="renk"):
        m = self.doku_no(hangi)
        v = self.j["bufferViews"][self.j["images"][self.j["textures"][m]["source"]]["bufferView"]]
        o = v.get("byteOffset", 0)
        return np.asarray(Image.open(io.BytesIO(self.bin[o:o + v["byteLength"]])).convert("RGB"))

    def renk_yaz(self, img, dosya=None, hangi="renk"):
        """Renk dokusunu değiştirir (glb içinde ve istenirse Godot'un çıkardığı .jpg dosyasında, aynı baytlar)."""
        t = io.BytesIO(); Image.fromarray(img).save(t, "JPEG", quality=92, subsampling=0)
        m = self.doku_no(hangi)
        v = self.j["bufferViews"][self.j["images"][self.j["textures"][m]["source"]]["bufferView"]]
        d, o, eski = t.getvalue(), v.get("byteOffset", 0), v["byteLength"]
        fark = len(d) + (-len(d) % 4) - (eski + (-eski % 4))
        self.bin[o:o + eski + (-eski % 4)] = d + b"\0" * (-len(d) % 4)
        v["byteLength"] = len(d)
        for b in self.j["bufferViews"]:
            if b is not v and b.get("byteOffset", 0) > o: b["byteOffset"] += fark
        self.j["buffers"][0]["byteLength"] = len(self.bin)
        if dosya: open(dosya, "wb").write(d)

    def kaydet(self, yol):
        h = json.dumps(self.j, separators=(",", ":"), ensure_ascii=False).encode()
        h += b" " * (-len(h) % 4)
        g = bytes(self.bin)
        open(yol, "wb").write(struct.pack("<4sIII4s", b"glTF", 2, 28 + len(h) + len(g), len(h), b"JSON") + h +
                              struct.pack("<I4s", len(g), b"BIN\0") + g)


def lab(rgb):
    """sRGB (0-255) → CIE Lab."""
    c = rgb / 255.0
    c = np.where(c > 0.04045, ((c + 0.055) / 1.055) ** 2.4, c / 12.92)
    xyz = c @ np.array([[.4124, .2126, .0193], [.3576, .7152, .1192], [.1805, .0722, .9505]]) / [0.9505, 1, 1.089]
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def ten_mi(L, golge=False):
    """Ten rengi mi (golge: çene altının koyu, soluk teni de sayılır)."""
    ton = np.degrees(np.arctan2(L[..., 2], L[..., 1]))
    kroma = np.hypot(L[..., 1], L[..., 2])
    if golge: return (ton > 20) & (ton < 85) & (kroma > 6) & (L[..., 0] > 9)
    return (ton > 25) & (ton < 78) & (kroma > 13) & (kroma < 58) & (L[..., 0] > 38)


def sec(g, ayar):
    P, J, W, uv = (g.ozellik(k) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0", "TEXCOORD_0"))
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int)
    kem = g.kemikler()
    boyun, bas = kem["neck"][1], kem["head"][1]
    birim = (P[:, 1].max() - P[:, 1].min()) / 1.85
    img = g.renk()
    # Köşe rengi: çevresindeki üçgenlerin ortalarındaki doku rengi (tek piksel aldatmasın).
    h, w = img.shape[:2]
    oran = np.array([[.6, .2, .2], [.2, .6, .2], [.2, .2, .6]])
    ornek = np.einsum("ab,fbk->fak", oran, uv[F])
    c = lab(img[np.clip((ornek[..., 1] % 1 * h).astype(int), 0, h - 1), np.clip((ornek[..., 0] % 1 * w).astype(int), 0, w - 1)].astype(float))
    _, esas = np.unique(np.round(P / birim, 5), axis=0, return_inverse=True)   # dikişte ayrılmış köşeler bir
    esas = esas.ravel()
    n = esas.max() + 1
    say = np.bincount(esas[F].ravel(), minlength=n).clip(1)
    renk = np.stack([np.bincount(esas[F].ravel(), c[..., k].ravel(), n) / say for k in range(3)], -1)
    ten, golge = (np.bincount(esas[F].ravel(), ten_mi(c, g_).ravel().astype(float), n) / say for g_ in (False, True))
    yer = np.zeros((n, 3)); yer[esas] = (P - boyun) / birim
    agir = J[np.arange(len(P)), W.argmax(1)]
    basta = np.zeros(n, bool); basta[esas[agir == kem["head"][0]]] = True
    kenar = np.concatenate([esas[F][:, [0, 1]], esas[F][:, [1, 2]], esas[F][:, [2, 0]]])
    A = coo_matrix((np.ones(len(kenar) * 2), (np.r_[kenar[:, 0], kenar[:, 1]], np.r_[kenar[:, 1], kenar[:, 0]])), (n, n)).tocsr()
    A.data[:] = 1
    der = np.asarray(A.sum(1)).ravel().clip(1)

    alt, yan = ayar.get("alt", 0.10), ayar.get("yan", 0.13)
    uzak = np.hypot(yer[:, 0], yer[:, 2] - 0.02)
    aday = ~basta & (yer[:, 1] > -alt) & (uzak < yan)
    # Boynun içi ve çenenin altı: yakalık buraya girmez, gölgede kalmış ten de sayılır.
    ic = (np.hypot(yer[:, 0], yer[:, 2] - 0.01) < ayar.get("ic", 0.07)) & (yer[:, 1] > -0.04)
    ic |= (np.abs(yer[:, 0]) < 0.065) & (yer[:, 1] > ayar.get("cene", 0.05)) & (yer[:, 2] > 0) & (yer[:, 2] < 0.16)
    ten = np.where(ic, np.maximum(ten, golge), ten if ayar.get("ten_dis", 1) else 0)
    if ayar.get("kip", "ten") == "bas":
        govde = ~basta & (yer[:, 1] < -0.15) & (np.abs(yer[:, 0]) < 0.3)
        kb, kg = cKDTree(renk[basta]), cKDTree(renk[govde])
        db, dg = (k.query(renk, 8)[0].mean(1) for k in (kb, kg))
        puan = np.clip((dg - db) / (dg + db + 1e-3) * 2 + 0.5, 0, 1)
        puan = np.maximum(puan, ten)
    else:
        puan = ten.copy()
    puan[basta] = 1
    puan[~aday & ~basta] = 0
    for _ in range(ayar.get("yumusat", 4)):
        puan = 0.5 * puan + 0.5 * (A @ puan) / der
        puan[basta] = 1
        puan[~aday & ~basta] = 0
    al = puan > ayar.get("esik", 0.5)

    def kutu(ks):
        m = np.zeros(n, bool)
        for x0, x1, y0, y1, z0, z1 in ks:
            m |= (yer[:, 0] >= x0) & (yer[:, 0] <= x1) & (yer[:, 1] >= y0) & (yer[:, 1] <= y1) & (yer[:, 2] >= z0) & (yer[:, 2] <= z1)
        return m
    al |= kutu(ayar.get("ekle", []))
    al |= aday & (np.abs(yer[:, 0]) < 0.06) & (yer[:, 1] > 0.06) & (yer[:, 2] > 0.07)   # yakalığın önüne taşan çene
    al &= ~kutu(ayar.get("cikar", [])) | basta
    # Baş kesilince havada kalacak küçük kırıntılar da başa.
    for _ in range(2):
        G = esas[F][~al[esas[F]].any(1)]                  # baş kesilince kalan üçgenler
        B = coo_matrix((np.ones(len(G) * 2), (np.r_[G[:, 0], G[:, 1]], np.r_[G[:, 1], G[:, 2]])), (n, n))
        _, et = connected_components(B, directed=False)
        buyuk = np.bincount(et)[et] >= ayar.get("kirinti", 60)
        kirinti = np.zeros(n, bool); kirinti[G.ravel()] = True
        al |= kirinti & ~buyuk & (yer[:, 1] > -0.02) & (uzak < 0.2)
    sac = None
    if "sac" in ayar:
        y = ayar["sac"]
        ton, kroma = np.degrees(np.arctan2(renk[:, 2], renk[:, 1])), np.hypot(renk[:, 1], renk[:, 2])
        t0, t1, k0, k1 = y.get("ton", [-181, 181, 0, 200])
        b = ((ton >= t0) & (ton <= t1) & (kroma >= k0) & (kroma <= k1)).astype(float)
        for _ in range(3): b = 0.5 * b + 0.5 * (A @ b) / der
        sac = kutu(y["kutu"]) & (b > 0.45)
    return P, F, uv, img, esas, basta, al, (boyun, bas, birim), kem, sac


def boya(img, uv, F, hedef):
    """Üçgenlerin dokudaki yerini hedef renge boyar: açık-koyu ayrıntı kalır, ortalaması hedefe gelir."""
    h, w = img.shape[:2]
    m = Image.new("L", (w * 2, h * 2))
    d = ImageDraw.Draw(m)
    for t in uv[F]:
        d.polygon([(x * w * 2, y * h * 2) for x, y in t], 255, 255)
    m = np.asarray(m.resize((w, h), Image.BOX).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.2))) / 255.0
    g = img @ np.array([.299, .587, .114])
    ic = g[m > 0.9]
    a, u = np.percentile(ic, [5, 95])
    t = np.clip((g - a) / max(u - a, 1), 0, 1) * 0.5 + 0.62      # 0,62-1,12 arası açık-koyu
    yeni = np.clip(t[..., None] * np.array(hedef, float), 0, 255)
    return (img * (1 - m[..., None]) + yeni * m[..., None]).round().astype(np.uint8)


def ciz(P, F, uv, img, goster, vurgu, boyun, birim, aci, N=300, yari=0.24):
    """Boyun çevresinin küçük, dokulu görüntüsü (yalnız önizleme)."""
    a = np.radians(aci)
    q = (P - boyun) / birim - [0, 0.03, 0]
    x, z = q[:, 0] * np.cos(a) - q[:, 2] * np.sin(a), q[:, 0] * np.sin(a) + q[:, 2] * np.cos(a)
    f = F[goster]
    T = np.stack([x, q[:, 1], z], -1)[f]
    iyi = (np.abs(T[..., :2]).min(1) < yari).all(1)
    f, T, vf = f[iyi], T[iyi], vurgu[goster][iyi]
    K = 26
    u, v = np.meshgrid(np.arange(K + 1) / K, np.arange(K + 1) / K)
    m = u + v <= 1
    bar = np.stack([1 - u[m] - v[m], u[m], v[m]], -1)
    S = np.einsum("sb,fbk->fsk", bar, T)
    U = np.einsum("sb,fbk->fsk", bar, uv[f])
    h, w = img.shape[:2]
    C = img[np.clip((U[..., 1] % 1 * h).astype(int), 0, h - 1), np.clip((U[..., 0] % 1 * w).astype(int), 0, w - 1)].astype(float)
    nrm = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); nrm /= np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-9
    C *= (0.55 + 0.45 * np.abs(nrm[:, 2]))[:, None, None]
    C[vf] = C[vf] * 0.45 + np.array([255, 0, 255]) * 0.55
    C[nrm[:, 2] < 0] *= 0.4
    px = ((S[..., 0] / yari + 1) * N / 2).astype(int).ravel(); py = ((1 - S[..., 1] / yari) * N / 2).astype(int).ravel()
    ok = (px >= 0) & (px < N) & (py >= 0) & (py < N)
    sira = np.argsort(S[..., 2].ravel()[ok])
    r = np.full((N, N, 3), 90, np.uint8)
    r[py[ok][sira], px[ok][sira]] = C.reshape(-1, 3)[ok][sira].clip(0, 255)
    return r


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    sec_ = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    ad = arg[0].split("/")[-1][:-4]
    hepsi = json.load(open(sec_.get("ayar", __file__.replace(".py", "/ayarlar.json"))))
    ayar = hepsi.get(ad, {})
    if "kip" in sec_: ayar["kip"] = sec_["kip"]
    g = Glb(arg[0])
    P, F, uv, img, esas, basta, al, (boyun, bas, birim), kem, sac = sec(g, ayar)
    yeni = al & ~basta
    if sac is not None:
        img = boya(img, uv, F[sac[esas][F].sum(1) >= 2], ayar["sac"]["hedef"])
        g.renk_yaz(img, sec_.get("doku"))
    if "onizleme" in sec_:
        bu, yu = basta[esas], yeni[esas]
        kalan = ~bu[F].any(1)          # oyunda baş kesilince kalan üçgenler
        ust = [ciz(P, F, uv, img, kalan, yu[F].any(1), boyun, birim, a) for a in (0, 50, 90, 180)]
        alt = [ciz(P, F, uv, img, kalan & ~yu[F].any(1), np.zeros(len(F), bool), boyun, birim, a) for a in (0, 50, 90, 180)]
        Image.fromarray(np.vstack([np.hstack(ust), np.hstack(alt)])).save(sec_["onizleme"], quality=88)
    if "cek" in ayar:
        c, Q = ayar["cek"], (P - boyun) / birim
        h, w = img.shape[:2]
        acik = lab(img[(uv[:, 1] % 1 * h).astype(int).clip(0, h - 1), (uv[:, 0] % 1 * w).astype(int).clip(0, w - 1)].astype(float))[:, 0] > 50
        # dikişte ayrılmış köşeler birlikte hareket etsin
        n = esas.max() + 1
        sac_ = (np.bincount(esas, acik, n) > 0)[esas] & (Q[:, 2] < c["arka"]) & (np.abs(Q[:, 0]) < 0.14)
        t = np.clip((Q[:, 1] - c["alt"]) / (c["ust"] - c["alt"]), 0, 1); t = t * t * (3 - 2 * t) * sac_
        P[:, 2] += np.minimum(t * c["ileri"], np.maximum(c["arka"] - Q[:, 2], 0)) * birim
        P[:, 0] = boyun[0] + (P[:, 0] - boyun[0]) * (1 - t * (1 - c["en"]))
        g.yaz(g.p["attributes"]["POSITION"], P.astype(np.float32))
    J, W = g.ozellik("JOINTS_0"), g.ozellik("WEIGHTS_0")
    y = yeni[esas]
    J[y] = [kem["head"][0], 0, 0, 0]
    W[y] = [1, 0, 0, 0]
    g.yaz(g.p["attributes"]["JOINTS_0"], J)
    g.yaz(g.p["attributes"]["WEIGHTS_0"], W)
    g.kaydet(arg[1])
    print(f"{arg[0].split('/')[-1]}: başa bağlanan {y.sum()} köşe ({yeni.sum()} ayrı)")


if __name__ == "__main__":
    main()
