// Hava durumu: yağmur ve gök gürültülü fırtına (Agora, Orman, Bataklık, Savaş Ovası), kum fırtınası (Kızıl Kanyon), kül
// fırtınası (Kül Dağları). Hangi bölgede hangisinin ne sıklıkla olacağı Stil/bolge_paletleri.json → "hava".
// Zaman 8 dakikalık dilimlere bölünür; dilimin havası harita ve dilim numarasından hesaplanır: bütün oyuncular aynı havayı
// görür, sunucuya paket gitmez. Yalnız görüntü ve ses; hasara, hıza, isabete etkisi yoktur.
//
// Telefon için: yağan damlaların hepsi tek örgü, hareketi gölgelendiricide (Stil/yagis.gdshader); yere çarpan damlalar tek
// MultiMesh. Damla sayısı grafik kademesinin parçacık bütçesinden (Düşük 420, Orta 840, Yüksek 1400).

using System.Collections.Generic;
using Godot;
using Mmo.Net;

public partial class HavaDurumu : Node3D
{
    public enum Turu { Acik, Yagmur, Firtina, Kum, Kul }

    public struct Durum
    {
        public Turu Tur;
        /// 0..1: yağışın gücü, yerin ıslaklığı, yağmur dinince çıkan gökkuşağı.
        public float Siddet, Islak, Gokkusagi;
        public readonly bool Yagmurlu => Tur is Turu.Yagmur or Turu.Firtina;
    }

    const long DilimMs = 480_000;

    /// Doluysa hava buna sabitlenir (görüntü denemeleri, --hava=firtina).
    public static Durum? Sabit;

    /// Bulunulan bölgenin şu anki havası (StilOrtam ve sesler okur).
    public static Durum Simdi { get; private set; }

    public static HavaDurumu Instance { get; private set; }

    static Dictionary<int, List<(Turu tur, float sans)>> _tarif;

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) { Instance = null; Simdi = default; } }

    // ------------------------------------------------------------ takvim

    static List<(Turu tur, float sans)> Tarif(int harita)
    {
        if (_tarif == null)
        {
            _tarif = new();
            if (Json.ParseString(FileAccess.GetFileAsString(StilOrtam.PalettePath)) is { VariantType: Variant.Type.Dictionary } j)
                foreach (var (k, v) in j.AsGodotDictionary())
                {
                    if (!int.TryParse(k.AsString(), out int id) || v.VariantType != Variant.Type.Dictionary) continue;
                    if (!v.AsGodotDictionary().TryGetValue("hava", out var hv) || hv.VariantType != Variant.Type.Dictionary) continue;
                    var l = new List<(Turu, float)>();
                    foreach (var (tk, tv) in hv.AsGodotDictionary())
                        if (System.Enum.TryParse<Turu>(tk.AsString(), true, out var t)) l.Add((t, (float)tv.AsDouble()));
                        else GD.PushWarning($"[Hava] tanınmayan hava: {tk}");
                    _tarif[id] = l;
                }
        }
        return _tarif.GetValueOrDefault(harita);
    }

    /// Haritanın verilen 8 dakikalık dilimindeki havası.
    public static Turu DilimHavasi(int harita, long dilim)
    {
        if (Tarif(harita) is not { } l) return Turu.Acik;
        ulong x = (ulong)dilim * 0x9E3779B97F4A7C15UL ^ (ulong)(harita * 7919 + 17) * 0xBF58476D1CE4E5B9UL;
        x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 27; x *= 0x94D049BB133111EBUL; x ^= x >> 31;
        float r = (x >> 40) / (float)(1 << 24);
        foreach (var (t, s) in l)
        {
            if (r < s) return t;
            r -= s;
        }
        return Turu.Acik;
    }

    static float Yumusak(float a, float b, float x)
    {
        float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// Haritanın verilen andaki (Unix ms) havası: dilimin başında 40 saniyede başlar, sonunda diner; yer sonra kurur.
    public static Durum Hesapla(int harita, long ms)
    {
        long dilim = ms / DilimMs;
        float sn = (ms % DilimMs) / 1000f;
        const float boy = DilimMs / 1000f;
        var d = new Durum { Tur = DilimHavasi(harita, dilim) };
        if (d.Tur != Turu.Acik) d.Siddet = Yumusak(0f, 40f, sn) * (1f - Yumusak(boy - 40f, boy, sn));
        if (d.Yagmurlu) d.Islak = Yumusak(12f, 75f, sn);
        if (DilimHavasi(harita, dilim - 1) is Turu.Yagmur or Turu.Firtina)
        {
            d.Islak = Mathf.Max(d.Islak, 1f - Yumusak(20f, 200f, sn));
            if (!d.Yagmurlu) d.Gokkusagi = Yumusak(0f, 25f, sn) * (1f - Yumusak(110f, 170f, sn));
        }
        return d;
    }

    // ------------------------------------------------------------ görüntü

    const float KutuYari = 11f;
    MeshInstance3D _yagis;
    ShaderMaterial _yagisMat;
    MultiMeshInstance3D _sicrama;
    ShaderMaterial _sicramaMat;
    int _adet = -1, _sicramaAdet;
    float[] _faz;
    MeshInstance3D _yildirim;
    ShaderMaterial _yildirimMat;
    double _sonraki = 6, _bak;
    float _cakma = 9f, _gurultu = -1f, _gurultuUzak;
    readonly RandomNumberGenerator _r = new();

    public override void _Ready()
    {
        _yagisMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/yagis.gdshader") };
        _yagis = new MeshInstance3D
        {
            Name = "Yagis", MaterialOverride = _yagisMat, Visible = false, TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One * 30f, Vector3.One * 60f),
        };
        AddChild(_yagis);
        _sicramaMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/damla.gdshader") };
        _sicrama = new MultiMeshInstance3D
        {
            Name = "Sicrama", Visible = false, TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(-Vector3.One * 30f, Vector3.One * 60f),
        };
        AddChild(_sicrama);
        _yildirimMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/yildirim_uzak.gdshader") };
        _yildirim = new MeshInstance3D
        {
            Name = "Yildirim", Mesh = new QuadMesh { Size = new Vector2(110, 130) }, MaterialOverride = _yildirimMat, Visible = false, TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_yildirim);
    }

    /// Damlaların örgüsü: her damla dört köşe; yeri (0..1 küpte) köşenin konumunda, köşesi UV'de, farkı UV2'de.
    static ArrayMesh Damlalar(int adet)
    {
        var r = new RandomNumberGenerator { Seed = 77 };
        var v = new Vector3[adet * 4];
        var uv = new Vector2[adet * 4];
        var uv2 = new Vector2[adet * 4];
        var ix = new int[adet * 6];
        for (int i = 0; i < adet; i++)
        {
            var p = new Vector3(r.Randf(), r.Randf(), r.Randf());
            var f = new Vector2(r.Randf(), r.Randf());
            for (int k = 0; k < 4; k++)
            {
                v[i * 4 + k] = p;
                uv[i * 4 + k] = new Vector2(k & 1, k >> 1);
                uv2[i * 4 + k] = f;
            }
            int b = i * 4, o = i * 6;
            (ix[o], ix[o + 1], ix[o + 2], ix[o + 3], ix[o + 4], ix[o + 5]) = (b, b + 1, b + 2, b + 2, b + 1, b + 3);
        }
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v;
        a[(int)Mesh.ArrayType.TexUV] = uv;
        a[(int)Mesh.ArrayType.TexUV2] = uv2;
        a[(int)Mesh.ArrayType.Index] = ix;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return m;
    }

    void AdetKur(int butce)
    {
        _adet = butce;
        int damla = butce * 14;
        _yagis.Mesh = damla > 0 ? Damlalar(damla) : null;
        _sicramaAdet = butce * 3 / 2;
        if (_sicramaAdet > 0)
        {
            _sicrama.Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                Mesh = new QuadMesh { Size = Vector2.One * 0.5f, Orientation = PlaneMesh.OrientationEnum.Y, Material = _sicramaMat }, InstanceCount = _sicramaAdet,
            };
            _faz = new float[_sicramaAdet];
            for (int i = 0; i < _sicramaAdet; i++) _faz[i] = i / (float)_sicramaAdet * SicramaOmru;
        }
    }

    const float SicramaOmru = 0.45f;

    void TurAyarla(Turu t)
    {
        // hiz: rüzgârla gelen damlanın hızı (m/sn); boy, en: çizginin boyu ve eni (m).
        (Vector3 hiz, float boy, float en, Color renk) = t switch
        {
            Turu.Firtina => (new Vector3(5.5f, -21f, 2.5f), 0.95f, 0.020f, new Color(0.74f, 0.82f, 0.92f, 0.38f)),
            Turu.Yagmur => (new Vector3(1.6f, -17f, 0.8f), 0.70f, 0.017f, new Color(0.76f, 0.84f, 0.92f, 0.34f)),
            Turu.Kum => (new Vector3(13f, -0.8f, 4.5f), 0.55f, 0.030f, new Color(0.93f, 0.76f, 0.52f, 0.40f)),
            _ => (new Vector3(6f, -1.9f, 2.4f), 0.075f, 0.055f, new Color(0.60f, 0.56f, 0.53f, 0.75f)),
        };
        _yagisMat.SetShaderParameter("hiz", hiz);
        _yagisMat.SetShaderParameter("boy", boy);
        _yagisMat.SetShaderParameter("en", en);
        _yagisMat.SetShaderParameter("renk", renk);
    }

    Turu _ayarli = Turu.Acik;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _bak -= delta;
        if (_bak <= 0)
        {
            _bak = 0.2;
            int h = StilOrtam.Instance?.Harita ?? 0;
            Simdi = Sabit ?? (StilOrtam.Palet(h.ToString()).Saat > 0f && Hava.Haritada(h) == Hava.Yagis.Yok ? Hesapla(h, SunucuSaati.SimdiMs) : default);
            int b = GraphicsQuality.P.HavaParcacik;
            if (b != _adet && Simdi.Siddet > 0f) AdetKur(b);
            if (Simdi.Siddet > 0f && Simdi.Tur != _ayarli) TurAyarla(_ayarli = Simdi.Tur);
        }
        var cam = GetViewport()?.GetCamera3D();
        bool var = Simdi.Siddet > 0.01f && cam != null && _adet > 0;
        _yagis.Visible = var;
        _sicrama.Visible = var && Simdi.Yagmurlu;
        if (var)
        {
            var fwd = -cam.GlobalBasis.Z;
            _yagis.GlobalPosition = cam.GlobalPosition + fwd * (KutuYari * 0.8f);
            _yagisMat.SetShaderParameter("siddet", Simdi.Siddet);
            if (_sicrama.Visible) Sicramalar(cam, dt);
        }
        Firtina(cam, dt);
    }

    /// Yere çarpan damlaların halkaları: süresi biten halka kameranın önünde yeni bir yere konur.
    void Sicramalar(Camera3D cam, float dt)
    {
        var ileri = -cam.GlobalBasis.Z;
        ileri.Y = 0;
        ileri = ileri.Normalized();
        var orta = cam.GlobalPosition + ileri * 9f;
        orta.Y = 0;
        _sicrama.GlobalPosition = orta with { Y = cam.GlobalPosition.Y };
        var mm = _sicrama.Multimesh;
        for (int i = 0; i < _sicramaAdet; i++)
        {
            _faz[i] += dt;
            if (_faz[i] < SicramaOmru) { mm.SetInstanceCustomData(i, new Color(_faz[i] / SicramaOmru, Simdi.Siddet, 0)); continue; }
            _faz[i] = _r.Randf() * 0.1f;
            float x = orta.X + _r.RandfRange(-9f, 9f), z = orta.Z + _r.RandfRange(-9f, 9f);
            float s = _r.RandfRange(0.25f, 0.55f);
            mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * s), new Vector3(x, WorldBuilder.GroundHeight(x, z) + 0.05f, z) - _sicrama.GlobalPosition));
            mm.SetInstanceCustomData(i, new Color(0, Simdi.Siddet, 0));
        }
    }

    /// Fırtınada ara sıra uzakta şimşek: ortalık iki kez hafifçe aydınlanır, gök gürültüsü uzaklığa göre sonra gelir.
    void Firtina(Camera3D cam, float dt)
    {
        if (_gurultu >= 0f && (_gurultu -= dt) < 0f) Ses.Cal("gok", -2f - 9f * _gurultuUzak);
        if (_cakma < 1f)
        {
            _cakma += dt;
            float g = Mathf.Exp(-_cakma * 14f) + (_cakma > 0.13f ? 0.8f * Mathf.Exp(-(_cakma - 0.13f) * 9f) : 0f);
            if (_cakma >= 1f) g = 0f;
            StilOrtam.Instance?.Simsek(g * 0.75f * (1f - 0.5f * _gurultuUzak));
            _yildirim.Visible = _cakma < 0.55f;
            _yildirimMat.SetShaderParameter("guc", g);
        }
        if (cam == null || Simdi.Tur != Turu.Firtina || Simdi.Siddet < 0.7f) return;
        _sonraki -= dt;
        if (_sonraki > 0) return;
        _sonraki = _r.RandfRange(9f, 22f);
        Cak(cam);
    }

    public void Cak(Camera3D cam)
    {
        _cakma = 0f;
        _gurultuUzak = _r.Randf();
        _gurultu = 0.4f + 2.2f * _gurultuUzak;
        // Yarısı kameranın gördüğü yanda, 170-260 m uzakta.
        float aci = Mathf.Atan2(-cam.GlobalBasis.Z.X, -cam.GlobalBasis.Z.Z) + _r.RandfRange(-0.9f, 0.9f);
        float u = 170f + 90f * _gurultuUzak;
        var yer = cam.GlobalPosition + new Vector3(Mathf.Sin(aci) * u, 48f, Mathf.Cos(aci) * u);
        _yildirim.GlobalTransform = new Transform3D(Basis.LookingAt((yer - cam.GlobalPosition) with { Y = 0 }, Vector3.Up), yer);
        _yildirimMat.SetShaderParameter("tohum", _r.Randf() * 50f);
    }
}
