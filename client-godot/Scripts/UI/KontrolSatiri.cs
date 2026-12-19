using System;
using Godot;
using Mmo.Net.Proto;

/// Kontrol etkileri satırı (sersem, don, kafes, kör, susturma, yavaş): simge ve altında kalan süre.
/// HUD'da iki tane: kendi karakterinin (ekranın ortasında, karakterin altında) ve hedefin (hedef çerçevesinde).
public partial class KontrolSatiri : HBoxContainer
{
    readonly int _size;
    readonly System.Collections.Generic.List<(string code, Label time)> _items = new();
    EtkiSureleri _sure;
    string _key = "";
    double _tick;

    public KontrolSatiri(int size = 52)
    {
        _size = size;
        MouseFilter = MouseFilterEnum.Ignore;
        Alignment = AlignmentMode.Center;
        AddThemeConstantOverride("separation", 8);
    }

    public KontrolSatiri() : this(52) { }

    /// codes: üstündeki bütün etkiler (yalnız kontrol etkileri gösterilir). Aynı liste gelirse yeniden kurulmaz.
    public void Set(System.Collections.Generic.IEnumerable<string> codes, EtkiSureleri sure)
    {
        _sure = sure;
        var cc = new System.Collections.Generic.List<string>();
        if (codes != null) foreach (var c in codes) if (Simge.KontrolMu(c) && Simge.Kontrol(c) != null) cc.Add(c);
        cc.Sort((a, b) => Array.IndexOf(Simge.Kontroller, a).CompareTo(Array.IndexOf(Simge.Kontroller, b)));
        string key = string.Join(",", cc);
        Visible = cc.Count > 0;
        if (key == _key) return;
        _key = key;
        foreach (var ch in GetChildren()) ch.QueueFree();
        _items.Clear();
        foreach (var c in cc)
        {
            var box = new Control { CustomMinimumSize = new Vector2(_size, _size + 22), MouseFilter = MouseFilterEnum.Ignore };
            var back = new Panel { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(_size, _size) };
            var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.6f), BorderColor = Simge.KontrolRengi(c) };
            sb.SetBorderWidthAll(2);
            sb.SetCornerRadiusAll(_size / 4);
            back.AddThemeStyleboxOverride("panel", sb);
            box.AddChild(back);
            var icon = new TextureRect
            {
                Texture = Simge.Kontrol(c), Modulate = Simge.KontrolRengi(c), MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2(5, 5), Size = new Vector2(_size - 10, _size - 10),
            };
            box.AddChild(icon);
            var time = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore,
                Position = new Vector2(-6, _size - 4), Size = new Vector2(_size + 12, 26),
            };
            time.AddThemeFontSizeOverride("font_size", 20);
            time.AddThemeConstantOverride("outline_size", 5);
            time.AddThemeColorOverride("font_outline_color", Colors.Black);
            box.AddChild(time);
            AddChild(box);
            _items.Add((c, time));
        }
        _tick = 0;
    }

    public override void _Process(double delta)
    {
        if (!Visible || (_tick -= delta) > 0) return;
        _tick = 0.1;
        foreach (var (code, time) in _items) time.Text = EtkiSureleri.Yazi(_sure?.Kalan(code) ?? -1);
    }
}
