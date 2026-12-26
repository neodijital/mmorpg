// Meydandaki güvercinler (0.288.0): taşların üstünde yem arayan sürüler. Yanlarına gelince hep birden havalanır, meydanın
// başka bir yerine konarlar. Gece ve yağışta ortada görünmezler. Yerleri Harita/<ad>_sus.json → "guvercin": [[x, z], ...]
// (sürüden çok yer olmalı ki kaçacak boş yer kalsın). Yalnız görüntü: herkes kendi ekranında görür, sunucu bilmez.
//
// Çizim yükü: bütün kuşlar tek MultiMesh (~220 üçgen/kuş); kanat ve gagalama gölgelendiricide (Doga/Sehir/kus.gdshader).

using System;
using System.Collections.Generic;
using Godot;

public partial class Kuslar : MultiMeshInstance3D
{
    const int SuruBoyu = 8, Suruler = 4;
    const float Urkme = 5.5f;       // oyuncu bu kadar yaklaşınca havalanırlar (m)
    const float Gorus = 95f;
    const float Buyut = 1.4f;      // telefonda seçilsin diye gerçeğinden biraz iri

    const float Ayak = 0.045f;      // modelde ayağın yüksekliği

    enum Hal { Yerde, Ucuyor, Yok }

    struct Kus
    {
        public Hal Hal;
        public Vector3 Yer, A, B;   // A → B: uçuşun iki ucu
        public float Yon, Yuks, Yan, Sure, T, Faz, Adim;
        public bool Gidiyor;        // uçuşun sonunda gözden kaybolur
    }

    public static Kuslar Instance { get; private set; }

    readonly List<Vector3> _yerler = new();
    readonly Kus[] _kus = new Kus[SuruBoyu * Suruler];
    readonly int[] _suruYeri = new int[Suruler];
    readonly float[] _gez = new float[Suruler];   // kendiliğinden yer değiştirmeye kalan süre
    readonly Random _r = new(5);
    float _yavas;
    bool _saklandi;

    public static void Kur(Node3D parent, Godot.Collections.Array yerler)
    {
        if (yerler.Count <= Suruler) return;
        var k = new Kuslar { Name = "Guvercinler" };
        foreach (var v in yerler)
        {
            var e = v.AsGodotArray();
            float x = (float)e[0].AsDouble(), z = (float)e[1].AsDouble();
            k._yerler.Add(new Vector3(x, Terrain.Height(x, z), z));
        }
        parent.AddChild(k);
    }

    public override void _Ready()
    {
        Instance = this;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/Sehir/kus.gdshader") };
        m.SetShaderParameter("albedo_tex", GD.Load<Texture2D>("res://Doga/Sehir/guvercin.png"));
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
            Mesh = Ag(m), InstanceCount = _kus.Length,
        };
        var kutu = new Aabb(_yerler[0], Vector3.Zero);
        foreach (var y in _yerler) kutu = kutu.Expand(y);
        CustomAabb = kutu.Grow(12f);
        CastShadow = ShadowCastingSetting.On;
        for (int s = 0; s < Suruler; s++)
        {
            _suruYeri[s] = s;
            _gez[s] = Ara(35, 80);
            for (int i = s * SuruBoyu; i < (s + 1) * SuruBoyu; i++)
            {
                _kus[i].Faz = Ara(0, 1);
                _kus[i].Hal = Hal.Yerde;
                _kus[i].Yer = Kon(s);
                _kus[i].Yon = Ara(0, Mathf.Tau);
                _kus[i].Adim = Ara(0, 4);
                // Güvercinlerin çoğu gri, kimi açık, kimi kızıl kahve.
                float t = Ara(0, 1);
                Multimesh.SetInstanceColor(i, t < 0.65f ? new Color(1, 1, 1) * Ara(0.8f, 1.05f) : t < 0.85f ? new Color(1.45f, 1.42f, 1.36f) : new Color(1.15f, 0.82f, 0.66f));
                Yaz(i);
            }
        }
    }

    public override void _ExitTree() { if (Instance == this) Instance = null; }

    float Ara(float a, float b) => a + (float)_r.NextDouble() * (b - a);

    /// Sürünün yerinde bir kuşun duracağı nokta.
    Vector3 Kon(int suru)
    {
        float a = Ara(0, Mathf.Tau), d = 2.6f * Mathf.Sqrt(Ara(0, 1));
        var y = _yerler[_suruYeri[suru]] + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
        y.Y = Terrain.Height(y.X, y.Z);
        return y;
    }

    public override void _Process(double delta)
    {
        if (LocalPlayer.Instance is not { } lp) return;
        float dt = Mathf.Min((float)delta, 0.1f);
        var ben = lp.GlobalPosition;
        float uzak = CustomAabb.HasPoint(ben) ? 0f : (CustomAabb.GetCenter() - ben).Length() - CustomAabb.Size.Length() * 0.5f;
        Visible = uzak < Gorus;
        if (!Visible) return;

        // Gece ve yağışta damların altına çekilirler; hava açılınca yine iner.
        bool saklan = StilOrtam.Instance is { } o && (o.Gece > 0.5f || HavaDurumu.Simdi.Yagmurlu);
        if (saklan != _saklandi)
        {
            _saklandi = saklan;
            for (int s = 0; s < Suruler; s++) Kaldir(s, _suruYeri[s], saklan);
        }

        _yavas += dt;
        bool adim = _yavas > 0.1f;   // yerdekiler saniyede on kez, uçanlar her karede
        for (int s = 0; s < Suruler; s++)
        {
            bool yerde = true, urktu = false;
            for (int i = s * SuruBoyu; i < (s + 1) * SuruBoyu; i++)
            {
                ref var k = ref _kus[i];
                if (k.Hal == Hal.Ucuyor) { Uc(ref k, dt, s); Yaz(i); }
                if (k.Hal != Hal.Yerde) { yerde = false; continue; }
                if (!adim) continue;
                float dx = k.Yer.X - ben.X, dz = k.Yer.Z - ben.Z;
                if (dx * dx + dz * dz < Urkme * Urkme) urktu = true;
                if (Yuru(ref k, s, _yavas)) Yaz(i);
            }
            if (!adim || _saklandi) continue;
            _gez[s] -= _yavas;
            if (urktu || (yerde && _gez[s] < 0)) { Kaldir(s, BosYer(ben), false); if (urktu) Ses.Cal("kanat", _kus[s * SuruBoyu].Yer, -7f); }
        }
        if (adim) _yavas = 0;
    }

    /// Oyuncudan uzak, başka sürünün durmadığı bir yer.
    int BosYer(Vector3 ben)
    {
        int iyi = 0;
        float puan = float.MinValue;
        for (int i = 0; i < _yerler.Count; i++)
        {
            if (Array.IndexOf(_suruYeri, i) >= 0) continue;
            float d = new Vector2(_yerler[i].X - ben.X, _yerler[i].Z - ben.Z).Length();
            float p = (d < 14 ? -50 : 0) - Mathf.Abs(d - 24) * 0.5f + Ara(0, 12);   // çok uzağa değil: konduğu görülsün
            if (p > puan) { puan = p; iyi = i; }
        }
        return iyi;
    }

    void Kaldir(int s, int yer, bool git)
    {
        _suruYeri[s] = yer;
        _gez[s] = Ara(35, 80);
        float yan = Ara(0, 1) < 0.5f ? -1 : 1;
        for (int i = s * SuruBoyu; i < (s + 1) * SuruBoyu; i++)
        {
            ref var k = ref _kus[i];
            if (k.Hal == Hal.Yok && git) continue;
            var hedef = Kon(s);
            if (k.Hal == Hal.Yok) k.Yer = hedef + new Vector3(Ara(-25, 25), 28, Ara(-25, 25));   // geri dönüş: çatıların üstünden iner
            k.A = k.Yer;
            k.B = git ? k.Yer + new Vector3(Ara(-30, 30), 30, Ara(-30, 30)) : hedef;
            k.Gidiyor = git;
            float yol = (k.B - k.A).Length();
            k.Yuks = git ? 0 : Mathf.Clamp(yol * 0.22f, 3.5f, 8f) + Ara(-0.8f, 1.2f);
            k.Yan = yan * (yol * 0.16f + Ara(-1.5f, 1.5f));
            k.Sure = yol / Ara(7.5f, 9f) + 1.1f;
            k.T = -Ara(0, 0.45f);
            k.Hal = Hal.Ucuyor;
        }
    }

    static Vector3 Nokta(in Kus k, float t)
    {
        float e = t * t * (3 - 2 * t) * 0.6f + t * 0.4f;
        var p = k.A.Lerp(k.B, e);
        var yatay = new Vector3(k.B.X - k.A.X, 0, k.B.Z - k.A.Z);
        var dik = yatay.LengthSquared() > 0.01f ? new Vector3(-yatay.Z, 0, yatay.X).Normalized() : Vector3.Right;
        float s = Mathf.Sin(Mathf.Pi * t);
        p += dik * (k.Yan * s);
        p.Y += k.Yuks * Mathf.Pow(s, 0.75f);   // dik kalkar, dik iner
        return p;
    }

    void Uc(ref Kus k, float dt, int suru)
    {
        k.T += dt / Mathf.Max(k.T < 0 ? 1f : k.Sure, 0.1f);
        if (k.T < 0) return;
        if (k.T >= 1)
        {
            k.Yer = k.B;
            k.Hal = k.Gidiyor ? Hal.Yok : Hal.Yerde;
            k.Adim = Ara(1, 3);
            return;
        }
        var yeni = Nokta(k, k.T);
        var y = yeni - k.Yer;
        if (y.X * y.X + y.Z * y.Z > 1e-6f) k.Yon = Mathf.LerpAngle(k.Yon, Mathf.Atan2(y.X, y.Z), Mathf.Min(1, dt * 9));
        k.Yer = yeni;
    }

    /// Yerde arada bir iki üç adım atar; kıpırdadıysa true.
    bool Yuru(ref Kus k, int suru, float dt)
    {
        k.Adim -= dt;
        if (k.Adim > 0) return false;
        if (k.Adim < -0.7f) { k.Adim = Ara(1.2f, 5f); return true; }
        if (k.Adim > -dt)   // yeni yön: sürüden uzaklaştıysa geriye
        {
            var c = _yerler[_suruYeri[suru]] - k.Yer;
            k.Yon = c.X * c.X + c.Z * c.Z > 7f ? Mathf.Atan2(c.X, c.Z) + Ara(-0.5f, 0.5f) : k.Yon + Ara(-1.4f, 1.4f);
        }
        k.Yer += new Vector3(Mathf.Sin(k.Yon), 0, Mathf.Cos(k.Yon)) * (0.45f * dt);
        k.Yer.Y = Terrain.Height(k.Yer.X, k.Yer.Z);
        return true;
    }

    void Yaz(int i)
    {
        ref var k = ref _kus[i];
        float ucus = 0, cirp = 0;
        var b = new Basis(Vector3.Up, k.Yon);
        if (k.Hal == Hal.Ucuyor && k.T >= 0)
        {
            float gecen = k.T * k.Sure, kalan = (1 - k.T) * k.Sure;
            ucus = Mathf.Min(1, Mathf.Min(gecen / 0.15f, k.Gidiyor ? 1 : kalan / 0.2f));
            // Kalkarken ve konarken çırpar, arada kısa kısa süzülür.
            cirp = Mathf.Max(Mathf.SmoothStep(1.5f, 0.9f, Mathf.Min(gecen, kalan)), Mathf.Sin(gecen * 3.1f + k.Faz * 6f) > -0.35f ? 1 : 0.1f);
            float egim = Mathf.Clamp(Mathf.Cos(Mathf.Pi * k.T) * (k.Gidiyor ? 0.4f : 0.7f), -0.35f, 0.6f);
            b *= new Basis(Vector3.Right, -egim);
        }
        Multimesh.SetInstanceTransform(i, new Transform3D(b.Scaled(Vector3.One * (k.Hal == Hal.Yok ? 0f : Buyut)), k.Yer - Vector3.Up * (Ayak * Buyut)));
        bool yuruyor = k.Hal == Hal.Yerde && k.Adim <= 0;
        Multimesh.SetInstanceCustomData(i, new Color(ucus, k.Faz, k.Hal == Hal.Yerde && !yuruyor ? 1 : 0, cirp));
    }

    // Denemeler (KusTest.cs)
    public void DevKaldir() => Kaldir(0, BosYer(LocalPlayer.Instance.GlobalPosition), false);
    public Vector3 DevYer(int suru) => _yerler[_suruYeri[suru]];
    public bool DevGizli => Array.TrueForAll(_kus, k => k.Hal == Hal.Yok);
    public int DevYerde(int suru)
    {
        int n = 0;
        for (int i = suru * SuruBoyu; i < (suru + 1) * SuruBoyu; i++) if (_kus[i].Hal == Hal.Yerde) n++;
        return n;
    }

    // ------------------------------------------------------------ model

    /// Güvercin: önü +Z, boyu ~0,33 m. Gövde kuyruktan gagaya tek boru, iki kanat, iki bacak.
    static ArrayMesh Ag(Material malzeme)
    {
        // z, orta yükseklik, yarı en, yarı boy, dokuda v
        float[,] h =
        {
            { -0.165f, 0.105f, 0.030f, 0.004f, 0.00f }, { -0.115f, 0.115f, 0.027f, 0.010f, 0.16f }, { -0.075f, 0.125f, 0.040f, 0.032f, 0.28f },
            { -0.030f, 0.130f, 0.056f, 0.052f, 0.40f }, { 0.025f, 0.138f, 0.060f, 0.058f, 0.53f }, { 0.070f, 0.155f, 0.046f, 0.048f, 0.64f },
            { 0.093f, 0.188f, 0.028f, 0.030f, 0.74f }, { 0.103f, 0.216f, 0.026f, 0.026f, 0.82f }, { 0.122f, 0.226f, 0.023f, 0.022f, 0.89f },
            { 0.137f, 0.221f, 0.010f, 0.009f, 0.94f }, { 0.162f, 0.212f, 0.002f, 0.002f, 1.00f },
        };
        const int Dilim = 8;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int n = h.GetLength(0), kose = 0;
        for (int i = 0; i < n; i++)
            for (int j = 0; j <= Dilim; j++)
            {
                float a = Mathf.Tau * j / Dilim, sx = Mathf.Sin(a), cy = Mathf.Cos(a);   // j = 0 sırt
                float u = 1 - Mathf.Abs(1 - 2f * j / Dilim);                              // sırt 0, karın 1: iki yan aynı
                st.SetNormal(new Vector3(sx, cy, i > 7 ? 0.4f : i < 2 ? -0.2f : 0).Normalized());
                st.SetUV(new Vector2(0.01f + u * 0.48f, 1 - h[i, 4]));
                st.SetUV2(new Vector2(0, Mathf.Clamp((h[i, 0] - 0.03f) / 0.06f, 0, 1)));
                st.AddVertex(new Vector3(sx * h[i, 2], h[i, 1] + cy * h[i, 3], h[i, 0]));
                kose++;
            }
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < Dilim; j++)
            {
                int a = i * (Dilim + 1) + j, b = a + Dilim + 1;
                foreach (int x in new[] { a, b, a + 1, a + 1, b, b + 1 }) st.AddIndex(x);
            }
        // Kanat: omuzdan uca dört kesit (uzaklık, ön z, arka z).
        float[,] kn = { { 0.012f, 0.060f, -0.070f }, { 0.10f, 0.080f, -0.065f }, { 0.19f, 0.060f, -0.055f }, { 0.275f, -0.005f, -0.050f } };
        foreach (float yan in new[] { 1f, -1f })
        {
            int bas = kose;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++)
                {
                    float z = Mathf.Lerp(kn[i, 1], kn[i, 2], j / 2f);
                    st.SetNormal(Vector3.Up);
                    st.SetUV(new Vector2(0.51f + 0.48f * kn[i, 0] / 0.275f, 0.02f + 0.96f * j / 2f));
                    st.SetUV2(new Vector2(yan * kn[i, 0], 0));
                    st.AddVertex(new Vector3(yan * kn[i, 0], 0.165f, z));
                    kose++;
                }
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                {
                    int a = bas + i * 3 + j;
                    foreach (int x in new[] { a, a + 3, a + 1, a + 1, a + 3, a + 4 }) st.AddIndex(x);
                }
        }
        // Bacak: gövdeden yere inen ince üçgen; rengi göz halkasının turuncusu.
        foreach (float yan in new[] { 1f, -1f })
        {
            int bas = kose;
            foreach (var p in new[] { new Vector3(yan * 0.022f, 0.09f, 0f), new Vector3(yan * 0.022f, 0.09f, 0.008f), new Vector3(yan * 0.024f, Ayak, 0.018f), new Vector3(yan * 0.024f, Ayak, 0.002f) })
            {
                st.SetNormal(new Vector3(yan, 0.3f, 0).Normalized());
                st.SetUV(new Vector2(0.01f + 0.48f * 0.375f, 1 - 0.885f));
                st.SetUV2(new Vector2(0, 2));
                st.AddVertex(p);
                kose++;
            }
            foreach (int x in new[] { 0, 1, 2, 0, 2, 3 }) st.AddIndex(bas + x);
        }
        st.SetMaterial(malzeme);
        return st.Commit();
    }
}
