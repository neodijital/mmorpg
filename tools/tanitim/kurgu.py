"""Çekim karelerinden tanıtım videosu kurar: kesmeler, yazılar, kapanış kartı, müzik ve efekt sesleri.

  python3 tools/tanitim/kurgu.py KARELER CIKTI [dunya savas ana]   # KARELER: içinde <cekim>/k_00000.jpg olan klasör
  --kare=2.5,7   yalnız o saniyelerin karelerini png yazar (yazı ve kadraj denemesi)
Gerekenler: ffmpeg, numpy, scipy, pillow. Ayrıntı OKU.md."""
import glob, os, subprocess, sys, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import ses

EN, BOY, FPS = 1920, 1080, 30
YOL = os.path.dirname(os.path.abspath(__file__))
ALTIN, ACIK, KOYU = (219, 160, 56), (250, 226, 164), (150, 92, 24)

# plan: (çekim, başlangıç sn, süre sn). yazi: (metin, giriş, çıkış, "alt" | "orta"). parlama: beyaz çakma anları.
VIDEO = {
    "dunya": dict(
        ad="diyarlar-15sn-dunya", sure=15.0, vurus=.5, son=11.5,
        plan=[("kale", .2, 3.5), ("orman", .3, 2.0), ("bataklik", .3, 2.0), ("kanyon", .2, 2.5), ("lav", .1, 1.5)],
        yazi=[("Çayırlar", .7, 3.2, "alt"), ("Fısıldayan Orman", 3.75, 5.3, "alt"), ("Sisli Bataklık", 5.75, 7.3, "alt"),
              ("Kızıl Kanyon", 7.75, 9.8, "alt"), ("Kül Dağları", 10.2, 11.4, "alt")],
        slogan="Diyarını keşfet.",
        muzik=[(0, "Dm", .3), (3.5, "Bb", .55), (5.5, "F", .65), (7.5, "C", .8), (9.5, "Gm", .95), (10.5, "A", 1)], yuksel=(9.5, 11.5)),
    "savas": dict(
        ad="diyarlar-15sn-savas", sure=15.0, vurus=.5, son=12.0,
        plan=[("parti", .2, 2.5), ("savasci", .2, 2.0), ("okcu", .1, 1.5), ("buyucu", .5, 2.0), ("saglikci", .3, 1.5), ("ejder_savas", 2.0, 2.5)],
        yazi=[("Dört sınıf", .5, 2.3, "alt"), ("Savaşçı", 2.6, 4.3, "alt"), ("Çevik", 4.6, 5.9, "alt"), ("Büyücü", 6.1, 7.8, "alt"), ("Sağlıkçı", 8.1, 9.4, "alt")],
        slogan="Sınıfını seç. Savaşa katıl.",
        muzik=[(0, "Dm", .45), (2.5, "Dm", .85), (4.5, "Bb", .85), (6.0, "F", .9), (8.0, "C", .9), (9.5, "Gm", 1), (11.0, "A", 1)], yuksel=(10.0, 12.0)),
    "ana": dict(
        ad="diyarlar-30sn-ana-fragman", sure=30.0, vurus=.5, son=26.5,
        plan=[("kale", .2, 3.0), ("orman", .4, 1.5), ("bataklik", .5, 1.5), ("kanyon", .4, 1.5), ("iblis", 0, 2.0), ("suvari", .2, 2.5), ("parti", .8, 1.5),
              ("savasci", .3, 1.5), ("okcu", .2, 1.0), ("buyucu", .8, 1.5), ("pvp", 1.6, 2.5), ("ejder", 1.1, 2.5), ("ejder_savas", 2.0, 2.5), ("son", 1.4, 1.5)],
        yazi=[("Büyük bir dünya", .7, 2.8, "alt"), ("Karanlık yürüyor", 7.8, 9.3, "alt"), ("Yol arkadaşlarını topla", 9.8, 12.8, "alt"),
              ("Gücünü göster", 13.3, 16.8, "alt"), ("Meydan senin", 17.4, 19.3, "alt"), ("Ejderhayla yüzleş", 22.3, 24.6, "alt")],
        slogan="Diyarını seç. Savaşa katıl.",
        muzik=[(0, "Dm", .25), (3.0, "Bb", .5), (4.5, "F", .5), (6.0, "C", .55), (7.5, "Dm", .7), (9.5, "Bb", .75), (12.0, "F", .75), (13.5, "C", .9),
               (15.0, "Dm", .9), (17.5, "Bb", 1), (20.0, "A", .1), (22.5, "Dm", 1), (24.0, "Bb", 1), (25.0, "A", 1)], yuksel=(24.5, 26.5)),
}


def yumusak(u): u = min(max(u, 0), 1); return u * u * (3 - 2 * u)


def font(boy, kalin=700):
    f = ImageFont.truetype(YOL + "/font/Cinzel.ttf", boy); f.set_variation_by_axes([kalin]); return f


def buyuk(s): return s.replace("i", "İ").replace("ı", "I").upper()


def harfler(metin, f, aralik):
    """Harf aralıklı, altın geçişli ve gölgeli yazı katmanı (RGBA)."""
    en = sum(f.getlength(c) + aralik for c in metin) - aralik; ust, alt = f.getmetrics(); p = 60
    w, h = int(en) + 2 * p, ust + alt + 2 * p
    m = Image.new("L", (w, h)); d = ImageDraw.Draw(m); x = p
    for c in metin: d.text((x, p), c, font=f, fill=255); x += f.getlength(c) + aralik
    y0, y1 = m.getbbox()[1], m.getbbox()[3]
    v = np.clip((np.arange(h) - y0) / max(y1 - y0, 1), 0, 1)[:, None]
    renk = np.where(v < .5, np.array(ACIK) + (np.array((255, 246, 214)) - ACIK) * (1 - v * 2), np.array(ACIK) + (np.array(ALTIN) - ACIK) * (v * 2 - 1))
    g = Image.fromarray(np.repeat(renk[:, None, :].astype(np.uint8), w, 1))
    s = Image.new("RGBA", (w, h)); golge = m.filter(ImageFilter.GaussianBlur(9)).point(lambda a: min(255, int(a * 1.5)))
    s.paste((8, 6, 10, 235), (0, 0), golge); s.paste((0, 0, 0, 255), (0, 3), m)
    g.putalpha(m); s.alpha_composite(g); return s


def alt_yazi(metin):
    s = harfler(buyuk(metin), font(74), 14); w, h = s.size
    d = ImageDraw.Draw(s); y = h - 34; o = w // 2   # altında ince çizgi ve ortasında elmas
    for i in range(210):
        a = int(230 * (1 - i / 210)); d.line([(o - 18 - i, y), (o - 18 - i, y + 2)], fill=ALTIN + (a,)); d.line([(o + 18 + i, y), (o + 18 + i, y + 2)], fill=ALTIN + (a,))
    d.polygon([(o, y - 8), (o + 8, y), (o, y + 9), (o - 8, y)], fill=ALTIN + (255,)); return s


def soluk(im, a):
    if a >= .995: return im
    k = im.copy(); k.putalpha(im.getchannel("A").point(lambda v: int(v * a))); return k


def olcekle(im, k): return im if abs(k - 1) < 1e-3 else im.resize((int(im.width * k), int(im.height * k)), Image.BILINEAR)


class Kapanis:
    """Logo kartı: son karenin bulanık, karartılmış hâli üstünde elmas, DİYARLAR ve slogan."""
    def __init__(self, son_kare, slogan):
        z = son_kare.resize((EN // 8, BOY // 8)).filter(ImageFilter.GaussianBlur(5)).resize((EN, BOY), Image.BICUBIC)
        yy, xx = np.mgrid[0:BOY, 0:EN]; u = np.sqrt(((xx - EN / 2) / (EN * .62)) ** 2 + ((yy - BOY * .47) / (BOY * .7)) ** 2)
        k = (.42 * np.clip(1 - u, 0, 1) + .06)[..., None]
        self.zemin = Image.fromarray((np.asarray(z) * k + np.array((14, 12, 20)) * (1 - k)).clip(0, 255).astype(np.uint8))
        S = 4; e = Image.new("RGBA", (260 * S, 300 * S)); d = ImageDraw.Draw(e)   # icon.svg'deki elmas
        def p(l): return [((x - 64) * 2.6 * S + 130 * S, (y - 64) * 2.6 * S + 150 * S) for x, y in l]
        d.polygon(p([(64, 18), (98, 52), (64, 110), (30, 52)]), fill=ALTIN + (255,)); d.polygon(p([(64, 30), (86, 52), (64, 92), (42, 52)]), fill=(244, 212, 138, 255))
        e = e.resize((260, 300), Image.LANCZOS)
        hale = Image.new("RGBA", (760, 760)); r = np.sqrt(((np.mgrid[0:760, 0:760] - 380) ** 2).sum(0)) / 380
        a = (np.clip(1 - r, 0, 1) ** 2.4 * 150).astype(np.uint8); hale = Image.fromarray(np.dstack([np.full_like(a, c) for c in (255, 176, 70)] + [a]))
        self.elmas, self.hale = e, hale
        self.ad = harfler("DİYARLAR", font(196, 800), 26); self.slogan = harfler(buyuk(slogan), font(46, 600), 8)
        rng = np.random.default_rng(3); self.kor = [(rng.uniform(0, EN), rng.uniform(0, BOY), rng.uniform(30, 110), rng.uniform(0, 6), int(rng.integers(2, 5))) for _ in range(70)]
        nokta = np.sqrt(((np.mgrid[0:28, 0:28] - 13.5) ** 2).sum(0)); self.nokta = [Image.fromarray(np.dstack([np.full((28, 28), c, np.uint8) for c in (255, 150, 60)] + [(np.clip(1 - nokta / (4 + 2.5 * i), 0, 1) ** 1.5 * 230).astype(np.uint8)])) for i in range(5)]

    def ciz(self, t, sure):
        k = self.zemin.convert("RGBA"); o = EN // 2
        for x, y, v, f, b in self.kor:
            yy = (y - v * t) % (BOY + 40) - 20; k.alpha_composite(soluk(self.nokta[b], .55 + .45 * np.sin(5 * t + f)), (int(x + 14 * np.sin(1.3 * t + f)) % (EN - 28), int(max(yy, 0))))
        a = yumusak(t / .35); b = 1 + .25 * (1 - yumusak(t / .5)) + .012 * t
        def orta(im, y, a): k.alpha_composite(soluk(im, a), (o - im.width // 2, int(y - im.height / 2)))
        orta(self.hale, 330, a * (.85 + .15 * np.sin(3 * t))); orta(olcekle(self.elmas, b), 330, a)
        ad = olcekle(self.ad, 1 + .10 * (1 - yumusak(t / .6)) + .010 * t); orta(ad, 610, yumusak((t - .05) / .4))
        u = (t - .7) / .9   # yazının üstünden geçen ışık
        if 0 < u < 1:
            x = np.arange(ad.width)[None, :] - np.arange(ad.height)[:, None] * -.4 - u * (ad.width + 200)
            g = np.clip(1 - np.abs(x) / 90, 0, 1) * np.asarray(ad.convert("RGB")).max(2).__gt__(120) * (np.asarray(ad)[..., 3] / 255)
            orta(Image.fromarray(np.dstack([np.full(g.shape, 255, np.uint8)] * 3 + [(g * 210).astype(np.uint8)])), 610, 1)
        orta(self.slogan, 770, yumusak((t - .75) / .5))
        return k.convert("RGB")


def kur(v, kareler, cikti, yalniz=None):
    n = round(v["sure"] * FPS); sira = []; bas = 0.0; kesme = []
    for c, ic, sn in v["plan"]:
        ilk = round(bas * FPS); adet = round((bas + sn) * FPS) - ilk; k0 = round(ic * FPS)
        d = sorted(glob.glob(f"{kareler}/{c}/k_*.jpg")); assert len(d) >= k0 + adet, f"{c}: {len(d)} kare var, {k0 + adet} gerek"
        sira += d[k0:k0 + adet]; kesme.append(ilk); bas += sn
    assert abs(bas - v["son"]) < 1e-6, (v["ad"], bas)
    yazilar = [(alt_yazi(m), g, c) for m, g, c, _ in v["yazi"]]; kap = Kapanis(Image.open(sira[-1]).convert("RGB"), v["slogan"]); beyaz = Image.new("RGB", (EN, BOY), (255, 240, 214)); siyah = Image.new("RGB", (EN, BOY))

    def kare(i):
        t = i / FPS; K = len(sira)
        if i < K:
            im = Image.open(sira[i]).convert("RGB")
            for s, g, c in yazilar:
                if g <= t < c:
                    a = yumusak((t - g) / .25) * yumusak((c - t) / .2); s2 = olcekle(s, 1 + .035 * (t - g))
                    im.paste(s2.convert("RGB"), (EN // 2 - s2.width // 2, 905 - s2.height // 2), soluk(s2, a).getchannel("A"))
            son = max(k for k in kesme if k <= i)
            if son and i - son < 3: im = Image.blend(im, beyaz, (.38, .2, .08)[i - son])   # kesmede kısa ışık
            if t < .5: im = Image.blend(siyah, im, yumusak(t / .5))
        else:
            im = kap.ciz((i - K) / FPS, (n - K) / FPS); j = i - K
            if j < 8: im = Image.blend(im, beyaz, .85 * (1 - j / 8) ** 2)
            if n - i <= 10: im = Image.blend(siyah, im, (n - i - 1) / 10)
        return im

    os.makedirs(cikti, exist_ok=True)
    if yalniz:
        for t in yalniz: kare(int(t * FPS)).save(f"{cikti}/{v['ad']}_{t:05.2f}.png")
        return
    wav = f"{cikti}/{v['ad']}.wav"; sesi_yap(v, kareler, wav)
    yol = f"{cikti}/{v['ad']}.mp4"
    p = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{EN}x{BOY}", "-r", str(FPS), "-i", "-", "-i", wav,
        "-vf", "unsharp=5:5:0.35,eq=contrast=1.04:saturation=1.08:gamma=1.06,vignette=angle=0.32,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
        "-c:v", "libx264", "-preset", "fast", "-crf", "17", "-maxrate", "24M", "-bufsize", "48M", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
        "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", "-shortest", yol], stdin=subprocess.PIPE)
    for i in range(n): p.stdin.write(kare(i).tobytes())
    p.stdin.close(); assert p.wait() == 0; os.remove(wav); print(yol, flush=True)


def sesi_yap(v, kareler, wav):
    m = ses.Miks(v["sure"]); ses.muzik(m, v["muzik"], v["vurus"], v["son"]); ses.yukselis(m, *v["yuksel"]); ses.final(m, v["son"])
    f = ses.Miks(v["sure"]); bas = 0.0; hazir = {}
    for i, (c, ic, sn) in enumerate(v["plan"]):
        if i: m.koy(ses.davul(1.1), bas, .45, 0, .4); f.koy(ses.islik(.45, 300, 2600, .8, .8), bas - .36, .22, 0, .3)
        son = {}
        for satir in open(f"{kareler}/{c}/sesler.csv"):
            t, ad, g = satir.strip().split(","); t, g = float(t), float(g)
            if not ic - .25 <= t < ic + sn - .05 or t - son.get(ad, -9) < .07: continue   # aynı anda üst üste binen aynı ses bir kez
            son[ad] = t
            if ad not in hazir: hazir[ad] = [ses.EFEKT[ad][0]() for _ in range(3 if ad in ("kilic", "savurma", "yay", "ok_isabet") else 1)]
            y = hazir[ad][int(t * 97) % len(hazir[ad])]; kes = ses._n(max(bas + sn - (bas + t - ic) + .7, .2)); y = y[:kes].copy()
            q = min(ses._n(.6), len(y)); y[-q:] *= np.linspace(1, 0, q)   # sonraki çekime uzun taşmasın
            f.koy(y, bas + max(t - ic, 0), ses.EFEKT[ad][1] * min(g, 1.2), .5 * np.sin(t * 13), .3)
        bas += sn
    a, b = m.bitir(), f.bitir(); a *= .16 / np.sqrt((a ** 2).mean()); b *= .8 / max(np.percentile(np.abs(b), 99.8), 1e-6) * .75
    y = ses.usta(a + b)
    with wave.open(wav, "wb") as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(ses.SR); w.writeframes((y * 32767).astype("<i2").tobytes())


if __name__ == "__main__":
    ar = [a for a in sys.argv[1:] if not a.startswith("--")]; kare = next((a[7:] for a in sys.argv if a.startswith("--kare=")), None)
    for ad in ar[2:] or VIDEO: kur(VIDEO[ad], ar[0], ar[1], [float(x) for x in kare.split(",")] if kare else None)
