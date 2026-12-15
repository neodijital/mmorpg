// Saatli etkinlikler: saat gelince çıkan Kabul / Reddet daveti ve katılınca üstte duran etkinlik şeridi.
// Davet ekranı oyunu durdurmaz (dövüşte de çıkabilir); süre dolunca kendiliğinden kapanır.

using System;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class EventInvitePanel : PanelContainer
{
    Label _title, _desc, _timer;
    EventInvite _inv;
    GameClient Client => NetworkManager.Instance.Client;

    public EventInvitePanel()
    {
        var sb = UiTheme.Box(new Color(0.16f, 0.12f, 0.06f, 0.97f), 30);
        sb.BorderColor = UiTheme.Accent;
        sb.SetBorderWidthAll(4);
        sb.SetCornerRadiusAll(16);
        AddThemeStyleboxOverride("panel", sb);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        UiKit.Label(v, "ETKİNLİK", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _title = UiKit.Label(v, "", UiTheme.FontLarge, UiTheme.Accent, HorizontalAlignment.Center);
        _desc = UiKit.Label(v, "", UiTheme.FontSmall + 2, UiTheme.Text, HorizontalAlignment.Center);
        _desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _desc.CustomMinimumSize = new Vector2(860, 0);
        _timer = UiKit.Label(v, "", UiTheme.FontNormal, UiTheme.Text, HorizontalAlignment.Center);
        var h = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        h.AddThemeConstantOverride("separation", 30);
        v.AddChild(h);
        var yes = UiKit.Button(h, "Kabul Et", () => Reply(true), new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 90);
        yes.CustomMinimumSize = new Vector2(300, 90);
        var no = UiKit.Button(h, "Reddet", () => Reply(false), UiTheme.Danger, UiTheme.FontNormal, 90);
        no.CustomMinimumSize = new Vector2(300, 90);
        Visible = false;
    }

    public string EventId => _inv?.EventId;

    public void Show(EventInvite inv)
    {
        _inv = inv;
        _title.Text = inv.Name;
        _desc.Text = $"{inv.Description}\nYer: {inv.MapName} · Süre: {inv.DurationMin} dakika";
        Visible = true;
        MoveToFront();
        UpdateTimer();
    }

    public void Reply(bool accept)
    {
        if (_inv == null) return;
        Client.ReplyEvent(_inv.EventId, accept);
        _inv = null;
        Visible = false;
    }

    void UpdateTimer()
    {
        if (_inv == null) return;
        long left = (_inv.AcceptUntilMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 1000;
        if (left <= 0)
        {
            _inv = null;
            Visible = false;
            return;
        }
        _timer.Text = $"Katılmak için {left} saniye";
    }

    public override void _Process(double delta)
    {
        if (Visible) UpdateTimer();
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
        if (!string.IsNullOrEmpty(_st.Info)) s += " · " + _st.Info;
        _text.Text = s;
    }

    public override void _Process(double delta)
    {
        if (Visible) Update();
    }
}
