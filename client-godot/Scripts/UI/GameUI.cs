// Oyunun tüm arayüzü: giriş, kayıt, karakter seçme/oluşturma ve oyun içi ekran (joystick, sohbet).
// Her şeyi açılışta koddan kurar.
//
// Akış:  Giriş ⇄ Kayıt  →  Karakter Seç ⇄ Karakter Oluştur  →  Oyun (HUD)
// Bağlantı koparsa "yeniden bağlanılıyor" perdesi çıkar; tamamen koparsa girişe döner.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class GameUI : CanvasLayer
{
    public static GameUI Instance { get; private set; }

    /// Bir yazı kutusuna yazı yazılıyor mu? (Klavyedeki WASD karakteri yürütmesin diye.)
    public static bool IsTyping => Instance != null && Instance.GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;

    public GameClient Client => NetworkManager.Instance.Client;

    // Oturum bilgileri (sadece bellekte; şifre diske yazılmaz).
    public string Username { get; private set; } = "";
    string _password = "";
    public CharacterListResponse Characters { get; set; }
    public long SelectedCharacterId { get; set; }

    Control _root;          // güvenli alan
    UiScreen _current;
    public LoginScreen Login { get; private set; }
    public RegisterScreen Register { get; private set; }
    public CharacterSelectScreen CharacterSelect { get; private set; }
    CharacterCreateScreen _karakterOlustur;
    HudScreen _hud;
    /// Bu ikisi sonradan kurulur (KurulumuYurut); daha önce istenirse o anda tamamlanır.
    public CharacterCreateScreen CharacterCreate { get { _karakterOlustur.Kur(); return _karakterOlustur; } }
    public HudScreen Hud { get { _hud.Kur(); return _hud; } }
    /// Haritalar arası geçişte oyunun üstünü örten ekran (HaritaYukleyici.cs açar ve kapatır).
    public YuklemeEkrani Yukleme { get; private set; }
    /// Oyunun açılışı ve sonu: tam ekran resimli anlatım (Hikaye.cs açar).
    public HikayeAnlatim Anlatim { get; private set; }

    TextureRect _arkaIsik;
    Control _backdrop, _busy, _reconnect, _msgBox;
    Label _busyText, _msgTitle, _msgOne, _msgBody;
    const float BildirimUst = 126;
    VBoxContainer _toasts;
    Action _msgOk;
    readonly System.Collections.Generic.List<(string yazi, double sure)> _bekleyenToast = new();
    bool _busyFlag, _intentionalLogout;
    ClientState _lastState;

    public bool IsBusy => _busyFlag;
    /// Oyun ekranı (HUD) açık mı? (Giriş ve karakter ekranlarında false.)
    public bool InGame => _current != null && _current == _hud;
    /// Mesaj kutusu, bekleme perdesi veya resimli anlatım açık mı? (Açıkken oyun alanına dokunma yok sayılır.)
    public bool ModalOpen => (_msgBox?.Visible ?? false) || (_busy?.Visible ?? false) || (Yazi?.Visible ?? false) || (Form?.Visible ?? false) || (Anlatim?.Visible ?? false);
    /// Şikâyet, hata bildirimi, öneri ve itiraz yazılan kutu.
    public YaziKutusu Yazi { get; private set; }
    public FormKutusu Form { get; private set; }
    public HesapPaneli Hesap { get; private set; }
    /// Açık mesaj kutusunun başlığı (kapalıysa boş). Otomatik test için.
    public string MessageTitle => _msgBox.Visible ? _msgTitle.Text : "";
    /// Mesaj kutusunun onay düğmesine bas (otomatik test).
    public void PressMessageOk() => _msgOkBtn.EmitSignal(BaseButton.SignalName.Pressed);

    public override void _EnterTree()
    {
        Instance = this;
        Layer = 10;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (NetworkManager.Instance == null) return;
        Client.OnStateChanged -= HandleState;
        Client.OnKicked -= HandleKicked;
        Client.OnSessionLost -= HandleSessionLost;
        Client.OnServerError -= HandleServerError;
    }

    public override void _Ready()
    {
        GraphicsQuality.Apply();   // FPS, 3D çözünürlük, gölge (Menü → Ayarlar)
        DisplayServer.ScreenSetKeepOn(true);
        // Android "geri" tuşunu kendimiz yönetelim (uygulamayı direkt kapatmasın).
        GetTree().QuitOnGoBack = false;
        Build();
        AddChild(new KlavyePayi(this) { Name = "KlavyePayi" });

        Client.OnStateChanged += HandleState;
        Client.OnKicked += HandleKicked;
        Client.OnSessionLost += HandleSessionLost;
        Client.OnServerError += HandleServerError;
        _lastState = Client.State;
        HandleState(Client.State);
    }

    // ---------------- Kurulum ----------------

    void Build()
    {
        var top = new Control { Name = "Kok", Theme = UiTheme.Build(), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(top);
        UiKit.Fill(top);

        // Menü ekranlarının arka planı (oyun dünyasını örter).
        _backdrop = UiKit.Fill(new ColorRect { Name = "ArkaPlan", Color = UiTheme.Background });
        top.AddChild(_backdrop);
        // Ortada sönen sıcak ışık (kenarı görünmez).
        _backdrop.AddChild(_arkaIsik = UiKit.Fill(new TextureRect
        {
            MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            Texture = new GradientTexture2D
            {
                Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.55f), FillTo = new Vector2(1.05f, 0.55f),
                Gradient = new Gradient { Offsets = new[] { 0f, 0.5f, 1f }, Colors = new[] { new Color("#2b2a33"), new Color("#171a26"), new Color("#0a0c13") } },
            },
        }));

        // Ekranlar, çentikli telefonlarda güvenli alanın içinde.
        _root = new SafeArea { Name = "GuvenliAlan", MouseFilter = Control.MouseFilterEnum.Ignore };
        top.AddChild(_root);
        UiKit.Fill(_root);

        _hud = AddScreen(new HudScreen { Name = "OyunEkrani" });
        Login = AddScreen(new LoginScreen { Name = "GirisEkrani" });
        Register = AddScreen(new RegisterScreen { Name = "KayitEkrani" });
        CharacterSelect = AddScreen(new CharacterSelectScreen { Name = "KarakterSecEkrani" });
        _karakterOlustur = AddScreen(new CharacterCreateScreen { Name = "KarakterOlusturEkrani" });

        // Kutu açma / yükseltme efekti (oyun ekranının ve pencerelerin üstünde, bildirimlerin altında).
        top.AddChild(UiKit.Fill(new RevealFx { Name = "Efekt" }));

        Anlatim = new HikayeAnlatim { Name = "Anlatim" };
        top.AddChild(UiKit.Fill(Anlatim));

        // Yükleme ekranı oyunu ve pencereleri örter; bağlantı ve hata mesajları üstünde kalır.
        Yukleme = new YuklemeEkrani { Name = "Yukleme" };
        top.AddChild(UiKit.Fill(Yukleme));

        // Üst katmanlar: bildirim, yeniden bağlanma, bekleme, mesaj kutusu.
        _toasts = new VBoxContainer { Name = "Bildirimler", MouseFilter = Control.MouseFilterEnum.Ignore };
        _toasts.AddThemeConstantOverride("separation", 8);
        top.AddChild(_toasts);
        UiKit.Corner(_toasts, 0.5f, 0f, new Vector2(0, BildirimUst), new Vector2(1300, 0));

        Yazi = UiKit.Fill(new YaziKutusu { Name = "YaziKutusu" });
        top.AddChild(Yazi);
        Hesap = UiKit.Fill(new HesapPaneli(this) { Name = "Hesap" });
        top.AddChild(Hesap);
        Form = UiKit.Fill(new FormKutusu { Name = "FormKutusu" });
        top.AddChild(Form);

        _reconnect = Overlay(top, "Bağlantı koptu, yeniden bağlanılıyor...", 0.55f, out _);
        // Sunucu güncellenirken bekleme uzayabilir: isteyen beklemeden giriş ekranına dönsün.
        var birak = UiKit.Button(_reconnect, "Giriş ekranına dön", Logout, UiTheme.Dark, UiTheme.FontNormal, 90);
        UiKit.Corner(birak, 0.5f, 0.68f, Vector2.Zero, new Vector2(520, 90));
        _busy = Overlay(top, "Lütfen bekle...", 0.6f, out _busyText);
        BuildMessageBox(top);
        AddChild(Guncelleme = new UpdateChecker { Name = "Guncelleme" });   // kendi üst katmanında durur
    }

    T AddScreen<T>(T screen) where T : UiScreen
    {
        _root.AddChild(screen);
        UiKit.Fill(screen);
        screen.MouseFilter = Control.MouseFilterEnum.Ignore;
        screen.Init(this);
        screen.Visible = false;
        if (screen is not (HudScreen or CharacterCreateScreen)) screen.Kur();
        return screen;
    }

    int _kurBekle = 5;   // önce giriş ekranı çizilsin

    /// Sonradan kurulan ekranların adımları: karede birkaç ms, adımlar arasında boş kare (yazı ve dokunuş aksamasın).
    void KurulumuYurut()
    {
        if (_kurBekle < 0 || --_kurBekle > 0) return;
        ulong bas = Time.GetTicksUsec();
        while (_hud.KurAdim() || _karakterOlustur.KurAdim())
            if (Time.GetTicksUsec() - bas > 4000) { _kurBekle = 2; return; }
        _kurBekle = -1;
    }

    Control Overlay(Control parent, string text, float alpha, out Label label)
    {
        var dim = UiKit.Fill(new ColorRect { Color = new Color(0, 0, 0, alpha) }); // altındaki her şeye dokunmayı engeller
        parent.AddChild(dim);
        var box = new PanelContainer { CustomMinimumSize = new Vector2(900, 180) };
        dim.AddChild(box);
        UiKit.CenterAt(box, 0.5f, 0.5f);
        label = UiKit.Label(box, text, UiTheme.FontLarge - 4, null, HorizontalAlignment.Center);
        label.VerticalAlignment = VerticalAlignment.Center;
        dim.Visible = false;
        return dim;
    }

    public UpdateChecker Guncelleme { get; private set; }
    Button _msgOkBtn, _msgCancelBtn;

    void BuildMessageBox(Control parent)
    {
        var dim = UiKit.Fill(new ColorRect { Color = new Color(0, 0, 0, 0.6f) });
        parent.AddChild(dim);
        var v = UiKit.Card(dim, 1000, out var panel);
        panel.AddThemeStyleboxOverride("panel", UiDoku.Pencere(44));
        _msgTitle = UiKit.Title(v, "", UiTheme.FontLarge);
        _msgOne = UiKit.Label(v, "", UiTheme.FontLarge + 14, HudArt.Gold, HorizontalAlignment.Center);
        _msgBody = UiKit.Label(v, "", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        _msgOkBtn = UiKit.Button(v, "Tamam", () =>
        {
            _msgBox.Visible = false;
            var cb = _msgOk;
            _msgOk = null;
            cb?.Invoke();
        }, UiTheme.AccentDark, UiTheme.FontNormal, 100);
        _msgCancelBtn = UiKit.Button(v, "Sonra", () =>
        {
            _msgBox.Visible = false;
            _msgOk = null;
        }, null, UiTheme.FontNormal, 90);
        _msgBox = dim;
        _msgBox.Visible = false;
    }

    // ---------------- Genel yardımcılar ----------------

    public void Show(UiScreen screen)
    {
        if (_current == screen) return;
        if (_current != null) _current.Visible = false;
        _current = screen;
        if (screen != null)
        {
            screen.Visible = true;
            screen.OnShow();
        }
        _backdrop.Visible = screen != _hud;
        GetViewport().GuiReleaseFocus();
    }

    /// Menü ekranlarının arka planının örtüklüğü (1 = düz renk, dünya görünmez). Giriş kamerası (GirisKamerasi.cs)
    /// dünyanın üzerinde dolaşırken düşürür; rotalar arasında karartma da bununla yapılır.
    public void ArkaPlanPerdesi(float a)
    {
        var c = UiTheme.Background;
        ((ColorRect)_backdrop).Color = new Color(c.R, c.G, c.B, c.A * Mathf.Clamp(a, 0f, 1f));
        // Işık dokusu opaktır: perde açılınca o da çekilmeli, yoksa dünya görünmez.
        _arkaIsik.Modulate = new Color(1, 1, 1, Mathf.Clamp((a - 0.3f) / 0.7f, 0f, 1f));
    }

    /// Onay kutusu: okText basılınca onOk çalışır, iptal kapatır. tehlikeli: geri alınamayan iş (silme, çıkarma, engelleme); onay düğmesi kırmızı olur.
    public void ShowConfirm(string title, string body, string okText, Action onOk, bool tehlikeli = false, string iptal = "Vazgeç", string one = "")
    {
        ShowMessage(title, body, onOk);
        _msgOne.Text = one;   // büyük yazılan satır (kurtarma kodu)
        _msgOne.Visible = one != "";
        _msgOkBtn.Text = okText;
        _msgCancelBtn.Text = iptal;
        if (tehlikeli) UiKit.SetButtonColor(_msgOkBtn, UiTheme.Danger);
        _msgCancelBtn.Visible = true;
    }

    /// Hesabı kapatılan oyuncu: sebep, bitiş tarihi ve itiraz.
    void HesapKapali(NetException e)
    {
        if (_current != Login) Show(Login);
        var bitis = DateTimeOffset.FromUnixTimeMilliseconds(e.BannedUntilMs).LocalDateTime;
        ShowConfirm("Hesabın kapatıldı", $"Bitiş: {bitis.ToString("d MMMM yyyy HH:mm", UiKit.Tr)}\nSebep: {e.BanReason}", "İtiraz et", () =>
            Yazi.Yaz("İtiraz", "Neden yanlış olduğunu düşündüğünü yaz. Cevabı giriş yaparken bu ekranda görürsün.", "İtirazın", yazi =>
                Run(async () =>
                {
                    var r = await Client.AppealAsync(yazi);
                    ShowMessage(r.Ok ? "İtirazın alındı" : "Gönderilemedi", r.Message);
                }, "Gönderiliyor...")), iptal: "Kapat");
    }

    public void ShowMessage(string title, string body, Action onOk = null)
    {
        _msgOkBtn.Text = "Tamam";
        UiKit.SetButtonColor(_msgOkBtn, UiTheme.AccentDark);
        _msgCancelBtn.Visible = false;
        _msgTitle.Text = title;
        _msgBody.Text = body;
        // Uzun yazı (oyun kuralları) küçük harfle ekrana sığar.
        bool uzun = body.Length > 400;
        _msgBody.AddThemeFontSizeOverride("font_size", uzun ? UiTheme.FontSmall - 2 : UiTheme.FontNormal);
        _msgBody.HorizontalAlignment = uzun ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        _msgOne.Visible = false;
        _msgOk = onOk;
        _msgBox.Visible = true;
        _msgBox.MoveToFront();
    }

    /// Görünen kısa bildirimin yazısı (görünmüyorsa boş). Testler için.
    public string ToastText
    {
        get
        {
            for (int i = _toasts.GetChildCount() - 1; i >= 0; i--)
                if (_toasts.GetChild(i) is Bildirim b && b.Kalan > 0) return b.Yazi;
            return "";
        }
    }

    /// Üstte kısa bildirim. Birkaçı üst üste gelirse alt alta durur (en çok 3), aynısı yinelenmez; yükleme ekranı
    /// açıkken gelenler harita görününce gösterilir.
    public void Toast(string text, double seconds = 3)
    {
        if (WorldBuilder.YuklemeEkraniAcik)
        {
            if (!_bekleyenToast.Exists(x => x.yazi == text)) _bekleyenToast.Add((text, seconds));
            return;
        }
        Bildirim ilk = null;
        int n = 0;
        foreach (var c in _toasts.GetChildren())
        {
            if (c is not Bildirim b || b.Kalan <= 0) continue;
            if (b.Yazi == text) { b.Kalan = seconds; return; }
            ilk ??= b;
            n++;
        }
        if (n >= 3) ilk.Kalan = 0;
        _toasts.AddChild(new Bildirim(text, seconds));
    }

    /// Deneme aracı için: bekleme kutusu açık mı, mesaj kutusunda ne yazıyor, kutuyu kapat.
    public bool Mesgul => _busy.Visible;
    public string MesajYazisi => _msgBox.Visible ? (_msgOne.Visible ? _msgOne.Text + "\n" : "") + _msgBody.Text : "";
    public void MesajKapat() => _msgBox.Visible = false;

    void SetBusy(bool on, string text = null)
    {
        _busyFlag = on;
        _busyText.Text = text ?? "Lütfen bekle...";
        _busy.Visible = on;
    }

    /// Sunucuya istek atan işleri çalıştırır: beklerken ekranı kilitler, hata olursa mesaj gösterir.
    public async void Run(Func<Task> action, string busyText = null, Action<Exception> onError = null)
    {
        if (_busyFlag) return;
        SetBusy(true, busyText);
        try
        {
            await action();
        }
        catch (Exception e)
        {
            GD.PushWarning("[UI] " + e);
            if (e is NetException { Code: ResultCode.ErrAccountBanned, BannedUntilMs: > 0 } ceza) HesapKapali(ceza);
            else if (onError != null) onError(e);
            else ShowMessage("Olmadı", GameTexts.Describe(e));
        }
        finally
        {
            SetBusy(false);
        }
    }

    public override void _Process(double delta)
    {
        KurulumuYurut();
        if (_bekleyenToast.Count > 0 && !WorldBuilder.YuklemeEkraniAcik)
        {
            foreach (var (yazi, sure) in _bekleyenToast) Toast(yazi, sure);
            _bekleyenToast.Clear();
        }
        // Pencere açıkken bildirim başlığın ve ilk satırların üstüne binmesin: ekranın en üstüne çıkar.
        if (_toasts.GetChildCount() > 0)
        {
            float ust = InGame && Hud.PencereAcik ? 6 : BildirimUst;
            if (_toasts.OffsetTop != ust) (_toasts.OffsetTop, _toasts.OffsetBottom) = (ust, ust);
        }
        if (_busy.Visible)
        {
            // Bekleme kutusu hafifçe "nefes alsın": bir şeylerin olduğu belli olsun.
            var box = (Control)_busy.GetChild(0);
            float s = 1f + Mathf.Sin(Time.GetTicksMsec() / 250f) * 0.015f;
            box.PivotOffset = box.Size / 2;
            box.Scale = new Vector2(s, s);
        }
    }

    public override void _Notification(int what)
    {
        // Android geri tuşu.
        if (what == NotificationWMGoBackRequest) Back();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey k && k.Pressed && !k.Echo && k.Keycode == Key.Escape) Back();
    }

    void Back()
    {
        if (FotoModu.Acik) FotoModu.Instance.Kapat();
        else if (_msgBox.Visible) _msgBox.Visible = false;
        else if (Yazi.Visible) Yazi.Kapat();
        else if (Form.Visible) Form.Kapat();
        else if (Hesap.Visible) Hesap.Kapat();
        else if (WorldBuilder.YuklemeEkraniAcik) return;
        else _current?.OnBack();
    }

    // ---------------- Oturum işlemleri ----------------

    public string ServerHost => Client.LoginHost;

    public void SetServerHost(string host)
    {
        host = (host ?? "").Trim();
        if (host.Length == 0) return;
        Client.Logout(); // eski adrese açık bağlantı kalmasın
        Client.LoginHost = host;
        Settings.ServerHost = host;
    }

    /// Giriş yapar, karakter listesini alır ve uygun ekrana geçer.
    public async Task LoginAndListAsync(string user, string pass)
    {
        if (Settings.AcikKal)
        {
            string yeni = await Client.LoginRememberAsync(user, pass);
            AnahtariUnut();   // önceki girişin anahtarı boşta kalmasın
            if (!string.IsNullOrEmpty(yeni)) Settings.CihazAnahtari = yeni;
        }
        else await Client.LoginAsync(user, pass);
        _password = pass;
        await KarakterlereGec(user);
    }

    /// Kayıtlı cihaz anahtarıyla şifresiz giriş ("Devam Et"). Anahtar artık geçersizse silinir.
    public async Task CihazlaGirAsync()
    {
        string user;
        try { user = await Client.LoginWithDeviceAsync(Settings.CihazAnahtari); }
        catch (NetException e) when (e.Code == ResultCode.ErrInvalidToken)
        {
            Settings.CihazAnahtari = "";
            throw;
        }
        await KarakterlereGec(user);
    }

    async Task KarakterlereGec(string user)
    {
        Username = user;
        Settings.LastUser = user;
        await RefreshCharactersAsync();
        // Silinen karakteri olan oyuncu geri alabilsin diye karakteri kalmasa da seçme ekranına gelir.
        Show(Characters.Characters.Count == 0 && Characters.Deleted.Count == 0 ? CharacterCreate : CharacterSelect);
        if (!Client.SilmeIptalOldu) return;
        Client.SilmeIptalOldu = false;
        ShowMessage("Tekrar hoş geldin", "Hesabın silinmeyi bekliyordu. Giriş yaptığın için silme iptal edildi, her şey yerinde.");
    }

    /// Şifreyi değiştirir; bu cihaz açık kalıyorsa yeni anahtarı saklar (eskisini sunucu düşürdü).
    public async Task<AccountResult> SifreDegistirAsync(string eski, string yeni)
    {
        var r = await Client.ChangePasswordAsync(eski, yeni);
        if (!r.Ok) return r;
        _password = yeni;
        if (!string.IsNullOrEmpty(Settings.CihazAnahtari)) Settings.CihazAnahtari = r.DeviceToken;
        return r;
    }

    /// Kayıtlı cihaz anahtarını hem telefondan hem sunucudan siler.
    async void AnahtariUnut()
    {
        string eski = Settings.CihazAnahtari;
        if (string.IsNullOrEmpty(eski)) return;
        Settings.CihazAnahtari = "";
        try { await Client.ForgetDeviceAsync(eski); }
        catch (Exception e) { GD.PushWarning("[Giriş] cihaz anahtarı sunucuda silinemedi: " + e.Message); }
    }

    public async Task RefreshCharactersAsync()
    {
        Characters = await Client.GetCharactersAsync();
        if (Characters.Characters.Count > 0 && FindCharacter(SelectedCharacterId) == null)
            SelectedCharacterId = Characters.Characters[0].Id;
    }

    public CharacterSummary FindCharacter(long id)
    {
        if (Characters == null) return null;
        foreach (var c in Characters.Characters)
            if (c.Id == id) return c;
        return null;
    }

    public void EnterWorld(long characterId)
    {
        SelectedCharacterId = characterId;
        _hud.Kur();   // sunucudan gelecek ilk bilgileri dinlesin
        Run(() => Client.EnterWorldAsync(characterId), "Dünyaya giriliyor...", e =>
            ShowMessage("Oyuna girilemedi", GameTexts.Describe(e), BackToCharacterSelect));
    }

    /// Oyundan çıkıp karakter seçme ekranına döner (cihaz anahtarıyla ya da bellekteki bilgilerle yeniden giriş yapar).
    public void BackToCharacterSelect()
    {
        _intentionalLogout = true;
        Client.Logout();
        _intentionalLogout = false;
        bool cihaz = !string.IsNullOrEmpty(Settings.CihazAnahtari);
        if (!cihaz && (string.IsNullOrEmpty(Username) || string.IsNullOrEmpty(_password)))
        {
            Show(Login);
            return;
        }
        Run(() => cihaz ? CihazlaGirAsync() : LoginAndListAsync(Username, _password), "Karakterler yükleniyor...", e =>
        {
            Show(Login);
            ShowMessage("Bağlantı sorunu", GameTexts.Describe(e));
        });
    }

    public void Logout()
    {
        _intentionalLogout = true;
        Client.Logout();
        _intentionalLogout = false;
        AnahtariUnut();
        _password = "";
        Characters = null;
        Show(Login);
    }

    // ---------------- Ağ olayları ----------------

    void HandleState(ClientState s)
    {
        _reconnect.Visible = s == ClientState.Reconnecting;
        if (s == ClientState.InWorld)
        {
            // Yeniden bağlanmada (Reconnecting → InWorld) sohbet geçmişi korunur.
            // Sunucu yeniden başladıysa oturum yenidir: açık pencereler ve eski durum silinir.
            if (_lastState != ClientState.Reconnecting || Client.YeniOturum) Hud.ResetForNewSession();
            Show(Hud);
        }
        else if (s == ClientState.Disconnected && (_lastState == ClientState.InWorld || _lastState == ClientState.Reconnecting))
        {
            // Oyundan düştük (atıldık / bağlantı tamamen gitti). Kasıtlı çıkışı ilgili metot yönetir.
            if (!_intentionalLogout) Show(Login);
        }
        else if (_current == null)
        {
            Show(Login);
        }
        _lastState = s;
    }

    void HandleKicked(string message)
    {
        _password = "";
        ShowMessage("Oyundan çıkarıldın", string.IsNullOrEmpty(message) ? "Sunucu bağlantını kapattı." : message);
    }

    void HandleSessionLost() =>
        ShowMessage("Bağlantı koptu", "Sunucuya yeniden bağlanılamadı. Lütfen tekrar giriş yap.");

    void HandleServerError(ErrorResponse e)
    {
        string text = string.IsNullOrEmpty(e.Message) ? GameTexts.Error(e.Result) : e.Message;
        if (InGame && Hud.Ozel.Hata(e.WhisperTo, text)) return;   // gitmeyen özel mesaj: nedeni o konuşmada
        if (e.Result == ResultCode.ErrVersionMismatch) Toast(text, 15);   // yeni sürüm çıktı, az sonra oyundan çıkarılacak
        else if (InGame) Hud.CombatLog.AddInfo(text, UiTheme.Error);
        else Toast(text);
    }
}
