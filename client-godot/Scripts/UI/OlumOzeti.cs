// Ölüm ekranında ne olduğu: seni kim yendi, son saniyelerde hangi vuruş ne kadar can götürdü (sunucu: DeathRecap).
// Dirilince silinir; özet gelmezse (eski sunucu, uyuşma dışı ölüm) kutu görünmez.

using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class OlumOzeti : PanelContainer
{
    const int EnCok = 4;
    readonly Label _bas, _alt;
    readonly VBoxContainer _satirlar;
    readonly HBoxContainer _ust;
    Control _resim;

    public OlumOzeti()
    {
        AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0, 0, 0, 0.35f), 16));
        var v = UiKit.Add(this, new VBoxContainer());
        v.AddThemeConstantOverride("separation", 8);
        _ust = UiKit.Add(v, new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        _ust.AddThemeConstantOverride("separation", 20);
        var yazi = UiKit.Add(_ust, new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter });
        _bas = UiKit.Label(yazi, "", UiTheme.FontNormal, new Color(1f, 0.72f, 0.45f), HorizontalAlignment.Center);
        _bas.AutowrapMode = TextServer.AutowrapMode.Off;
        _alt = UiKit.Label(yazi, "", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Center);
        _satirlar = UiKit.Add(v, new VBoxContainer());
        _satirlar.AddThemeConstantOverride("separation", 6);
        Visible = false;
    }

    public void Goster(DeathRecap r)
    {
        foreach (var c in _satirlar.GetChildren()) { _satirlar.RemoveChild(c); c.QueueFree(); }
        Visible = r != null;
        if (r == null) return;
        // Yenen yaratıksa resmi solda.
        _resim?.QueueFree();
        _resim = null;
        foreach (var m in NetworkManager.Instance.Client.Data.Monsters)
            if (m.Name == r.Killer && YuvarlakResim.Gorev(m.Id, 0, 132) is { } y)
            {
                _ust.AddChild(_resim = y);
                _ust.MoveChild(y, 0);
                break;
            }
        _bas.Text = $"Seni yenen: {r.Killer} (Sv {r.KillerLevel})";
        _alt.Text = $"Son {r.Seconds} saniyede {UiKit.Sayi(r.Total)} hasar aldın";
        // Tek kaynak varsa döküm aynı şeyi yeniden söyler; yalnız vuruş adıyla göster.
        for (int i = 0; i < r.Damage.Count && i < EnCok; i++)
        {
            var d = r.Damage[i];
            string vurus = d.Skill == "" ? "Normal vuruş" : GameDB.Skill(d.Skill)?.Name ?? "Özel vuruş";
            var h = UiKit.Add(_satirlar, new HBoxContainer());
            h.AddThemeConstantOverride("separation", 14);
            var ad = UiKit.Label(h, $"{d.Source}: {vurus}" + (d.Hits > 1 ? $" ({d.Hits} kez)" : ""), UiTheme.FontSmall - 4, UiTheme.Text);
            ad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            ad.AutowrapMode = TextServer.AutowrapMode.Off;
            ad.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            var bar = QuestLogWindow.Bar(r.Total > 0 ? (float)d.Amount / r.Total : 0f, new Color(0.85f, 0.32f, 0.26f));
            bar.CustomMinimumSize = new Vector2(190, 16);
            bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            h.AddChild(bar);
            var n = UiKit.Label(h, UiKit.Sayi(d.Amount), UiTheme.FontSmall - 4, UiTheme.Text, HorizontalAlignment.Right);
            n.AutowrapMode = TextServer.AutowrapMode.Off;
            n.CustomMinimumSize = new Vector2(90, 0);
        }
    }
}
