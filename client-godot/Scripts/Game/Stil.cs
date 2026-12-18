// Oyunun tek görsel stili (Stil/ klasörü):
//   Stil       modellerin malzemesini yüklenirken ortak toon gölgelendiricisine (Stil/toon.gdshader) çevirir.
//              Canavar, karakter, NPC, binek, bina ve doğa modelleri hep buradan geçer (Mat.Toon / Stil.Uygula).
//   StilOrtam  gökyüzü, sis, güneş ve ortam ışığını tek yerden yönetir. Her bölgenin paleti
//              Stil/bolge_paletleri.json'da; karakter başka bölgeye geçince 2 sn'de yumuşakça o bölgeninkine döner.
//              Paletin 6 rengi ve gölge rengi global shader uniform'u olarak bütün toon malzemelere gider.
// Compatibility çizici (telefon) için: custom light(), global uniform; düşük grafikte (GraphicsQuality) rim ve
// palet çekme kapanır (stil_kalite = 0).

using System.Collections.Generic;
using Godot;

public static class Stil
{
    /// Modelin türü: kenar parlaklığı ve renk çekme gücü türe göre (karakter uzaktan seçilsin, ağaç sakin kalsın).
    public enum Tur { Karakter, Canavar, Npc, Binek, Bina, Doga }

    public const string ShaderPath = "res://Stil/toon.gdshader";
    public const string IkiYuzPath = "res://Stil/toon_iki_yuz.gdshader";

    static Shader _tek, _iki;
    static readonly Dictionary<(ulong, Tur, Color), ShaderMaterial> Cache = new();

    static Shader Tek => _tek ??= ResourceLoader.Exists(ShaderPath) ? GD.Load<Shader>(ShaderPath) : null;
    static Shader Iki => _iki ??= ResourceLoader.Exists(IkiYuzPath) ? GD.Load<Shader>(IkiYuzPath) : null;

    /// (palet çekme, kenar parlaklığı) türe göre.
    static (float palet, float rim) Ayar(Tur t) => t switch
    {
        Tur.Karakter => (0.15f, 1.0f),
        Tur.Canavar => (0.30f, 0.8f),
        Tur.Npc => (0.20f, 0.7f),
        Tur.Binek => (0.25f, 0.7f),
        Tur.Bina => (0.25f, 0.25f),
        _ => (0.35f, 0.0f),
    };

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
        var sh = iki ? Iki : Tek;
        if (sh == null) return src;
        var (palet, rim) = Ayar(tur);
        var m = new ShaderMaterial { Shader = sh, ResourceName = "toon_" + bm.ResourceName };
        if (bm.AlbedoTexture != null) m.SetShaderParameter("albedo_tex", bm.AlbedoTexture);
        m.SetShaderParameter("albedo_color", bm.AlbedoColor * tc);
        m.SetShaderParameter("vertex_renk", bm.VertexColorUseAsAlbedo ? 1f : 0f);
        m.SetShaderParameter("palet_guc", palet);
        m.SetShaderParameter("rim_guc", rim);
        if (bm.EmissionEnabled) m.SetShaderParameter("emission_color", bm.Emission * bm.EmissionEnergyMultiplier);
        if (iki) m.SetShaderParameter("alpha_scissor", cut ? bm.AlphaScissorThreshold : 0f);
        if (bill) m.SetShaderParameter("billboard_y", 1f);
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
    /// guc 0 ise ton kalkar. rim: kenar parlaklığının rengi (null: beyaz).
    public static void Ton(Node n, Color ton, float guc, Color? rim = null, float rimGuc = -1f)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                if (mi.GetActiveMaterial(i) is ShaderMaterial sm && (sm.Shader == Tek || sm.Shader == Iki))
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

    /// Düşük grafikte ağır kısımlar (rim, palet çekme) kapanır.
    public static void KaliteUygula(bool dusuk) =>
        RenderingServer.GlobalShaderParameterSet("stil_kalite", dusuk ? 0f : 1f);
}

/// Bir bölgenin görünüşü (Stil/bolge_paletleri.json'daki bir satır), doğrusal renk uzayında.
public struct BolgePaleti
{
    public string Ad;
    public Color Ust, Ufuk, Sis, Gunes, Ortam, Golge;
    public float SisYogunluk, GunesGuc, OrtamGuc, PaletGuc, Doygunluk;
    public Color[] Palet;

    public static BolgePaleti Lerp(in BolgePaleti a, in BolgePaleti b, float t)
    {
        var r = new BolgePaleti
        {
            Ad = t < 0.5f ? a.Ad : b.Ad,
            Ust = a.Ust.Lerp(b.Ust, t), Ufuk = a.Ufuk.Lerp(b.Ufuk, t), Sis = a.Sis.Lerp(b.Sis, t),
            Gunes = a.Gunes.Lerp(b.Gunes, t), Ortam = a.Ortam.Lerp(b.Ortam, t), Golge = a.Golge.Lerp(b.Golge, t),
            SisYogunluk = Mathf.Lerp(a.SisYogunluk, b.SisYogunluk, t), GunesGuc = Mathf.Lerp(a.GunesGuc, b.GunesGuc, t),
            OrtamGuc = Mathf.Lerp(a.OrtamGuc, b.OrtamGuc, t), PaletGuc = Mathf.Lerp(a.PaletGuc, b.PaletGuc, t),
            Doygunluk = Mathf.Lerp(a.Doygunluk, b.Doygunluk, t),
            Palet = new Color[6],
        };
        for (int i = 0; i < 6; i++) r.Palet[i] = a.Palet[i].Lerp(b.Palet[i], t);
        return r;
    }
}

/// Gökyüzü, sis, güneş ve ortam ışığı: dünyada tek tane (WorldBuilder kurar). Karakterin bulunduğu haritanın
/// paletine 2 sn'de geçer. GraphicsQuality.Sun buradaki güneştir (gölge ayarı oradan).
public partial class StilOrtam : Node3D
{
    public const string PalettePath = "res://Stil/bolge_paletleri.json";
    public const float GecisSuresi = 2f;

    public static StilOrtam Instance { get; private set; }

    static Dictionary<string, BolgePaleti> _paletler;

    WorldEnvironment _env;
    ProceduralSkyMaterial _sky;
    DirectionalLight3D _sun;
    BolgePaleti _now, _from, _to;
    float _t = 1f;
    string _key = "";
    double _check;

    /// Şimdi gösterilen (geçiş sırasında karışık) palet.
    public BolgePaleti Simdi => _now;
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
            Ust = Renk("ust", "#3d73c7"), Ufuk = Renk("ufuk", "#bdcfde"), Sis = Renk("sis", "#bdcfde"),
            Gunes = Renk("gunes", "#fff0d6"), Ortam = Renk("ortam", "#9a9a94"), Golge = Renk("golge", "#8a92b4"),
            SisYogunluk = Sayi("sis_yogunluk", 0.0009f), GunesGuc = Sayi("gunes_guc", 1.3f), OrtamGuc = Sayi("ortam_guc", 0.55f),
            PaletGuc = Sayi("palet_guc", 1f), Doygunluk = Sayi("doygunluk", 1f),
            Palet = new Color[6],
        };
        var arr = Al("palet");
        var list = arr.VariantType == Variant.Type.Array ? arr.AsGodotArray() : new Godot.Collections.Array();
        for (int i = 0; i < 6; i++)
            p.Palet[i] = i < list.Count ? Lin(GameDB.ParseColor(list[i].AsString(), Colors.Gray)) : Colors.Gray;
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

    /// Gökyüzü, ışık ve sis. Telefon için (Compatibility çizici): SSAO, SSR, glow yok; sadece gökyüzü, mesafe sisi,
    /// ton eşleme ve renk ayarı (bunlar zaten son geçişte yapılıyor, ek çizim maliyeti yok).
    void Kur()
    {
        _sky = new ProceduralSkyMaterial { SkyCurve = 0.12f, GroundCurve = 0.05f, SunAngleMax = 25f };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky, RadianceSize = Sky.RadianceSizeEnum.Size64 },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.92f,
            TonemapWhite = 6f,
            FogEnabled = true,
            FogLightEnergy = 1f,
            FogSkyAffect = 0.12f,
            FogAerialPerspective = 0.2f,
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.1f,
            AdjustmentContrast = 1.06f,
        };
        _env = new WorldEnvironment { Name = "Ortam", Environment = env };
        AddChild(_env);

        // Güneş: öğleden sonra, yandan; tepeler ve duvarlar gölgeli yüzüyle seçilsin.
        _sun = new DirectionalLight3D { Name = "Gunes", ShadowEnabled = true, DirectionalShadowMaxDistance = 60f };
        AddChild(_sun);
        _sun.RotationDegrees = new Vector3(-40, -38, 0);
        GraphicsQuality.Sun = _sun;
        GraphicsQuality.ApplySun();
    }

    void Uygula(in BolgePaleti p)
    {
        if (_env == null) return;
        var e = _env.Environment;
        var ufuk = Srgb(p.Ufuk);
        _sky.SkyTopColor = Srgb(p.Ust);
        _sky.SkyHorizonColor = ufuk;
        _sky.GroundHorizonColor = ufuk;
        _sky.GroundBottomColor = ufuk.Darkened(0.12f);
        e.AmbientLightColor = Srgb(p.Ortam);
        e.AmbientLightEnergy = p.OrtamGuc;
        e.FogLightColor = Srgb(p.Sis);
        e.FogDensity = p.SisYogunluk;
        _sun.LightColor = Srgb(p.Gunes);
        _sun.LightEnergy = p.GunesGuc;
        for (int i = 0; i < 6; i++)
            RenderingServer.GlobalShaderParameterSet("stil_palet_" + i, new Vector3(p.Palet[i].R, p.Palet[i].G, p.Palet[i].B));
        RenderingServer.GlobalShaderParameterSet("stil_golge", new Vector3(p.Golge.R, p.Golge.G, p.Golge.B));
        RenderingServer.GlobalShaderParameterSet("stil_palet_guc", p.PaletGuc);
        RenderingServer.GlobalShaderParameterSet("stil_doygunluk", p.Doygunluk);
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
        if (hemen) { _now = _to; Uygula(_now); }
    }

    public override void _Process(double delta)
    {
        _check -= delta;
        if (_check <= 0)
        {
            _check = 0.5;
            var me = LocalPlayer.Instance;
            if (SabitBolge != null) Gec(SabitBolge, _key != SabitBolge);
            else if (GameDB.Ready && me != null && GameDB.MapAt(me.Position.X, me.Position.Z) is { } map)
                Gec(map.Id.ToString());
        }
        if (_t < 1f)
        {
            _t = Mathf.Min(1f, _t + (float)delta / GecisSuresi);
            float s = _t * _t * (3f - 2f * _t);
            _now = BolgePaleti.Lerp(_from, _to, s);
            Uygula(_now);
        }
    }
}
