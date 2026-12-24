// Hız göstergesi (Ayarlar → Hız göstergesi, varsayılan kapalı): ekranın üst ortasında tek satır. Bir telefonda kasmanın
// ekran kartından mı işlemciden mi geldiği ekran görüntüsünden okunabilsin diye.
//   FPS / hedef · en uzun kare · ekran kartı ve çizim hazırlığı (işlemci) süresi · oyun kodu süresi · çizim çağrısı ve üçgen
//   · kademe, 3B ölçek, akıcılık basamağı, ısı. Süre ölçümü yalnız gösterge açıkken çalışır.

using Godot;

public partial class HizGostergesi : CanvasLayer
{
    public static HizGostergesi Instance { get; private set; }

    Label _yazi;
    bool _gunluk;   // --hiz-gunluk: gösterge açık, her satır günlüğe
    int _kare;
    double _sure, _enUzun, _gpu, _cpu, _oyun;

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        RenderingServer.FramePreDraw -= CizimBasi;
        RenderingServer.FramePostDraw -= CizimSonu;
    }

    ulong _kareBasi, _cizimBasi;
    void CizimBasi()
    {
        _cizimBasi = Time.GetTicksUsec();
        if (_kareBasi > 0) _oyun += (_cizimBasi - _kareBasi) / 1000.0;
    }
    void CizimSonu()
    {
        if (_kareBasi > 0) _cpu += (Time.GetTicksUsec() - _cizimBasi) / 1000.0;
    }

    public override void _Ready()
    {
        Layer = 35;   // oyun arayüzünün (10) üstünde, pil ekranının (40) altında
        ProcessMode = ProcessModeEnum.Always;
        ProcessPriority = -100000;   // karenin ilk _Process'i
        RenderingServer.FramePreDraw += CizimBasi;
        RenderingServer.FramePostDraw += CizimSonu;
        _yazi = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
        _yazi.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _yazi.OffsetTop = 2;
        _yazi.AddThemeFontSizeOverride("font_size", 24);
        _yazi.AddThemeColorOverride("font_color", new Color(1f, 0.95f, 0.6f));
        _yazi.AddThemeColorOverride("font_outline_color", Colors.Black);
        _yazi.AddThemeConstantOverride("outline_size", 6);
        AddChild(_yazi);
        _gunluk = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--hiz-gunluk") >= 0;
        Uygula();
    }

    public void Uygula()
    {
        Visible = Settings.HizGoster || _gunluk;
        SetProcess(Visible);
        RenderingServer.ViewportSetMeasureRenderTime(GetTree().Root.GetViewportRid(), Visible);
        _kareBasi = 0;
        (_kare, _sure, _enUzun, _gpu, _cpu, _oyun) = (0, 0, 0, 0, 0, 0);
        _yazi.Text = "";
    }

    public override void _Process(double delta)
    {
        // Kare başı: oyun kodu (bütün _Process'ler) çizim başlayınca biter, çizim hazırlığı kare gönderilince.
        _kareBasi = Time.GetTicksUsec();
        var vp = GetTree().Root.GetViewportRid();
        _kare++;
        _sure += delta;
        _enUzun = Mathf.Max(_enUzun, delta);
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp);
                if (_sure < 1.0) return;
        int isi = GrafikIzleyici.Instance?.SonIsi ?? -1;
        _yazi.Text = $"{_kare / _sure:0}/{Engine.MaxFps} FPS · en uzun {_enUzun * 1000:0} ms · ekran kartı {_gpu / _kare:0.0} ms · " +
                     $"çizim {_cpu / _kare:0.0} ms · oyun {_oyun / _kare:0.0} ms · " +
                     $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} çağrı, " +
                     $"{Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0} bin üçgen · " +
                     $"{GraphicsQuality.Names[(int)GraphicsQuality.Etkin]}{(GraphicsQuality.OzelSayisi > 0 ? "+özel" : "")} {GraphicsQuality.EtkinOlcek:0.00} b{GrafikIzleyici.Instance?.AkiciBasamak ?? 0} ısı {isi}";
        if (_gunluk) GD.Print("[HIZ] ", _yazi.Text);
        (_kare, _sure, _enUzun, _gpu, _cpu, _oyun) = (0, 0, 0, 0, 0, 0);
    }
}
