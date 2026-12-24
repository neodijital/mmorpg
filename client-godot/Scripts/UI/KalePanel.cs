// Kale Savaşı göstergesi: üst ortada, savaşta etkinlik şeridinin yerinde. Üst sırada klanlar (arma, ad, puan, alandaki
// kişi) ve ortada kalan süre; altında taht ile üç kulenin sahibi ve alınma payı, kapıların canı; en altta tek satır uyarı
// (başlama sayacı, tahtta kimse yok, ödül için kalan süre). Dokunmayı engellemez. Durum: Kale.Durum (saniyede bir).
// KlanArma: kalkan üstünde klan arması (Stil/klan_arma.gdshader). KaleSonuc: savaş bitince sıralama ve ödül.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Kalkan üstünde klan arması; renk ve arma takım numarasından.
public partial class KlanArma : ColorRect
{
    int _takim = -1;
    readonly ShaderMaterial _mat = new() { Shader = GD.Load<Shader>("res://Stil/klan_arma.gdshader") };

    public KlanArma(Vector2 boy, int takim = 0)
    {
        CustomMinimumSize = Size = boy;
        MouseFilter = MouseFilterEnum.Ignore;
        Material = _mat;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _mat.SetShaderParameter("boy", boy);
        Takim = takim;
    }

    public int Takim
    {
        get => _takim;
        set
        {
            if (_takim == value) return;
            _takim = value;
            _mat.SetShaderParameter("arma", value);
            _mat.SetShaderParameter("renk", Kale.BezRengi(value));
        }
    }
}

public partial class KalePanel : Control
{
    public const float W = 940, H = 156;
    const float UstH = 82, Orta = 156, Hucre = (W - Orta) / 4;

    static readonly string[] KuleAdi = { "Doğu", "Batı", "Kuzey" }, KapiAdi = { "Güney", "Batı", "Doğu" };
    public static string Kule(int i) => KuleAdi[i % 3];

    readonly KlanArma[] _arma = new KlanArma[4], _nokta = new KlanArma[4];
    readonly StyleBoxFlat _zemin, _benim, _orta;
    CastleState _st;
    long _sonSn = -1;
    float _nabiz;

    /// Taht ya da kule el değiştirdi, savaş başladı, son dakikalar: Kutlama gösterir (başlık, alt yazı, renk).
    public Action<string, string, Color> OnDuyuru;
    /// Görünürlüğü değişti (HudScreen üst ortadaki öbür kutuları aşağı kaydırır).
    public Action<bool> OnShown;

    public KalePanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        _zemin = HudArt.DuzKutu(0, 0.72f, 16);
        _benim = new StyleBoxFlat { BgColor = new Color(1f, 0.85f, 0.45f, 0.13f), AntiAliasing = true };
        _benim.SetCornerRadiusAll(14);
        _orta = HudArt.DuzKutu(0, 0.92f, 14);
        _orta.BorderColor = new Color(HudArt.Gold, 0.8f);
        for (int i = 0; i < 4; i++)
        {
            AddChild(_arma[i] = new KlanArma(new Vector2(38, 45)) { Visible = false });
            AddChild(_nokta[i] = new KlanArma(new Vector2(26, 30)));
        }
    }

    public void Set(CastleState d)
    {
        var once = _st;
        _st = d;
        if (Visible != (d != null))
        {
            Visible = d != null;
            OnShown?.Invoke(Visible);
        }
        if (d == null) return;
        // Tablette sol üstteki oyuncu kutusuna ve sağdaki düğmelere binmesin diye küçülür.
        PivotOffset = new Vector2(W / 2, 0);
        Scale = Vector2.One * Mathf.Clamp((GetViewportRect().Size.X - 1080) / W, 0.8f, 1);
        for (int i = 0; i < 4; i++)
        {
            _arma[i].Visible = i < d.Teams.Count;
            if (i >= d.Teams.Count) continue;
            _arma[i].Takim = d.Teams[i].Id;
            _arma[i].Position = new Vector2(HucreX(i, d.Teams.Count) + 9, 19);
        }
        for (int i = 0; i < 4; i++)
        {
            _nokta[i].Takim = Nokta(d, i).Owner;
            _nokta[i].Position = new Vector2(NoktaX(i) + 8, UstH + 7);
        }
        if (once != null) Karsilastir(once, d);
        QueueRedraw();
    }

    static CastlePoint Nokta(CastleState d, int i) => (i == 0 ? d.Throne : i <= d.Towers.Count ? d.Towers[i - 1] : null) ?? _bos;
    static readonly CastlePoint _bos = new();

    /// Klanlar ortadaki sayacın iki yanında; üç klan varsa ikisi solda.
    static float HucreX(int i, int n) => n <= 2 ? (i == 0 ? Hucre * 0.5f : W - Hucre * 1.5f) : i < 2 ? i * Hucre : Orta + i * Hucre;
    const float NoktaEn = 140;
    static float NoktaX(int i) => i * NoktaEn;

    void Karsilastir(CastleState a, CastleState b)
    {
        if (a.Phase == 0 && b.Phase == 1)
        {
            OnDuyuru?.Invoke("SAVAŞ BAŞLADI", "Tahtı ve kuleleri alın!", HudArt.Gold);
            Ses.Cal("gorev");
        }
        if (!a.DoublePoints && b.DoublePoints)
        {
            OnDuyuru?.Invoke("PUANLAR İKİ KAT", "Son dakikalar: taht ve kuleler iki kat puan veriyor", HudArt.Gold);
            Ses.Cal("uyari");
        }
        if (b.Phase == 0) return;
        for (int i = 0; i < 4; i++)
        {
            int e = Nokta(a, i).Owner, y = Nokta(b, i).Owner;
            if (e == y || y == 0) continue;
            string kim = Kale.TakimAdi(y);
            if (i == 0) OnDuyuru?.Invoke("TAHT EL DEĞİŞTİRDİ", y == b.MyTeam ? "Taht artık sizin. Bırakmayın!" : $"Yeni sahibi: {kim}", Kale.Renk(y));
            else if (y == b.MyTeam || e == b.MyTeam)
                OnDuyuru?.Invoke(y == b.MyTeam ? $"{KuleAdi[i - 1]} kulesi sizin" : $"{KuleAdi[i - 1]} kulesini kaybettiniz", y == b.MyTeam ? "" : $"Alan: {kim}", Kale.Renk(y));
            if (y == b.MyTeam) Ses.Cal("basari", i == 0 ? 0 : -4);
            else if (e == b.MyTeam) Ses.Cal("olmaz", -2);
        }
        for (int i = 0; i < a.Gates.Count && i < b.Gates.Count; i++)
            if (!a.Gates[i].Open && b.Gates[i].Open) OnDuyuru?.Invoke($"{KapiAdi[i]} kapısı kırıldı", "", new Color(1f, 0.72f, 0.45f));
    }

    static long Simdi => SunucuSaati.SimdiMs;
    static string Saat(long sn) => $"{sn / 60}:{sn % 60:00}";

    public override void _Process(double delta)
    {
        if (!Visible || _st == null) return;
        long sn = Simdi / 1000;
        _nabiz += (float)delta;
        // Alınmakta olan yer yanıp söner; yoksa saniyede bir çizim yeter.
        bool alinan = _st.Throne.CapBy != 0 || _st.Throne.Contested;
        foreach (var k in _st.Towers) alinan |= k.CapBy != 0 || k.Contested;
        if (sn == _sonSn && !alinan) return;
        _sonSn = sn;
        QueueRedraw();
    }

    void Yazi(string s, Vector2 p, int fs, Color c, float en = -1, HorizontalAlignment hiza = HorizontalAlignment.Left)
    {
        var font = UiYazi.Kalin;
        if (en > 0 && font.GetStringSize(s, HorizontalAlignment.Left, -1, fs).X > en)
        {
            while (s.Length > 1 && font.GetStringSize(s + "…", HorizontalAlignment.Left, -1, fs).X > en) s = s[..^1];
            s = s.TrimEnd() + "…";
        }
        DrawStringOutline(font, p, s, hiza, en, fs, 5, new Color(0, 0, 0, 0.8f));
        DrawString(font, p, s, hiza, en, fs, c);
    }

    public override void _Draw()
    {
        if (_st is not { } d) return;
        DrawStyleBox(_zemin, new Rect2(0, 0, W, UstH + 44));
        int enCok = 0;
        foreach (var t in d.Teams) enCok = Math.Max(enCok, t.Points);
        for (int i = 0; i < d.Teams.Count && i < 4; i++)
        {
            var t = d.Teams[i];
            float x = HucreX(i, d.Teams.Count);
            if (t.Id == d.MyTeam) DrawStyleBox(_benim, new Rect2(x + 4, 5, Hucre - 8, UstH - 10));
            Yazi(t.Name, new Vector2(x + 53, 32), 22, t.Id == d.MyTeam ? new Color(1f, 0.93f, 0.75f) : UiTheme.Text, Hucre - 58);
            Yazi(t.Points.ToString(), new Vector2(x + 53, 65), 31, Kale.Renk(t.Id));
            // Önde olan klanın puanının yanında taç.
            float pw = UiYazi.Kalin.GetStringSize(t.Points.ToString(), HorizontalAlignment.Left, -1, 31).X;
            if (t.Points > 0 && t.Points == enCok) Tac(new Vector2(x + 53 + pw + 15, 54), 10, HudArt.Gold);
            // Alandaki kişi sayısı, sağda.
            Yazi(t.Players.ToString(), new Vector2(x + 53, 64), 21, UiTheme.TextDim, Hucre - 64, HorizontalAlignment.Right);
            float kx = x + Hucre - 11 - UiYazi.Kalin.GetStringSize(t.Players.ToString(), HorizontalAlignment.Left, -1, 21).X - 10;
            DrawCircle(new Vector2(kx, 53), 3.2f, UiTheme.TextDim);
            DrawArc(new Vector2(kx, 64), 5.2f, Mathf.Pi, Mathf.Tau, 12, UiTheme.TextDim, 3.5f, true);
        }
        // Ortada süre.
        var ob = new Rect2(W / 2 - Orta / 2 + 4, -2, Orta - 8, UstH + 4);
        DrawStyleBox(_orta, ob);
        long kalan = Math.Max(0, ((d.Phase == 0 ? d.StartsMs : d.EndsMs) - Simdi + 999) / 1000);
        bool acele = d.Phase == 1 && kalan <= 60;
        HudArt.Text(this, Saat(kalan), new Vector2(W / 2, 30), 40, acele ? new Color(1f, 0.55f, 0.4f) : Colors.White);
        HudArt.Text(this, d.Phase == 0 ? "başlıyor" : d.DoublePoints ? "PUANLAR 2 KAT" : "kalan süre", new Vector2(W / 2, 64), d.DoublePoints ? 19 : 22,
            d.DoublePoints ? HudArt.Gold : UiTheme.TextDim, 4);
        // Taht ve kuleler.
        for (int i = 0; i < 4; i++) NoktaCiz(d, i);
        // Kapılar: kırık olan boş çubuk.
        float gx = 4 * NoktaEn + 14;
        for (int i = 0; i < d.Gates.Count && i < 3; i++)
        {
            var g = d.Gates[i];
            float x = gx + i * 122f, pay = g.Open || g.MaxHp <= 0 ? 0 : Mathf.Clamp((float)g.Hp / g.MaxHp, 0, 1);
            Yazi(g.Open ? "kırık" : KapiAdi[i] + " kapı", new Vector2(x, UstH + 22), 22, g.Open ? new Color(1f, 0.55f, 0.45f) : UiTheme.TextDim, 112);
            HudArt.RoundRect(this, new Rect2(x, UstH + 29, 106, 9), new Color(0, 0, 0, 0.6f), 4);
            if (pay > 0) HudArt.RoundRect(this, new Rect2(x, UstH + 29, Mathf.Max(8, 106 * pay), 9), new Color(0.78f, 0.55f, 0.30f), 4);
        }
        var (uyari, renk) = Uyari(d);
        if (uyari != "")
        {
            float uw = UiYazi.Kalin.GetStringSize(uyari, HorizontalAlignment.Left, -1, 23).X + 36;
            HudArt.RoundRect(this, new Rect2(W / 2 - uw / 2, UstH + 45, uw, 31), new Color(0.05f, 0.05f, 0.07f, 0.62f), 14);
            HudArt.Text(this, uyari, new Vector2(W / 2, UstH + 60), 23, renk, 4);
        }
    }

    void NoktaCiz(CastleState d, int i)
    {
        var p = Nokta(d, i);
        float x = NoktaX(i), en = NoktaEn - 12;
        Yazi(i == 0 ? "Taht" : KuleAdi[i - 1], new Vector2(x + 40, UstH + 24), 23, i == 0 ? HudArt.Gold : UiTheme.Text, en - 38);
        var cubuk = new Rect2(x + 40, UstH + 30, en - 44, 7);
        HudArt.RoundRect(this, cubuk, new Color(0, 0, 0, 0.6f), 3);
        if (p.CapBy != 0 && p.CapPct > 0)
            HudArt.RoundRect(this, new Rect2(cubuk.Position, new Vector2(Mathf.Max(7, cubuk.Size.X * p.CapPct / 100f), 7)), Kale.Renk(p.CapBy), 3);
        else if (p.Owner != 0) HudArt.RoundRect(this, cubuk, new Color(Kale.Renk(p.Owner), 0.45f), 3);
        if (p.CapBy == 0 && !p.Contested) return;
        float a = 0.45f + 0.45f * Mathf.Sin(_nabiz * 6f);
        HudArt.RoundRect(this, new Rect2(x + 3, UstH + 3, en - 2, 38), new Color(0, 0, 0, 0), 10, new Color(p.Contested ? new Color(1f, 0.6f, 0.35f) : Kale.Renk(p.CapBy), a), 2);
    }

    static (string, Color) Uyari(CastleState d)
    {
        if (d.Phase == 0) return ("Savaş başlayınca kampın ağzı açılır. Hazırlan!", HudArt.Gold);
        if (d.Throne.Owner == d.MyTeam && !d.HolderPresent) return ("Taht sizin ama dairesinde kimse yok: puan gelmiyor!", new Color(1f, 0.6f, 0.45f));
        if (Nokta(d, 0) is { CapBy: > 0 } t && d.Throne.Owner == d.MyTeam) return ($"{Kale.TakimAdi(t.CapBy)} tahtınızı alıyor!", new Color(1f, 0.6f, 0.45f));
        if (d.RewardSec > 0) return ($"Ödül için {Saat(d.RewardSec)} daha savaş alanında kal", UiTheme.Text);
        return ("", Colors.White);
    }

    void Tac(Vector2 c, float r, Color k)
    {
        DrawColoredPolygon(new[]
        {
            c + new Vector2(-r, r * 0.6f), c + new Vector2(-r * 1.15f, -r * 0.5f), c + new Vector2(-r * 0.5f, 0), c + new Vector2(0, -r * 0.9f),
            c + new Vector2(r * 0.5f, 0), c + new Vector2(r * 1.15f, -r * 0.5f), c + new Vector2(r, r * 0.6f),
        }, k);
    }
}

/// Savaş bitince: kazanan, puan sıralaması, kendi ödülün.
public partial class KaleSonuc : GameWindow
{
    CastleResult _r;

    public KaleSonuc() : base("Kale Savaşı bitti", new Vector2(1000, 0))
    {
        Action<CastleResult> h = Goster;
        Listen(c => c.OnCastleResult += h, c => c.OnCastleResult -= h);
    }

    /// Savaş bitince oyuncu şehre döner: pencere yükleme ekranı kalkınca açılır.
    public async void Goster(CastleResult r)
    {
        _r = r;
        for (int i = 0; i < 6 || (WorldBuilder.YuklemeEkraniAcik && i < 600); i++)
            await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        if (!IsInstanceValid(this)) return;
        Open();
        UiKit.CenterAt(this, 0.5f, 0.52f);
        Ses.Cal(r.Winner != 0 && r.Winner == r.MyTeam ? "seviye" : "gorev");
    }

    public override void Refresh()
    {
        if (!Visible || _r == null) return;
        ClearChildren(Body);
        var r = _r;
        CastleTeam ilk = null;
        foreach (var t in r.Teams) if (t.Id == r.Winner) ilk = t;
        var bas = new VBoxContainer();
        bas.AddThemeConstantOverride("separation", 2);
        Body.AddChild(bas);
        if (ilk != null) bas.AddChild(new KlanArma(new Vector2(124, 144), ilk.Id) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter });
        bool biz = r.Winner != 0 && r.Winner == r.MyTeam;
        UiKit.Label(bas, r.Winner == 0 ? "Kazanan yok" : biz ? "KAZANDINIZ!" : "KAZANAN", 58, biz ? HudArt.Gold : UiTheme.Text, HorizontalAlignment.Center);
        if (ilk != null) UiKit.Label(bas, ilk.Name, UiTheme.FontLarge, Kale.Renk(ilk.Id), HorizontalAlignment.Center);
        for (int i = 0; i < r.Teams.Count; i++)
        {
            var t = r.Teams[i];
            var satir = new PanelContainer();
            var sb = UiTheme.Box(t.Id == r.MyTeam ? new Color(0.20f, 0.17f, 0.08f, 0.95f) : UiTheme.PanelLight, 10);
            if (t.Id == r.MyTeam) { sb.BorderColor = UiTheme.Accent; sb.SetBorderWidthAll(2); }
            satir.AddThemeStyleboxOverride("panel", sb);
            Body.AddChild(satir);
            var h = new HBoxContainer();
            h.AddThemeConstantOverride("separation", 16);
            satir.AddChild(h);
            var sira = UiKit.Label(h, $"{i + 1}.", UiTheme.FontNormal, i == 0 ? HudArt.Gold : UiTheme.TextDim);
            sira.CustomMinimumSize = new Vector2(46, 0);
            h.AddChild(new KlanArma(new Vector2(40, 47), t.Id));
            var ad = UiKit.Label(h, t.Name, UiTheme.FontNormal, UiTheme.Text);
            ad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            foreach (var l in new[] { sira, ad, UiKit.Label(h, $"{t.Points} puan", UiTheme.FontNormal, Kale.Renk(t.Id)) }) l.AutowrapMode = TextServer.AutowrapMode.Off;
        }
        UiKit.Label(Body, $"Sen: {r.Kills} yenme, {r.Deaths} ölüm", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        if (!string.IsNullOrEmpty(r.Reward)) UiKit.Label(Body, "Ödülün: " + r.Reward, UiTheme.FontNormal, new Color(0.62f, 0.9f, 0.55f), HorizontalAlignment.Center).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (!string.IsNullOrEmpty(r.Note)) UiKit.Label(Body, r.Note, UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center).AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }
}
