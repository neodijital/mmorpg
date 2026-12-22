// Performans özeti: oyun dünyadayken her 50 sn'de bir son dönemin kare hızını, ısınmayı, belleği ve pili sunucuya
// gönderir (PerfSummary; sunucu server/internal/game/perf.go, performans_ozetleri tablosu, 1 hafta tutulur).
// Amaç: telefonlarda oyunun gerçekte nasıl çalıştığını görmek (hangi cihazda kaç FPS, ne zaman ısınıyor, nerede
// takılıyor). Kişisel bilgi yok: cihaz modeli, ekran kartı, bellek, Android sürümü ve oyunun kendi sayıları.
//   - Sayılan süre: dünyadayken, uygulama öndeyken; pil ekranı (10 FPS) ve fotoğraf modu açıkken sayılmaz.
//     Yükleme ekranı ve 1 sn'den uzun kareler ortalamaya girmez.
//   - Cihaz bilgisi bağlantının ilk özetinde gider; sunucu sonrakilere aynısını yazar.
//   - Son çökmenin özeti (CokmeKaydi.Bekleyen) oturumun ilk özetinde bir kez gider.
// Maliyet: mesaj ~80-150 bayt, 50 sn'de bir; kare başına yalnız bir dizi yazımı.

using System;
using System.IO;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class PerformansOzeti : Node
{
    public const double Aralik = 50.0;       // sn
    const double YuklemeKaresi = 1.0;        // bundan uzun kare sayılmaz (yükleme)
    const double TakilmaMs = 100.0;

    /// Deneme için: aralığı kısaltır (komut satırında "-- --perf-aralik=5").
    public static double? TestAralik;
    /// En son gönderilen özet (deneme ve günlük için).
    public static PerfSummary Son { get; private set; }

    readonly float[] _kareMs = new float[4096];
    int _kare;
    double _sure, _toplamMs, _enUzunMs;
    int _takilma;
    bool _odak = true, _cihazGitti;
    GameClient _client;

    // Android pil bilgisi (BatteryManager); okunamazsa bir daha denenmez
    GodotObject _pil;
    bool _pilYok;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _pilYok = OS.GetName() != "Android";
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--perf-aralik=") && double.TryParse(a["--perf-aralik=".Length..],
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sn))
                TestAralik = sn;
    }

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationApplicationPaused:
                _odak = false;
                CokmeKaydi.OturumAcik(false);   // arka planda sistemin kapatması çökme sayılmasın
                break;
            case NotificationApplicationResumed:
                _odak = true;
                CokmeKaydi.OturumAcik(true);
                break;
            case NotificationWMCloseRequest:
            case NotificationPredelete:   // oyun kapanırken ağaç silinir (GetTree().Quit dahil)
                CokmeKaydi.OturumAcik(false);
                break;
        }
    }

    public override void _Process(double delta)
    {
        var client = NetworkManager.Instance?.Client;
        if (client != _client) { _client = client; _cihazGitti = false; Sifirla(); }
        if (client == null || client.State != ClientState.InWorld) { _cihazGitti = false; Sifirla(); return; }
        if (!_odak || WorldBuilder.YuklemeEkraniAcik || PilEkrani.Acik || FotoModu.Acik || delta >= YuklemeKaresi) return;

        float ms = (float)(delta * 1000.0);
        if (_kare < _kareMs.Length) _kareMs[_kare] = ms;
        _kare++;
        _toplamMs += ms;
        _sure += delta;
        if (ms > _enUzunMs) _enUzunMs = ms;
        if (ms > TakilmaMs) _takilma++;
        if (_sure >= (TestAralik ?? Aralik)) Gonder(client);
    }

    void Sifirla()
    {
        _kare = 0;
        _sure = _toplamMs = _enUzunMs = 0;
        _takilma = 0;
    }

    void Gonder(GameClient client)
    {
        int n = Math.Min(_kare, _kareMs.Length);
        var oz = new PerfSummary
        {
            PeriodSec = (int)Math.Round(_sure),
            Tier = (int)GraphicsQuality.Etkin,
            Scale3D = GraphicsQuality.EtkinOlcek,
            FpsCap = GraphicsQuality.EtkinFps,
            ThermalLimited = GraphicsQuality.TermalOlcek.HasValue || GraphicsQuality.TermalFps.HasValue,
            AvgFps = _toplamMs > 0 ? (float)(_kare * 1000.0 / _toplamMs) : 0f,
            Low1Fps = YuzdeBirFps(n),
            MaxFrameMs = (float)_enUzunMs,
            Hitches = _takilma,
            Thermal = GrafikIzleyici.Instance?.SonIsi ?? -1,
            MemMb = BellekMb(),
            VramMb = (int)(Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024 * 1024)),
            Nearby = WorldView.Instance?.Count ?? 0,
        };
        Pil(out float yuzde, out bool sarj);
        oz.Battery = yuzde;
        oz.Charging = sarj;
        if (!_cihazGitti)
        {
            oz.DeviceModel = OS.GetModelName() ?? "";
            oz.Gpu = RenderingServer.GetVideoAdapterName() ?? "";
            var mem = OS.GetMemoryInfo();
            oz.RamMb = mem.TryGetValue("physical", out var ph) ? (int)(ph.AsInt64() / (1024 * 1024)) : 0;
            oz.Os = $"{OS.GetName()} {OS.GetVersion()}".Trim();
            oz.Renderer = GraphicsQuality.Cizici ?? "";
            oz.AppVersion = $"{Settings.AppVersionName} ({Settings.AppVersionCode})";
            if (CokmeKaydi.Bekleyen is string c) oz.Crash = c;
        }
        client.SendPerf(oz);
        if (oz.Crash.Length > 0) CokmeKaydi.Gonderildi();
        _cihazGitti = true;
        Son = oz;
        GD.Print($"[Perf] {oz.PeriodSec} sn: ort {oz.AvgFps:0.0} FPS, %1 {oz.Low1Fps:0.0}, en uzun {oz.MaxFrameMs:0} ms, " +
                 $"takılma {oz.Hitches}, ısı {oz.Thermal}, bellek {oz.MemMb} MB" + (oz.Crash.Length > 0 ? ", çökme özeti gitti" : ""));
        Sifirla();
    }

    /// En yavaş %1 karenin ortalamasından FPS.
    float YuzdeBirFps(int n)
    {
        if (n == 0) return 0f;
        var kopya = new float[n];
        Array.Copy(_kareMs, kopya, n);
        Array.Sort(kopya);
        int k = Math.Max(1, n / 100);
        double t = 0;
        for (int i = n - k; i < n; i++) t += kopya[i];
        return t > 0 ? (float)(k * 1000.0 / t) : 0f;
    }

    /// Oyunun kullandığı bellek (MB). Linux/Android: sürecin RSS'i (/proc/self/statm); başka yerde Godot + .NET yığını.
    static int BellekMb()
    {
        try
        {
            if (File.Exists("/proc/self/statm"))
            {
                var p = File.ReadAllText("/proc/self/statm").Split(' ');
                if (p.Length > 1 && long.TryParse(p[1], out long sayfa)) return (int)(sayfa * 4096 / (1024 * 1024));
            }
        }
        catch { }
        return (int)((OS.GetStaticMemoryUsage() + (ulong)GC.GetTotalMemory(false)) / (1024 * 1024));
    }

    /// Android BatteryManager: yüzde (BATTERY_PROPERTY_CAPACITY = 4) ve şarjda mı. Okunamazsa -1.
    void Pil(out float yuzde, out bool sarj)
    {
        yuzde = -1f;
        sarj = false;
        if (_pilYok) return;
        try
        {
            if (_pil == null)
            {
                if (!Engine.HasSingleton("AndroidRuntime")) { _pilYok = true; return; }
                var act = Engine.GetSingleton("AndroidRuntime").Call("getActivity").AsGodotObject();
                _pil = act?.Call("getSystemService", "batterymanager").AsGodotObject();
                if (_pil == null) { _pilYok = true; return; }
            }
            var v = _pil.Call("getIntProperty", 4);
            if (v.VariantType == Variant.Type.Int) yuzde = v.AsInt32();
            var s = _pil.Call("isCharging");
            if (s.VariantType == Variant.Type.Bool) sarj = s.AsBool();
        }
        catch (Exception e)
        {
            GD.PushWarning("[Perf] pil okunamadı: " + e.Message);
            _pilYok = true;
        }
    }
}
