// Akıcılık koruması (Yavuz, 24.12.2026: Snapdragon 765G'li Oppo'da oyun kasıyor, benzer telefonlar akıcı olsun).
// Oyun sırasında kare hızı 3 sn'lik dilimlerle ölçülür. Hedefin (HedefFps: kare hızı sınırı, en çok 60) %90'ının altında kalırsa 3B görüntü basamak
// basamak hafifler; arayüz hep tam çözünürlükte kalır, kayıtlı kademe değişmez (GraphicsQuality.AkiciSinir):
//   0 kademenin kendisi · 1-3 3B çözünürlük ×0,88 / ×0,76 / ×0,65 (Düşük'te ölçek 0,45'e kadar) · 4 ayrıca hafif hal (GraphicsQuality.HafifHali)
//   · 5 ayrıca en çok 30 FPS (düzenli 30, 30 ile 45 arasında oynayan hızdan akıcı görünür)
// İki basamak çözünürlük kare hızını %8'den az artırdıysa darboğaz piksel değildir: çözünürlük geri verilir, doğrudan hafif
// hale geçilir. Hız 45 sn hedefte kalırsa bir basamak geri çıkılır; çıkınca yeniden düşerse sonraki deneme iki kat bekler.
// Isınma sınırıyla birlikte çalışır (küçük olan geçerli). Ayarlar'daki "Isınınca, kasınca hafiflet" ikisini de kapatır.

using System;
using Godot;

public partial class GrafikIzleyici
{
    const double AkiciDilim = 3.0;        // sn
    const double AkiciAtla = 1.5;         // basamak değişince sayılmayan süre (ara görüntüler yeniden ayrılır)
    const float AkiciDus = 0.9f, AkiciAgir = 0.6f, AkiciCik = 0.96f, AkiciKazanc = 1.08f;
    const double AkiciGeri = 45.0, AkiciGeriEnCok = 720.0;
    public const int AkiciSon = 5;
    static readonly float[] AkiciCarpan = { 1f, 0.88f, 0.76f, 0.65f, 0.65f, 0.65f };

    /// Deneme için: dilim, atlama ve geri dönüş sürelerinin çarpanı.
    public static double AkiciTestHiz = 1.0;

    public int AkiciBasamak { get; private set; }
    int _akKare, _akKotu;
    double _akSure, _akAtla = 5.0, _akIyi, _akGeriBekle = AkiciGeri, _akSonCikis = 1e9;
    float _akIlkFps;          // çözünürlük basamaklarına başlarken ölçülen hız
    bool _akPikselDegil;      // çözünürlük düşürmek işe yaramıyor

    /// Yeni sahne ya da kademe: dilim baştan sayılır, basamak kalır.
    void AkiciBasla(double atla = 5.0)
    {
        _akKare = _akKotu = 0;
        _akSure = _akIyi = 0;
        _akAtla = atla;
    }

    /// Koruma tamamen baştan (oyuncu kademe seçti, anahtar kapandı).
    public void AkiciSifirla()
    {
        AkiciBasla();
        _akPikselDegil = false;
        _akGeriBekle = AkiciGeri;
        _akSonCikis = 1e9;
        if (AkiciBasamak != 0) AkiciGec(0, "sıfırlandı");
    }

    void AkiciGec(int basamak, string neden)
    {
        AkiciBasamak = Math.Clamp(basamak, 0, AkiciSon);
        float olcek = _akPikselDegil ? 1f : AkiciCarpan[AkiciBasamak];
        if (!_akPikselDegil && AkiciBasamak >= 3 && GraphicsQuality.Etkin == GraphicsQuality.Level.PilTasarrufu) 
            olcek = Mathf.Min(olcek, GraphicsQuality.EnAzOlcek / GraphicsQuality.P.Olcek3D);   // Düşük'ün 3. basamağı 0,45'e iner
        GraphicsQuality.AkiciSinir(olcek, AkiciBasamak >= 5 ? 30 : null, AkiciBasamak >= 4);
        AkiciBasla(AkiciAtla);
        GD.Print($"[Grafik] akıcılık basamağı {AkiciBasamak} ({neden}): ölçek {GraphicsQuality.EtkinOlcek:0.00}, fps {GraphicsQuality.EtkinFps}, " +
                 $"hafif {GraphicsQuality.AkiciHafif}");
    }

    /// Her karede. Koruma daha hafifleyebiliyorsa true: düşürme sorusu o sırada sorulmaz.
    bool AkiciAdim(double delta)
    {
        if (!Settings.IsinmaOto)
        {
            if (AkiciBasamak != 0) AkiciSifirla();
            return false;
        }
        if (delta > TakilmaSn) { AkiciBasla(1.0); return AkiciBasamak < AkiciSon; }   // yükleme takılması
        double d = delta * AkiciTestHiz;
        _akSonCikis += d;
        if (_akAtla > 0) { _akAtla -= d; return AkiciBasamak < AkiciSon; }
        _akKare++;
        _akSure += delta;
        if (_akSure * AkiciTestHiz < AkiciDilim) return AkiciBasamak < AkiciSon;

        float fps = TestFps ?? (float)(_akKare / _akSure);
        float hedef = HedefFps;
        double dilim = _akSure * AkiciTestHiz;
        _akKare = 0;
        _akSure = 0;
        if (fps < hedef * AkiciDus)
        {
            _akIyi = 0;
            bool agir = fps < hedef * AkiciAgir;
            if (++_akKotu < (agir ? 1 : 2) || AkiciBasamak >= AkiciSon) return AkiciBasamak < AkiciSon;
            // Az önce geri çıkılmıştı ve yetmedi: sonraki deneme daha geç.
            if (_akSonCikis < 30) _akGeriBekle = Math.Min(_akGeriBekle * 2, AkiciGeriEnCok);
            if (AkiciBasamak == 0) _akIlkFps = fps;
            int yeni = AkiciBasamak + (agir && AkiciBasamak < 2 ? 2 : 1);
            if (AkiciBasamak is 2 or 3 && !_akPikselDegil && _akIlkFps > 0 && fps < _akIlkFps * AkiciKazanc)
            {
                _akPikselDegil = true;
                yeni = 4;
            }
            // 30 FPS tavanı yalnız hedef 30'dan yüksekse ve hız 45'in altındaysa anlamlı.
            if (yeni == 5 && (hedef <= 30 || fps >= 45)) return false;
            AkiciGec(yeni, $"{fps:0} FPS, hedef {hedef:0}");
        }
        else
        {
            _akKotu = 0;
            _akIyi = fps >= hedef * AkiciCik ? _akIyi + dilim : 0;
            if (AkiciBasamak > 0 && !SinirVar && _akIyi >= _akGeriBekle)
            {
                _akSonCikis = 0;
                int yeni = AkiciBasamak - 1;
                if (_akPikselDegil && yeni is > 0 and < 4) yeni = 0;   // çözünürlük basamakları işe yaramıyor, atla
                if (yeni == 0) _akPikselDegil = false;
                AkiciGec(yeni, $"{fps:0} FPS, geri dönüş");
            }
        }
        return AkiciBasamak < AkiciSon;
    }
}
