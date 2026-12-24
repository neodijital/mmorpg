// Koşuya kalkış ve koşudan duruş (0.161.0, Yavuz 23.12.2026, Mixamo "Running" ve "Run To Stop"). Yalnız görseldir:
// sunucuya giden konum ve oyuncunun hızı değişmez.
//   - Oyunda karakter bir karede tam hıza çıkar, bir karede durur. Görünen gövde bu yerin biraz gerisinden gelir (_geri):
//     kalkarken hızlanır, dururken kalan yolu duruş klibinin kalça yoluyla kapatır. Basan ayak bu yüzden yerde kalır.
//   - Duruş klibi (kos_dur) koşu klibinin 0. karesiyle aynı pozdan başlar. Sağ ayak öndeyken aynası (kos_dur_ayna) oynar.
//   - Kalkışta yürüme klibine uğramadan koşulur, gövde öne yatar (AyakZemin.OneEk).

using System.Collections.Generic;
using Godot;

public partial class CharacterView
{
    const float GeriSuresi = 0.12f;          // görünen gövde bu kadar geriden gelir (sn × hız = yol)
    const float AzamiGeri = 0.8f;            // atılma ve hız artışında en çok geride kalma (m)
    const float DurusEnAz = 2.5f;            // bundan yavaş giden (m/sn) duruş klibi olmadan durur
    const float DurusSonu = 0.6f;            // klibin bu anında gövde doğrulmuştur, bekleme klibine geçilir (sn)
    const int KosuKare = 21;                 // duruş klibinin başladığı koşunun (Mixamo Running) bir turu (kare)
    const float DurusSolAdim = 0.094f;       // o koşuda sol uyluğun en önde olduğu an (tur)

    /// Karakterin yerini tutan düğüm bu görünümün atası mı (LocalPlayer, RemoteEntity)? Görünüm ancak o zaman geriden gelir.
    public bool Kayar;
    /// İsim etiketi: görünümle birlikte kayar.
    public Node3D Etiket;
    /// Geliştirici karşılaştırması: 0.157.0'daki kalkış ve duruş.
    public static bool DevEskiKosu;

    Vector3 _geri;                           // görünen yer - gerçek yer (dünya, yatay)
    double _durdu;                           // gerçek yer bu kadar süredir kıpırdamıyor (sn)
    bool _kaymaSifir;                        // Position en son sıfıra yazıldı
    float _anlik;                            // gerçek hız (az yumuşatılmış)
    string _durus;                           // oynayan duruş klibi
    float[] _durusYol;                       // o klipte kare başına kalan yol (m)
    Vector3 _durusYon;
    float _durusOran;
    float _kalkis;                           // kalkışta öne yatma (radyan), söner

    static readonly Dictionary<string, float[]> _kalan = new();   // "sinif/klip/irk" → vurus.json "kalan"

    Vector3 GercekYer => Kayar && Tasiyan is { } sahip ? sahip.GlobalPosition : GlobalPosition;

    /// Karakterin yerini tutan düğüm (ağaca girince bir kez bulunur; görünüm başka düğüme taşınırsa yenilenir).
    Node3D Tasiyan => _tasiyan ??= GetParent() as Node3D;
    Node3D _tasiyan;

    /// Her karede, klip seçilmeden önce. yol: gerçek yerin bu karedeki yatay yolu.
    void KosuGuncelle(Vector3 yol, float hiz, float dt)
    {
        _anlik = Mathf.Lerp(_anlik, hiz, 1f - Mathf.Exp(-30f * dt));
        _durdu = hiz < 0.2f ? _durdu + dt : 0;
        _kalkis *= Mathf.Exp(-5f * dt);
        if (_yuruyus != null) _yuruyus.OneEk = _kalkis;
        if (_durus != null && (_current != _durus || _dead || _mount != null || _durdu == 0))
        {
            _durus = null;
            _yuruyus?.KilitBirak();
        }
        if (_durus != null)
        {
            float t = (float)_anim.CurrentAnimationPosition;
            _anim.SpeedScale = Mathf.Lerp(1.6f, 1.1f, Mathf.Clamp(t / 0.25f, 0f, 1f));
            _geri = _durusYon * (KalanYol(t + dt * _anim.SpeedScale) * _durusOran);
        }
        else
        {
            if (_mount == null && !_dead && !DevEskiKosu) _geri -= yol;
            _geri = (_geri * Mathf.Exp(-dt / GeriSuresi)).LimitLength(AzamiGeri);
            if (_geri.LengthSquared() < 1e-6f) _geri = Vector3.Zero;
        }
        KaymaYaz();
    }

    void KosuSifirla()
    {
        _geri = Vector3.Zero;
        _durus = null;
        _anlik = _kalkis = 0f;
        KaymaYaz();
    }

    void KaymaYaz()
    {
        if (!Kayar || Tasiyan is not { } sahip) return;
        if (_geri == Vector3.Zero && _atilma == Vector3.Zero && _kaymaSifir) return;   // duran karakter
        _kaymaSifir = _geri == Vector3.Zero && _atilma == Vector3.Zero;
        var yer = Vector3.Zero;
        if (_geri != Vector3.Zero || _atilma != Vector3.Zero)
        {
            var g = sahip.GlobalPosition;
            var d = _geri + _atilma;
            d.Y = AyakZemin.Yukseklik(g.X + d.X, g.Z + d.Z) - AyakZemin.Yukseklik(g.X, g.Z);
            yer = sahip.GlobalBasis.Inverse() * d;
        }
        if (yer == Position) return;
        Position = yer;
        if (Etiket != null) Etiket.Position = new Vector3(yer.X, Etiket.Position.Y, yer.Z);
    }

    float KalanYol(float t)
    {
        float k = Mathf.Clamp(t * 30f, 0f, _durusYol.Length - 1.001f);
        int i = (int)k;
        return Mathf.Lerp(_durusYol[i], _durusYol[i + 1], k - i);
    }

    /// Koşarken durdu mu? Başka oyuncunun yeri ağdan gelir, tek karelik takılma duruş sayılmaz.
    bool Durdu => !DevEskiKosu && _durdu > (Yuruyus == YuruyusTuru.Kendi ? 0.03 : 0.09);

    /// Koşarken durunca duruş klibini başlatır. true: duruş oynuyor, bekleme klibi seçilmesin.
    bool DurusOynat()
    {
        if (_durus != null)
        {
            if (_anim.CurrentAnimationPosition < DurusSonu) return true;
            _durus = null;
            _yuruyus?.AdimlaBirak();
            return false;
        }
        if (DevEskiKosu || Yuruyus == YuruyusTuru.Yok || _current != _run || _run == null || _speed < DurusEnAz
            || !HasSkillClip("kos_dur") || !HasSkillClip("kos_dur_ayna")) return false;
        // Koşunun evresi, kos klibinin karesi olarak (duruş 0. kareden, aynası yarım tur sonrasından başlar).
        var kosu = _anim.GetAnimation(_run);
        float kare = Mathf.PosMod((float)(_anim.CurrentAnimationPosition / kosu.Length) - SolAdim(kosu) + DurusSolAdim, 1f) * KosuKare;
        const float Yarim = KosuKare / 2f;
        bool ayna = kare > 5f && kare <= 5f + Yarim;
        float fark = ayna ? kare - Yarim : kare > 5f ? kare - KosuKare : kare;   // -5,5 .. 5 kare
        int bas = Mathf.Clamp(Mathf.RoundToInt(fark), 0, 3);
        string klip = ayna ? "kos_dur_ayna" : "kos_dur";
        ClipTiming(_skillKey, klip);
        if (!_kalan.TryGetValue(AdimAnahtari(_skillKey, klip), out _durusYol)) return false;
        float kalan = _geri.Length();
        _durusYon = kalan > 0.01f ? _geri / kalan : Vector3.Zero;
        _durusOran = kalan / _durusYol[bas];
        _durus = SkillLib + "/" + klip;
        _yuruyus?.Kilitle(ayna ? 1 : 0);
        Play(_durus, 0.12);
        _anim.Seek(bas / 30.0, true);
        return true;
    }

    /// Duruyorken ya da yavaşken koşmaya başladı: gövde öne yatar.
    void KalkisBasla()
    {
        if (!DevEskiKosu && Yuruyus != YuruyusTuru.Yok) _kalkis = 0.30f;
    }
}
