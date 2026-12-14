// Karakterin başının üstündeki isim etiketi ve konuşma balonu (her zaman kameraya döner).

using Godot;

public partial class NameTag : Node3D
{
    Label3D _name;
    Label3D _bubble;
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
