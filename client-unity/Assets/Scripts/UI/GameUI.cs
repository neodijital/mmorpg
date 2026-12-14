// Oyunun tüm arayüzü: giriş, kayıt, karakter seçme/oluşturma ve oyun içi ekran (joystick, sohbet).
// Sahnede "Arayuz" nesnesine eklenir; her şeyi açılışta koddan kurar, elle UI kurmak gerekmez.
//
// Akış:  Giriş ⇄ Kayıt  →  Karakter Seç ⇄ Karakter Oluştur  →  Oyun (HUD)
// Bağlantı koparsa üstte "yeniden bağlanılıyor" perdesi çıkar; tamamen koparsa girişe döner.

using System;
using System.Threading.Tasks;
using Mmo.Net;
using Mmo.Net.Proto;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    /// Bir yazı kutusuna yazı yazılıyor mu? (Klavyedeki WASD karakteri yürütmesin diye.)
    public static bool IsTyping
    {
        get
        {
            var es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return false;
            var f = es.currentSelectedGameObject.GetComponent<InputField>();
            return f != null && f.isFocused;
        }
    }

    [Tooltip("Ekran tasarımının referans çözünürlüğü (yatay)")]
    public Vector2 referenceResolution = new Vector2(1920, 1080);

    public GameClient Client => NetworkManager.Instance.Client;

    // Oturum bilgileri (sadece bellekte; şifre diske yazılmaz).
    public string Username { get; private set; } = "";
    string _password = "";
    public CharacterListResponse Characters { get; set; }
    public long SelectedCharacterId { get; set; }

    RectTransform _safe;
    UiScreen _current;
    public LoginScreen Login { get; private set; }
    public RegisterScreen Register { get; private set; }
    public CharacterSelectScreen CharacterSelect { get; private set; }
    public CharacterCreateScreen CharacterCreate { get; private set; }
    public HudScreen Hud { get; private set; }

    GameObject _backdrop;
    GameObject _nameTags;
    GameObject _busy;
    Text _busyText;
    GameObject _reconnect;
    GameObject _msgBox;
    Text _msgTitle, _msgBody;
    Action _msgOk;
    Text _toast;
    float _toastUntil;
    bool _busyFlag;
    ClientState _lastState;

    public bool IsBusy => _busyFlag;

    void Awake()
    {
        Instance = this;
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        EnsureEventSystem();
        // Giriş ekranından değiştirilmiş sunucu adresi (yoksa NetworkManager'daki kullanılır).
        var savedHost = PlayerPrefs.GetString("server_host", "");
        if (savedHost.Length > 0) Client.LoginHost = savedHost;
        Build();
    }

    void OnEnable()
    {
        var c = Client;
        c.OnStateChanged += HandleState;
        c.OnKicked += HandleKicked;
        c.OnSessionLost += HandleSessionLost;
        c.OnServerError += HandleServerError;
        _lastState = c.State;
        HandleState(c.State);
    }

    void OnDisable()
    {
        if (NetworkManager.Instance == null) return;
        var c = Client;
        c.OnStateChanged -= HandleState;
        c.OnKicked -= HandleKicked;
        c.OnSessionLost -= HandleSessionLost;
        c.OnServerError -= HandleServerError;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------- Kurulum ----------------

    static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        var m = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        m.AssignDefaultActions();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }

    void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.layer = 5;
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = (RectTransform)canvasGo.transform;

        // 1) İsim etiketleri (en altta, kendi canvas'ı var: her kare hareket eden etiketler diğer arayüzü yormasın).
        var tags = UiFactory.Stretch(UiFactory.Rect("IsimEtiketleri", root));
        var tagCanvas = tags.gameObject.AddComponent<Canvas>();
        tagCanvas.overrideSorting = false;
        tags.gameObject.AddComponent<NameTagLayer>();
        _nameTags = tags.gameObject;

        // 2) Menü ekranlarının arka planı (oyun dünyasını örter).
        var bg = UiFactory.Image("ArkaPlan", root, UiTheme.Background);
        UiFactory.Stretch(bg.rectTransform);
        AddVignette(bg.transform);
        _backdrop = bg.gameObject;

        // 3) Ekranlar, çentikli telefonlarda güvenli alanın içinde.
        _safe = UiFactory.Stretch(UiFactory.Rect("GuvenliAlan", root));
        _safe.gameObject.AddComponent<SafeArea>();

        Hud = AddScreen<HudScreen>("OyunEkrani");
        Login = AddScreen<LoginScreen>("GirisEkrani");
        Register = AddScreen<RegisterScreen>("KayitEkrani");
        CharacterSelect = AddScreen<CharacterSelectScreen>("KarakterSecEkrani");
        CharacterCreate = AddScreen<CharacterCreateScreen>("KarakterOlusturEkrani");

        // 4) Üst katmanlar: bildirim, yeniden bağlanma, bekleme, mesaj kutusu.
        _toast = UiFactory.Text("Bildirim", root, "", UiTheme.FontNormal, TextAnchor.MiddleCenter);
        UiFactory.Place(_toast.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -120), new Vector2(1400, 80));
        var toastOutline = _toast.gameObject.AddComponent<Outline>();
        toastOutline.effectColor = new Color(0, 0, 0, 0.9f);
        toastOutline.effectDistance = new Vector2(2, -2);
        _toast.gameObject.SetActive(false);

        _reconnect = BuildOverlay(root, "YenidenBaglaniyor", "Bağlantı koptu, yeniden bağlanılıyor...", 0.55f, out _);
        _busy = BuildOverlay(root, "Bekleniyor", "Lütfen bekle...", 0.6f, out _busyText);
        BuildMessageBox(root);
    }

    T AddScreen<T>(string name) where T : UiScreen
    {
        var rt = UiFactory.Stretch(UiFactory.Rect(name, _safe));
        var s = rt.gameObject.AddComponent<T>();
        s.Init(this);
        rt.gameObject.SetActive(false);
        return s;
    }

    static void AddVignette(Transform parent)
    {
        // Ortası hafif aydınlık, altın tonlu bir parıltı: sade ama boş görünmesin.
        var glow = UiFactory.Image("Parilti", parent, new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.06f),
            UiFactory.Circle, false);
        glow.type = Image.Type.Simple;
        UiFactory.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800, 1800));
        glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
    }

    GameObject BuildOverlay(RectTransform root, string name, string text, float alpha, out Text label)
    {
        var img = UiFactory.Image(name, root, new Color(0, 0, 0, alpha));
        UiFactory.Stretch(img.rectTransform);
        var box = UiFactory.Panel("Kutu", img.transform);
        UiFactory.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 200));
        box.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        label = UiFactory.Text("Yazi", box.transform, text, UiTheme.FontLarge - 4, TextAnchor.MiddleCenter);
        UiFactory.Stretch(label.rectTransform, 30, 30, 20, 20);
        img.gameObject.AddComponent<Spinner>().Init(box.rectTransform);
        img.gameObject.SetActive(false);
        return img.gameObject;
    }

    void BuildMessageBox(RectTransform root)
    {
        var dim = UiFactory.Image("MesajKutusu", root, new Color(0, 0, 0, 0.6f));
        UiFactory.Stretch(dim.rectTransform);
        var box = UiFactory.Panel("Kutu", dim.transform, UiTheme.PanelLight);
        UiFactory.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 0));
        box.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        UiFactory.Column(box.rectTransform, 24, 44);
        var fit = box.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _msgTitle = UiFactory.Text("Baslik", box.transform, "", UiTheme.FontLarge, TextAnchor.MiddleCenter, UiTheme.Accent);
        _msgTitle.fontStyle = FontStyle.Bold;
        _msgBody = UiFactory.Text("Metin", box.transform, "", UiTheme.FontNormal, TextAnchor.MiddleCenter);
        _msgBody.supportRichText = false;
        var ok = UiFactory.Button("Tamam", box.transform, "Tamam", () =>
        {
            _msgBox.SetActive(false);
            var cb = _msgOk;
            _msgOk = null;
            cb?.Invoke();
        }, UiTheme.AccentDark);
        UiFactory.Size(ok, 100);
        _msgBox = dim.gameObject;
        _msgBox.SetActive(false);
    }

    // ---------------- Genel yardımcılar ----------------

    public void Show(UiScreen screen)
    {
        if (_current == screen) return;
        if (_current != null) _current.gameObject.SetActive(false);
        _current = screen;
        if (screen != null)
        {
            screen.gameObject.SetActive(true);
            screen.OnShow();
        }
        bool inWorld = screen == Hud;
        _backdrop.SetActive(!inWorld);
        _nameTags.SetActive(inWorld);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    public void ShowMessage(string title, string body, Action onOk = null)
    {
        _msgTitle.text = title;
        _msgBody.text = body;
        _msgOk = onOk;
        _msgBox.SetActive(true);
        _msgBox.transform.SetAsLastSibling();
    }

    public void Toast(string text, float seconds = 3f)
    {
        _toast.text = text;
        _toastUntil = Time.unscaledTime + seconds;
        _toast.gameObject.SetActive(true);
    }

    void SetBusy(bool on, string text = null)
    {
        _busyFlag = on;
        _busyText.text = text ?? "Lütfen bekle...";
        _busy.SetActive(on);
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
            Debug.LogWarning("[UI] " + e);
            if (onError != null) onError(e);
            else ShowMessage("Olmadı", GameTexts.Describe(e));
        }
        finally
        {
            SetBusy(false);
        }
    }

    void Update()
    {
        if (_toast.gameObject.activeSelf && Time.unscaledTime > _toastUntil) _toast.gameObject.SetActive(false);
        // Android "geri" tuşu (Input System'de Escape olarak gelir).
        if (BackPressed())
        {
            if (_msgBox.activeSelf) _msgBox.SetActive(false);
            else _current?.OnBack();
        }
    }

    static bool BackPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    // ---------------- Oturum işlemleri ----------------

    public void SetServerHost(string host)
    {
        host = (host ?? "").Trim();
        if (host.Length == 0) return;
        Client.Logout(); // eski adrese açık bağlantı kalmasın
        Client.LoginHost = host;
        PlayerPrefs.SetString("server_host", host);
        PlayerPrefs.Save();
    }

    public string ServerHost => Client.LoginHost;

    /// Giriş yapar, karakter listesini alır ve uygun ekrana geçer.
    public async Task LoginAndListAsync(string user, string pass)
    {
        await Client.LoginAsync(user, pass);
        Username = user;
        _password = pass;
        PlayerPrefs.SetString("last_user", user);
        PlayerPrefs.Save();
        await RefreshCharactersAsync();
        Show(Characters.Characters.Count == 0 ? (UiScreen)CharacterCreate : CharacterSelect);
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
        Run(() => Client.EnterWorldAsync(characterId), "Dünyaya giriliyor...", e =>
        {
            // Login bağlantısı kapandı; karakter ekranına dönebilmek için yeniden giriş yap.
            ShowMessage("Oyuna girilemedi", GameTexts.Describe(e), BackToCharacterSelect);
        });
    }

    /// Oyundan çıkıp karakter seçme ekranına döner (bellekteki bilgilerle yeniden giriş yapar).
    public void BackToCharacterSelect()
    {
        _intentionalLogout = true;
        Client.Logout();
        _intentionalLogout = false;
        if (string.IsNullOrEmpty(Username) || string.IsNullOrEmpty(_password))
        {
            Show(Login);
            return;
        }
        Run(() => LoginAndListAsync(Username, _password), "Karakterler yükleniyor...", e =>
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
        _password = "";
        Characters = null;
        Show(Login);
    }

    bool _intentionalLogout;

    // ---------------- Ağ olayları ----------------

    void HandleState(ClientState s)
    {
        _reconnect.SetActive(s == ClientState.Reconnecting);
        if (s == ClientState.InWorld)
        {
            // Yeniden bağlanmada (Reconnecting → InWorld) sohbet geçmişi korunur.
            if (_lastState != ClientState.Reconnecting) Hud.ResetForNewSession();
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

    void HandleSessionLost()
    {
        ShowMessage("Bağlantı koptu", "Sunucuya yeniden bağlanılamadı. Lütfen tekrar giriş yap.");
    }

    void HandleServerError(ErrorResponse e)
    {
        string text = string.IsNullOrEmpty(e.Message) ? GameTexts.Error(e.Result) : e.Message;
        if (_current == Hud) Hud.Chat.AddSystem(text, UiTheme.Error);
        else Toast(text);
    }
}
