// Grafik kademesini cihaza göre seçen ve gerektiğinde düşürmeyi öneren izleyici (Main.cs ekler).
//
// 0. Zayıf cihaz (GraphicsQuality.ZayifCihaz: Vulkan yok, giriş seviyesi ekran kartı ya da az bellek): kademe hiç
//    kaydedilmemişse ölçülmeden Düşük seçilir ve oyun ilk açılışta da Düşük'te başlar.
// 1. İlk girişte ölçüm: kademe hiç kaydedilmemişse (Settings.HasGraphicsLevel) oyuncu dünyaya ilk girdiğinde, bütün
//    haritalar kurulduktan sonra Yüksek kademe geçici uygulanır; ilk 3 sn atlanır, 6 sn ölçülür. 50 FPS üstü Yüksek,
//    35-50 Orta, altı Düşük. Sonuç kaydedilir; oyuncu Ayarlar'dan seçerse onun seçimi geçerli.
//    Telefonda otomatik seçim en çok Orta (OtoTavan): 9 sn'lik ölçüm soğuk telefonun tepe hızını görür, ısınmayı
//    göremez; güçlü telefon (Galaxy S24 FE) Yüksek'i 60 FPS çizip dakikalar sonra ısınıyordu. Yüksek yalnız oyuncu
//    seçince. Eskiden otomatik Yüksek seçilmiş telefon ilk açılışta bir kez Orta'ya alınır.
//    Otomatik seçilmiş kademe başka çizicide ölçülmüşse (0.104.0'da Compatibility → Mobile) bir kez yeniden ölçülür.
// 2. Akıcılık koruması (GrafikIzleyici.Akici.cs): kare hızı hedefin altında kalınca 3B görüntü basamak basamak hafifler.
//    Düşük FPS: koruma da yetmezse, oyunda son 30 sn'nin ortalaması hedefin (HedefFps) %80'inin altındaysa "grafiği düşürelim mi?" (kademeyi oyun seçmişse sormadan iner).
//    Haritaya girişten / bekleme perdesinden sonraki ilk 20 sn, arka planda geçen süre ve yükleme takılmaları sayılmaz.
// 3. Isınma (Android 10+): PowerManager.getCurrentThermalStatus 15 sn'de bir okunur. Android 11+'ta yanında
//    getThermalHeadroom (10 sn sonrası için tahmin; 1,0 = ağır kısılma sınırı) okunur ve erken uyarır: 0,85 ve üstü
//    durum 2, 1,0 ve üstü durum 3 sayılır; geri dönüş için 0,75'in altına inmesi beklenir. İkisinden yükseği geçerli.
//    "Isınınca otomatik düşür" açıkken (Settings.IsinmaOto, varsayılan): durum 2 ve üstünde soru sormadan 3B ölçek her
//    okumada 0,1 iner (en az 0,6); ölçek dibe inip hâlâ sıcaksa ya da durum 3 ve üstündeyse FPS 30'a çekilir. Durum 0-1'de 60 sn kalınca her okumada 0,1 geri
//    çıkılır (FPS tavanı ilk adımda kalkar), oyuncunun kademesine varınca sınır silinir. Kayıtlı kademe değişmez
//    (GraphicsQuality.TermalSinir). Kapalıyken eski davranış: "orta" (2) ve üstünde düşürme sorusu.
// Soru oyun oturumu başına (uygulama açıkken) en çok bir kez sorulur; Düşük'teyken sorulmaz.
// Otomatik testlerde (--oto-test) kapalıdır; --grafik-oto açar (DevAutomation → GrafikOtoTest).

using System;
using Godot;
using Mmo.Net;

public partial class GrafikIzleyici : Node
{
    public static GrafikIzleyici Instance { get; private set; }

    // Ölçüm
    const double OlcumBekle = 3.0, OlcumSure = 6.0;
    const float YuksekEsik = 50f, DengeliEsik = 35f;
    // Düşük FPS
    const int Pencere = 30;            // sn
    const double Sakin = 20.0;         // girişten sonra sayılmayan süre (sn)
    const float Oran = 0.8f;
    const double TakilmaSn = 0.5;      // bundan uzun kare: yükleme, pencereyi baştan say
    // Isınma
    const double IsiAralik = 15.0;
    const int IsiEsik = 2;             // THERMAL_STATUS_MODERATE
    const int AgirEsik = 3;            // THERMAL_STATUS_SEVERE: FPS tavanı
    const int PayTahminSn = 10;        // getThermalHeadroom kaç sn sonrasını tahmin etsin
    const float PayEsik = 0.85f, PayAgir = 1f, PaySerin = 0.75f;
    const float OlcekAdim = 0.1f, MinOlcek = 0.6f;
    const int IsiFps = 30;
    const double SerinBekle = 60.0;    // durum 0-1'de bu kadar kalınca geri dönüş başlar
    public const string IsiNotu = "Telefon ısındı, grafik geçici olarak düşürüldü";
    public const string DonusNotu = "Telefon soğudu, grafik eski haline döndü";

    /// Deneme için: ölçülen FPS'in yerine geçer / termal durumu taklit eder (yalnız --grafik-oto).
    public static float? TestFps;
    public static int? TestIsi;
    /// Deneme için: getThermalHeadroom değerini taklit eder.
    public static float? TestPay;
    /// Deneme için: masaüstünde de telefon gibi davran (otomatik seçimin Orta tavanı).
    public static bool TestTelefon;
    /// Deneme için: termal okuma aralığı (sn); null = 15 sn.
    public static double? TestIsiAralik;

    /// Korumanın ve düşürme sorusunun tutturmaya çalıştığı hız. Oyuncu 90 ya da 120 seçse de 60: ekstra kare için görüntü bozulmaz.
    static float HedefFps => Engine.MaxFps > 0 ? Mathf.Min(Engine.MaxFps, 60) : 60;

    enum Olcum { Yok, Bekliyor, Isiniyor, Olcuyor }
    Olcum _olcum = Olcum.Yok;
    double _olcumT;
    int _olcumKare;

    // Düşük FPS penceresi: saniyelik kova (kare sayısı, süre)
    readonly int[] _kare = new int[Pencere];
    readonly double[] _sure = new double[Pencere];
    int _kova, _dolu, _kovaKare;
    double _kovaSure, _sakin = Sakin;

    bool _soruldu, _soruBekliyor, _odak = true, _kapali;
    string _soruNeden;
    double _isiT = IsiAralik;
    GodotObject _guc;      // android.os.PowerManager
    bool _isiYok, _payYok;
    int _seviye = -1;      // durum ve headroom'un birleşimi: sınır kararları buna bakar
    bool _tavanNotu;       // eski otomatik Yüksek Orta'ya alındı, oyuna girince söylenecek
    int? _sonHarita;
    double _serinT;        // ısınma sınırı varken durum 0-1'de geçen süre
    bool _isiNotu;         // bu düşürmede not gösterildi mi

    /// Isınma sınırı şu an uygulanıyor mu?
    public static bool SinirVar => GraphicsQuality.TermalOlcek != null || GraphicsQuality.TermalFps != null;

    /// İlk girişteki ölçüm bekliyor ya da sürüyor mu?
    public bool OlcumSuruyor => _olcum != Olcum.Yok;

    /// Ölçüm şu an Yüksek kademeyi deniyor mu? (Fotoğraf modu bu sırada açılmaz.)
    public bool OlcumAktif => _olcum is Olcum.Isiniyor or Olcum.Olcuyor;

    /// Otomatik seçimin çıkabileceği en yüksek kademe: telefonda Orta (ısınma), masaüstünde Yüksek.
    static GraphicsQuality.Level OtoTavan => TestTelefon || OS.GetName() == "Android"
        ? GraphicsQuality.Level.Dengeli : GraphicsQuality.Level.Yuksek;

    /// Ölçülen FPS'e göre otomatik kademe (telefon tavanı dahil).
    public static GraphicsQuality.Level OtoKademe(float fps)
    {
        var lv = fps > YuksekEsik ? GraphicsQuality.Level.Yuksek
            : fps >= DengeliEsik ? GraphicsQuality.Level.Dengeli
            : GraphicsQuality.Level.PilTasarrufu;
        return lv > OtoTavan ? OtoTavan : lv;
    }

    /// Eski sürümde ölçümün seçtiği Yüksek'i tavana indirir. Oyuncunun kendi seçimine (GraphicsAutoFps < 0) dokunmaz.
    public bool OtoTavanUygula()
    {
        if (!Settings.HasGraphicsLevel || Settings.GraphicsAutoFps <= 0 || GraphicsQuality.Current <= OtoTavan) return false;
        GD.Print($"[Grafik] otomatik {GraphicsQuality.Current} → {OtoTavan} (telefonda ısınma tavanı)");
        GraphicsQuality.Set(OtoTavan);
        _tavanNotu = true;
        return true;
    }

    /// Son okunan termal durum (-1 okunamıyor). Test ve günlük için.
    public int SonIsi { get; private set; } = -1;

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        bool oto = Array.IndexOf(args, "--oto-test") >= 0;
        bool deneme = Array.IndexOf(args, "--grafik-oto") >= 0 || Array.IndexOf(args, "--akici-koruma") >= 0;
        _kapali = oto && !deneme;
        if (_kapali) { _isiYok = OS.GetName() != "Android"; return; }
        string cizici = GraphicsQuality.Cizici;
        if (!Settings.HasGraphicsLevel && !deneme && GraphicsQuality.ZayifCihaz(out var neden))
        {
            // Ölçmeden Düşük: zayıf telefonda Yüksek'i 9 sn denemek bile takılır ve ısıtır.
            GraphicsQuality.Set(GraphicsQuality.Level.PilTasarrufu);
            Settings.GraphicsAutoFps = 0;
            Settings.GraphicsRenderer = cizici;
            GD.Print($"[Grafik] zayıf cihaz ({neden}) → Düşük, ölçüm yok");
        }
        else if (!Settings.HasGraphicsLevel || deneme) _olcum = Olcum.Bekliyor;
        else if (Settings.GraphicsAutoFps > 0 && Settings.GraphicsRenderer != cizici)
        {
            GD.Print($"[Grafik] otomatik kademe '{Settings.GraphicsRenderer}' çizicide seçilmişti, '{cizici}' için yeniden ölçülecek");
            _olcum = Olcum.Bekliyor;
        }
        else OtoTavanUygula();
        _isiYok = OS.GetName() != "Android";
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationPaused || what == NotificationApplicationFocusOut) _odak = false;
        else if (what == NotificationApplicationResumed || what == NotificationApplicationFocusIn) { _odak = true; Sifirla(); }
    }

    /// Oyuncu Ayarlar'dan kademe seçti: süren ölçüm bırakılır (onun seçimi geçerli).
    public void OyuncuSecti()
    {
        if (_olcum != Olcum.Yok) GD.Print("[Grafik] oyuncu kademe seçti, otomatik ölçüm bırakıldı");
        _olcum = Olcum.Yok;
        Settings.GraphicsAutoFps = -1;
        AkiciSifirla();
        Sifirla();
    }

    /// Deneme için: "oturumda bir kez" hakkını yeniler.
    public void SoruSifirla()
    {
        _soruldu = false;
        _soruBekliyor = false;
        Sifirla();
    }

    void Sifirla()
    {
        FpsPencereSil();
        _sakin = Sakin;
        AkiciBasla();
    }

    void FpsPencereSil() => (_dolu, _kova, _kovaKare, _kovaSure) = (0, 0, 0, 0);

    public override void _Process(double delta)
    {
        if (_kapali) return;
        // Fotoğraf modu en yüksek kaliteye geçer: ölçüm ve düşük FPS sorusu o sırada beklesin.
        if (FotoModu.Acik) { Sifirla(); return; }
        // Boşta pil ekranı FPS'i 10'a indirir ve 3B'yi kapatır: o sırada ve kapandıktan hemen sonra ölçüm yok.
        if (PilEkrani.Acik || PilEkrani.YeniKapandi) { Sifirla(); return; }
        var ui = GameUI.Instance;
        bool oyunda = ui != null && ui.InGame && NetworkManager.Instance?.Client?.State == ClientState.InWorld
            && !WorldBuilder.YuklemeEkraniAcik;

        if (_olcum != Olcum.Yok) { OlcumAdim(delta, oyunda, ui); return; }

        if (!oyunda || !_odak) { Sifirla(); return; }
        if (_tavanNotu && !ui.IsBusy)
        {
            _tavanNotu = false;
            ui.Toast("Telefon ısınmasın diye grafik Orta yapıldı (Menü → Ayarlar)", 6);
        }
        // Isınınca otomatik düşürme pencere/bekleme açıkken de sürer (telefon ısınmaya devam eder).
        OtoIsiAdim(delta, ui);

        if (ui.ModalOpen || ui.IsBusy) { Sifirla(); return; }

        // Harita değişti (geçit, ışınlanma): yeni harita kurulurken takılır, baştan say.
        int? harita = LocalPlayer.Instance != null
            ? GameDB.MapAt(LocalPlayer.Instance.GlobalPosition.X, LocalPlayer.Instance.GlobalPosition.Z)?.Id
            : null;
        if (harita != _sonHarita) { _sonHarita = harita; Sifirla(); }

        // Önce kendiliğinden hafifler (GrafikIzleyici.Akici.cs); soru ancak o da yetmezse.
        bool akiciVar = AkiciAdim(delta);

        if (_soruBekliyor) { Sor(ui); return; }
        if (_soruldu || (GraphicsQuality.Etkin == GraphicsQuality.Level.PilTasarrufu && GraphicsQuality.OzelSayisi == 0)) return;

        // Isınma sınırı varken FPS düşüşü ısınmadandır, onu sınır çözer: soru sorulmaz.
        // Akıcılık koruması daha hafifleyebiliyorsa önce o denesin.
        if (akiciVar) FpsPencereSil();
        else if (!SinirVar) FpsAdim(delta);
        if (!Settings.IsinmaOto) IsiAdim(delta);
    }

    // ------------------------------------------------------------ ilk girişte ölçüm

    void OlcumAdim(double delta, bool oyunda, GameUI ui)
    {
        if (!oyunda || !_odak)
        {
            if (_olcum != Olcum.Bekliyor)
            {
                // Ölçüm yarıda kaldı (çıkış, arka plan): kayıtlı kademeye dön, sonra baştan.
                GraphicsQuality.Apply();
                _olcum = Olcum.Bekliyor;
            }
            return;
        }
        switch (_olcum)
        {
            case Olcum.Bekliyor:
                if (!WorldBuilder.TumuKuruldu || ui.ModalOpen) return;
                AkiciSifirla();
                GraphicsQuality.Apply(GraphicsQuality.Level.Yuksek);   // ayar dosyasına yazmaz
                Engine.MaxFps = 60;   // oyuncunun 30 FPS sınırı ölçümü yanıltmasın
                _olcum = Olcum.Isiniyor;
                _olcumT = 0;
                GD.Print("[Grafik] ilk giriş ölçümü başladı (Yüksek)");
                break;
            case Olcum.Isiniyor:
                _olcumT += delta;
                if (_olcumT >= OlcumBekle) { _olcum = Olcum.Olcuyor; _olcumT = 0; _olcumKare = 0; }
                break;
            case Olcum.Olcuyor:
                _olcumT += delta;
                _olcumKare++;
                if (_olcumT < OlcumSure) break;
                float fps = TestFps ?? (float)(_olcumKare / _olcumT);
                var lv = OtoKademe(fps);
                GraphicsQuality.Set(lv);
                Settings.GraphicsAutoFps = Mathf.Max(fps, 0.1f);
                Settings.GraphicsRenderer = GraphicsQuality.Cizici;
                _olcum = Olcum.Yok;
                Sifirla();
                GD.Print($"[Grafik] ilk giriş ölçümü: {fps:0.0} FPS → {lv}");
                ui.Toast($"Grafik otomatik seçildi: {GraphicsQuality.Names[(int)lv]}", 5);
                break;
        }
    }

    // ------------------------------------------------------------ düşük FPS

    void FpsAdim(double delta)
    {
        if (delta > TakilmaSn) { Sifirla(); return; }
        if (_sakin > 0) { _sakin -= delta; return; }
        _kovaKare++;
        _kovaSure += delta;
        if (_kovaSure < 1.0) return;
        _kare[_kova] = _kovaKare;
        _sure[_kova] = _kovaSure;
        _kova = (_kova + 1) % Pencere;
        _dolu = Math.Min(Pencere, _dolu + 1);
        _kovaKare = 0;
        _kovaSure = 0;
        if (_dolu < Pencere) return;

        int k = 0;
        double s = 0;
        for (int i = 0; i < Pencere; i++) { k += _kare[i]; s += _sure[i]; }
        float fps = TestFps ?? (float)(k / s);
        float hedef = HedefFps;
        if (fps < hedef * Oran)
        {
            GD.Print($"[Grafik] son {Pencere} sn ortalama {fps:0.0} FPS (hedef {hedef}) → düşürme önerisi");
            _soruNeden = $"Son {Pencere} saniyede oyun ortalama {fps:0} FPS'te kaldı (hedef {hedef:0}).";
            _soruBekliyor = true;
        }
    }

    // ------------------------------------------------------------ ısınma: otomatik düşürme

    void OtoIsiAdim(double delta, GameUI ui)
    {
        if (!Settings.IsinmaOto)
        {
            if (SinirVar) SinirKaldir("anahtar kapandı", null);
            return;
        }
        if (_isiYok && TestIsi == null) return;
        double aralik = TestIsiAralik ?? IsiAralik;
        float taban = GraphicsQuality.P.Olcek3D;   // oyuncunun kademesinin ölçeği (sınırsız)
        float simdi = Mathf.Min(GraphicsQuality.TermalOlcek ?? taban, taban);
        if (SinirVar && _seviye is >= 0 and < IsiEsik)
        {
            _serinT += delta;
            if (_serinT >= SerinBekle)
            {
                // Soğudu: bir adım geri, sonraki adım bir okuma aralığı sonra. FPS tavanı ilk adımda kalkar.
                _serinT = SerinBekle - aralik;
                float ileri = Yuvarla(simdi + OlcekAdim);
                if (ileri >= taban - 0.001f) { SinirKaldir($"termal durum {_seviye}", ui); return; }
                GraphicsQuality.TermalSinir(ileri, null);
                GD.Print($"[Grafik] termal durum {_seviye} → geri dönüş: ölçek {ileri:0.00}");
                return;
            }
        }
        _isiT -= delta;
        if (_isiT > 0) return;
        _isiT = aralik;
        int d = SeviyeOku();
        if (d < 0) return;
        if (d >= IsiEsik)
        {
            _serinT = 0;
            float yeni = Mathf.Max(MinOlcek, Yuvarla(simdi - OlcekAdim));
            // Ölçek dipteyken hâlâ sıcaksa geriye kalan en büyük yük kare hızı: işlemciyi de ekran kartını da yarıya indirir.
            bool dipte = simdi <= MinOlcek + 0.001f;
            int? fps = d >= AgirEsik || dipte ? IsiFps
                : Settings.FpsSiniri > 60 ? Math.Min(60, GraphicsQuality.TermalFps ?? 60)   // önce 60'ın üstü gider
                : GraphicsQuality.TermalFps;
            if (yeni >= simdi - 0.001f && fps == GraphicsQuality.TermalFps && SinirVar) return;
            GraphicsQuality.TermalSinir(yeni, fps);
            GD.Print($"[Grafik] termal durum {d} → ölçek {yeni:0.00}, fps {(fps?.ToString() ?? "kademe")} " +
                     $"(kayıtlı {GraphicsQuality.Current})");
            if (!_isiNotu) { _isiNotu = true; ui.Toast(IsiNotu, 5); }
        }
    }

    static float Yuvarla(float v) => Mathf.Round(v * 100f) / 100f;

    void SinirKaldir(string neden, GameUI ui)
    {
        GraphicsQuality.TermalSinir(null, null);
        _serinT = 0;
        if (_isiNotu) ui?.Toast(DonusNotu, 4);
        _isiNotu = false;
        GD.Print($"[Grafik] ısınma sınırı kalktı ({neden}) → {GraphicsQuality.Etkin}, ölçek {GraphicsQuality.EtkinOlcek:0.00}");
    }

    /// Deneme için: ısınma sınırını ve sayaçları sıfırlar.
    public void IsiSifirla()
    {
        if (SinirVar) GraphicsQuality.TermalSinir(null, null);
        _serinT = 0;
        _isiNotu = false;
        _isiT = 0;
        SonIsi = -1;
        _seviye = -1;
    }

    // ------------------------------------------------------------ ısınma: soru (anahtar kapalıyken)

    void IsiAdim(double delta)
    {
        if (_isiYok && TestIsi == null) return;
        _isiT -= delta;
        if (_isiT > 0) return;
        _isiT = TestIsiAralik ?? IsiAralik;
        int d = SeviyeOku();
        if (d < 0) return;
        if (d >= IsiEsik)
        {
            GD.Print($"[Grafik] termal durum {d} → düşürme önerisi");
            _soruNeden = "Telefon ısınıyor.";
            _soruBekliyor = true;
        }
    }

    /// Termal durum ile headroom tahmininin birleşimi (0-6, okunamazsa -1). SonIsi ham durum olarak kalır (performans
    /// özeti sunucuya onu yazar). Sınır varken headroom 0,75-0,85 arasındaysa yeni düşürme olmaz ama
    /// geri dönüş sayacı da baştan başlar.
    int SeviyeOku()
    {
        int durum = TestIsi ?? IsiOku();
        SonIsi = durum;
        float pay = TestPay ?? (TestIsi == null ? PayOku() : float.NaN);
        int d = durum;
        if (pay >= PayAgir) d = Math.Max(d, AgirEsik);
        else if (pay >= PayEsik) d = Math.Max(d, IsiEsik);
        else if (pay >= PaySerin && SinirVar) _serinT = 0;
        if (d >= IsiEsik && d != _seviye) GD.Print($"[Grafik] ısınma seviyesi {d} (durum {durum}, headroom {pay:0.00})");
        _seviye = d;
        return d;
    }

    /// Android PowerManager.getThermalHeadroom (API 30+): 0 serin, 1,0 ağır kısılma sınırı. NaN: cihaz vermiyor, henüz
    /// yeterli örnek yok ya da 10 sn'den sık soruldu. Yöntem yoksa bir daha denenmez.
    float PayOku()
    {
        if (_payYok || _isiYok || _guc == null) return float.NaN;
        try
        {
            var v = _guc.Call("getThermalHeadroom", PayTahminSn);
            if (v.VariantType == Variant.Type.Float) return v.AsSingle();
        }
        catch (Exception e)
        {
            GD.PushWarning("[Grafik] headroom okunamadı: " + e.Message);
        }
        _payYok = true;
        return float.NaN;
    }

    /// Android PowerManager.getCurrentThermalStatus (API 29+): 0 yok, 1 hafif, 2 orta, 3 ağır, 4 kritik, 5 acil,
    /// 6 kapanma. Okunamazsa -1 ve bir daha denenmez.
    int IsiOku()
    {
        try
        {
            if (_guc == null)
            {
                if (!Engine.HasSingleton("AndroidRuntime")) { _isiYok = true; return -1; }
                var rt = Engine.GetSingleton("AndroidRuntime");
                var act = rt.Call("getActivity").AsGodotObject();
                _guc = act?.Call("getSystemService", "power").AsGodotObject();
                if (_guc == null) { _isiYok = true; return -1; }
            }
            var v = _guc.Call("getCurrentThermalStatus");
            if (v.VariantType != Variant.Type.Int) { _isiYok = true; return -1; }
            return v.AsInt32();
        }
        catch (Exception e)
        {
            GD.PushWarning("[Grafik] termal durum okunamadı: " + e.Message);
            _isiYok = true;
            return -1;
        }
    }

    // ------------------------------------------------------------ soru

    void Sor(GameUI ui)
    {
        _soruBekliyor = false;
        _soruldu = true;
        var simdi = GraphicsQuality.Etkin;
        bool ozel = GraphicsQuality.OzelSayisi > 0;
        if (simdi == GraphicsQuality.Level.PilTasarrufu && !ozel) return;
        // Düşük'te satırları kendisi yükseltmişse öneri, Düşük'ün kendi değerlerine dönmek.
        var alt = (GraphicsQuality.Level)Math.Max(0, (int)simdi - 1);
        // Kademeyi oyun seçmişse (oyuncu değil) sormadan iner.
        if (Settings.IsinmaOto && Settings.GraphicsAutoFps > 0)
        {
            AkiciSifirla();
            GraphicsQuality.Set(alt);
            Sifirla();
            _soruldu = false;
            ui.Toast($"Oyun akıcı olsun diye grafik {GraphicsQuality.Names[(int)alt]} yapıldı (Menü → Ayarlar)", 6);
            GD.Print($"[Grafik] otomatik kademe indi: {alt}");
            return;
        }
        ui.ShowConfirm("Grafik ayarını düşürelim mi?",
            $"{_soruNeden}\n" + (simdi == alt ? "Ayrıntılı ayarları Düşük'ün hazır değerlerine döndürelim mi? "
                : $"Grafiği {GraphicsQuality.Names[(int)simdi]} → {GraphicsQuality.Names[(int)alt]} yapalım mı? " +
                  (ozel ? "Ayrıntılı ayarlardaki seçimlerin de sıfırlanır. " : "")) +
            "Menü → Ayarlar'dan istediğin zaman değiştirebilirsin.",
            "Düşür", () =>
            {
                AkiciSifirla();
                GraphicsQuality.Set(alt);
                Settings.GraphicsAutoFps = -1;
                ui.Toast($"Grafik: {GraphicsQuality.Names[(int)alt]}");
                GD.Print($"[Grafik] oyuncu kabul etti: {alt}");
            });
    }
}
