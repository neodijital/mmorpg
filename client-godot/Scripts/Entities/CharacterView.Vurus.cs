// Vuruş hissi (0.143.0, Yavuz 22.12.2026): yürürken üst gövdeyle saldırı (UstGovde), vuruş anında kısa duraksama, silahın
// izi (SilahIzi), darbede savrulma, dövüş duruşu. Hepsi yalnız görseldir: vuruş, bekleme süresi ve hasar sunucudadır.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    const double SavasDurusu = 2.5;          // son vuruş ya da darbeden sonra dövüş duruşunda kalınan süre (sn; Yavuz 24.12.2026: 5 → 2,5)
    const float SaldiriSuresi = 1.0f;        // olağan saldırı klibi vuruştan sonra en çok bu kadar sürer (sn)

    UstGovde _ust;
    TemasGolgesi _golge;
    const float GolgeYaricap = 0.62f;
    AyakZemin _yuruyus;                      // ayaklar yamaca, yumuşak dönüş, kalkış ve duruş eğimi
    string _savasDur;                        // Idle_Combat
    double _savasaKadar;
    Animation _eylem;                        // oynayan saldırı/skill klibi
    float _eylemHiz = 1f;
    bool _ustte;                             // eylem yalnız üst gövdede (karakter yürüyor)
    double _durBit;
    bool _durakladi;
    double _izBas;                           // klibe geçiş bitmeden iz çizilmez (geçiş hızı savuruş değildir)

    readonly List<(Node3D dugum, Vector3 dip, Vector3 uc, SilahIzi iz)> _izler = new();
    Skeleton3D _izIskelet;

    /// Klip başına savuruşun tepesi (sn): vuran elin en hızlı olduğu an. Olağan saldırı kliplerinin vurus.json'da kaydı yok.
    static readonly Dictionary<ulong, float> _elVurusu = new();

    void VurusKur()
    {
        _eylem = null;
        _ustte = false;
        _durBit = 0;
        var sk = Model != null ? FindNode<Skeleton3D>(Model) : null;
        _ust = _anim != null ? UstGovde.Kur(sk) : null;
        if (_ust != null && Cusseli) OmuzAc.Kur(sk);
        if (_yuruyenSayildi) { _yuruyen--; _yuruyenSayildi = false; }   // model değişti, eski katman gitti
        _yuruyus = _anim != null ? AyakZemin.Kur(sk) : null;   // UstGovde'den sonra: ayaklar en son yere oturur
        if (Yuruyus != YuruyusTuru.Yok) _golge ??= TemasGolgesi.Kur(this, GolgeYaricap, 0.5f);
        if (_yuruyus != null) _yuruyus.Golge = _golge;
        if (_izIskelet != null && IsInstanceValid(_izIskelet)) _izIskelet.SkeletonUpdated -= IzCiz;
        _izIskelet = sk;
        if (sk != null) sk.SkeletonUpdated += IzCiz;
    }

    /// Saldırı/skill klibini başlatır: yürürken yalnız üst gövdede, dururken bütün gövdede.
    void Eylem(string ad, float bas, float hiz, double karisim)
    {
        JestBitir();
        _eylem = _anim.GetAnimation(ad);
        _eylemHiz = hiz;
        _durBit = 0;
        _durakladi = false;
        _savasaKadar = Now + SavasDurusu;
        _izBas = Now + 0.1;
        _actionUntil = Now + (_eylem.Length - bas) / hiz;
        if (_ust != null && _mount == null && _speed >= 0.2f)
        {
            _ustte = true;
            _ust.Basla(_eylem, bas, hiz, false);
            return;
        }
        _ustte = false;
        _ust?.Bitir();
        _current = ad;
        _anim.Play(ad, karisim);
        _anim.Seek(bas, true);
        _anim.SpeedScale = hiz;
    }

    /// Her karede: duraksamayı bitirir, yürümeye başlayan karakterin saldırısını üst gövdeye taşır.
    /// true: eylem bütün gövdede sürüyor, yürüme/bekleme klibi seçilmesin.
    bool EylemSuruyor(bool yuruyor)
    {
        if (_durBit > 0 && Now >= _durBit)
        {
            _durBit = 0;
            if (_ustte) _ust.Hiz = _eylemHiz;
            else if (Now < _actionUntil) _anim.SpeedScale = _eylemHiz;
        }
        if (Now >= _actionUntil)
        {
            if (_ustte) _ust.Bitir();
            _ustte = false;
            _eylem = null;
            return false;
        }
        if (_ustte) return false;
        if (!yuruyor) return true;
        if (_ust != null && _eylem != null)
        {
            _ustte = true;
            _ust.Basla(_eylem, _anim.CurrentAnimationPosition, _durBit > 0 ? DurmaHizi : _eylemHiz, true);
        }
        else _actionUntil = 0;   // darbe klibi ya da eski iskelet: yürüyüş keser
        return false;
    }

    const float DurmaHizi = 0.04f;

    /// Vuruş değdi: silah hedefe takılmış gibi çok kısa durur. Klip başına bir kez (saniyede beş vuran ana skill titremesin).
    public void Durakla(float sn)
    {
        if (_dead || _eylem == null || _durakladi || Now >= _actionUntil) return;
        _durakladi = true;
        _durBit = Now + sn;
        _actionUntil += sn;
        if (_ustte) _ust.Hiz = DurmaHizi;
        else _anim.SpeedScale = DurmaHizi;
    }

    /// Olağan saldırı: vuruş anı klipten ölçülür, savuruş vuruştan ~0,2 sn önce başlar; hasar yazısı o ana ertelenir.
    void SaldiriOynat(string ad)
    {
        var a = _anim.GetAnimation(ad);
        string klip = ad.StartsWith(SkillLib + "/") ? ad[(SkillLib.Length + 1)..] : null;   // skill klibinin vuruş anı vurus.json'da
        float len = (float)a.Length, hiz = 1f, bas = 0f;
        float vurus = klip != null ? DegmeAni(klip, a, ClipTiming(_skillKey, klip)?.vurus ?? 0f) : ElVurusu(a, 0f, 99f);
        if (vurus > 0f)
        {
            hiz = Mathf.Clamp((len - vurus) / SaldiriSuresi, 1.15f, 2f);
            bas = Mathf.Max(0f, vurus - 0.24f * hiz);
        }
        Eylem(ad, bas, hiz, 0.08);
        _vurusAni = vurus > bas ? Now + (vurus - bas) / hiz : 0;
        // Asa ve büyü klipleri vuruştan sonra ileri uzanmış pozda uzun süre donuk durur: erken bırakılır.
        if (_vurusAni > 0 && Class is CharacterClass.ClassMage or CharacterClass.ClassPriest)
            _actionUntil = System.Math.Min(_actionUntil, _vurusAni + 0.4);
    }

    /// vurus.json'daki an savuruşun DURDUĞU andır; yavaş duran savuruşta (Yarma, Sersemletme) klip oradan 0,2 sn önce
    /// başlayınca savuruşun kendisi hiç görünmüyordu. Yakın dövüş klibinde değme anı: en hızlı anın 0,1 sn sonrası.
    /// Yer Sarsıntısı'nda yere inme anı doğru olduğundan ona dokunulmaz.
    float DegmeAni(string clip, Animation a, float vurus)
    {
        bool yakin = Class == CharacterClass.ClassWarrior && clip != "yer_sarsintisi" && clip != "blok" && clip != "nara" && clip != "guclenme"
            || Class == CharacterClass.ClassRogue && (clip is "bicak" or "kesik" or "donus")
            || Class == CharacterClass.ClassPriest && (clip is "darbe" or "savurma");
        if (!yakin || vurus <= 0f) return vurus;
        float tepe = ElVurusu(a, vurus - 0.6f, vurus);
        return tepe > 0f ? Mathf.Min(vurus, tepe + 0.1f) : vurus;
    }

    /// Ellerin kalçaya göre [bas, son] aralığında en hızlı olduğu an; iskelet tanınmıyorsa 0.
    float ElVurusu(Animation a, float bas, float son)
    {
        ulong id = a.GetInstanceId();
        if (_elVurusu.TryGetValue(id, out float v)) return v;
        var sk = FindNode<Skeleton3D>(Model);
        float hizSag = 0f, hizSol = 0f;
        float sag = ElTepesi(sk, a, "RightHand", bas, son, ref hizSag), sol = ElTepesi(sk, a, "LeftHand", bas, son, ref hizSol);
        // Çevik iki elde hançer taşır; öbür sınıflarda silah sağ elde.
        return _elVurusu[id] = Class == CharacterClass.ClassRogue && hizSol > hizSag ? sol : sag;
    }

    static float ElTepesi(Skeleton3D sk, Animation a, string kemik, float bas, float son, ref float enHizli)
    {
        int el = sk?.FindBone(kemik) ?? -1;
        if (el < 0) return 0f;
        var zincir = new List<(int kemik, int iz)>();
        for (int b = el; b >= 0; b = sk.GetBoneParent(b))
        {
            int iz = -1;
            for (int t = 0; t < a.GetTrackCount() && iz < 0; t++)
                if (a.TrackGetType(t) == Animation.TrackType.Rotation3D && a.TrackGetPath(t) is var y && y.GetSubNameCount() > 0
                    && y.GetSubName(0) == sk.GetBoneName(b)) iz = t;
            zincir.Add((b, iz));
        }
        const float Adim = 1f / 30f;
        float an = 0f;
        Vector3 once = default;
        for (float t = 0f; t <= a.Length; t += Adim)
        {
            var p = Vector3.Zero;
            foreach (var (b, iz) in zincir)
            {
                var rest = sk.GetBoneRest(b);
                var q = iz >= 0 ? a.RotationTrackInterpolate(iz, t).Normalized() : rest.Basis.GetRotationQuaternion();
                p = q * p;
                if (b != zincir[^1].kemik) p += rest.Origin;
            }
            float h = p.DistanceSquaredTo(once);
            if (t > 0f && t >= bas && t <= son && h > enHizli) { enHizli = h; an = t; }
            once = p;
        }
        return an;
    }

    /// Darbe: gövde vuranın tersine savrulur (saldırırken ve yürürken de); boşta duruyorsa darbe klibi de oynar.
    public void PlayHit(Vector3 vuranYeri, float guc)
    {
        if (_dead) return;
        _savasaKadar = Now + SavasDurusu;
        if (_ust?.GetSkeleton() is { } sk)
            _ust.Sars(sk.GlobalBasis.Inverse() * (GlobalPosition - vuranYeri), 0.16f + 0.14f * guc);
        PlayHit();
    }

    string BeklemeKlibi => _savasDur != null && Now < _savasaKadar && !YayTutuyor ? _savasDur : _idle;

    // ------------------------------------------------------------ silah izi

    static bool IzliTur(string tur) => tur is "kilic" or "pala" or "balta" or "hancer" or "topuz" or "gurz";

    void IzEkle(Node3D dugum, Vector3 dip, Vector3 uc, string tur)
    {
        if (!IzliTur(tur)) return;
        var iz = new SilahIzi();
        AddChild(iz);
        _izler.Add((dugum, dip, uc, iz));
    }

    void IzSil()
    {
        foreach (var i in _izler) if (IsInstanceValid(i.iz)) i.iz.QueueFree();
        _izler.Clear();
    }

    /// İskeletin pozu hazır olunca (silah düğümleri de güncel): savuruş sürerken ağzın yerini ize ekler.
    void IzCiz()
    {
        if (_izler.Count == 0) return;
        bool savuruyor = _eylem != null && !_dead && Now >= _izBas && Now < _actionUntil && _mount == null;
        foreach (var (dugum, dip, uc, iz) in _izler)
        {
            if (!savuruyor && iz.Bos || !IsInstanceValid(dugum) || !dugum.IsInsideTree()) continue;
            var g = dugum.GlobalTransform;
            iz.Ekle(g * dip, g * uc, GlobalPosition, VurusRengi, savuruyor);
        }
    }
}
