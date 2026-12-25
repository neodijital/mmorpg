// Destek talepleri (tiket): solda oyuncunun talepleri ve durumu, sağda seçilen talebin yazışması ve cevap satırı.
// Ayarlar → Destek ve kurallar → Taleplerim (sunucu: server/internal/game/ticket.go). Aynı talepler sitede de görünür.

using System;
using Godot;
using Google.Protobuf.Collections;
using Mmo.Net.Proto;

public partial class TalepWindow : GameWindow
{
    public const int EnFazla = 500;   // sunucu: ticketReplyMax

    static readonly Color Yesil = new Color(0.55f, 0.85f, 0.5f), Sari = new Color(1f, 0.82f, 0.45f);

    readonly VBoxContainer _liste, _yazisma;
    readonly ScrollContainer _kaydir;
    readonly Label _baslik;
    readonly HBoxContainer _cevapSatiri;
    readonly LineEdit _cevap;
    readonly Label _kapali;
    RepeatedField<Ticket> _talepler;
    Ticket _acik;
    long _secili;

    public TalepWindow() : base("Destek Taleplerim", new Vector2(1700, 940))
    {
        var ust = new HBoxContainer();
        ust.AddThemeConstantOverride("separation", 16);
        Body.AddChild(ust);
        var not = UiKit.Label(ust, "Her şikâyetin ve yazın numaralı bir taleptir. Ekibimiz burada cevap yazar.", UiTheme.FontSmall, UiTheme.TextDim);
        not.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        not.VerticalAlignment = VerticalAlignment.Center;
        UiKit.Button(ust, "Yeni talep aç", YeniTalep, UiTheme.AccentDark, UiTheme.FontNormal, 80).CustomMinimumSize = new Vector2(300, 80);

        var h = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 20);
        Body.AddChild(h);
        _liste = Kaydirma(h, 1f, out _);
        var sag = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.6f };
        sag.AddThemeConstantOverride("separation", 12);
        h.AddChild(sag);
        _baslik = UiKit.Label(sag, "", UiTheme.FontNormal, HudArt.Gold);
        _yazisma = Kaydirma(sag, 1f, out _kaydir);
        _kapali = UiKit.Label(sag, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _cevapSatiri = new HBoxContainer();
        _cevapSatiri.AddThemeConstantOverride("separation", 12);
        sag.AddChild(_cevapSatiri);
        _cevap = UiKit.Input(_cevapSatiri, "cevabını yaz", EnFazla, false, UiTheme.FontSmall, 84);
        _cevap.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cevap.TextSubmitted += _ => Gonder();
        UiKit.Button(_cevapSatiri, "Gönder", Gonder, UiTheme.AccentDark, UiTheme.FontNormal, 84).CustomMinimumSize = new Vector2(190, 84);

        Action<TicketState> geldi = Geldi;
        Listen(c => c.OnTicketState += geldi, c => c.OnTicketState -= geldi);
        Action<ReportResult> acildi = r => { if (r.Ok && Visible) GetTree().CreateTimer(1.0).Timeout += ListeIste; };   // kayıt yazılınca
        Listen(c => c.OnReportResult += acildi, c => c.OnReportResult -= acildi);
    }

    static VBoxContainer Kaydirma(Control ana, float oran, out ScrollContainer s)
    {
        s = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = oran,
        };
        ana.AddChild(s);
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 10);
        s.AddChild(v);
        return v;
    }

    /// Pencereyi aç, listeyi sunucudan iste.
    public void Request()
    {
        _acik = null;
        _secili = 0;
        Open();
        ListeIste();
    }

    void ListeIste()
    {
        if (IsInstanceValid(this) && Visible) Client.TicketList();
    }

    public static void YeniTalep() => GameUI.Instance?.Yazi.Talep((sebep, yazi) => NetworkManager.Instance.Client.Report(sebep, yazi));

    /// Talebi aç (deneme aracı da kullanır).
    public void Ac(long id)
    {
        _secili = id;
        Client.TicketOpen(id);
        Refresh();
    }

    public void Yaz(string yazi) { _cevap.Text = yazi; Gonder(); }

    void Gonder()
    {
        string s = _cevap.Text.Trim();
        if (s.Length < 2 || _acik == null) return;
        _cevap.ReleaseFocus();
        Client.TicketOpen(_acik.Id, s);
    }

    void Geldi(TicketState st)
    {
        if (!Visible) return;
        if (st.Message != "") GameUI.Instance?.Toast(st.Message, 4);
        if (st.List)
        {
            _talepler = st.Tickets;
            // Okunmamış cevabı olan, yoksa en üstteki talep kendiliğinden açılır.
            if (_secili == 0 && _talepler.Count > 0)
            {
                var ilk = _talepler[0];
                foreach (var t in _talepler) if (t.Unread) { ilk = t; break; }
                Ac(ilk.Id);
                return;
            }
        }
        if (st.Open != null && st.Open.Id == _secili)
        {
            if (st.Message == "" && _acik != null && _acik.Id == st.Open.Id && st.Open.Messages.Count > _acik.Messages.Count) _cevap.Text = "";
            _acik = st.Open;
            if (_talepler != null)
                foreach (var t in _talepler)
                    if (t.Id == _acik.Id) { t.Unread = false; t.Status = _acik.Status; }
        }
        Refresh();
    }

    public static string Konu(Ticket t)
    {
        string ad = t.Reason switch
        {
            ReportReason.ReportAbuse => "Küfür, taciz", ReportReason.ReportCheat => "Hile, bot", ReportReason.ReportScam => "Dolandırıcılık",
            ReportReason.ReportAdvert => "Reklam, satış", ReportReason.ReportName => "Uygunsuz ad", ReportReason.ReportBug => "Hata bildirimi",
            ReportReason.ReportAppeal => "Cezaya itiraz", ReportReason.ReportIdea => "Öneri", ReportReason.ReportQuestion => "Soru",
            ReportReason.ReportAccount => "Hesap sorunu", _ => "Diğer",
        };
        return t.TargetName != "" ? $"{t.TargetName}: {ad}" : ad;
    }

    static (string, Color) Durum(int s) => s switch { 0 => ("İnceleniyor", Sari), 1 => ("Cevaplandı", Yesil), _ => ("Kapandı", UiTheme.TextDim) };

    static string Zaman(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("d MMM HH:mm", UiKit.Tr);

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_liste);
        ClearChildren(_yazisma);
        if (_talepler == null) UiKit.Label(_liste, "Yükleniyor…", UiTheme.FontSmall, UiTheme.TextDim);
        else if (_talepler.Count == 0) UiKit.BosDurum(_liste, "posta", "Talebin yok", "Bir sorun olursa \"Yeni talep aç\"a bas.");
        else foreach (var t in _talepler) Satir(t);
        bool acik = _acik != null && _acik.Id == _secili;
        _cevapSatiri.Visible = acik && _acik.Status != 2;
        _kapali.Visible = acik && _acik.Status == 2;
        _baslik.Text = acik ? $"#{_acik.Id}  {Konu(_acik)}" : "";
        if (!acik) return;
        _kapali.Text = "Bu talep kapandı. Sorun sürüyorsa yeni bir talep aç.";
        Balon("Sen", _acik.Note != "" ? _acik.Note : "(açıklama yazılmadı)", _acik.CreatedMs, false);
        foreach (var m in _acik.Messages) Balon(m.Staff ? "Elvoras Online Ekibi" : "Sen", m.Body, m.AtMs, m.Staff);
        if (_acik.Status == 0) UiKit.Label(_yazisma, "Ekibimiz inceliyor. Cevap gelince menüde haber veririz.", UiTheme.FontSmall - 2, UiTheme.TextDim, HorizontalAlignment.Center);
        EnAlta();
    }

    async void EnAlta()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(this)) _kaydir.ScrollVertical = 100000;
    }

    void Satir(Ticket t)
    {
        var (durum, renk) = Durum(t.Status);
        var b = new Button
        {
            FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 108), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = HorizontalAlignment.Left, ClipText = true,
            Text = $"{(t.Unread ? "● " : "")}#{t.Id}  {Konu(t)}\n{durum}  ·  {Zaman(t.UpdatedMs)}",
        };
        b.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall - 2);
        b.AddThemeColorOverride("font_color", t.Unread ? new Color(1f, 0.88f, 0.55f) : renk);
        UiKit.SetButtonColor(b, t.Id == _secili ? new Color(0.3f, 0.22f, 0.08f, 0.97f) : new Color(0.11f, 0.12f, 0.15f, 0.95f));
        long id = t.Id;
        b.Pressed += () => Ac(id);
        _liste.AddChild(b);
    }

    void Balon(string kim, string yazi, long ms, bool ekip)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(ekip ? new Color(0.24f, 0.18f, 0.07f, 0.95f) : new Color(0.12f, 0.14f, 0.19f, 0.95f), 16));
        var ic = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ic.AddThemeConstantOverride(ekip ? "margin_right" : "margin_left", 70);   // karşılıklı konuşma gibi dursun
        ic.AddChild(p);
        _yazisma.AddChild(ic);
        var v = new VBoxContainer();
        p.AddChild(v);
        UiKit.Label(v, $"{kim}  ·  {Zaman(ms)}", UiTheme.FontSmall - 6, ekip ? HudArt.Gold : UiTheme.TextDim);
        UiKit.Label(v, yazi, UiTheme.FontSmall, UiTheme.Text).AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }
}
