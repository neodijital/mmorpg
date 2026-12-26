// Gün döngüsü: oyunda bir gün gerçek 60 dakikadır; 34 dakika gündüz, 6 dakika gün batımı, 14 dakika gece, 6 dakika gün
// doğumu. Saat sunucunun saatinden (SunucuSaati) hesaplanır: herkes aynı anda aynı göğü görür, sunucuya ek paket yok.
// Bölgenin kendi görünüşü (Stil/bolge_paletleri.json) gündüzün değeridir; burada yalnız günün saatine ve havaya
// (HavaDurumu.cs) göre güneş, gök, sis ve ortam ışığı değişir. Etkinlik haritalarında (Er Meydanı, Düello, Jungle, kale
// savaşı, zindan) saat işlemez: paletinde "saat": 1 yazan bölgede işler.
//
// Telefon için: ek çizim yok. Işık ve sis saniyede dört kez, gökyüzü (ortam ışığı ve yansıma ondan hesaplanır) iki
// saniyede bir ve yalnız gerçekten değişince yazılır (StilOrtam).

using Godot;
using Mmo.Net;

public static class GunDongusu
{
    public const long GunMs = 3_600_000;

    /// Doluysa saat buna sabitlenir (görüntü denemeleri, --saat=21.5).
    public static float? SabitSaat;

    /// Gerçek saat başı oyunda gece yarısıdır: her saat başı atılan havai fişekler (HavaiFisek.cs) gece göğünde görünür.
    const long KaymaMs = 47 * 60_000;

    /// Günün dakikası (gerçek dakika) → oyunun saati.
    static readonly (float dk, float saat)[] Eslem = { (0f, 7f), (34f, 18f), (40f, 20f), (54f, 29f), (60f, 31f) };

    /// Oyunun saati (0..24).
    public static float Saat()
    {
        if (SabitSaat is { } s) return s;
        float dk = ((SunucuSaati.SimdiMs + KaymaMs) % GunMs) / 60000f;
        for (int i = 1; i < Eslem.Length; i++)
            if (dk <= Eslem[i].dk)
            {
                var (a, b) = (Eslem[i - 1], Eslem[i]);
                return Mathf.Lerp(a.saat, b.saat, (dk - a.dk) / (b.dk - a.dk)) % 24f;
            }
        return 7f;
    }

    /// 0 gündüz .. 1 gece.
    public static float Gece(float h) => h > 12f ? Yumusak(18.9f, 20.3f, h) : 1f - Yumusak(4.3f, 5.8f, h);

    /// Gün batımı ve doğumunun kızıllığı (0..1).
    public static float Altin(float h) => h > 12f
        ? Yumusak(16.8f, 18.5f, h) * (1f - Yumusak(19.1f, 20.1f, h))
        : Yumusak(4.9f, 5.9f, h) * (1f - Yumusak(6.6f, 8.2f, h));

    static float Yumusak(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    static Color Lin(string hex) => new Color(hex).SrgbToLinear();
    static readonly Color GunesAltin = Lin("#ffa868"), UfukAltin = Lin("#f0a070"), SisAltin = Lin("#cf9276"), OrtamAltin = Lin("#cdb0ac"),
        AyIsigi = Lin("#a4bcff"), UfukGece = Lin("#22345c"), SisGece = Lin("#1d2c4c"), OrtamGece = Lin("#7288c8"), OrtamAltGece = Lin("#1c2540"),
        UfukYagmur = Lin("#7d8890"), SisYagmur = Lin("#76828a"), GunesYagmur = Lin("#cfd8e0"),
        SisKum = Lin("#c79a68"), SisKul = Lin("#5f534d");

    /// Günün saati ve hava uygulanmış görünüş. p: bölgenin gündüz paleti.
    public static BolgePaleti Uygula(in BolgePaleti p, float h, in HavaDurumu.Durum hava, out GokHali gok)
    {
        var r = p;
        gok = new GokHali { AyYon = Yon(14f, p.GunesYon + 195f) };
        float isler = p.Saat;
        float gece = Gece(h) * isler, altin = Altin(h) * isler;
        gok.Gece = gece;

        // Güneş: sabah alçak, öğlen bölgenin yüksekliğinin biraz üstünde, akşam ufka iner; sonra yerini aya bırakır.
        bool ay = isler > 0.5f && (h >= 19.4f || h < 5.35f);
        float e0 = p.GunesYukseklik, yuk;
        if (h >= 7f && h <= 18f) yuk = Mathf.Lerp(e0 * 0.7f, e0 + 6f, Mathf.Sin(Mathf.Pi * (h - 7f) / 11f));
        else if (h > 18f) yuk = Mathf.Lerp(e0 * 0.7f, 9f, Mathf.Min(1f, (h - 18f) / 1.4f));
        else yuk = Mathf.Lerp(9f, e0 * 0.7f, Mathf.Clamp((h - 5.35f) / 1.65f, 0f, 1f));
        gok.GunesYon = Yon(Mathf.Lerp(e0, yuk, isler), p.GunesYon);
        r.GunesYukseklik = Mathf.Lerp(e0, ay ? 38f : yuk, isler);
        if (ay) r.GunesYon = p.GunesYon + 195f;
        float gunesPay = h > 12f ? 1f - Yumusak(18.6f, 19.35f, h) : Yumusak(5.4f, 6.3f, h);
        float ayPay = h > 12f ? Yumusak(19.45f, 20.4f, h) : 1f - Yumusak(4.4f, 5.3f, h);
        if (ay)
        {
            r.Gunes = AyIsigi;
            r.GunesGuc = Mathf.Max(0.02f, 1.55f * ayPay);
        }
        else
        {
            r.Gunes = p.Gunes.Lerp(GunesAltin, altin * 0.85f);
            r.GunesGuc = p.GunesGuc * Mathf.Lerp(1f, Mathf.Max(0.01f, gunesPay), isler);
        }

        r.Ufuk = p.Ufuk.Lerp(UfukAltin, altin * 0.7f).Lerp(UfukGece * 0.92f + p.Ufuk * 0.03f, gece);
        r.Sis = p.Sis.Lerp(SisAltin, altin * 0.6f).Lerp(SisGece * 0.90f + p.Sis * 0.04f, gece);
        r.SisYogunluk = p.SisYogunluk * (1f + 0.25f * altin);
        r.Ortam = p.Ortam.Lerp(OrtamAltin, altin * 0.6f).Lerp(OrtamGece, gece);
        r.OrtamAlt = p.OrtamAlt.Lerp(OrtamAltGece, gece * 0.85f);
        r.OrtamGok = Mathf.Lerp(p.OrtamGok, 0.25f, Mathf.Max(gece, altin * 0.5f));
        // Güneş inmiş, ay daha yükselmemişken (ve tersi) yön ışığı yoktur: o aralıkta yeri gökyüzü aydınlatır.
        float bosluk = isler * (1f - Mathf.Max(gunesPay, ayPay));
        r.OrtamGuc = Mathf.Lerp(p.OrtamGuc, 1.10f, gece) * (1f + 0.2f * altin + 2.2f * bosluk);
        r.Doygunluk = p.Doygunluk * (1f - 0.14f * gece);
        r.GokPus = Mathf.Lerp(p.GokPus, Mathf.Min(p.GokPus, 0.35f), gece);
        r.SisGunes = Mathf.Max(0.02f, p.SisGunes * (1f + altin) * (1f - 0.8f * gece));
        r.Huzme = p.Huzme * (1f - 0.65f * gece);
        gok.Altin = altin;

        // Hava: yağmurda gök kapanır, güneş söner, uzak yerler pusa girer; kum ve kül fırtınasında hava kendi rengine boyanır.
        float y = hava.Siddet;
        if (y > 0f)
        {
            bool yagmur = hava.Yagmurlu;
            float koyu = 1f - 0.86f * gece;   // gece fırtınası da gece renginde kalır
            var sis = (yagmur ? SisYagmur * (hava.Tur == HavaDurumu.Turu.Firtina ? 0.50f : 0.72f) : hava.Tur == HavaDurumu.Turu.Kum ? SisKum : SisKul) * koyu;
            var ufuk = (yagmur ? UfukYagmur * (hava.Tur == HavaDurumu.Turu.Firtina ? 0.50f : 0.72f) : sis) * (yagmur ? koyu : 1f);
            r.Sis = r.Sis.Lerp(sis, y * 0.85f);
            r.Ufuk = r.Ufuk.Lerp(ufuk, y * 0.85f);
            r.SisYogunluk += y * (yagmur ? 0.0030f : 0.0095f);
            r.GokPus = Mathf.Lerp(r.GokPus, 0.9f, y * 0.8f);
            r.GokDoygunluk *= 1f - 0.85f * y;
            r.GokGuc *= 1f - (hava.Tur == HavaDurumu.Turu.Firtina ? 0.5f : 0.3f) * y;
            r.GunesGuc *= 1f - (yagmur ? 0.72f : 0.5f) * y;
            if (yagmur && !ay) r.Gunes = r.Gunes.Lerp(GunesYagmur, y * 0.8f);
            r.OrtamGuc *= 1f + 0.12f * y;
            r.Doygunluk *= 1f - 0.12f * y;
            r.Bulut *= 1f - y;
            r.Huzme *= 1f - y;
            gok.Altin *= 1f - 0.7f * y;
        }
        gok.Kapali = y;
        gok.Gokkusagi = hava.Gokkusagi * isler * (1f - gece) * (1f - altin * 0.6f);
        return r;
    }

    static Vector3 Yon(float yukseklik, float yon) => Basis.FromEuler(new Vector3(-Mathf.DegToRad(yukseklik), Mathf.DegToRad(yon), 0)).Z;

    /// Gökyüzü gölgelendiricisinin paletten gelmeyen değerleri.
    public struct GokHali
    {
        public float Gece, Altin, Gokkusagi, Kapali;
        public Vector3 GunesYon, AyYon;

        public readonly bool Yakin(in GokHali o) => Mathf.Abs(Gece - o.Gece) + Mathf.Abs(Altin - o.Altin) + Mathf.Abs(Gokkusagi - o.Gokkusagi)
            + Mathf.Abs(Kapali - o.Kapali) < 0.004f && (Gece >= 1f || GunesYon.DistanceSquaredTo(o.GunesYon) < 0.0006f);
    }
}
