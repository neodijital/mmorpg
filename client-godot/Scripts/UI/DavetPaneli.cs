// Gelen davet kutusu: parti, klan, takas ve arkadaşlık isteği aynı kutudan türer. Üstte türün ikonu ve adı, ortada kimin
// ne istediği, altında kalan süreyi gösteren çubuk ve Reddet / Kabul Et. Süre dolunca kendiliğinden kapanır.

using Godot;
using Mmo.Net;

public abstract partial class DavetPaneli : PanelContainer
{
    readonly Label _text;
    readonly Control _sure, _simge;
    readonly Color _renk;
    long _bitis, _toplam;   // sunucu saati (ms)

    protected DavetPaneli(string ikon, string baslik, Color renk, string not)
    {
        _renk = renk;
        AddThemeStyleboxOverride("panel", UiDoku.Pencere(30));
        var v = UiKit.Add(this, new VBoxContainer { CustomMinimumSize = new Vector2(800, 0) });
        v.AddThemeConstantOverride("separation", 14);
        var ust = UiKit.Add(v, new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        ust.AddThemeConstantOverride("separation", 16);
        var res = _simge = UiKit.Add(ust, new Control { CustomMinimumSize = new Vector2(60, 60), MouseFilter = MouseFilterEnum.Ignore });
        res.Draw += () => HudArt.Icon(res, ikon, res.Size / 2, 56, renk, shadow: true, mono: true);
        var b = UiKit.Baslik(UiKit.Label(ust, baslik, UiTheme.FontLarge, renk));
        b.AutowrapMode = TextServer.AutowrapMode.Off;
        _text = UiKit.Label(v, "", UiTheme.FontNormal, UiTheme.Text, HorizontalAlignment.Center);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (not != "")
            UiKit.Label(v, not, UiTheme.FontSmall - 2, UiTheme.TextDim, HorizontalAlignment.Center).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _sure = UiKit.Add(v, new Control { CustomMinimumSize = new Vector2(0, 30), MouseFilter = MouseFilterEnum.Ignore });
        _sure.Draw += SureCiz;
        var h = UiKit.Add(v, new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        h.AddThemeConstantOverride("separation", 30);
        UiKit.Button(h, "Reddet", () => Reply(false), UiTheme.Button, UiTheme.FontNormal, 96).CustomMinimumSize = new Vector2(280, 96);
        UiKit.Button(h, "Kabul Et", () => Reply(true), new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 96).CustomMinimumSize = new Vector2(340, 96);
        Visible = false;
    }

    /// Cevabı sunucuya yollar.
    protected abstract void Cevapla(bool kabul);

    /// Türün simgesi yerine başka bir resim (klanın arması).
    protected void Simgesi(Control c)
    {
        if (c.GetParent() != null) return;
        _simge.Visible = false;
        _simge.GetParent().AddChild(c);
        _simge.GetParent().MoveChild(c, 0);
    }

    protected void Goster(string yazi, long bitisMs)
    {
        _text.Text = yazi;
        _bitis = bitisMs;
        _toplam = System.Math.Max(1, bitisMs - SunucuSaati.SimdiMs);
        Visible = true;
        MoveToFront();
        _sure.QueueRedraw();
    }

    public void Reply(bool accept)
    {
        if (_bitis == 0) return;
        _bitis = 0;
        Visible = false;
        Cevapla(accept);
    }

    void SureCiz()
    {
        long kalan = System.Math.Max(0, _bitis - SunucuSaati.SimdiMs);
        const float yazi = 90;
        var r = new Rect2(0, _sure.Size.Y / 2 - 5, _sure.Size.X - yazi, 10);
        HudArt.RoundRect(_sure, r, new Color(1, 1, 1, 0.1f), 5);
        float w = r.Size.X * Mathf.Clamp((float)kalan / _toplam, 0, 1);
        if (w > 10) HudArt.RoundRect(_sure, new Rect2(r.Position, new Vector2(w, 10)), kalan < 10000 ? UiTheme.Error : _renk, 5);
        HudArt.Text(_sure, $"{(kalan + 999) / 1000} sn", new Vector2(_sure.Size.X - yazi / 2 + 8, _sure.Size.Y / 2), 26, UiTheme.Text, 0);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (_bitis <= SunucuSaati.SimdiMs)
        {
            _bitis = 0;
            Visible = false;
            return;
        }
        _sure.QueueRedraw();
    }
}
