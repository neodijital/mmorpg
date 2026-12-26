// Nöbet Kulesi: kat temizlenince çıkan üç lütuf kartı (sunucu: internal/game/lutuf.go, server/data/kule.yaml).
// Kartın kenarı nadirliği, üstündeki ad lütfu verenin adını söyler. Süre dolunca sunucu kendisi seçer.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Lütufların görünüşü: simge, renk ve değeri yazılmış açıklama.
public static class Lutuf
{
    public static TowerBoon Tanim(string id)
    {
        if (KuleSahnesi.Tarif is { } d)
            foreach (var b in d.Boons) if (b.Id == id) return b;
        return null;
    }

    static readonly Dictionary<string, string> Simgeler = new()
    {
        ["keskin"] = "lorc_broadsword", ["kritik"] = "lorc_crosshair-arrow", ["avci"] = "lorc_battle-axe", ["infaz"] = "lorc_backstab",
        ["ofke"] = "lorc_bleeding-wound", ["cam"] = "lorc_shatter", ["govde"] = "lorc_heart-organ", ["kabuk"] = "lorc_checked-shield",
        ["ozsu"] = "lorc_dripping-knife", ["pinar"] = "delapouite_healing", ["isik"] = "lorc_magic-shield", ["diken"] = "lorc_spiked-mace",
        ["son_nefes"] = "lorc_ankh", ["carklar"] = "lorc_return-arrow", ["ruzgar"] = "felbrigg_dodge", ["dans"] = "lorc_fire-zone",
        ["patlama"] = "lorc_meteor-impact", ["zincir"] = "lorc_focused-lightning", ["gunes"] = "lorc_sunbeams",
    };

    public static Texture2D Simgesi(string id) => Simgeler.TryGetValue(id, out var s) ? Simge.Al("skill/" + s) : null;

    public static Color Renk(TowerBoon b) => b?.Family switch
    {
        "aurelian" => new Color(0.95f, 0.42f, 0.24f),
        "sylvara" => new Color(0.36f, 0.82f, 0.42f),
        "daidalos" => new Color(0.36f, 0.66f, 1f),
        _ => HudArt.Gold,
    };

    public static string Aile(TowerBoon b) => b?.Family switch
    {
        "aurelian" => "Aurelian'ın lütfu", "sylvara" => "Sylvara'nın lütfu", "daidalos" => "Daidalos'un lütfu", _ => "",
    };

    public static Color NadirRengi(int n) => n switch { 2 => new Color(1f, 0.62f, 0.16f), 1 => new Color(0.42f, 0.62f, 1f), _ => new Color(0.62f, 0.64f, 0.70f) };
    public static string NadirAdi(int n) => n switch { 2 => "EFSANE", 1 => "NADİR", _ => "SIRADAN" };

    /// adet kez alınmış hâlinin açıklaması.
    public static string Yazi(TowerBoon b, int adet) => b == null ? "" : b.Description.Replace("{d}", (b.Value * Mathf.Max(1, adet)).ToString("0.#", UiKit.Tr));
}

public partial class LutufKarti : Button
{
    public const float W = 392, H = 520;
    readonly TowerBoon _b;
    readonly int _var;     // elde kaç tane
    float _t;
    readonly float _bekle;

    public LutufKarti(TowerBoon b, int var, int sira, Action sec)
    {
        (_b, _var, _bekle) = (b, var, sira * 0.07f);
        CustomMinimumSize = new Vector2(W, H);
        FocusMode = FocusModeEnum.None;
        PivotOffset = new Vector2(W / 2, H / 2);
        var kenar = Lutuf.NadirRengi(b.Rarity);
        foreach (var (ad, ek) in new[] { ("normal", 0f), ("hover", 0.04f), ("pressed", 0.10f), ("focus", 0f) })
        {
            var sb = UiTheme.Box(new Color(0.075f + ek, 0.085f + ek, 0.125f + ek, 0.97f), 20);
            sb.SetCornerRadiusAll(20);
            sb.SetBorderWidthAll(b.Rarity > 0 ? 5 : 3);
            sb.BorderColor = kenar;
            sb.ShadowColor = new Color(b.Rarity == 2 ? kenar : Colors.Black, b.Rarity == 2 ? 0.45f : 0.5f);
            sb.ShadowSize = b.Rarity == 2 ? 26 : 12;
            AddThemeStyleboxOverride(ad, sb);
        }
        var v = UiKit.Fill(new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(v);
        (v.OffsetLeft, v.OffsetRight, v.OffsetTop, v.OffsetBottom) = (22, -22, 20, -20);
        v.AddThemeConstantOverride("separation", 6);
        UiKit.Label(v, Lutuf.Aile(b), UiTheme.FontSmall - 4, Lutuf.Renk(b).Lightened(0.25f), HorizontalAlignment.Center);
        v.AddChild(new Control { CustomMinimumSize = new Vector2(0, 176), MouseFilter = MouseFilterEnum.Ignore });   // simgenin yeri (_Draw)
        UiKit.Baslik(UiKit.Label(v, b.Name, UiTheme.FontNormal + 6, Colors.White, HorizontalAlignment.Center));
        var a = UiKit.Label(v, Lutuf.Yazi(b, var + 1), UiTheme.FontSmall, UiTheme.Text, HorizontalAlignment.Center);
        a.SizeFlagsVertical = SizeFlags.ExpandFill;
        a.VerticalAlignment = VerticalAlignment.Center;
        string alt = Lutuf.NadirAdi(b.Rarity) + (b.Max > 1 ? $"  ·  {var + 1}/{b.Max}" : "");
        UiKit.Label(v, alt, UiTheme.FontSmall - 4, kenar.Lightened(0.15f), HorizontalAlignment.Center);
        Pressed += () => { Ses.Cal("guclen", -2); sec(); };
        Modulate = new Color(1, 1, 1, 0);
    }

    public LutufKarti() : this(new TowerBoon(), 0, 0, () => { }) { }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        float k = Mathf.Clamp((_t - _bekle) / 0.22f, 0, 1);
        k = 1 - (1 - k) * (1 - k);
        Modulate = new Color(1, 1, 1, k);
        float s = 0.86f + 0.14f * k;
        Scale = new Vector2(s, s);
        if (_b.Rarity > 0) QueueRedraw();
        else if (k >= 1) SetProcess(false);
    }

    public override void _Draw()
    {
        var c = new Vector2(W / 2, 148);
        var renk = Lutuf.Renk(_b);
        if (_b.Rarity > 0)
        {
            var hale = Lutuf.NadirRengi(_b.Rarity);
            float n = 0.16f + 0.06f * Mathf.Sin(_t * 3f);
            for (int i = 0; i < 12; i++)
            {
                float a = Mathf.Tau * i / 12 + _t * 0.25f;
                var r = new Color(hale, n);
                DrawPolygon(new[] { c, c + Vector2.FromAngle(a - 0.10f) * 142, c + Vector2.FromAngle(a + 0.10f) * 142 }, new[] { r, new Color(hale, 0), new Color(hale, 0) });
            }
        }
        DrawCircle(c + new Vector2(0, 4), 80, new Color(0, 0, 0, 0.45f));
        HudArt.Orb(this, c, 78, renk.Darkened(0.72f), renk.Darkened(0.28f));
        HudArt.GoldRing(this, c, 81);
        if (Lutuf.Simgesi(_b.Id) is { } t)
        {
            DrawTextureRect(t, new Rect2(c - new Vector2(49, 47), new Vector2(102, 102)), false, new Color(0, 0, 0, 0.5f));
            DrawTextureRect(t, new Rect2(c - new Vector2(51, 51), new Vector2(102, 102)), false, new Color(1, 0.98f, 0.92f));
        }
    }
}

public partial class LutufSecimi : Control
{
    readonly Label _baslik, _sure;
    readonly HBoxContainer _kartlar;
    readonly Button _yenile;
    readonly VBoxContainer _govde;
    ulong _bitis;
    TowerChoice _c;

    static GameClient Client => NetworkManager.Instance.Client;
    public TowerChoice Secim => Visible ? _c : null;

    public LutufSecimi()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        AddChild(UiKit.Fill(new Perde { Color = new Color(0.01f, 0.012f, 0.03f, 0.62f), MouseFilter = MouseFilterEnum.Ignore }));
        _govde = new VBoxContainer { CustomMinimumSize = new Vector2(1300, 0), MouseFilter = MouseFilterEnum.Ignore };
        _govde.AddThemeConstantOverride("separation", 14);
        AddChild(_govde);
        UiKit.CenterAt(_govde, 0.5f, 0.5f);
        _baslik = UiKit.Baslik(UiKit.Label(_govde, "", 62, HudArt.Gold, HorizontalAlignment.Center));
        UiKit.Disli(UiKit.Label(_govde, "Bir lütuf seç. Çıkış bitene kadar seninle kalır.", UiTheme.FontSmall, UiTheme.Text, HorizontalAlignment.Center));
        _kartlar = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, LutufKarti.H + 24) };
        _kartlar.AddThemeConstantOverride("separation", 34);
        _govde.AddChild(_kartlar);
        var alt = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        alt.AddThemeConstantOverride("separation", 30);
        _govde.AddChild(alt);
        _yenile = UiKit.Button(alt, "", () => { _yenile.Disabled = true; Client.TowerReroll(); }, UiTheme.Button, UiTheme.FontSmall, 72);
        _yenile.CustomMinimumSize = new Vector2(330, 72);
        _sure = UiKit.Disli(UiKit.Label(alt, "", UiTheme.FontNormal, UiTheme.Text));
        _sure.CustomMinimumSize = new Vector2(120, 0);
    }

    public void Goster(TowerChoice c, TowerState st)
    {
        _c = c;
        _bitis = Time.GetTicksMsec() + (ulong)Mathf.Max(0, c.LeftMs);
        _baslik.Text = $"{c.Floor}. KAT TEMİZ";
        _yenile.Text = c.Rerolls > 0 ? $"Yeniden dağıt ({c.Rerolls})" : "Yeniden dağıtma hakkın bitti";
        _yenile.Disabled = c.Rerolls <= 0;
        foreach (var k in _kartlar.GetChildren()) { _kartlar.RemoveChild(k); k.QueueFree(); }
        int i = 0;
        foreach (var id in c.Options)
        {
            if (Lutuf.Tanim(id) is not { } b) continue;
            int var = 0;
            if (st != null) foreach (var y in st.Boons) if (y.Id == id) var = y.Count;
            string kod = id;
            _kartlar.AddChild(new LutufKarti(b, var, i++, () => Sec(kod)));
        }
        if (!Visible) Ses.Cal("basari", -4);
        Visible = true;
        MoveToFront();
    }

    public void Sec(string id)
    {
        if (!Visible) return;
        Client.TowerChoose(id);
        Kapat();
    }

    public void Kapat() => Visible = false;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        long k = (long)_bitis - (long)Time.GetTicksMsec();
        _sure.Text = Mathf.Max(0, Mathf.CeilToInt(k / 1000f)) + " sn";
        _sure.AddThemeColorOverride("font_color", k < 6000 ? new Color(1f, 0.5f, 0.4f) : UiTheme.Text);
    }
}
