// Jungle etkinliğinin (harita 9) aşama görünümleri. Haritanın iki koridoru var (insanlar güneyden, elfler kuzeyden;
// ikincisi arenanın ortasına göre 180° döndürülmüş aynısı) ve her koridor dört aşamadan geçip arenaya çıkar:
//   Sarmaşık Yolu: yapraklı orman tabanı, sık ağaç ve eğrelti, dağ yüzünden sarkan ve yolun üstünde gerili sarmaşıklar.
//   Çamur Bataklığı: çamur, su birikintileri, söğüt ve kuru ağaçlar, devrik kütükler, mantarlar.
//   Yıkık Tapınak: yosunlu taş döşeme, yolun iki yanında kırık sütunlar, devrik bloklar; katedral ve kule yıkıntısı.
//   Kabile Kampı: çiğnenmiş toprak, deri çadırlar, totemler, kamp ateşleri, sivri kazıklar.
//   Arena: ortada yosunlu taş dövüş zemini, çevresinde totem ve ateşler.
// Gökyüzü, sis, ışık ve havadaki parçacık da aşamaya göre değişir: Stil/bolge_paletleri.json "9_1".."9_4" (arena: "9").
//
// Aşama sınırları server/data/etkinlikler.yaml → jungle.asamalar ile aynı olmalı (sunucu istemciye yollamaz).
// Yıkık katedral ve kule buradan değil sunucudan gelir (haritalar.yaml → jungle → isaretler): içlerinden yürünmez.
// Buradaki her şey yalnız görüntüdür, çarpışma yok; yolun ortası (±5 m) boş bırakılır.
//
// Telefon için: her çeşit, koridorun her aşamasında tek MultiMesh; alevler gölgelendiriciyle (parçacık yok). Koridorun
// dışındaki (dağların arkasında kalan, kimsenin görmediği) alana artık süs serpilmez.

using System.Collections.Generic;
using Godot;

public static class JungleDekor
{
    public const int MapId = 9;
    const float Orta = 512f;          // koridorun ekseni (x) ve arenanın ortası (z), haritanın kendi koordinatı
    const float Yari = 60f;           // süs konan yarı genişlik (yürünen koridor ±36 m, gerisi dağın eteği)
    const float ArenaBas = 452f;

    /// Birinci koridorun aşamaları: palet eki, z aralığı (etkinlikler.yaml → jungle.asamalar). İlki kampı da kapsar.
    static readonly (string ek, float z0, float z1)[] Asamalar =
    {
        ("_1", 0f, 230f), ("_2", 230f, 310f), ("_3", 310f, 390f), ("_4", 390f, ArenaBas),
    };

    static Color C(string hex) => new(hex);

    // ---------------------------------------------------------------- temalar

    // Yol dokusu, kaya ve doygunluk hepsinde aynı: aşamaların zeminleri kapıların altındaki toprak şeritte (zemin
    // gölgelendiricisinin yolu, esik_z) dikişsiz birleşir. Zemin tonu (Tint) değişse de yolun rengi YolTonu ile eşitlenir.
    static readonly Color YolTonu = new(0.62f, 0.60f, 0.54f);

    static Nature.Theme Tema(string key, string a, string b, float bOran, Color ton, Nature.Decor[] suslar, int adet) => new()
    {
        Key = key, TexA = a, TexB = b, TexPath = "forest_ground_04.jpg", TexRock = "aerial_rocks_02.jpg",
        RockTint = new Color(0.62f, 0.66f, 0.58f), RockHeight = 24f, TileA = 5f, TileB = 6f, BAmount = bOran, Tint = ton,
        PathWidth = 5f, YolTonu = YolTonu, PuruzAlt = 0.88f, SuPuruz = 0.82f, Count = adet, Groves = 7, GroveRadius = 14f, GroveShare = 0.5f, CimenSerpme = 0f, Hucre = 40f, KucukOran = 0.45f,
        Decors = suslar,
        EdgeDecors = new[] { new Nature.Decor(1f, 0.4f, 0.8f, "Kit_TasYosun") { Small = true, Edge = true, Rock = true } },
    };

    /// Yıkık katedral modeli neredeyse kara (yanık gotik); tapınakta açık taş rengi.
    public static readonly Color KatedralTonu = new(2.3f, 2.3f, 2.1f);

    static Nature.Theme[] _temalar;
    static Nature.Theme _arena;

    static void TemalariKur()
    {
        if (_temalar != null) return;
        var sarmasik = Tema("jungle_sarmasik", "grass001.jpg", "brown_mud_leaves_01.jpg", 0.50f, new Color(0.50f, 0.54f, 0.42f), new[]
        {
            new Nature.Decor(1.6f, 11f, 15f, "Kit_BatakAgac") { Tree = true },
            new Nature.Decor(0.5f, 12f, 16f, "Kit_KadimAgac") { Tree = true },
            new Nature.Decor(5.5f, 1.7f, 3.0f, "Kit_Egrelti_a", "Kit_Egrelti_b") { Small = true, Yerine = true },
            new Nature.Decor(0.8f, 0.8f, 1.2f, "Kit_CicekBeyaz") { Small = true },
            new Nature.Decor(0.9f, 1.4f, 3.0f, "Kit_TasYosun") { Rock = true },
            new Nature.Decor(0.6f, 1.6f, 3.0f, "Kit_Kutuk"),
        }, 210);
        var batak = Tema("jungle_batak", "brown_mud_02.jpg", "mud_forest.jpg", 0.35f, new Color(0.62f, 0.58f, 0.48f), new[]
        {
            new Nature.Decor(1.6f, 8f, 11f, "Kit_Sogut") { Tree = true },
            new Nature.Decor(1.8f, 8f, 12f, "Kit_BatakKuru") { Tree = true },
            new Nature.Decor(1.6f, 1.8f, 3.4f, "Kit_Kutuk", "Kit_KutukBos"),
            new Nature.Decor(1.6f, 0.8f, 1.5f, "Kit_MantarMor", "Kit_MantarTuruncu") { Small = true },
            new Nature.Decor(1.0f, 1.3f, 2.0f, "Kit_Egrelti_a", "Kit_Egrelti_b") { Small = true, Yerine = true },
        }, 75);
        batak.Water = 0.52f;
        batak.WaterColor = new Color(0.10f, 0.12f, 0.07f);
        batak.DecorTint = new Color(0.86f, 0.82f, 0.68f);
        var tapinak = Tema("jungle_tapinak", "large_grey_tiles.jpg", "mossy_rock.jpg", 0.42f, new Color(0.60f, 0.62f, 0.55f), new[]
        {
            new Nature.Decor(0.35f, 11f, 14f, "Kit_BatakAgac") { Tree = true },
            new Nature.Decor(1.6f, 1.0f, 2.4f, "Kit_TasYosun") { Rock = true },
            new Nature.Decor(1.5f, 1.2f, 2.0f, "Kit_Egrelti_a", "Kit_Egrelti_b") { Small = true, Yerine = true },
        }, 55);
        tapinak.TileA = 6f;
        var kabile = Tema("jungle_kabile", "forrest_ground_03.jpg", "red_sand.jpg", 0.38f, new Color(0.62f, 0.60f, 0.50f), new[]
        {
            new Nature.Decor(0.6f, 7f, 10f, "Kit_KuruAgac") { Tree = true },
            new Nature.Decor(1.2f, 1.0f, 2.8f, "Kit_Kumtasi") { Rock = true },
            new Nature.Decor(0.9f, 1.2f, 2.0f, "Kit_Kutuk"),
        }, 32);
        _arena = Tema("jungle_arena", "forrest_ground_01.jpg", "grass001.jpg", 0.40f, new Color(0.66f, 0.62f, 0.50f), new[]
        {
            new Nature.Decor(1.0f, 1.2f, 3.0f, "Kit_Kaya") { Rock = true },
        }, 20);
        _arena.TexPlaza = "large_grey_tiles.jpg";
        _temalar = new[] { sarmasik, batak, tapinak, kabile };
    }

    // ---------------------------------------------------------------- palet

    /// Oyuncunun durduğu aşamanın palet anahtarı ("9_2" gibi; arenada "9"). z: haritanın kendi koordinatı.
    public static string PaletAnahtari(float z)
    {
        if (z > Orta) z = 2 * Orta - z;
        foreach (var a in Asamalar) if (z < a.z1) return MapId + a.ek;
        return MapId.ToString();
    }

    /// Aşamanın zemin teması (arenada _arena). z: haritanın kendi koordinatı. Build'den sonra çağrılır.
    public static Nature.Theme TemaBul(float z)
    {
        if (z > Orta) z = 2 * Orta - z;
        for (int i = 0; i < Asamalar.Length; i++) if (z < Asamalar[i].z1) return _temalar[i];
        return _arena;
    }

    // ---------------------------------------------------------------- kurulum

    /// Zemin, ağaç/bitki ve aşama yapıları. blocked: WorldBuilder.Blocked (yol, kamp, arena, işaret yapıları).
    public static void Build(Node3D parent, TerrainMap terrain, Rect2 area, ulong seed,
        System.Func<Vector2, Nature.Decor, bool> blocked, List<Vector3> agaclar)
    {
        TemalariKur();
        float ox = terrain.OffX, ex = ox + Orta;

        // Zemin: haritanın boyunca aşama aşama malzeme. Kesikler görüntü ızgarasının (4 m) katına yuvarlanır; toprak
        // şerit kapının tam altında kalır ve kesiği örter.
        var bant = new List<(float z0, float z1, Nature.Theme th)>();
        for (int i = 0; i < Asamalar.Length; i++) bant.Add((Asamalar[i].z0, Asamalar[i].z1, _temalar[i]));
        bant.Add((ArenaBas, 2 * Orta - ArenaBas, _arena));
        for (int i = Asamalar.Length - 1; i >= 0; i--) bant.Add((2 * Orta - Asamalar[i].z1, 2 * Orta - Asamalar[i].z0, _temalar[i]));
        foreach (var (z0, z1, th) in bant)
        {
            bool arena = th == _arena;
            var mat = (ShaderMaterial)Nature.GroundMaterial(th, area, arena ? new Vector2(ex, Orta) : null, arena ? 24f : 0f, false);
            mat.SetShaderParameter("path_center", new Vector2(ex, Orta));
            mat.SetShaderParameter("path_ew", 0f);
            mat.SetShaderParameter("esik_z", new Vector2(z0 <= 0f ? -100000f : z0, z1 >= 2 * Orta ? 100000f : z1));
            terrain.BuildMeshes(parent, mat, z0 <= 0f ? float.MinValue : z0, z1 >= 2 * Orta ? float.MaxValue : z1);
            if (arena) continue;
            float s0 = Mathf.Max(z0, 40f), s1 = Mathf.Min(z1, 2 * Orta - 40f);
            var alan = new Rect2(ex - Yari, s0 - 4f, 2 * Yari, s1 - s0 + 8f);
            Nature.Scatter(parent, th, alan, 1f, seed * 131 + (ulong)z0, null, blocked, null, terrain, agaclar,
                new Nature.PathInfo { Center = new Vector2(ex, Orta), Width = th.PathWidth, ZRange = new Vector2(s0 + 5f, s1 - 5f) });
        }

        for (int k = 0; k < 2; k++)
        {
            var o = new Kurucu(parent, terrain, k == 1, seed * 7919 + (ulong)k * 104729 + 9, blocked);
            Sarmasik(o);
            Bataklik(o);
            Tapinak(o);
            Kabile(o);
            Arena(o);
            o.Bitir();
        }
    }

    /// Bir koridorun yapılarını toplar: konumlar (dx, z) birinci koridora göre; ikinci koridorda 180° döner.
    sealed class Kurucu
    {
        public readonly RandomNumberGenerator R;
        readonly Node3D _kok;
        readonly TerrainMap _t;
        readonly bool _ters;
        readonly System.Func<Vector2, Nature.Decor, bool> _blocked;
        readonly Dictionary<(string asama, Mesh mesh, bool golge), (List<Transform3D> x, List<Color> c)> _g = new();

        public Kurucu(Node3D parent, TerrainMap t, bool ters, ulong seed, System.Func<Vector2, Nature.Decor, bool> blocked)
        {
            _t = t; _ters = ters; _blocked = blocked;
            R = new RandomNumberGenerator { Seed = seed };
            _kok = new Node3D { Name = ters ? "JungleKuzey" : "JungleGuney" };
            parent.AddChild(_kok);
        }

        /// (dx, z) → haritanın kendi koordinatı.
        public Vector2 Yer(float dx, float z) => _ters ? new Vector2(Orta - dx, 2 * Orta - z) : new Vector2(Orta + dx, z);
        public float Zemin(float dx, float z) { var p = Yer(dx, z); return _t.SurfaceLocal(p.X, p.Y); }
        public Vector3 Dunya(float dx, float z, float y) { var p = Yer(dx, z); return new Vector3(_t.OffX + p.X, y, p.Y); }
        public bool Dolu(float dx, float z)
        {
            var p = Yer(dx, z);
            return _blocked(new Vector2(_t.OffX + p.X, p.Y), Kaya);
        }
        static readonly Nature.Decor Kaya = new(1f, 1f, 1f) { Rock = true };

        /// Bir örnek koyar. yaw derece (birinci koridora göre); yatik: X ekseninde eğim; y: zeminden yükseklik;
        /// taban: yamaçta havada kalmasın diye bakılan yarıçap (m).
        public void Koy(string asama, Mesh mesh, float dx, float z, float yaw, float s = 1f, float y = 0f, float yatik = 0f,
            bool golge = true, Color? ton = null, float taban = 0.6f)
        {
            if (mesh == null) return;
            float h = Zemin(dx, z);
            for (int k = 0; k < 4 && taban > 0f; k++)
                h = Mathf.Min(h, Zemin(dx + taban * (k == 0 ? 1 : k == 1 ? -1 : 0), z + taban * (k == 2 ? 1 : k == 3 ? -1 : 0)));
            var b = new Basis(Vector3.Up, Mathf.DegToRad(yaw + (_ters ? 180f : 0f)));
            if (yatik != 0f) b *= new Basis(Vector3.Right, Mathf.DegToRad(yatik));
            if (!_g.TryGetValue((asama, mesh, golge), out var l)) _g[(asama, mesh, golge)] = l = (new(), new());
            l.x.Add(new Transform3D(b.Scaled(Vector3.One * s), Dunya(dx, z, h + y)));
            float v = R.RandfRange(0.86f, 1.1f);
            var c = ton ?? Colors.White;
            l.c.Add(new Color(c.R * v, c.G * v, c.B * v));
        }

        public void Tek(string ad, Mesh mesh, Vector3 orta)
        {
            var mi = new MeshInstance3D { Name = ad, Mesh = mesh, Position = orta };
            GraphicsQuality.KumeKaydet(mi, 200f, true);
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _kok.AddChild(mi);
        }

        public void Bitir()
        {
            int n = 0;
            foreach (var ((asama, mesh, golge), (x, c)) in _g)
            {
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = x.Count };
                for (int i = 0; i < x.Count; i++) { mm.SetInstanceTransform(i, x[i]); mm.SetInstanceColor(i, c[i]); }
                var mmi = new MultiMeshInstance3D { Name = $"{asama}_{n}", Multimesh = mm, VisibilityRangeEndMargin = 10f };
                GraphicsQuality.KumeKaydet(mmi, 220f, golge);
                _kok.AddChild(mmi);
                n++;
            }
            GD.Print($"[Jungle] {_kok.Name}: {n} çizim grubu");
        }
    }

    /// Bu sahnenin kendi Tripo modelleri (yükleme ekranında arka planda okunur; HaritaYukleyici.cs).
    public static readonly string[] Modeller = { "Kit_Cadir", "Kit_SivriKazik", "Kit_Tapinak_Sutun", "Kit_Tapinak_Kirik", "Kit_Tapinak_Dip", "Kit_Tapinak_Govde", "Kit_SarmasikKapi" };

    static Mesh Kit(string ad, int asama) => Nature.Model(ad, asama < 4 ? _temalar[asama] : _arena, null);

    // ---------------------------------------------------------------- 1. Sarmaşık Yolu

    static void Sarmasik(Kurucu o)
    {
        var kemer = Kit("Kit_AgacKemer", 0);
        o.Koy("sarmasik", kemer, 0, 160, 0, 24f, -0.4f, taban: 6f);
        o.Koy("sarmasik", kemer, 0, 212, -6, 23f, -0.4f, taban: 6f);

        var orta = o.Dunya(0, 190, 0);
        var ag = new SarmasikOrgu(o.R, orta);
        // Yolun üstünde, dağdan dağa gerili sarmaşıklar; aralarından kısa kollar sarkar.
        foreach (float z in new[] { 153f, 172f, 183f, 203f, 222f })
        {
            float a = o.R.RandfRange(-6, 6), sark = o.R.RandfRange(4f, 6f);
            float ya = o.Zemin(-46, z - a) + 1f, yb = o.Zemin(46, z + a) + 1f;
            var ip = new List<Vector3>();
            for (int i = 0; i <= 22; i++)
            {
                float t = i / 22f, u = t * 2 - 1;
                float y = Mathf.Lerp(ya, yb, t) - sark * (1 - u * u);
                float dx = Mathf.Lerp(-46, 46, t), zz = z + a * u;
                ip.Add(o.Dunya(dx, zz, Mathf.Max(y, o.Zemin(dx, zz) + 12f)));
            }
            ag.Kol(ip, 0.18f, 16);
            for (int i = 1; i < 22; i++)
            {
                var kol = new List<Vector3>();
                float boy = o.R.RandfRange(1.2f, 3.4f), sal = o.R.RandfRange(0, 6.28f);
                for (int j = 0; j <= 4; j++)
                    kol.Add(ip[i] + new Vector3(Mathf.Sin(sal + j) * 0.12f, -boy * j / 4f, Mathf.Cos(sal + j * 1.3f) * 0.12f));
                ag.Kol(kol, 0.05f, 7);
            }
        }
        // Dağ yüzünden aşağı inen sarmaşıklar.
        foreach (int yan in new[] { -1, 1 })
            for (float z = 142f; z < 228f; z += o.R.RandfRange(2.6f, 5.0f))
            {
                var p = new List<Vector3>();
                float d1 = o.R.RandfRange(48f, 56f), d0 = o.R.RandfRange(32f, 37f), faz = o.R.RandfRange(0, 6.28f);
                for (int i = 0; i <= 14; i++)
                {
                    float d = Mathf.Lerp(d1, d0, i / 14f), zz = z + Mathf.Sin(i * 0.6f + faz) * 0.8f;
                    p.Add(o.Dunya(yan * d, zz, o.Zemin(yan * d, zz) + 0.25f));
                }
                ag.Kol(p, 0.12f, 9);
            }
        o.Tek("Sarmasiklar", ag.Bitir(), orta);
    }

    /// Sarmaşık örgüsü: dört kenarlı ince gövde ve çift yapraklar (gerçek 3B üçgen, kart değil), hepsi tek Mesh.
    sealed class SarmasikOrgu
    {
        readonly SurfaceTool _govde = new(), _yaprak = new();
        readonly RandomNumberGenerator _r;
        readonly Vector3 _orta;
        int _gv;

        public SarmasikOrgu(RandomNumberGenerator r, Vector3 orta)
        {
            _r = r; _orta = orta;
            _govde.Begin(Mesh.PrimitiveType.Triangles);
            _yaprak.Begin(Mesh.PrimitiveType.Triangles);
        }

        public void Kol(List<Vector3> p, float kalin, int yaprakSik)
        {
            int ilk = _gv;
            for (int i = 0; i < p.Count; i++)
            {
                var yon = (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).Normalized();
                var yan = yon.Cross(Mathf.Abs(yon.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
                var ust = yan.Cross(yon);
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.Pi / 2;
                    var n = yan * Mathf.Cos(a) + ust * Mathf.Sin(a);
                    _govde.SetNormal(n);
                    _govde.SetUV(new Vector2(k * 0.25f, i * 0.5f));
                    _govde.AddVertex(p[i] + n * kalin - _orta);
                    _gv++;
                }
                if (i == 0) continue;
                for (int k = 0; k < 4; k++)
                {
                    int a = ilk + (i - 1) * 4 + k, b = ilk + (i - 1) * 4 + (k + 1) % 4;
                    _govde.AddIndex(a); _govde.AddIndex(b); _govde.AddIndex(a + 4);
                    _govde.AddIndex(b); _govde.AddIndex(b + 4); _govde.AddIndex(a + 4);
                }
                for (int k = 0; k < yaprakSik; k++) Yaprak(p[i - 1].Lerp(p[i], _r.Randf()), yan, ust);
            }
        }

        void Yaprak(Vector3 p, Vector3 yan, Vector3 ust)
        {
            float a = _r.RandfRange(0, Mathf.Tau), boy = _r.RandfRange(0.4f, 0.8f);
            var d = (yan * Mathf.Cos(a) + ust * Mathf.Sin(a) + Vector3.Down * 0.6f).Normalized();
            var e = d.Cross(new Vector3(_r.RandfRange(-1, 1), 0.6f, _r.RandfRange(-1, 1))).Normalized() * boy * 0.36f;
            var n = (d.Cross(e).Normalized() + Vector3.Up * 0.5f).Normalized();
            Vector3 A = p, B = p + d * boy * 0.45f + e, B2 = p + d * boy * 0.45f - e, U = p + d * boy;
            void V(Vector3 v, float ux, float uy) { _yaprak.SetNormal(n); _yaprak.SetUV(new Vector2(ux, uy)); _yaprak.AddVertex(v - _orta); }
            float o = _r.Randf();
            V(A, o, 0); V(B, o + 0.2f, 0.2f); V(U, o, 0.4f);
            V(A, o, 0); V(U, o, 0.4f); V(B2, o - 0.2f, 0.2f);
        }

        public Mesh Bitir()
        {
            _govde.SetMaterial(Malzeme("brown_mud_leaves_01.jpg", new Color(0.62f, 0.62f, 0.40f), true));
            _yaprak.SetMaterial(Malzeme("leafy_grass.jpg", new Color(0.62f, 0.86f, 0.42f), true));
            return _yaprak.Commit(_govde.Commit());
        }
    }

    // ---------------------------------------------------------------- 2. Çamur Bataklığı

    static void Bataklik(Kurucu o)
    {
        // Çamura saplanmış, eğik kuru gövdeler ve yola yakın devrik kütükler (gerisi Scatter'dan).
        var kuru = Kit("Kit_KuruAgac", 1);
        var kutuk = Kit("Kit_KutukBos", 1);
        for (int i = 0; i < 9; i++)
        {
            float dx = (i % 2 == 0 ? 1 : -1) * o.R.RandfRange(9, 30), z = 236 + i * 8.2f;
            o.Koy("batak", kuru, dx, z, o.R.RandfRange(0, 360), o.R.RandfRange(5, 8), -0.5f, o.R.RandfRange(18, 38), ton: new Color(0.7f, 0.66f, 0.55f));
        }
        for (int i = 0; i < 8; i++)
        {
            float dx = (i % 2 == 0 ? -1 : 1) * o.R.RandfRange(6.5f, 14), z = 240 + i * 8.6f;
            o.Koy("batak", kutuk, dx, z, o.R.RandfRange(0, 360), o.R.RandfRange(2.4f, 4f), -0.25f, ton: new Color(0.75f, 0.7f, 0.55f));
        }
    }

    // ---------------------------------------------------------------- 3. Yıkık Tapınak

    static void Tapinak(Kurucu o)
    {
        var tas = Malzeme("castle_wall_varriation.jpg", new Color(0.92f, 0.98f, 0.84f));
        // Kırık, dip ve devrik parça aynı Tripo sütunundan kesildi (tools/tripo/kit_kes.py); ölçüler metre.
        var tam = Kit("Kit_Tapinak_Sutun", 2) ?? Sutun(tas, 7.2f, true);
        var kirik = Kit("Kit_Tapinak_Kirik", 2) ?? Sutun(tas, 4.2f, false);
        var dip = Kit("Kit_Tapinak_Dip", 2) ?? Sutun(tas, 1.7f, false);
        var govde = Kit("Kit_Tapinak_Govde", 2) ?? Govde(tas, 3.4f);
        var blok = Kutu(tas, new Vector3(1.6f, 0.8f, 1.0f));
        var kiris = Kutu(tas, new Vector3(10.9f, 0.9f, 1.5f));

        // Yolun iki yanında sütun dizisi: kimi ayakta, kimi kırık, kimi devrik.
        int s = 0;
        for (float z = 319f; z < 386f; z += 8.4f, s++)
            foreach (int yan in new[] { -1, 1 })
            {
                float zar = o.R.Randf(), dx = yan * 8.2f;
                if (o.Dolu(dx, z)) continue;
                if (zar < 0.45f) o.Koy("tapinak", tam, dx, z, 0, yatik: o.R.RandfRange(-3, 3));
                else if (zar < 0.75f) o.Koy("tapinak", kirik, dx, z, o.R.RandfRange(0, 360), yatik: o.R.RandfRange(-5, 5));
                else
                {
                    o.Koy("tapinak", dip, dx, z, o.R.RandfRange(0, 360));
                    o.Koy("tapinak", govde, dx + yan * 3.2f, z + 1.5f, 90 + o.R.RandfRange(-30, 30), y: 0.55f, yatik: 90);
                }
            }
        // Girişte ve çıkışta üstünde kiriş duran iki sütunlu kapı (yolun üstünden geçer, altından yürünür).
        foreach (float z in new[] { 315.5f, 386.5f })
        {
            float y = Mathf.Max(o.Zemin(-4f, z), o.Zemin(4f, z));
            foreach (int yan in new[] { -1, 1 }) o.Koy("tapinak", tam, yan * 4.4f, z, 0, taban: 0f, y: y - o.Zemin(yan * 4.4f, z));
            o.Koy("tapinak", kiris, 0, z, 0, taban: 0f, y: y + 8.0f - o.Zemin(0, z));
        }
        // Dış sıra ve saçılmış bloklar.
        for (int i = 0; i < 12; i++)
        {
            float dx = (i % 2 == 0 ? 1 : -1) * o.R.RandfRange(17, 32), z = 318 + i * 5.8f;
            if (!o.Dolu(dx, z)) o.Koy("tapinak", i % 3 == 0 ? kirik : dip, dx, z, o.R.RandfRange(0, 360), yatik: o.R.RandfRange(-8, 8));
        }
        for (int i = 0; i < 46; i++)
        {
            float dx = (o.R.Randf() < 0.5f ? 1 : -1) * o.R.RandfRange(6.5f, 33), z = o.R.RandfRange(315, 387);
            if (!o.Dolu(dx, z)) o.Koy("tapinak", blok, dx, z, o.R.RandfRange(0, 360), o.R.RandfRange(0.6f, 1.3f), 0.2f, o.R.RandfRange(-18, 18), golge: false);
        }
    }

    static Mesh Sutun(Material m, float boy, bool baslik)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.AppendFrom(new BoxMesh { Size = new Vector3(2.1f, 0.9f, 2.1f) }, 0, new Transform3D(Basis.Identity, new Vector3(0, 0.15f, 0)));
        st.AppendFrom(new CylinderMesh { TopRadius = 0.66f, BottomRadius = 0.78f, Height = boy, RadialSegments = 10, Rings = 1 }, 0,
            new Transform3D(Basis.Identity, new Vector3(0, 0.6f + boy / 2, 0)));
        if (baslik)
            st.AppendFrom(new BoxMesh { Size = new Vector3(2.0f, 0.6f, 2.0f) }, 0, new Transform3D(Basis.Identity, new Vector3(0, 0.7f + boy, 0)));
        else   // kırık uç: eğik oturan küçük parça
            st.AppendFrom(new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.64f, Height = 0.9f, RadialSegments = 6, Rings = 1 }, 0,
                new Transform3D(new Basis(Vector3.Right, 0.35f), new Vector3(0.1f, 0.75f + boy, 0.12f)));
        st.SetMaterial(m);
        return st.Commit();
    }

    static Mesh Govde(Material m, float boy)
    {
        var c = new CylinderMesh { TopRadius = 0.62f, BottomRadius = 0.72f, Height = boy, RadialSegments = 10, Rings = 1 };
        c.Material = m;
        return c;
    }

    /// Taş blok: doku her yüzde metre ölçüsünde (2,6 m'de bir), uzun kirişte uzayıp ahşaba benzemesin.
    static Mesh Kutu(Material m, Vector3 boy)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var n in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            var u = Mathf.Abs(n.Y) > 0.5f ? Vector3.Right : Vector3.Up.Cross(n);
            var v = n.Cross(u);
            foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (-1, -1), (1, 1), (1, -1) })
            {
                var p = (n + u * x + v * y) * boy * 0.5f;
                st.SetNormal(n);
                st.SetUV(new Vector2(p.Dot(u), -p.Dot(v)) / 2.6f);
                st.AddVertex(p);
            }
        }
        st.Index();
        st.SetMaterial(m);
        return st.Commit();
    }

    // ---------------------------------------------------------------- 4. Kabile Kampı

    static void Kabile(Kurucu o)
    {
        var totem = Kit("Kit_Sunak", 3);
        foreach (var (z, s) in new[] { (396f, 7f), (446f, 8f) })
            foreach (int yan in new[] { -1, 1 }) o.Koy("kabile", totem, yan * 7.5f, z, 180, s, -0.2f);
        // Çadırlar kapıları kamp ateşine dönük, iki yanda.
        var cadir = Cadir();
        foreach (var (dx, z, s) in new[] { (17f, 402f, 1.15f), (25f, 414f, 1f), (24f, 431f, 1.25f), (-18f, 405f, 1f), (-26f, 418f, 1.25f), (-22f, 435f, 1.1f) })
        {
            float hx = Mathf.Sign(dx) * 12f - dx, hz = 420f - z;
            o.Koy("kabile", cadir, dx, z, Mathf.RadToDeg(Mathf.Atan2(hx, hz)) + o.R.RandfRange(-8, 8), s, taban: 1.6f);
        }
        AtesYeri(o, 12, 420, 3);
        AtesYeri(o, -12, 421, 3);
        // Fıçı öbekleri, fenerler, çit parçaları.
        var fici = Kit("Kit_Fici", 3);
        foreach (var (dx, z) in new[] { (20f, 408f), (-22f, 411f), (21f, 438f), (-17f, 441f) })
            for (int i = 0; i < 3; i++) o.Koy("kabile", fici, dx + o.R.RandfRange(-1.2f, 1.2f), z + o.R.RandfRange(-1.2f, 1.2f), o.R.RandfRange(0, 360), 1.15f, golge: false);
        var cit = Kit("Kit_TahtaCit", 3);
        foreach (int yan in new[] { -1, 1 })
            for (int i = 0; i < 4; i++) o.Koy("kabile", cit, yan * (12f + i * 3.1f), 393.5f, o.R.RandfRange(-5, 5), 3.2f);
        Kaziklar(o, "kabile", 396, 448, 31f);
    }

    /// Dağ eteği boyunca içe eğik sivri kazıklar.
    static void Kaziklar(Kurucu o, string asama, float z0, float z1, float dx)
    {
        var kazik = Kazik();
        foreach (int yan in new[] { -1, 1 })
            for (float z = z0; z < z1; z += o.R.RandfRange(1.3f, 2.2f))
                if (o.R.Randf() > 0.2f)
                    o.Koy(asama, kazik, yan * (dx + o.R.RandfRange(-0.6f, 0.6f)), z, -yan * 90 + o.R.RandfRange(-14, 14), o.R.RandfRange(0.85f, 1.25f), -0.3f, o.R.RandfRange(12, 28));
    }

    static Mesh _kazik, _cadir, _alev;

    static Mesh Kazik()
    {
        if (_kazik != null) return _kazik;
        if ((_kazik = Kit("Kit_SivriKazik", 3)) != null) return _kazik;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.AppendFrom(new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.2f, Height = 2.6f, RadialSegments = 6, Rings = 1 }, 0, new Transform3D(Basis.Identity, new Vector3(0, 1.3f, 0)));
        st.AppendFrom(new CylinderMesh { TopRadius = 0f, BottomRadius = 0.15f, Height = 0.7f, RadialSegments = 6, Rings = 1 }, 0, new Transform3D(Basis.Identity, new Vector3(0, 2.95f, 0)));
        st.SetMaterial(Ahsap());
        return _kazik = st.Commit();
    }

    static Material Ahsap() => Malzeme("forrest_ground_03.jpg", new Color(0.85f, 0.62f, 0.42f));

    /// Deri çadır: sekiz kenarlı koni, üstünden çıkan sırıklar, +Z yönünde karanlık giriş.
    static Mesh Cadir()
    {
        if (_cadir != null) return _cadir;
        if ((_cadir = Kit("Kit_Cadir", 3)) != null) return _cadir;
        const float r = 2.5f, h = 4.4f;
        var deri = new SurfaceTool();
        deri.Begin(Mesh.PrimitiveType.Triangles);
        deri.AppendFrom(new CylinderMesh { TopRadius = 0.22f, BottomRadius = r, Height = h, RadialSegments = 8, Rings = 1, CapBottom = false, CapTop = false }, 0,
            new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 8), new Vector3(0, h / 2, 0)));
        deri.SetMaterial(Malzeme("red_sand.jpg", new Color(0.88f, 1.12f, 1.05f), true));
        var m = deri.Commit();
        var ahsap = new SurfaceTool();
        ahsap.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6 + 0.3f, e = Mathf.Atan2(r, h);
            var b = new Basis(Vector3.Up, a) * new Basis(Vector3.Right, e);
            ahsap.AppendFrom(new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.08f, Height = 1.7f, RadialSegments = 5, Rings = 1 }, 0,
                new Transform3D(b, new Vector3(0, h, 0) + b.Y * 0.5f));
        }
        ahsap.SetMaterial(Ahsap());
        ahsap.Commit(m);
        // Giriş: koninin ön yüzünün 4 cm önünde koyu üçgen.
        var g = new SurfaceTool();
        g.Begin(Mesh.PrimitiveType.Triangles);
        float On(float y) => (r + (0.22f - r) * y / h) * Mathf.Cos(Mathf.Pi / 8) + 0.05f;
        foreach (var v in new[] { new Vector3(-0.8f, 0, On(0)), new Vector3(0, 2.4f, On(2.4f)), new Vector3(0.8f, 0, On(0)) })
        {
            g.SetNormal(new Vector3(0, 0.45f, 0.9f)); g.SetUV(new Vector2(v.X, v.Y) * 0.3f); g.AddVertex(v);
        }
        g.SetMaterial(Malzeme("brown_mud_02.jpg", new Color(0.12f, 0.09f, 0.07f), true));
        return _cadir = g.Commit(m);
    }

    /// Kamp ateşi alevi: kameraya dönen tek kart (Kumeler.cs de kullanır).
    public static Mesh Alev() => _alev ??= new QuadMesh
    {
        Size = Vector2.One, CenterOffset = new Vector3(0, 0.5f, 0),
        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/kamp_alevi.gdshader") },
    };

    /// Taş halkalı kamp ateşi: üstünde çatılmış odunlar, çevresinde oturak kütükler, gölgelendiriciyle alev.
    static void AtesYeri(Kurucu o, float dx, float z, int oturak)
    {
        var tas = Kit("Kit_Kaya", 3);
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.Tau / 9;
            o.Koy("ates", tas, dx + Mathf.Cos(a) * 1.25f, z + Mathf.Sin(a) * 1.25f, i * 77f, 0.6f, golge: false, taban: 0f);
        }
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f, r = Mathf.DegToRad(a);
            o.Koy("ates", Kazik(), dx - Mathf.Sin(r) * 0.75f, z - Mathf.Cos(r) * 0.75f, a, 0.5f, yatik: 32, golge: false, ton: new Color(0.3f, 0.24f, 0.2f), taban: 0f);
        }
        var kutuk = Kit("Kit_Kutuk", 3);
        for (int i = 0; i < oturak; i++)
        {
            float a = i * Mathf.Tau / oturak + 0.5f;
            o.Koy("ates", kutuk, dx + Mathf.Cos(a) * 3.2f, z + Mathf.Sin(a) * 3.2f, 90 - Mathf.RadToDeg(a), 1.8f, golge: false);
        }
        o.Koy("alev", Alev(), dx, z, 0, 2.6f, 0.05f, golge: true, ton: Colors.White, taban: 0f);
    }

    // ---------------------------------------------------------------- arena

    /// Arenanın bir yarısı (öbür yarısını ikinci koridorun kurucusu döndürerek koyar). Dövüş alanı boş kalır.
    static void Arena(Kurucu o)
    {
        var totem = Kit("Kit_Sunak", 4);
        foreach (float aci in new[] { 28f, 62f, 118f, 152f })
        {
            float a = Mathf.DegToRad(aci + 90f);
            float dx = Mathf.Cos(a) * 47f, z = Orta + Mathf.Sin(a) * 47f;
            o.Koy("arena", totem, dx, z, Mathf.RadToDeg(Mathf.Atan2(-dx, Orta - z)), 8.5f, -0.3f);
        }
        foreach (float aci in new[] { 45f, 90f, 135f })
        {
            float a = Mathf.DegToRad(aci + 90f);
            AtesYeri(o, Mathf.Cos(a) * 44f, Orta + Mathf.Sin(a) * 44f, 0);
        }
        var kazik = Kazik();
        for (float aci = 24f; aci < 156f; aci += o.R.RandfRange(1.6f, 2.8f))
        {
            float a = Mathf.DegToRad(aci + 90f), r = 51f + o.R.RandfRange(-0.6f, 0.6f);
            float dx = Mathf.Cos(a) * r, z = Orta + Mathf.Sin(a) * r;
            o.Koy("arena", kazik, dx, z, Mathf.RadToDeg(Mathf.Atan2(-dx, Orta - z)), o.R.RandfRange(0.9f, 1.4f), -0.3f, o.R.RandfRange(8, 24));
        }
    }

    // ---------------------------------------------------------------- ortak

    static readonly Dictionary<(string, Color, bool), Material> _mat = new();

    /// Harita boşaltılınca (HaritaYukleyici.cs).
    public static void Bosalt()
    {
        _mat.Clear();
        _kazik = _cadir = _alev = null;
    }

    /// Zemin dokularından (Doga/Zemin) dokulu toon malzeme: haritaya dokusuz süs konmaz (Yavuz, 17.12.2026).
    static Material Malzeme(string doku, Color ton, bool ikiYuz = false)
    {
        if (_mat.TryGetValue((doku, ton, ikiYuz), out var m)) return m;
        m = Stil.Cevir(new StandardMaterial3D
        {
            AlbedoTexture = Nature.Tex(doku), AlbedoColor = ton, VertexColorUseAsAlbedo = !ikiYuz || doku == "red_sand.jpg",
            CullMode = ikiYuz ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
            Roughness = 0.9f, MetallicSpecular = 0.2f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        }, Stil.Tur.Doga);
        return _mat[(doku, ton, ikiYuz)] = m;
    }
}
