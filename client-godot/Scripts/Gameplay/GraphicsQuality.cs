// Grafik kalitesi (Menü → Ayarlar). Her kademenin bütün değerleri tek tabloda (Profiller); görsel sistemler değerlerini
// buradan okur ve kademe değişince Apply hepsini günceller. Telefonun ısınması/pil tüketimi için asıl yük 3D çizim:
//   - Kare hızı, 3D çözünürlük (arayüz her zaman tam çözünürlükte), MSAA.
//   - Güneş gölgesi (parça sayısı, mesafe, gölge dokusu).
//   - Ortak toon stilinin ağır kısımları (kenar parlaklığı, palet çekme; Stil.cs), efekt parçacıkları (ElementFx.cs).
//   - Süslerin (Nature.cs) ve ortam kümelerinin (Kumeler.cs) görünme mesafesi; kümelerin küçük eşyaları ve gölgesi.
//   - Sis (Stil.cs → StilOrtam): Pil'de yalnız mesafe sisi, Dengeli'de + yükseklik sisi, Yüksek'te + güneşe doğru parlama.
//   - Ağaç arası ışık huzmeleri (IsikHuzmesi.cs), glow, zemin normal haritaları (Doga/arazi_ortak.gdshaderinc).
//   - Havada süzülen bölge parçacıkları (HavaParcacik.cs): 30 / 60 / 100.
// Otomatik seçim (ilk girişte ölçüm) ve "grafiği düşürelim mi?" önerisi: GrafikIzleyici.cs.

using System.Collections.Generic;
using Godot;

public static class GraphicsQuality
{
    public enum Level { PilTasarrufu = 0, Dengeli = 1, Yuksek = 2 }

    public static readonly string[] Names = { "Pil Tasarrufu", "Dengeli", "Yüksek" };
    public static readonly string[] Notes =
    {
        "30 FPS · gölge yok · %67 çözünürlük · seyrek çimen. En az pil.",
        "60 FPS · basit gölge · %80 çözünürlük · ışık huzmeleri. Önerilen.",
        "60 FPS · ayrıntılı gölge · tam çözünürlük · glow. En çok ısınır.",
    };


    /// Bir kademenin bütün değerleri.
    public sealed class Profil
    {
        // Ekran
        public int Fps;
        public float Olcek3D;
        public bool Msaa;
        // Güneş gölgesi
        public bool Golge;
        public int GolgeParca;
        public float GolgeMesafe;
        public int GolgeDokusu;
        // Toon stil: kenar parlaklığı ve palet çekme
        public bool ToonKenar;
        // Süs görünme mesafesi (m): küçük süs, ağaç/büyük süs, yol kenarı süsü; kümeler küçük süsle aynı oranda.
        public float SusKucuk, SusAgac, SusKenar, KumeOran;
        // Ortam kümeleri: küçük eşyalar (gölgesizler) çizilsin mi, büyükler gölge düşürsün mü
        public bool KumeKucukler, KumeGolge;
        // Sis: yükseklik sisi ve güneşe doğru parlama (mesafe sisi her kademede)
        public bool YukseklikSisi, GunesParlama;
        // Işık huzmesi kartlarının oranı (0 yok, 0.5 yarısı, 1 hepsi)
        public float Huzme;
        public bool ZeminNormal;
        public bool Glow;
        // Büyü efekti parçacıklarının çarpanı
        public float Efekt;
        // Havada süzülen bölge parçacıkları (HavaParcacik.cs): bölgedeki bütün türlerin toplamı
        public int HavaParcacik;
    }

    public static readonly Profil[] Profiller =
    {
        new Profil   // Pil Tasarrufu
        {
            Fps = 30, Olcek3D = 0.67f, Msaa = false,
            Golge = false, GolgeParca = 2, GolgeMesafe = 45f, GolgeDokusu = 2048,
            ToonKenar = false,
            SusKucuk = 100f, SusAgac = 220f, SusKenar = 85f, KumeOran = 0.5f,
            KumeKucukler = false, KumeGolge = false,
            YukseklikSisi = false, GunesParlama = false,
            Huzme = 0f, ZeminNormal = false, Glow = false, Efekt = 0.5f, HavaParcacik = 30,
        },
        new Profil   // Dengeli
        {
            Fps = 60, Olcek3D = 0.8f, Msaa = true,
            Golge = true, GolgeParca = 2, GolgeMesafe = 45f, GolgeDokusu = 2048,
            ToonKenar = true,
            SusKucuk = 160f, SusAgac = 280f, SusKenar = 136f, KumeOran = 0.8f,
            KumeKucukler = true, KumeGolge = false,
            YukseklikSisi = true, GunesParlama = false,
            Huzme = 0.5f, ZeminNormal = false, Glow = false, Efekt = 1f, HavaParcacik = 60,
        },
        new Profil   // Yüksek
        {
            Fps = 60, Olcek3D = 1f, Msaa = true,
            Golge = true, GolgeParca = 4, GolgeMesafe = 60f, GolgeDokusu = 4096,
            ToonKenar = true,
            SusKucuk = 200f, SusAgac = 320f, SusKenar = 170f, KumeOran = 1f,
            KumeKucukler = true, KumeGolge = true,
            YukseklikSisi = true, GunesParlama = true,
            Huzme = 1f, ZeminNormal = true, Glow = true, Efekt = 1f, HavaParcacik = 100,
        },
    };

    /// StilOrtam güneşi kurunca buraya bırakır; ayar değişince gölgesi buradan güncellenir.
    public static DirectionalLight3D Sun;

    /// Oyuncunun kayıtlı seçimi.
    public static Level Current => (Level)Mathf.Clamp(Settings.GraphicsLevel, 0, 2);

    /// En son uygulanan kademe (görsel ölçüm ve otomatik seçim ölçümü ayar dosyasına yazmadan kademe dener).
    public static Level Applied { get; private set; } = (Level)(-1);

    /// Şu an çizimde geçerli olan kademe: uygulanmışsa o, yoksa kayıtlı seçim. Görsel sistemler buna bakar.
    public static Level Etkin => Applied >= 0 ? Applied : Current;

    /// Şu an geçerli kademenin değerleri.
    public static Profil P => Profiller[(int)Etkin];

    public static void Set(Level level)
    {
        Settings.GraphicsLevel = (int)level;
        Apply();
    }

    public static void Apply() => Apply(Current);

    // ------------------------------------------------------------ ısınma sınırı

    /// Isınma sınırı (GrafikIzleyici): kayıtlı seçimi değiştirmeden 3B çözünürlüğü ve FPS'i geçici kısar.
    /// Apply her çağrıldığında kademenin değeriyle bu tavanın küçüğü kullanılır. null = sınır yok.
    public static float? TermalOlcek { get; private set; }
    public static int? TermalFps { get; private set; }
    static bool _termalYok;   // fotoğraf modu: o sırada sınır uygulanmaz

    /// Şu an çizimde geçerli 3B ölçek / FPS (ısınma sınırı dahil).
    public static float EtkinOlcek => !_termalYok && TermalOlcek is float t ? Mathf.Min(P.Olcek3D, t) : P.Olcek3D;
    public static int EtkinFps => !_termalYok && TermalFps is int t && P.Fps > 0 ? Mathf.Min(P.Fps, t) : P.Fps;

    /// Isınma sınırını koyar ya da kaldırır (ikisi de null). Yalnız ölçek ve FPS değişir; diğer kademe değerleri aynı.
    /// Pil ekranı açıkken FPS'e dokunmaz (o 10'da tutar, kapanınca Apply sınırı da uygular).
    public static void TermalSinir(float? olcek, int? fps)
    {
        TermalOlcek = olcek;
        TermalFps = fps;
        if (!PilEkrani.Acik) Engine.MaxFps = EtkinFps;
        if (Engine.GetMainLoop() is SceneTree tree && tree.Root != null) tree.Root.Scaling3DScale = EtkinOlcek;
    }

    /// Kademeyi ayar dosyasına yazmadan uygular (görsel ölçüm --gorsel-olcum kademeleri böyle dener).
    /// termal=false: ısınma sınırı bu uygulamada yok sayılır (fotoğraf modu); sonraki Apply() geri getirir.
    public static void Apply(Level q, bool termal = true)
    {
        Applied = q;
        _termalYok = !termal;
        var p = Profiller[(int)q];
        Engine.MaxFps = EtkinFps;

        if (Engine.GetMainLoop() is SceneTree tree && tree.Root != null)
        {
            var vp = tree.Root;
            vp.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
            vp.Scaling3DScale = EtkinOlcek;
            vp.Msaa3D = p.Msaa ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
        }

        RenderingServer.DirectionalShadowAtlasSetSize(p.GolgeDokusu, true);
        Stil.KaliteUygula(!p.ToonKenar);
        IsikHuzmesi.KaliteUygula(p);
        StilOrtam.GlowUygula(p.Glow);
        StilOrtam.Instance?.SisKalitesi();
        // Zemin normal haritaları (Doga/zemin, ada, sehir.gdshader) yalnız Yüksek'te ve kameraya yakın zeminde okunur.
        RenderingServer.GlobalShaderParameterSet("zemin_normal", p.ZeminNormal ? 1f : 0f);
        SusUygula(p);
        ApplySun(p);
    }

    public static void ApplySun() => ApplySun(P);

    static void ApplySun(Profil p)
    {
        if (Sun == null || !GodotObject.IsInstanceValid(Sun)) return;
        Sun.ShadowEnabled = p.Golge;
        Sun.DirectionalShadowMode = p.GolgeParca >= 4
            ? DirectionalLight3D.ShadowMode.Parallel4Splits
            : DirectionalLight3D.ShadowMode.Parallel2Splits;
        Sun.DirectionalShadowMaxDistance = p.GolgeMesafe;
    }

    // ------------------------------------------------------------ süs ve küme görünürlüğü

    public enum SusTur { Kucuk, Agac, Kenar }

    sealed class Kume
    {
        public GeometryInstance3D Node;
        public float Mesafe;
        public bool Buyuk;
    }

    static readonly List<(GeometryInstance3D node, SusTur tur)> _suslar = new();
    static readonly List<Kume> _kumeler = new();

    /// Doğa süsü (Nature.cs): görünme mesafesi kademeden gelir.
    public static void SusKaydet(GeometryInstance3D gi, SusTur tur)
    {
        _suslar.Add((gi, tur));
        SusAyarla(gi, tur, P);
    }

    /// Ortam kümesi parçası (Kumeler.cs): mesafe kümenin kendi değeri × kademe oranı; büyük = gölge düşüren eşya.
    public static void KumeKaydet(GeometryInstance3D gi, float mesafe, bool buyuk)
    {
        var k = new Kume { Node = gi, Mesafe = mesafe, Buyuk = buyuk };
        _kumeler.Add(k);
        KumeAyarla(k, P);
    }

    static void SusAyarla(GeometryInstance3D gi, SusTur tur, Profil p) =>
        gi.VisibilityRangeEnd = tur switch { SusTur.Kucuk => p.SusKucuk, SusTur.Agac => p.SusAgac, _ => p.SusKenar };

    static void KumeAyarla(Kume k, Profil p)
    {
        k.Node.VisibilityRangeEnd = k.Mesafe * p.KumeOran;
        k.Node.Visible = k.Buyuk || p.KumeKucukler;
        k.Node.CastShadow = k.Buyuk && p.KumeGolge
            ? GeometryInstance3D.ShadowCastingSetting.On
            : GeometryInstance3D.ShadowCastingSetting.Off;
    }

    static void SusUygula(Profil p)
    {
        for (int i = _suslar.Count - 1; i >= 0; i--)
        {
            var (gi, tur) = _suslar[i];
            if (!GodotObject.IsInstanceValid(gi)) { _suslar.RemoveAt(i); continue; }
            SusAyarla(gi, tur, p);
        }
        for (int i = _kumeler.Count - 1; i >= 0; i--)
        {
            if (!GodotObject.IsInstanceValid(_kumeler[i].Node)) { _kumeler.RemoveAt(i); continue; }
            KumeAyarla(_kumeler[i], p);
        }
    }
}
