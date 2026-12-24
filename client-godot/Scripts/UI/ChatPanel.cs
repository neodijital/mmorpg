// Oyun içi sohbet: mesaj geçmişi, kanal seçimi (Yakın / Genel / Pazar / Fısıltı), yazı kutusu.
//  - Pazar kanalı: alım-satım konuşmaları ("SAT +7 kılıç", "AL iksir") ve pazar meydanı duyuruları.
//    Sunucu bunu yalnız pazarın olduğu haritadakilere yollar; başka haritada ve PvP'de görünmez.
//  - Bir mesajdaki isme dokun = o kişiye fısıltı moduna geç.
//  - Parti kanalı (partideyken): sadece parti üyeleri görür, uzakta olsalar da.
//  - Klan kanalı (klandayken, 0.87.0): sadece klan üyeleri görür ("/k mesaj").
//  - Kısayollar: "/k mesaj" klan, "/pt mesaj" parti, "/p mesaj" pazar, "/g mesaj" genel, "/y mesaj" yakın, "/w isim mesaj" fısıltı, "/r mesaj" son fısıldayana cevap.
//  - Yakın sohbet mesajları konuşanın başının üstünde balon olarak da görünür.
//  - PvP haritasında kim kimi yendi (sunucu: CHAT_KILL): "Yavuz yendi: Elif (326, 204)", kendi ırkın mavi, öbür ırk kırmızı.
//  - Sohbet yazışmalar, duyurular ve etkinlik haberleri içindir. Bilgi satırları (alınan Gold ve eşya, "henüz hazır
//    değil" gibi hatalar...) her haritada yanındaki bilgi kutusuna gider (InfoSink → CombatLog). Komutların çok satırlı
//    cevapları (/pvp sıralaması, GM yardımı) kutuya sığmadığı için sohbette kalır.
//  - Etkinlik duyuruları (sunucu: CHAT_EVENT) sarı, kalın "[Duyuru] ..." satırı; bu sarı oyuncuların kanal
//    renklerinin hiçbirine yakın değildir ve oyuncu yazıları BBCode'dan arındırıldığı için taklit edilemez. Oyuncunun
//    o etkinliğe daveti varsa satırın sonunda [Katıl] çıkar: dokununca başvurur (HudScreen → EventJoinDock).
//    PvP haritasında da sohbete düşer.
//  - Ekranın sol altında durur: küçültünce yazı satırı altta kalır, üstü boşalır.

using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class ChatPanel : VBoxContainer
{
    public int MaxLines = 80;
    /// Sohbet yazı boyu: genel küçük yazıdan (28) biraz küçük, pencere az yer kaplasın.
    public const int ChatFont = 24;
    const float RowH = 66;

    static readonly Color LocalColor = new Color(0.95f, 0.95f, 0.95f);
    // Genel kanal turuncuya yakın altın: etkinlik duyurusunun sarısından (EventColor) belirgin şekilde ayrı dursun.
    static readonly Color GlobalColor = new Color(1f, 0.7f, 0.4f);
    /// Etkinlik duyurusu: limon sarısı, yalnız sunucu kullanır (oyuncu kanallarının hiçbiri bu renkte değil).
    public static readonly Color EventColor = new Color(1f, 0.95f, 0.18f);
    static readonly Color JoinLinkColor = new Color(0.45f, 1f, 0.45f);
    static readonly Color SystemColor = new Color(0.62f, 0.85f, 0.62f);
    static readonly Color AnnounceColor = new Color(1f, 0.62f, 0.2f);
    static readonly Color WhisperColor = new Color(1f, 0.55f, 0.95f);
    public static readonly Color TradeColor = new Color(0.45f, 0.9f, 0.85f);
    public static readonly Color PartyColor = new Color(0.55f, 0.8f, 1f);
    public static readonly Color ClanColor = new Color(0.55f, 1f, 0.55f);
    static readonly Color KillColor = new Color(0.85f, 0.85f, 0.85f);

    ChatChannel _channel = ChatChannel.ChatLocal;
    string _lastWhisperTo = "", _lastWhisperFrom = "";
    int _unread, _lines;
    bool _collapsed;
    /// Sunucunun bilgi satırları buraya gider (HudScreen: sohbetin sağındaki kutu).
    public System.Action<string> InfoSink;
    /// [Katıl] bağlantısı: oyuncunun bu etkinliğe açık daveti var mı / başvur (süre dolduysa false).
    public System.Func<string, bool> CanJoinEvent, JoinEvent;
    const string JoinMeta = "katil:";
    float? _openTop;

    PanelContainer _logPanel;
    RichTextLabel _log;
    LineEdit _input, _target;
    Button _channelBtn, _toggleBtn, _reportBtn;

    GameClient Client => NetworkManager.Instance.Client;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 6);
        MouseFilter = MouseFilterEnum.Ignore;
        Alignment = AlignmentMode.End;

        _logPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        // Zemin hep aynı koyulukta durur, yazışma olmayınca solmaz (Yavuz, 24.12.2026).
        _logPanel.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0, 0, 0, 0.45f), 10));
        AddChild(_logPanel);
        _log = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SelectionEnabled = false,
            MetaUnderlined = false,
            FocusMode = FocusModeEnum.None,
        };
        _log.AddThemeFontSizeOverride("normal_font_size", ChatFont);
        _log.AddThemeFontSizeOverride("bold_font_size", ChatFont);
        _log.AddThemeConstantOverride("outline_size", 5);
        _log.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        _log.MetaClicked += meta => OnMeta(meta.AsString());
        _logPanel.AddChild(_log);

        // Alt satır: [–] [kanal] [kime] [mesaj.........] [Gönder]
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, RowH + 4) };
        row.AddThemeConstantOverride("separation", 6);
        AddChild(row);
        _toggleBtn = UiKit.Button(row, "–", ToggleCollapsed, UiTheme.Dark, ChatFont, RowH);
        _toggleBtn.CustomMinimumSize = new Vector2(60, RowH);
        _channelBtn = UiKit.Button(row, "", CycleChannel, UiTheme.Dark, ChatFont, RowH);
        _channelBtn.CustomMinimumSize = new Vector2(108, RowH);
        _target = UiKit.Input(row, "kime?", 16, false, ChatFont, RowH);
        _target.CustomMinimumSize = new Vector2(130, RowH);
        // Fısıltı kanalında: adı yazan kişiyi şikâyet et ya da engelle (sohbette bir ada dokununca buraya gelinir).
        _reportBtn = UiKit.Button(row, "!", () =>
        {
            string ad = (_target.Text ?? "").Trim();
            if (ad.Length > 0) HudScreen.SikayetEt(ad);
            else AddSystem("Şikâyet etmek için önce kişinin adına dokun.", UiTheme.Error);
        }, UiTheme.Danger, ChatFont, RowH);
        _reportBtn.CustomMinimumSize = new Vector2(52, RowH);
        _input = UiKit.Input(row, "mesaj yaz...", 200, false, ChatFont, RowH);
        _input.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _input.TextSubmitted += _ => Send();
        var send = UiKit.Button(row, "Gönder", Send, UiTheme.AccentDark, ChatFont, RowH);
        send.CustomMinimumSize = new Vector2(112, RowH);

        UpdateChannelUi();
        Client.OnChat += HandleChat;
    }

    public override void _ExitTree()
    {
        if (NetworkManager.Instance != null) Client.OnChat -= HandleChat;
    }

    public void Clear()
    {
        _log?.Clear();
        _lines = 0;
        _unread = 0;
        UpdateToggleLabel();
    }

    // ---------------- Gelen mesajlar ----------------

    void HandleChat(ChatMessage m)
    {
        bool mine = m.FromEntityId == Client.MyEntityId;
        string from = mine ? $"[b]{UiKit.EscapeBb(m.FromName)}[/b]" : $"[url={UiKit.EscapeBb(m.FromName)}][b]{UiKit.EscapeBb(m.FromName)}[/b][/url]";
        // Yetkili işareti sunucudan gelir; adına "GM" yazan biri bunu taşıyamaz.
        if (m.Official) from = $"[color=#{UiKit.Hex(HudArt.Gold)}][b][lb]YETKİLİ][/b][/color] {from}";
        string text = UiKit.EscapeBb(m.Text);
        string line;
        Color color;
        switch (m.Channel)
        {
            case ChatChannel.ChatSystem:
                if (InfoSink != null && !m.News && !m.Text.Contains('\n')) InfoSink(m.Text);
                else AddSystem(m.Text, SystemColor);
                return;
            case ChatChannel.ChatKill:
                AddKill(m);
                return;
            case ChatChannel.ChatEvent:
                AddEvent(m);
                return;
            case ChatChannel.ChatAnnounce:
                // Duyuruda geçen eşyanın adı nadirliğinin renginde (unique altın, nadir mavi).
                var item = GameDB.Item(m.ItemId);
                if (item != null)
                {
                    string plain = UiKit.EscapeBb(item.Name);
                    int at = text.LastIndexOf(plain, System.StringComparison.Ordinal);
                    if (at >= 0)
                        text = text.Substring(0, at) + $"[color=#{UiKit.Hex(GameDB.NameColor(item))}]{plain}[/color][color=#{UiKit.Hex(AnnounceColor)}]" +
                               text.Substring(at + plain.Length);
                }
                AddLine("★ " + text, AnnounceColor);
                GameUI.Instance?.Toast(m.Text, 5);
                return;
            case ChatChannel.ChatGlobal:
                color = GlobalColor;
                line = $"[Genel] {from}: {text}";
                break;
            case ChatChannel.ChatTrade:
                color = TradeColor;
                if (m.FromEntityId == 0)
                {
                    // Pazar meydanının duyurusu (sunucudan): eşya adı nadirliğinin renginde.
                    text = ColorItem(text, GameDB.Item(m.ItemId), TradeColor);
                    line = $"[Pazar] ⚖ {text}";
                }
                else line = $"[Pazar] {from}: {text}";
                break;
            case ChatChannel.ChatParty:
                color = PartyColor;
                line = $"[Parti] {from}: {text}";
                break;
            case ChatChannel.ChatClan:
                color = ClanColor;
                line = $"[Klan] {from}: {text}";
                break;
            case ChatChannel.ChatWhisper:
                color = WhisperColor;
                if (mine) line = $"[Fısıltı] → [b]{UiKit.EscapeBb(_lastWhisperTo)}[/b]: {text}";
                else
                {
                    _lastWhisperFrom = m.FromName;
                    line = $"[Fısıltı] {from}: {text}";
                    if (!m.Official && m.Text.ToLower(UiKit.Tr) is var kucuk && (kucuk.Contains("şifre") || kucuk.Contains("sifre") || kucuk.Contains("kurtarma kod")))
                        CallDeferred(MethodName.SifreUyarisi);
                }
                break;
            default:
                color = LocalColor;
                line = $"{from}: {text}";
                ShowBubble(m, mine);
                break;
        }
        AddLine(line.Replace("[Genel]", "[lb]Genel]").Replace("[Fısıltı]", "[lb]Fısıltı]").Replace("[Pazar]", "[lb]Pazar]").Replace("[Parti]", "[lb]Parti]").Replace("[Klan]", "[lb]Klan]"), color);
    }

    void SifreUyarisi() => AddSystem("Şifreni ve kurtarma kodunu kimseye verme. Gerçek yetkili bunları sormaz, adının önünde altın renkli YETKİLİ yazar.", UiTheme.Error);

    /// "Yavuz yendi: Elif (326, 204)": kendi ırkın mavi, öbür ırk kırmızı; parantezde ölenin yeri (küçük haritadaki
    /// koordinat). İçinde sen varsan satır kalın.
    void AddKill(ChatMessage m)
    {
        var k = m.Kill;
        if (k == null)
        {
            AddLine("⚔ " + UiKit.EscapeBb(m.Text), KillColor);
            return;
        }
        var my = Client.World?.Character?.Faction ?? Faction.None;
        string Who(string name, Faction f) => $"[color=#{UiKit.Hex(Irk.AdRengi(f, my).Lightened(0.25f))}]{UiKit.EscapeBb(name)}[/color]";
        string myName = Client.World?.Character?.Name ?? "";
        bool me = k.Killer == myName || k.Victim == myName;
        string line = $"{Who(k.Killer, k.KillerFaction)} yendi: {Who(k.Victim, k.VictimFaction)}" + (k.HasPos ? $" ({k.X}, {k.Z})" : "");
        AddLine(me ? $"[b]{line}[/b]" : line, KillColor);
    }

    /// "[Duyuru] Jungle başlıyor! ... [Katıl]": sarı ve kalın; [Katıl] yalnız daveti olan oyuncuda.
    void AddEvent(ChatMessage m)
    {
        string line = $"[b][lb]Duyuru] {UiKit.EscapeBb(m.Text)}[/b]";
        if (!string.IsNullOrEmpty(m.EventId) && (CanJoinEvent?.Invoke(m.EventId) ?? false))
            line += $"  [url={JoinMeta}{UiKit.EscapeBb(m.EventId)}][color=#{UiKit.Hex(JoinLinkColor)}][b][u][lb]Katıl][/u][/b][/color][/url]";
        AddLine(line, EventColor);
    }

    /// Satırdaki bağlantıya dokunmuş gibi (deneme aracı).
    public void ClickMeta(string meta) => OnMeta(meta);

    void OnMeta(string meta)
    {
        if (meta.StartsWith(JoinMeta))
        {
            if (!(JoinEvent?.Invoke(meta.Substring(JoinMeta.Length)) ?? false))
                AddSystem("Bu etkinliğe başvuru süresi doldu.", UiTheme.TextDim);
            return;
        }
        StartWhisper(meta);
    }

    static string ColorItem(string text, ItemDef item, Color after)
    {
        if (item == null) return text;
        string plain = UiKit.EscapeBb(item.Name);
        int at = text.LastIndexOf(plain, System.StringComparison.Ordinal);
        if (at < 0) return text;
        return text.Substring(0, at) + $"[color=#{UiKit.Hex(GameDB.NameColor(item))}]{plain}[/color][color=#{UiKit.Hex(after)}]" +
               text.Substring(at + plain.Length);
    }

    void ShowBubble(ChatMessage m, bool mine)
    {
        NameTag tag = null;
        if (mine) tag = LocalPlayer.Instance?.Tag;
        else if (WorldView.Instance != null && WorldView.Instance.TryGet(m.FromEntityId, out var e)) tag = e.Tag;
        tag?.ShowChat(m.Text);
    }

    public void AddSystem(string text, Color color) => AddLine("• " + UiKit.EscapeBb(text), color);

    void AddLine(string bb, Color color)
    {
        if (_lines >= MaxLines)
        {
            _log.RemoveParagraph(0);
            _lines--;
        }
        _log.AppendText((_lines > 0 ? "\n" : "") + $"[color=#{UiKit.Hex(color)}]{bb}[/color]");
        _lines++;
        if (_collapsed)
        {
            _unread++;
            UpdateToggleLabel();
        }
    }

    // ---------------- Gönderme ----------------

    void Send()
    {
        string t = (_input.Text ?? "").Trim();
        if (t.Length == 0) return;
        var channel = _channel;
        string to = (_target.Text ?? "").Trim();

        if (t.StartsWith("/"))
        {
            var parts = t.Split(' ', 2);
            string rest = parts.Length > 1 ? parts[1].Trim() : "";
            switch (parts[0].ToLowerInvariant())
            {
                case "/g": channel = ChatChannel.ChatGlobal; t = rest; break;
                case "/p": channel = ChatChannel.ChatTrade; t = rest; break;
                case "/y": channel = ChatChannel.ChatLocal; t = rest; break;
                case "/pt": channel = ChatChannel.ChatParty; t = rest; break;
                case "/k": channel = ChatChannel.ChatClan; t = rest; break;
                case "/w":
                case "/f":
                    var p = rest.Split(' ', 2);
                    channel = ChatChannel.ChatWhisper;
                    to = p[0];
                    t = p.Length > 1 ? p[1].Trim() : "";
                    break;
                case "/r":
                case "/c":
                    channel = ChatChannel.ChatWhisper;
                    to = _lastWhisperFrom;
                    t = rest;
                    break;
            }
        }
        if (t.Length == 0) return;
        if (channel == ChatChannel.ChatWhisper)
        {
            if (to.Length == 0)
            {
                AddSystem("Fısıltı için kime yazacağını seç (bir isme dokun veya \"kime?\" kutusunu doldur).", UiTheme.Error);
                return;
            }
            _lastWhisperTo = to;
            _target.Text = to;
        }
        Client.SendChat(channel, t, channel == ChatChannel.ChatWhisper ? to : "");
        _input.Text = "";
        // Bilgisayarda Enter'dan sonra yazmaya devam edilebilsin.
        if (!OS.HasFeature("mobile")) _input.CallDeferred(Control.MethodName.GrabFocus);
    }

    // ---------------- Kanal / görünüm ----------------

    void CycleChannel()
    {
        _channel = _channel == ChatChannel.ChatLocal ? ChatChannel.ChatGlobal
            : _channel == ChatChannel.ChatGlobal ? ChatChannel.ChatTrade
            : _channel == ChatChannel.ChatTrade ? (Client.InParty ? ChatChannel.ChatParty : Client.InClan ? ChatChannel.ChatClan : ChatChannel.ChatWhisper)
            : _channel == ChatChannel.ChatParty ? (Client.InClan ? ChatChannel.ChatClan : ChatChannel.ChatWhisper)
            : _channel == ChatChannel.ChatClan ? ChatChannel.ChatWhisper
            : ChatChannel.ChatLocal;
        UpdateChannelUi();
    }

    /// Pazar kanalına geçer (pazar penceresindeki "Pazar sohbeti" butonu).
    public void StartTrade()
    {
        _channel = ChatChannel.ChatTrade;
        UpdateChannelUi();
        if (_collapsed) ToggleCollapsed();
        _input.GrabFocus();
    }

    /// Bir isme dokununca çağrılır: fısıltı moduna geçer ve yazı kutusunu açar.
    public void StartWhisper(string name)
    {
        _channel = ChatChannel.ChatWhisper;
        _target.Text = name;
        UpdateChannelUi();
        if (_collapsed) ToggleCollapsed();
        _input.GrabFocus();
    }

    void UpdateChannelUi()
    {
        string label;
        Color c;
        switch (_channel)
        {
            case ChatChannel.ChatGlobal: label = "Genel"; c = GlobalColor; break;
            case ChatChannel.ChatWhisper: label = "Fısıltı"; c = WhisperColor; break;
            case ChatChannel.ChatTrade: label = "Pazar"; c = TradeColor; break;
            case ChatChannel.ChatParty: label = "Parti"; c = PartyColor; break;
            case ChatChannel.ChatClan: label = "Klan"; c = ClanColor; break;
            default: label = "Yakın"; c = LocalColor; break;
        }
        _channelBtn.Text = label;
        _channelBtn.AddThemeColorOverride("font_color", c);
        _channelBtn.AddThemeColorOverride("font_hover_color", c);
        _target.Visible = _reportBtn.Visible = _channel == ChatChannel.ChatWhisper;
    }

    void ToggleCollapsed()
    {
        _collapsed = !_collapsed;
        _logPanel.Visible = !_collapsed;
        // Alta yaslı: küçülünce kutunun üst kenarı yazı satırına iner (boş yer dokunmayı engellemesin).
        if (_collapsed)
        {
            _openTop = OffsetTop;
            OffsetTop = OffsetBottom - (RowH + 4);
        }
        else if (_openTop.HasValue) OffsetTop = _openTop.Value;
        if (!_collapsed) _unread = 0;
        UpdateToggleLabel();
    }

    void UpdateToggleLabel()
    {
        if (_toggleBtn == null) return;
        _toggleBtn.Text = _collapsed ? (_unread > 0 ? _unread.ToString() : "+") : "–";
    }
}
