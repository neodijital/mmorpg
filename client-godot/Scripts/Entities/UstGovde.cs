// Üst gövde katmanı (vuruş hissi, 0.143.0): karakter yürürken saldırı ve skill klibini yalnız belden yukarısı oynar,
// bacaklar yürümeye devam eder; darbe alınca gövde vuruşun geldiği yönden kısa süre savrulur.
// AnimationPlayer'ın yazdığı pozun üstüne iskelet güncellenirken uygulanır. Boştayken kapalıdır (Active = false).

using System.Collections.Generic;
using Godot;

public partial class UstGovde : SkeletonModifier3D
{
    const string Kok = "Spine02", Kalca = "Hips";   // Meshy iskeleti: belin ilk kemiği ve kalça
    const float AzamiDonme = 1.1f;                  // klibin kalça dönüşünden bele geçen pay (radyan): bel burulmasın
    const float SarsSuresi = 0.32f;

    /// Klip başına kemik → dönüş izi. Klipler oyun boyunca durur (CharacterView önbellekleri).
    static readonly Dictionary<ulong, int[]> Izler = new();

    int[] _kemikler;
    int _kalca = -1;
    Animation _klip;
    int[] _iz;
    double _an;
    float _agirlik, _hedef;
    Vector3 _sarsEksen;
    float _sarsGuc;
    double _sarsT = -1;

    /// Klibin oynama hızı (vuruş duraksamasında neredeyse 0).
    public float Hiz = 1f;

    /// İskelette katman kurar; bel kemiği tanınmıyorsa (eski Quaternius modelleri) null.
    public static UstGovde Kur(Skeleton3D sk)
    {
        if (sk == null || sk.FindBone(Kok) < 0) return null;
        var u = new UstGovde { Name = "UstGovde", _kalca = sk.FindBone(Kalca), Active = false };
        var liste = new List<int>();
        void Ekle(int b)
        {
            liste.Add(b);
            foreach (int c in sk.GetBoneChildren(b)) Ekle(c);
        }
        Ekle(sk.FindBone(Kok));
        u._kemikler = liste.ToArray();
        sk.AddChild(u);
        return u;
    }

    /// Klibi "an" saniyesinden başlatır. aninda: gövde zaten bu klibin pozunda (ayaktayken başlamış saldırı yürüyüşe dönüyor).
    public void Basla(Animation klip, double an, float hiz, bool aninda)
    {
        _klip = klip;
        _iz = IzBul(GetSkeleton(), klip);
        _an = an;
        Hiz = hiz;
        _hedef = 1f;
        if (aninda) _agirlik = 1f;
        Active = true;
    }

    public void Bitir() => _hedef = 0f;

    /// Gövdeyi "yon"e (iskelet uzayında, darbenin gittiği yön) doğru kısa süre savurur.
    public void Sars(Vector3 yon, float guc)
    {
        yon.Y = 0;
        if (yon.LengthSquared() < 1e-6f) return;
        _sarsEksen = Vector3.Up.Cross(yon.Normalized());
        _sarsGuc = guc;
        _sarsT = 0;
        Active = true;
    }

    static int[] IzBul(Skeleton3D sk, Animation a)
    {
        ulong id = a.GetInstanceId();
        if (Izler.TryGetValue(id, out var iz)) return iz;
        iz = new int[sk.GetBoneCount()];
        System.Array.Fill(iz, -1);
        for (int t = 0; t < a.GetTrackCount(); t++)
        {
            if (a.TrackGetType(t) != Animation.TrackType.Rotation3D) continue;
            var yol = a.TrackGetPath(t);
            int b = yol.GetSubNameCount() > 0 ? sk.FindBone(yol.GetSubName(0)) : -1;
            if (b >= 0) iz[b] = t;
        }
        return Izler[id] = iz;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var sk = GetSkeleton();
        if (sk == null) return;
        _agirlik = Mathf.MoveToward(_agirlik, _hedef, (float)delta / (_hedef > 0 ? 0.08f : 0.22f));
        if (_klip != null && _agirlik > 0f)
        {
            _an = System.Math.Min(_an + delta * Hiz, _klip.Length);
            float w = _agirlik * _agirlik * (3f - 2f * _agirlik);
            foreach (int b in _kemikler)
            {
                if (_iz[b] < 0) continue;
                var q = _klip.RotationTrackInterpolate(_iz[b], _an).Normalized();
                // Kılıç savrulurken kalça da döner; bacaklar yürüyüşte kaldığı için o dönüşü bel üstlenir.
                if (b == _kemikler[0] && _kalca >= 0 && _iz[_kalca] >= 0)
                {
                    var fark = (sk.GetBonePoseRotation(_kalca).Normalized().Inverse() * _klip.RotationTrackInterpolate(_iz[_kalca], _an).Normalized()).Normalized();
                    float aci = Quaternion.Identity.AngleTo(fark);
                    if (aci > AzamiDonme) fark = Quaternion.Identity.Slerp(fark, AzamiDonme / aci);
                    q = (fark * q).Normalized();
                }
                sk.SetBonePoseRotation(b, sk.GetBonePoseRotation(b).Normalized().Slerp(q, w));
            }
        }
        if (_sarsT >= 0)
        {
            _sarsT += delta;
            float a = (float)_sarsT / SarsSuresi;
            if (a >= 1f) _sarsT = -1;
            else
            {
                // Hızla savrulur, yavaşça toparlanır.
                float g = a < 0.2f ? a / 0.2f : Mathf.Pow(1f - (a - 0.2f) / 0.8f, 2f);
                int bel = _kemikler[0], ust = sk.GetBoneParent(bel);
                var ub = ust >= 0 ? sk.GetBoneGlobalPose(ust).Basis.GetRotationQuaternion() : Quaternion.Identity;
                var don = new Quaternion(_sarsEksen, _sarsGuc * g);
                sk.SetBonePoseRotation(bel, (ub.Inverse() * don * ub * sk.GetBonePoseRotation(bel)).Normalized());
            }
        }
        if (_sarsT < 0 && _agirlik <= 0f && _hedef <= 0f) { _klip = null; Active = false; }
    }
}
