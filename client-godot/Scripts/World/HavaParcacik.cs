// Havada parçacık: her bölgeye kendi havasını veren, kameranın çevresinde süzülen küçük parçacıklar.
//   Fısıldayan Orman: düşen yaprak ve polen, Sisli Bataklık: yanıp sönen ateş böceği,
//   Kül Dağları: yağan kül ve yükselen kıvılcım, Kızıl Kanyon: rüzgârla savrulan toz. Çayırlar'da yok,
//   yalnız şehrin içinde: tek tük süzülen beyaz taç yaprağı ("1_sehir").
// Kar yağarken (Hava.cs) bölgenin parçacığının yerini kar alır, bütçe aynı kalır; yağmurda ve fırtınada (HavaDurumu.cs) polen, yaprak, ateş böceği durur.
// Tarif Stil/bolge_paletleri.json'da her bölgenin "parcacik" listesinde: [{ "tur": "yaprak", "pay": 0.6 }, ...]
// (tur: tacyapragi, yaprak, polen, atesbocegi, kul, kivilcim, toz; pay: kademenin parçacık bütçesinden payı; renk isteğe bağlı).
//
// Telefon için en ucuz yol: tür başına bir CPUParticles3D (bir çizim çağrısı; GL Compatibility'de güvenilir, GPU
// parçacığı gibi gölgelendirici derlemesi yok), ışıksız ve gölgesiz dörtgen, prosedürel doku (dosya yok, ElementFx gibi).
// Bütçe kademeye göre bölgedeki bütün türlerin toplamı (GraphicsQuality.Profiller → HavaParcacik): Pil 30, Dengeli 60, Yüksek 100.
// Yayıcı kameranın baktığı yerin çevresinde dünya koordinatında durur: parçacık doğduğu yerde kalır, kamera dönünce
// kaymaz. Bölge değişince eskinin parçacıkları 2 sn'de solar, yenisininki belirir (StilOrtam ile aynı süre ve eğri).

using System.Collections.Generic;
using Godot;

public partial class HavaParcacik : Node3D
{
    /// Yayıcı kutusunun yarı boyu (m) ve kameranın önünde kaç metrede durduğu.
    static readonly Vector3 Kutu = new(11f, 5.5f, 11f);
    const float Ileri = 10f;

    public static HavaParcacik Instance { get; private set; }

    /// Karışımlı (katkısız) parçacığın saydamlık çarpanı. Mobile çizici saydamı doğrusal renkte karıştırır; açık renkli
    /// toz/kül koyu zeminde Compatibility'dekinden belirgin daha opak görünüyordu (0.104.0 ölçümü, Kızıl Kanyon).
    /// Vulkan'ı olmayan telefonda (Compatibility'ye düşülünce) eski görünüm: 1.
    static float KarisimAlfa => GraphicsQuality.OpenGlGeriDustu ? 1f : 0.6f;

    sealed class Tarif
    {
        public string Tur;
        public float Pay = 1f;
        public Color? Renk;
    }

    sealed class Yayici
    {
        public string Bolge;
        public Tarif T;
        public CpuParticles3D P;
        public StandardMaterial3D Mat;
        public float Agirlik;    // 0..1 (geçişte solma)
        public float Hedef;
    }

    static Dictionary<string, List<Tarif>> _tarifler;
    readonly List<Yayici> _yayicilar = new();
    string _bolge = "";
    int _butce = -1;
    double _kontrol;

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    /// Bölgenin parçacık tarifi (bolge_paletleri.json → parcacik). Yazılmayan bölgede parçacık yok.
    static List<Tarif> Tarifler(string key)
    {
        if (_tarifler == null)
        {
            _tarifler = new Dictionary<string, List<Tarif>>();
            if (FileAccess.FileExists(StilOrtam.PalettePath))
            {
                var j = Json.ParseString(FileAccess.GetFileAsString(StilOrtam.PalettePath));
                if (j.VariantType == Variant.Type.Dictionary)
                    foreach (var (k, v) in j.AsGodotDictionary())
                    foreach (var (alan, ek) in new[] { ("parcacik", ""), ("parcacik_gece", "+Gece") })
                    {
                        if (v.VariantType != Variant.Type.Dictionary) continue;
                        var d = v.AsGodotDictionary();
                        if (!d.TryGetValue(alan, out var pv) || pv.VariantType != Variant.Type.Array) continue;
                        var list = new List<Tarif>();
                        foreach (var e in pv.AsGodotArray())
                        {
                            if (e.VariantType != Variant.Type.Dictionary) continue;
                            var ed = e.AsGodotDictionary();
                            var t = new Tarif { Tur = ed.TryGetValue("tur", out var tv) ? tv.AsString() : "" };
                            if (ed.TryGetValue("pay", out var p) && p.VariantType is Variant.Type.Float or Variant.Type.Int)
                                t.Pay = Mathf.Clamp((float)p.AsDouble(), 0f, 1f);
                            if (ed.TryGetValue("renk", out var r) && r.VariantType == Variant.Type.String)
                                t.Renk = GameDB.ParseColor(r.AsString(), Colors.White);
                            if (Tur(t.Tur) == null) { GD.PushWarning($"[Hava] tanınmayan parçacık türü: {t.Tur}"); continue; }
                            list.Add(t);
                        }
                        _tarifler[k.AsString() + ek] = list;
                    }
            }
        }
        return _tarifler.TryGetValue(key, out var l) ? l : null;
    }

    // ------------------------------------------------------------ türler

    sealed class TurAyar
    {
        public Vector2 Boy;                     // dörtgenin boyu (m)
        public float Omur;
        public Color Renk;
        public bool Katkili;                    // parlayan (ateş böceği, kıvılcım)
        public Vector3 Yercekimi;
        public Vector3 Yon = Vector3.Up;
        public float Yayilma = 180f;            // derece
        public float HizMin, HizMax;
        public float Sonum;                     // hız sönümü
        public float AciHiz;                    // ekranda dönme (derece/sn)
        public float OlcekMin = 0.7f, OlcekMax = 1.3f;
        public float KutuY = 1f, OrtaY;         // kutunun dikey boyu çarpanı, ortanın kameranın önündeki noktaya göre yüksekliği
        public bool Yanip;                      // ateş böceği: ömrü boyunca yanıp söner
        public int Kume = 1;                    // bir parçacıkta kaç tane (kar): çizim ve hesap artmadan sıklaşır
        public Vector2 KumeYayilma;             // kümenin yarı eni ve yarı boyu (m)
        public float Aci = 360f;                // doğarken rastgele dönüş
        public float Dolgu = 0.35f;             // doku: dolu ortanın yarıçapı (0..1)
    }

    static TurAyar Tur(string tur) => tur switch
    {
        // Ağaçlardan düşen yaprak: yavaş düşer, döner. Kameranın biraz üstünden doğar.
        "yaprak" => new TurAyar
        {
            Boy = new Vector2(0.4f, 0.24f), Omur = 9f, Renk = new Color(0.58f, 0.46f, 0.20f, 0.85f),
            Yercekimi = new Vector3(0.12f, -0.32f, 0.05f), HizMin = 0.1f, HizMax = 0.5f, Sonum = 0.05f, AciHiz = 110f,
            OrtaY = 2f, Dolgu = 0.8f,
        },
        // Çiçek açmış ağaçlardan süzülen taç yaprağı (şehir): küçük, hafif, rüzgârla yana kayar.
        "tacyapragi" => new TurAyar
        {
            Boy = new Vector2(0.15f, 0.10f), Omur = 11f, Renk = new Color(0.88f, 0.85f, 0.76f, 1f),
            Yercekimi = new Vector3(0.14f, -0.20f, 0.06f), Yon = new Vector3(1f, -0.3f, 0.4f), Yayilma = 60f,
            HizMin = 0.3f, HizMax = 0.9f, Sonum = 0.04f, AciHiz = 140f, OrtaY = 1f, Dolgu = 0.85f, OlcekMin = 0.75f, OlcekMax = 1.35f,
        },
        // Polen: havada asılı, ışıklı küçük nokta.
        "polen" => new TurAyar
        {
            Boy = new Vector2(0.13f, 0.13f), Omur = 7f, Renk = new Color(1f, 0.95f, 0.62f, 0.9f), Katkili = true,
            Yercekimi = new Vector3(0.05f, 0.02f, 0f), HizMin = 0.05f, HizMax = 0.25f, KutuY = 0.7f, OrtaY = -1f,
        },
        // Ateş böceği: yere yakın, yavaş, yanıp söner.
        "atesbocegi" => new TurAyar
        {
            Boy = new Vector2(0.24f, 0.24f), Omur = 6f, Renk = new Color(0.78f, 1f, 0.35f, 1f), Katkili = true,
            Yercekimi = Vector3.Zero, HizMin = 0.15f, HizMax = 0.45f, Sonum = 0f, KutuY = 0.45f, OrtaY = -3f,
            Yanip = true, OlcekMin = 0.8f, OlcekMax = 1.2f, Dolgu = 0.2f,
        },
        // Kül: gri pul, yavaşça yağar, rüzgârla hafif kayar.
        "kul" => new TurAyar
        {
            Boy = new Vector2(0.2f, 0.16f), Omur = 10f, Renk = new Color(0.82f, 0.80f, 0.77f, 0.9f),
            Yercekimi = new Vector3(0.10f, -0.28f, 0.04f), HizMin = 0.05f, HizMax = 0.3f, Sonum = 0.03f, AciHiz = 60f,
            OrtaY = 2f, Dolgu = 0.5f,
        },
        // Kıvılcım: turuncu, yerden yükselir, çabuk söner.
        "kivilcim" => new TurAyar
        {
            Boy = new Vector2(0.13f, 0.13f), Omur = 3.2f, Renk = new Color(1f, 0.55f, 0.15f, 1f), Katkili = true,
            Yon = Vector3.Up, Yayilma = 35f, Yercekimi = new Vector3(0.15f, 0.55f, 0f), HizMin = 0.4f, HizMax = 1.1f,
            Sonum = 0.1f, KutuY = 0.5f, OrtaY = -3f, OlcekMin = 0.6f, OlcekMax = 1.1f, Dolgu = 0.15f,
        },
        // Kar: iri taneler, dik ve yavaş iner. Her parçacık yedi tanelik bir küme.
        "kar" => new TurAyar
        {
            Boy = new Vector2(0.075f, 0.075f), Omur = 7f, Renk = new Color(0.96f, 0.98f, 1f, 1f),
            Yercekimi = Vector3.Zero, Yon = new Vector3(0.3f, -1f, 0.12f), Yayilma = 14f, HizMin = 0.9f, HizMax = 1.6f,
            OrtaY = 1.5f, Dolgu = 0.45f, Kume = 7, KumeYayilma = new Vector2(1.5f, 1.3f), Aci = 0f,
        },
        // Toz: büyük, soluk bulutçuk; rüzgârla yatay savrulur, yere yakın.
        "toz" => new TurAyar
        {
            Boy = new Vector2(2.6f, 1.5f), Omur = 7f, Renk = new Color(0.86f, 0.70f, 0.52f, 0.36f),
            Yercekimi = new Vector3(0.9f, 0.04f, 0.3f), Yon = new Vector3(1f, 0f, 0.3f), Yayilma = 25f,
            HizMin = 1.2f, HizMax = 2.6f, Sonum = 0.05f, KutuY = 0.4f, OrtaY = -3f, OlcekMin = 0.6f, OlcekMax = 1.5f,
            Dolgu = 0.05f,
        },
        _ => null,
    };

    static readonly Dictionary<float, Texture2D> Dokular = new();

    /// Yumuşak kenarlı yuvarlak doku (dolgu: dolu ortanın yarıçapı). Dörtgen enliyse elips olur (yaprak).
    static Texture2D Doku(float dolgu)
    {
        if (Dokular.TryGetValue(dolgu, out var t)) return t;
        var g = new Gradient
        {
            Offsets = new[] { 0f, dolgu, 1f },
            Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, dolgu > 0.4f ? 0.9f : 0.5f), new Color(1, 1, 1, 0) },
        };
        t = new GradientTexture2D
        {
            Gradient = g, Width = 32, Height = 32, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f),
        };
        Dokular[dolgu] = t;
        return t;
    }

    static Gradient Rampa(TurAyar a)
    {
        var g = new Gradient();
        if (a.Yanip)
        {
            // Ömür boyunca iki kez yanıp söner.
            g.Offsets = new[] { 0f, 0.12f, 0.3f, 0.45f, 0.6f, 0.78f, 1f };
            g.Colors = new[]
            {
                new Color(1, 1, 1, 0), new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.08f), new Color(1, 1, 1, 0.1f),
                new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.15f), new Color(1, 1, 1, 0),
            };
        }
        else
        {
            // Doğarken ve ölürken yumuşakça belirir/kaybolur (kutunun kenarında birden çıkmasın).
            g.Offsets = new[] { 0f, 0.15f, 0.8f, 1f };
            g.Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 1), new Color(1, 1, 1, 1), new Color(1, 1, 1, 0) };
        }
        return g;
    }

    /// Kamera düzleminde dağılmış, aynı boyda dörtgenler (parçacık kameraya dönük çizilir).
    static ArrayMesh KumeMesh(TurAyar a, Material mat)
    {
        var rnd = new RandomNumberGenerator { Seed = 11 };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < a.Kume; i++)
        {
            var o = new Vector3(rnd.RandfRange(-1, 1) * a.KumeYayilma.X, rnd.RandfRange(-1, 1) * a.KumeYayilma.Y, 0);
            var b = a.Boy * rnd.RandfRange(0.35f, 0.65f);   // yarı boy
            foreach (var (x, y) in new[] { (-1, -1), (1, 1), (1, -1), (-1, -1), (-1, 1), (1, 1) })
            {
                st.SetUV(new Vector2((x + 1) / 2f, (1 - y) / 2f));
                st.AddVertex(o + new Vector3(x * b.X, y * b.Y, 0));
            }
        }
        st.Index();
        st.SetMaterial(mat);
        return st.Commit();
    }

    /// Bölgenin parçacığı; yağış varsa onunki (anahtar: "1+Kar"); yağmurda ve fırtınada boş ("2+Dur").
    static List<Tarif> Yagisli(string anahtar)
    {
        if (Tarifler(anahtar) is { } hazir) return hazir;   // "2" ya da "2+Gece"
        int arti = anahtar.IndexOf('+');
        if (arti < 0) return null;
        return anahtar[(arti + 1)..] == nameof(Hava.Yagis.Kar) ? new List<Tarif> { new() { Tur = "kar" } } : new List<Tarif>();
    }

    Yayici Kur(string bolge, Tarif t, int adet)
    {
        var a = Tur(t.Tur);
        var renk = t.Renk ?? a.Renk;
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = a.Katkili ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            VertexColorUseAsAlbedo = true,
            AlbedoTexture = Doku(a.Dolgu),
            AlbedoColor = new Color(1, 1, 1, 0),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            DisableReceiveShadows = true,
            // Alçak kamerada burnun dibinden geçen parçacık koca bir leke olur: 4 m'den yakında söner.
            DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha,
            DistanceFadeMinDistance = 1.5f, DistanceFadeMaxDistance = 5f,
            // Sis uzaktakini zaten örter; parçacık sisin içinde de görünsün diye sis kapalı değil.
        };
        var p = new CpuParticles3D
        {
            Name = $"{t.Tur}_{bolge}",
            Amount = Mathf.Max(1, adet),
            Lifetime = a.Omur,
            Preprocess = a.Omur,          // bölgeye girince boş başlamasın
            OneShot = false,
            LocalCoords = false,
            Mesh = a.Kume > 1 ? KumeMesh(a, mat) : new QuadMesh { Size = a.Boy, Material = mat },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(Kutu.X, Kutu.Y * a.KutuY, Kutu.Z),
            Direction = a.Yon,
            Spread = a.Yayilma,
            Gravity = a.Yercekimi,
            InitialVelocityMin = a.HizMin,
            InitialVelocityMax = a.HizMax,
            DampingMin = a.Sonum,
            DampingMax = a.Sonum,
            AngleMin = 0f,
            AngleMax = a.Aci,
            AngularVelocityMin = -a.AciHiz,
            AngularVelocityMax = a.AciHiz,
            ScaleAmountMin = a.OlcekMin,
            ScaleAmountMax = a.OlcekMax,
            Color = renk,
            ColorRamp = Rampa(a),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // Görüntü sınırı kutudan biraz büyük: yayıcı her zaman kameranın önünde, kırpılmasın.
            VisibilityAabb = new Aabb(-Kutu * 1.6f, Kutu * 3.2f),
            Emitting = true,
        };
        // Görsel ölçümde (--gorsel-olcum) her seferinde aynı parçacıklar: önce/sonra görüntüsü rastgelelikten oynamasın.
        if (StilOrtam.SabitBolge != null) { p.UseFixedSeed = true; p.Seed = 1234; }
        AddChild(p);
        p.Position = new Vector3(0, a.OrtaY, 0);
        return new Yayici { Bolge = bolge, T = t, P = p, Mat = mat };
    }

    /// Bölgenin yayıcılarını kurar (bütçe paylara göre bölünür).
    void BolgeKur(string bolge)
    {
        var list = Yagisli(bolge);
        if (list == null || list.Count == 0) return;
        float toplam = 0f;
        foreach (var t in list) toplam += t.Pay;
        if (toplam <= 0f) return;
        foreach (var t in list)
        {
            int adet = Mathf.RoundToInt(_butce * t.Pay / Mathf.Max(1f, toplam));
            if (adet <= 0) continue;
            _yayicilar.Add(Kur(bolge, t, adet));
        }
    }

    void Temizle()
    {
        foreach (var y in _yayicilar) y.P.QueueFree();
        _yayicilar.Clear();
    }

    public override void _Process(double delta)
    {
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null) return;

        _kontrol -= delta;
        if (_kontrol <= 0)
        {
            _kontrol = 0.25;
            // Bütçe kademe tablosundan (GraphicsQuality.Profiller → HavaParcacik: Pil 30, Dengeli 60, Yüksek 100).
            int butce = GraphicsQuality.P.HavaParcacik;
            string bolge = StilOrtam.Instance?.Bolge ?? "";
            if (Hava.Bolgede(bolge) is var yagis and not Hava.Yagis.Yok) bolge += "+" + yagis;
            else if (HavaDurumu.Simdi.Siddet > 0.35f) bolge += "+Dur";
            else if (StilOrtam.Instance?.Gece > 0.5f && Tarifler(bolge + "+Gece") != null) bolge += "+Gece";
            if (butce != _butce)
            {
                // Kademe değişti: hepsi yeni sayıyla baştan kurulur (Amount değişince yayıcı zaten sıfırlanır).
                _butce = butce;
                Temizle();
                _bolge = bolge;
                BolgeKur(bolge);
                foreach (var y in _yayicilar) y.Agirlik = y.Hedef = 1f;
            }
            else if (bolge != _bolge)
            {
                _bolge = bolge;
                // Eskiler sönmeye başlar (yeni parçacık doğurmaz), aynı bölgenin eski yayıcısı varsa geri gelir.
                bool var = false;
                foreach (var y in _yayicilar)
                {
                    y.Hedef = y.Bolge == bolge ? 1f : 0f;
                    var |= y.Bolge == bolge;
                }
                if (!var)
                {
                    int ilk = _yayicilar.Count;
                    BolgeKur(bolge);
                    for (int i = ilk; i < _yayicilar.Count; i++) { _yayicilar[i].Agirlik = 0f; _yayicilar[i].Hedef = 1f; }
                }
                // Görsel ölçüm noktadan noktaya atlar: geçiş beklenmez.
                if (StilOrtam.SabitBolge != null)
                    foreach (var y in _yayicilar) y.Agirlik = y.Hedef;
            }
        }

        // Kameranın baktığı yerin çevresi (yerden yükseklik kameranın önündeki noktanın zemininden).
        var fwd = -cam.GlobalTransform.Basis.Z;
        fwd.Y = 0;
        fwd = fwd.LengthSquared() > 0.001f ? fwd.Normalized() : Vector3.Forward;
        var merkez = cam.GlobalPosition + fwd * Ileri;
        merkez.Y = WorldBuilder.GroundHeight(merkez.X, merkez.Z) + Kutu.Y;
        GlobalPosition = merkez;

        float adim = (float)delta / StilOrtam.GecisSuresi;
        for (int i = _yayicilar.Count - 1; i >= 0; i--)
        {
            var y = _yayicilar[i];
            if (y.Agirlik != y.Hedef) y.Agirlik = y.Hedef > y.Agirlik ? Mathf.Min(y.Hedef, y.Agirlik + adim) : Mathf.Max(y.Hedef, y.Agirlik - adim);
            float s = y.Agirlik * y.Agirlik * (3f - 2f * y.Agirlik);
            // Işıksız çizilen yaprak, toz ve kül gece kararır; ateş böceği, polen ve kıvılcım kendi ışığıyla parlar.
            float ton = y.Mat.BlendMode == BaseMaterial3D.BlendModeEnum.Mix ? 1f - 0.72f * (StilOrtam.Instance?.Gece ?? 0f) : 1f;
            y.Mat.AlbedoColor = new Color(ton, ton, ton, s * (y.Mat.BlendMode == BaseMaterial3D.BlendModeEnum.Mix ? KarisimAlfa : 1f));
            y.P.Emitting = y.Hedef > 0f;
            y.P.Visible = s > 0.001f;
            if (y.Hedef <= 0f && y.Agirlik <= 0f)
            {
                y.P.QueueFree();
                _yayicilar.RemoveAt(i);
            }
        }
    }
}
