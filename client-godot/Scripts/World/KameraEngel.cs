// Kameranın önüne giren büyük süsler (kütük, kaya, harabe): alçak arka kamerada karakteri tümüyle kapatıyorlardı.
// Kamera ile karakter arasına biri girince CameraRig karaktere yaklaşır. Süslerin fizik gövdesi yok; bu yüzden
// önce kutusu, sonra gerçek üçgenleri (Mesh.GenerateTriangleMesh, örnekler ortak kullanır) ışınla denenir.
// Ağaçlar bilerek dışarıda: ince gövdeler sürekli geçer, kamera ileri geri oynardı.

using System.Collections.Generic;
using Godot;

public static class KameraEngel
{
    const float EnAzBoy = 1.2f;      // bundan alçak süs karakteri kapatmaz

    struct Ornek
    {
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
        mmi.TreeExiting += () => _gruplar.Remove(id);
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
        if (g.Ucgenler != null) _gruplar[id] = g;
    }

    const float YanPay = 0.9f, DikPay = 0.5f;   // kameranın çevresinde boş kalması gereken yer (m)
    static readonly Vector3[] _uclar = new Vector3[5];

    /// bas → son (kamera) doğrusunda ilk engelin uzaklığı; engel yoksa doğrunun boyu. Yalnız ortadaki doğruya bakmak
    /// yetmez: kameranın hemen yanındaki kütük de ekranın yarısını kapatır, bu yüzden çevresine dört doğru daha.
    public static float Uzaklik(Vector3 bas, Vector3 son, float pay = 1f)
    {
        float boy = bas.DistanceTo(son), en = boy;
        var orta = (bas + son) * 0.5f;
        var yan = (son - bas).Cross(Vector3.Up).Normalized();
        var dik = yan.Cross(son - bas).Normalized();
        _uclar[0] = son;
        _uclar[1] = son + yan * (YanPay * pay);
        _uclar[2] = son - yan * (YanPay * pay);
        _uclar[3] = son + dik * (DikPay * pay);
        _uclar[4] = son - dik * (DikPay * pay);
        foreach (var g in _gruplar.Values)
            foreach (var o in g.Ornekler)
            {
                float r = o.Yaricap + boy * 0.5f + YanPay;
                if (o.Merkez.DistanceSquaredTo(orta) > r * r) continue;
                var a = o.Ters * bas;
                foreach (var uc in _uclar)
                {
                    var b = o.Ters * uc;
                    if (!g.Kutu.IntersectsSegment(a, b)) continue;
                    var sonuc = g.Ucgenler.IntersectSegment(a, b);
                    if (sonuc.Count == 0) continue;
                    // Oran ölçekten bağımsız: aynı doğru üzerinde.
                    float t = a.DistanceTo(sonuc["position"].AsVector3()) / Mathf.Max(a.DistanceTo(b), 1e-5f);
                    en = Mathf.Min(en, t * boy);
                }
            }
        return en;
    }

#if DEV_ARACLARI
    /// Deneme için: izlenen süslerin merkez ve yarıçapları.
    public static IEnumerable<(Vector3 merkez, float yaricap)> Hepsi()
    {
        foreach (var g in _gruplar.Values)
            foreach (var o in g.Ornekler) yield return (o.Merkez, o.Yaricap);
    }
#endif
}
