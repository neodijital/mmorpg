// Kameranın önüne giren büyük süsler (kütük, kaya, harabe): alçak arka kamerada karakteri tümüyle kapatıyorlardı.
// Kamera ile karakter arasına biri girince CameraRig karaktere yaklaşır. Süslerin fizik gövdesi yok; bu yüzden
// önce kutusu, sonra gerçek üçgenleri (Mesh.GenerateTriangleMesh, örnekler ortak kullanır) ışınla denenir.
// Ağaçlar bilerek dışarıda: ince gövdeler sürekli geçer, kamera ileri geri oynardı. Hazır kale ve düello arenası
// (0.149.0) tek tek parçalarıyla izlenir; kalenin kendi ağaçları gövdeyle bir ve kalın olduğundan içeride.

using System.Collections.Generic;
using Godot;

public static class KameraEngel
{
    const float EnAzBoy = 1.2f;      // bundan alçak süs karakteri kapatmaz

    sealed class Ornek
    {
        public Grup Grup;
        public int Bakildi;          // son hangi sorguda denendi (birkaç karede birden durabilir)
        public Vector3 Merkez;
        public float Yaricap;
        public Transform3D Ters;     // dünya → model
    }

    sealed class Grup
    {
        public Aabb Kutu;            // model uzayında
        public TriangleMesh Ucgenler;
        public List<Ornek> Ornekler = new();
    }

    static readonly Dictionary<ulong, Grup> _gruplar = new();

    /// Süs grubunu, sahneye girince ekler, sahneden çıkınca siler (harita değişimi).
    public static void Izle(MultiMeshInstance3D mmi)
    {
        ulong id = mmi.GetInstanceId();
        mmi.TreeEntered += () => Ekle(id, mmi);
        mmi.TreeExiting += () => { if (_gruplar.Remove(id)) _izgaraEski = true; };
    }

    const float Hucre = 12f;     // büyük modeller bu boyda karelere bölünür (m): uzaktaki duvar ucuza elenir

    sealed class Is { public ulong Id; public bool Iptal; public List<Grup> Sonuc; }
    static readonly System.Collections.Concurrent.ConcurrentQueue<Is> _biten = new();
    static readonly Dictionary<ulong, List<Grup>> _parcalar = new();

    /// Büyük tek model (kale parçası, arena). zeminY: tümü bu dünya yüksekliğinin altında kalan üçgenler (sokak, çim) atılır:
    /// kamerayı kapatmazlar, aramayı ve belleği büyütürler. Üçgen ağacı arka planda kurulur; bitene kadar engel sayılmaz.
    public static void Izle(MeshInstance3D mi, float zeminY)
    {
        var i = new Is { Id = mi.GetInstanceId() };
        void Basla()
        {
            var t = mi.GlobalTransform;
            // Mesh.GetFaces kendi üçgen ağacını da kurar (kalede 0,7 sn); yalnız köşeler alınır.
            var yuzeyler = new List<(Vector3[] kose, int[] sira)>();
            for (int y = 0; y < mi.Mesh.GetSurfaceCount(); y++)
            {
                var d = mi.Mesh.SurfaceGetArrays(y);
                yuzeyler.Add((d[(int)Mesh.ArrayType.Vertex].AsVector3Array(), d[(int)Mesh.ArrayType.Index].AsInt32Array()));
            }
            System.Threading.Tasks.Task.Run(() =>
            {
                try { i.Sonuc = Bol(yuzeyler, t, zeminY); _biten.Enqueue(i); }
                catch (System.Exception e) { GD.PushError($"[KameraEngel] {e.Message}"); }
            });
        }
        if (mi.IsInsideTree()) Basla(); else mi.TreeEntered += Basla;
        mi.TreeExiting += () => { i.Iptal = true; if (_parcalar.Remove(i.Id)) _izgaraEski = true; };
    }

    /// Üçgenleri dünya uzayında karelere dağıtır; her kare kendi kutusu ve üçgen ağacıyla ayrı bir grup olur.
    static List<Grup> Bol(List<(Vector3[] kose, int[] sira)> yuzeyler, Transform3D t, float zeminY)
    {
        var kareler = new Dictionary<(int, int), List<Vector3>>();
        foreach (var (kose, sira) in yuzeyler)
        for (int i = 0, n = sira.Length > 0 ? sira.Length : kose.Length; i + 2 < n; i += 3)
        {
            Vector3 V(int k) => t * kose[sira.Length > 0 ? sira[k] : k];
            Vector3 a = V(i), b = V(i + 1), c = V(i + 2);
            if (a.Y < zeminY && b.Y < zeminY && c.Y < zeminY) continue;
            var k = (Mathf.FloorToInt((a.X + b.X + c.X) / 3f / Hucre), Mathf.FloorToInt((a.Z + b.Z + c.Z) / 3f / Hucre));
            if (!kareler.TryGetValue(k, out var l)) kareler[k] = l = new List<Vector3>();
            l.Add(a); l.Add(b); l.Add(c);
        }
        var sonuc = new List<Grup>();
        foreach (var l in kareler.Values)
        {
            var kutu = new Aabb(l[0], Vector3.Zero);
            foreach (var v in l) kutu = kutu.Expand(v);
            var g = new Grup { Kutu = kutu.Grow(0.01f), Ucgenler = new TriangleMesh() };
            if (!g.Ucgenler.CreateFromFaces(l.ToArray())) continue;
            g.Ornekler.Add(new Ornek { Merkez = kutu.GetCenter(), Yaricap = kutu.Size.Length() * 0.5f, Ters = Transform3D.Identity });
            sonuc.Add(g);
        }
        return sonuc;
    }

    static void Ekle(ulong id, MultiMeshInstance3D mmi)
    {
        var mm = mmi.Multimesh;
        if (mm?.Mesh == null) return;
        var g = new Grup { Kutu = mm.Mesh.GetAabb() };
        var kok = mmi.GlobalTransform;
        for (int i = 0; i < mm.InstanceCount; i++)
        {
            var t = kok * mm.GetInstanceTransform(i);
            if ((t * g.Kutu).Size.Y < EnAzBoy) continue;
            float olcek = Mathf.Max(t.Basis.X.Length(), Mathf.Max(t.Basis.Y.Length(), t.Basis.Z.Length()));
            g.Ornekler.Add(new Ornek
            {
                Merkez = t * g.Kutu.GetCenter(),
                Yaricap = g.Kutu.Size.Length() * 0.5f * olcek,
                Ters = t.AffineInverse(),
            });
        }
        if (g.Ornekler.Count == 0) return;
        // Üçgenler şimdi, yükleme ekranının arkasında hazırlanır; oyun sırasında takılma olmaz.
        g.Ucgenler = mm.Mesh.GenerateTriangleMesh();
        if (g.Ucgenler != null) { _gruplar[id] = g; _izgaraEski = true; }
    }

    const float YanPay = 0.9f, DikPay = 0.5f;   // kameranın çevresinde boş kalması gereken yer (m)
    static readonly Vector3[] _uclar = new Vector3[5];

    /// bas → son (kamera) doğrusunda ilk engelin uzaklığı; engel yoksa doğrunun boyu. Yalnız ortadaki doğruya bakmak
    /// yetmez: kameranın hemen yanındaki kütük de ekranın yarısını kapatır, bu yüzden çevresine dört doğru daha.
    public static float Uzaklik(Vector3 bas, Vector3 son, float pay = 1f)
    {
        float boy = bas.DistanceTo(son), en = boy;
#if DEV_ARACLARI
        if (Kapali) return boy;
#endif
        var orta = (bas + son) * 0.5f;
        var yan = (son - bas).Cross(Vector3.Up).Normalized();
        var dik = yan.Cross(son - bas).Normalized();
        _uclar[0] = son;
        _uclar[1] = son + yan * (YanPay * pay);
        _uclar[2] = son - yan * (YanPay * pay);
        _uclar[3] = son + dik * (DikPay * pay);
        _uclar[4] = son - dik * (DikPay * pay);
        Tara(bas, son, orta, boy, 5, YanPay, ref en);
        return en;
    }

    /// İki nokta arasında süs ya da duvar var mı (tek doğru; ad etiketleri, EkranYazisi.cs).
    public static bool Gorunur(Vector3 bas, Vector3 son)
    {
        float boy = bas.DistanceTo(son), en = boy;
        _uclar[0] = son;
        Tara(bas, son, (bas + son) * 0.5f, boy, 1, 0f, ref en);
        return en >= boy;
    }

    static void Tara(Vector3 bas, Vector3 son, Vector3 orta, float boy, int uc, float pay, ref float en)
    {
        while (_biten.TryDequeue(out var i))
            if (!i.Iptal) { _parcalar[i.Id] = i.Sonuc; _izgaraEski = true; }
        if (_izgaraEski) IzgaraKur();
        _sorgu++;
        // Doğrunun geçtiği kareler; süs, değdiği her karede kayıtlı.
        int x0 = Kare(Mathf.Min(bas.X, son.X) - pay), x1 = Kare(Mathf.Max(bas.X, son.X) + pay);
        int z0 = Kare(Mathf.Min(bas.Z, son.Z) - pay), z1 = Kare(Mathf.Max(bas.Z, son.Z) + pay);
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                if (_izgara.TryGetValue((x, z), out var l))
                    foreach (var o in l) Bak(o, bas, orta, boy, uc, ref en);
    }

    const float KareBoy = 16f;
    static readonly Dictionary<(int, int), List<Ornek>> _izgara = new();
    static bool _izgaraEski;
    static int _sorgu;

    static int Kare(float v) => Mathf.FloorToInt(v / KareBoy);

    /// Binlerce süsü her karede tek tek denememek için; yalnız harita kurulunca ya da boşalınca yeniden kurulur.
    static void IzgaraKur()
    {
        _izgaraEski = false;
        _izgara.Clear();
        foreach (var g in _gruplar.Values) Koy(g);
        foreach (var l in _parcalar.Values) foreach (var g in l) Koy(g);

        static void Koy(Grup g)
        {
            foreach (var o in g.Ornekler)
                for (int x = Kare(o.Merkez.X - o.Yaricap); x <= Kare(o.Merkez.X + o.Yaricap); x++)
                    for (int z = Kare(o.Merkez.Z - o.Yaricap); z <= Kare(o.Merkez.Z + o.Yaricap); z++)
                    {
                        if (!_izgara.TryGetValue((x, z), out var l)) _izgara[(x, z)] = l = new List<Ornek>();
                        o.Grup = g;
                        l.Add(o);
                    }
        }
    }

    static void Bak(Ornek o, Vector3 bas, Vector3 orta, float boy, int uc, ref float en)
    {
        if (o.Bakildi == _sorgu) return;
        o.Bakildi = _sorgu;
#if DEV_ARACLARI
        Sayi++;
#endif
        float r = o.Yaricap + boy * 0.5f + YanPay;
        if (o.Merkez.DistanceSquaredTo(orta) > r * r) return;
        var g = o.Grup;
        var a = o.Ters * bas;
        for (int u = 0; u < uc; u++)
        {
            var b = o.Ters * _uclar[u];
            if (!g.Kutu.IntersectsSegment(a, b)) continue;
#if DEV_ARACLARI
            Cagri++;
#endif
            var sonuc = g.Ucgenler.IntersectSegment(a, b);
            if (sonuc.Count == 0) continue;
            // Oran ölçekten bağımsız: aynı doğru üzerinde.
            float t = a.DistanceTo(sonuc["position"].AsVector3()) / Mathf.Max(a.DistanceTo(b), 1e-5f);
            en = Mathf.Min(en, t * boy);
        }
    }

#if DEV_ARACLARI
    /// Deneme için: önce/sonra karşılaştırması.
    public static bool Kapali;
    public static int Sayi, Cagri;

    /// Deneme için: izlenen süslerin merkez ve yarıçapları.
    public static IEnumerable<(Vector3 merkez, float yaricap)> Hepsi()
    {
        foreach (var g in _gruplar.Values)
            foreach (var o in g.Ornekler) yield return (o.Merkez, o.Yaricap);
    }
#endif
}
