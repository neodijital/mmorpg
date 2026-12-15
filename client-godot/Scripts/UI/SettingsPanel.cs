// Ayarlar (Menü → Ayarlar): şimdilik grafik kalitesi. Seçim hemen uygulanır ve cihazda saklanır.

using Godot;

public partial class SettingsPanel : Control
{
    readonly MenuTile[] _tiles = new MenuTile[3];

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var dim = UiKit.Fill(new ColorRect { Color = new Color(0, 0, 0, 0.55f) });
        AddChild(dim);
        dim.GuiInput += e =>
        {
            if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) Close();
        };

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(900, 0) };
        panel.AddThemeStyleboxOverride("panel", HudArt.PanelBox(20, 0.95f));
        AddChild(panel);
        UiKit.CenterAt(panel, 0.5f, 0.5f);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        panel.AddChild(v);

        var head = new HBoxContainer();
        v.AddChild(head);
        var title = UiKit.Label(head, "AYARLAR", UiTheme.FontLarge, HudArt.Gold);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        var close = new IconButton("kapat", "", 86);
        close.Pressed += Close;
        head.AddChild(close);

        UiKit.Label(v, "Grafik kalitesi", UiTheme.FontNormal, UiTheme.Text);
        UiKit.Label(v, "Telefon ısınıyorsa veya pil çabuk bitiyorsa Dengeli ya da Pil Tasarrufu seç.",
            UiTheme.FontSmall, UiTheme.TextDim);

        for (int i = 2; i >= 0; i--)
        {
            int level = i;
            var t = new MenuTile("ayarlar", GraphicsQuality.Names[i], new Vector2(0, 110), true) { Note = GraphicsQuality.Notes[i] };
            t.Pressed += () =>
            {
                GraphicsQuality.Set((GraphicsQuality.Level)level);
                Refresh();
                GameUI.Instance?.Toast($"Grafik: {GraphicsQuality.Names[level]}");
            };
            v.AddChild(t);
            _tiles[i] = t;
        }

        Visible = false;
    }

    void Refresh()
    {
        int cur = (int)GraphicsQuality.Current;
        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i].Highlight = i == cur;
            _tiles[i].QueueRedraw();
        }
    }

    public void Open()
    {
        Refresh();
        Visible = true;
        MoveToFront();
    }

    public void Close() => Visible = false;
}
