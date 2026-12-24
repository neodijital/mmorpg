// Cüsse (0.176.0, Yavuz 23.12.2026): Savaşçı diğer sınıflardan iri görünür: geniş omuz ve göğüs, kalın kol, boyun ve bacak,
// biraz daha uzun boy. Yalnız görüntüdür: çarpışma, menzil, hız ve bütün değerler sunucuda aynı kalır.
//
// Modeller değişmez. Genişletme derinin kemiğe bağlandığı yerde (Skin bind pozu) yapılır: her kemiğe bağlı köşeler o kemiğin
// ekseninden dışarı açılır. Gövde ve giyilen bütün zırhlar aynı kemiklere bağlı olduğundan hepsi aynı oranda genişler, zırh
// gövdeden ayrılmaz; animasyonlar olduğu gibi oynar. Baş büyümez (küçük kalan baş gövdeyi daha iri gösterir, kask da oturur).

using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    /// Savaşçının boy çarpanı (bütün model).
    const float CusseBoy = 1.05f;
    /// Omuz ekleminin gövdeden uzaklığının çarpanı.
    const float CusseOmuz = 1.16f;

    /// Kemik (Norm adı) → en, derinlik ve kemik boyunca çarpan.
    static readonly Dictionary<string, Vector3> CusseKemik = new Dictionary<string, Vector3>
    {
        { "hips", new Vector3(1.08f, 1.08f, 1f) },
        { "spine02", new Vector3(1.09f, 1.08f, 1f) }, // Meshy iskeletinde bel
        { "spine01", new Vector3(1.15f, 1.11f, 1f) },
        { "spine", new Vector3(1.20f, 1.15f, 1f) },   // göğüs
        { "neck", new Vector3(1.16f, 1.14f, 1f) },
        { "leftshoulder", new Vector3(1.15f, 1.15f, CusseOmuz) }, { "rightshoulder", new Vector3(1.15f, 1.15f, CusseOmuz) },
        { "leftarm", new Vector3(1.22f, 1.22f, 1f) }, { "rightarm", new Vector3(1.22f, 1.22f, 1f) },
        { "leftforearm", new Vector3(1.18f, 1.18f, 1f) }, { "rightforearm", new Vector3(1.18f, 1.18f, 1f) },
        { "lefthand", new Vector3(1.06f, 1.06f, 1.06f) }, { "righthand", new Vector3(1.06f, 1.06f, 1.06f) },
        { "leftupleg", new Vector3(1.14f, 1.14f, 1f) }, { "rightupleg", new Vector3(1.14f, 1.14f, 1f) },
        { "leftleg", new Vector3(1.13f, 1.13f, 1f) }, { "rightleg", new Vector3(1.13f, 1.13f, 1f) },
        { "leftfoot", new Vector3(1.06f, 1.06f, 1f) }, { "rightfoot", new Vector3(1.06f, 1.06f, 1f) },
    };

    /// Karşılaştırma için (--cusse-yok): Savaşçı eski yapısında kalır.
    public static bool DevCusseKapali;

    /// Kemik adı (Norm) → kemik uzayında genişletme. Savaşçı değilse null.
    Dictionary<string, Transform3D> _cusse;
    static readonly ConcurrentDictionary<(ulong skin, Faction irk), (Skin asil, Skin genis)> CusseSkin = new();

    bool Cusseli => !_builtIn && Class == CharacterClass.ClassWarrior && !DevCusseKapali;

    /// Kemiklerin genişletme dönüşümlerini iskeletin dinlenme pozundan çıkarır.
    void CusseKur(Skeleton3D sk)
    {
        _cusse = null;
        if (sk == null || !Cusseli) return;
        _cusse = new Dictionary<string, Transform3D>();
        for (int b = 0; b < sk.GetBoneCount(); b++)
        {
            string ad = Norm(sk.GetBoneName(b));
            if (!CusseKemik.TryGetValue(ad, out var k)) continue;
            var rest = sk.GetBoneGlobalRest(b);
            var ters = rest.Basis.Inverse();
            // Kemiğin ekseni: Meshy iskeletinde kemik kendi +Y'si boyunca uzanır.
            var boy = Vector3.Up;
            // En: karakterin sağı-solu (kollar yana uzansa da eksene dik kalan kısmı; dik kısım yoksa yukarı).
            var en = ters * Vector3.Right;
            en -= boy * en.Dot(boy);
            if (en.LengthSquared() < 0.05f * (ters * Vector3.Right).LengthSquared())
            {
                en = ters * Vector3.Up;
                en -= boy * en.Dot(boy);
            }
            en = en.Normalized();
            var eksen = new Basis(en, boy, en.Cross(boy));
            _cusse[ad] = new Transform3D(eksen * Basis.FromScale(new Vector3(k.X, k.Z, k.Y)) * eksen.Transposed(), Vector3.Zero);
        }
    }

    Transform3D CusseOf(string kemik) =>
        _cusse != null && _cusse.TryGetValue(Norm(kemik ?? ""), out var t) ? t : Transform3D.Identity;

    /// Deriye bağlı mesh'i genişletir. ortak: Skin model dosyasından gelir, aynı dosyanın bütün kopyaları tek geniş Skin'i
    /// paylaşır; değilse Skin bu mesh'e özeldir, yerinde değişir.
    void CusseUygula(MeshInstance3D mi, bool ortak)
    {
        if (_cusse == null || mi?.Skin == null) return;
        var skin = mi.Skin;
        if (ortak)
        {
            var anahtar = (skin.GetInstanceId(), Race);
            if (CusseSkin.TryGetValue(anahtar, out var c)) { mi.Skin = c.genis; return; }
            var asil = skin;
            skin = (Skin)asil.Duplicate();
            CusseSkin[anahtar] = (asil, skin);
            mi.Skin = skin;
        }
        for (int i = 0; i < skin.GetBindCount(); i++)
        {
            string ad = skin.GetBindName(i);
            int b = skin.GetBindBone(i);
            if (string.IsNullOrEmpty(ad) && b >= 0) ad = _gearSkel.GetBoneName(b);
            skin.SetBindPose(i, CusseOf(ad) * skin.GetBindPose(i));
        }
    }

    /// Omuz eklemlerini dışa açar. Konum izleri her karede yazıldığından iskelet katmanıyla yapılır.
    partial class OmuzAc : SkeletonModifier3D
    {
        int _sol, _sag;

        public static void Kur(Skeleton3D sk)
        {
            int sol = sk.FindBone("LeftArm"), sag = sk.FindBone("RightArm");
            if (sol < 0 || sag < 0) return;
            sk.AddChild(new OmuzAc { Name = "OmuzAc", _sol = sol, _sag = sag });
        }

        public override void _ProcessModificationWithDelta(double delta)
        {
            var sk = GetSkeleton();
            if (sk == null) return;
            sk.SetBonePosePosition(_sol, sk.GetBonePosePosition(_sol) * CusseOmuz);
            sk.SetBonePosePosition(_sag, sk.GetBonePosePosition(_sag) * CusseOmuz);
        }
    }
}
