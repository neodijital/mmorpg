// Süreli zindanın sahnesi (Unutulmuş Mahzen, harita 12): zemin, duvarlar, kapı kemerleri, dekor ve ışık.
// Yerleşim sunucudan gelir (server/data/zindan.yaml → GameData.Dungeon): duvarlar sunucunun yürünmez kutularıyla aynı
// oda ve koridorlardan çizilir, ikisi ayrı düşmez. Tonozlu tavan tek yüzlüdür: içeriden görünür, kamera yukarı kalkınca
// kendiliğinden kaybolur ve odaların içi görülür.
//
// Telefon için: gerçek ışık kaynağı yok. Mangal ve meşalelerin ışığı duvar ve zeminin köşe rengine, dekorun örnek
// rengine kurulurken işlenir (Stil/zindan.gdshader); alevler tek MultiMesh. Her oda ayrı mesh: görünmeyen oda çizilmez.

using System.Collections.Generic;
using System.Linq;
using Godot;
using Mmo.Net.Proto;

public static class ZindanSahnesi
{
    const float DuvarBoy = 8.4f, TavanDip = 6.9f, Kaburga = 8f, UstEn = 2f, Kare = 2f, IsikGuc = 3f;
    /// Mangalın alevi bu yükseklikte (modelin boyuna oranla) başlar.
    const float KorYeri = 0.80f;
    static readonly Color Sicak = new(1.0f, 0.50f, 0.18f), Soguk = new(0.22f, 0.50f, 1.0f);
    static readonly Color Golge = new(0.12f, 0.14f, 0.19f);   // hiç ateş görmeyen yerin işlenmiş ışığı

    static readonly Nature.Theme Tema = new() { Key = "zindan" };

    /// Dekor türü → model (Doga/Bitki). İlk bulunan kullanılır: Kit_Zindan_* Tripo modelleri, ötekiler yedek.
    static readonly Dictionary<string, string[]> Modeller = new()
    {
        ["sutun"] = new[] { "Kit_Zindan_Sutun", "Kit_Sutun" },
        ["heykel"] = new[] { "Kit_Zindan_Heykel", "Kit_DikiliTas" },
        ["lahit"] = new[] { "Kit_Zindan_Lahit", "Kit_TasBank" },
        ["mangal"] = new[] { "Kit_Zindan_Mangal", "Kit_Ates" },
        ["kemik"] = new[] { "Kit_Zindan_Kemik", "Kit_Kaya" },
        ["taht"] = new[] { "Kit_Zindan_Taht", "Kit_Sunak" },
    };

    public static DungeonDef Tarif => (NetworkManager.Instance?.Client?.Data ?? GameDB.Onizleme)?.Dungeon;
    public static bool Mi(int harita) => Tarif is { } d && d.MapId == harita && d.Rooms.Count > 0;

    /// Haritanın dosyaları (yükleme ekranında arka planda okunur; HaritaYukleyici.cs).
    public static IEnumerable<string> Dosyalar()
    {
        foreach (var d in new[] { ZeminDoku, YolDoku, DuvarDoku, UstDoku })
        {
            yield return "res://Doga/Zemin/" + d;
            yield return "res://Doga/Zemin/" + d.Replace(".jpg", "_nor.jpg");
        }
        foreach (var l in Modeller.Values)
            foreach (var ad in l)
                if (ResourceLoader.Exists($"res://Doga/Bitki/{ad}.obj")) { yield return $"res://Doga/Bitki/{ad}.obj"; break; }
        foreach (var ad in new[] { ZindanKapiView.Model, KemerModel, MesaleModel }) yield return $"res://Doga/Bitki/{ad}.obj";
        foreach (var k in new[] { "mahzen_zombisi", "mahzen_hortlagi", "mezar_orumcegi", "mezar_cadisi", "mezar_sovalyesi", "mezar_krali" })
            yield return MonsterView.Dosya(k);
    }

    const string ZeminDoku = "large_grey_tiles.jpg", YolDoku = "pavingstones009.jpg", DuvarDoku = "castle_wall_varriation.jpg", UstDoku = "granite_tile_04.jpg";

    /// İşlenmiş ışık kaynağı (yerel koordinat).
    readonly record struct Isik(Vector3 Yer, Color Renk, float Guc, float Menzil);

    static readonly List<Isik> _isiklar = new();

    /// Noktanın aldığı işlenmiş ışık. n: yüzeyin yönü (sıfır: her yönden, dekor için).
    static Color IsikAl(Vector3 p, Vector3 n)
    {
        var c = Golge * (n.Y > 0.5f ? 1.15f : 1f);
        foreach (var i in _isiklar)
        {
            var d = i.Yer - p;
            float u = d.Length();
            if (u >= i.Menzil) continue;
            float yon = n == Vector3.Zero ? 0.75f : Mathf.Max(0f, n.Dot(d) / Mathf.Max(u, 0.01f)) * 0.8f + 0.2f;
            float s = 1f - u / i.Menzil;
            float g = i.Guc * yon * s * s / (1f + u * u * 0.06f);
            c += i.Renk * g;
        }
        return new Color(Mathf.Min(c.R, IsikGuc), Mathf.Min(c.G, IsikGuc), Mathf.Min(c.B, IsikGuc));
    }

    static Color Kose(Vector3 p, Vector3 n, float carpan = 1f)
    {
        var c = IsikAl(p, n) * (carpan / IsikGuc);
        return new Color(c.R, c.G, c.B);
    }

    // ---------------------------------------------------------------- kurulum

    public static Node3D Kur(Node3D dunya, MapDef m)
    {
        var d = Tarif;
        var kok = new Node3D { Name = "Harita" + m.Id, Position = new Vector3(m.Min.X, 0, m.Min.Z) };
        dunya.AddChild(kok);

        IsiklariTopla(d);
        var alanlar = new List<Rect2I>();   // 2 m'lik karelerle
        foreach (var l in new[] { d.Rooms, d.Corridors })
            foreach (var a in l)
                alanlar.Add(new Rect2I(Mathf.RoundToInt(a.MinX / Kare), Mathf.RoundToInt(a.MinZ / Kare),
                    Mathf.RoundToInt((a.MaxX - a.MinX) / Kare), Mathf.RoundToInt((a.MaxZ - a.MinZ) / Kare)));
        var dolu = new HashSet<Vector2I>();
        foreach (var r in alanlar)
            for (int x = r.Position.X; x < r.End.X; x++)
                for (int z = r.Position.Y; z < r.End.Y; z++) dolu.Add(new Vector2I(x, z));

        var zemin = Malzeme(ZeminDoku, new Color(0.86f, 0.82f, 0.80f), 0.6f);
        var yol = Malzeme(YolDoku, new Color(0.95f, 0.86f, 0.80f), 0.7f);
        var duvar = Malzeme(DuvarDoku, new Color(0.88f, 0.86f, 0.90f), 0.45f);
        var ust = Malzeme(UstDoku, new Color(0.42f, 0.42f, 0.48f), 0.6f);
        var islenen = new HashSet<Vector2I>();
        var ustler = new HashSet<Vector2I>();
        for (int i = 0; i < alanlar.Count; i++)
        {
            var yuzey = new Yuzey();
            var serit = new Yuzey();
            foreach (var k in Kareler(alanlar[i]))
                if (islenen.Add(k)) ZeminKare(k, dolu, yuzey, serit, d);
            yuzey.Ekle(kok, "Zemin" + i, zemin);
            serit.Ekle(kok, "Yol" + i, yol);
        }
        for (int i = 0; i < alanlar.Count; i++)
        {
            var dv = new Yuzey();
            var us = new Yuzey();
            Duvarlar(alanlar[i], dolu, dv);
            foreach (var k in Kareler(alanlar[i].Grow(1)))
                if (!dolu.Contains(k) && ustler.Add(k)) UstKare(k, dolu, us);
            var mi = dv.Ekle(kok, "Duvar" + i, duvar);
            if (mi != null) KameraEngel.Izle(mi, 1f);
            us.Ekle(kok, "DuvarUstu" + i, ust);
        }
        foreach (var (a, i) in d.Rooms.Concat(d.Corridors).Select((a, i) => (a, i)))
        {
            var tv = new Yuzey();
            Tavan(a, tv);
            tv.Ekle(kok, "Tavan" + i, duvar);
        }
        Kemerler(kok, d, duvar);
        Dekor(kok, d);
        // Duvarların ötesi: kamera yukarı kalkınca boşluk yerine koyu taş.
        var dis = new MeshInstance3D
        {
            Name = "Dis", Mesh = new PlaneMesh { Size = new Vector2(700, 700) }, Position = new Vector3(128, -0.5f, 128),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = Nature.Tex(UstDoku), AlbedoColor = new Color(0.02f, 0.022f, 0.03f), Uv1Scale = new Vector3(90, 90, 1) },
        };
        kok.AddChild(dis);
        _isiklar.Clear();
        return kok;
    }

    static void IsiklariTopla(DungeonDef d)
    {
        _isiklar.Clear();
        foreach (var p in d.Props)
        {
            if (p.Kind == "mangal") _isiklar.Add(new Isik(new Vector3(p.X, p.Size * 1.25f, p.Z), Sicak, 4.6f + p.Size * 0.7f, 13f + p.Size * 1.6f));
            else if (p.Kind == "taht")   // tahtın ardından gelen soğuk ışık: boss odası öbürlerinden ayrılsın
            {
                _isiklar.Add(new Isik(new Vector3(p.X, 5.5f, p.Z + 1.5f), Soguk, 5.5f, 24f));
                _isiklar.Add(new Isik(new Vector3(p.X, 3f, p.Z - 10f), Soguk, 1.6f, 16f));
            }
        }
        foreach (var (yer, _) in Mesaleler(d)) _isiklar.Add(new Isik(yer, Sicak, 3.4f, 10f));
    }

    /// Kapı kemerlerinin iki yüzündeki meşaleler: alevin yeri ve duvardan çıktığı yön (z).
    static IEnumerable<(Vector3 yer, float yon)> Mesaleler(DungeonDef d)
    {
        foreach (var k in d.Corridors)
            foreach (var (z, yon) in new[] { (k.MinZ, -1f), (k.MaxZ, 1f) })
                foreach (float x in new[] { k.MinX - 1.6f, k.MaxX + 1.6f })
                    yield return (new Vector3(x, 3.1f, z + yon * MesaleUzak), yon);
    }

    static IEnumerable<Vector2I> Kareler(Rect2I r)
    {
        for (int z = r.Position.Y; z < r.End.Y; z++)
            for (int x = r.Position.X; x < r.End.X; x++) yield return new Vector2I(x, z);
    }

    static ShaderMaterial Malzeme(string doku, Color ton, float canlilik)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/zindan.gdshader") };
        m.SetShaderParameter("doku", Nature.Tex(doku));
        m.SetShaderParameter("doku_n", Nature.Tex(doku.Replace(".jpg", "_nor.jpg")));
        m.SetShaderParameter("ton", ton);
        m.SetShaderParameter("isik_guc", IsikGuc);
        m.SetShaderParameter("canlilik", canlilik);
        return m;
    }

    /// Üçgenleri toplar; köşe rengi işlenmiş ışıktır.
    sealed class Yuzey
    {
        readonly List<Vector3> _p = new(), _n = new();
        readonly List<Vector2> _uv = new();
        readonly List<Color> _c = new();
        readonly List<float> _t = new();
        readonly List<int> _i = new();

        /// Dörtgen: a sol alt, sag ve yukari kenarları (dışarıdan bakınca). uv metre cinsinden, boy: dokunun kaç metre sürdüğü.
        public void Dortgen(Vector3 a, Vector3 sag, Vector3 yukari, Vector3 n, Vector2 uv, float boy, System.Func<Vector3, float> koyuluk = null)
        {
            int b = _p.Count;
            var t = sag.Normalized();
            float us = sag.Length() / boy, vs = yukari.Length() / boy;
            foreach (var (x, y) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) })
            {
                var p = a + sag * x + yukari * y;
                _p.Add(p);
                _n.Add(n);
                _uv.Add(new Vector2(uv.X / boy + us * x, -(uv.Y / boy + vs * y)));
                _t.Add(t.X); _t.Add(t.Y); _t.Add(t.Z); _t.Add(1f);
                _c.Add(Kose(p, n, koyuluk?.Invoke(p) ?? 1f));
            }
            // Godot'da ön yüz saat yönündedir.
            _i.Add(b); _i.Add(b + 2); _i.Add(b + 1); _i.Add(b); _i.Add(b + 3); _i.Add(b + 2);
        }

        /// Kutu (tabanı çizilmez).
        public void Kutu(Vector3 orta, Vector3 boy, float doku)
        {
            var y = boy * 0.5f;
            var (x0, x1, y0, z0, z1) = (orta.X - y.X, orta.X + y.X, orta.Y - y.Y, orta.Z - y.Z, orta.Z + y.Z);
            int kat = Mathf.Max(1, Mathf.RoundToInt(boy.Y / 1.5f));
            for (int k = 0; k < kat; k++)
            {
                float a = y0 + boy.Y * k / kat;
                var up = new Vector3(0, boy.Y / kat, 0);
                Dortgen(new Vector3(x0, a, z1), new Vector3(boy.X, 0, 0), up, Vector3.Back, new Vector2(x0, a), doku);
                Dortgen(new Vector3(x1, a, z0), new Vector3(-boy.X, 0, 0), up, Vector3.Forward, new Vector2(-x1, a), doku);
                Dortgen(new Vector3(x1, a, z1), new Vector3(0, 0, -boy.Z), up, Vector3.Right, new Vector2(-z1, a), doku);
                Dortgen(new Vector3(x0, a, z0), new Vector3(0, 0, boy.Z), up, Vector3.Left, new Vector2(z0, a), doku);
            }
            Dortgen(new Vector3(x0, orta.Y + y.Y, z1), new Vector3(boy.X, 0, 0), new Vector3(0, 0, -boy.Z), Vector3.Up, new Vector2(x0, -z1), doku);
            if (y0 > 0.5f) Dortgen(new Vector3(x0, y0, z0), new Vector3(boy.X, 0, 0), new Vector3(0, 0, boy.Z), Vector3.Down, new Vector2(x0, z0), doku);
        }

        public MeshInstance3D Ekle(Node3D kok, string ad, Material m)
        {
            if (_p.Count == 0) return null;
            var dizi = new Godot.Collections.Array();
            dizi.Resize((int)Mesh.ArrayType.Max);
            dizi[(int)Mesh.ArrayType.Vertex] = _p.ToArray();
            dizi[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            dizi[(int)Mesh.ArrayType.Tangent] = _t.ToArray();
            dizi[(int)Mesh.ArrayType.Color] = _c.ToArray();
            dizi[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            dizi[(int)Mesh.ArrayType.Index] = _i.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dizi);
            mesh.SurfaceSetMaterial(0, m);
            var mi = new MeshInstance3D { Name = ad, Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            kok.AddChild(mi);
            return mi;
        }
    }

    // ---------------------------------------------------------------- zemin ve duvar

    /// Odaların ortasından geçen taş yol (kapıdan kapıya) ayrı dokuyla; ışık 1 m'de bir işlenir.
    static void ZeminKare(Vector2I k, HashSet<Vector2I> dolu, Yuzey yuzey, Yuzey serit, DungeonDef d)
    {
        float x0 = k.X * Kare, z0 = k.Y * Kare;
        float orta = (d.Corridors[0].MinX + d.Corridors[0].MaxX) * 0.5f;
        bool yolMu = Mathf.Abs(x0 + 1f - orta) < 2.01f;
        // Duvar dibi koyulur: zemin duvara otursun.
        float Dip(Vector3 p)
        {
            foreach (var (dx, dz) in new[] { (0.1f, 0.1f), (-0.1f, 0.1f), (0.1f, -0.1f), (-0.1f, -0.1f) })
                if (!dolu.Contains(new Vector2I(Mathf.FloorToInt((p.X + dx) / Kare), Mathf.FloorToInt((p.Z + dz) / Kare)))) return 0.45f;
            return 1f;
        }
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
            {
                float x = x0 + i, z = z0 + j;
                (yolMu ? serit : yuzey).Dortgen(new Vector3(x, 0, z + 1), Vector3.Right, Vector3.Forward, Vector3.Up, new Vector2(x, -z - 1), yolMu ? 4f : 5f, Dip);
            }
    }

    /// Duvarın kesiti: (içeri çıkıntı, yükseklik). Dipte kaide, üstte silme.
    static readonly Vector2[] Kesit = { new(0.24f, 0), new(0.24f, 0.75f), new(0f, 0.98f), new(0f, 2.4f), new(0f, 4.2f), new(0f, 5.9f), new(0.26f, 6.15f), new(0.26f, 6.55f), new(0f, 6.7f), new(0f, DuvarBoy) };

    static void Duvarlar(Rect2I r, HashSet<Vector2I> dolu, Yuzey y)
    {
        // Karenin dört yanı: (komşu, duvarın sol dip köşesi, sağa doğru yön) duvara içeriden bakınca.
        foreach (var k in Kareler(r))
            foreach (var (kom, kose, sag) in new[]
            {
                (new Vector2I(0, 1), new Vector2(1, 1), new Vector3(-1, 0, 0)), (new Vector2I(0, -1), new Vector2(0, 0), new Vector3(1, 0, 0)),
                (new Vector2I(1, 0), new Vector2(1, 0), new Vector3(0, 0, 1)), (new Vector2I(-1, 0), new Vector2(0, 1), new Vector3(0, 0, -1)),
            })
            {
                if (dolu.Contains(k + kom)) continue;
                var n = new Vector3(-kom.X, 0, -kom.Y);
                var sol = new Vector3((k.X + kose.X) * Kare, 0, (k.Y + kose.Y) * Kare);
                float boyunca = sol.Dot(sag);
                for (int i = 0; i < 2; i++)
                    for (int s = 0; s + 1 < Kesit.Length; s++)
                    {
                        Vector2 a = Kesit[s], b = Kesit[s + 1];
                        var p = sol + sag * i + n * a.X + new Vector3(0, a.Y, 0);
                        var up = n * (b.X - a.X) + new Vector3(0, b.Y - a.Y, 0);
                        var yuz = up.Cross(sag).Normalized();
                        if (yuz.Dot(n) < 0 && Mathf.Abs(yuz.Dot(n)) > 0.01f) yuz = -yuz;
                        y.Dortgen(p, sag, up, yuz, new Vector2(boyunca + i, a.Y), 4.5f, v => v.Y < 0.05f ? 0.5f : v.Y > 6f ? 0.8f : 1f);
                    }
                // Dış köşe (koridor ağzı): iki kesitin arasındaki boşluğu köşe taşı kapatır.
                var yan = k + new Vector2I(Mathf.RoundToInt(sag.X), Mathf.RoundToInt(sag.Z));
                if (dolu.Contains(yan) && dolu.Contains(yan + kom))
                {
                    var c = sol + sag * Kare - n * 0.3f - sag * 0.3f;
                    y.Kutu(new Vector3(c.X, DuvarBoy / 2 + 0.1f, c.Z), new Vector3(1.25f, DuvarBoy + 0.2f, 1.25f), 4.5f);
                }
                // Uzun duvarlarda her 8 m'de bir payanda.
                int sira = Mathf.RoundToInt(boyunca / Kare);
                if (Mathf.PosMod(sira, 4) == 1 && !Yakin(k, kom, dolu))
                {
                    var c = sol + n * 0.1f;
                    var en = new Vector3(Mathf.Abs(sag.X) * 1.1f + Mathf.Abs(n.X) * 0.9f, 7.2f, Mathf.Abs(sag.Z) * 1.1f + Mathf.Abs(n.Z) * 0.9f);
                    y.Kutu(new Vector3(c.X, 3.6f, c.Z), en, 4.5f);
                }
            }
    }

    /// Köşeye ya da koridor ağzına 4 m'den yakın mı (payanda konmaz).
    static bool Yakin(Vector2I k, Vector2I kom, HashSet<Vector2I> dolu)
    {
        var s = new Vector2I(kom.Y, kom.X);
        for (int i = -3; i <= 3; i++)
            if (!dolu.Contains(k + s * i) || dolu.Contains(k + s * i + kom)) return true;
        return false;
    }

    static void UstKare(Vector2I k, HashSet<Vector2I> dolu, Yuzey y)
    {
        float x = k.X * Kare, z = k.Y * Kare;
        y.Dortgen(new Vector3(x, DuvarBoy, z + UstEn), new Vector3(UstEn, 0, 0), new Vector3(0, 0, -UstEn), Vector3.Up, new Vector2(x, -z - UstEn), 3f);
    }

    /// Oda boyunca 8 m'de bir inip kalkan tonoz; yalnız alt yüzü çizilir.
    static void Tavan(DungeonArea a, Yuzey y)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt((a.MaxZ - a.MinZ) / Kaburga));
        float boy = (a.MaxZ - a.MinZ) / n;
        const int parca = 6;
        static float H(float t) => TavanDip + (DuvarBoy - 0.05f - TavanDip) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.Pi)), 0.7f);
        for (int k = 0; k < n; k++)
            for (int j = 0; j < parca; j++)
            {
                float t0 = (float)j / parca, t1 = (j + 1f) / parca;
                float z0 = a.MinZ + (k + t0) * boy, z1 = a.MinZ + (k + t1) * boy;
                var up = new Vector3(0, H(t1) - H(t0), z1 - z0);
                var nn = Vector3.Right.Cross(up).Normalized();
                if (nn.Y > 0) nn = -nn;
                for (float x = a.MinX; x < a.MaxX - 0.01f; x += Kare)
                    y.Dortgen(new Vector3(x, H(t0), z0), new Vector3(Kare, 0, 0), up, nn, new Vector2(x, z0), 4.5f, _ => Mathf.Min(j, parca - 1 - j) == 0 ? 0.55f : 0.9f);
            }
    }

    const string KemerModel = "Kit_Zindan_Kemer", MesaleModel = "Kit_Zindan_Mesale";
    const float MesaleUzak = 0.86f;   // alevin duvardan uzaklığı (modelin plakası duvara değer)

    /// Tripo kemeri: köşe rengine zindanın işlenmiş ışığı yazılır (gerçek ışık yok), malzeme Dekor'unkiyle aynı pay.
    static void KemerKoy(Node3D kok, Mesh model, Vector3 yer, ref Material mat)
    {
        const float Guc = 1.4f + 1.9f * IsikGuc;
        if (mat == null)
        {
            mat = (Material)model.SurfaceGetMaterial(0).Duplicate();
            var ton = new Color(Guc, Guc, Guc);
            if (mat is ShaderMaterial sm) sm.SetShaderParameter("albedo_color", ton);
            else if (mat is StandardMaterial3D st) st.AlbedoColor = ton;
        }
        var dizi = model.SurfaceGetArrays(0);
        var p = dizi[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var n = dizi[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var c = new Color[p.Length];
        for (int i = 0; i < p.Length; i++)
        {
            // Meşaleler kemerin tam yanında: yalnız yüzün yönüne bakılırsa taş kapkara kalır, yarısı her yönden alınır.
            var l = (IsikAl(yer + p[i], n[i]) + IsikAl(yer + p[i], Vector3.Zero)) * 0.5f;
            c[i] = new Color((1.3f + l.R * 1.9f) / Guc, (1.3f + l.G * 1.9f) / Guc, (1.4f + l.B * 1.9f) / Guc);
        }
        dizi[(int)Mesh.ArrayType.Color] = c;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dizi);
        mesh.SurfaceSetMaterial(0, mat);
        var mi = new MeshInstance3D { Name = "Kemer", Mesh = mesh, Position = yer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        kok.AddChild(mi);
        KameraEngel.Izle(mi, 1f);
    }

    /// Koridorların iki ağzında taş kemer, yanlarında meşale. Modeli olmayan parça kutulardan kurulur.
    static void Kemerler(Node3D kok, DungeonDef d, Material m)
    {
        var kemer = Nature.Model(KemerModel, Tema, null);
        var mesale = Nature.Model(MesaleModel, Tema, null);
        Material mat = null;
        var y = new Yuzey();
        foreach (var k in d.Corridors)
            foreach (float z in new[] { k.MinZ, k.MaxZ })
            {
                float orta = (k.MinX + k.MaxX) / 2, yari = (k.MaxX - k.MinX) / 2;
                if (kemer != null) { KemerKoy(kok, kemer, new Vector3(orta, 0, z), ref mat); continue; }
                y.Kutu(new Vector3(orta, 7.2f, z), new Vector3(2 * yari + 1.2f, 2.6f, 1.1f), 4.5f);
                // Omuzlar: kemer basamaklı daralır.
                foreach (int s in new[] { -1, 1 })
                {
                    y.Kutu(new Vector3(orta + s * (yari - 0.55f), 5.45f, z), new Vector3(1.1f, 0.8f, 1.0f), 4.5f);
                    y.Kutu(new Vector3(orta + s * (yari - 0.3f), 4.75f, z), new Vector3(0.6f, 0.7f, 0.95f), 4.5f);
                }
                y.Kutu(new Vector3(orta, 6.4f, z), new Vector3(1.3f, 2.0f, 1.45f), 4.5f);   // kilit taşı
            }
        if (mesale != null)
        {
            var x = new List<Transform3D>();
            var c = new List<Color>();
            foreach (var (p, yon) in Mesaleler(d))
            {
                x.Add(new Transform3D(new Basis(Vector3.Up, yon > 0 ? 0f : Mathf.Pi), p));
                c.Add(new Color(1.7f, 1.35f, 1.15f));
            }
            Coklu(kok, "Mesaleler", mesale, x, c).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        else foreach (var (p, yon) in Mesaleler(d))
        {
            y.Kutu(new Vector3(p.X, p.Y - 0.35f, p.Z - yon * 0.32f), new Vector3(0.3f, 0.3f, 0.65f), 1.5f);
            y.Kutu(new Vector3(p.X, p.Y - 0.12f, p.Z), new Vector3(0.36f, 0.42f, 0.36f), 1.5f);
        }
        if (y.Ekle(kok, "Kemerler", m) is { } mi) KameraEngel.Izle(mi, 1f);
    }

    // ---------------------------------------------------------------- dekor

    static void Dekor(Node3D kok, DungeonDef d)
    {
        var alev = new List<Transform3D>();
        var gruplar = new Dictionary<Mesh, (List<Transform3D> x, List<Color> c, string tur)>();
        foreach (var p in d.Props)
        {
            if (!Modeller.TryGetValue(p.Kind, out var adlar)) continue;
            Mesh mesh = null;
            string model = null;
            foreach (var ad in adlar) if ((mesh = Nature.Model(model = ad, Tema, null)) != null) break;
            if (mesh == null) continue;
            var kutu = mesh.GetAabb();
            // Boy: sütun, heykel, taht ve mangalda yükseklik; lahit ve kemikte en uzun kenar.
            float en = p.Kind is "lahit" or "kemik" ? Mathf.Max(kutu.Size.X, Mathf.Max(kutu.Size.Y, kutu.Size.Z)) : kutu.Size.Y;
            float s = p.Size / Mathf.Max(en, 0.01f);
            var t = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(p.Yaw)).Scaled(Vector3.One * s), new Vector3(p.X, -kutu.Position.Y * s - (model == "Kit_DikiliTas" ? 0.6f : 0.02f), p.Z));
            if (!gruplar.TryGetValue(mesh, out var g)) gruplar[mesh] = g = (new(), new(), p.Kind);
            g.x.Add(t);
            // Dekor güneş ve ortam ışığını da alır; ateşin yanındaki daha açık ve sıcak görünür.
            var isik = IsikAl(new Vector3(p.X, Mathf.Min(p.Size * 0.5f, 2.5f), p.Z), Vector3.Zero);
            g.c.Add(new Color(0.75f + isik.R * 0.85f, 0.75f + isik.G * 0.85f, 0.78f + isik.B * 0.85f));
            if (p.Kind == "mangal") alev.Add(new Transform3D(Basis.FromScale(new Vector3(p.Size * 0.95f, p.Size * 1.15f, 1f)), new Vector3(p.X, p.Size * KorYeri, p.Z)));
        }
        foreach (var (p, _) in Mesaleler(d)) alev.Add(new Transform3D(Basis.FromScale(new Vector3(0.75f, 1.15f, 1f)), p + new Vector3(0, 0.05f, 0)));
        foreach (var (mesh, g) in gruplar)
        {
            var mmi = Coklu(kok, "Dekor_" + g.tur, mesh, g.x, g.c);
            mmi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            if (g.tur != "mangal" && g.tur != "kemik") KameraEngel.Izle(mmi);
        }
        Coklu(kok, "Alevler", JungleDekor.Alev(), alev, null).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    static MultiMeshInstance3D Coklu(Node3D kok, string ad, Mesh mesh, List<Transform3D> x, List<Color> c)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = c != null, Mesh = mesh, InstanceCount = x.Count };
        for (int i = 0; i < x.Count; i++)
        {
            mm.SetInstanceTransform(i, x[i]);
            if (c != null) mm.SetInstanceColor(i, c[i]);
        }
        var mmi = new MultiMeshInstance3D { Name = ad, Multimesh = mm };
        kok.AddChild(mmi);
        return mmi;
    }
}
