// Bütün ekranların ortak tabanı (giriş, kayıt, karakter, oyun içi).
//
// Büyük ekranlar (oyun içi, karakter oluşturma) açılışta kurulmaz: giriş ekranı hemen görünsün diye kurulumları adımlara
// bölünür (Adimlar) ve GameUI bunları giriş ve karakter ekranında, karelerin arasında yürütür. Ekran gerekirse kalan
// adımlar o anda tamamlanır (Kur).

using System.Collections.Generic;
using Godot;

public abstract partial class UiScreen : Control
{
    protected GameUI Ui { get; private set; }
    IEnumerator<int> _adimlar;
    bool _adimda;

    public void Init(GameUI ui)
    {
        Ui = ui;
        ProcessMode = ProcessModeEnum.Disabled;   // yarım kurulmuş ekranın _Process'i çalışmasın
        _adimlar = Adimlar().GetEnumerator();
    }

    /// Ekranın kurulumu. Uzun süren ekran araya "yield return 0" koyar.
    protected virtual IEnumerable<int> Adimlar()
    {
        Build();
        yield break;
    }

    protected virtual void Build() { }

    /// Kurulumu bitti mi?
    public bool Kuruldu => _adimlar == null && Ui != null;

    /// Kurulumun sıradaki adımı; bittiyse false.
    public bool KurAdim()
    {
        if (_adimlar == null || _adimda) return false;
        _adimda = true;
        bool var = false;
        try { var = _adimlar.MoveNext(); }
        finally
        {
            _adimda = false;
            if (!var) { _adimlar = null; ProcessMode = ProcessModeEnum.Inherit; }
        }
        return var;
    }

    /// Kalan kurulumu hemen bitirir.
    public void Kur() { while (KurAdim()) { } }

    public virtual void OnShow() { }
    public virtual void OnBack() { }
}
