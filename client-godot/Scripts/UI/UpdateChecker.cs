// Oyun içi güncelleme. Açılışta login sunucusuna (aynı port, HTTP) "/surum" sorulur; sunucudaki APK'nın kodu
// Settings.AppVersionCode'dan büyükse güncelleme ekranı açılır. Ekran bütün oyunu örter ve kapatılamaz: yeni sürüm
// kurulmadan oynanmaz (Yavuz, 24.12.2026). Sunucu da eski sürümü içeri almaz, oyundakini 1 dakika uyarıp çıkarır
// (server/internal/game/surum.go); o zaman ekranı GameClient.OnVersionOld açar.
// "Güncelle"ye basınca APK oyunun içinde iner, inince Android'in kurulum ekranı kendiliğinden açılır: "Güncelle", sonra "Aç".
//
// Neden tamamen sessiz değil: Android, mağaza dışı bir uygulamanın kendini kullanıcıya sormadan kurmasına izin
// vermez; kurulum bitince de uygulamayı kapatır. Kurulum ekranındaki "Aç" oyunu yeni sürümle yeniden açar.
// İlk seferde Android "Bu kaynaktan yüklemeye izin ver" sorar (bir kere açılır). Bunun için APK'da
// REQUEST_INSTALL_PACKAGES izni var (export_presets.cfg → permissions/custom_permissions).
//
// İndirme Net/ApkIndir.cs'te: kurulu APK'da aynısı olan parçalar oradan kopyalanır, yalnız değişenler iner; yarıda
// kalırsa kaldığı yerden sürer.
//
// Dosya user://guncelleme/ altına iner; Godot'nun FileProvider'ı (paketadı.fileprovider) onu kurulum ekranına verir.
// Ayar ekranından izin verirken Android oyunu kapatabilir: tam inmiş dosya durduğu için yeniden açılışta
// indirmeden "Kur" sorulur.
//
// Sadece Android'de çalışır (bilgisayarda APK kurulmaz). Denemek için: -- --guncelleme-test [--eski-apk=<yol>]

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class UpdateChecker : Node
{
    const string Klasor = "user://guncelleme";

    HttpRequest _http;
    ApkIndir _indir;
    bool _iniyor;
    string _base;
    string _ad, _url, _hedef;
    long _boyut;
    bool _test;

    // Her şeyin üstündeki ekran (altına dokunulmaz).
    CanvasLayer _ekran;
    Label _baslik;
    Label _yazi;
    ProgressBar _bar;
    Button _dugme;
    Action _dugmeIs;

    public override void _Ready()
    {
        _test = Array.IndexOf(OS.GetCmdlineUserArgs(), "--guncelleme-test") >= 0;
        if (OS.GetName() != "Android" && !_test) return;
        SetProcess(false);
        EkranKur();
        NetworkManager.Instance.Client.OnVersionOld += EskiSurum;
        _http = new HttpRequest { Timeout = 8 };
        AddChild(_http);
        _http.RequestCompleted += OnSurum;
        string testHost = null;
#if DEV_ARACLARI
        DevAutomation.Requested(out _, out testHost); // geliştirici testi: --sunucu=...
#endif
        _testHost = testHost;
        SurumSor();
    }
    string _testHost;

    /// Sunucu bu uygulamayı eski bulup içeri almadı ya da oyundan çıkardı.
    void EskiSurum()
    {
        if (_ekran.Visible) return;
        Goster("Sürüm bilgisi alınıyor...", null);
        SurumSor();
    }

    void SurumSor()
    {
        // Adres her seferinde okunur: giriş ekranında sunucu değiştirilmiş olabilir.
        _base = $"http://{(string.IsNullOrEmpty(_testHost) ? Settings.ServerHost : _testHost)}:{Settings.LoginPort}";
        _http.CancelRequest();   // süren soru varsa yenisi geçerli
        var err = _http.Request(_base + "/surum");
        if (err == Error.Ok) return;
        GD.Print("[GÜNCELLEME] istek atılamadı: " + err);
        if (_ekran.Visible) Goster("Güncelleme bilgisi alınamadı. İnternetini kontrol et.", null, "Yeniden Dene", SurumSor);
    }

    /// Açılışta internet yoksa birkaç kez daha sorulur (yoksa oyuncu eski sürümde kalıyordu).
    static readonly double[] TekrarSn = { 10, 30, 60, 120 };
    int _tekrar;
    /// İndirilirken sunucuya daha yeni sürüm geldi (eski dosya silindi): onay verilmişti, yenisi sorulmadan iner.
    bool _sormadanIndir;

    void EkranKur()
    {
        _ekran = new CanvasLayer { Name = "GuncellemeEkrani", Layer = 100, Visible = false };
        AddChild(_ekran);
        var kok = UiKit.Fill(new ColorRect { Theme = UiTheme.Build(), Color = new Color(0, 0, 0, 0.8f) });
        _ekran.AddChild(kok);
        var v = UiKit.Card(kok, 1000, out var panel);
        panel.AddThemeStyleboxOverride("panel", UiDoku.Pencere(44));
        _baslik = UiKit.Title(v, "Yeni sürüm var", UiTheme.FontLarge);
        _yazi = UiKit.Label(v, "", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        _bar = new ProgressBar
        {
            MinValue = 0, MaxValue = 1, Step = 0, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 26), MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var bg = new StyleBoxFlat { BgColor = UiTheme.InputBg };
        bg.SetCornerRadiusAll(13);
        var fg = new StyleBoxFlat { BgColor = UiTheme.Accent };
        fg.SetCornerRadiusAll(13);
        _bar.AddThemeStyleboxOverride("background", bg);
        _bar.AddThemeStyleboxOverride("fill", fg);
        v.AddChild(_bar);
        _dugme = UiKit.Button(v, "", () => _dugmeIs?.Invoke(), UiTheme.AccentDark, UiTheme.FontNormal, 100);
    }

    void Goster(string yazi, double? oran, string dugme = null, Action dugmeIs = null, string baslik = "Yeni sürüm var")
    {
        _ekran.Visible = true;
        _baslik.Text = baslik;
        _yazi.Text = yazi;
        _bar.Visible = oran.HasValue;
        if (oran.HasValue) _bar.Value = oran.Value;
        _dugme.Visible = dugme != null;
        _dugme.Text = dugme ?? "";
        _dugmeIs = dugmeIs;
    }

    public override void _ExitTree()
    {
        _indir?.Dur();   // yarım dosya durur, sonraki açılışta sürer
        if (_ekran != null && NetworkManager.Instance != null) NetworkManager.Instance.Client.OnVersionOld -= EskiSurum;
    }

    /// Oto-test: ekrandaki yazı (kapalıysa boş) ve düğmesine basma.
    public string Yazi => _ekran is { Visible: true } ? _yazi.Text : "";
    public void Bas() => _dugme.EmitSignal(BaseButton.SignalName.Pressed);

    /// Kurulu APK'nın yolu (değişmeyen parçalar oradan alınır); bulunamazsa null, dosyanın tamamı iner.
    static string KuruluApk()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--eski-apk=")) return a["--eski-apk=".Length..];
        if (OS.GetName() != "Android") return null;
        try
        {
            var etkinlik = Engine.GetSingleton("AndroidRuntime")?.Call("getActivity").AsGodotObject();
            string yol = etkinlik?.Call("getPackageCodePath").AsString();
            if (!string.IsNullOrEmpty(yol) && System.IO.File.Exists(yol)) return yol;
        }
        catch (Exception e) { GD.Print("[GÜNCELLEME] kurulu APK sorulamadı: " + e.Message); }
        try
        {
            // Yedek yol: çalışan uygulamanın belleğe açtığı dosyalar arasında kendi APK'sı.
            foreach (var satir in System.IO.File.ReadLines("/proc/self/maps"))
                if (satir.EndsWith("/base.apk")) return satir[satir.IndexOf('/')..];
        }
        catch (Exception e) { GD.Print("[GÜNCELLEME] kurulu APK bulunamadı: " + e.Message); }
        return null;
    }

    async void OnSurum(long result, long code, string[] headers, byte[] body)
    {
        if (result != (long)HttpRequest.Result.Success || code != 200)
        {
            GD.Print($"[GÜNCELLEME] sürüm bilgisi alınamadı ({result}/{code})");
            if (_sormadanIndir)
            {
                _sormadanIndir = false;
                _verilmeyen = null;
                Goster("Güncelleme yarıda kaldı. İnternetini kontrol edip yeniden dene.", null, "Yeniden Dene", YenisiniIndir);
            }
            else if (_ekran.Visible)
                Goster("Güncelleme bilgisi alınamadı. İnternetini kontrol et.", null, "Yeniden Dene", SurumSor);
            else if (result != (long)HttpRequest.Result.Success && _tekrar < TekrarSn.Length)
                GetTree().CreateTimer(TekrarSn[_tekrar++]).Timeout += () => { if (IsInstanceValid(this)) SurumSor(); };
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
        if (kod <= NetworkManager.Instance.Client.AppCode || dosya == "")
        {
            _ekran.Visible = false;
            Temizle(null); // güncel: eski indirmeler yer kaplamasın
            return;
        }
        _url = _base + dosya;
        _hedef = $"{Klasor}/{dosya.GetFile()}";

        if (HazirMi())
        {
            _sormadanIndir = false;
            Goster($"Elvoras Online {_ad} indirilmiş, kurulmayı bekliyor. Sende {Settings.AppVersionName} var.\n\n" +
                "Kur'a basınca kurulum ekranı açılır: önce Güncelle'ye, bitince Aç'a bas.", null, "Kur", Kur, "Güncelleme hazır");
            return;
        }
        Goster($"Elvoras Online {_ad} çıktı. Güncelleme hazırlanıyor...", null);
        var tek = new ApkIndir(new Uri(_base).Host, Settings.LoginPort, dosya, _boyut, KuruluApk());
        await Task.Run(tek.Hazirla);   // ne kadar ineceği soruda yazsın
        if (!IsInstanceValid(this)) return;
        _indir = tek;
        GD.Print($"[GÜNCELLEME] inecek {Mb(tek.Toplam)} MB / {Mb(_boyut)} MB, küçük {tek.Kucuk} {tek.Hata}");
        if (_sormadanIndir)
        {
            _sormadanIndir = false;
            Indir();
            return;
        }
        string mb = _boyut > 0 ? $" ({Mb(tek.Toplam)} MB)" : "";
        Goster($"Elvoras Online {_ad} çıktı. Sende {Settings.AppVersionName} var. Oynamaya devam etmek için güncellemen gerekiyor.\n\n" +
            $"Güncelle'ye basınca dosya{mb} iner ve kurulum ekranı açılır: önce Güncelle'ye, bitince Aç'a bas.",
            null, "Güncelle", Indir);
    }

    void YenisiniIndir()
    {
        // Aynı dosya art arda verilmiyorsa döngüye girme: oyuncu düğmeyle yeniden dener.
        if (_url == _verilmeyen)
        {
            _verilmeyen = null;
            Goster("Güncelleme indirilemedi. Biraz sonra yeniden dene.", null, "Yeniden Dene", YenisiniIndir);
            return;
        }
        _verilmeyen = _url;
        _sormadanIndir = true;
        SurumSor();
    }
    string _verilmeyen;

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

    async void Indir()
    {
        if (_iniyor) return;
        _iniyor = true;
        DirAccess.MakeDirRecursiveAbsolute(Klasor);
        Temizle(_hedef.GetFile() + ".part");   // bu sürümün yarım dosyası kalsın, oradan sürülür
        Goster("Güncelleme iniyor...", 0, baslik: "Güncelleniyor");
        SetProcess(true);
        string hedef = ProjectSettings.GlobalizePath(_hedef);
        Exception hata = null;
        try { await Task.Run(() => _indir.Indir(hedef)); }
        catch (Exception e) { hata = e; }
        if (!IsInstanceValid(this)) return;
        _iniyor = false;
        SetProcess(false);
        if (hata != null)
        {
            GD.Print("[GÜNCELLEME] olmadı: " + hata.Message);
            if (hata is InvalidOperationException)
            {
                // Sunucu dosyayı vermedi: bu arada daha yeni sürüm yayımlanmış, eskisi silinmiştir.
                Goster("Daha yeni bir sürüm çıktı, ona geçiliyor...", null);
                YenisiniIndir();
                return;
            }
            Goster(ApkIndir.YerKalmadi(hata)
                    ? $"Telefonda yer kalmadı. Güncelleme {Mb(_boyut)} MB yer ister; biraz yer aç, kaldığı yerden sürer."
                    : "Güncelleme yarıda kaldı. İnternetini kontrol et, kaldığı yerden sürer.", null, "Sürdür", Indir);
            return;
        }
        GD.Print($"[GÜNCELLEME] indi: {_hedef} (ağdan {_indir.Inen} bayt) {_indir.Hata}");
        Kur();
    }

    public override void _Process(double delta)
    {
        if (!_iniyor) { SetProcess(false); return; }
        long inen = _indir.Inen, toplam = _indir.Toplam;
        if (inen >= toplam) { _yazi.Text = $"Elvoras Online {_ad} hazırlanıyor..."; _bar.Value = 1; return; }
        double oran = toplam > 0 ? Mathf.Clamp(inen / (double)toplam, 0, 1) : 0;
        _yazi.Text = $"Elvoras Online {_ad} iniyor: %{(int)(oran * 100)}  {Mb(inen)} / {Mb(toplam)} MB";
        _bar.Value = oran;
    }

    /// Android'in kurulum ekranını açar. Kullanıcı vazgeçerse çubuktaki "Kur" ile yeniden açılır.
    void Kur()
    {
        string yol = ProjectSettings.GlobalizePath(_hedef);
        Goster($"Elvoras Online {_ad} hazır. Kurulum ekranında Güncelle'ye, sonra Aç'a bas.", 1, "Kur", Kur, "Güncelleme hazır");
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
