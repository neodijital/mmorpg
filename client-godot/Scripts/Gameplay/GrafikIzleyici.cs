// Grafik kademesini cihaza göre seçen ve gerektiğinde düşürmeyi öneren izleyici (Main.cs ekler).
//
// 0. Zayıf cihaz (GraphicsQuality.ZayifCihaz: Vulkan yok, giriş seviyesi ekran kartı ya da az bellek): kademe hiç
//    kaydedilmemişse ölçülmeden Düşük seçilir ve oyun ilk açılışta da Düşük'te başlar.
// 1. İlk girişte ölçüm: kademe hiç kaydedilmemişse (Settings.HasGraphicsLevel) oyuncu dünyaya ilk girdiğinde, bütün
//    haritalar kurulduktan sonra Yüksek kademe geçici uygulanır; ilk 3 sn atlanır, 6 sn ölçülür. 50 FPS üstü Yüksek,
//    35-50 Orta, altı Düşük. Sonuç kaydedilir; oyuncu Ayarlar'dan seçerse onun seçimi geçerli.
//    Otomatik seçilmiş kademe başka çizicide ölçülmüşse (0.103.0'da Compatibility → Mobile) bir kez yeniden ölçülür.
// 2. Düşük FPS: oyunda son 30 sn'nin ortalaması hedefin (Engine.MaxFps) %80'inin altındaysa "grafiği düşürelim mi?".
//    Haritaya girişten / bekleme perdesinden sonraki ilk 20 sn, arka planda geçen süre ve yükleme takılmaları sayılmaz.
// 3. Isınma (Android 10+): PowerManager.getCurrentThermalStatus 15 sn'de bir okunur; "orta" (2) ve üstünde aynı soru.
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

    /// Deneme için: ölçülen FPS'in yerine geçer / termal durumu taklit eder (yalnız --grafik-oto).
    public static float? TestFps;
    public static int? TestIsi;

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
    bool _isiYok;
    int? _sonHarita;

    /// İlk girişteki ölçüm bekliyor ya da sürüyor mu?
    public bool OlcumSuruyor => _olcum != Olcum.Yok;

    /// Ölçüm şu an Yüksek kademeyi deniyor mu? (Fotoğraf modu bu sırada açılmaz.)
    public bool OlcumAktif => _olcum is Olcum.Isiniyor or Olcum.Olcuyor;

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
        bool deneme = Array.IndexOf(args, "--grafik-oto") >= 0;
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
        _dolu = 0;
        _kova = 0;
        _kovaKare = 0;
        _kovaSure = 0;
        _sakin = Sakin;
    }

    public override void _Process(double delta)
    {
        if (_kapali) return;
        // Fotoğraf modu en yüksek kaliteye geçer: ölçüm ve düşük FPS sorusu o sırada beklesin.
        if (FotoModu.Acik) { Sifirla(); return; }
        // Boşta pil ekranı FPS'i 10'a indirir ve 3B'yi kapatır: o sırada ve kapandıktan hemen sonra ölçüm yok.
        if (PilEkrani.Acik || PilEkrani.YeniKapandi) { Sifirla(); return; }
        var ui = GameUI.Instance;
        bool oyunda = ui != null && ui.InGame && NetworkManager.Instance?.Client?.State == ClientState.InWorld;

        if (_olcum != Olcum.Yok) { OlcumAdim(delta, oyunda, ui); return; }

        if (!oyunda || !_odak || ui.ModalOpen || ui.IsBusy) { Sifirla(); return; }

        // Harita değişti (geçit, ışınlanma): yeni harita kurulurken takılır, baştan say.
        int? harita = LocalPlayer.Instance != null
            ? GameDB.MapAt(LocalPlayer.Instance.GlobalPosition.X, LocalPlayer.Instance.GlobalPosition.Z)?.Id
            : null;
        if (harita != _sonHarita) { _sonHarita = harita; Sifirla(); }

        if (_soruBekliyor) { Sor(ui); return; }
        if (_soruldu || GraphicsQuality.Etkin == GraphicsQuality.Level.PilTasarrufu) return;

        FpsAdim(delta);
        IsiAdim(delta);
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
                GraphicsQuality.Apply(GraphicsQuality.Level.Yuksek);   // ayar dosyasına yazmaz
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
                var lv = fps > YuksekEsik ? GraphicsQuality.Level.Yuksek
                    : fps >= DengeliEsik ? GraphicsQuality.Level.Dengeli
                    : GraphicsQuality.Level.PilTasarrufu;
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
        float hedef = Engine.MaxFps > 0 ? Engine.MaxFps : 60;
        if (fps < hedef * Oran)
        {
            GD.Print($"[Grafik] son {Pencere} sn ortalama {fps:0.0} FPS (hedef {hedef}) → düşürme önerisi");
            _soruNeden = $"Son {Pencere} saniyede oyun ortalama {fps:0} FPS'te kaldı (hedef {hedef:0}).";
            _soruBekliyor = true;
        }
    }

    // ------------------------------------------------------------ ısınma (Android)

    void IsiAdim(double delta)
    {
        if (_isiYok && TestIsi == null) return;
        _isiT -= delta;
        if (_isiT > 0) return;
        _isiT = IsiAralik;
        int d = TestIsi ?? IsiOku();
        SonIsi = d;
        if (d < 0) return;
        if (d >= IsiEsik)
        {
            GD.Print($"[Grafik] termal durum {d} → düşürme önerisi");
            _soruNeden = "Telefon ısınıyor.";
            _soruBekliyor = true;
        }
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
        if (simdi == GraphicsQuality.Level.PilTasarrufu) return;
        var alt = (GraphicsQuality.Level)((int)simdi - 1);
        ui.ShowConfirm("Grafik ayarını düşürelim mi?",
            $"{_soruNeden}\nGrafiği {GraphicsQuality.Names[(int)simdi]} → {GraphicsQuality.Names[(int)alt]} yapalım mı? " +
            "Menü → Ayarlar'dan istediğin zaman değiştirebilirsin.",
            "Düşür", () =>
            {
                GraphicsQuality.Set(alt);
                Settings.GraphicsAutoFps = -1;
                ui.Toast($"Grafik: {GraphicsQuality.Names[(int)alt]}");
                GD.Print($"[Grafik] oyuncu kabul etti: {alt}");
            });
    }
}
