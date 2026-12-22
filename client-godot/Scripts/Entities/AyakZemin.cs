// Yürüyüş katmanı (0.146.0, Yavuz 22.12.2026): oynayan klibin üstüne iskelet güncellenirken eklenir, yalnız görseldir.
//   - Ayaklar yamaca oturur: her ayağın altındaki arazi yüksekliğine göre bacak iki kemikli çözümle (kalça-diz-bilek)
//     uzar ya da bükülür, taban eğime yatar, kalça alçaktaki ayağa yetişecek kadar iner.
//   - Dönüş yumuşar: karakterin yönü (LocalPlayer, RemoteEntity) anında değişir, gövde kısa sürede yetişir ve dönerken içe
//     yatar; dururken dönünce ayaklar sırayla kalkar.
//   - Koşudan duruşta öne basan ayak yerde kilitlenir; bekleme pozuna ayaklar sürünerek değil birer adımla geçer.
//   - Kalkışta gövde öne, duruşta hafif geriye yatar.
// Ölen karakter yamacın eğimine yatar. Binekte kapalıdır (RidePose). Eski Quaternius iskeletinde yoktur.

using Godot;

public partial class AyakZemin : SkeletonModifier3D
{
    const float AzamiFark = 0.45f;       // ayak ile karakterin bastığı yer arasındaki en çok yükseklik farkı (m)
    static readonly Vector3 TabanOrta = new(0, 0.07f, 0);   // ayak kemiğinin ucuna (parmaklara) doğru, iskelet uzayı
    const float DonusHizi = 12f;         // gövdenin en çok dönme hızı (radyan/sn)

    /// Bir bacağın kemikleri, dinlenme pozundaki bilek ve parmak ucu yüksekliği (iskelet uzayı).
    struct Bacak { public int Ust, Alt, Ayak, Uc; public float Bilek, UcYer; }

    int _kalca;
    int[] _govde;                // ölünce yere yatan başlıca kemikler
    readonly Bacak[] _bacak = new Bacak[2];
    readonly float[] _fark = new float[2];
    float _inis;                 // kalçanın inişi (dünya, m; ≤ 0)
    float _yon, _yonHiz;         // gövdenin gösterilen yönü ve dönme hızı
    bool _hazir;
    float _yavas;                // geriden gelen hız: hızlanma ve yavaşlama eğimi bundan
    float _one, _yan;            // öne ve yana yatma (radyan)
    float _adim;                 // yerinde dönerken adım evresi
    float _adimGuc;
    Vector3 _olumNormal = Vector3.Up;

    // Ayak kilidi (0.160.0): ayak dünyada bir yere bağlanır, sonra klipteki yerine bir adımla ya da hızla döner.
    enum Kilit { Yok, Bekler, Bagli, Adim, Birak }
    readonly Kilit[] _kilit = new Kilit[2];
    readonly Vector3[] _kilitYer = new Vector3[2];
    readonly float[] _kilitSure = new float[2];
    readonly float[] _ucIndir = new float[2];   // duruşta arkadaki ayağın ucu yere değsin (m)
    const float AdimSuresi = 0.26f;      // duruştan beklemeye geçerken bir ayağın adımı (sn)
    const float KilitUzak = 0.5f;        // klipteki yerinden bu kadar uzaklaşan ayak bırakılır (m)

    /// Bu ayak (0 sol, 1 sağ) yere bastığı anda olduğu yerde kalsın.
    public void Kilitle(int ayak)
    {
        _kilit[ayak] = Kilit.Bekler;
        _kilit[1 - ayak] = Kilit.Yok;
    }

    /// Kilidi adım atarak bırak: önce arkadaki ayak, sonra kilitli olan.
    public void AdimlaBirak()
    {
        for (int i = 0; i < 2; i++)
        {
            bool bagli = _kilit[i] == Kilit.Bagli;
            if (!bagli) _kilitYer[i] = new Vector3(float.NaN, 0, 0);   // bir sonraki karede klipteki yerinden
            _kilit[i] = Kilit.Adim;
            _kilitSure[i] = bagli ? -AdimSuresi * 0.8f : 0f;
        }
    }

    /// Kilidi hemen bırak (yeniden koştu, saldırdı).
    public void KilitBirak()
    {
        for (int i = 0; i < 2; i++)
        {
            if (_kilit[i] is Kilit.Yok or Kilit.Birak) continue;
            bool bos = _kilit[i] == Kilit.Bekler || float.IsNaN(_kilitYer[i].X);
            _kilit[i] = bos ? Kilit.Yok : Kilit.Birak;
            _kilitSure[i] = 0f;
        }
    }

    /// Klipteki ayak yerini (iskelet uzayı) kilide göre kaydırır; adımda kalkış yüksekliğini (m) verir.
    float KilitUygula(int i, in Transform3D g, ref Vector3 yerel, float basiyor, float dt)
    {
        if (_kilit[i] == Kilit.Yok) return 0f;
        var klip = g * yerel;
        if (_kilit[i] == Kilit.Bekler)
        {
            if (basiyor < 0.9f) return 0f;
            _kilit[i] = Kilit.Bagli;
            _kilitYer[i] = klip;
        }
        else if (float.IsNaN(_kilitYer[i].X)) _kilitYer[i] = klip;
        var fark = _kilitYer[i] - klip;
        fark.Y = 0;
        float kat = 1f, kalk = 0f;
        if (_kilit[i] == Kilit.Bagli && fark.LengthSquared() > KilitUzak * KilitUzak)
        {
            _kilit[i] = Kilit.Birak;
            _kilitSure[i] = 0f;
        }
        else if (_kilit[i] is Kilit.Adim or Kilit.Birak)
        {
            _kilitSure[i] += dt;
            bool adim = _kilit[i] == Kilit.Adim;
            float s = Mathf.Clamp(_kilitSure[i] / (adim ? AdimSuresi : 0.12f), 0f, 1f);
            kat = 1f - Mathf.SmoothStep(0f, 1f, s);
            if (adim) kalk = Mathf.Sin(s * Mathf.Pi) * Mathf.Min(0.09f, fark.Length() * 0.4f);
            if (s >= 1f) _kilit[i] = Kilit.Yok;
        }
        fark = fark.LimitLength(KilitUzak);
        yerel = g.AffineInverse() * (klip + fark * kat);
        return kalk;
    }

    /// CharacterView her karede yazar.
    public float Hiz;            // yatay hız (m/sn)
    public bool Olu, Eylemde;
    public float OneEk;          // kalkışta öne yatma (radyan, CharacterView.Kosu.cs)
    /// Ayak yerleri buraya yazılır (temas gölgesi).
    public TemasGolgesi Golge;

    /// Geliştirici denemesi: arazi yerine kullanılacak yükseklik.
    public static System.Func<float, float, float> DevZemin;
    /// Karşılaştırma için: katman hiç uygulanmaz.
    public static bool DevKapali;
    public static float Yukseklik(float x, float z) => DevZemin?.Invoke(x, z) ?? WorldBuilder.GroundHeight(x, z);

    public static AyakZemin Kur(Skeleton3D sk)
    {
        if (sk == null) return null;
        var a = new AyakZemin { Name = "AyakZemin", _kalca = sk.FindBone("Hips") };
        for (int i = 0; i < 2; i++)
        {
            string t = i == 0 ? "Left" : "Right";
            var b = new Bacak { Ust = sk.FindBone(t + "UpLeg"), Alt = sk.FindBone(t + "Leg"), Ayak = sk.FindBone(t + "Foot"), Uc = sk.FindBone(t + "ToeBase") };
            // Zincir doğrudan kalçaya bağlı olmalı (Meshy iskeleti).
            if (a._kalca < 0 || b.Ust < 0 || b.Alt < 0 || b.Ayak < 0 || sk.GetBoneParent(b.Ust) != a._kalca
                || sk.GetBoneParent(b.Alt) != b.Ust || sk.GetBoneParent(b.Ayak) != b.Alt) { a.Free(); return null; }
            b.Bilek = sk.GetBoneGlobalRest(b.Ayak).Origin.Y;
            if (b.Uc >= 0) b.UcYer = sk.GetBoneGlobalRest(b.Uc).Origin.Y;
            a._bacak[i] = b;
        }
        var govde = new System.Collections.Generic.List<int>();
        foreach (var ad in new[] { "Hips", "Spine", "Head", "LeftLeg", "RightLeg", "LeftFoot", "RightFoot", "LeftArm", "RightArm" })
            if (sk.FindBone(ad) is >= 0 and var b) govde.Add(b);
        a._govde = govde.ToArray();
        a.Active = false;   // kimde çalışacağını CharacterView seçer
        sk.AddChild(a);
        return a;
    }

    /// Işınlanma ya da ilk görünüş: yumuşatma olmadan yerleş.
    public void Sifirla() => _hazir = false;

    static float Yaklas(float k, float dt) => 1f - Mathf.Exp(-k * dt);

    public override void _ProcessModificationWithDelta(double delta)
    {
        var sk = GetSkeleton();
        float dt = Mathf.Min((float)delta, 0.1f);
        if (sk == null || dt <= 0f || DevKapali) return;
        var g = sk.GlobalTransform;
        float olcek = g.Basis.Y.Length();
        if (olcek < 1e-5f) return;
        float gercekYon = Mathf.Atan2(g.Basis.Z.X, g.Basis.Z.Z);
        if (!_hazir)
        {
            _hazir = true;
            _yon = gercekYon;
            _yonHiz = _one = _yan = _inis = _adimGuc = 0f;
            _fark[0] = _fark[1] = 0f;
            _kilit[0] = _kilit[1] = Kilit.Yok;
            _yavas = Hiz;
        }

        // Gövde yönü: kritik sönümlü yay (kesin çözüm, düşük FPS'te de kararlı), hız sınırlı.
        float w = Eylemde ? 28f : Hiz > 0.2f ? 15f : 10f;
        float x = Mathf.AngleDifference(gercekYon, _yon), v = _yonHiz;
        float tmp = v + w * x, e = Mathf.Exp(-w * dt);
        float yeniX = (x + tmp * dt) * e;
        _yonHiz = (v - w * tmp * dt) * e;
        float adim = Mathf.Clamp(yeniX - x, -DonusHizi * dt, DonusHizi * dt);
        yeniX = x + adim;
        _yonHiz = Mathf.Clamp(_yonHiz, -DonusHizi, DonusHizi);
        _yon = gercekYon + yeniX;
        if (Olu) { yeniX = 0f; _yon = gercekYon; _yonHiz = 0f; }

        // Yatma: dönerken içe, kalkışta öne, duruşta geriye.
        _yavas = Mathf.Lerp(_yavas, Hiz, Yaklas(5f, dt));
        float yanHedef = Olu ? 0f : Mathf.Clamp(-_yonHiz * Hiz * 0.006f, -0.16f, 0.16f);
        float oneHedef = Olu ? 0f : Mathf.Clamp((Hiz - _yavas) * 0.045f, -0.10f, 0.16f) + OneEk;
        _yan = Mathf.Lerp(_yan, yanHedef, Yaklas(12f, dt));
        _one = Mathf.Lerp(_one, oneHedef, Yaklas(14f, dt));

        // İskelet uzayında: düşey eksen çevresinde geriden gelme, üstüne yatma (ayak hizasından).
        var don = new Quaternion(Vector3.Up, yeniX);
        var yat = don * new Quaternion(Vector3.Right, _one) * new Quaternion(Vector3.Back, _yan) * don.Inverse();

        var kok = g.Origin;
        float yer = kok.Y;   // karakterin bastığı yer (LocalPlayer, RemoteEntity araziye koyar)
        if (Olu)
        {
            // Yatan gövde: yamacın normaline yat.
            const float D = 0.6f;
            var n = new Vector3(Yukseklik(kok.X - D, kok.Z) - Yukseklik(kok.X + D, kok.Z), 2f * D,
                Yukseklik(kok.X, kok.Z - D) - Yukseklik(kok.X, kok.Z + D)).Normalized();
            _olumNormal = _olumNormal.Lerp((g.Basis.Inverse() * n).Normalized(), Yaklas(5f, dt)).Normalized();
            yat = new Quaternion(Vector3.Up, _olumNormal);
        }
        else _olumNormal = Vector3.Up;

        var kp = sk.GetBoneGlobalPose(_kalca);
        var kalcaDon = (yat * don * kp.Basis.GetRotationQuaternion()).Normalized();
        var kalcaYer = yat * (don * kp.Origin);

        if (Olu)
        {
            // Zemin dalgalıysa yatan gövdenin hiçbir yeri klipteki yüksekliğinden çok gömülmesin.
            var p0 = sk.GetBoneGlobalPose(_kalca).Origin;
            var fark = kalcaDon * kp.Basis.GetRotationQuaternion().Inverse();
            float kalk = 0f;
            foreach (int b in _govde)
            {
                var klip = sk.GetBoneGlobalPose(b).Origin;
                var dunya = g * (kalcaYer + fark * (klip - p0));
                kalk = Mathf.Max(kalk, Yukseklik(dunya.X, dunya.Z) + klip.Y * olcek - dunya.Y);
            }
            _inis = Mathf.Lerp(_inis, Mathf.Min(kalk, AzamiFark), Yaklas(8f, dt));
            KalcaYaz(sk, kalcaYer + Vector3.Up * (_inis / olcek), kalcaDon);
            Golge?.AyakYok();
            return;
        }

        // Yerinde dönerken ayaklar sırayla kalkar.
        _adimGuc = Mathf.Lerp(_adimGuc, Hiz < 0.3f ? Mathf.Clamp(Mathf.Abs(_yonHiz) / 3f, 0f, 1f) : 0f, Yaklas(12f, dt));
        _adim += Mathf.Abs(_yonHiz) * dt * 2.2f;

        // Ayak hedefleri: klipteki yer (dönüşle), altındaki arazi farkıyla.
        System.Span<Vector3> hedef = stackalloc Vector3[2];
        System.Span<Quaternion> taban = stackalloc Quaternion[2];
        System.Span<float> basma = stackalloc float[2];
        float enAlcak = 0f;
        for (int i = 0; i < 2; i++)
        {
            var fp = sk.GetBoneGlobalPose(_bacak[i].Ayak);
            var yerel = don * fp.Origin;
            // Yamaçta dururken adım biraz toplanır; yoksa açık duruşlu kliplerde bacak çok gerilir.
            float topla = 1f - Mathf.Min(Mathf.Abs(_fark[i]) * 1.6f, 0.35f) * Mathf.Clamp(1f - Hiz, 0f, 1f);
            yerel = new Vector3(yerel.X * topla, yerel.Y, yerel.Z * topla);
            // Yere yakınken taban eğime yatar; adımda havadayken klipteki gibi kalır.
            float basiyor = 1f - Mathf.SmoothStep(0.05f, 0.22f, (fp.Origin.Y - _bacak[i].Bilek) * olcek);
            float kilitKalk = KilitUygula(i, g, ref yerel, basiyor, dt);
            // Bacak oranı Mixamo'nunkinden farklı: duruşta geride kalan ayağın ucu havada kalmasın.
            float uc = _kilit[1 - i] == Kilit.Bagli && _bacak[i].Uc >= 0
                ? Mathf.Clamp((sk.GetBoneGlobalPose(_bacak[i].Uc).Origin.Y - _bacak[i].UcYer) * olcek, 0f, 0.25f) : 0f;
            _ucIndir[i] = Mathf.Lerp(_ucIndir[i], uc, Yaklas(18f, dt));
            var dunya = g * yerel;
            float f = Mathf.Clamp(Yukseklik(dunya.X, dunya.Z) - yer, -AzamiFark, AzamiFark);
            _fark[i] = Mathf.Lerp(_fark[i], f, Yaklas(25f, dt));
            enAlcak = Mathf.Min(enAlcak, _fark[i]);
            const float D = 0.12f;
            var n = new Vector3(Yukseklik(dunya.X - D, dunya.Z) - Yukseklik(dunya.X + D, dunya.Z), 2f * D,
                Yukseklik(dunya.X, dunya.Z - D) - Yukseklik(dunya.X, dunya.Z + D)).Normalized();
            basma[i] = basiyor;
            var ny = Vector3.Up.Lerp((g.Basis.Inverse() * n).Normalized(), basiyor * 0.9f).Normalized();
            taban[i] = (new Quaternion(Vector3.Up, ny) * don * fp.Basis.GetRotationQuaternion()).Normalized();
            float kalk = _adimGuc * 0.07f * Mathf.Max(0f, Mathf.Sin(_adim * Mathf.Pi + i * Mathf.Pi)) + kilitKalk - _ucIndir[i];
            hedef[i] = yerel + Vector3.Up * ((_fark[i] + kalk) / olcek);
        }
        // Koşarken ayak yere kısa süre değer: kalça her adımda inip kalkmasın.
        _inis = Mathf.Lerp(_inis, enAlcak * (Hiz > 3f ? 0.6f : 1f), Yaklas(10f, dt));
        kalcaYer += Vector3.Up * (_inis / olcek);
        KalcaYaz(sk, kalcaYer, kalcaDon);
        for (int i = 0; i < 2; i++) BacakCoz(sk, _bacak[i], kalcaYer, kalcaDon, hedef[i], taban[i]);
        // Leke bileğin biraz önünde, tabanın ortasında.
        Golge?.Ayaklar(g * (hedef[0] + taban[0] * TabanOrta), g * (hedef[1] + taban[1] * TabanOrta), basma[0], basma[1]);
    }

    void KalcaYaz(Skeleton3D sk, Vector3 yer, Quaternion don)
    {
        int ust = sk.GetBoneParent(_kalca);
        var u = ust >= 0 ? sk.GetBoneGlobalPose(ust) : Transform3D.Identity;
        sk.SetBonePosePosition(_kalca, u.AffineInverse() * yer);
        sk.SetBonePoseRotation(_kalca, (u.Basis.GetRotationQuaternion().Inverse() * don).Normalized());
    }

    /// İki kemikli çözüm: bilek hedefe gelir, diz klipteki yönünde kalır.
    static void BacakCoz(Skeleton3D sk, in Bacak b, Vector3 kalcaYer, Quaternion kalcaDon, Vector3 hedef, Quaternion taban)
    {
        var qA = (kalcaDon * sk.GetBonePoseRotation(b.Ust)).Normalized();
        var qB = (qA * sk.GetBonePoseRotation(b.Alt)).Normalized();
        Vector3 pA = kalcaYer + kalcaDon * sk.GetBonePosePosition(b.Ust);
        Vector3 pB = pA + qA * sk.GetBonePosePosition(b.Alt);
        Vector3 pC = pB + qB * sk.GetBonePosePosition(b.Ayak);
        float l1 = pA.DistanceTo(pB), l2 = pB.DistanceTo(pC);
        if (l1 < 1e-5f || l2 < 1e-5f) return;
        float d = Mathf.Clamp(pA.DistanceTo(hedef), Mathf.Abs(l1 - l2) * 1.05f + l1 * 0.05f, (l1 + l2) * 0.998f);
        var ac = (pC - pA).Normalized();
        var ab = (pB - pA).Normalized();
        var eksen = ac.Cross(ab);
        // Bacak dümdüzse diz öne (iskeletin +Z'si) bükülür.
        eksen = eksen.LengthSquared() > 1e-6f ? eksen.Normalized() : ac.Cross(kalcaDon * Vector3.Back).Normalized();
        if (!eksen.IsNormalized()) return;
        float a0 = Mathf.Acos(Mathf.Clamp(ac.Dot(ab), -1f, 1f));
        float b0 = Mathf.Acos(Mathf.Clamp((pA - pB).Normalized().Dot((pC - pB).Normalized()), -1f, 1f));
        float a1 = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f));
        float b1 = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f));
        var r0 = new Quaternion(eksen, a1 - a0);
        var r1 = new Quaternion(eksen, b1 - b0);
        var at = (hedef - pA).Normalized();
        var r2 = ac.Dot(at) > 0.99999f ? Quaternion.Identity : new Quaternion(ac, at);
        var yA = (r2 * r0 * qA).Normalized();
        var yB = (r2 * r0 * r1 * qB).Normalized();
        sk.SetBonePoseRotation(b.Ust, (kalcaDon.Inverse() * yA).Normalized());
        sk.SetBonePoseRotation(b.Alt, (yA.Inverse() * yB).Normalized());
        sk.SetBonePoseRotation(b.Ayak, (yB.Inverse() * taban).Normalized());
    }
}
