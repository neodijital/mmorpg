// Kale Savaşı penceresi (Etkinlikler → Kale Savaşı → Aç). Üstte kalenin sahibi, kasa ve sıradaki savaş; altında üç sekme:
// Savaş (kaydolan klanlar ve kurallar), Kadro (Lider ve Yardımcı 15 asil, 5 yedek seçer). Savaş saatinde "Savaşa gir".
// Bütün denetim sunucuda (server/internal/game/castle.go); burada yalnız gösterilir.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Mmo.Net.Proto;

public partial class KalePencere : GameWindow
{
    static readonly CultureInfo Turkce = new("tr-TR");
    static readonly Color Yesil = new(0.2f, 0.5f, 0.25f);

    readonly KlanArma _arma;
    readonly Label _sahip, _alt, _saat, _durum, _not;
    readonly Button _kaydol, _gir, _sekSavas, _sekKadro;
    readonly VBoxContainer _liste;
    readonly HBoxContainer _kayitAlt;
    readonly Label _sayi;
    readonly Button _kaydet;
    CastleInfo _b;
    int _sekme;
    double _yenile;
    // Kadro düzenlemesi: karakter → 0 yok, 1 asil, 2 yedek. Kaydedilmemiş değişiklik varken sunucudan gelen üstüne yazmaz.
    readonly Dictionary<long, int> _yer = new();
    bool _degisti;

    public KalePencere() : base("Kale Savaşı", new Vector2(1320, 980))
    {
        var kart = new PanelContainer();
        var sb = HudArt.PanelBox(18, 0.9f, 16);
        sb.BgColor = new Color(0.10f, 0.085f, 0.075f, 0.95f);
        kart.AddThemeStyleboxOverride("panel", sb);
        Body.AddChild(kart);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 22);
        kart.AddChild(h);
        h.AddChild(_arma = new KlanArma(new Vector2(110, 128)));
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        v.AddThemeConstantOverride("separation", 2);
        h.AddChild(v);
        _sahip = UiKit.Label(v, "", UiTheme.FontLarge, HudArt.Gold);
        _alt = UiKit.Label(v, "", UiTheme.FontSmall - 2, UiTheme.TextDim);
        _saat = UiKit.Label(v, "", UiTheme.FontSmall + 2, UiTheme.Text);
        _durum = UiKit.Label(v, "", UiTheme.FontSmall - 2, UiTheme.TextDim);
        foreach (var l in new[] { _alt, _durum }) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var sag = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        h.AddChild(sag);
        _gir = SmallButton(sag, "Savaşa gir", () => { Client.CastleEnter(); Close(); }, new Color(0.62f, 0.16f, 0.10f));
        _gir.CustomMinimumSize = new Vector2(290, 92);
        _kaydol = SmallButton(sag, "Klanı kaydet", () => Client.CastleRegister(), Yesil);
        _kaydol.CustomMinimumSize = new Vector2(290, 80);
        _not = UiKit.Label(Body, "", UiTheme.FontSmall - 2, UiTheme.Accent);
        _not.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        var sekmeler = new HBoxContainer();
        sekmeler.AddThemeConstantOverride("separation", 12);
        Body.AddChild(sekmeler);
        _sekSavas = SmallButton(sekmeler, "Savaş", () => Sekme(0));
        _sekKadro = SmallButton(sekmeler, "Kadro", () => Sekme(1));
        foreach (var b in new[] { _sekSavas, _sekKadro }) b.CustomMinimumSize = new Vector2(220, 70);
        _liste = Scroll(Body);
        _kayitAlt = new HBoxContainer();
        _kayitAlt.AddThemeConstantOverride("separation", 16);
        Body.AddChild(_kayitAlt);
        _sayi = UiKit.Label(_kayitAlt, "", UiTheme.FontSmall, UiTheme.Text);
        _sayi.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _kaydet = SmallButton(_kayitAlt, "Kadroyu kaydet", KadroKaydet, Yesil);
        _kaydet.CustomMinimumSize = new Vector2(320, 74);

        Action<CastleInfo> g = Goster;
        Listen(c => c.OnCastleInfo += g, c => c.OnCastleInfo -= g);
    }

    public void Goster(CastleInfo b)
    {
        _b = b;
        if (!string.IsNullOrEmpty(b.Message))
        {
            GameUI.Instance?.Toast(b.Message, 4);
            _degisti = false;
        }
        if (!_degisti) KadroAl();
        Refresh();
    }

    public void Request()
    {
        _degisti = false;
        Open();
        Client.CastleInfoReq();
    }

    /// 0 Savaş, 1 Kadro (oto-test de kullanır).
    public void Sekme(int s)
    {
        _sekme = s;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (!Visible || _b == null) return;
        SaatYaz();
        _yenile += delta;
        if (_yenile < 15) return;
        _yenile = 0;
        Client.CastleInfoReq();
    }

    static string Sayi(long n) => n.ToString("N0", Turkce);

    static string Kalan(long ms)
    {
        long s = Math.Max(0, (ms - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 1000);
        return s >= 86400 ? $"{s / 86400} gün {s % 86400 / 3600} saat" : s >= 3600 ? $"{s / 3600} saat {s % 3600 / 60} dk" : $"{s / 60}:{s % 60:00}";
    }

    void SaatYaz()
    {
        var b = _b;
        if (b.StartMs == 0) { _saat.Text = "Sıradaki savaş henüz planlanmadı."; _durum.Text = ""; return; }
        _saat.Text = b.Phase == 3 ? $"Savaş sürüyor, bitmesine {Kalan(b.EndMs)}" : $"Sıradaki savaş: {EventsWindow.When(b.StartMs)}  ({Kalan(b.StartMs)} sonra)";
        _durum.Text = b.Phase switch
        {
            0 => $"Kayıt açık, {EventsWindow.When(b.RegisterUntilMs)} kapanır.",
            1 => $"Kayıt kapandı, savaşacak klanlar belli. Giriş {EventsWindow.When(b.EnterFromMs)} açılır.",
            2 => "Giriş açık: kadrodakiler Taht Vadisi'ne girebilir.",
            _ => "Kadrodakiler savaş bitene kadar girebilir.",
        };
    }

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_liste);
        var b = _b;
        _kayitAlt.Visible = false;
        _gir.Visible = _kaydol.Visible = false;
        if (b == null)
        {
            _sahip.Text = "Yükleniyor…";
            _alt.Text = _saat.Text = _durum.Text = _not.Text = "";
            return;
        }
        _arma.Takim = b.Owner == "" ? 0 : b.OwnerColor;
        _sahip.Text = b.Owner == "" ? "Kalenin sahibi yok" : b.Owner;
        _sahip.AddThemeColorOverride("font_color", b.Owner == "" ? UiTheme.TextDim : Kale.Renk(b.OwnerColor));
        _alt.Text = b.Owner == "" ? "İlk savaşı kazanan klan kaleyi alır."
            : (b.Streak > 1 ? $"{b.Streak} haftadır elinde  ·  " : "") + $"Kasa: {Sayi(b.Treasury)} / {Sayi(b.TreasuryCap)} Gold";
        SaatYaz();
        _gir.Visible = b.Phase >= 2 && (b.CanEnter || b.Registered);
        _gir.Disabled = !b.CanEnter;
        _kaydol.Visible = b.Phase == 0 && !b.Registered;
        _kaydol.Disabled = !b.CanRegister;
        _not.Text = b.Phase >= 2 && b.Registered ? (b.CanEnter ? "" : b.EnterNote)
            : b.Phase == 0 && !b.Registered ? (b.CanRegister ? $"Kayıt ücreti {Sayi(b.Fee)} Gold, savaşa çıkamazsanız geri verilir." : b.RegisterNote)
            : b.Registered ? "Klanın kayıtlı." + (b.CanEdit ? " Kadroyu Kadro sekmesinden seç; seçmezsen haftanın PvP puanı en yüksek üyeler girer." : "") : "";
        _not.Visible = _not.Text != "";
        _sekKadro.Visible = b.Registered && b.Roster.Count > 0;
        if (!_sekKadro.Visible) _sekme = 0;
        UiKit.SetButtonColor(_sekSavas, _sekme == 0 ? UiTheme.AccentDark : UiTheme.Button);
        UiKit.SetButtonColor(_sekKadro, _sekme == 1 ? UiTheme.AccentDark : UiTheme.Button);
        if (_sekme == 1) Kadro(b); else Savas(b);
    }

    void Baslik(string t) => UiKit.Label(_liste, t, UiTheme.FontSmall, UiTheme.Accent);

    HBoxContainer Satir(bool vurgulu)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sb = UiTheme.Box(vurgulu ? new Color(0.20f, 0.17f, 0.08f, 0.95f) : UiTheme.PanelLight, 12);
        sb.SetCornerRadiusAll(10);
        p.AddThemeStyleboxOverride("panel", sb);
        _liste.AddChild(p);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 14);
        p.AddChild(h);
        return h;
    }

    static RichTextLabel Metin(Node p, string bb)
    {
        var t = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        t.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        t.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall);
        t.Text = bb;
        p.AddChild(t);
        return t;
    }

    void Savas(CastleInfo b)
    {
        Baslik(b.Phase == 0 ? "Kaydolan klanlar (kaleye karşı en güçlü üç klan savaşır)" : "Bu haftanın klanları");
        if (b.Applicants.Count == 0) UiKit.Label(_liste, "Henüz kaydolan klan yok. İlk sen kaydet!", UiTheme.FontSmall, UiTheme.TextDim);
        for (int i = 0; i < b.Applicants.Count; i++)
        {
            var a = b.Applicants[i];
            var h = Satir(a.Mine);
            Metin(h, $"[b]{UiKit.EscapeBb(a.Clan)}[/b]" + (a.Owner ? "   [color=#ffd27a]kalenin sahibi[/color]" : "") + (a.Mine ? "   [color=#7fe07f]senin klanın[/color]" : "") +
                     $"\n[color=#a0a4ad]{a.Members} savaşçı   ·   haftalık PvP puanı {Sayi(a.PvpPoints)}[/color]");
        }
        if (!string.IsNullOrEmpty(b.LastResult))
        {
            Baslik("Son savaş");
            UiKit.Label(_liste, b.LastResult, UiTheme.FontSmall - 2, UiTheme.Text).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        Baslik("Kurallar");
        foreach (var k in b.Rules.Split('\n'))
        {
            int i = k.IndexOf(':');
            string bas = i is > 0 and < 10 ? k[..i] : "", son = bas != "" ? k[(i + 1)..].Trim() : k;
            if (son.Length > 0) son = char.ToUpper(son[0], Turkce) + son[1..];
            var h = new HBoxContainer();
            h.AddThemeConstantOverride("separation", 12);
            _liste.AddChild(h);
            var l = UiKit.Label(h, bas == "" ? "•" : bas, UiTheme.FontSmall - 2, bas == "" ? UiTheme.TextDim : new Color(1f, 0.89f, 0.63f));
            l.CustomMinimumSize = new Vector2(130, 0);
            l.VerticalAlignment = VerticalAlignment.Top;
            l.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            var m = UiKit.Label(h, son, UiTheme.FontSmall - 2, UiTheme.Text);
            m.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            m.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
    }

    // ---------------------------------------------------------------- kadro

    void KadroAl()
    {
        _yer.Clear();
        foreach (var m in _b.Roster) _yer[m.CharacterId] = m.Slot;
    }

    int Kac(int yer) => _yer.Values.Count(v => v == yer);

    void Kadro(CastleInfo b)
    {
        _kayitAlt.Visible = true;
        _kaydet.Visible = b.CanEdit;
        _kaydet.Disabled = !_degisti;
        _sayi.Text = $"Asil {Kac(1)} / {b.MaxStarters}   ·   Yedek {Kac(2)} / {b.MaxReserves}";
        foreach (var m in b.Roster)
        {
            int yer = _yer.GetValueOrDefault(m.CharacterId);
            var h = Satir(yer == 1);
            if (Simge.Sinif(m.Class) is Texture2D sinif)
                h.AddChild(new TextureRect
                {
                    Texture = sinif, CustomMinimumSize = new Vector2(44, 44), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    Modulate = GameTexts.ClassColor(m.Class).Lightened(0.25f), MouseFilter = MouseFilterEnum.Ignore,
                });
            Metin(h, $"[b]{UiKit.EscapeBb(m.Name)}[/b]   " + (m.Online ? "[color=#7fe07f]● çevrimiçi[/color]" : "[color=#8a8e96]○ çevrimdışı[/color]") +
                     $"\n[color=#a0a4ad]Sv {m.Level} {GameTexts.ClassName(m.Class)}   ·   PvP {Sayi(m.PvpPoints)}[/color]" +
                     (string.IsNullOrEmpty(m.Blocked) ? "" : $"   [color=#ff9a84]{UiKit.EscapeBb(m.Blocked)}[/color]"));
            if (!b.CanEdit)
            {
                if (yer != 0) UiKit.Label(h, yer == 1 ? "Asil" : "Yedek", UiTheme.FontSmall, yer == 1 ? HudArt.Gold : UiTheme.TextDim);
                continue;
            }
            foreach (int k in new[] { 1, 2 })
            {
                long id = m.CharacterId;
                int y = k;
                var d = SmallButton(h, k == 1 ? "Asil" : "Yedek", () => Sec(id, y), yer == k ? (k == 1 ? UiTheme.AccentDark : new Color(0.20f, 0.36f, 0.55f)) : UiTheme.Button);
                d.Disabled = !string.IsNullOrEmpty(m.Blocked) && yer != k;
            }
        }
    }

    void Sec(long id, int yer)
    {
        int once = _yer.GetValueOrDefault(id);
        if (once != yer && Kac(yer) >= (yer == 1 ? _b.MaxStarters : _b.MaxReserves))
        {
            GameUI.Instance?.Toast(yer == 1 ? $"En çok {_b.MaxStarters} asil seçilir." : $"En çok {_b.MaxReserves} yedek seçilir.");
            return;
        }
        _yer[id] = once == yer ? 0 : yer;
        _degisti = true;
        Refresh();
    }

    void KadroKaydet()
    {
        Client.CastleRoster(_yer.Where(x => x.Value == 1).Select(x => x.Key), _yer.Where(x => x.Value == 2).Select(x => x.Key));
        _degisti = false;
    }
}
