// Oyunun tek görsel stili (Stil/ klasörü):
//   Stil       modellerin malzemesini yüklenirken ortak toon gölgelendiricisine (Stil/toon.gdshader) çevirir.
//              Canavar, karakter, NPC, binek, bina ve doğa modelleri hep buradan geçer (Mat.Toon / Stil.Uygula).
//   StilOrtam  gökyüzü, sis, güneş ve ortam ışığını tek yerden yönetir. Her bölgenin paleti
//              Stil/bolge_paletleri.json'da; karakter başka bölgeye geçince 2 sn'de yumuşakça o bölgeninkine döner.
//              Paletin 6 rengi ve gölge rengi global shader uniform'u olarak bütün toon malzemelere gider.
//              Atmosfer (0.67.0): yükseklik sisi (çukur ve vadide biriken alçak sis), güneşe doğru sis parlaması,
//              alçak ve sıcak güneş (yönü paletten), ortam ışığı gökyüzünden (üst: gökyüzü, alt: ortam_alt),
//              bölge renk tablosu (LUT, Stil/lut/), ağaç arası ışık huzmeleri (IsikHuzmesi.cs), Orta ve Yüksek'te glow,
//              Yüksek'te hava perspektifi.
//              Hepsi bölge geçişinde 2 sn'de yumuşakça geçer (renk tablosu da iki tablo karıştırılarak).
// Çizici Mobile (Vulkan); Vulkan'ı olmayan telefonda Compatibility'ye (OpenGL) düşülür, shader'lar ikisinde de çalışır:
// custom light(), global uniform. SSAO, SSR, SDFGI, volumetrik sis Mobile'da yok, kullanılmaz. Düşük grafikte (GraphicsQuality) rim
// ve palet çekme kapanır (stil_kalite = 0).

using System.Collections.Generic;
using Godot;

public static class Stil
{
    /// Modelin türü: kenar parlaklığı ve renk çekme gücü türe göre (karakter uzaktan seçilsin, ağaç sakin kalsın).
    public enum Tur { Karakter, Canavar, Npc, Binek, Bina, Doga }

    public const string ShaderPath = "res://Stil/toon.gdshader";
    public const string IkiYuzPath = "res://Stil/toon_iki_yuz.gdshader";
    public const string AyrintiPath = "res://Stil/toon_ayrinti.gdshader";

    public const string AyrintiTekPath = "res://Stil/toon_ayrinti_tek.gdshader";

    static Shader _tek, _iki, _ayrinti, _ayrintiTek;
    static readonly Dictionary<(ulong, Tur, Color), ShaderMaterial> Cache = new();

    /// Harita boşaltılınca (HaritaYukleyici.cs): eski haritanın malzemeleri ve dokuları bırakılır. Ekrandaki modeller kendi
    /// malzemelerini tutmaya devam eder.
    public static void Bosalt() => Cache.Clear();

    static Shader Tek => _tek ??= ResourceLoader.Exists(ShaderPath) ? GD.Load<Shader>(ShaderPath) : null;
    static Shader Iki => _iki ??= ResourceLoader.Exists(IkiYuzPath) ? GD.Load<Shader>(IkiYuzPath) : null;
    static Shader Ayrinti => _ayrinti ??= ResourceLoader.Exists(AyrintiPath) ? GD.Load<Shader>(AyrintiPath) : null;
    static Shader AyrintiTek => _ayrintiTek ??= ResourceLoader.Exists(AyrintiTekPath) ? GD.Load<Shader>(AyrintiTekPath) : null;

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
        // Normal haritası olan (kesmesiz) model: kabartma ve metal parlaması gösteren sürüm (tools/meshy/doku_ayrinti.py).
        bool ayrinti = !cut && !bill && bm.NormalTexture != null && Ayrinti != null;
        // Karakter ve zırh hep iki yüzlü (açık etek ve yaka içleri); diğerlerinde malzemenin kendi ayarı geçerli.
        if (ayrinti) sh = iki || tur == Tur.Karakter || AyrintiTek == null ? Ayrinti : AyrintiTek;
        if (sh == null) return src;
        var (palet, rim) = Ayar(tur);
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
        m.SetShaderParameter("vertex_renk", bm.VertexColorUseAsAlbedo ? 1f : 0f);
        m.SetShaderParameter("palet_guc", palet);
        m.SetShaderParameter("rim_guc", rim);
        if (bm.EmissionEnabled) m.SetShaderParameter("emission_color", bm.Emission * bm.EmissionEnergyMultiplier);
        if (iki && !ayrinti) m.SetShaderParameter("alpha_scissor", cut ? bm.AlphaScissorThreshold : 0f);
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

    /// Düşük grafikte ağır kısımlar (rim, palet çekme) kapanır.
    public static void KaliteUygula(bool dusuk) =>
        RenderingServer.GlobalShaderParameterSet("stil_kalite", dusuk ? 0f : 1f);
}

/// Bir bölgenin görünüşü (Stil/bolge_paletleri.json'daki bir satır), doğrusal renk uzayında.
public struct BolgePaleti
{
    public string Ad;
    public Color Ust, Ufuk, Sis, Gunes, Ortam, Golge, OrtamAlt;
    public float SisYogunluk, GunesGuc, OrtamGuc, PaletGuc, Doygunluk;
    public float SisYukseklik, SisYukseklikYogunluk, SisGunes, GunesYukseklik, GunesYon, OrtamGok, Huzme, Yumusak;
    public Color[] Palet;
    /// Renk tablosunun adı (Stil/lut/<ad>.png) ve verisi (32³ RGB8, mavi dilim × yeşil satır × kırmızı); boşsa tablo yok.
    public string Lut;
    public byte[] LutVeri;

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
            OrtamAlt = a.OrtamAlt.Lerp(b.OrtamAlt, t),
            SisYukseklik = Mathf.Lerp(a.SisYukseklik, b.SisYukseklik, t),
            SisYukseklikYogunluk = Mathf.Lerp(a.SisYukseklikYogunluk, b.SisYukseklikYogunluk, t),
            SisGunes = Mathf.Lerp(a.SisGunes, b.SisGunes, t),
            GunesYukseklik = Mathf.Lerp(a.GunesYukseklik, b.GunesYukseklik, t),
            GunesYon = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(a.GunesYon), Mathf.DegToRad(b.GunesYon), t)),
            OrtamGok = Mathf.Lerp(a.OrtamGok, b.OrtamGok, t),
            Huzme = Mathf.Lerp(a.Huzme, b.Huzme, t),
            Yumusak = Mathf.Lerp(a.Yumusak, b.Yumusak, t),
            // Renk tablosu burada karışmaz (her karede 32³ karıştırmak pahalı); StilOrtam ayrıca karıştırır.
            Lut = t < 0.5f ? a.Lut : b.Lut, LutVeri = t < 0.5f ? a.LutVeri : b.LutVeri,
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
    public const string LutDir = "res://Stil/lut/";
    public const int LutN = 32;
    public const float GecisSuresi = 2f;
    /// Renk tablosu geçişte saniyede kaç kez yeniden karıştırılır (32³ = 32768 renk; telefonda ~0.3 ms).
    const float LutHz = 15f;

    public static StilOrtam Instance { get; private set; }

    static Dictionary<string, BolgePaleti> _paletler;

    WorldEnvironment _env;
    ProceduralSkyMaterial _sky;
    DirectionalLight3D _sun;
    BolgePaleti _now, _from, _to;
    float _t = 1f;
    string _key = "";
    double _check;
    ImageTexture3D _lut;
    readonly Godot.Collections.Array<Image> _lutDilim = new();
    byte[] _lutKarisim;
    float _lutSon = -1f;   // en son yazılan karışım oranı
    double _lutSaat;
    static byte[] _kimlik;
    static readonly Dictionary<string, byte[]> LutCache = new();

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
        LutYaz(_now.LutVeri, _now.LutVeri, 0f);
        _lutSon = 1f;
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
            OrtamAlt = Renk("ortam_alt", "#6e6a52"),
            SisYukseklik = Sayi("sis_yukseklik", 0f), SisYukseklikYogunluk = Sayi("sis_yukseklik_yogunluk", 0f),
            // 0'a inerse çizici gölgelendiriciyi yeniden derler (takılma): en az 0.02.
            SisGunes = Mathf.Max(0.02f, Sayi("sis_gunes", 0.15f)),
            GunesYukseklik = Mathf.Clamp(Sayi("gunes_yukseklik", 40f), 5f, 85f), GunesYon = Sayi("gunes_yon", -38f),
            OrtamGok = Mathf.Clamp(Sayi("ortam_gok", 0f), 0f, 1f),
            Yumusak = Mathf.Clamp(Sayi("yumusak", 0f), 0f, 1f), Huzme = Mathf.Max(0f, Sayi("huzme", 0f)),
            Lut = Al("lut").VariantType == Variant.Type.String ? Al("lut").AsString() : "",
            Palet = new Color[6],
        };
        p.LutVeri = LutOku(p.Lut);
        var arr = Al("palet");
        var list = arr.VariantType == Variant.Type.Array ? arr.AsGodotArray() : new Godot.Collections.Array();
        for (int i = 0; i < 6; i++)
            p.Palet[i] = i < list.Count ? Lin(GameDB.ParseColor(list[i].AsString(), Colors.Gray)) : Colors.Gray;
        return p;
    }

    /// Stil/lut/<ad>.png (1024x32 yatay şerit, tools/lut/lut_uret.py) → 32³ RGB8 (mavi dilim, yeşil satır, kırmızı).
    /// Yoksa ya da bozuksa null (o bölgede renk tablosu yok: kimlik tablosu kullanılır).
    static byte[] LutOku(string ad)
    {
        if (string.IsNullOrEmpty(ad)) return null;
        if (LutCache.TryGetValue(ad, out var c)) return c;
        byte[] veri = null;
        string path = LutDir + ad + ".png";
        if (ResourceLoader.Exists(path) && ResourceLoader.Load(path) is Image src)
        {
            var img = (Image)src.Duplicate();
            if (img.IsCompressed()) img.Decompress();
            img.Convert(Image.Format.Rgb8);
            if (img.GetWidth() == LutN * LutN && img.GetHeight() == LutN)
            {
                var px = img.GetData();
                var ham = new byte[LutN * LutN * LutN * 3];
                for (int b = 0; b < LutN; b++)
                    for (int g = 0; g < LutN; g++)
                        System.Array.Copy(px, (g * LutN * LutN + b * LutN) * 3, ham, ((b * LutN + g) * LutN) * 3, LutN * 3);
                veri = Merkeze(ham);
            }
            else GD.PushWarning($"[Stil] renk tablosu {path} 1024x32 değil, kullanılmadı");
        }
        else GD.PushWarning($"[Stil] renk tablosu yok: {path}");
        LutCache[ad] = veri;
        return veri;
    }

    /// Godot renk düzeltmede rengi doğrudan doku koordinatı olarak kullanır (0 → ilk hücrenin kenarı, 1 → son hücrenin
    /// kenarı). Standart LUT dosyasında ise i. hücre i/31 rengine aittir. Düzeltilmezse koyu tonlar ~%30 kararır.
    /// Bu yüzden tablo okunurken her hücreye kendi merkezinin ((i + 0.5) / 32) değeri yazılır (dosya üç doğrusal
    /// aradeğerlemeyle örneklenir).
    static byte[] Merkeze(byte[] ham)
    {
        int n = LutN;
        var o = new byte[ham.Length];
        float Al(int r, int g, int b, int k) => ham[((b * n + g) * n + r) * 3 + k];
        for (int b = 0, i = 0; b < n; b++)
            for (int g = 0; g < n; g++)
                for (int r = 0; r < n; r++, i += 3)
                {
                    float fr = (r + 0.5f) / n * (n - 1), fg = (g + 0.5f) / n * (n - 1), fb = (b + 0.5f) / n * (n - 1);
                    int r0 = (int)fr, g0 = (int)fg, b0 = (int)fb;
                    int r1 = System.Math.Min(r0 + 1, n - 1), g1 = System.Math.Min(g0 + 1, n - 1), b1 = System.Math.Min(b0 + 1, n - 1);
                    float tr = fr - r0, tg = fg - g0, tb = fb - b0;
                    for (int k = 0; k < 3; k++)
                    {
                        float c00 = Mathf.Lerp(Al(r0, g0, b0, k), Al(r1, g0, b0, k), tr);
                        float c10 = Mathf.Lerp(Al(r0, g1, b0, k), Al(r1, g1, b0, k), tr);
                        float c01 = Mathf.Lerp(Al(r0, g0, b1, k), Al(r1, g0, b1, k), tr);
                        float c11 = Mathf.Lerp(Al(r0, g1, b1, k), Al(r1, g1, b1, k), tr);
                        float v = Mathf.Lerp(Mathf.Lerp(c00, c10, tg), Mathf.Lerp(c01, c11, tg), tb);
                        o[i + k] = (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
                    }
                }
        return o;
    }

    /// Rengi değiştirmeyen tablo (hücre merkezli, Merkeze ile aynı düzen).
    static byte[] Kimlik()
    {
        if (_kimlik != null) return _kimlik;
        _kimlik = new byte[LutN * LutN * LutN * 3];
        for (int b = 0, i = 0; b < LutN; b++)
            for (int g = 0; g < LutN; g++)
                for (int r = 0; r < LutN; r++, i += 3)
                {
                    _kimlik[i] = (byte)Mathf.RoundToInt((r + 0.5f) / LutN * 255f);
                    _kimlik[i + 1] = (byte)Mathf.RoundToInt((g + 0.5f) / LutN * 255f);
                    _kimlik[i + 2] = (byte)Mathf.RoundToInt((b + 0.5f) / LutN * 255f);
                }
        return _kimlik;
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
    /// yok (Mobile'da çalışmaz); gökyüzü, mesafe/yükseklik sisi, ton eşleme (ACES) ve renk ayarı (son geçişte, ek çizim
    /// yok). Glow ve hava perspektifi kademeye göre (GraphicsQuality).
    void Kur()
    {
        _sky = new ProceduralSkyMaterial { SkyCurve = 0.12f, GroundCurve = 0.05f, SunAngleMax = 25f };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky, RadianceSize = Sky.RadianceSizeEnum.Size64 },
            // Ortam ışığı gökyüzünden (yüzeyin baktığı yöne göre: yukarı bakan gökyüzünün tepesini, aşağı bakan
            // ortam_alt'ı alır), paletin ortam_gok oranında sabit renkle karışır. Gökyüzü haritası yansıma için
            // zaten hesaplanıyordu; ek maliyet piksel başına bir doku okuması.
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.92f,
            TonemapWhite = 6f,
            FogEnabled = true,
            FogLightEnergy = 1f,
            FogSkyAffect = 0.12f,
            // FogAerialPerspective yalnız Mobile çizicide çalışır (Compatibility'de etkisiz); kademeye göre Uygula'da.
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.1f,
            AdjustmentContrast = 1.06f,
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
        // Bölge renk tablosu (LUT): son geçişte (renk ayarı zaten açık) tek 3D doku okuması.
        for (int i = 0; i < LutN; i++) _lutDilim.Add(Image.CreateEmpty(LutN, LutN, false, Image.Format.Rgb8));
        _lut = new ImageTexture3D();
        _lut.Create(Image.Format.Rgb8, LutN, LutN, LutN, false, _lutDilim);
        env.AdjustmentColorCorrection = _lut;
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

    /// Bölge paletlerindeki güneş gücü Compatibility çizicide ayarlandı. Orada gölgeli güneş ayrı bir geçişte çizilip
    /// ekrana sRGB'de eklendiği için sahne gerçek değerinden ~%30 parlak görünüyordu (Orta ve Yüksek'te; Düşük'te gölge
    /// yok, o fark yoktu). Mobile ışığı doğru topluyor; oyuncunun alıştığı parlaklık için güneş bu oranda güçlenir.
    /// Vulkan'ı olmayan telefonda (Compatibility'ye düşülünce) gölgeli kademede eski davranış sürdüğü için çarpan 1.
    /// 1,5: 5 bölgede Compatibility/Orta ile Mobile'ın ortalama parlaklığı karşılaştırılarak seçildi (0.104.0).
    public const float MobileGunesCarpani = 1.5f;

    static float GunesCarpani =>
        GraphicsQuality.OpenGlGeriDustu && GraphicsQuality.P.Golge ? 1f : MobileGunesCarpani;

    /// Grafik kademesi değişince sisi şimdiki paletle yeniden kurar (GraphicsQuality.Apply).
    public void SisKalitesi()
    {
        if (_now.Palet != null) Uygula(_now);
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

    /// Renk tablosunu iki bölgenin tablosundan karıştırıp 3D dokuya yazar (t: 0 → a, 1 → b).
    void LutYaz(byte[] a, byte[] b, float t)
    {
        a ??= Kimlik();
        b ??= Kimlik();
        byte[] src;
        if (t <= 0f || a == b) src = a;
        else if (t >= 1f) src = b;
        else
        {
            _lutKarisim ??= new byte[a.Length];
            int k = (int)(t * 256f);
            for (int i = 0; i < a.Length; i++) _lutKarisim[i] = (byte)((a[i] * (256 - k) + b[i] * k) >> 8);
            src = _lutKarisim;
        }
        int dilim = LutN * LutN * 3;
        for (int z = 0; z < LutN; z++)
        {
            var d = new byte[dilim];
            System.Array.Copy(src, z * dilim, d, 0, dilim);
            _lutDilim[z].SetData(LutN, LutN, false, Image.Format.Rgb8, d);
        }
        _lut.Update(_lutDilim);
    }

    void Uygula(in BolgePaleti p)
    {
        if (_env == null) return;
        var e = _env.Environment;
        var ufuk = Srgb(p.Ufuk);
        _sky.SkyTopColor = Srgb(p.Ust);
        _sky.SkyHorizonColor = ufuk;
        _sky.GroundHorizonColor = ufuk;
        // Gökyüzünün altı (ufkun altı) ortam ışığının "alt" rengi: yere bakan yüzler bunu alır.
        _sky.GroundBottomColor = Srgb(p.OrtamAlt);
        e.AmbientLightColor = Srgb(p.Ortam);
        e.AmbientLightEnergy = p.OrtamGuc;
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
        for (int i = 0; i < 6; i++)
            RenderingServer.GlobalShaderParameterSet("stil_palet_" + i, new Vector3(p.Palet[i].R, p.Palet[i].G, p.Palet[i].B));
        RenderingServer.GlobalShaderParameterSet("stil_golge", new Vector3(p.Golge.R, p.Golge.G, p.Golge.B));
        RenderingServer.GlobalShaderParameterSet("stil_palet_guc", p.PaletGuc);
        RenderingServer.GlobalShaderParameterSet("stil_doygunluk", p.Doygunluk);
        RenderingServer.GlobalShaderParameterSet("stil_yumusak", p.Yumusak);
    }

    /// Bölgeyi hemen ya da 2 sn'lik geçişle değiştirir. key: harita id'si (bolge_paletleri.json'daki anahtar).
    public void Gec(string key, bool hemen = false)
    {
        if (string.IsNullOrEmpty(key) || !Yukle().ContainsKey(key)) key = "varsayilan";
        if (key == _key && !hemen) return;
        _key = key;
        _from = _now;
        // Önceki geçiş yarıdaysa renk tablosu da o andaki karışımdan başlasın (sıçramasın).
        if (_lutKarisim != null && _lutSon > 0f && _lutSon < 1f) _from.LutVeri = (byte[])_lutKarisim.Clone();
        _to = Palet(key);
        _t = hemen ? 1f : 0f;
        _lutSon = -1f;
        if (hemen) { _now = _to; Uygula(_now); LutYaz(_to.LutVeri, _to.LutVeri, 1f); _lutSon = 1f; }
    }

    /// Karakterin bulunduğu haritanın palet anahtarı; bilinmiyorsa null.
    static string Bulunulan()
    {
        var me = LocalPlayer.Instance;
        if (!GameDB.Ready || me == null || GameDB.MapAt(me.Position.X, me.Position.Z) is not { } map) return null;
        return map.Id == JungleDekor.MapId ? JungleDekor.PaletAnahtari(me.Position.Z - map.Min.Z) : map.Id.ToString();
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
            Uygula(_now);
        }
        // Renk tablosu saniyede LutHz kez (ve geçişin sonunda kesin olarak) karıştırılır.
        _lutSaat -= delta;
        if (_lutSon < 1f && (_t >= 1f || _lutSaat <= 0))
        {
            _lutSaat = 1.0 / LutHz;
            float s = _t * _t * (3f - 2f * _t);
            LutYaz(_from.LutVeri, _to.LutVeri, s);
            _lutSon = _t >= 1f ? 1f : s;
        }
    }
}
