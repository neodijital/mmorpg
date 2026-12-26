// Oyunun tek görsel stili (Stil/ klasörü):
//   Stil       modellerin malzemesini yüklenirken ortak gölgelendiriciye (Stil/toon.gdshader) çevirir.
//              Canavar, karakter, NPC, binek, bina ve doğa modelleri hep buradan geçer (Mat.Toon / Stil.Uygula).
//              Adlardaki "toon" eski çizgi film ışığından kaldı; 0.142.0'dan beri ışık gerçekçi (Stil/toon_ortak.gdshaderinc).
//   StilOrtam  gökyüzü, sis, güneş ve ortam ışığını tek yerden yönetir. Her bölgenin havası
//              Stil/bolge_paletleri.json'da; karakter başka bölgeye geçince 2 sn'de yumuşakça o bölgeninkine döner.
//              Gökyüzü: gerçek bulutlu gök fotoğrafı (HDR, Stil/gok/bulutlu.exr), bölgenin tonu ve ufuk pusuyla.
//              Ortam ışığı ve yansıma da bu gökten. Mesafe ve yükseklik sisi, ağaç arası ışık huzmeleri (IsikHuzmesi.cs),
//              Orta ve Yüksek'te glow ve hava perspektifi (uzak yerler göğün rengine karışır).
// Çizici Mobile (Vulkan); Vulkan'ı olmayan telefonda Compatibility'ye (OpenGL) düşülür, shader'lar ikisinde de çalışır:
// custom light(), global uniform. SSAO, SSR, SDFGI, volumetrik sis Mobile'da yok, kullanılmaz. Düşük grafikte (GraphicsQuality)
// çevrede kabartma ve metal, her yerde kenar parlaklığı kapanır (stil_kalite = 0,4).

using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;

public static class Stil
{
    /// Modelin türü.
    public enum Tur { Karakter, Canavar, Npc, Binek, Bina, Doga }

    public const string ShaderPath = "res://Stil/toon.gdshader";
    public const string IkiYuzPath = "res://Stil/toon_iki_yuz.gdshader";
    public const string AgacPath = "res://Stil/toon_agac.gdshader";
    public const string KartPath = "res://Stil/toon_kart.gdshader";
    public const string AyrintiPath = "res://Stil/toon_ayrinti.gdshader";

    public const string AyrintiTekPath = "res://Stil/toon_ayrinti_tek.gdshader";

    static Shader _tek, _iki, _kart, _ayrinti, _ayrintiTek;
    static readonly ConcurrentDictionary<(ulong, Tur, Color), ShaderMaterial> Cache = new();

    /// Harita boşaltılınca (HaritaYukleyici.cs): eski haritanın malzemeleri ve dokuları bırakılır. Ekrandaki modeller kendi
    /// malzemelerini tutmaya devam eder.
    public static void Bosalt() => Cache.Clear();

    static Shader Tek => _tek ??= ResourceLoader.Exists(ShaderPath) ? GD.Load<Shader>(ShaderPath) : null;
    static Shader Iki => _iki ??= ResourceLoader.Exists(IkiYuzPath) ? GD.Load<Shader>(IkiYuzPath) : null;
    static Shader Kart => _kart ??= ResourceLoader.Exists(KartPath) ? GD.Load<Shader>(KartPath) : null;
    static Shader Ayrinti => _ayrinti ??= ResourceLoader.Exists(AyrintiPath) ? GD.Load<Shader>(AyrintiPath) : null;
    static Shader AyrintiTek => _ayrintiTek ??= ResourceLoader.Exists(AyrintiTekPath) ? GD.Load<Shader>(AyrintiTekPath) : null;

    /// Mor taşları kendiliğinden parlayan giyim (renk dokusunun adında geçer; toon_ayrinti_govde.gdshaderinc).
    static readonly string[] MucevherliDoku = { "_warie_" };
    const float MucevherIsigi = 7f;

    /// Bir malzemenin toon karşılığı. Saydam (karışımlı), ışıksız, tam billboard ve zaten özel gölgelendiricili
    /// malzemeler olduğu gibi döner (efektler, haleler, silah ışıltısı). tint: albedoya çarpılan renk.
    public static Material Cevir(Material src, Tur tur, Color? tint = null)
    {
        if (src is not BaseMaterial3D bm) return src;
        if (bm.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded) return src;
        if (bm.Transparency == BaseMaterial3D.TransparencyEnum.Alpha) return src;
        bool bill = bm.BillboardMode == BaseMaterial3D.BillboardModeEnum.FixedY;
        if (bm.BillboardMode != BaseMaterial3D.BillboardModeEnum.Disabled && !bill) return src;
        var tc = tint ?? Colors.White;
        var key = (bm.GetInstanceId(), tur, tc);
        if (Cache.TryGetValue(key, out var cached)) return cached;
        bool cut = bm.Transparency is BaseMaterial3D.TransparencyEnum.AlphaScissor or BaseMaterial3D.TransparencyEnum.AlphaHash
            or BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass;
        bool iki = cut || bill || bm.CullMode == BaseMaterial3D.CullModeEnum.Disabled;
        var sh = bill ? Kart : iki ? Iki : Tek;
        // Normal haritası olan (kesmesiz) model: kabartma ve metal parlaması gösteren sürüm (tools/meshy/doku_ayrinti.py).
        bool ayrinti = !cut && !bill && bm.NormalTexture != null && Ayrinti != null;
        // Karakter ve zırh hep iki yüzlü (açık etek ve yaka içleri); diğerlerinde malzemenin kendi ayarı geçerli.
        if (ayrinti) sh = iki || tur == Tur.Karakter || AyrintiTek == null ? Ayrinti : AyrintiTek;
        if (sh == null) return src;
        var m = new ShaderMaterial { Shader = sh, ResourceName = "toon_" + bm.ResourceName };
        if (bm.AlbedoTexture != null) m.SetShaderParameter("albedo_tex", bm.AlbedoTexture);
        m.SetShaderParameter("albedo_color", bm.AlbedoColor * tc);
        if (ayrinti)
        {
            m.SetShaderParameter("normal_tex", bm.NormalTexture);
            m.SetShaderParameter("normal_guc", bm.NormalScale);
            if (tur != Tur.Karakter) m.SetShaderParameter("gok_guc", 0f);
            if (bm.RoughnessTexture != null) m.SetShaderParameter("orm_tex", bm.RoughnessTexture);
            else m.SetShaderParameter("metal_guc", 0f);
        }
        if (!bill && tur is (Tur.Karakter or Tur.Npc or Tur.Canavar or Tur.Binek)) m.SetShaderParameter("canli", 1f);
        m.SetShaderParameter("vertex_renk", bm.VertexColorUseAsAlbedo ? 1f : 0f);
        if (bm.EmissionEnabled) m.SetShaderParameter("emission_color", bm.Emission * bm.EmissionEnergyMultiplier);
        if (ayrinti && bm.AlbedoTexture != null && System.Array.Exists(MucevherliDoku, bm.AlbedoTexture.ResourcePath.Contains))
            m.SetShaderParameter("mucevher_guc", MucevherIsigi);
        if (iki && !ayrinti) m.SetShaderParameter("alpha_scissor", cut ? bm.AlphaScissorThreshold : 0f);
        m.RenderPriority = bm.RenderPriority;
        Cache[key] = m;
        return m;
    }

    /// Düğümün altındaki bütün MeshInstance3D yüzeylerini toon malzemeye çevirir (yüzeye özel malzeme olarak;
    /// paylaşılan Mesh kaynağına dokunmaz). Aynı kaynak malzeme aynı toon malzemeyi paylaşır (çizim birleşebilsin).
    public static void Uygula(Node n, Tur tur, Color? tint = null)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
        {
            if (mi.MaterialOverride != null)
                mi.MaterialOverride = Cevir(mi.MaterialOverride, tur, tint);
            else
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    var src = mi.GetActiveMaterial(i);
                    var dst = Cevir(src, tur, tint);
                    if (dst != src) mi.SetSurfaceOverrideMaterial(i, dst);
                }
        }
        foreach (var c in n.GetChildren()) Uygula(c, tur, tint);
    }

    /// Bir Mesh kaynağının kendi yüzey malzemelerini çevirir (MultiMesh ile çizilen ağaç/kaya/bina gibi,
    /// düğümü olmayan örgüler için). Örgü önceden kopyalanmış olmalı (paylaşılan kaynağı bozmasın).
    public static void UygulaMesh(Mesh mesh, Tur tur)
    {
        if (mesh == null) return;
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            var src = mesh.SurfaceGetMaterial(s);
            var dst = Cevir(src, tur);
            if (dst != src) mesh.SurfaceSetMaterial(s, dst);
        }
    }

    /// Modelin toon malzemelerine ek renk tonu (PvP'de ırk rengi). Malzemeler bu düğüme özel kopyalanır.
    /// guc 0 ise ton kalkar. rim: kenar parlaklığının rengi, rimGuc: gücü (0: yok).
    public static void Ton(Node n, Color ton, float guc, Color? rim = null, float rimGuc = -1f)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                if (mi.GetActiveMaterial(i) is ShaderMaterial sm && (sm.Shader == Tek || sm.Shader == Iki || sm.Shader == Ayrinti || sm.Shader == AyrintiTek))
                {
                    var d = sm.HasMeta("stil_kopya") ? sm : (ShaderMaterial)sm.Duplicate();
                    d.SetMeta("stil_kopya", true);
                    d.SetShaderParameter("ton", ton);
                    d.SetShaderParameter("ton_guc", guc);
                    if (rim.HasValue) d.SetShaderParameter("rim_renk", rim.Value);
                    if (rimGuc >= 0) d.SetShaderParameter("rim_guc", rimGuc);
                    if (mi.MaterialOverride == sm) mi.MaterialOverride = d;
                    else mi.SetSurfaceOverrideMaterial(i, d);
                }
        foreach (var c in n.GetChildren()) Ton(c, ton, guc, rim, rimGuc);
    }

    /// Düşük grafikte çevrede kabartma ve metal, her yerde kenar parlaklığı kapanır; karakter, yaratık ve silahta kabartma ve
    /// metal açık kalır (toon_ortak.gdshaderinc → canli_ayrinti).
    public static void KaliteUygula(GraphicsQuality.Profil p) =>
        RenderingServer.GlobalShaderParameterSet("stil_kalite", p.MalzemeAyrinti ? 1f : p.KarakterAyrinti ? 0.4f : 0f);
}

/// Bir bölgenin görünüşü (Stil/bolge_paletleri.json'daki bir satır), doğrusal renk uzayında.
public struct BolgePaleti
{
    public string Ad;
    public Color GokRenk, Ufuk, Sis, Gunes, Ortam, OrtamAlt;
    public float GokGuc, GokDoygunluk, GokPus, SisYogunluk, GunesGuc, OrtamGuc, Doygunluk;
    public float SisYukseklik, SisYukseklikYogunluk, SisGunes, GunesYukseklik, GunesYon, OrtamGok, Huzme, Bulut;
    /// 1: günün saati ve hava bu bölgede işler (GunDongusu.cs), 0: hep paletin kendisi.
    public float Saat;

    public static BolgePaleti Lerp(in BolgePaleti a, in BolgePaleti b, float t) => new()
    {
        Ad = t < 0.5f ? a.Ad : b.Ad,
        GokRenk = a.GokRenk.Lerp(b.GokRenk, t), Ufuk = a.Ufuk.Lerp(b.Ufuk, t), Sis = a.Sis.Lerp(b.Sis, t),
        Gunes = a.Gunes.Lerp(b.Gunes, t), Ortam = a.Ortam.Lerp(b.Ortam, t), OrtamAlt = a.OrtamAlt.Lerp(b.OrtamAlt, t),
        GokGuc = Mathf.Lerp(a.GokGuc, b.GokGuc, t), GokDoygunluk = Mathf.Lerp(a.GokDoygunluk, b.GokDoygunluk, t),
        GokPus = Mathf.Lerp(a.GokPus, b.GokPus, t),
        SisYogunluk = Mathf.Lerp(a.SisYogunluk, b.SisYogunluk, t), GunesGuc = Mathf.Lerp(a.GunesGuc, b.GunesGuc, t),
        OrtamGuc = Mathf.Lerp(a.OrtamGuc, b.OrtamGuc, t), Doygunluk = Mathf.Lerp(a.Doygunluk, b.Doygunluk, t),
        SisYukseklik = Mathf.Lerp(a.SisYukseklik, b.SisYukseklik, t),
        SisYukseklikYogunluk = Mathf.Lerp(a.SisYukseklikYogunluk, b.SisYukseklikYogunluk, t),
        SisGunes = Mathf.Lerp(a.SisGunes, b.SisGunes, t),
        GunesYukseklik = Mathf.Lerp(a.GunesYukseklik, b.GunesYukseklik, t),
        GunesYon = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(a.GunesYon), Mathf.DegToRad(b.GunesYon), t)),
        OrtamGok = Mathf.Lerp(a.OrtamGok, b.OrtamGok, t),
        Huzme = Mathf.Lerp(a.Huzme, b.Huzme, t), Bulut = Mathf.Lerp(a.Bulut, b.Bulut, t),
        Saat = Mathf.Lerp(a.Saat, b.Saat, t),
    };
}

/// Gökyüzü, sis, güneş ve ortam ışığı: dünyada tek tane (WorldBuilder kurar). Karakterin bulunduğu haritanın
/// paletine 2 sn'de geçer. GraphicsQuality.Sun buradaki güneştir (gölge ayarı oradan).
public partial class StilOrtam : Node3D
{
    public const string PalettePath = "res://Stil/bolge_paletleri.json";
    public const string GokShaderPath = "res://Stil/gokyuzu.gdshader", GokDokuPath = "res://Stil/gok/bulutlu.exr";
    /// Fotoğraftaki güneşin yatay yeri (0..1; gokyuzu.gdshader'ın u koordinatı).
    const float GokGunesU = 0.595f;
    public const float GecisSuresi = 2f;

    public static StilOrtam Instance { get; private set; }

    static Dictionary<string, BolgePaleti> _paletler;

    WorldEnvironment _env;
    ShaderMaterial _sky;
    DirectionalLight3D _sun;
    BolgePaleti _now, _from, _to;
    float _t = 1f;
    string _key = "";
    double _check;
    float _karPayi, _gece;   // Hava.cs: 0..1, bölge gibi yumuşak geçer
    const float KarGucu = 0.62f;

    /// Şimdi gösterilen (geçiş sırasında karışık) palet.
    public BolgePaleti Simdi => _now;
    /// Hedef bölgenin anahtarının haritası ("1_sehir" → 1); bilinmiyorsa 0.
    public int Harita => int.TryParse(_key.Split('_')[0], out int h) ? h : 0;
    /// Hedef bölgenin anahtarı (harita id'si ya da "varsayilan").
    public string Bolge => _key;
    /// Doluysa palet oyuncunun konumuna göre değil bu bölgeye göre seçilir (görsel ölçüm, --gorsel-olcum).
    /// Normal oyunda hep boştur.
    public static string SabitBolge;

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    public override void _Ready()
    {
        Yukle();
        _now = _from = _to = Palet("varsayilan");
        _key = "varsayilan";
        Kur();
        Uygula(_now);
    }

    /// Paletleri dosyadan okur (bir kez). Eksik alan "varsayilan"dan gelir.
    public static Dictionary<string, BolgePaleti> Yukle()
    {
        if (_paletler != null) return _paletler;
        _paletler = new Dictionary<string, BolgePaleti>();
        Godot.Collections.Dictionary root = null;
        if (FileAccess.FileExists(PalettePath))
        {
            var j = Json.ParseString(FileAccess.GetFileAsString(PalettePath));
            if (j.VariantType == Variant.Type.Dictionary) root = j.AsGodotDictionary();
        }
        root ??= new Godot.Collections.Dictionary();
        var def = root.TryGetValue("varsayilan", out var dv) && dv.VariantType == Variant.Type.Dictionary
            ? dv.AsGodotDictionary() : new Godot.Collections.Dictionary();
        _paletler["varsayilan"] = Oku(def, null);
        foreach (var k in root.Keys)
        {
            string key = k.AsString();
            if (key.StartsWith("_") || key == "varsayilan") continue;
            if (root[k].VariantType == Variant.Type.Dictionary) _paletler[key] = Oku(root[k].AsGodotDictionary(), def);
        }
        return _paletler;
    }

    static BolgePaleti Oku(Godot.Collections.Dictionary d, Godot.Collections.Dictionary def)
    {
        Variant Al(string k) => d.TryGetValue(k, out var v) ? v : def != null && def.TryGetValue(k, out var w) ? w : default;
        Color Renk(string k, string yedek) => Lin(GameDB.ParseColor(Al(k).VariantType == Variant.Type.String ? Al(k).AsString() : yedek, Colors.Gray));
        float Sayi(string k, float yedek) => Al(k).VariantType is Variant.Type.Float or Variant.Type.Int ? (float)Al(k).AsDouble() : yedek;
        var p = new BolgePaleti
        {
            Ad = Al("ad").VariantType == Variant.Type.String ? Al("ad").AsString() : "",
            GokRenk = Renk("gok_renk", "#ffffff"), Ufuk = Renk("ufuk", "#b9c6d3"), Sis = Renk("sis", "#9eb3c7"),
            Gunes = Renk("gunes", "#ffdbad"), Ortam = Renk("ortam", "#9a9a94"), OrtamAlt = Renk("ortam_alt", "#6e6a52"),
            GokGuc = Sayi("gok_guc", 0.9f), GokDoygunluk = Sayi("gok_doygunluk", 1f), GokPus = Mathf.Clamp(Sayi("gok_pus", 0.3f), 0f, 1f),
            SisYogunluk = Sayi("sis_yogunluk", 0.0028f), GunesGuc = Sayi("gunes_guc", 3.4f), OrtamGuc = Sayi("ortam_guc", 0.8f),
            Doygunluk = Sayi("doygunluk", 1f), Bulut = Mathf.Clamp(Sayi("bulut", 0f), 0f, 0.8f),
            SisYukseklik = Sayi("sis_yukseklik", 0f), SisYukseklikYogunluk = Sayi("sis_yukseklik_yogunluk", 0f),
            // 0'a inerse çizici gölgelendiriciyi yeniden derler (takılma): en az 0.02.
            SisGunes = Mathf.Max(0.02f, Sayi("sis_gunes", 0.15f)),
            GunesYukseklik = Mathf.Clamp(Sayi("gunes_yukseklik", 30f), 5f, 85f), GunesYon = Sayi("gunes_yon", -38f),
            OrtamGok = Mathf.Clamp(Sayi("ortam_gok", 1f), 0f, 1f), Huzme = Mathf.Max(0f, Sayi("huzme", 0f)),
            Saat = Mathf.Clamp(Sayi("saat", 0f), 0f, 1f),
        };
        return p;
    }

    // Renkler dosyada sRGB; ışık hesabı ve global uniform'lar doğrusal ister. Gökyüzü/sis/ışık rengi Godot'ya sRGB verilir.
    static Color Lin(Color c) => c.SrgbToLinear();
    static Color Srgb(Color c) => c.LinearToSrgb();

    public static BolgePaleti Palet(string key)
    {
        var all = Yukle();
        return all.TryGetValue(key, out var p) ? p : all["varsayilan"];
    }

    /// Gökyüzü, ışık ve sis. Telefon için (Mobile çizici, Vulkan yoksa Compatibility): SSAO, SSR, SDFGI, volumetrik sis
    /// yok (Mobile'da çalışmaz); gökyüzü, mesafe/yükseklik sisi, ton eşleme (AgX: parlak yerler beyaza patlamadan solar) ve
    /// renk ayarı (son geçişte, ek çizim yok). Glow ve hava perspektifi kademeye göre (GraphicsQuality).
    void Kur()
    {
        _sky = new ShaderMaterial { Shader = GD.Load<Shader>(GokShaderPath) };
        _sky.SetShaderParameter("gok", GD.Load<Texture2D>(GokDokuPath));
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            // Incremental: gök değişince ortam ışığı ve yansıma birkaç kareye yayılarak yeniden hesaplanır (gün döngüsü iki
            // saniyede bir değiştirir; tek karede hesaplansa telefon her seferinde takılırdı).
            Sky = new Sky { SkyMaterial = _sky, RadianceSize = Sky.RadianceSizeEnum.Size64, ProcessMode = Sky.ProcessModeEnum.Incremental },
            // Ortam ışığı gökyüzünden (yüzeyin baktığı yöne göre: yukarı bakan gökyüzünün tepesini, aşağı bakan
            // ortam_alt'ı alır), paletin ortam_gok oranında sabit renkle karışır. Gökyüzü haritası yansıma için
            // zaten hesaplanıyordu; ek maliyet piksel başına bir doku okuması.
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.15f,
            FogEnabled = true,
            FogLightEnergy = 1f,
            FogSkyAffect = 0.05f,
            // FogAerialPerspective yalnız Mobile çizicide çalışır (Compatibility'de etkisiz); kademeye göre Uygula'da.
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.12f,
            AdjustmentContrast = 1.08f,
            // Glow: Orta'da hafif, Yüksek'te tam (GraphicsQuality → GlowUygula). Eşik 1,0 (HDR): gökyüzü, zemin ve
            // güneşli ten altında kalır; yalnız gerçekten ışık saçanlar (silah ışıltısının kenarı ve bandı, büyü
            // parçacıkları, lav) eşiği geçip yumuşak bir hale alır. Screen karışımı açık zeminde beyaza patlamaz;
            // 2-5. seviyeler geniş ve yumuşak yayılma verir (zincir zaten 5. seviyeye kadar hesaplanıyordu, ek geçiş yok).
            GlowEnabled = false,
            GlowIntensity = 0.35f,
            GlowStrength = 1f,
            GlowBloom = 0f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Screen,
            GlowHdrThreshold = GlowEsik,
            GlowHdrScale = 1.5f,
        };
        for (int i = 0; i < GlowSeviye.Length; i++) env.SetGlowLevel(i, GlowSeviye[i]);
        _env = new WorldEnvironment { Name = "Ortam", Environment = env };
        AddChild(_env);

        // Güneş: sabah/akşam gibi alçak ve yandan; yönü ve yüksekliği paletten (Uygula).
        _sun = new DirectionalLight3D { Name = "Gunes", ShadowEnabled = true, DirectionalShadowMaxDistance = 60f };
        AddChild(_sun);
        _sun.RotationDegrees = new Vector3(-40, -38, 0);
        GraphicsQuality.Sun = _sun;
        GraphicsQuality.ApplySun();
        GlowUygula(GraphicsQuality.P.Glow);
    }

    /// Compatibility çizicide (Vulkan'ı olmayan telefon) gölgeli güneş ayrı bir geçişte çizilip ekrana sRGB'de eklenir;
    /// sahne olduğundan parlak görünür. Orada güneş bu oranda kısılır (0.104.0'da ölçülen oran). Düşük'te gölge yok, fark yok.
    static float GunesCarpani => GraphicsQuality.OpenGlGeriDustu && GraphicsQuality.P.Golge ? 1f / 1.5f : 1f;

    /// Grafik kademesi değişince sisi şimdiki paletle yeniden kurar (GraphicsQuality.Apply).
    public void SisKalitesi()
    {
        if (_env != null) Uygula(_now);
    }

    /// Glow eşiği (HDR) ve seviyelerin ağırlığı (1..7). Silah ışıltısı (Silahlar/isilti_ortak.gdshaderinc) kenarını bu
    /// eşiğin hemen üstüne çıkarır. OpenGL'e düşülünce (Compatibility) de aynı eşik çalışıyor (0.107.0, lavapipe/llvmpipe
    /// denemesi): silahlar parlar, gök ve zemin parlamaz; 0,9'da Compatibility'nin daha parlak zemini de parlıyordu.
    public const float GlowEsik = 1.0f;
    static readonly float[] GlowSeviye = { 0f, 0.5f, 1f, 1f, 0.9f, 0f, 0f };

    /// Glow şiddeti (0: kapalı). GraphicsQuality.Apply çağırır.
    public static void GlowUygula(float guc)
    {
        if (Instance?._env?.Environment is not { } e) return;
        e.GlowEnabled = guc > 0f;
        if (guc > 0f) e.GlowIntensity = guc;
    }

    GunDongusu.GokHali _gok, _gokYazilan;
    double _isikBekle, _gokBekle;
    float _simsek;

    /// Fırtınada çakan şimşek (0..1): ortam ışığı ve sis bir an aydınlanır (HavaDurumu.cs).
    public void Simsek(float guc)
    {
        if (_env == null || guc == _simsek) return;
        _simsek = guc;
        _env.Environment.AmbientLightEnergy = _ortamGuc * (1f + 1.6f * guc) + 0.25f * guc;
        _env.Environment.FogLightEnergy = 1f + 1.3f * guc;
    }
    float _ortamGuc;

    /// bolge: bölgenin paleti (geçişte karışık); günün saati ve hava üstüne uygulanır. gokYaz: gökyüzü de yazılsın mı.
    void Uygula(in BolgePaleti bolge, bool gokYaz = true)
    {
        if (_env == null) return;
        RenderingServer.GlobalShaderParameterSet("stil_kar", _karPayi);
        var e = _env.Environment;
        static Vector3 V(Color c) => new(c.R, c.G, c.B);
        var hava = HavaDurumu.Simdi;
        var p = GunDongusu.Uygula(bolge, GunDongusu.Saat(), hava, out _gok);
        // Havai fişek gösterisinde şehrin üstüne gece iner: fişek gündüz göğünde görünmüyordu. Yer okunur kalır.
        float g = _gece * (1f - _gok.Gece);   // gece zaten karanlıksa yıldızlar kalsın
        if (g > 0f)
        {
            p.GokGuc *= 1f - 0.90f * g;
            p.GunesGuc *= 1f - 0.80f * g;
            p.Gunes = p.Gunes.Lerp(new Color(0.42f, 0.55f, 1f), 0.8f * g);
            p.Ufuk = p.Ufuk.Lerp(new Color(0.05f, 0.07f, 0.16f), g);
            p.Sis = p.Sis.Lerp(new Color(0.03f, 0.045f, 0.11f), g);
            p.Ortam = p.Ortam.Lerp(new Color(0.20f, 0.27f, 0.52f), g);
            p.OrtamGok = Mathf.Lerp(p.OrtamGok, 0.15f, g);
            p.OrtamGuc = Mathf.Lerp(p.OrtamGuc, 0.75f, g);
            p.Bulut *= 1f - g;
            p.Huzme *= 1f - g;
        }
        HavaYaz();
        Gece = _gok.Gece;
        RenderingServer.GlobalShaderParameterSet("stil_altin", _gok.Altin);
        if (gokYaz) GokYaz(p);
        e.AmbientLightColor = Srgb(p.Ortam);
        _ortamGuc = p.OrtamGuc;
        e.AmbientLightEnergy = _ortamGuc * (1f + 1.6f * _simsek) + 0.25f * _simsek;
        e.AmbientLightSkyContribution = p.OrtamGok;
        e.FogLightColor = Srgb(p.Sis);
        e.FogDensity = p.SisYogunluk;
        e.FogHeight = p.SisYukseklik;
        // Grafik kademesi (GraphicsQuality): Pil'de yalnız mesafe sisi, Dengeli'de + yükseklik sisi, Yüksek'te + güneşe
        // doğru parlama. Parlama 0'a inince gölgelendirici varyantı değişir; bu yalnız kademe değişiminde olur.
        var gq = GraphicsQuality.P;
        e.FogHeightDensity = gq.YukseklikSisi ? p.SisYukseklikYogunluk : 0f;
        e.FogSunScatter = gq.GunesParlama ? p.SisGunes : 0f;
        e.FogAerialPerspective = gq.HavaPerspektif;
        _sun.LightColor = Srgb(p.Gunes);
        _sun.LightEnergy = p.GunesGuc * GunesCarpani;
        _sun.RotationDegrees = new Vector3(-p.GunesYukseklik, p.GunesYon, 0);
        // Işık huzmeleri (IsikHuzmesi.cs): güneşe doğru yön, güneşin rengi × bölgenin huzme gücü.
        var gy = _sun.GlobalTransform.Basis.Z.Normalized();
        RenderingServer.GlobalShaderParameterSet("stil_gunes_yon", gy);
        RenderingServer.GlobalShaderParameterSet("stil_huzme", new Vector4(p.Gunes.R, p.Gunes.G, p.Gunes.B, p.Huzme));
        RenderingServer.GlobalShaderParameterSet("stil_doygunluk", p.Doygunluk);
        RenderingServer.GlobalShaderParameterSet("stil_bulut", p.Bulut);
    }

    /// Gece, ıslaklık ve yapay ışığın açık olup olmadığı (Stil/hava.gdshaderinc).
    public void HavaYaz()
    {
        var hava = HavaDurumu.Simdi;
        RenderingServer.GlobalShaderParameterSet("stil_hava", new Vector4(_gok.Gece, hava.Islak, hava.Yagmurlu ? hava.Siddet : 0f, YapayIsik.Acik(_gok.Gece) ? 1f : 0f));
    }

    /// Şu an ne kadar gece (0..1).
    public float Gece { get; private set; }

    void GokYaz(in BolgePaleti p)
    {
        static Vector3 V(Color c) => new(c.R, c.G, c.B);
        _gokYazilan = _gok;
        _sky.SetShaderParameter("renk", V(p.GokRenk));
        _sky.SetShaderParameter("doygunluk", p.GokDoygunluk);
        _sky.SetShaderParameter("guc", p.GokGuc);
        _sky.SetShaderParameter("ufuk", V(p.Ufuk));
        _sky.SetShaderParameter("pus", p.GokPus);
        // Gökyüzünün altı (ufkun altı) ortam ışığının "alt" rengi: yere bakan yüzler bunu alır.
        _sky.SetShaderParameter("alt", V(p.OrtamAlt));
        _sky.SetShaderParameter("gece", _gok.Gece);
        _sky.SetShaderParameter("altin", _gok.Altin);
        _sky.SetShaderParameter("gokkusagi", _gok.Gokkusagi);
        _sky.SetShaderParameter("kapali", _gok.Kapali);
        _sky.SetShaderParameter("gunes_yon", _gok.GunesYon);
        _sky.SetShaderParameter("ay_yon", _gok.AyYon);
        _sky.SetShaderParameter("donus", GokGunesU - 0.5f - Mathf.Atan2(_gok.GunesYon.X, -_gok.GunesYon.Z) / Mathf.Tau);
    }

    /// Bölgeyi hemen ya da 2 sn'lik geçişle değiştirir. key: harita id'si (bolge_paletleri.json'daki anahtar).
    public void Gec(string key, bool hemen = false)
    {
        if (string.IsNullOrEmpty(key) || !Yukle().ContainsKey(key)) key = "varsayilan";
        if (key == _key && !hemen) return;
        _key = key;
        _from = _now;
        _to = Palet(key);
        _t = hemen ? 1f : 0f;
        if (!hemen) return;
        _now = _to;
        YagisGecir(1f);
        Uygula(_now);
    }

    /// Karakterin bulunduğu haritanın palet anahtarı; bilinmiyorsa null.
    static string Bulunulan()
    {
        var me = LocalPlayer.Instance;
        if (!GameDB.Ready || me == null || GameDB.MapAt(me.Position.X, me.Position.Z) is not { } map) return null;
        return Anahtar(map.Id, me.Position.X, me.Position.Z, me.Position.Z - map.Min.Z);
    }

    /// Haritanın içindeki yere göre palet: Jungle'ın aşamaları ve şehrin surlarının içi ("<harita>_sehir").
    public static string Anahtar(int harita, float x, float z, float yerelZ)
    {
        if (harita == JungleDekor.MapId) return JungleDekor.PaletAnahtari(yerelZ);
        if (KuleSahnesi.Mi(harita)) return KuleSahnesi.PaletAnahtari();   // her kuşağın kendi göğü
        return SehirSusleri.Icinde(harita, x, z) ? harita + "_sehir" : harita.ToString();
    }

    /// Yükleme ekranı kapanırken: bulunulan haritanın paletine beklemeden geç.
    public void HemenGec()
    {
        if (SabitBolge == null && Bulunulan() is { } k) Gec(k, true);
    }

    public override void _Process(double delta)
    {
        _check -= delta;
        if (_check <= 0)
        {
            _check = 0.5;
            if (SabitBolge != null) Gec(SabitBolge, _key != SabitBolge);
            else if (Bulunulan() is { } k) Gec(k);
        }
        if (_t < 1f)
        {
            _t = Mathf.Min(1f, _t + (float)delta / GecisSuresi);
            float s = _t * _t * (3f - 2f * _t);
            _now = BolgePaleti.Lerp(_from, _to, s);
            YagisGecir((float)delta / GecisSuresi);
            Uygula(_now);
            return;
        }
        // Gün döngüsü ve hava: ışık saniyede dört kez, gökyüzü en çok iki saniyede bir ve değiştiyse.
        // Kar ve gösterinin gecesi değişirken gökyüzü de her adımda yazılır (birkaç saniye sürer).
        YagisGecir((float)delta / YagisSuresi);
        _isikBekle -= delta;
        _gokBekle -= delta;
        if (_isikBekle > 0) return;
        _isikBekle = 0.25;
        bool gok = _gokBekle <= 0 && !_gok.Yakin(_gokYazilan) || _gece != _geceYazilan;
        if (gok) (_gokBekle, _geceYazilan) = (2, _gece);
        Uygula(_now, gok);
    }

    const float YagisSuresi = 8f;
    float _geceYazilan;

    /// Karın beyazını ve gösterinin gecesini istenen değere adım kadar yaklaştırır; değiştiyse true.
    bool YagisGecir(float adim)
    {
        float kar = Mathf.MoveToward(_karPayi, Hava.Bolgede(_key) == Hava.Yagis.Kar ? KarGucu : 0f, adim);
        float gece = Mathf.MoveToward(_gece, HavaiFisek.Gece ? 1f : 0f, adim * 2f);
        if (kar == _karPayi && gece == _gece) return false;
        (_karPayi, _gece) = (kar, gece);
        return true;
    }
}
