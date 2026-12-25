// Grafik kalitesi (Menü → Ayarlar). Her kademenin bütün değerleri tek tabloda (Profiller); görsel sistemler değerlerini
// buradan okur ve kademe değişince Apply hepsini günceller. Telefonun ısınması/pil tüketimi için asıl yük 3D çizim:
// Çizici Mobile (Vulkan, 0.104.0); Vulkan'ı olmayan telefonda Godot kendiliğinden Compatibility'ye (OpenGL) düşer, o zaman
// yalnız Mobile'a özel ayarlar (hava perspektifi) etkisiz kalır, gerisi aynı çalışır.
//   - Kare hızı (kademeden bağımsız: Settings.FpsSiniri), 3D çözünürlük (arayüz her zaman tam çözünürlükte), MSAA, renk bantlaşmasını kırma (debanding).
//     Ölçek 1'in altındayken 3B görüntü Bilinear büyütülür, ardından hafifçe keskinleştirilir (FSR 1.0'ın RCAS adımı;
//     Godot'nun FSR'si yalnız Forward+ çizicide var, Mobile ve OpenGL'de Bilinear'a döner). Ayrıntı: OlcekUygula.
//   - Güneş gölgesi (parça sayısı, mesafe, gölge dokusu, kenar yumuşatma, parçalar arası geçiş).
//   - Ortak gölgelendiricinin ağır kısımları (kabartma, metal, PvP kenar parlaklığı; Stil.cs), efekt parçacıkları (ElementFx.cs).
//   - Süslerin (Nature.cs) ve ortam kümelerinin (Kumeler.cs) görünme mesafesi; kümelerin küçük eşyaları ve gölgesi.
//   - Sis (Stil.cs → StilOrtam): Düşük'te yalnız mesafe sisi, Orta'da + yükseklik sisi ve hava perspektifi (uzak dağlar
//     gökyüzünün rengini alır), Yüksek'te + güneşe doğru parlama.
//   - Ağaç arası ışık huzmeleri (IsikHuzmesi.cs), glow (Orta'da hafif, Yüksek'te tam), zemin normal haritaları
//     (Doga/arazi_ortak.gdshaderinc).
//   - Rüzgârda sallanan çimenin sıklığı ve mesafesi (Cimen.cs).
//   - Havada süzülen bölge parçacıkları (HavaParcacik.cs): 30 / 60 / 100.
//   - Ayağı yamaca oturan başka oyuncu (AyakZemin.cs): 0 / 4 / 10.
// Otomatik seçim (ilk girişte ölçüm, telefonda en çok Orta; zayıf cihaz hiç ölçülmeden Düşük'te açılır) ve "grafiği düşürelim mi?" önerisi:
// GrafikIzleyici.cs. Oyuncunun tek tek değiştirdiği satırlar: GraphicsQuality.Ayrinti.cs. Ayar dosyasındaki değerler (0, 1, 2) ve kod içi adlar (PilTasarrufu, Dengeli, Yuksek) eskisi gibi.

using System.Collections.Generic;
using Godot;

public static partial class GraphicsQuality
{
    public enum Level { PilTasarrufu = 0, Dengeli = 1, Yuksek = 2 }

    public static readonly string[] Names = { "Düşük", "Orta", "Yüksek" };
    public static readonly string[] Notes =
    {
        "Gölge yok · seyrek çimen. En akıcı, en az pil harcayan.",
        "Gölge · sık çimen · ışık huzmeleri. Önerilen.",
        "Tam çözünürlük · en uzak çimen. En çok ısınır.",
    };


    /// Bir kademenin bütün değerleri.
    public sealed class Profil
    {
        // Ekran
        public float Olcek3D;
        public bool Msaa;
        // Gökyüzü ve sisteki renk geçişlerinde basamak olmasın (Mobile'ın 10 bit ara görüntüsü için)
        public bool Debanding;
        // Güneş gölgesi
        public bool Golge;
        public int GolgeParca;
        public float GolgeMesafe;
        // Sıradan yaratık kameraya bundan (m) uzaksa güneş gölgesi düşürmez (ayağındaki temas gölgesi kalır); MonsterView.cs
        public float YaratikGolge;
        public int GolgeDokusu;
        // Gölge kenarı: 0 sert, 1 çok hafif yumuşak, 2 yumuşak (RenderingServer.ShadowQuality)
        public int GolgeYumusak;
        // Gölge parçaları arasında yumuşak geçiş (uzaklaşınca gölgenin keskinliği birden değişmesin)
        public bool GolgeGecis;
        // Çevrede kabartma ve metal parlaması, PvP kenar parlaklığı
        public bool MalzemeAyrinti;
        // MalzemeAyrinti kapalıyken karakter, yaratık ve silahta kabartma ve metal yine açık, dokuları da keskinleştirilir
        public bool KarakterAyrinti;
        // Süs görünme mesafesi (m): küçük süs, ağaç/büyük süs, yol kenarı süsü; kümeler küçük süsle aynı oranda.
        public float SusKucuk, SusAgac, SusKenar, KumeOran;
        // Ortam kümeleri: küçük eşyalar (gölgesizler) çizilsin mi, büyükler gölge düşürsün mü
        public bool KumeKucukler, KumeGolge;
        // Sis: yükseklik sisi ve güneşe doğru parlama (mesafe sisi her kademede)
        public bool YukseklikSisi, GunesParlama;
        // Hava perspektifi (0..1): uzak sis düz renk yerine gökyüzünün rengini alır. Yalnız Mobile çizicide.
        public float HavaPerspektif;
        // Işık huzmesi kartlarının oranı (0 yok, 0.5 yarısı, 1 hepsi)
        public float Huzme;
        // Zemin normal + pürüzlülük haritaları (Doga/Zemin/<ad>_nor.jpg), kameraya 45 m'ye kadar
        public bool ZeminNormal;
        // Parlama (glow) şiddeti: 0 kapalı. Eşik 1,0 olduğundan (Stil.cs → GlowEsik) yalnız ışık saçanlara gelir.
        public float Glow;
        // Büyü efekti parçacıklarının çarpanı
        public float Efekt;
        // Havada süzülen bölge parçacıkları (HavaParcacik.cs): bölgedeki bütün türlerin toplamı
        public int HavaParcacik;
        // Ayağı yamaca oturan, yumuşak dönen başka oyuncu sayısı (AyakZemin.cs); kendi karakterimizde her kademede açık
        public int YuruyusKatmani;
        // Rüzgârda sallanan çimen (Cimen.cs): m² başına tutam, bittiği uzaklık (m), tutamdaki yaprak, kıvrımlı yaprak (3 üçgen) mı
        public float CimenSiklik, CimenMesafe;
        public int CimenYaprak;
        public bool CimenAyrinti;
        // Büyütülen 3B görüntüye keskinleştirme: ekranın tam boy kopyası + tam ekran geçiş (KeskinlestirmeAyarla)
        public bool Keskin;
        // Eğik bakılan dokunun netliği (Viewport.AnisotropicFiltering): 0 kapalı, 1 2x, 2 4x
        public int Aniso;
        // Modelin sade kademesine geçiş eşiği (ekranda kaç piksellik fark göze alınır; Godot'nun varsayılanı 1)
        public float LodEsik;

        public Profil Kopya() => (Profil)MemberwiseClone();
    }

    public static readonly Profil[] Profiller =
    {
        new Profil   // Pil Tasarrufu
        {
            // 0,67 ve kenar yumuşatmasızken karakterler bulanık ve tırtıklıydı (Yavuz, 24.12.2026). 2x MSAA telefonun karo
            // belleğinde ucuz; yetişemeyen telefonu akıcılık koruması eski çözünürlüğe kadar indirir.
            Olcek3D = 0.8f, Msaa = true, Debanding = false,
            Golge = false, GolgeParca = 2, GolgeMesafe = 45f, YaratikGolge = 26f, GolgeDokusu = 2048, GolgeYumusak = 0, GolgeGecis = false,
            MalzemeAyrinti = false, KarakterAyrinti = true,
            SusKucuk = 100f, SusAgac = 220f, SusKenar = 85f, KumeOran = 0.5f,
            KumeKucukler = false, KumeGolge = false,
            YukseklikSisi = false, GunesParlama = false, HavaPerspektif = 0f,
            Huzme = 0f, ZeminNormal = false, Glow = 0f, Efekt = 0.5f, HavaParcacik = 30, YuruyusKatmani = 0,
            CimenSiklik = 2.5f, CimenMesafe = 14f, CimenYaprak = 8, CimenAyrinti = false,
            Keskin = false, Aniso = 0, LodEsik = 2f,
        },
        new Profil   // Dengeli
        {
            Olcek3D = 0.85f, Msaa = true, Debanding = true,
            Golge = true, GolgeParca = 2, GolgeMesafe = 45f, YaratikGolge = 26f, GolgeDokusu = 2048, GolgeYumusak = 1, GolgeGecis = false,
            MalzemeAyrinti = true, KarakterAyrinti = true,
            SusKucuk = 160f, SusAgac = 280f, SusKenar = 136f, KumeOran = 0.8f,
            KumeKucukler = true, KumeGolge = false,
            YukseklikSisi = true, GunesParlama = false, HavaPerspektif = 0.6f,
            Huzme = 0.5f, ZeminNormal = true, Glow = 0.6f, Efekt = 1f, HavaParcacik = 60, YuruyusKatmani = 4,
            CimenSiklik = 11f, CimenMesafe = 22f, CimenYaprak = 9, CimenAyrinti = false,
            Keskin = true, Aniso = 1, LodEsik = 1.5f,
        },
        new Profil   // Yüksek
        {
            Olcek3D = 1f, Msaa = true, Debanding = true,
            Golge = true, GolgeParca = 4, GolgeMesafe = 60f, YaratikGolge = 60f, GolgeDokusu = 4096, GolgeYumusak = 2, GolgeGecis = true,
            MalzemeAyrinti = true, KarakterAyrinti = true,
            SusKucuk = 200f, SusAgac = 320f, SusKenar = 170f, KumeOran = 1f,
            KumeKucukler = true, KumeGolge = true,
            YukseklikSisi = true, GunesParlama = true, HavaPerspektif = 0.6f,
            Huzme = 1f, ZeminNormal = true, Glow = 0.85f, Efekt = 1f, HavaParcacik = 100, YuruyusKatmani = 10,
            CimenSiklik = 9f, CimenMesafe = 27f, CimenYaprak = 9, CimenAyrinti = true,
            Keskin = true, Aniso = 2, LodEsik = 1f,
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

    /// Şu an geçerli kademenin değerleri, oyuncunun değiştirdiği satırlarla (akıcılık koruması son basamaktaysa hafif hali).
    public static Profil P => ProfilOf(Etkin);

    static Profil ProfilOf(Level q) => AkiciHafif && !_termalYok ? HafifHali(Ozellestir(Profiller[(int)q])) : Ozellestir(Profiller[(int)q]);

    /// Bir kademenin hafif hali: çözünürlük düşürmek yetmediğinde köşe, çizim ve tam ekran geçiş yükü de azalır.
    /// Karakter, yaratık ve efektin kendisi aynı kalır; giden, uzaktaki küçük süsler ve ışık incelikleri.
    static Profil HafifHali(Profil p)
    {
        if (_hafifAsil == p) return _hafif;
        var h = p.Kopya();
        h.Msaa = false;
        h.GolgeMesafe = Mathf.Min(p.GolgeMesafe, 28f);
        h.YaratikGolge = Mathf.Min(p.YaratikGolge, 18f);
        h.GolgeYumusak = 0;
        h.ZeminNormal = false;
        h.Glow = 0f;
        h.Huzme = 0f;
        h.YukseklikSisi = h.GunesParlama = false;
        h.HavaPerspektif = 0f;
        h.SusKucuk = p.SusKucuk * 0.6f;
        h.SusAgac = p.SusAgac * 0.75f;
        h.SusKenar = p.SusKenar * 0.6f;
        h.KumeKucukler = h.KumeGolge = false;
        h.HavaParcacik = 0;
        h.CimenSiklik = p.CimenSiklik * 0.4f;
        h.CimenAyrinti = false;
        h.Keskin = false;
        h.Aniso = 0;
        h.LodEsik = Mathf.Max(p.LodEsik, 3f);
        _hafifAsil = p;
        return _hafif = h;
    }
    static Profil _hafifAsil, _hafif;

    /// Kademeyi kaydeder ve uygular; oyuncunun tek tek değiştirdiği satırlar silinir (ozelKalsin değilse).
    public static void Set(Level level, bool ozelKalsin = false)
    {
        if (!ozelKalsin) OzelSil();
        Settings.GraphicsLevel = (int)level;
        Apply();
    }

    public static void Apply() => Uygula(Current, true, true);

    // ------------------------------------------------------------ ısınma sınırı

    /// Isınma sınırı (GrafikIzleyici): kayıtlı seçimi değiştirmeden 3B çözünürlüğü ve FPS'i geçici kısar.
    /// Apply her çağrıldığında kademenin değeriyle bu tavanın küçüğü kullanılır. null = sınır yok.
    public static float? TermalOlcek { get; private set; }
    public static int? TermalFps { get; private set; }
    static bool _termalYok;   // fotoğraf modu: o sırada sınır uygulanmaz

    // Akıcılık koruması (GrafikIzleyici.Akici.cs): FPS hedefin altında kalınca ölçek çarpanı, FPS tavanı ve hafif hal.
    public static float AkiciOlcek { get; private set; } = 1f;
    public static int? AkiciFps { get; private set; }
    public static bool AkiciHafif { get; private set; }

    /// Akıcılık koruması bile ölçeği bunun altına indirmez.
    public const float EnAzOlcek = 0.45f;

    /// Telefonda 3B görüntünün kısa kenarı kademenin 1080 piksellik ekrandaki satır sayısını aşmaz: 1440 piksellik ekranda
    /// aynı oran 1,8 kat piksel demekti, göz farkı seçmez.
    static float EkranPayi
    {
        get
        {
            if (OS.GetName() != "Android") return 1f;
            var b = DisplayServer.WindowGetSize();
            int kisa = Mathf.Min(b.X, b.Y);
            return kisa > 1080 ? 1080f / kisa : 1f;
        }
    }

    /// Şu an çizimde geçerli 3B ölçek / FPS (ısınma sınırı ve akıcılık koruması dahil).
    public static float EtkinOlcek
    {
        get
        {
            float o = P.Olcek3D;
            if (_termalYok) return o;   // fotoğraf modu: sınır yok
            o *= EkranPayi;
            if (AkiciOlcek < 1f) o = Mathf.Max(Mathf.Min(o, EnAzOlcek), o * AkiciOlcek);
            return TermalOlcek is float t ? Mathf.Min(o, t) : o;
        }
    }

    public static int EtkinFps
    {
        get
        {
            int f = Settings.FpsSiniri;
            if (_termalYok) return f;
            if (AkiciFps is int a) f = Mathf.Min(f, a);
            return TermalFps is int t ? Mathf.Min(f, t) : f;
        }
    }

    /// Akıcılık korumasının basamağını uygular; kayıtlı kademe değişmez. Hafif hal değişince bütün görsel sistemler
    /// yeniden okur (Apply), yoksa yalnız ölçek ve FPS değişir.
    public static void AkiciSinir(float olcek, int? fps, bool hafif)
    {
        bool tam = hafif != AkiciHafif;
        AkiciOlcek = olcek;
        AkiciFps = fps;
        AkiciHafif = hafif;
        if (tam && !_termalYok) Uygula(Etkin, true, !_ozelYok);
        if (!PilEkrani.Acik) Engine.MaxFps = EtkinFps;
        if (Engine.GetMainLoop() is SceneTree tree && tree.Root != null) OlcekUygula(tree.Root, EtkinOlcek);
    }

    /// Isınma sınırını koyar ya da kaldırır (ikisi de null). Yalnız ölçek ve FPS değişir; diğer kademe değerleri aynı.
    /// Pil ekranı açıkken FPS'e dokunmaz (o 10'da tutar, kapanınca Apply sınırı da uygular).
    public static void TermalSinir(float? olcek, int? fps)
    {
        TermalOlcek = olcek;
        TermalFps = fps;
        if (!PilEkrani.Acik) Engine.MaxFps = EtkinFps;
        if (Engine.GetMainLoop() is SceneTree tree && tree.Root != null) OlcekUygula(tree.Root, EtkinOlcek);
    }

    // ------------------------------------------------------------ 3B ölçek, büyütme ve keskinleştirme

    /// Keskinleştirme gücü, FSR'nin "sharpness" ölçüsüyle (durak: 0 en keskin, 2 en yumuşak; Godot'nun varsayılanı 0,2).
    public const float Keskinlik = 0.2f;

    /// Godot'nun FSR 1.0'ı yalnız Forward+ çizicide çalışır; Mobile ve Compatibility (OpenGL) onu sessizce Bilinear'a
    /// çevirir (Godot 4.8 servers/rendering/renderer_viewport.cpp). Oyun Mobile'da: büyütme Bilinear, netliği
    /// ölçek 1'in altında Keskinlestirme katmanı verir.
    public static bool FsrVar => Cizici == "forward_plus";

    /// Bu ölçekte 3B görüntü hangi yöntemle ekran boyuna büyütülür: 1'de (büyütme yok) Bilinear; altında Forward+'ta
    /// FSR 1.0, Mobile/OpenGL'de Bilinear.
    public static Viewport.Scaling3DModeEnum OlcekModu(float olcek) =>
        olcek < 0.999f && FsrVar ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;

    /// Ölçek 1'in altında, FSR yokken büyütülmüş 3B görüntüye keskinleştirme uygulanıyor mu (test ve günlük için).
    public static bool KeskinlestirmeAcik => _keskin != null && GodotObject.IsInstanceValid(_keskin) && _keskin.Visible;

    /// 3B ölçeği, büyütme modunu ve keskinleştirmeyi birlikte koyar. Kademe (Apply), ısınma sınırı (TermalSinir) ve
    /// fotoğraf modu hep buradan geçer; ölçek nereden değişirse değişsin mod ölçekle uyumlu kalır. Yalnız 3B çizim
    /// etkilenir: arayüz (2B) her zaman tam çözünürlükte ve keskinleştirme katmanı bütün arayüz katmanlarının altında.
    public static void OlcekUygula(Viewport vp, float olcek)
    {
        vp.Scaling3DMode = OlcekModu(olcek);
        vp.FsrSharpness = Keskinlik;
        vp.Scaling3DScale = olcek;
        if (Engine.GetMainLoop() is SceneTree tree && vp == tree.Root)
            KeskinlestirmeAyarla(tree.Root, P.Keskin && olcek < 0.999f && !FsrVar);
    }

    // FSR 1.0'ın ikinci adımı RCAS (Robust Contrast Adaptive Sharpening, AMD FidelityFX, MIT) ekran boyunda: 3B görüntü
    // Bilinear büyütüldükten sonra, arayüz çizilmeden önce. Her pikselin 4 komşusuna bakar; kenarı keskinleştirir,
    // taşmayı (halo) komşuların en küçük/en büyük değeriyle sınırlar. Maliyet: ekranın bir kopyası + tam ekran tek geçiş.
    const string KeskinShader = @"
shader_type canvas_item;
render_mode unshaded, blend_disabled;
uniform sampler2D ekran : hint_screen_texture, filter_nearest;
uniform float guc = 0.87;   // exp2(-keskinlik)

void fragment() {
    vec2 p = SCREEN_PIXEL_SIZE;
    vec3 e = texture(ekran, SCREEN_UV).rgb;
    vec3 b = texture(ekran, SCREEN_UV + vec2(0.0, -p.y)).rgb;
    vec3 d = texture(ekran, SCREEN_UV + vec2(-p.x, 0.0)).rgb;
    vec3 f = texture(ekran, SCREEN_UV + vec2(p.x, 0.0)).rgb;
    vec3 h = texture(ekran, SCREEN_UV + vec2(0.0, p.y)).rgb;
    vec3 mn = min(min(min(b, d), min(f, h)), e);
    vec3 mx = max(max(max(b, d), max(f, h)), e);
    vec3 hitMin = mn / (4.0 * mx + 1e-5);
    vec3 hitMax = (1.0 - mx) / (4.0 * mn - 4.0 - 1e-5);
    vec3 l = max(-hitMin, hitMax);
    float lobe = max(-0.1875, min(max(l.r, max(l.g, l.b)), 0.0)) * guc;
    COLOR = vec4((lobe * (b + d + f + h) + e) / (4.0 * lobe + 1.0), 1.0);
}";

    static CanvasLayer _keskin;

    static void KeskinlestirmeAyarla(Window root, bool acik)
    {
        if (_keskin == null || !GodotObject.IsInstanceValid(_keskin))
        {
            if (!acik) return;
            var mat = new ShaderMaterial { Shader = new Shader { Code = KeskinShader } };
            mat.SetShaderParameter("guc", Mathf.Pow(2f, -Keskinlik));
            var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = mat };
            rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            // Bütün arayüz katmanlarının (GameUI 10, fotoğraf 30, pil ekranı 40, adlar 0) altında: yalnız 3B'yi görür.
            _keskin = new CanvasLayer { Name = "Keskinlestirme", Layer = -100 };
            _keskin.AddChild(rect);
            root.CallDeferred(Node.MethodName.AddChild, _keskin);
        }
        _keskin.Visible = acik;
    }

    /// Kademeyi ayar dosyasına yazmadan uygular (görsel ölçüm --gorsel-olcum kademeleri böyle dener).
    /// termal=false: ısınma sınırı bu uygulamada yok sayılır (fotoğraf modu); sonraki Apply() geri getirir.
    /// Oyuncunun tek tek değiştirdiği satırlar da yok sayılır.
    public static void Apply(Level q, bool termal = true) => Uygula(q, termal, false);

    static void Uygula(Level q, bool termal, bool ozel)
    {
        Applied = q;
        _ozelYok = !ozel;
        _termalYok = !termal;
        var p = ProfilOf(q);
        Engine.MaxFps = EtkinFps;

        if (Engine.GetMainLoop() is SceneTree tree && tree.Root != null)
        {
            var vp = tree.Root;
            OlcekUygula(vp, EtkinOlcek);
            vp.Msaa3D = p.Msaa ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
            vp.UseDebanding = p.Debanding;
            vp.AnisotropicFilteringLevel = (Viewport.AnisotropicFiltering)p.Aniso;
            vp.MeshLodThreshold = p.LodEsik;
        }

        RenderingServer.DirectionalShadowAtlasSetSize(p.GolgeDokusu, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(p.GolgeYumusak switch
        {
            >= 2 => RenderingServer.ShadowQuality.SoftLow,
            1 => RenderingServer.ShadowQuality.SoftVeryLow,
            _ => RenderingServer.ShadowQuality.Hard,
        });
        Stil.KaliteUygula(p);
        IsikHuzmesi.KaliteUygula(p);
        StilOrtam.GlowUygula(p.Glow);
        StilOrtam.Instance?.SisKalitesi();
        // Zemin normal + pürüzlülük haritaları (Doga/zemin, ada, sehir.gdshader) Orta ve Yüksek'te, kameraya 45 m'den yakın
        // zeminde okunur; Düşük'te hiç okunmaz. OpenGL yedeğinde de aynı (global uniform her iki çizicide var).
        RenderingServer.GlobalShaderParameterSet("zemin_normal", p.ZeminNormal ? 1f : 0f);
        // Silah ışıltısı (Silahlar/isilti_ortak.gdshaderinc): glow kapalıyken yayılma yok, ışıltı biraz güçlenir.
        RenderingServer.GlobalShaderParameterSet("isilti_kazanc", IsiltiKazanc(p));
        SusUygula(p);
        ApplySun(p);
    }

    /// Silah ışıltısının (EMISSION) çarpanı: glow açıkken 1 (kenar eşiğin hemen üstünde, yayılmayı glow verir), kapalıyken
    /// (Düşük) daha güçlü ki yayılma olmadan da seçilsin.
    public static float IsiltiKazanc(Profil p) => p.Glow > 0f ? 1f : 1.35f;

    public static void ApplySun() => ApplySun(P);

    static void ApplySun(Profil p)
    {
        if (Sun == null || !GodotObject.IsInstanceValid(Sun)) return;
        Sun.ShadowEnabled = p.Golge;
        TemasGolgesi.GunesGolgesi(p.Golge);
        Sun.DirectionalShadowMode = p.GolgeParca >= 4
            ? DirectionalLight3D.ShadowMode.Parallel4Splits
            : DirectionalLight3D.ShadowMode.Parallel2Splits;
        Sun.DirectionalShadowMaxDistance = p.GolgeMesafe;
        Sun.DirectionalShadowBlendSplits = p.GolgeGecis;
    }

    // ------------------------------------------------------------ çizici ve zayıf cihaz

    /// Şu an çalışan çizici: "mobile" (Vulkan) ya da "gl_compatibility" (Vulkan yoksa Godot'nun geri düştüğü OpenGL).
    public static string Cizici => RenderingServer.GetCurrentRenderingMethod();

    /// Vulkan yok, Compatibility'ye düşüldü mü? (Masaüstünde --rendering-driver opengl3 ile de olur.)
    public static bool OpenGlGeriDustu => Cizici == "gl_compatibility";

    // Ölçüm yapılmadan Düşük'te açılacak giriş seviyesi GPU'lar (adın içinde geçerse). Tecno Spark, Redmi A/C,
    // Galaxy A0x gibi telefonların ekran kartları. Snapdragon 7xx'in Adreno 615-620'si de burada:
    // 765G'li Oppo (Adreno 620) Orta'da 9 FPS'e düştü (Yavuz, 24.12.2026). Mali-G68/G77+ ve Adreno 640+ burada yok, ölçülür.
    static readonly string[] ZayifGpu =
    {
        "PowerVR", "IMG BXM", "Mali-T", "Mali-G31", "Mali-G51", "Mali-G52", "Mali-G57 MC1", "Mali-G57 MC2",
        "Adreno (TM) 3", "Adreno (TM) 4", "Adreno (TM) 50", "Adreno (TM) 51", "Adreno (TM) 610", "Adreno (TM) 612",
        "Adreno (TM) 613", "Adreno (TM) 615", "Adreno (TM) 616", "Adreno (TM) 618", "Adreno (TM) 619", "Adreno (TM) 620",
    };

    /// Cihaz zayıf mı? Öyleyse ilk açılışta ölçüm yapılmadan Düşük seçilir (GrafikIzleyici). neden: günlük için.
    public static bool ZayifCihaz(out string neden)
    {
        neden = "";
        if (OS.GetName() != "Android") return false;
        if (OpenGlGeriDustu) { neden = "Vulkan yok (OpenGL)"; return true; }
        string gpu = RenderingServer.GetVideoAdapterName() ?? "";
        foreach (var z in ZayifGpu)
            if (gpu.Contains(z, System.StringComparison.OrdinalIgnoreCase)) { neden = "ekran kartı " + gpu; return true; }
        var mem = OS.GetMemoryInfo();
        if (mem.TryGetValue("physical", out var ph) && ph.AsInt64() > 0 && ph.AsInt64() < 3_500_000_000L)
        {
            neden = $"bellek {ph.AsInt64() / 1_000_000} MB";
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------ süs ve küme görünürlüğü

    public enum SusTur { Kucuk, Agac, Kenar }

    sealed class Kume
    {
        public GeometryInstance3D Node;
        public float Mesafe;
        public bool Buyuk;
    }

    static readonly List<(GeometryInstance3D node, SusTur tur, float oran)> _suslar = new();
    static readonly List<Kume> _kumeler = new();

    /// Doğa süsü (Nature.cs): görünme mesafesi kademeden gelir.
    public static void SusKaydet(GeometryInstance3D gi, SusTur tur, float oran = 1f)
    {
        _suslar.Add((gi, tur, oran));
        SusAyarla(gi, tur, oran, P);
    }

    /// Ortam kümesi parçası (Kumeler.cs): mesafe kümenin kendi değeri × kademe oranı; büyük = gölge düşüren eşya.
    public static void KumeKaydet(GeometryInstance3D gi, float mesafe, bool buyuk)
    {
        var k = new Kume { Node = gi, Mesafe = mesafe, Buyuk = buyuk };
        _kumeler.Add(k);
        KumeAyarla(k, P);
    }

    /// Boşaltılan haritanın süslerini listelerden çıkarır (HaritaYukleyici.cs).
    public static void SilinenleriUnut()
    {
        _suslar.RemoveAll(s => !GodotObject.IsInstanceValid(s.node));
        _kumeler.RemoveAll(k => !GodotObject.IsInstanceValid(k.Node));
    }

    static void SusAyarla(GeometryInstance3D gi, SusTur tur, float oran, Profil p) =>
        gi.VisibilityRangeEnd = oran * tur switch { SusTur.Kucuk => p.SusKucuk, SusTur.Agac => p.SusAgac, _ => p.SusKenar };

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
            var (gi, tur, oran) = _suslar[i];
            if (!GodotObject.IsInstanceValid(gi)) { _suslar.RemoveAt(i); continue; }
            SusAyarla(gi, tur, oran, p);
        }
        for (int i = _kumeler.Count - 1; i >= 0; i--)
        {
            if (!GodotObject.IsInstanceValid(_kumeler[i].Node)) { _kumeler.RemoveAt(i); continue; }
            KumeAyarla(_kumeler[i], p);
        }
    }
}
