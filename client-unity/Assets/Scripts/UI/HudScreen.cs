// Oyun içi ekran (HUD):
//   sol üst  : karakter bilgisi + ping
//   sol      : sohbet
//   sol alt  : joystick
//   sağ üst  : menü (karakter seç / çıkış)
//   boş alan : kamerayı döndür / yakınlaştır
// 3. aşamada sağ alta saldırı ve skill butonları eklenecek.

using UnityEngine;
using UnityEngine.UI;

public class HudScreen : UiScreen
{
    public ChatPanel Chat { get; private set; }
    public VirtualJoystick Joystick { get; private set; }

    Text _info, _ping;
    GameObject _menu;
    float _nextRefresh;

    protected override void Build()
    {
        // En altta: kamera dokunma alanı (tüm ekran).
        CameraTouchArea.Create(UiFactory.Stretch(UiFactory.Rect("KameraAlani", Root)));

        // Joystick bölgesi: ekranın sol alt kısmı.
        var zone = UiFactory.Rect("JoystickAlani", Root);
        zone.anchorMin = new Vector2(0f, 0f);
        zone.anchorMax = new Vector2(0.42f, 0.5f);
        zone.offsetMin = zone.offsetMax = Vector2.zero;
        Joystick = VirtualJoystick.Create(zone);

        // Sol üst: karakter bilgisi.
        var info = UiFactory.Panel("Bilgi", Root, new Color(0, 0, 0, 0.5f));
        UiFactory.Place(info.rectTransform, new Vector2(0f, 1f), new Vector2(20, -20), new Vector2(720, 110));
        _info = UiFactory.Text("Karakter", info.transform, "", UiTheme.FontNormal, TextAnchor.UpperLeft);
        UiFactory.Stretch(_info.rectTransform, 24, 24, 12, 12);
        _ping = UiFactory.Text("Ping", info.transform, "", UiTheme.FontSmall, TextAnchor.LowerRight, UiTheme.TextDim);
        UiFactory.Stretch(_ping.rectTransform, 24, 24, 12, 12);

        // Sol: sohbet.
        var chat = UiFactory.Rect("Sohbet", Root);
        UiFactory.Place(chat, new Vector2(0f, 1f), new Vector2(20, -145), new Vector2(720, 400));
        Chat = ChatPanel.Create(chat);

        // Sağ üst: menü.
        var menuBtn = UiFactory.Button("MenuButonu", Root, "Menü", ToggleMenu, new Color(0, 0, 0, 0.55f), UiTheme.FontNormal);
        UiFactory.Place((RectTransform)menuBtn.transform, new Vector2(1f, 1f), new Vector2(-20, -20), new Vector2(200, 100));
        BuildMenu();
    }

    void BuildMenu()
    {
        var p = UiFactory.Panel("Menu", Root, UiTheme.PanelLight);
        UiFactory.Place(p.rectTransform, new Vector2(1f, 1f), new Vector2(-20, -135), new Vector2(460, 0));
        UiFactory.Column(p.rectTransform, 14, 24);
        var fit = p.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        UiFactory.Size(UiFactory.Button("KarakterSec", p.transform, "Karakter Seç", () =>
        {
            _menu.SetActive(false);
            Ui.BackToCharacterSelect();
        }), 96);
        UiFactory.Size(UiFactory.Button("Cikis", p.transform, "Çıkış Yap", () =>
        {
            _menu.SetActive(false);
            Ui.Logout();
        }, UiTheme.Danger), 96);
        UiFactory.Size(UiFactory.Button("Kapat", p.transform, "Kapat", () => _menu.SetActive(false)), 86);
        _menu = p.gameObject;
        _menu.SetActive(false);
    }

    void ToggleMenu() => _menu.SetActive(!_menu.activeSelf);

    public override void OnShow()
    {
        _menu.SetActive(false);
        _nextRefresh = 0;
        Refresh();
    }

    /// Yeni karaktere girilince eski sohbet silinsin.
    public void ResetForNewSession() => Chat.Clear();

    void Update()
    {
        if (Time.unscaledTime < _nextRefresh) return;
        _nextRefresh = Time.unscaledTime + 0.5f;
        Refresh();
    }

    void Refresh()
    {
        var w = Ui.Client.World;
        if (w == null || w.Character == null) return;
        var c = w.Character;
        string fc = UiFactory.Hex(GameTexts.FactionColor(c.Faction));
        _info.text = $"<b>{UiFactory.Escape(c.Name)}</b>   Sv {c.Level}   {GameTexts.ClassName(c.Class)}\n" +
                     $"<size={UiTheme.FontSmall}><color=#{fc}>{GameTexts.FactionName(c.Faction)}</color></size>";
        int ms = Ui.Client.PingMs;
        int near = WorldView.Instance != null ? WorldView.Instance.Count : 0;
        string pc = ms <= 0 ? "AAAAAA" : ms < 120 ? "7FE07F" : ms < 250 ? "E0C060" : "FF6B5E";
        _ping.text = $"Yakında {near} oyuncu   <color=#{pc}>Ping {(ms > 0 ? ms + " ms" : "-")}</color>";
    }

    public override void OnBack()
    {
        ToggleMenu();
    }
}
