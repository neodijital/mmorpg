// Oyun içi güncelleme. Açılışta login sunucusuna (aynı port, HTTP) "/surum" sorulur; sunucudaki APK'nın kodu
// Settings.AppVersionCode'dan büyükse "Güncelle" sorulur. Basınca APK oyunun içinde, ekranın üstündeki çubukla
// iner (oynamaya devam edilebilir). İnince Android'in kurulum ekranı kendiliğinden açılır: "Güncelle", sonra "Aç".
//
// Neden tamamen sessiz değil: Android, mağaza dışı bir uygulamanın kendini kullanıcıya sormadan kurmasına izin
// vermez; kurulum bitince de uygulamayı kapatır. Kurulum ekranındaki "Aç" oyunu yeni sürümle yeniden açar.
// İlk seferde Android "Bu kaynaktan yüklemeye izin ver" sorar (bir kere açılır). Bunun için APK'da
// REQUEST_INSTALL_PACKAGES izni var (export_presets.cfg → permissions/custom_permissions).
//
// Dosya user://guncelleme/ altına iner; Godot'nun FileProvider'ı (paketadı.fileprovider) onu kurulum ekranına verir.
// Ayar ekranından izin verirken Android oyunu kapatabilir: tam inmiş dosya durduğu için yeniden açılışta
// indirmeden "Kur" sorulur.
//
// Sadece Android'de çalışır (bilgisayarda APK kurulmaz). Denemek için: -- --guncelleme-test

using Godot;

public partial class UpdateChecker : Node
{
    const string Klasor = "user://guncelleme";

    HttpRequest _http, _indir;
    string _base;
    string _ad, _url, _hedef;
    long _boyut;
    bool _test;

    // Ekranın üstündeki çubuk (GameUI'nin üst katmanı; dokunmayı yalnız düğmesi alır).
    Control _panel;
    Label _yazi;
    ProgressBar _bar;
    Button _dugme;
    System.Action _dugmeIs;

    public override void _Ready()
    {
        _test = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--guncelleme-test") >= 0;
        if (OS.GetName() != "Android" && !_test) return;
        SetProcess(false);
        _http = new HttpRequest { Timeout = 8 };
        AddChild(_http);
        _http.RequestCompleted += OnSurum;
        string testHost = null;
#if DEV_ARACLARI
        DevAutomation.Requested(out _, out testHost); // geliştirici testi: --sunucu=...
#endif
        _base = $"http://{(string.IsNullOrEmpty(testHost) ? Settings.ServerHost : testHost)}:{Settings.LoginPort}";
        var err = _http.Request(_base + "/surum");
        if (err != Error.Ok) GD.Print("[GÜNCELLEME] istek atılamadı: " + err);
    }

    /// Çubuğu kurar. GameUI Build() içinde, mesaj kutusundan önce çağırır (mesaj kutusu üstte kalsın).
    public void BuildBar(Control parent)
    {
        var p = new PanelContainer { Name = "GuncellemeCubugu", MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Panel, 22));
        parent.AddChild(p);
        UiKit.Corner(p, 0.5f, 0f, new Vector2(0, 20), new Vector2(1100, 0));
        var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 24);
        p.AddChild(h);
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 10);
        h.AddChild(v);
        _yazi = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.Text);
        _bar = new ProgressBar
        {
            MinValue = 0, MaxValue = 1, Step = 0, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 22), MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var bg = new StyleBoxFlat { BgColor = UiTheme.InputBg };
        bg.SetCornerRadiusAll(11);
        var fg = new StyleBoxFlat { BgColor = UiTheme.Accent };
        fg.SetCornerRadiusAll(11);
        _bar.AddThemeStyleboxOverride("background", bg);
        _bar.AddThemeStyleboxOverride("fill", fg);
        v.AddChild(_bar);
        _dugme = UiKit.Button(h, "", () => _dugmeIs?.Invoke(), UiTheme.AccentDark, UiTheme.FontSmall, 80);
        _dugme.CustomMinimumSize = new Vector2(220, 80);
        _dugme.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        p.Visible = false;
        _panel = p;
    }

    void Goster(string yazi, double? oran, string dugme = null, System.Action dugmeIs = null)
    {
        if (_panel == null) return;
        _panel.Visible = true;
        _yazi.Text = yazi;
        _bar.Visible = oran.HasValue;
        if (oran.HasValue) _bar.Value = oran.Value;
        _dugme.Visible = dugme != null;
        _dugme.Text = dugme ?? "";
        _dugmeIs = dugmeIs;
    }

    void OnSurum(long result, long code, string[] headers, byte[] body)
    {
        if (result != (long)HttpRequest.Result.Success || code != 200)
        {
            GD.Print($"[GÜNCELLEME] sürüm bilgisi alınamadı ({result}/{code})");
            return;
        }
        var json = Json.ParseString(body.GetStringFromUtf8());
        if (json.VariantType != Variant.Type.Dictionary) return;
        var d = json.AsGodotDictionary();
        int kod = d.ContainsKey("kod") ? d["kod"].AsInt32() : 0;
        _ad = d.ContainsKey("ad") ? d["ad"].AsString() : "";
        string dosya = d.ContainsKey("dosya") ? d["dosya"].AsString() : "";
        _boyut = d.ContainsKey("boyut") ? d["boyut"].AsInt64() : 0;
        GD.Print($"[GÜNCELLEME] sunucuda {_ad} ({kod}), bu uygulama {Settings.AppVersionName} ({Settings.AppVersionCode})");
        if (kod <= Settings.AppVersionCode || dosya == "")
        {
            Temizle(null); // güncel: eski indirmeler yer kaplamasın
            return;
        }
        _url = _base + dosya;
        _hedef = $"{Klasor}/{dosya.GetFile()}";

        if (HazirMi())
        {
            GameUI.Instance?.ShowConfirm("Güncelleme hazır",
                $"Diyarlar {_ad} indirilmiş, kurulmayı bekliyor. Sende {Settings.AppVersionName} var.\n\n" +
                "Kur'a basınca kurulum ekranı açılır: önce Güncelle'ye, bitince Aç'a bas.",
                "Kur", Kur);
            return;
        }
        string mb = _boyut > 0 ? $" ({Mb(_boyut)} MB)" : "";
        GameUI.Instance?.ShowConfirm("Yeni sürüm var",
            $"Diyarlar {_ad} çıktı. Sende {Settings.AppVersionName} var.\n\n" +
            $"Güncelle'ye basınca dosya{mb} oyunun içinde iner, bu sırada oynamaya devam edebilirsin. " +
            "İnince kurulum ekranı açılır: önce Güncelle'ye, bitince Aç'a bas; oyun yeni sürümle açılır.",
            "Güncelle", Indir);
    }

    bool HazirMi()
    {
        if (!FileAccess.FileExists(_hedef)) return false;
        using var f = FileAccess.Open(_hedef, FileAccess.ModeFlags.Read);
        return f != null && (_boyut <= 0 || (long)f.GetLength() == _boyut);
    }

    /// Klasördeki, adı "tut" olmayan her dosyayı siler (eski sürümler, yarım indirmeler).
    static void Temizle(string tut)
    {
        using var dir = DirAccess.Open(Klasor);
        if (dir == null) return;
        foreach (var ad in dir.GetFiles())
            if (ad != tut) dir.Remove(ad);
    }

    void Indir()
    {
        if (_indir != null) return;
        DirAccess.MakeDirRecursiveAbsolute(Klasor);
        Temizle(null);
        _indir = new HttpRequest { Timeout = 0, DownloadFile = _hedef + ".part", DownloadChunkSize = 256 * 1024 };
        AddChild(_indir);
        _indir.RequestCompleted += OnIndi;
        var err = _indir.Request(_url);
        if (err != Error.Ok)
        {
            Basarisiz("indirme başlatılamadı: " + err);
            return;
        }
        Goster("Güncelleme iniyor...", 0);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (_indir == null) { SetProcess(false); return; }
        long inen = _indir.GetDownloadedBytes();
        long toplam = _indir.GetBodySize() > 0 ? _indir.GetBodySize() : _boyut;
        double oran = toplam > 0 ? Mathf.Clamp(inen / (double)toplam, 0, 1) : 0;
        string mb = toplam > 0 ? $"  {Mb(inen)} / {Mb(toplam)} MB" : $"  {Mb(inen)} MB";
        _yazi.Text = $"Diyarlar {_ad} iniyor: %{(int)(oran * 100)}{mb}";
        _bar.Value = oran;
    }

    void OnIndi(long result, long code, string[] headers, byte[] body)
    {
        SetProcess(false);
        _indir.QueueFree();
        _indir = null;
        string part = _hedef + ".part";
        if (result != (long)HttpRequest.Result.Success || code != 200)
        {
            Basarisiz($"indirme yarıda kaldı ({result}/{code})");
            return;
        }
        long boy = 0;
        using (var f = FileAccess.Open(part, FileAccess.ModeFlags.Read)) if (f != null) boy = (long)f.GetLength();
        if (boy == 0 || (_boyut > 0 && boy != _boyut))
        {
            Basarisiz($"dosya eksik indi ({boy}/{_boyut})");
            return;
        }
        if (DirAccess.RenameAbsolute(part, _hedef) != Error.Ok)
        {
            Basarisiz("dosya yerine konamadı");
            return;
        }
        GD.Print($"[GÜNCELLEME] indi: {_hedef} ({boy} bayt)");
        Kur();
    }

    void Basarisiz(string neden)
    {
        GD.Print("[GÜNCELLEME] " + neden);
        DirAccess.RemoveAbsolute(_hedef + ".part");
        Goster("Güncelleme inemedi. İnternetini kontrol edip tekrar dene.", null, "Tekrar", Indir);
    }

    /// Android'in kurulum ekranını açar. Kullanıcı vazgeçerse çubuktaki "Kur" ile yeniden açılır.
    void Kur()
    {
        string yol = ProjectSettings.GlobalizePath(_hedef);
        Goster($"Diyarlar {_ad} hazır. Kurulum ekranında Güncelle'ye, sonra Aç'a bas.", 1, "Kur", Kur);
        if (_test && OS.GetName() != "Android")
        {
            GD.Print("[GÜNCELLEME] test: kurulum açılacaktı: " + yol);
            return;
        }
        var err = OS.ShellOpen(yol);
        GD.Print($"[GÜNCELLEME] kurulum ekranı: {err} ({yol})");
        if (err != Error.Ok)
            // Olmazsa eski yol: tarayıcıyla indir, bildirimden kur.
            Goster("Kurulum ekranı açılamadı. Tarayıcıyla indirip bildirimdeki dosyadan kurabilirsin.", null,
                "Tarayıcı", () => OS.ShellOpen(_url));
    }

    static string Mb(long b) => (b / 1048576.0).ToString("0");
}
