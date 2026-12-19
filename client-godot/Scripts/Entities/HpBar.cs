using Godot;
using Mmo.Net.Proto;

/// Başın üstündeki can çubuğu (her zaman kameraya döner).
public partial class HpBar : Node3D
{
    MeshInstance3D _fill;
    StandardMaterial3D _fillMat;
    const float W = 1.1f, H = 0.11f;

    public override void _Ready()
    {
        Mat.Part(this, new QuadMesh { Size = new Vector2(W + 0.06f, H + 0.06f) }, Mat.Unshaded(new Color(0, 0, 0, 0.75f)), Vector3.Zero);
        _fillMat = Mat.Unshaded(new Color(0.85f, 0.2f, 0.2f));
        _fillMat.RenderPriority = 11;
        _fill = Mat.Part(this, new QuadMesh { Size = new Vector2(W, H) }, _fillMat, Vector3.Zero);
    }

    public void Set(int hp, int max, Color color)
    {
        if (_fill == null) return;
        float f = max > 0 ? Mathf.Clamp((float)hp / max, 0, 1) : 0;
        _fill.Scale = new Vector3(Mathf.Max(f, 0.001f), 1, 1);
        _fillMat.AlbedoColor = color;
    }
}
