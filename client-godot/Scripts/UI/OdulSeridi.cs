using System.Collections.Generic;
using Mmo.Net.Proto;
using Godot;

/// Görev ödülleri: her ödül ikonuyla küçük bir kutuda (Gold, XP, eşya). Görevler penceresi ve Kâhya aynısını kullanır.
public static class OdulSeridi
{
    const float Boy = 52;

    public static HFlowContainer Yap(Node parent, long gold, long xp, IEnumerable<(string Id, int Adet)> esyalar = null)
    {
        var s = UiKit.Add(parent, new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        s.AddThemeConstantOverride("h_separation", 10);
        s.AddThemeConstantOverride("v_separation", 8);
        if (gold > 0) Kutu(s, Simge("altin"), UiKit.Sayi(gold), new Color(1f, 0.86f, 0.5f));
        if (xp > 0) Kutu(s, Simge("xp"), UiKit.Sayi(xp) + " XP", new Color(0.72f, 0.88f, 1f));
        if (esyalar != null)
            foreach (var (id, adet) in esyalar)
                Kutu(s, new EsyaResmi { ItemId = id }, GameDB.ItemName(id, 0) + (adet > 1 ? $" x{adet}" : ""), GameDB.NameColor(GameDB.Item(id)));
        return s;
    }

    public static IEnumerable<(string, int)> Esyalar(QuestInfo q)
    {
        foreach (var it in q.RewardItems) yield return (it.ItemId, (int)it.Count);
    }

    static Control Simge(string ad)
    {
        var c = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        c.Draw += () => HudArt.Icon(c, ad, c.Size / 2, c.Size.X * 0.8f, Colors.White);
        return c;
    }

    static void Kutu(Node parent, Control resim, string yazi, Color renk)
    {
        var kutu = UiKit.Add(parent, new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        var sb = new StyleBoxFlat { BgColor = new Color(0.04f, 0.05f, 0.08f, 0.6f), ContentMarginLeft = 6, ContentMarginRight = 16 };
        sb.SetCornerRadiusAll(10);
        kutu.AddThemeStyleboxOverride("panel", sb);
        var h = UiKit.Add(kutu, new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        h.AddThemeConstantOverride("separation", 6);
        resim.CustomMinimumSize = new Vector2(Boy, Boy);
        h.AddChild(resim);
        var l = UiKit.Label(h, yazi, UiTheme.FontSmall, renk);
        l.AutowrapMode = TextServer.AutowrapMode.Off;
        l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    }
}
