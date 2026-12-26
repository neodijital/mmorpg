// Ölüm ekranında ne olduğu: seni kim yendi, son saniyelerde hangi vuruş ne kadar can götürdü (sunucu: DeathRecap).
// Dirilince silinir; özet gelmezse (eski sunucu, uyuşma dışı ölüm) kutu görünmez.

using Godot;
using Mmo.Net.Proto;

public partial class OlumOzeti : PanelContainer
{
    const int EnCok = 4;
    readonly Label _bas, _alt;
    readonly VBoxContainer _satirlar;

    public OlumOzeti()
    {
        AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0, 0, 0, 0.35f), 16));
        var v = UiKit.Add(this, new VBoxContainer());
        v.AddThemeConstantOverride("separation", 8);
        _bas = UiKit.Label(v, "", UiTheme.FontNormal, new Color(1f, 0.72f, 0.45f), HorizontalAlignment.Center);
        _alt = UiKit.Label(v, "", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Center);
        _satirlar = UiKit.Add(v, new VBoxContainer());
        _satirlar.AddThemeConstantOverride("separation", 6);
        Visible = false;
    }

    public void Goster(DeathRecap r)
    {
        foreach (var c in _satirlar.GetChildren()) { _satirlar.RemoveChild(c); c.QueueFree(); }
        Visible = r != null;
        if (r == null) return;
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
