#!/usr/bin/env python3
"""Kızıl Kanyon ve Kül Dağları'nın elle tarif edilen arazisi (kredisiz, yalnız numpy + scipy + pillow).

Çıktılar (iki tarafta AYNI dosya: istemci CRC ile denetler):
  server/data/arazi/<ad>.ada, client-godot/Harita/<ad>.ada   yükseklik, yürünmez yer, sıvı, yol uzaklığı, zemin tonu (ADA2)
  client-godot/Harita/<ad>_yontu.json                        nehir / lav örgüsü ve elle konan yapılar

Çalıştırma: python3 tools/meshy/arazi_yontu.py [kanyon|kul] [--onizle KLASÖR]

Nasıl çalışır: tarifte yollar (kıvrılan patikalar) ve meydanlar (yaratıkların ve yapıların durduğu düzlükler) yükseklikleriyle
yazılır. Yolların arası basamak basamak yükselen kaya masalarıyla dolar; yer yer basamak yumuşar, oradan yukarı çıkılır.
Nehir ve lav ırmağı yatağını oyar. Bütün yaratık yerlerinin girişten yürünerek ulaşılabildiği en sonda denetlenir.
Biçim (ADA2): "ADA2", uint32 N, float32 kare (2 m), (N+1)² uint16 yükseklik (ham/50 - 200 m), N² bayt (1: yürünmez, 2: lav, 4: sığ su),
(N+1)² bayt yola uzaklık (0,125 m), (N+1)² bayt zemin tonu (0..255; kanyonda yeşillik, külde yanık/kor).
"""
import json, math, os, struct, sys
import numpy as np
from scipy import ndimage as nd

KOK = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BOY, KARE = 820, 2.0
N = int(BOY / KARE)
V = N + 1
G = np.arange(V) * KARE
X, Z = np.meshgrid(G, G)            # [j (z), i (x)]


def gurultu(olcek, tohum, oct=3):
    """0..1 yumuşak gürültü; olcek: en iri dalganın boyu (m)."""
    r = np.random.default_rng(tohum)
    top, ag, amp = np.zeros((V, V)), 0.0, 1.0
    for _ in range(oct):
        n = int(BOY / olcek) + 5
        a = r.random((n, n))
        top += amp * nd.map_coordinates(a, [Z / olcek + 1.5, X / olcek + 1.5], order=3, mode="nearest")
        ag += amp
        amp *= 0.5
        olcek /= 2.03
    return np.clip(top / ag, 0, 1)


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def egri(pts, adim=1.5):
    """Noktalardan (x, z, ...) geçen yumuşak eğri (Catmull-Rom), eşit aralıklı."""
    p = np.asarray(pts, float)
    q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for i in range(1, len(q) - 2):
        n = max(2, int(np.hypot(*(q[i + 1] - q[i])[:2]) / adim))
        t = np.linspace(0, 1, n, endpoint=False)[:, None]
        a, b, c, d = q[i - 1], q[i], q[i + 1], q[i + 2]
        s = 0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t**2 + (3 * b - a - 3 * c + d) * t**3)
        lin = b + (c - b) * t
        s[:, 2:] = lin[:, 2:]              # yükseklik ve genişlik düz geçer (taşma yok)
        out.append(s)
    out.append(p[-1:])
    return np.vstack(out)


def en_yakin(c):
    """Eğriye uzaklık ve en yakın noktanın öbür değerleri (yükseklik, genişlik...)."""
    from scipy.spatial import cKDTree
    d, k = cKDTree(c[:, :2]).query(np.c_[X.ravel(), Z.ravel()])
    return d.reshape(V, V), k.reshape(V, V)


class Harita:
    def __init__(s, t):
        s.t = dict(t)
        s.kur()

    def kur(s):
        t = s.t
        th = t["tohum"]
        yollar = [egri(y) for y in t["yollar"]]
        # Yolun yüksekliği dönemeçlerde de yumuşak olsun.
        for y in yollar:
            y[:, 2] = nd.gaussian_filter1d(y[:, 2], 9, mode="nearest")
        # --- zeminin ana kotu: yol ve meydanların kotundan uzaklığa göre ağırlıklı ortalama
        pay, top = np.full((V, V), 1e-9), np.zeros((V, V))
        dyol = np.full((V, V), 1e6)
        yolkot = np.zeros((V, V))
        for y in yollar:
            d, k = en_yakin(y)
            h = y[k, 2]
            w = 1 / (d + 6) ** 2.6
            pay += w; top += w * h
            m = d < dyol
            yolkot[m] = h[m]
            dyol = np.minimum(dyol, d)
        dmey = np.full((V, V), 1e6)
        for (x, z, r, h, *_) in t["meydanlar"]:
            d = np.maximum(np.hypot(X - x, Z - z) - r, 0)
            w = 1.6 / (d + 6) ** 2.6
            pay += w; top += w * h
            dmey = np.minimum(dmey, d)
        ana = nd.gaussian_filter(top / pay, 4)
        # --- açık alan: yola ya da meydana yakın yer; ötesi basamak basamak yükselir
        n1, n2, n3 = gurultu(95, th + 1), gurultu(60, th + 2), gurultu(28, th + 3, 2)
        acik = np.minimum(dyol - t["koridor"], dmey - 12) + (n1 - 0.5) * 52 + (n3 - 0.5) * 9
        h = ana.copy()
        yumusak = ss(0.55, 0.68, n2)                          # 1: basamak değil yürünür yamaç
        s.duvar = np.zeros((V, V))
        for i, (bas, yuk) in enumerate(t["basamaklar"]):
            gen = 3.2 + yumusak * yuk * 2.4
            k = ss(bas - gen, bas + gen, acik + (n3 - 0.5) * 4)
            h += k * yuk * (0.75 + 0.5 * n1)
        # --- küçük tepeler, sırtlar
        d1, d2 = gurultu(46, th + 4, 2), gurultu(17, th + 5, 2)
        sakin = 0.30 + 0.70 * ss(3, 26, np.minimum(dyol, dmey + 6))
        h += ((d1 - 0.5) * t["dalga"] + (d2 - 0.5) * 1.5) * sakin
        if t.get("kum"):                                       # kumul: rüzgâra dik sırtlar
            for (x, z, r, b) in t["kum"]:
                m = 1 - ss(r * 0.5, r, np.hypot(X - x, Z - z))
                f = (X * 0.86 + Z * 0.5) / 21 + (n1 - 0.5) * 3.2
                h += m * b * (0.5 - 0.5 * np.cos(f * 2 * np.pi)) ** 1.6 * ss(2, 9, dyol)
        # --- kenar: haritayı çeviren kat kat duvar
        e = np.minimum(np.minimum(X, Z), np.minimum(BOY - X, BOY - Z)) + (n1 - 0.5) * 30 + (n3 - 0.5) * 8
        for (bas, yuk) in t["kenar"]:
            h += (1 - ss(bas - 5, bas + 5, e)) * yuk * (0.8 + 0.4 * n2)
        zirve = ss(26, 0, e)
        h += zirve * t["zirve"] * np.abs(2 * gurultu(70, th + 6, 4) - 1)
        # --- iniş çıkış: yol da meydan da onunla birlikte kalkıp iner; nehre ve lava yaklaştıkça söner
        uz = np.full((V, V), 1e6)
        for sv in t["sivilar"]:
            uz = np.minimum(uz, en_yakin(egri(sv["yol"]))[0])
        engebe = (gurultu(82, th + 9, 2) - 0.5) * t["engebe"] * ss(8, 60, uz)
        # --- meydanlar ve yollar
        for (x, z, r, hh, *_) in t["meydanlar"]:
            d = np.hypot(X - x, Z - z)
            k = 1 - ss(r * 0.72, r * 1.25 + 6, d)
            h = h * (1 - k) + (hh + (d1 - 0.5) * 2.6 + (d2 - 0.5) * 0.7) * k
        for (x, z, r, hh) in t.get("dikitler", []):            # tek kaya kütlesi (kuş kayası, iç masa)
            d = np.hypot(X - x, Z - z) + (n3 - 0.5) * 9
            h += (1 - ss(r - 4, r + 2, d)) * hh * (0.9 + 0.2 * d2)
        k = 1 - ss(3.2, 13, dyol)
        h = h * (1 - k) + yolkot * k + engebe
        # --- sıvılar
        s.sivi_kot = np.full((V, V), np.nan)
        s.dsivi = np.full((V, V), 1e6)
        lav = np.zeros((V, V), bool)
        akis = np.zeros((V, V, 2))
        for sv in t["sivilar"]:
            c = egri(sv["yol"])                               # x, z, kot, yarı en
            d, kk = en_yakin(c)
            kot, en = c[kk, 2], c[kk, 3] * (0.85 + 0.35 * n3)
            if sv.get("kuyu"):                                # nehir boyunca kendiliğinden genişleyen havuz
                for (x, z, r) in sv["kuyu"]:
                    g = np.hypot(X - x, Z - z)
                    en = np.maximum(en, np.where(d < r, r - g + d, 0))
            u = d - en                                         # < 0: sıvının içi
            kiyi = sv["kiyi"]
            yat = kot - sv["derin"] * ss(0, -min(6, 6), u) - 0.25
            band = 1 - ss(0, kiyi, u)
            hk = kot + 0.35 + (h - kot - 0.35) * ss(0, kiyi, u)
            hk = np.maximum(hk, kot + 0.35 * ss(9, 3, u) + (hk - kot) * ss(3, 9, u))   # kıyı sıvının altına inmesin (set)
            h = np.where(u < 0, yat, np.where(u < kiyi, hk, h))
            yakin = u < 7
            s.sivi_kot = np.where(yakin & (u < s.dsivi), kot, s.sivi_kot)
            s.dsivi = np.minimum(s.dsivi, u)
            tg = np.gradient(c[:, :2], axis=0); tg /= np.linalg.norm(tg, axis=1)[:, None] + 1e-9
            boyca = np.r_[0, np.cumsum(np.hypot(*np.diff(c[:, :2], axis=0).T))]
            tk = tg[kk]
            yan = (X - c[kk, 0]) * tk[..., 1] - (Z - c[kk, 1]) * tk[..., 0]
            # ırmak boyunca yol, ortasından yana uzaklık; gölcükte düz koordinat
            akis[yakin] = (np.dstack([boyca[kk], np.sign(yan) * d]) if boyca[-1] > 60 else np.dstack([X, Z]))[yakin]
            if sv["tur"] == "lav":
                lav |= u < 0.8
        # köprüler: yol sıvının üstünden toprak set olarak geçer
        for (x, z, r, kot) in t.get("gecitler", []):
            k = (1 - ss(r, r + 5, np.hypot(X - x, Z - z))) * (1 - ss(4.2, 8.5, dyol))
            h = h * (1 - k) + np.maximum(h, (yolkot if kot is None else kot) + engebe) * k
            lav &= ~(k > 0.35)
        t["yapilar"] = s.yapi_yerleri(h, dyol)
        s.h = np.round((h + 200) * 50) / 50 - 200
        s.dyol, s.akis, s.dmey = dyol, akis, dmey
        # --- yürünmez kareler
        hs = s.h
        lim = 2.0
        a, b, c, e4 = hs[:-1, :-1], hs[:-1, 1:], hs[1:, :-1], hs[1:, 1:]
        dik = (abs(a - b) > lim) | (abs(c - e4) > lim) | (abs(a - c) > lim) | (abs(b - e4) > lim)
        lk = lav[:-1, :-1] | lav[1:, 1:] | lav[:-1, 1:] | lav[1:, :-1]
        s.lavk = lk
        su = np.nan_to_num(s.sivi_kot, nan=-1e3) - 0.15 > hs if t["sivilar"][0]["tur"] == "su" else np.zeros((V, V), bool)
        s.suk = su[:-1, :-1] & su[1:, 1:]
        eng = np.zeros((N, N), bool)
        kx, kz = np.meshgrid((np.arange(N) + 0.5) * KARE, (np.arange(N) + 0.5) * KARE)
        for y in t["yapilar"]:
            for (ox, oz, r) in y.get("engel", []):
                an = math.radians(y["yon"])
                px = y["x"] + ox * math.cos(an) + oz * math.sin(an)
                pz = y["z"] - ox * math.sin(an) + oz * math.cos(an)
                eng |= np.hypot(kx - px, kz - pz) < r
        kapali = dik | lk | eng
        # Girişten ulaşılamayan yer de kapalı sayılır (masaların tepesi): oyuncu ve yaratık orada kalmaz.
        et, _ = nd.label(~kapali)
        gx, gz = t["giris"]
        ana_e = et[int(gz / KARE), int(gx / KARE)]
        assert ana_e > 0, "giriş kapalı"
        s.yurunur = et == ana_e
        s.dik = dik
        # --- zemin tonu
        s.ton = t["ton"](s, n1, n3)

    def yapi_yerleri(s, h, dyol):
        """Kayaya yaslanan yapının yerini bulur, yolun üstüne düşeni atar."""
        egim = np.hypot(np.gradient(h, KARE, axis=1), np.gradient(h, KARE, axis=0))
        out = []
        for y in s.t["yapilar"]:
            y = dict(y)
            ic, don, yoldan = y.pop("ic", 0), y.pop("don", 0), y.pop("yoldan", 0)
            if "yasla" in y:
                cx, cz, aci = y.pop("yasla")
                sn, cs = math.sin(math.radians(aci)), math.cos(math.radians(aci))
                m = next((m for m in np.arange(8, 70, 1.0) if egim[round((cz + cs * m) / KARE), round((cx + sn * m) / KARE)] > 0.8), None)
                assert m is not None, f"yaslanacak kaya yok: {y}"
                y["x"], y["z"], y["yon"] = round(float(cx + sn * (m + ic)), 1), round(float(cz + cs * (m + ic)), 1), (aci + 180 + don) % 360
            if dyol[round(y["z"] / KARE), round(y["x"] / KARE)] >= yoldan:
                out.append(y)
        return out

    def denetle(s, noktalar):
        kotu = []
        for (ad, x, z, r) in noktalar:
            k = [(x + rr * math.cos(a), z + rr * math.sin(a)) for rr in np.arange(0, r + .1, 4) for a in np.arange(16) * math.pi / 8]
            ok = sum(bool(s.yurunur[int(q / KARE), int(p / KARE)]) for p, q in k) / len(k)
            if ok < 0.8:
                kotu.append(f"  {ad} ({x},{z}) %{ok*100:.0f} yürünür")
        return kotu

    def yaz(s, ad):
        ham = np.round((s.h + 200) * 50).astype("<u2")
        mask = (~s.yurunur).astype(np.uint8) | (s.lavk.astype(np.uint8) << 1) | (s.suk.astype(np.uint8) << 2)
        yol = np.clip(np.round(s.dyol / 0.125), 0, 255).astype(np.uint8)
        ton = np.clip(np.round(s.ton * 255), 0, 255).astype(np.uint8)
        b = b"ADA2" + struct.pack("<If", N, KARE) + ham.tobytes() + mask.tobytes() + yol.tobytes() + ton.tobytes()
        for k in ("server/data/arazi", "client-godot/Harita"):
            open(os.path.join(KOK, k, ad + ".ada"), "wb").write(b)
        o = {"_aciklama": "tools/meshy/arazi_yontu.py üretir; elle değiştirme.", "sivi": s.sivi_orgu(),
             "yapilar": [{k: v for k, v in y.items() if k != "engel"} for y in s.t["yapilar"]]}
        json.dump(o, open(os.path.join(KOK, "client-godot/Harita", ad + "_yontu.json"), "w"), ensure_ascii=False, separators=(",", ":"))

    def sivi_orgu(s):
        """Sıvının yüzeyi: 4 m'lik kareler; köşede x, y, z, derinlik, ırmak boyunca yol, ortasından uzaklık (m). Kıyıyı zemin keser."""
        H, K = s.h[::2, ::2], s.sivi_kot[::2, ::2]
        U = s.dsivi[::2, ::2]
        m, n = H.shape
        var = ~np.isnan(K) & (U < 4.5)
        # kare: köşelerinden biri sıvının altında kalıyorsa
        alt = np.nan_to_num(K, nan=-1e3) + 0.02 > H
        q = var[:-1, :-1] & var[1:, 1:] & var[1:, :-1] & var[:-1, 1:] & (alt[:-1, :-1] | alt[1:, 1:] | alt[1:, :-1] | alt[:-1, 1:])
        no, kose, idx = {}, [], []
        def k(i, j):
            if (i, j) not in no:
                no[i, j] = len(kose) // 6
                f = s.akis[j * 2, i * 2]
                kose.extend([int(i) * 4, round(float(K[j, i]), 2), int(j) * 4, round(float(np.clip(K[j, i] - H[j, i], -1, 3)), 2), round(float(f[0]), 1), round(float(f[1]), 1)])
            return no[i, j]
        for j, i in zip(*np.nonzero(q)):
            a, b, c, d = k(i, j), k(i + 1, j), k(i, j + 1), k(i + 1, j + 1)
            idx += [a, b, c, b, d, c]
        return {"tur": s.t["sivilar"][0]["tur"] if s.t["sivilar"] else "su", "kose": kose, "idx": idx}

    def onizle(s, yol, noktalar):
        from PIL import Image, ImageDraw
        gy, gx = np.gradient(s.h, KARE)
        nn = np.dstack([-gx, np.ones_like(gx), -gy]); nn /= np.linalg.norm(nn, axis=2)[..., None]
        isik = np.clip(nn @ np.array([-.55, .7, -.45]), 0, 1)
        t = np.clip((s.h + 5) / 70, 0, 1)
        c = np.dstack([90 + 130 * t, 70 + 90 * t, 50 + 60 * t]) * (0.4 + 0.9 * isik)[..., None]
        c[s.dyol < 3] = [230, 210, 160]
        c[(s.sivi_kot + 0.02 > s.h) & (s.dsivi < 5)] = [255, 90, 20] if s.t["sivilar"][0]["tur"] == "lav" else [40, 170, 180]
        km = np.zeros((V, V), bool); km[:N, :N] = ~s.yurunur
        c[km] = c[km] * 0.62 + np.array([60, 10, 20])
        im = Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)[::-1]).resize((V * 3, V * 3))
        d = ImageDraw.Draw(im)
        P = lambda x, z: (x * 1.5, (BOY - z) * 1.5)
        for (ad, x, z, r) in noktalar:
            p = P(x, z); d.ellipse([p[0] - r * 1.5, p[1] - r * 1.5, p[0] + r * 1.5, p[1] + r * 1.5], outline=(80, 160, 255), width=2)
            d.text((p[0] - 18, p[1] - 5), ad[:9], fill=(255, 255, 255))
        for y in s.t["yapilar"]:
            p = P(y["x"], y["z"]); d.rectangle([p[0] - 2, p[1] - 2, p[0] + 2, p[1] + 2], fill=(90, 255, 90))
        im.save(yol, quality=90)


if __name__ == "__main__":
    import arazi_tarif
    from arazi_tarif import HARITALAR, bolgeler
    sec = [a for a in sys.argv[1:] if a in HARITALAR] or list(HARITALAR)
    onz = sys.argv[sys.argv.index("--onizle") + 1] if "--onizle" in sys.argv else None
    hata = False
    for ad in sec:
        h = Harita(HARITALAR[ad])
        nk = bolgeler(KOK, ad)
        kotu = h.denetle(nk)
        print(f"{ad}: en yüksek {h.h.max():.0f} m, en alçak {h.h.min():.1f} m, yürünür %{h.yurunur.mean()*100:.0f}, yaratık yeri {len(nk)}, sorunlu {len(kotu)}")
        print("\n".join(kotu))
        hata |= bool(kotu)
        h.yaz(ad)
        if onz:
            h.onizle(os.path.join(onz, ad + ".jpg"), nk)
    sys.exit(hata)
