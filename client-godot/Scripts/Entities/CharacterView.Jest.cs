// Karakter hareketleri (selam, dans, oturma...; sunucu: server/data/basarimlar.yaml → hareketler): yalnız görsel.
// Klipler Animasyonlar/<sınıf>_<ırk>.glb içinde "jest_<kod>" (tools/tripo/karakter_jest.py yazar). Süren hareket
// yürüyene, vurana, darbe alana ya da ölene kadar döner; başlangıcı olan harekette ("jest_otur" → "jest_otur_dongu")
// önce başlangıç bir kez oynar. Hareket sürerken eldeki silah görünmez.

using Godot;

public partial class CharacterView
{
    string _jest;            // istenen hareket (EmoteDef.id); null: yok
    bool _jestSurer, _jestBasladi, _jestDongude, _silahGizli, _stdVardi;
    double _jestBit, _jestIstek;

    /// Şu an oynayan hareket ("" yok).
    public string Jest => _jest ?? "";

    /// Hareketi başlatır. hemen: süren hareketi ortasından gösterir (oyuncuyu sonradan görenler).
    public void JestBasla(string kod, bool surer, bool hemen = false)
    {
        if (string.IsNullOrEmpty(kod) || _dead || _mountModel != null || (surer && _jest == kod)) return;
        _jest = kod;
        _jestSurer = surer;
        _jestIstek = Now;
        _jestBasladi = false;
        _jestDongude = hemen;
    }

    /// Hareketi keser (yürüdü, vurdu, darbe aldı, bindi, öldü).
    public void JestBitir()
    {
        if (_jest == null) return;
        _jest = null;
        SilahGoster();
    }

    /// Her karede: true ise hareket oynuyor, başka klip seçilmesin.
    bool JestSuruyor(bool yuruyor)
    {
        if (_jest == null) return false;
        if (yuruyor)
        {
            // Durur durmaz yapılan harekette gövde (ağ gecikmesiyle çizildiği için) daha son adımını atıyordur: bekle.
            if (_jestBasladi || Now > _jestIstek + 1.5) JestBitir();
            return false;
        }
        if (!_jestBasladi)
        {
            _jestBasladi = true;
            string dongu = "jest_" + _jest + "_dongu";
            if (!HasSkillClip(dongu)) { dongu = "jest_" + _jest; _jestDongude = _jestSurer; }
            else if (!_jestDongude) dongu = "jest_" + _jest;
            if (!HasSkillClip(dongu)) { JestBitir(); return false; }
            JestKlibi(dongu, _jestDongude, 0.2);
            SilahGizle();
        }
        else if (!_jestDongude && Now >= _jestBit)
        {
            if (!_jestSurer) { JestBitir(); return false; }
            _jestDongude = true;
            JestKlibi("jest_" + _jest + "_dongu", true, 0.15);
        }
        return true;
    }

    void JestKlibi(string klip, bool dongu, double karisim)
    {
        string ad = SkillLib + "/" + klip;
        var a = _anim.GetAnimation(ad);
        a.LoopMode = dongu ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
        _current = ad;
        _anim.Play(ad, karisim);
        _anim.Seek(0, true);
        _anim.SpeedScale = 1f;
        _jestBit = Now + a.Length;
    }

    /// Dans ederken, alkışlarken elde silah olmasın. Hareket sürerken silah değişirse yenisi de gizlenir (ApplyWeapon).
    void SilahGizle()
    {
        if (!_silahGizli) _stdVardi = _stdWeapon?.Visible ?? false;
        _silahGizli = true;
        if (_stdWeapon != null) _stdWeapon.Visible = false;
        foreach (var n in _weaponNodes) if (IsInstanceValid(n)) n.Visible = false;
    }

    void SilahGoster()
    {
        if (!_silahGizli) return;
        _silahGizli = false;
        if (_stdWeapon != null && IsInstanceValid(_stdWeapon)) _stdWeapon.Visible = _stdVardi;
        foreach (var n in _weaponNodes) if (IsInstanceValid(n)) n.Visible = true;
    }
}
