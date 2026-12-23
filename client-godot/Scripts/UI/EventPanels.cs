// Saatli etkinlik duyuruları oyunu bölmez: ekranın ortasında hiçbir pencere açılmaz (PvP'de de).
//  - EventTicker: ekranın en üstünde ince, yarı saydam şerit; duyuru sağdan sola 2 kez kayar, sonra şerit kaybolur.
//    Dokunmayı engellemez (alttaki oyuna geçer). Aynı anda gelen duyurular sıraya girer.
//  - EventJoinDock: başvurulabilen etkinlik için ekranın sağ kenarında, küçük haritanın hemen solunda yanıp sönen
//    simge ve üstünde kalan süre (parti listesi o sırada simgenin altına kayar). Dokununca küçük "Katıl / Vazgeç" kutusu açılır; dokunulmazsa süre bitince sessizce kaybolur.
//    Davet (EventInvite) sunucudan yalnız seviyesi uyan oyuncuya gelir; seviyesi uymayan duyuruyu görür, simgeyi görmez.
//  - Sohbette sarı [Duyuru] satırı ve [Katıl] bağlantısı: ChatPanel (CHAT_EVENT).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Ekranın en üstündeki kayan duyuru şeridi.
public partial class EventTicker : Control
{
    public const float H = 46;
    /// Kayma hızı (arayüz birimi / sn) ve her duyurunun kaç kez geçeceği.
    const float Speed = 320;
    const int Passes = 2;
    static readonly Color TextColor = ChatPanel.EventColor;

    readonly Queue<string> _queue = new Queue<string>();
    string _text;
    float _x, _w;
    int _pass;
    /// Şerit görünür olunca / kaybolunca (HudScreen üstteki hedef kutusunu aşağı kaydırır).
    public Action<bool> OnShown;

    public EventTicker()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        Visible = false;
    }

    public string Current => _text;
    public int Pending => _queue.Count;

    public void Enqueue(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        // Aynı duyuru art arda iki kez gelirse (ör. eski sunucunun hem uyarısı hem sohbeti) bir kez geçsin.
        if (text == _text || _queue.Contains(text)) return;
        _queue.Enqueue(text);
        if (_text == null) Next();
    }

    public void Clear()
    {
        _queue.Clear();
        _text = null;
        SetShown(false);
    }

    void Next()
    {
        if (_queue.Count == 0)
        {
            _text = null;
            SetShown(false);
            return;
        }
        _text = "★  " + _queue.Dequeue() + "  ★";
        _w = ThemeDB.FallbackFont.GetStringSize(_text, HorizontalAlignment.Left, -1, Fs).X;
        _x = Size.X;
        _pass = 0;
        SetShown(true);
    }

    void SetShown(bool on)
    {
        if (Visible == on) return;
        Visible = on;
        OnShown?.Invoke(on);
    }

    const int Fs = 28;

    public override void _Process(double delta)
    {
        if (_text == null) return;
        _x -= Speed * (float)delta;
        if (_x < -_w)
        {
            if (++_pass >= Passes) { Next(); return; }
            _x = Size.X;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_text == null) return;
        // Yarı saydam koyu zemin, alt kenarında ince altın çizgi.
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.05f, 0.04f, 0.02f, 0.5f));
        DrawLine(new Vector2(0, Size.Y - 1), new Vector2(Size.X, Size.Y - 1), new Color(HudArt.Gold, 0.55f), 2);
        var font = ThemeDB.FallbackFont;
        var p = new Vector2(_x, Size.Y / 2 + Fs * 0.35f);
        DrawStringOutline(font, p, _text, HorizontalAlignment.Left, -1, Fs, 5, new Color(0, 0, 0, 0.85f));
        DrawString(font, p, _text, HorizontalAlignment.Left, -1, Fs, TextColor);
    }
}

/// Ekranın kenarındaki başvuru simgeleri (etkinlik başına bir tane) ve dokununca açılan küçük Katıl / Vazgeç kutusu.
public partial class EventJoinDock : Control
{
    public const float Icon = 100;
    readonly List<EventJoinIcon> _icons = new List<EventJoinIcon>();
    PanelContainer _box;
    int _lastCount;
    Label _boxTitle;
    Button _joinBtn;
    EventJoinIcon _open;
    GameClient Client => NetworkManager.Instance.Client;

    public EventJoinDock()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _box = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        _box.AddThemeStyleboxOverride("panel", HudArt.PanelBox(14, 0.9f));
        AddChild(_box);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        _box.AddChild(v);
        _boxTitle = UiKit.Label(v, "", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Center);
        _boxTitle.AutowrapMode = TextServer.AutowrapMode.Off; // kaydırma kutuyu ilk ölçümde uzatıyordu
        _joinBtn = UiKit.Button(v, "", () => Join(_open?.EventId), new Color(0.2f, 0.5f, 0.25f), UiTheme.FontSmall, 66);
        UiKit.Button(v, "Vazgeç", () => Dismiss(_open), UiTheme.Dark, UiTheme.FontSmall, 58);
        _box.CustomMinimumSize = new Vector2(300, 0);
    }

    /// Dokunma yakalayan parçalar (HudTouch bunların üstünde dünyaya dokunmaz).
    public bool HitTest(Vector2 globalPos)
    {
        if (_box.Visible && _box.GetGlobalRect().HasPoint(globalPos)) return true;
        foreach (var i in _icons)
            if (i.Visible && i.GetGlobalRect().HasPoint(globalPos)) return true;
        return false;
    }

    public bool Has(string eventId) => Find(eventId) != null;
    public int Count => _icons.Count;
    public bool BoxOpen => _box.Visible;
    // Deneme (DevAutomation) için: simgenin ve "Katıl" butonunun ekrandaki yeri, ilk simgenin etkinliği.
    public Rect2 IconRect(int i) => _icons[i].GetGlobalRect();
    public Rect2 JoinButtonRect => _joinBtn.GetGlobalRect();
    public int IndexOf(string id) => _icons.FindIndex(i => i.EventId == id);
    public string FirstId => _icons.Count > 0 ? _icons[0].EventId : "";

    EventJoinIcon Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var i in _icons)
            if (i.EventId == id && i.SecondsLeft > 0) return i;
        return null;
    }

    public void Add(EventInvite inv)
    {
        Remove(Find(inv.EventId));
        var icon = new EventJoinIcon(inv);
        icon.Pressed += () => Toggle(icon);
        AddChild(icon);
        _icons.Add(icon);
        Layout();
    }

    /// Simge sayısı değişince (HudScreen parti listesini simgelerin altına kaydırır).
    public Action<int> OnCountChanged;

    /// Simgeye ya da sohbetteki [Katıl]'a dokununca başvuru. Süre dolduysa false.
    public bool Join(string eventId)
    {
        var icon = Find(eventId);
        if (icon == null) return false;
        Client.ReplyEvent(icon.EventId, true);
        Remove(icon);
        return true;
    }

    void Dismiss(EventJoinIcon icon) => Remove(icon); // başvurmamış sayılır (sunucuya bir şey gitmez)

    void Toggle(EventJoinIcon icon)
    {
        if (_box.Visible && _open == icon) { CloseBox(); return; }
        _open = icon;
        UpdateBoxTitle();
        _joinBtn.Text = JoinLabel(icon.EventName);
        _box.Visible = true;
        Layout();
        Callable.From(Layout).CallDeferred();
    }

    void UpdateBoxTitle()
    {
        if (_open == null) return;
        string where = _open.MapName == _open.EventName || string.IsNullOrEmpty(_open.MapName) ? "" : $" · {_open.MapName}";
        _boxTitle.Text = $"{_open.EventName}{where} · {Math.Max(0, _open.SecondsLeft)} sn";
    }

    void CloseBox()
    {
        _box.Visible = false;
        _open = null;
    }

    void Remove(EventJoinIcon icon)
    {
        if (icon == null) return;
        if (_open == icon) CloseBox();
        _icons.Remove(icon);
        icon.QueueFree();
        Layout();
    }

    public void Clear()
    {
        CloseBox();
        foreach (var i in _icons) i.QueueFree();
        _icons.Clear();
        Layout();
    }

    /// "Jungle'a katıl", "Canavar Dalgaları'na katıl", "Hazine Avı'na katıl".
    public static string JoinLabel(string name)
    {
        if (string.IsNullOrEmpty(name)) return "Katıl";
        if (name.EndsWith("Jungle")) return name + "'a katıl"; // "cangıl" diye okunur
        const string back = "aıou", front = "eiöü";
        char last = char.ToLowerInvariant(name[^1]);
        bool vowelEnd = back.IndexOf(last) >= 0 || front.IndexOf(last) >= 0;
        char v = 'a';
        for (int i = name.Length - 1; i >= 0; i--)
        {
            char ch = char.ToLowerInvariant(name[i]);
            if (back.IndexOf(ch) >= 0) { v = 'a'; break; }
            if (front.IndexOf(ch) >= 0) { v = 'e'; break; }
        }
        // Tamlama (Canavar Dalgaları, Hazine Avı): araya n; tek kelime ünlüyle bitiyorsa y.
        string buffer = !vowelEnd ? "" : (name.Contains(' ') && "ıiuü".IndexOf(last) >= 0 ? "n" : "y");
        return $"{name}'{buffer}{v} katıl";
    }

    /// Simgeler sağ kenara yaslı, yan yana (sağdan sola); kutu açık simgenin solunda.
    void Layout()
    {
        for (int k = 0; k < _icons.Count; k++)
        {
            var i = _icons[k];
            i.Position = new Vector2(Size.X - (k + 1) * (Icon + 10) + 10, 0);
            i.Size = new Vector2(Icon, Icon);
        }
        if (_icons.Count != _lastCount)
        {
            _lastCount = _icons.Count;
            OnCountChanged?.Invoke(_lastCount);
        }
        if (_box.Visible && _open != null)
        {
            _box.Size = Vector2.Zero; // içeriğin en küçük boyuna in
            _box.Position = new Vector2(_open.Position.X - _box.Size.X - 10, 0);
        }
    }

    public override void _Process(double delta)
    {
        for (int k = _icons.Count - 1; k >= 0; k--)
            if (_icons[k].SecondsLeft <= 0) Remove(_icons[k]); // süre bitti: sessizce kaybolur
        if (_box.Visible) UpdateBoxTitle();
    }
}

/// Yanıp sönen yuvarlak etkinlik simgesi, altında kalan süre.
public partial class EventJoinIcon : Button
{
    public readonly string EventId, EventName, MapName;
    readonly long _until;

    public EventJoinIcon(EventInvite inv)
    {
        EventId = inv.EventId;
        EventName = inv.Name;
        MapName = inv.MapName;
        _until = inv.AcceptUntilMs;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        foreach (var st in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(st, new StyleBoxEmpty());
    }

    public int SecondsLeft => (int)Math.Ceiling((_until - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 1000.0);

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        float r = Size.X / 2 - 8;
        var c = Size / 2;
        // Yanıp sönme: dışta nabız gibi büyüyüp kaybolan halka + zeminin parlaklığı.
        float t = (float)(Time.GetTicksMsec() % 1200) / 1200f;
        float glow = 0.5f + 0.5f * Mathf.Sin(t * Mathf.Tau);
        DrawArc(c, r + 2 + t * 10, 0, Mathf.Tau, 48, new Color(1f, 0.9f, 0.3f, 0.8f * (1 - t)), 4, true);
        DrawCircle(c + new Vector2(0, 3), r + 2, new Color(0, 0, 0, 0.4f));
        var mid = new Color(0.16f, 0.36f, 0.18f).Lerp(new Color(0.3f, 0.6f, 0.25f), glow);
        HudArt.Orb(this, c, r, new Color(0.06f, 0.14f, 0.07f, 0.95f), mid, 6);
        HudArt.GoldRing(this, c, r, Mathf.Max(3, r * 0.08f), 0.7f + 0.3f * glow);
        DrawGlyph(c - new Vector2(0, r * 0.18f), r * 0.5f);
        // Kalan süre simgenin üstünde (alt yarısında, koyu bant üzerinde).
        var band = new Rect2(c.X - r * 0.78f, c.Y + r * 0.28f, r * 1.56f, r * 0.5f);
        DrawRect(band, new Color(0, 0, 0, 0.55f));
        HudArt.Text(this, $"{Math.Max(0, SecondsLeft)} sn", new Vector2(c.X, band.GetCenter().Y), 22, new Color(1f, 0.92f, 0.4f), 4);
    }

    /// Etkinliğe göre simge: Jungle yaprak, dalgalar kılıç, hazine yıldız.
    void DrawGlyph(Vector2 c, float s)
    {
        switch (EventId)
        {
            case "canavar_dalgalari": HudArt.Icon(this, "kilic", c, s * 1.5f, Colors.White); return;
            case "kale_savasi": HudArt.Icon(this, "sehir", c, s * 1.6f, Colors.White); return;
            case "hazine_avi": HudArt.Icon(this, "yildiz", c, s * 1.5f, Colors.White); return;
        }
        // Yaprak (Jungle ve diğerleri).
        var pts = new List<Vector2>();
        for (int i = 0; i <= 16; i++)
        {
            float a = i / 16f;
            pts.Add(c + new Vector2(-s + 2 * s * a, -Mathf.Sin(a * Mathf.Pi) * s * 0.55f).Rotated(-0.6f));
        }
        for (int i = 15; i >= 1; i--)
        {
            float a = i / 16f;
            pts.Add(c + new Vector2(-s + 2 * s * a, Mathf.Sin(a * Mathf.Pi) * s * 0.55f).Rotated(-0.6f));
        }
        DrawColoredPolygon(pts.ToArray(), new Color(0.55f, 0.92f, 0.35f));
        DrawLine(c + new Vector2(-s * 1.15f, 0).Rotated(-0.6f), c + new Vector2(s * 0.9f, 0).Rotated(-0.6f), new Color(0.12f, 0.35f, 0.1f), 3, true);
    }
}

/// Katıldığın etkinliğin adı, kalan süresi, kişi sayısı ve etkinliğe özel bilgisi.
public partial class EventBanner : PanelContainer
{
    Label _text;
    EventStatus _st;

    public EventBanner()
    {
        var sb = UiTheme.Box(new Color(0.12f, 0.09f, 0.05f, 0.85f), 14);
        sb.BorderColor = UiTheme.Accent;
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        AddThemeStyleboxOverride("panel", sb);
        MouseFilter = MouseFilterEnum.Ignore;
        _text = UiKit.Label(this, "", UiTheme.FontSmall + 2, UiTheme.Accent, HorizontalAlignment.Center);
        Visible = false;
    }

    public void Set(EventStatus st)
    {
        _st = st.Active ? st : null;
        Visible = _st != null;
        Update();
    }

    void Update()
    {
        if (_st == null) return;
        long left = Math.Max(0, (_st.EndsMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 1000);
        string s = $"{_st.Name} · {left / 60}:{left % 60:00} · {_st.Players} kişi";
        if (!string.IsNullOrEmpty(_st.Info)) s += "\n" + _st.Info;
        _text.Text = s;
    }

    public override void _Process(double delta)
    {
        if (Visible) Update();
    }
}
