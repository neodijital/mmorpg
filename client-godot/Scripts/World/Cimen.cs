// Rüzgârda sallanan gerçek 3B çimen (Yavuz 22.12.2026; kart çimen 19.12'de beğenilmemişti). Yalnız karakterin çevresinde
// durur: dünya 10 m'lik parçalara bölünür, karakter yürüdükçe geride kalan parça ilerideki yere taşınır (bellek sabit).
//   - Parça başına bir MultiMesh (bir çizim çağrısı); kameranın görmediği parça çizilmez. Doku ve saydamlık yok.
//   - Yüksek kademenin kıvrımlı yaprağı (3 üçgen) yalnız yakındaki parçada; uzakta tek üçgen.
//   - Uzağa doğru seyrelir: tutamların sırası var, uzaktaki parçada yalnız ilk sıradakiler çizilir (Doga/cimen.gdshader).
//   - Sıklık, mesafe ve yaprak ayrıntısı grafik kademesinden (GraphicsQuality), renk ve bölge payı
//     Stil/bolge_paletleri.json → cimen'den gelir; orada yazılmayan bölgede (Er Meydanı) çimen yok.
//   - Bitmediği yerler: yol, su, kaya, dik yamaç, şehir, kamp, geçit (WorldBuilder haritayı kurarken Kaydet ile verir).
// Tutamların yeri arka planda hesaplanır, ana iş parçacığı yalnız hazır listeyi MultiMesh'e yazar.

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

public partial class Cimen : Node3D
{
    /// Bir haritada çimenin nerede bittiği. Arka planda okunur: içindekiler kurulduktan sonra değişmez.
    public sealed class Alan
    {
        public int MapId;
        public Rect2 Sinir;
        public TerrainMap Arazi;
        /// Bu noktadaki zemin teması (Jungle'da aşamaya göre değişir).
        public System.Func<Vector2, Nature.Theme> Tema;
        /// Yol, su ve doku lekeleri zemin gölgelendiricisinden (Doga/zemin.gdshader); hazır adada null.
        public Nature.PathInfo? Yol;
        /// Hazır adada üstten görüntü (Harita/<ad>_harita.jpg): yalnız yeşil yerde çimen biter.
        public Image Ustten;
        /// Şehir, meydan, kamp, geçit, işaret yapıları.
        public System.Func<Vector2, bool> Yasak;
    }

    /// Bir bölgenin çimeni (bolge_paletleri.json → cimen), renkler doğrusal.
    readonly record struct Tarif(Color Renk, Color Kuru, float Siklik, float Boy);

    sealed class Parca
    {
        public MultiMeshInstance3D Dugum;
        public (int x, int z) Yer;
        public int Dolu;             // yazılmış tutam sayısı
        public Task<float[]> Is;     // arka plandaki hesap
        public bool Hazir;
        public bool Uzak;            // sade tutamla mı çiziliyor
    }

    const float ParcaBoyu = 10f;
    const float UzakBasi = 9f;       // en yakın kenarı bundan uzak parçada sade tutam çizilir (m)
    const int ParcaIsi = 2;          // aynı anda hesaplanan parça
    const int Alanlar = 16;          // örnek başına sayı: 12 dönüşüm + 4 renk

    static readonly Dictionary<int, Alan> _alanlar = new();
    static Dictionary<string, Tarif> _tarifler;

    readonly Dictionary<(int, int), Parca> _parcalar = new();
    readonly Stack<Parca> _bos = new();
    readonly List<(int, int)> _istenen = new(), _silinecek = new();
    ShaderMaterial _mat;
    Mesh _tutam, _tutamUzak;   // uzak: aynı yapraklar, yaprak başına 1 üçgen (kıvrım o mesafede seçilmez)
    int _adet;
    (float siklik, float mesafe, int yaprak, bool ayrinti) _kademe = (-1, 0, 0, false);   // çimenin kurulduğu değerler
    string _bolge = "";
    Alan _alan;
    Tarif _tarif;
    bool _kar;
    /// Karlı çimen: zemin de bu rengi alır (cimen_boya), yer kırağı tutmuş görünür. Gölgelendirici değişmez.
    static readonly Color Karli = new Color("b4c0bd").SrgbToLinear(), KarliKuru = new Color("f2f6fa").SrgbToLinear();
    double _kontrol;

    /// Harita kurulunca (WorldBuilder.BuildZone).
    public static void Kaydet(Alan a) => _alanlar[a.MapId] = a;
    /// Haritalar silinince (HaritaYukleyici).
    public static void Unut() => _alanlar.Clear();

    static Dictionary<string, Tarif> Tarifler()
    {
        if (_tarifler != null) return _tarifler;
        _tarifler = new Dictionary<string, Tarif>();
        if (!FileAccess.FileExists(StilOrtam.PalettePath)) return _tarifler;
        var j = Json.ParseString(FileAccess.GetFileAsString(StilOrtam.PalettePath));
        if (j.VariantType != Variant.Type.Dictionary) return _tarifler;
        foreach (var (k, v) in j.AsGodotDictionary())
        {
            if (v.VariantType != Variant.Type.Dictionary) continue;
            if (!v.AsGodotDictionary().TryGetValue("cimen", out var cv) || cv.VariantType != Variant.Type.Dictionary) continue;
            var d = cv.AsGodotDictionary();
            Color Renk(string ad) => GameDB.ParseColor(d.TryGetValue(ad, out var r) ? r.AsString() : "", Colors.DarkOliveGreen).SrgbToLinear();
            float Sayi(string ad) => d.TryGetValue(ad, out var s) ? (float)s.AsDouble() : 1f;
            _tarifler[k.AsString()] = new Tarif(Renk("renk"), Renk("kuru"), Mathf.Clamp(Sayi("siklik"), 0f, 1f), Sayi("boy"));
        }
        return _tarifler;
    }

    public override void _Ready() => _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/cimen.gdshader") };

    /// Tek tutam: çevreye dağılmış, kendi yönüne eğilen yapraklar. ayrintili: yaprak 3 üçgen (kıvrımlı), değilse 1.
    static ArrayMesh Tutam(int yaprak, bool ayrintili)
    {
        var rnd = new RandomNumberGenerator { Seed = 5 };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < yaprak; i++)
        {
            float aci = rnd.Randf() * Mathf.Tau, uzak = rnd.Randf() * 0.18f, boy = rnd.RandfRange(0.22f, 0.48f);
            float en = rnd.RandfRange(0.011f, 0.017f) * (ayrintili ? 1f : 1.35f), egim = rnd.RandfRange(0.05f, 0.21f), yon = rnd.Randf() * Mathf.Tau;
            var kok = new Vector3(Mathf.Cos(aci) * uzak, 0, Mathf.Sin(aci) * uzak);
            var yan = new Vector3(Mathf.Cos(yon), 0, Mathf.Sin(yon));
            var ileri = new Vector3(-yan.Z, 0, yan.X);
            void Kose(float t, float taraf)
            {
                st.SetNormal(-ileri);
                st.SetUV(new Vector2(0, t));
                st.AddVertex(kok + Vector3.Up * boy * t + ileri * egim * t * t + yan * en * taraf);
            }
            if (ayrintili)
            {
                const float Orta = 0.55f;
                Kose(0, -1); Kose(0, 1); Kose(Orta, -0.8f);
                Kose(Orta, -0.8f); Kose(0, 1); Kose(Orta, 0.8f);
                Kose(Orta, -0.8f); Kose(Orta, 0.8f); Kose(1, 0);
            }
            else { Kose(0, -1); Kose(0, 1); Kose(1, 0); }
        }
        st.Index();
        return st.Commit();
    }

    /// Parçada, karaktere en yakın noktası d (0..1, mesafe payı) olan yerde çizilecek tutam sayısı.
    static int Gorunen(int dolu, float d) => (int)Mathf.Ceil(dolu * Mathf.Clamp((1f - d) / 0.65f, 0f, 1f));

    void Temizle()
    {
        foreach (var p in _parcalar.Values) Birak(p);
        _parcalar.Clear();
    }

    void Birak(Parca p)
    {
        p.Dugum.Visible = false;
        p.Hazir = false;
        p.Is = null;
        p.Dolu = 0;
        _bos.Push(p);
    }

    Parca Al((int x, int z) yer)
    {
        if (!_bos.TryPop(out var p))
        {
            p = new Parca { Dugum = new MultiMeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _mat, Visible = false } };
            AddChild(p.Dugum);
        }
        p.Yer = yer;
        _parcalar[yer] = p;
        return p;
    }

    /// Çimenin ortası: karakter; görsel ölçümde ve giriş ekranında kameranın hedefi.
    static Vector3? Merkez() => CameraRig.Instance?.Target is { } h && IsInstanceValid(h) && h.IsInsideTree() ? h.GlobalPosition : null;

    public override void _Process(double delta)
    {
        if (Merkez() is not { } m) return;
        _mat.SetShaderParameter("oyuncu", m);
        IsleriTopla();
        _kontrol -= delta;
        if (_kontrol > 0) return;
        _kontrol = 0.1;

        var p = GraphicsQuality.P;
        var kademe = (p.CimenSiklik, p.CimenMesafe, p.CimenYaprak, p.CimenAyrinti);
        string bolge = StilOrtam.Instance?.Bolge ?? "";
        if (bolge.EndsWith("_sehir")) bolge = bolge[..^6];   // şehir kapısından geçerken çimen aynı kalır, yeniden kurulmaz
        int harita = GameDB.Ready ? GameDB.MapAt(m.X, m.Z)?.Id ?? 0 : 0;
        bool kar = Hava.Haritada(harita) == Hava.Yagis.Kar;
        _alanlar.TryGetValue(harita, out var alan);
        if (kademe != _kademe || alan != _alan || bolge != _bolge || kar != _kar)
        {
            if (kademe != _kademe)
            {
                _tutam = Tutam(p.CimenYaprak, p.CimenAyrinti);
                _tutamUzak = p.CimenAyrinti ? Tutam(p.CimenYaprak, false) : _tutam;
                _mat.SetShaderParameter("mesafe", p.CimenMesafe);
            }
            _kademe = kademe;
            _alan = alan;
            _bolge = bolge;
            _kar = kar;
            Temizle();
            // Bölge anahtarı haritayla aynı değilse (geçişin ilk anı) çimen beklesin.
            bool var_ = Tarifler().TryGetValue(bolge, out _tarif) && (bolge == harita.ToString() || bolge.StartsWith(harita + "_"));
            if (kar && var_) _tarif = _tarif with { Renk = Karli, Kuru = KarliKuru };
            _adet = alan != null && var_ ? (int)(p.CimenSiklik * _tarif.Siklik * ParcaBoyu * ParcaBoyu) : 0;
            // Zemin de çimenin rengini alsın (Doga/arazi_ortak.gdshaderinc → cimen_boya). Seyrek bölgede az.
            ZeminBoyasi(alan != null && var_ ? _tarif : default, p.CimenMesafe);
        }
        if (_adet <= 0) return;
        ParcalariYenile(m, p.CimenMesafe);
    }

    static void ZeminBoyasi(Tarif t, float mesafe)
    {
        float guc = t.Siklik < 0.5f ? t.Siklik * 0.5f : t.Siklik;
        RenderingServer.GlobalShaderParameterSet("stil_cimen", new Vector4(t.Renk.R, t.Renk.G, t.Renk.B, guc));
        RenderingServer.GlobalShaderParameterSet("stil_cimen_kuru", new Vector4(t.Kuru.R, t.Kuru.G, t.Kuru.B, mesafe));
    }

    void ParcalariYenile(Vector3 m, float mesafe)
    {
        float Uzak((int x, int z) y)
        {
            float dx = Mathf.Max(Mathf.Abs((y.x + 0.5f) * ParcaBoyu - m.X) - ParcaBoyu / 2, 0f);
            float dz = Mathf.Max(Mathf.Abs((y.z + 0.5f) * ParcaBoyu - m.Z) - ParcaBoyu / 2, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz) / mesafe;
        }
        int r = Mathf.CeilToInt(mesafe / ParcaBoyu), cx = Mathf.FloorToInt(m.X / ParcaBoyu), cz = Mathf.FloorToInt(m.Z / ParcaBoyu);
        _silinecek.Clear();
        foreach (var (y, p) in _parcalar)
        {
            float d = Uzak(y);
            if (d > 1.15f) _silinecek.Add(y);
            else if (p.Hazir) Goster(p, d);
        }
        foreach (var y in _silinecek) { Birak(_parcalar[y]); _parcalar.Remove(y); }

        int suren = 0;
        foreach (var p in _parcalar.Values) if (p.Is != null) suren++;
        if (suren >= ParcaIsi) return;
        _istenen.Clear();
        for (int z = cz - r; z <= cz + r; z++)
            for (int x = cx - r; x <= cx + r; x++)
                if (!_parcalar.ContainsKey((x, z)) && Uzak((x, z)) < 1f) _istenen.Add((x, z));
        _istenen.Sort((a, b) => Uzak(a).CompareTo(Uzak(b)));
        foreach (var y in _istenen) { if (suren++ >= ParcaIsi) break; Baslat(Al(y)); }
    }

    void Baslat(Parca p)
    {
        var (yer, alan, tarif, adet) = (p.Yer, _alan, _tarif, _adet);
        p.Is = Task.Run(() => Hesapla(yer.x, yer.z, alan, tarif, adet));
    }

    void IsleriTopla()
    {
        foreach (var p in _parcalar.Values)
        {
            if (p.Is is not { IsCompleted: true } t) continue;
            p.Is = null;
            _kontrol = 0;   // sıradaki parça beklemesin
            if (t.IsFaulted) { GD.PushError("[Çimen] " + t.Exception?.InnerException); p.Hazir = false; continue; }
            var veri = t.Result;
            p.Hazir = true;
            p.Dolu = veri.Length / Alanlar;
            if (p.Dolu == 0) continue;
            p.Dugum.Position = new Vector3(p.Yer.x * ParcaBoyu, 0, p.Yer.z * ParcaBoyu);
            p.Dugum.Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = _tutam,
                InstanceCount = p.Dolu, Buffer = veri,
            };
            p.Uzak = false;
            Goster(p, 0f);
            return;   // karede en çok bir parça yazılsın
        }
    }

    void Goster(Parca p, float d)
    {
        int n = Gorunen(p.Dolu, d);
        p.Dugum.Visible = n > 0;
        if (n == 0) return;
        var mm = p.Dugum.Multimesh;
        mm.VisibleInstanceCount = n;
        // Sınırda gidip gelen parça her seferinde değişmesin: yakına 1 m içeride döner.
        bool uzak = d * _kademe.mesafe > (p.Uzak ? UzakBasi - 1f : UzakBasi);
        if (uzak == p.Uzak) return;
        p.Uzak = uzak;
        mm.Mesh = uzak ? _tutamUzak : _tutam;
    }

    // ------------------------------------------------------------ arka planda: tutamların yeri

    static float[] Hesapla(int px, int pz, Alan a, Tarif t, int adet)
    {
        var rnd = new System.Random(px * 73856093 ^ pz * 19349663);
        float R() => (float)rnd.NextDouble();
        var liste = new List<float>(adet * Alanlar);
        for (int i = 0; i < adet; i++)
        {
            float x = R() * ParcaBoyu, z = R() * ParcaBoyu, don = R() * Mathf.Tau, r1 = R(), r2 = R();
            var p = new Vector2(px * ParcaBoyu + x, pz * ParcaBoyu + z);
            float pay = Uygun(a, p);
            // Pay hem sıklığı hem boyu azaltır: çimen yola ve kayaya doğru kısalıp biter.
            if (pay <= 0.05f || r1 > pay * 1.4f) continue;
            float obek = Nature.NoiseAt(p, 0.09f, 0.13f);
            // Seyrek bölgede (Kanyon, Kül) eşit serpilmez, öbek öbek biter.
            if (t.Siklik < 0.5f && r2 > Mathf.SmoothStep(0.42f, 0.68f, obek)) continue;
            float s = Mathf.Lerp(0.55f, 1.25f, obek) * (0.8f + 0.4f * r2) * Mathf.Lerp(0.45f, 1f, pay) * t.Boy;
            var b = new Basis(Vector3.Up, don).Scaled(new Vector3(s, s, s));
            float y = a.Arazi.SurfaceLocal(p.X - a.Arazi.OffX, p.Y) - 0.02f;
            var c = t.Renk.Lerp(t.Kuru, Mathf.Clamp(Nature.NoiseAt(p, 0.02f, 0.57f) * 0.7f + r1 * 0.35f - 0.25f, 0f, 1f));
            float ton = 0.85f + 0.3f * r2;
            liste.Add(b.Row0.X); liste.Add(b.Row0.Y); liste.Add(b.Row0.Z); liste.Add(x);
            liste.Add(b.Row1.X); liste.Add(b.Row1.Y); liste.Add(b.Row1.Z); liste.Add(y);
            liste.Add(b.Row2.X); liste.Add(b.Row2.Y); liste.Add(b.Row2.Z); liste.Add(z);
            liste.Add(c.R * ton); liste.Add(c.G * ton); liste.Add(c.B * ton); liste.Add(0f);
        }
        // Sıra (renk.a): uzakta ilk sıradakiler kalır.
        int n = liste.Count / Alanlar;
        for (int i = 0; i < n; i++) liste[i * Alanlar + 15] = (i + 0.5f) / n;
        return liste.ToArray();
    }

    /// Bu noktada çimen ne kadar gür (0: bitmez).
    static float Uygun(Alan a, Vector2 p)
    {
        if (!a.Sinir.HasPoint(p) || a.Arazi == null) return 0f;
        float lx = p.X - a.Arazi.OffX;
        float egim = Mathf.SmoothStep(0.80f, 0.90f, a.Arazi.NormalLocal(lx, p.Y).Y);
        if (egim <= 0f || a.Yasak(p)) return 0f;
        float pay = egim;
        if (a.Ustten != null)
        {
            int w = a.Ustten.GetWidth(), h = a.Ustten.GetHeight();
            var c = a.Ustten.GetPixel(Mathf.Clamp((int)(lx / a.Arazi.Size * w), 0, w - 1), Mathf.Clamp((int)(p.Y / a.Arazi.Size * h), 0, h - 1));
            // Çimen: yeşil en yüksek kanal ve renk doygun. Kaya gri, toprak ve yapılar kızıl, su mavi.
            pay *= Mathf.SmoothStep(-0.01f, 0.04f, c.G - c.R) * Mathf.SmoothStep(0.08f, 0.16f, c.G - c.B);
            // Gölgelendiricinin kendi toprak lekeleri (ada_ortak.gdshaderinc → dirt_patches).
            pay *= 1f - 0.8f * Mathf.SmoothStep(0.68f, 0.78f, Nature.NoiseAt(p, 0.0045f, 0f) * 0.55f + Nature.NoiseAt(p, 0.021f, 0.37f) * 0.45f);
            return pay;
        }
        return a.Yol is { } yol ? pay * Nature.CimenPayi(a.Tema(p), p, yol, a.Arazi.SurfaceLocal(lx, p.Y)) : pay;
    }
}
