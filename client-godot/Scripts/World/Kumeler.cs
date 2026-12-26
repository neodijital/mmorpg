// Ortam kümeleri: süs eşyaları haritaya tek tek değil, küçük sahneler halinde konur (çiftlik köşesi, kamp ateşi, oduncu yeri,
// maden girişi, yıkık araba, harabe köşesi). Bütün tarif koddan ayrı: res://Doga/kumeler.json (biçimi dosyanın başında).
// Yeni model gelince yalnız JSON değişir: eşyanın "model" alanına Doga/Bitki/ içindeki dosyanın adı yazılır.
//
// Kurallar:
// - Yalnız görüntü: çarpışma yok, sunucu ve oyun kuralı değişmez. Yol, geçit, kamp ve şehir (WorldBuilder.Blocked) kapanmaz;
//   küme düz ve yürünen yere, tüccarın durduğu yerden uzağa konur.
// - Modeli olmayan (dosyası yok ya da dokusuz) eşya çizilmez ama rastgele sayılarını yine tüketir: model sonradan eklenince
//   kümenin öbür eşyaları yerinden kaymaz. "gerekli" eşyası ya da bütün eşyaları eksik olan küme hiç konmaz (günlüğe yazılır).
// - Çizim Nature.cs gibi: bir kümedeki aynı model tek MultiMesh (15 çit parçası = 1 çizim), ortak toon malzemesi (Nature.Model →
//   Stil.Cevir). Görünürlük mesafesi MultiMesh'in ortasından ölçüldüğü için her küme kendi MultiMesh'ini alır.
// - Her bölge satırının kendi tohumu var: Çayırlar'ın çiftlikleri eski Homesteads.cs ile aynı tohum ve aynı sırayla kurulur
//   (aynı yerde çıkarlar); başka satır eklemek onları kaydırmaz.

using System.Collections.Generic;
using System.Globalization;
using Godot;

public static class Kumeler
{
    public const string Dosya = "res://Doga/kumeler.json";

    /// Haritanın kümeler için gereken yerleri (WorldBuilder.BuildZone verir).
    public sealed class Ortam
    {
        public int MapId;
        public Nature.Theme Theme;
        public Rect2 Area;
        public ulong Seed;
        public TerrainMap Terrain;
        public System.Func<Vector2, bool> KeepOut;   // WorldBuilder.Blocked (yol, geçit, kamp, şehir)
        public List<Vector2> Gates = new();         // geçit taşları
        public List<Vector2> Shops = new();         // şehir dışındaki (gezgin) tüccarlar
        public Vector2 PathCenter;                  // kuzey-güney yolu x = PathCenter.X, doğu-batı yolu z = PathCenter.Y
        public bool EastWest;                       // doğu-batı yolu da var mı (şehirli harita)
        public float PathClear;                     // yolun boş tutulan yarı genişliği
        public Vector2? City;
        public float CastleHalf;                    // > 0: şehrin surları (dört kapı, her yanın ortasında)
        public float CityRadius;                    // surlar kodla kurulmadıysa (hazır Meshy kalesi) kapı yerine güvenli alanın kenarı
    }

    // ---------------------------------------------------------------- tarif (JSON)

    sealed class Aralik
    {
        public float Min, Max;
        public bool Sabit => Min == Max;
        public float Cek(RandomNumberGenerator r) => Sabit ? Min : r.RandfRange(Min, Max);
    }

    sealed class Esya
    {
        public string Ad;
        public Dictionary<string, string> Model = new();   // tema → model ("" : varsayılan)
        public string Tur = "tek";                          // tek | obek | halka
        public bool Gerekli;
        public Aralik Aci;                                  // derece, kümenin dönüşüne göre
        public Aralik Uzaklik;                              // m
        public float? UzaklikHalka;                         // "R-2.2": son halkanın yarıçapı + bu
        public Vector2? Konum;                              // [x, z] m (Aci/Uzaklik yerine)
        public Aralik Boy = new Aralik { Min = 1, Max = 1 };
        public string DonusTur = "rastgele";                // rastgele | sabit | yone_gore
        public float Donus;                                 // derece
        public float Sapma;                                 // ± derece
        public float KonumSapma;                            // ± m (x ve z)
        public float Egik;                                  // derece, X ekseninde (devrik fıçı, yatık gövde)
        public float Gomulme = 0.04f;
        public bool? Golge;
        public float? Gorunurluk;
        public bool DuzZemin;
        public bool TemaTonu = true;
        public float Alev;                                  // > 0: üstünde bu boyda alev (m)
        // öbek
        public int AdetMin = 1, AdetMax = 1;
        public float Yayilma;
        // halka
        public Aralik Yaricap;
        public float Parca = 1f;
        public int BosBas;
        public float Kirik;
    }

    sealed class Kume
    {
        public string Kod, Ad;
        public float Alan = 8f, Egim = 0.96f, Aralik = 40f, Gorunurluk = 220f;
        public int OrtakSira;   // baştaki kaç eşya kümenin ana rastgele sırasını kullanır (yalnız eski çiftlikle aynılık için)
        public List<Esya> Esyalar = new();
    }

    sealed class Yerlesim
    {
        public string Kume, Yer = "acik_cayir";
        public int Adet = 1, Deneme = 400;
        public ulong Tohum;
        public Aralik Uzaklik;
    }

    static Dictionary<string, Kume> _kumeler;
    static Dictionary<int, List<Yerlesim>> _bolgeler;

    static float F(Variant v) => v.VariantType switch
    {
        Variant.Type.Float => (float)v.AsDouble(),
        Variant.Type.Int => v.AsInt64(),
        Variant.Type.String => float.Parse(v.AsString(), CultureInfo.InvariantCulture),
        _ => 0f,
    };

    static Aralik A(Variant v)
    {
        if (v.VariantType == Variant.Type.Array)
        {
            var a = v.AsGodotArray();
            return new Aralik { Min = F(a[0]), Max = F(a[a.Count > 1 ? 1 : 0]) };
        }
        float f = F(v);
        return new Aralik { Min = f, Max = f };
    }

    static void Oku()
    {
        if (_kumeler != null) return;
        _kumeler = new();
        _bolgeler = new();
        if (!FileAccess.FileExists(Dosya)) { GD.PrintErr("[Küme] tarif dosyası yok: " + Dosya); return; }
        var kok = Json.ParseString(FileAccess.GetFileAsString(Dosya)).AsGodotDictionary();
        foreach (var (kodV, kv) in kok["kumeler"].AsGodotDictionary())
        {
            var d = kv.AsGodotDictionary();
            var k = new Kume { Kod = kodV.AsString(), Ad = d.TryGetValue("ad", out var ad) ? ad.AsString() : kodV.AsString() };
            if (d.TryGetValue("alan", out var v)) k.Alan = F(v);
            if (d.TryGetValue("egim", out v)) k.Egim = F(v);
            if (d.TryGetValue("aralik", out v)) k.Aralik = F(v);
            if (d.TryGetValue("gorunurluk", out v)) k.Gorunurluk = F(v);
            if (d.TryGetValue("ortak_sira", out v)) k.OrtakSira = (int)F(v);
            foreach (var ev in d["esyalar"].AsGodotArray()) k.Esyalar.Add(EsyaOku(ev.AsGodotDictionary()));
            _kumeler[k.Kod] = k;
        }
        foreach (var bv in kok["bolgeler"].AsGodotArray())
        {
            var b = bv.AsGodotDictionary();
            int id = (int)F(b["harita"]);
            var list = new List<Yerlesim>();
            int i = 0;
            foreach (var yv in b["kumeler"].AsGodotArray())
            {
                var y = yv.AsGodotDictionary();
                var ye = new Yerlesim { Kume = y["kume"].AsString() };
                if (y.TryGetValue("yer", out var v)) ye.Yer = v.AsString();
                if (y.TryGetValue("adet", out v)) ye.Adet = (int)F(v);
                if (y.TryGetValue("deneme", out v)) ye.Deneme = (int)F(v);
                if (y.TryGetValue("uzaklik", out v)) ye.Uzaklik = A(v);
                ye.Tohum = y.TryGetValue("tohum", out v) ? (ulong)F(v) : 31UL + 7919UL * (ulong)(i + 1);
                list.Add(ye);
                i++;
            }
            _bolgeler[id] = list;
        }
    }

    static Esya EsyaOku(Godot.Collections.Dictionary d)
    {
        var e = new Esya { Ad = d.TryGetValue("ad", out var ad) ? ad.AsString() : "?" };
        if (d.TryGetValue("model", out var m))
        {
            if (m.VariantType == Variant.Type.Dictionary)
                foreach (var (tk, tv) in m.AsGodotDictionary())
                    e.Model[tk.AsString() == "varsayilan" ? "" : tk.AsString()] = tv.VariantType == Variant.Type.Nil ? null : tv.AsString();
            else if (m.VariantType == Variant.Type.String) e.Model[""] = m.AsString();
        }
        if (d.TryGetValue("tur", out var v)) e.Tur = v.AsString();
        if (d.TryGetValue("gerekli", out v)) e.Gerekli = v.AsBool();
        if (d.TryGetValue("aci", out v)) e.Aci = A(v);
        if (d.TryGetValue("uzaklik", out v))
        {
            if (v.VariantType == Variant.Type.String && v.AsString().StartsWith("R"))
            {
                string s = v.AsString().Substring(1).Replace(" ", "");
                e.UzaklikHalka = s.Length == 0 ? 0f : float.Parse(s, CultureInfo.InvariantCulture);
            }
            else e.Uzaklik = A(v);
        }
        if (d.TryGetValue("konum", out v)) { var a = v.AsGodotArray(); e.Konum = new Vector2(F(a[0]), F(a[1])); }
        if (d.TryGetValue("boy", out v)) e.Boy = A(v);
        if (d.TryGetValue("donus", out v))
        {
            if (v.VariantType == Variant.Type.Dictionary) { e.DonusTur = "yone_gore"; e.Donus = F(v.AsGodotDictionary()["yone_gore"]); }
            else if (v.VariantType == Variant.Type.String) e.DonusTur = v.AsString();
            else { e.DonusTur = "sabit"; e.Donus = F(v); }
        }
        if (d.TryGetValue("sapma", out v)) e.Sapma = F(v);
        if (d.TryGetValue("konum_sapma", out v)) e.KonumSapma = F(v);
        if (d.TryGetValue("egik", out v)) e.Egik = F(v);
        if (d.TryGetValue("gomulme", out v)) e.Gomulme = F(v);
        if (d.TryGetValue("golge", out v)) e.Golge = v.AsBool();
        if (d.TryGetValue("gorunurluk", out v)) e.Gorunurluk = F(v);
        if (d.TryGetValue("duz_zemin", out v)) e.DuzZemin = v.AsBool();
        if (d.TryGetValue("tema_tonu", out v)) e.TemaTonu = v.AsBool();
        if (d.TryGetValue("alev", out v)) e.Alev = F(v);
        if (d.TryGetValue("adet", out v)) { var a = A(v); e.AdetMin = (int)a.Min; e.AdetMax = (int)a.Max; }
        if (d.TryGetValue("yayilma", out v)) e.Yayilma = F(v);
        if (d.TryGetValue("yaricap", out v)) e.Yaricap = A(v);
        if (d.TryGetValue("parca", out v)) e.Parca = F(v);
        if (d.TryGetValue("bos_bas", out v)) e.BosBas = (int)F(v);
        if (d.TryGetValue("kirik", out v)) e.Kirik = F(v);
        return e;
    }

    static string ModelAdi(Esya e, string tema)
    {
        if (e.Model.TryGetValue(tema, out var m)) return m;
        return e.Model.TryGetValue("", out m) ? m : null;
    }

    // ---------------------------------------------------------------- kurulum

    /// Geliştirici vitrini için: kurulan kümelerin merkezleri (küme kodu, harita, dünya konumu).
    public static readonly List<(string Kume, int Harita, Vector3 Merkez)> Merkezler = new();

    /// Ölçüm için: harita → (küme sayısı, MultiMesh sayısı, örnek sayısı, toplam üçgen).
    public static readonly Dictionary<int, (int kume, int cizim, int ornek, long ucgen)> Ozet = new();

    static readonly Dictionary<Mesh, long> _ucgen = new();

    /// Harita boşaltılınca (HaritaYukleyici.cs).
    public static void Bosalt()
    {
        _ucgen.Clear();
        Merkezler.Clear();
        Ozet.Clear();
    }
    static long Ucgen(Mesh m)
    {
        if (_ucgen.TryGetValue(m, out var n)) return n;
        n = 0;
        if (m is ArrayMesh am)
            for (int s = 0; s < am.GetSurfaceCount(); s++)
            {
                int ic = am.SurfaceGetArrayIndexLen(s);
                n += (ic > 0 ? ic : am.SurfaceGetArrayLen(s)) / 3;
            }
        else n = m.GetFaces().Length / 3;
        _ucgen[m] = n;
        return n;
    }

    static bool AgacMi(string model) => model.Contains("Agac") || model.Contains("Koru") || model.Contains("Hus")
        || model.Contains("Sogut") || model.Contains("BatakKuru");

    public static void Build(Node3D parent, Ortam o)
    {
        Oku();
        if (_bolgeler == null || !_bolgeler.TryGetValue(o.MapId, out var satirlar)) return;
        var terrain = o.Terrain;
        if (terrain == null || !terrain.Ready) return;
        var th = o.Theme;
        float ox = terrain.OffX;
        var area = o.Area;
        Merkezler.RemoveAll(m => m.Harita == o.MapId);

        // Hangi kümeler konabilir: modeli olmayan eşya yer tutar; gerekli eşyası ya da bütün eşyaları eksikse küme konmaz.
        var meshes = new Dictionary<string, Mesh>();
        Mesh MeshOf(Esya e)
        {
            string ad = ModelAdi(e, th.Key);
            if (string.IsNullOrEmpty(ad)) return null;
            if (!meshes.TryGetValue(ad, out var mesh)) meshes[ad] = mesh = Nature.Model(ad, th, null);
            return mesh;
        }

        float Surf(Vector2 p) => terrain.SurfaceLocal(p.X - ox, p.Y);
        bool Walk(Vector2 p) => terrain.WalkableLocal(p.X - ox, p.Y);

        // (model, küme sırası, gölge, görünürlük) → örnekler
        var items = new Dictionary<(string, int, bool, float), List<Transform3D>>();
        var alevler = new List<(Transform3D x, int no, float vis)>();
        var placed = new List<(Vector2 c, float r)>();
        var sayac = new Dictionary<string, int>();
        var dokum = System.Environment.GetEnvironmentVariable("KUME_DOKUM");
        var sb = string.IsNullOrEmpty(dokum) ? null : new System.Text.StringBuilder();
        int kumeNo = 0;

        foreach (var y in satirlar)
        {
            if (!_kumeler.TryGetValue(y.Kume, out var k)) { GD.PrintErr($"[Küme] tarifte yok: {y.Kume}"); continue; }
            var eksik = new List<string>();
            bool gerekliYok = false, hicVar = false;
            foreach (var e in k.Esyalar)
            {
                if (MeshOf(e) == null) { eksik.Add(e.Ad); if (e.Gerekli) gerekliYok = true; }
                else hicVar = true;
            }
            if (gerekliYok || !hicVar)
            {
                GD.Print($"[Küme] {parent.Name}: {k.Kod} konmadı, modeli eksik: {string.Join(", ", eksik)}");
                continue;
            }
            if (eksik.Count > 0) GD.Print($"[Küme] {parent.Name}: {k.Kod} eksik eşyalarsız konuyor: {string.Join(", ", eksik)}");

            var rnd = new RandomNumberGenerator { Seed = o.Seed * 104729 + y.Tohum };
            bool Flat(Vector2 p) => Walk(p) && !o.KeepOut(p) && terrain.NormalLocal(p.X - ox, p.Y).Y > k.Egim;
            int made = 0;

            for (int t = 0; t < y.Deneme && made < y.Adet; t++)
            {
                // Aday merkez ve (dağ eteğinde) kümenin bakacağı yön.
                Vector2 c;
                float? yon = null;
                switch (y.Yer)
                {
                    case "yol_kenari":
                    {
                        var u = y.Uzaklik ?? new Aralik { Min = 2, Max = 10 };
                        bool ew = o.EastWest && rnd.Randf() < 0.5f;
                        float side = rnd.Randf() < 0.5f ? -1f : 1f;
                        float off = o.PathClear + k.Alan + u.Cek(rnd);
                        if (ew) c = new Vector2(rnd.RandfRange(area.Position.X + 40, area.End.X - 40), o.PathCenter.Y + side * off);
                        else c = new Vector2(o.PathCenter.X + side * off, rnd.RandfRange(area.Position.Y + 40, area.End.Y - 40));
                        break;
                    }
                    case "gecit":
                    case "tuccar":
                    {
                        var list = y.Yer == "gecit" ? o.Gates : o.Shops;
                        if (list.Count == 0) { t = y.Deneme; continue; }
                        var a0 = list[rnd.RandiRange(0, list.Count - 1)];
                        var u = y.Uzaklik ?? (y.Yer == "gecit" ? new Aralik { Min = 14, Max = 26 } : new Aralik { Min = 8, Max = 18 });
                        float ang = rnd.RandfRange(0, Mathf.Tau), dist = k.Alan + u.Cek(rnd);
                        c = a0 + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                        break;
                    }
                    case "sehir_kapisi":
                    {
                        float half = o.CastleHalf > 0 ? o.CastleHalf : o.CityRadius;
                        if (!o.City.HasValue || half <= 0) { t = y.Deneme; continue; }
                        int g = rnd.RandiRange(0, 3);
                        var dir = g switch { 0 => Vector2.Right, 1 => Vector2.Left, 2 => Vector2.Down, _ => Vector2.Up };
                        var perp = new Vector2(-dir.Y, dir.X);
                        var u = y.Uzaklik ?? new Aralik { Min = 20, Max = 50 };
                        float side = rnd.Randf() < 0.5f ? -1f : 1f;
                        c = o.City.Value + dir * (half + u.Cek(rnd)) + perp * side * (o.PathClear + k.Alan + rnd.RandfRange(1f, 6f));
                        break;
                    }
                    default:   // acik_cayir, dag_etegi
                        c = new Vector2(rnd.RandfRange(area.Position.X + 40, area.End.X - 40), rnd.RandfRange(area.Position.Y + 40, area.End.Y - 40));
                        break;
                }
                if (c.X < area.Position.X + 10 || c.X > area.End.X - 10 || c.Y < area.Position.Y + 10 || c.Y > area.End.Y - 10) continue;
                bool ok = Flat(c);
                for (int j = 0; j < 8 && ok; j++)
                {
                    float a = j * Mathf.Tau / 8f;
                    ok = Flat(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * k.Alan);
                }
                foreach (var (q, qr) in placed)
                    if (ok && c.DistanceSquaredTo(q) < Mathf.Max(k.Aralik, qr) * Mathf.Max(k.Aralik, qr)) ok = false;
                foreach (var s in o.Shops) if (ok && c.DistanceSquaredTo(s) < (k.Alan + 8f) * (k.Alan + 8f)) ok = false;
                if (ok && y.Yer == "dag_etegi")
                {
                    // Yanı başında yürünemeyen yamaç olsun: küme ona dönük (eşyaların açısı 0 = dağ).
                    for (int j = 0; j < 16 && yon == null; j++)
                    {
                        float a = j * Mathf.Tau / 16f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        if (!Walk(c + d * (k.Alan + 3f)) || !Walk(c + d * (k.Alan + 8f))) yon = a;
                    }
                    ok = yon != null;
                }
                if (!ok) continue;
                placed.Add((c, k.Aralik));
                Merkezler.Add((k.Kod, o.MapId, new Vector3(c.X, Surf(c), c.Y)));

                float rot = rnd.RandfRange(0, Mathf.Tau);
                if (yon.HasValue) rot = yon.Value;
                Kur(k, c, rot, kumeNo);
                kumeNo++;
                made++;
            }
            sayac[k.Kod] = (sayac.TryGetValue(k.Kod, out var n0) ? n0 : 0) + made;
            if (made < y.Adet) GD.Print($"[Küme] {parent.Name}: {k.Kod} ({y.Yer}) {y.Adet} istendi, {made} yer bulundu");

            // Bir kümenin eşyaları (sırayla; eksik model de rastgele sayılarını tüketir).
            void Kur(Kume k, Vector2 c, float rot, int no)
            {
                Vector2 Dir(float a) => new Vector2(Mathf.Cos(a + rot), Mathf.Sin(a + rot));
                float halkaR = 0f;
                // Eşyanın rastgele sayıları: baştaki "ortak_sira" eşya kümenin yer seçtiği sırayı paylaşır (eski Homesteads ile
                // aynı sonuç); gerisinin her biri kendi tohumunu alır, böylece eşya eklemek ya da silmek ötekileri kaydırmaz.
                RandomNumberGenerator er = rnd;

                void Koy(Esya e, Vector2 p, float s, float yaw)
                {
                    string ad = ModelAdi(e, th.Key);
                    var mesh = MeshOf(e);
                    // Yamaçta havada kalmasın: tabanın en alçak noktasına otur.
                    float yy = Surf(p);
                    for (int q = 0; q < 4; q++)
                    {
                        float a = q * Mathf.Pi / 2f + yaw;
                        yy = Mathf.Min(yy, Surf(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * 0.45f));
                    }
                    if (mesh == null) return;
                    var basis = new Basis(Vector3.Up, yaw);
                    if (e.Egik != 0f) basis *= new Basis(Vector3.Right, Mathf.DegToRad(e.Egik));
                    var tr = new Transform3D(basis.Scaled(Vector3.One * s), new Vector3(p.X, yy - s * e.Gomulme, p.Y));
                    bool golge = e.Golge ?? s >= 2.5f;
                    float vis = e.Gorunurluk ?? k.Gorunurluk;
                    var key = (ad + (e.TemaTonu ? "" : "|tonsuz"), no, golge, vis);
                    if (!items.TryGetValue(key, out var list)) items[key] = list = new List<Transform3D>();
                    list.Add(tr);
                    if (e.Alev > 0f) alevler.Add((new Transform3D(Basis.Identity.Scaled(Vector3.One * e.Alev), new Vector3(p.X, yy + 0.05f, p.Y)), no, vis));
                    sb?.AppendLine($"{k.Kod} {ad} {no} {tr.Origin.X:F3} {tr.Origin.Y:F3} {tr.Origin.Z:F3} {tr.Basis.X.X:F4} {tr.Basis.X.Z:F4}");
                }

                float Yaw(Esya e, float aciAbs)
                {
                    float yaw = e.DonusTur switch
                    {
                        "rastgele" => er.RandfRange(0, Mathf.Tau),
                        "yone_gore" => -aciAbs + Mathf.DegToRad(e.Donus),
                        _ => -rot + Mathf.DegToRad(e.Donus),
                    };
                    if (e.Sapma > 0f) yaw += Mathf.DegToRad(er.RandfRange(-e.Sapma, e.Sapma));
                    return yaw;
                }

                for (int ei = 0; ei < k.Esyalar.Count; ei++)
                {
                    var e = k.Esyalar[ei];
                    er = ei < k.OrtakSira ? rnd
                        : new RandomNumberGenerator { Seed = (o.Seed * 104729 + y.Tohum) * 1000003UL + (ulong)no * 7919UL + (ulong)ei * 131UL + 17UL };
                    if (e.Tur == "halka")
                    {
                        // Merkezin çevresinde çember: parça aralığı "parca" m, baştaki "bos_bas" parça (giriş) ve "kirik" olasılıkla
                        // rastgele parçalar boş. Parçanın uzun ekseni (X) çembere teğet: donus {"yone_gore": -90}.
                        float r = (e.Yaricap ?? new Aralik { Min = 3, Max = 3 }).Cek(er);
                        halkaR = r;
                        int seg = Mathf.Max(1, Mathf.RoundToInt(Mathf.Tau * r / e.Parca));
                        for (int i = 0; i < seg; i++)
                        {
                            if (i < e.BosBas || (e.Kirik > 0f && er.Randf() < e.Kirik)) continue;
                            float a = (i + 0.5f) * Mathf.Tau / seg;
                            var p = c + Dir(a) * r;
                            if (e.DuzZemin && !Flat(p)) continue;
                            float s = e.Boy.Cek(er);
                            Koy(e, p, s, Yaw(e, a + rot));
                        }
                        continue;
                    }
                    // Tek eşyanın ya da öbeğin merkezi.
                    Vector2 pc;
                    float aAbs = rot;
                    if (e.Konum.HasValue)
                    {
                        var kv = e.Konum.Value;
                        pc = c + new Vector2(kv.X * Mathf.Cos(rot) - kv.Y * Mathf.Sin(rot), kv.X * Mathf.Sin(rot) + kv.Y * Mathf.Cos(rot));
                        aAbs = Mathf.Atan2(kv.Y, kv.X) + rot;
                    }
                    else if (e.Aci != null || e.Uzaklik != null || e.UzaklikHalka.HasValue)
                    {
                        float a = e.Aci != null ? Mathf.DegToRad(e.Aci.Cek(er)) : 0f;
                        float d = e.UzaklikHalka.HasValue ? halkaR + e.UzaklikHalka.Value : (e.Uzaklik?.Cek(er) ?? 0f);
                        pc = c + Dir(a) * d;
                        aAbs = a + rot;
                    }
                    else pc = c;
                    if (e.Tur == "obek")
                    {
                        int adet = e.AdetMin == e.AdetMax ? e.AdetMin : er.RandiRange(e.AdetMin, e.AdetMax);
                        for (int i = 0; i < adet; i++)
                        {
                            var p = pc + new Vector2(er.RandfRange(-e.Yayilma, e.Yayilma), er.RandfRange(-e.Yayilma, e.Yayilma));
                            float s = e.Boy.Cek(er);
                            Koy(e, p, s, Yaw(e, aAbs));
                        }
                        continue;
                    }
                    var pp = pc;
                    if (e.KonumSapma > 0f) pp += new Vector2(er.RandfRange(-e.KonumSapma, e.KonumSapma), er.RandfRange(-e.KonumSapma, e.KonumSapma));
                    if (e.DuzZemin && !Flat(pp)) continue;
                    float ss = e.Boy.Cek(er);
                    Koy(e, pp, ss, Yaw(e, aAbs));
                }
            }
        }

        if (sb != null) System.IO.File.AppendAllText(dokum, sb.ToString());
        if (items.Count == 0) return;

        var root = new Node3D { Name = "Kumeler" };
        parent.AddChild(root);
        int ornek = 0;
        long ucgen = 0;
        var tint = th.DecorTint;
        foreach (var kv in items)
        {
            var (anahtar, no, golge, vis) = kv.Key;
            bool tonsuz = anahtar.EndsWith("|tonsuz");
            string model = tonsuz ? anahtar[..^7] : anahtar;
            var mesh = meshes[model];
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = mesh,
                InstanceCount = kv.Value.Count,
            };
            var col = tonsuz ? Colors.White : tint;
            for (int i = 0; i < kv.Value.Count; i++)
            {
                mm.SetInstanceTransform(i, kv.Value[i]);
                mm.SetInstanceColor(i, col);
            }
            var mmi = new MultiMeshInstance3D
            {
                Name = $"{model}_{no}{(golge ? "_golge" : "")}",
                Multimesh = mm,
                VisibilityRangeEndMargin = 10f,
            };
            // Grafik kademesi (GraphicsQuality): mesafe × kademe oranı; Pil'de yalnız büyükler (gölge düşürenler),
            // gölge yalnız Yüksek'te.
            GraphicsQuality.KumeKaydet(mmi, vis, golge);
            if (golge && !AgacMi(model)) KameraEngel.Izle(mmi);
            root.AddChild(mmi);
            ornek += kv.Value.Count;
            ucgen += Ucgen(mesh) * kv.Value.Count;
        }
        foreach (var (x, no, vis) in alevler)
        {
            var mi = new MeshInstance3D { Name = $"Alev_{no}", Mesh = JungleDekor.Alev(), Transform = x, VisibilityRangeEndMargin = 10f };
            GraphicsQuality.KumeKaydet(mi, vis, true);
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            root.AddChild(mi);
            YapayIsik.Fener(root, x.Origin + Vector3.Up * 0.9f, 1.3f);
        }
        YapayIsik.Haleler(root, "AtesHale", alevler.ConvertAll(a => a.x.Origin + Vector3.Up * 0.7f), 1.5f);
        Ozet[o.MapId] = (kumeNo, items.Count, ornek, ucgen);
        var parts = new List<string>();
        foreach (var (kod, n) in sayac) parts.Add($"{kod} {n}");
        GD.Print($"[Küme] {parent.Name} ({th.Key}): {string.Join(", ", parts)} | {kumeNo} küme, {items.Count} MultiMesh, {ornek} nesne, {ucgen} üçgen (haritanın tamamı)");
    }
}
