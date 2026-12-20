// Diğer varlıkların çizim saati: gelen WorldUpdate'lerin tick numarası ve yerel varış zamanından
// "sunucu şu an hangi tick'te" tahmini. RemoteEntity'ler konumu bu tahminden AraGecikmeMs geriden,
// tampondaki iki konum arasında ara değerle çizer (0.102.0).
//
// Tahmin: her paket için fark = varış − tick×tickSüresi. En hızlı gelen paketler gerçek saate en yakındır;
// erken gelen paket farkı hemen indirir, geç gelen (ağda takılmış) paket yalnız çok az yukarı çeker.
// Böylece takılıp topluca gelen paketler saati geri itmez; gecikme süresi oynamayı karşılar.

using Godot;

public static class AgSaati
{
    /// Çizimin sunucu zamanının ne kadar gerisinden yapıldığı (ms). 10 Hz'de 200 ms = 2 tick.
    /// Oto-testte --ara-gecikme=ms ile değişir.
    public static float AraGecikmeMs = 200f;

    /// Ölçüm için: true iken RemoteEntity eski yolla (son konuma üstel yumuşatma) gider. Yalnız oto-test açar.
    public static bool EskiYumusatma;

    static double _tickSn = 0.1;
    static double _fark;       // varış (sn) − tick × tickSn
    static bool _hazir;
    static uint _sonTick;

    /// Sunucunun saniyedeki tick sayısı (EnterWorldResponse.tick_rate).
    public static void TickHizi(int hz)
    {
        double yeni = 1.0 / Mathf.Clamp(hz <= 0 ? 10 : hz, 1, 60);
        if (System.Math.Abs(yeni - _tickSn) > 1e-9) _hazir = false;
        _tickSn = yeni;
    }

    public static double TickSn => _tickSn;
    public static uint SonTick => _sonTick;

    static double Simdi => Time.GetTicksUsec() / 1e6;

    /// Bir WorldUpdate geldi.
    public static void Gelen(uint tick)
    {
        double fark = Simdi - tick * _tickSn;
        // İlk paket ya da saat koptu (sunucu yeniden başladı, uzun kopma): baştan kur.
        if (!_hazir || System.Math.Abs(fark - _fark) > 2.0)
        {
            _fark = fark;
            _hazir = true;
            _sonTick = tick;
            return;
        }
        if (fark < _fark) _fark = fark;                       // daha hızlı paket: saat ileri
        else _fark += (fark - _fark) * 0.01;                  // yavaş sürüklenme (saat kayması, ağ yavaşladı)
        if (tick > _sonTick) _sonTick = tick;
    }

    /// Yeniden bağlanma / dünyadan çıkış: saat baştan kurulsun.
    public static void Sifirla()
    {
        _hazir = false;
        _sonTick = 0;
    }

    /// Şu an çizilmesi gereken sunucu tick'i (kesirli).
    public static double CizimTick
    {
        get
        {
            if (!_hazir) return _sonTick;
            return (Simdi - _fark) / _tickSn - AraGecikmeMs / 1000.0 / _tickSn;
        }
    }
}
