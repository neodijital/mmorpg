// Karakterin başının üstündeki isim etiketi ve konuşma balonu (her zaman kameraya döner).

using Godot;

public partial class NameTag : Node3D
{
    Label3D _name;
    Label3D _bubble;
    Label3D _title;
    Label3D _fx;
    double _bubbleUntil;

    public override void _Ready()
    {
        _name = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 48,
            OutlineSize = 14,
            FixedSize = true,      // uzaklıktan bağımsız, ekranda hep aynı boyda
            PixelSize = 0.0007f,
            OutlineModulate = new Color(0, 0, 0, 0.85f),
            NoDepthTest = false,
            VisibilityRangeEnd = 45f,
        };
        AddChild(_name);

        // NPC unvanı ("‹Dükkân›"): adın hemen altında, küçük ve soluk.
        _title = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 34,
            OutlineSize = 10,
            FixedSize = true,
            PixelSize = 0.0007f,
            Modulate = new Color(0.95f, 0.9f, 0.75f, 0.9f),
            OutlineModulate = new Color(0, 0, 0, 0.85f),
            VerticalAlignment = VerticalAlignment.Top,
            VisibilityRangeEnd = 45f,
            Visible = false,
        };
        AddChild(_title);

        // Süreli etkiler ("Sersem · Yavaş"): adın üstünde, küçük ve sarımsı (kurgu 4.1).
        _fx = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 32,
            OutlineSize = 10,
            FixedSize = true,
            PixelSize = 0.0007f,
            Modulate = new Color(1f, 0.85f, 0.45f),
            OutlineModulate = new Color(0, 0, 0, 0.85f),
            VerticalAlignment = VerticalAlignment.Bottom,
            Position = new Vector3(0, 0.22f, 0),
            VisibilityRangeEnd = 45f,
            Visible = false,
        };
        AddChild(_fx);

        _bubble = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 40,
            OutlineSize = 12,
            FixedSize = true,
            PixelSize = 0.0007f,
            Modulate = new Color(1f, 1f, 0.85f),
            OutlineModulate = new Color(0, 0, 0, 0.9f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Width = 420,
            VerticalAlignment = VerticalAlignment.Bottom,
            Position = new Vector3(0, 0.6f, 0),
            VisibilityRangeEnd = 30f,
            Visible = false,
        };
        AddChild(_bubble);
    }

    public void Set(string displayName, Color color)
    {
        _name.Text = displayName ?? "";
        _name.Modulate = color;
    }

    /// Adın altındaki küçük unvan (NPC'ler için). Boşsa gizlenir; ad o zaman biraz yukarı kalkar.
    public void SetTitle(string title)
    {
        bool on = !string.IsNullOrEmpty(title);
        _title.Text = on ? "‹" + title + "›" : "";
        _title.Visible = on;
        // Ad satırı bağlantı noktasının üstünde, unvan altında durur.
        _name.VerticalAlignment = on ? VerticalAlignment.Bottom : VerticalAlignment.Center;
    }

    /// Üstündeki etkiler (sunucudaki kodlar: sersem, yavas...). Boşsa gizlenir.
    public void SetEffects(System.Collections.Generic.IEnumerable<string> codes)
    {
        if (_fx == null) return;
        var names = new System.Collections.Generic.List<string>();
        if (codes != null) foreach (var c in codes) names.Add(GameTexts.EffectName(c));
        _fx.Text = string.Join(" · ", names);
        _fx.Visible = names.Count > 0;
    }

    public void SetHeight(float h) => Position = new Vector3(0, h, 0);

    /// Konuşma balonu birkaç saniye görünür.
    public void ShowChat(string text, double seconds = 6)
    {
        _bubble.Text = text;
        _bubble.Visible = true;
        _bubbleUntil = Time.GetTicksMsec() / 1000.0 + seconds;
    }

    public override void _Process(double delta)
    {
        if (_bubble.Visible && Time.GetTicksMsec() / 1000.0 > _bubbleUntil) _bubble.Visible = false;
    }
}
