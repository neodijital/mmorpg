// PvP'de okunabilirlik: ırk renkleri, sınıf ve kontrol simgeleri (game-icons.net, CC BY 3.0; yazarlar jenerikte),
// PvP haritasında ayak altındaki ırk halkası ve omuzlukları, etkilerin kalan süresi.
//   İnsan: mavi-altın, Elf: yeşil-gümüş. Öbür ırktan oyuncunun adı ırkının renginde, kendi ırkın beyaz (NameTag).
//   PvP haritasında (haritalar.yaml → pvp: true) her oyuncunun ayağının altında ırk renginde ince bir halka, omuzlarında
//   ırk renginde omuzluk ve kenar parlaklığı ırk renginde (PvpIsaret).
//   Kontrol etkileri (sersem, don, kok/kafes, kor, yavas, susturma) başın üstünde ve HUD'da simge + kalan süre.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public static class Irk
{
    /// İnsan: mavi gövde, altın kenar. Elf: yeşil gövde, gümüş kenar.
    public static readonly Color InsanAna = new(0.30f, 0.55f, 1f);
    public static readonly Color InsanIkinci = new(0.95f, 0.75f, 0.30f);
    public static readonly Color ElfAna = new(0.30f, 0.85f, 0.45f);
    public static readonly Color ElfIkinci = new(0.82f, 0.86f, 0.90f);

    public static Color Ana(Faction f) => f == Faction.Second ? ElfAna : InsanAna;
    public static Color Ikinci(Faction f) => f == Faction.Second ? ElfIkinci : InsanIkinci;

    /// Ad etiketinin rengi: öbür ırk kendi ırk renginde, kendi ırkın (ya da ırk bilinmiyorsa) beyaz.
    public static Color AdRengi(Faction kisi, Faction ben) =>
        ben != Faction.None && kisi != Faction.None && kisi != ben ? Ana(kisi) : Colors.White;

    /// Ad etiketinin dış çizgisi: öbür ırkta ırkın ikinci rengi (altın / gümüş), koyulaştırılmış.
    public static Color AdCizgi(Faction kisi, Faction ben) =>
        ben != Faction.None && kisi != Faction.None && kisi != ben
            ? Ikinci(kisi).Darkened(0.55f) with { A = 0.95f } : new Color(0, 0, 0, 0.85f);

    /// Bulunduğu yer PvP haritası mı.
    public static bool PvpHaritasi(Vector3 p) => GameDB.Ready && GameDB.MapAt(p.X, p.Z) is { Pvp: true };
}

/// game-icons.net simgeleri (Simgeler/ klasörü, beyaz; rengi Modulate ile verilir).
public static class Simge
{
    public const string Dir = "res://Simgeler/";
    static readonly Dictionary<string, Texture2D> Cache = new();

    /// Simgeler/ altındaki "grup/ad" (ör. "kontrol/don"); dosya yoksa null.
    public static Texture2D Al(string yol)
    {
        if (Cache.TryGetValue(yol, out var t)) return t;
        string p = Dir + yol + ".svg";
        t = ResourceLoader.Exists(p) ? ResourceLoader.Load<Texture2D>(p) : null;
        Cache[yol] = t;
        return t;
    }

    public static Texture2D Sinif(CharacterClass c) => c switch
    {
        CharacterClass.ClassWarrior => Al("sinif/savasci"),
        CharacterClass.ClassRogue => Al("sinif/cevik"),
        CharacterClass.ClassMage => Al("sinif/buyucu"),
        CharacterClass.ClassPriest => Al("sinif/saglikci"),
        _ => null,
    };

    /// Kontrol etkileri: simgeli gösterilenler (sırası ekrandaki sıra).
    public static readonly string[] Kontroller = { "sersem", "don", "kok", "kor", "susturma", "yavas" };

    public static bool KontrolMu(string kod) => System.Array.IndexOf(Kontroller, kod) >= 0;

    public static Texture2D Kontrol(string kod) => KontrolMu(kod) ? Al("kontrol/" + kod) : null;

    /// Simgenin rengi: dondurma buz mavisi, sersem sarı, kafes kahve-yeşil, körlük mor, susturma kırmızı, yavaş gri-mavi.
    public static Color KontrolRengi(string kod) => kod switch
    {
        "sersem" => new Color(1f, 0.86f, 0.3f),
        "don" => new Color(0.45f, 0.9f, 1f),
        "kok" => new Color(0.65f, 0.85f, 0.4f),
        "kor" => new Color(0.75f, 0.55f, 1f),
        "susturma" => new Color(1f, 0.45f, 0.4f),
        "yavas" => new Color(0.7f, 0.8f, 0.95f),
        _ => Colors.White,
    };
}

/// Etkilerin bitiş anları. Sunucu her etkinin kalan süresini (effect_ms) gönderir; geldiği an + süre = bitiş.
public class EtkiSureleri
{
    readonly Dictionary<string, double> _end = new();
    object _src;

    public static double Now => Time.GetTicksMsec() / 1000.0;

    /// Yeni paket geldiyse (src başka bir nesne) bitişleri yeniler. ms boşsa (eski sunucu) süre bilinmez (-1).
    public void Guncelle(object src, IList<string> kodlar, IList<int> ms)
    {
        if (ReferenceEquals(src, _src)) return;
        _src = src;
        _end.Clear();
        if (kodlar == null) return;
        double now = Now;
        for (int i = 0; i < kodlar.Count; i++)
            _end[kodlar[i]] = ms != null && i < ms.Count ? now + ms[i] / 1000.0 : -1;
    }

    /// Kalan saniye (bilinmiyorsa -1).
    public double Kalan(string kod) => _end.TryGetValue(kod, out var e) && e >= 0 ? System.Math.Max(0, e - Now) : -1;

    public static string Yazi(double s) => s < 0 ? "" : s >= 10 ? ((int)System.Math.Ceiling(s)).ToString() : s.ToString("0.0");
}

/// PvP haritasında oyuncunun ırk işaretleri: ayak altında ince ırk halkası, omuzlarda ırk renginde omuzluk,
/// kenar parlaklığı ırk renginde. Haritadan çıkınca kalkar. Oyuncunun (kendimiz dahil) kök düğümüne eklenir.
public partial class PvpIsaret : Node3D
{
    static Shader _ringShader;
    const string RingCode = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix, fog_disabled;
uniform vec4 col : source_color = vec4(0.3, 0.55, 1.0, 1.0);
uniform vec4 col2 : source_color = vec4(0.95, 0.75, 0.3, 1.0);
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float ring = smoothstep(0.06, 0.0, abs(r - 0.82));
    float edge = smoothstep(0.025, 0.0, abs(r - 0.92));
    ALBEDO = mix(col.rgb, col2.rgb, edge);
    ALPHA = clamp(ring * 0.85 + edge * 0.7, 0.0, 1.0) * smoothstep(1.0, 0.96, r);
}";

    /// Geliştirici vitrini için: harita bilgisi olmadan da PvP işaretlerini göster.
    public bool Zorla;
    CharacterView _view;
    Faction _race = Faction.None;
    MeshInstance3D _ring;
    readonly List<Node3D> _pads = new();
    bool _on;
    double _check;
    Node3D _padModel;   // omuzlukların takıldığı model (model değişince yeniden takılır)

    public void Setup(CharacterView view, Faction race)
    {
        _view = view;
        if (race != _race) { _race = race; Kaldir(); _on = false; }
    }

    public override void _Process(double delta)
    {
        _check -= delta;
        if (_check > 0) return;
        _check = 0.5;
        bool on = _race != Faction.None && (Zorla || Irk.PvpHaritasi(GlobalPosition));
        if (on && _view != null && _view.Model != _padModel) { Kaldir(); _on = false; }
        if (on == _on) return;
        _on = on;
        if (on) Tak(); else Kaldir();
    }

    void Tak()
    {
        var ana = Irk.Ana(_race);
        var ikinci = Irk.Ikinci(_race);
        _ringShader ??= new Shader { Code = RingCode };
        var m = new ShaderMaterial { Shader = _ringShader, RenderPriority = 0 };
        m.SetShaderParameter("col", ana);
        m.SetShaderParameter("col2", ikinci);
        _ring = new MeshInstance3D
        {
            Name = "IrkHalkasi",
            Mesh = new PlaneMesh { Size = new Vector2(1.5f, 1.5f) },
            MaterialOverride = m,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0, 0.05f, 0),
        };
        AddChild(_ring);
        if (_view?.Model == null) return;
        _padModel = _view.Model;
        // Kenar parlaklığı ırkın ikinci renginde (altın / gümüş), modele hafif ırk tonu.
        Stil.Ton(_view.Model, ana, 0.12f, ikinci, 1.25f);
        // Omuzluklar: iskeletin üst kol kemiklerine (Meshy ve Quaternius iskeletleri).
        var skel = Find<Skeleton3D>(_view.Model);
        if (skel == null) return;
        var padMat = Stil.Cevir(new StandardMaterial3D { AlbedoColor = ana, Emission = ana * 0.25f, EmissionEnabled = true }, Stil.Tur.Karakter);
        float k = Olcek(skel);
        foreach (var bone in new[] { "LeftArm", "RightArm", "UpperArm.L", "UpperArm.R", "mixamorig:LeftArm", "mixamorig:RightArm" })
        {
            if (skel.FindBone(bone) < 0) continue;
            var att = new BoneAttachment3D { Name = "Omuzluk_" + bone.Replace(":", "_"), BoneName = bone };
            skel.AddChild(att);
            var mi = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.095f, Height = 0.15f, RadialSegments = 12, Rings = 6 },
                MaterialOverride = padMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Scale = Vector3.One / Mathf.Max(k, 1e-4f),
            };
            att.AddChild(mi);
            _pads.Add(att);
        }
    }

    void Kaldir()
    {
        _ring?.QueueFree();
        _ring = null;
        foreach (var p in _pads) if (IsInstanceValid(p)) p.QueueFree();
        _pads.Clear();
        if (_view?.Model != null && IsInstanceValid(_view.Model)) Stil.Ton(_view.Model, Colors.White, 0f, Colors.White, 1f);
        _padModel = null;
    }

    /// İskeletin CharacterView'a göre ölçeği (Meshy/Quaternius iskeletleri 0,01 ölçekli olabilir).
    float Olcek(Node3D skel)
    {
        float s = 1f;
        for (Node n = skel; n != null && n != _view; n = n.GetParent())
            if (n is Node3D n3) s *= n3.Scale.Y;
        return s;
    }

    static T Find<T>(Node n) where T : Node
    {
        if (n is T t) return t;
        foreach (var c in n.GetChildren()) { var r = Find<T>(c); if (r != null) return r; }
        return null;
    }
}
