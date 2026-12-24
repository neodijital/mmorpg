// PvP'de okunabilirlik: ırk renkleri, sınıf ve kontrol simgeleri (game-icons.net, CC BY 3.0; yazarlar jenerikte),
// PvP haritasında omuzluklar, etkilerin kalan süresi.
//   Adlar (Yavuz 17.12.2026): öbür ırktan oyuncunun adı kırmızı, kendi ırkın mavi, parti üyeleri sarı (NameTag). Oyuncuların ayak altında
//   sürekli halka yok; yalnız seçilen hedefin halkası var: öbür ırk kırmızı, kendi ırk mavi (SelectionRing).
//   İnsan: mavi-altın, Elf: yeşil-gümüş. PvP haritasında (haritalar.yaml → pvp: true) omuzlarda ırk renginde omuzluk
//   ve kenar parlaklığı ırk renginde (PvpIsaret).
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

    /// Öbür ırkın adı kırmızı, kendi ırkın mavi (hedef halkasıyla aynı renkler).
    public static readonly Color DusmanAdi = new(1f, 0.32f, 0.26f);
    public static readonly Color DostAdi = new(0.45f, 0.72f, 1f);
    /// Parti üyelerinin adı sarı (kalabalıkta kendi partini bul).
    public static readonly Color PartiAdi = new(1f, 0.86f, 0.25f);

    /// Parti üyesi mi (entity id; partide değilsen hep false).
    public static bool PartideMi(uint entityId)
    {
        var p = NetworkManager.Instance?.Client?.Party;
        if (p == null || entityId == 0) return false;
        foreach (var m in p.Members) if (m.EntityId == entityId) return true;
        return false;
    }

    /// Ad etiketinin rengi: öbür ırk kırmızı, kendi ırkın mavi; ırk bilinmiyorsa beyaz.
    public static Color AdRengi(Faction kisi, Faction ben) =>
        ben == Faction.None || kisi == Faction.None ? Colors.White : kisi != ben ? DusmanAdi : DostAdi;

    /// Ad etiketinin dış çizgisi: koyu (renkli ad her zeminde okunsun).
    public static Color AdCizgi(Faction kisi, Faction ben) => new(0, 0, 0, 0.85f);

    /// Bulunduğu yer PvP haritası mı.
    public static bool PvpHaritasi(Vector3 p) => GameDB.Ready && GameDB.MapAt(p.X, p.Z) is { Pvp: true };
}

/// game-icons.net simgeleri (Simgeler/ klasörü, beyaz; rengi Modulate ile verilir).
public static class Simge
{
    /// Sağ üstte yeşil yukarı ok: takarsan güçlenirsin.
    public static void IyiOku(CanvasItem ci, Rect2 inner, float kutu)
    {
        float k = kutu * 0.13f;
        var c = new Vector2(inner.End.X - k - 3, inner.Position.Y + k + 3);
        ci.DrawCircle(c, k + 2, new Color(0, 0, 0, 0.75f));
        ci.DrawCircle(c, k, new Color(0.13f, 0.5f, 0.18f));
        ci.DrawColoredPolygon(new[]
        {
            c + new Vector2(0, -k * 0.68f), c + new Vector2(k * 0.66f, k * 0.05f), c + new Vector2(k * 0.24f, k * 0.05f), c + new Vector2(k * 0.24f, k * 0.62f),
            c + new Vector2(-k * 0.24f, k * 0.62f), c + new Vector2(-k * 0.24f, k * 0.05f), c + new Vector2(-k * 0.66f, k * 0.05f),
        }, new Color(0.8f, 1f, 0.75f));
    }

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

    /// Sınıf simgesini (sınıf renginde) koyu yuvarlak zeminle çizer: parti listesi ve eşya kareleri için.
    public static void SinifRozeti(CanvasItem ci, CharacterClass c, Vector2 merkez, float cap, float alpha = 1f)
    {
        var tex = Sinif(c);
        if (tex == null) return;
        ci.DrawCircle(merkez, cap / 2f, new Color(0.03f, 0.03f, 0.05f, 0.82f * alpha));
        ci.DrawArc(merkez, cap / 2f - 0.75f, 0, Mathf.Tau, 24, new Color(GameTexts.ClassColor(c), 0.9f * alpha), 1.5f, true);
        float s = cap * 0.72f;
        ci.DrawTextureRect(tex, new Rect2(merkez - new Vector2(s, s) / 2f, new Vector2(s, s)), false,
            new Color(GameTexts.ClassColor(c).Lightened(0.25f), alpha));
    }

    /// Eşya kutusundaki sınıf simgesi (çapraz kılıç, hançer, büyü girdabı, sağlık haçı); oyuncu rozetindeki
    /// sinif/ simgelerinden ayrı, küçükte de okunsun diye daha sade (Yavuz isteği 21.12.2026).
    public static Texture2D EsyaSinif(CharacterClass c) => c switch
    {
        CharacterClass.ClassWarrior => Al("esya-sinif/savasci"),
        CharacterClass.ClassRogue => Al("esya-sinif/cevik"),
        CharacterClass.ClassMage => Al("esya-sinif/buyucu"),
        CharacterClass.ClassPriest => Al("esya-sinif/saglikci"),
        _ => null,
    };

    static readonly Vector2[] Golge = { new(-1, 0), new(1, 0), new(0, -1), new(0, 1), new(1, 1.5f) };

    /// Eşyanın sol alt köşesine giyebilecek sınıfların küçük beyaz simgeleri, koyu kenarlı (herkese açık eşyada
    /// çizilmez). Renk kullanılmaz: kutuda renk yalnız kademeyi (zemin) gösterir. alan: eşya resminin kaplandığı dikdörtgen.
    public static void EsyaSiniflari(CanvasItem ci, ItemDef it, Rect2 alan)
    {
        if (it == null || it.Classes.Count == 0 || it.Classes.Count >= 4) return;
        float cap = Mathf.Max(13f, alan.Size.Y * 0.23f);
        float pad = Mathf.Max(2f, alan.Size.Y * 0.04f);
        var pos = new Vector2(alan.Position.X + pad, alan.End.Y - pad - cap);
        var koyu = new Color(0, 0, 0, 0.85f);
        var acik = new Color(0.97f, 0.95f, 0.91f);
        foreach (var c in it.Classes)
        {
            var tex = EsyaSinif(c);
            if (tex == null) continue;
            foreach (var o in Golge) ci.DrawTextureRect(tex, new Rect2(pos + o, new Vector2(cap, cap)), false, koyu);
            ci.DrawTextureRect(tex, new Rect2(pos, new Vector2(cap, cap)), false, acik);
            pos.X += cap * 1.05f;
        }
    }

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
    readonly Dictionary<string, double> _pause = new(); // Büyü Bozma: etkisizliğin bittiği an
    object _src;

    public static double Now => Time.GetTicksMsec() / 1000.0;

    /// Yeni paket geldiyse (src başka bir nesne) bitişleri yeniler. ms boşsa (eski sunucu) süre bilinmez (-1).
    /// paused: Büyü Bozma ile etkisiz kalan etkinin geri gelmesine kalan ms (effect_paused_ms; 0 işliyor).
    public void Guncelle(object src, IList<string> kodlar, IList<int> ms, IList<int> paused = null)
    {
        if (ReferenceEquals(src, _src)) return;
        _src = src;
        _end.Clear();
        _pause.Clear();
        if (kodlar == null) return;
        double now = Now;
        for (int i = 0; i < kodlar.Count; i++)
        {
            _end[kodlar[i]] = ms != null && i < ms.Count ? now + ms[i] / 1000.0 : -1;
            if (paused != null && i < paused.Count && paused[i] > 0) _pause[kodlar[i]] = now + paused[i] / 1000.0;
        }
    }

    /// Büyü Bozma ile etkisizse geri gelmesine kalan saniye, değilse -1.
    public double Durgun(string kod) => _pause.TryGetValue(kod, out var e) && e > Now ? e - Now : -1;

    /// Kalan saniye (bilinmiyorsa -1).
    public double Kalan(string kod) => _end.TryGetValue(kod, out var e) && e >= 0 ? System.Math.Max(0, e - Now) : -1;

    public static string Yazi(double s) => s < 0 ? "" : s >= 10 ? ((int)System.Math.Ceiling(s)).ToString() : s.ToString("0.0");
}

/// PvP haritasında oyuncunun ırk işaretleri: omuzlarda ırk renginde omuzluk, kenar parlaklığı ırk renginde.
/// (Ayak altındaki sürekli ırk halkası Yavuz'un isteğiyle kaldırıldı: kafa karıştırıyordu.) Haritadan çıkınca kalkar. Oyuncunun (kendimiz dahil) kök düğümüne eklenir.
public partial class PvpIsaret : Node3D
{
    /// Geliştirici vitrini için: harita bilgisi olmadan da PvP işaretlerini göster.
    public bool Zorla;
    CharacterView _view;
    Faction _race = Faction.None;
    readonly List<Node3D> _pads = new();
    bool _on;
    double _check;
    Node3D _padModel;   // omuzlukların takıldığı model (model değişince yeniden takılır)

    int _takim;   // Kale Savaşı'nda klanın rengi (Kale.cs); 0: ırkın rengi

    public void Setup(CharacterView view, Faction race, int takim = 0)
    {
        _view = view;
        if (race != _race || takim != _takim) { _race = race; _takim = takim; Kaldir(); _on = false; }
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
        var ana = _takim != 0 ? Kale.BezRengi(_takim) * 1.5f : Irk.Ana(_race);
        var ikinci = _takim != 0 ? Kale.Renk(_takim) : Irk.Ikinci(_race);
        if (_view?.Model == null) return;
        _padModel = _view.Model;
        // Kenar parlaklığı ırkın ikinci renginde (altın / gümüş), modele hafif ırk tonu.
        Stil.Ton(_view.Model, ana, 0.12f, ikinci, 0.35f);
        // Omuzluklar: iskeletin üst kol kemiklerine (Meshy ve Quaternius iskeletleri).
        var skel = Find<Skeleton3D>(_view.Model);
        if (skel == null) return;
        var padMat = Stil.Cevir(new StandardMaterial3D { AlbedoColor = ana, Emission = ana * 0.1f, EmissionEnabled = true }, Stil.Tur.Karakter);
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
        foreach (var p in _pads) if (IsInstanceValid(p)) p.QueueFree();
        _pads.Clear();
        if (_view?.Model != null && IsInstanceValid(_view.Model)) Stil.Ton(_view.Model, Colors.White, 0f, Colors.White, 0f);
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
