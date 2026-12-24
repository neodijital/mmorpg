// Atılma (0.205.0): Atılım, Arkadan Vuruş, Geri Sıçrama ve Kaçış Atışı'nda sunucu karakteri bir anda yeni yerine koyar.
// Görünen gövde eski yerinden hızla kayarak gelir ve arkasında kısa bir iz bırakır; yalnız görseldir, konum ve hasar
// değişmez. Küçük ağ düzeltmeleri de aynı yolla, izsiz kapanır. Işınlanma ve diriliş kaymaz: orada bir anda belirmek doğru.

using Godot;

public partial class CharacterView
{
    const float AtilmaEnCok = 12f;       // skill'siz: bundan uzak yer değişimi geçit ya da ışınlanmadır (m)
    const float AtilmaSkill = 17f;       // hareket skill'iyle (Düello'da Atılış 15 m)
    const float AtilmaIz = 2f;           // iz bırakan en kısa atılma (m)

    Vector3 _atilma, _atilmaBas;         // görünen yer - gerçek yer (dünya, yatay); kaymanın başındaki değeri
    float _atilmaT, _atilmaSure;
    string _hareketSkill = "";           // son hareket skill'i ve geçerli olduğu an
    double _hareketSon;
    double _sonKare = -10;               // ekran dışında işlem durur: dönüşte biriken yol atılma sayılmaz
    double _olumBitti = -10;             // son ölü görüldüğü an: diriliş yeri kaymaz

    /// Kamera da görünen gövdeyi izler (LocalPlayer'ın kamerası).
    public Vector3 AtilmaKaymasi => _atilma;

    void HareketSkill(string kod)
    {
        kod = DuelloEsi(kod ?? "");
        if (kod is not ("atilim" or "arkadan_vurus" or "geri_sicrama" or "kacis_atisi" or "isinlanma")) return;
        _hareketSkill = kod;
        _hareketSon = Now + 1.0;
    }

    /// Karakterin yeri bir karede d kadar atladı.
    void AtilmaBasla(Vector3 d)
    {
        string kod = Now < _hareketSon ? _hareketSkill : "";
        // Işınlanma: çıkış ışığı eski yerde, varış ışığı yeni yerde (skill haberi yer değişiminden sonra gelir).
        if (kod == "isinlanma" && Kayar && !_dead && Now - _sonKare < 0.25)
        {
            var yeniYer = GercekYer;
            var eski = yeniYer - d;
            eski.Y = AyakZemin.Yukseklik(eski.X, eski.Z);
            if (GetParent() is Node3D g && ElementFx.Cizilsin(g is LocalPlayer, yeniYer))
                ElementFx.Isinlanma(g.GetParent(), eski, g, NameTagHeight - 0.35f, 0.05f);
            _hareketSkill = kod = "isinlandi";
        }
        if (!Kayar || Now - _sonKare > 0.25 || _mount != null || _dead || Now - _olumBitti < 0.5 || kod == "isinlandi" || d.Length() > (kod != "" ? AtilmaSkill : AtilmaEnCok))
        {
            _atilma = Vector3.Zero;
            return;
        }
        bool yeni = _atilma == Vector3.Zero;
        _atilma = _atilmaBas = (_atilma - d).LimitLength(AtilmaSkill);
        _atilmaT = 0f;
        float yol = _atilma.Length();
        _atilmaSure = Mathf.Clamp(yol / 34f, 0.1f, 0.34f);
        KaymaYaz();   // iz ve toz eski yerden başlasın
        if (yeni && kod != "" && yol >= AtilmaIz)
            ElementFx.AtilmaIzi(this, kod, NameTagHeight - 0.35f, VurusRengi, _atilmaSure);
    }

    void AtilmaGuncelle(float dt)
    {
        _sonKare = Now;
        if (_dead) _olumBitti = Now;
        if (_atilma == Vector3.Zero) return;
        _atilmaT += dt;
        float k = Mathf.Clamp(_atilmaT / _atilmaSure, 0f, 1f);
        _atilma = k >= 1f ? Vector3.Zero : _atilmaBas * ((1f - k) * (1f - k * 0.35f));   // çabuk çıkar, varışta biraz yavaşlar
    }
}
