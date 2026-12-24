// Büyü efektlerinin görünüşü: alev kılıfı, meteor kayası, buz kristali, yıldırım kolu ve duman öbeği. Gölgelendiriciler
// Stil/efekt_*.gdshader; ağlar ve duman dokusu burada bir kez üretilir. Süre, yarıçap ve parçacık bütçesi ElementFx.cs'te.

using System.Collections.Generic;
using Godot;

public static partial class ElementFx
{
    /// Yerdeki dairelerden (GroundDisc, öncelik 2) sonra çizilir; yoksa daire alevin ve buzun üstüne biner.
    const int Ustte = 3;

    static readonly Dictionary<string, Shader> Golgelendiriciler = new();
    static Shader Golgelendirici(string ad)
    {
        if (!Golgelendiriciler.TryGetValue(ad, out var s))
            Golgelendiriciler[ad] = s = ResourceLoader.Load<Shader>($"res://Stil/{ad}.gdshader");
        return s;
    }

    static readonly QuadMesh BirimKare = new() { Size = Vector2.One };

    /// Gölgelendiriciyle çizilen düz kare (boy m): renk ve tohum verilir, "ilerleme" 0 → 1 Tik'te değişir.
    static (MeshInstance3D, ShaderMaterial) GolgePano(Node3D o, string ad, float boy, Color c)
    {
        var m = new ShaderMaterial { Shader = Golgelendirici(ad), RenderPriority = Ustte };
        c = c.SrgbToLinear();
        m.SetShaderParameter("renk", new Vector3(c.R, c.G, c.B));
        m.SetShaderParameter("tohum", GD.Randf() * 20f);
        var mi = Cisim(BirimKare, m);
        mi.Scale = Vector3.One * boy;
        o.AddChild(mi);
        return (mi, m);
    }

    static Texture2D _duman;

    /// Alev ve duman parçacıklarının dokusu: kenarı düzensiz, içi bulutlu öbek (düz yuvarlak nokta yerine).
    static Texture2D Duman()
    {
        if (_duman != null) return _duman;
        const int B = 64;
        var g = new FastNoiseLite { Seed = 7, Frequency = 0.055f, FractalOctaves = 3 };
        var im = Image.CreateEmpty(B, B, false, Image.Format.Rgba8);
        for (int y = 0; y < B; y++)
            for (int x = 0; x < B; x++)
            {
                var d = new Vector2(x + 0.5f, y + 0.5f) / (B * 0.5f) - Vector2.One;
                float n = g.GetNoise2D(x, y) * 0.5f + 0.5f;
                float a = Mathf.SmoothStep(0f, 0.55f, 1f - d.Length() - (1f - n) * 0.45f + 0.12f);
                a *= 1f - Mathf.SmoothStep(0.85f, 1f, d.Length());
                float r = 0.72f + 0.28f * n;
                im.SetPixel(x, y, new Color(r, r, r, a));
            }
        im.GenerateMipmaps();
        return _duman = ImageTexture.CreateFromImage(im);
    }

    static StandardMaterial3D _dumanMat;

    static Curve _kabar;

    /// Parçacıkları duman dokusuna çevirir ve her birini rastgele döndürür. kabar: küçülmek yerine açılarak dağılır.
    static CpuParticles3D Obek(CpuParticles3D p, bool kabar = false)
    {
        if (_dumanMat == null)
        {
            _dumanMat = (StandardMaterial3D)ParcaMat().Duplicate();
            _dumanMat.AlbedoTexture = Duman();
            _dumanMat.RenderPriority = Ustte + 1;
        }
        ((QuadMesh)p.Mesh).Material = _dumanMat;
        if (kabar)
        {
            if (_kabar == null)
            {
                _kabar = new Curve();
                _kabar.AddPoint(new Vector2(0, 0.45f));
                _kabar.AddPoint(new Vector2(1, 1));
            }
            p.ScaleAmountCurve = _kabar;
        }
        p.AngleMin = -180f;
        p.AngleMax = 180f;
        p.AngularVelocityMin = -60f;
        p.AngularVelocityMax = 60f;
        return p;
    }

    static SphereMesh _kure;
    static SphereMesh Kure => _kure ??= new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 20, Rings = 12 };

    static SphereMesh _kalkanKure;
    /// Kenarı düz çizgi vermesin diye daha sık küre (kalkanın kenarı ekranda büyük durur).
    static SphereMesh KalkanKure => _kalkanKure ??= new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 16 };

    static MeshInstance3D Cisim(Mesh ag, Material m) => new()
    {
        Mesh = ag, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    /// Alev kılıfı: r yarıçaplı küre; kuyruk, yarıçapın katı olarak arkaya (+Z) uzama.
    static MeshInstance3D Alev(float r, float kuyruk, float olcek = 2.2f, float hiz = 3f)
    {
        var m = new ShaderMaterial { Shader = Golgelendirici("efekt_alev"), RenderPriority = Ustte };
        m.SetShaderParameter("kuyruk", kuyruk);
        m.SetShaderParameter("olcek", olcek);
        m.SetShaderParameter("hiz", hiz);
        m.SetShaderParameter("tohum", GD.Randf() * 20f);
        var mi = Cisim(Kure, m);
        mi.Scale = Vector3.One * r;
        mi.ExtraCullMargin = r * (kuyruk + 1f);
        return mi;
    }

    static ShaderMaterial _kor;
    static MeshInstance3D Kaya(float r)
    {
        _kor ??= new ShaderMaterial { Shader = Golgelendirici("efekt_kor") };
        var mi = Cisim(Kure, _kor);
        mi.Scale = Vector3.One * r;
        return mi;
    }

    static readonly Dictionary<float, ShaderMaterial> BuzMat = new();
    static ShaderMaterial Buz(float saydam)
    {
        if (BuzMat.TryGetValue(saydam, out var m)) return m;
        m = new ShaderMaterial { Shader = Golgelendirici("efekt_buz"), RenderPriority = Ustte };
        m.SetShaderParameter("saydam", saydam);
        return BuzMat[saydam] = m;
    }

    /// Kristal ağı: altıgen, düz yüzlü gövde ve sivri uç. Boy 1 m, dip y=0, uç y=1; UV.y dipten uca.
    /// Her tohum başka eğri: kenarlar eşit değil, uç ortada değil.
    static readonly Dictionary<int, ArrayMesh> Kristaller = new();
    static ArrayMesh Kristal(int tohum, bool kume)
    {
        int anahtar = tohum * 2 + (kume ? 1 : 0);
        if (Kristaller.TryGetValue(anahtar, out var ag)) return ag;
        var rng = new RandomNumberGenerator { Seed = (ulong)(tohum * 97 + 13) };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Biri(Vector3 dip, Basis yon, float boy, float r)
        {
            const int K = 6;
            var alt = new Vector3[K];
            var ust = new Vector3[K];
            for (int i = 0; i < K; i++)
            {
                float a = (i + rng.RandfRange(-0.25f, 0.25f)) * Mathf.Tau / K;
                float k = r * rng.RandfRange(0.8f, 1.15f);
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                alt[i] = d * k;
                ust[i] = d * k * 0.72f + Vector3.Up * boy * rng.RandfRange(0.5f, 0.72f);
            }
            var uc = new Vector3(rng.RandfRange(-0.3f, 0.3f) * r, boy, rng.RandfRange(-0.3f, 0.3f) * r);
            void Ucgen(Vector3 a, Vector3 b, Vector3 c)
            {
                var n = yon * (c - a).Cross(b - a).Normalized();
                foreach (var v in new[] { a, b, c })
                {
                    st.SetNormal(n);
                    st.SetUV(new Vector2(0, v.Y / boy));
                    st.AddVertex(dip + yon * v);
                }
            }
            for (int i = 0; i < K; i++)
            {
                int j = (i + 1) % K;
                Ucgen(alt[i], ust[j], ust[i]);
                Ucgen(alt[i], alt[j], ust[j]);
                Ucgen(ust[i], ust[j], uc);
            }
        }
        Biri(Vector3.Zero, Basis.Identity, 1f, kume ? 0.15f : 0.17f);
        if (kume)
            for (int i = 0; i < 2; i++)
            {
                float a = rng.RandfRange(0, Mathf.Tau);
                var yan = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Biri(yan * 0.1f, new Basis(yan.Cross(Vector3.Up).Normalized(), -rng.RandfRange(0.45f, 0.8f)),
                    rng.RandfRange(0.42f, 0.62f), 0.09f);
            }
        ag = st.Commit();
        return Kristaller[anahtar] = ag;
    }

    static bool _isindi;

    /// Büyü gölgelendiricilerini yükleme ekranının arkasında bir kez çizer; ilk büyüde telefon takılmasın.
    public static void Isindir(Camera3D kamera)
    {
        if (_isindi || kamera == null) return;
        _isindi = true;
        var onu = kamera.GlobalPosition - kamera.GlobalTransform.Basis.Z * 3f;
        var o = Kok(kamera.GetTree().Root, onu, 0.3f, "EfektIsinma");
        o.AddChild(Alev(0.05f, 1f));
        o.AddChild(Kaya(0.05f));
        var buz = Diken(Vector3.Zero, 0.1f, 0f);
        o.AddChild(buz);
        var kalkan = Cisim(KalkanKure, new ShaderMaterial { Shader = Golgelendirici("efekt_kalkan"), RenderPriority = Ustte });
        kalkan.Scale = Vector3.One * 0.05f;
        o.AddChild(kalkan);
        foreach (var ad in new[] { "efekt_kesik", "efekt_dalga", "efekt_savurma", "efekt_simge" })
            GolgePano(o, ad, 0.05f, Colors.White).Item2.SetShaderParameter("ilerleme", 0.4f);
        Sutun(o, 0.05f, 0.05f, Colors.White).Item2.SetShaderParameter("ilerleme", 0.3f);
        var iz = new IzSeridi(o, 0.05f, 1f, Colors.White);
        iz.Guncelle(onu, 0f);
        iz.Guncelle(onu + Vector3.Up * 0.1f, 0.01f);
        Obek(Parcacik(o, 2, 0.3f, 0.05f, Colors.White, Colors.White, tekSefer: false));
        Parcacik(o, 2, 0.3f, 0.05f, Colors.White, Colors.White, tekSefer: false, add: true);
        Simsek(o, onu, onu + Vector3.Up * 0.2f, false, 0.1f);
        var d = new GroundDisc();
        o.AddChild(d);
        d.Set(onu, 0.2f, Element.Alev);
    }

    // ------------------------------------------------------------ yıldırım

    /// İki nokta arasında orta noktadan kırılarak giden yol (2^bolum parça).
    static Vector3[] KirikYol(RandomNumberGenerator rng, Vector3 a, Vector3 b, int bolum, float sapma)
    {
        int n = 1 << bolum;
        var y = new Vector3[n + 1];
        y[0] = a;
        y[n] = b;
        for (int adim = n; adim > 1; adim /= 2, sapma *= 0.55f)
            for (int i = adim / 2; i < n; i += adim)
                y[i] = (y[i - adim / 2] + y[i + adim / 2]) / 2
                    + new Vector3(rng.RandfRange(-1, 1), rng.RandfRange(-1, 1), rng.RandfRange(-1, 1)) * sapma;
        return y;
    }

    /// Kırık yolu şerit olarak ağa ekler. en: yarı en (m), uca doğru incelir (incel).
    static void Serit(SurfaceTool st, Vector3[] y, float en, float isik, bool incel)
    {
        for (int i = 0; i < y.Length - 1; i++)
        {
            void Kose(int k, float x)
            {
                float t = (float)k / (y.Length - 1);
                var yon = (y[Mathf.Min(k + 1, y.Length - 1)] - y[Mathf.Max(k - 1, 0)]).Normalized();
                st.SetNormal(yon);
                st.SetUV(new Vector2(x, t));
                st.SetUV2(new Vector2(en * (incel ? 1f - 0.8f * t : 1f), isik * (incel ? 1f - t : 1f)));
                st.AddVertex(y[k]);
            }
            Kose(i, 0); Kose(i, 1); Kose(i + 1, 1);
            Kose(i, 0); Kose(i + 1, 1); Kose(i + 1, 0);
        }
    }

    /// Yıldırım: ana kol ve ondan ayrılan ince dallar; 0,06 sn'de bir yeniden kırılır, 0,34 sn'de titreyerek söner.
    static void Simsek(Node parent, Vector3 from, Vector3 to, bool sonuk, float kalinlik = 1f)
    {
        var o = Kok(parent, from, 0.34f, "Simsek");
        var m = new ShaderMaterial { Shader = Golgelendirici("efekt_simsek") };
        m.SetShaderParameter("renk", Sonuk(Element.Yildirim, sonuk) with { A = 1f });
        var mi = Cisim(null, m);
        mi.ExtraCullMargin = 0.5f;
        o.AddChild(mi);
        var rng = new RandomNumberGenerator();
        var son = to - from;
        float uz = son.Length();
        int dal = Carpan < 1f ? 1 : 3;
        void Kir()
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            var ana = KirikYol(rng, Vector3.Zero, son, 4, Mathf.Min(0.7f, uz * 0.09f));
            Serit(st, ana, 0.2f * kalinlik, 1f, false);
            for (int i = 0; i < dal; i++)
            {
                int k = rng.RandiRange(3, 13);
                var yon = (ana[k + 1] - ana[k]).Normalized()
                    + new Vector3(rng.RandfRange(-1, 1), rng.RandfRange(-1, 0.6f), rng.RandfRange(-1, 1)) * 0.8f;
                Serit(st, KirikYol(rng, ana[k], ana[k] + yon * uz * rng.RandfRange(0.1f, 0.2f), 3, uz * 0.02f),
                    0.11f * kalinlik, 0.8f, true);
            }
            mi.Mesh = st.Commit();
        }
        float sonraki = 0.06f;
        o.Tik = (k, t) =>
        {
            if (t >= sonraki) { Kir(); sonraki = t + 0.06f; }
            float titre = t < 0.12f ? 1f : 0.55f + 0.45f * Mathf.Sin(t * 95f);
            m.SetShaderParameter("guc", titre * (1f - Mathf.SmoothStep(0.16f, 0.34f, t)) * (sonuk ? 0.55f : 1f));
        };
        Kir();
    }
}
