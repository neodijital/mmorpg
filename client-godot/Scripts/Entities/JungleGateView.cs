using Godot;
using Mmo.Net.Proto;

/// Jungle'da aşamalar arasındaki sarmaşık kapısı: koridoru boydan boya kesen kazık çit ve parlayan yeşil sarmaşık
/// perdesi. Aşamanın yaratıkları ölünce sunucu kapıyı kaldırır. Eni (m) EntityInfo.hp'de gelir.
public partial class JungleGateView : Node3D
{
    public const string TypeId = "jungle_kapi";
    public const float Height = 5f;
    float _width = 80f;
    readonly System.Collections.Generic.List<MeshInstance3D> _stakes = new();
    MeshInstance3D _curtain;
    StandardMaterial3D _glow;
    bool _placed;
    double _t;

    public void Setup(int width) => _width = width > 4 ? width : 80f;

    public override void _Ready()
    {
        var wood = Mat.Solid(new Color(0.36f, 0.25f, 0.15f));
        var vine = Mat.Solid(new Color(0.18f, 0.42f, 0.16f));
        _glow = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.35f, 1f, 0.4f, 0.28f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        int n = Mathf.Max(2, (int)(_width / 2.5f));
        for (int i = 0; i <= n; i++)
        {
            float x = -_width / 2 + _width * i / n;
            float h = 4.2f + (i % 3) * 0.5f;
            var st = Mat.Part(this, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.28f, Height = h + 4f, RadialSegments = 6 },
                wood, new Vector3(x, h / 2 - 2f, 0), new Vector3(0, 0, (i % 2 == 0 ? 4 : -4)));
            _stakes.Add(st);
        }
        // Kazıkların arasında iki sıra sarmaşık ve önünde parlayan perde.
        Mat.Part(this, new BoxMesh { Size = new Vector3(_width, 0.25f, 0.25f) }, vine, new Vector3(0, 1.4f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(_width, 0.25f, 0.25f) }, vine, new Vector3(0, 3.0f, 0));
        _curtain = Mat.Part(this, new BoxMesh { Size = new Vector3(_width, 5.5f, 0.1f) }, _glow, new Vector3(0, 1.75f, 0));
    }

    public override void _Process(double delta)
    {
        _t += delta;
        if (_glow != null) _glow.AlbedoColor = new Color(0.35f, 1f, 0.4f, 0.2f + 0.1f * Mathf.Sin((float)_t * 2.5f));
        // Kazıkları arazinin yüksekliğine oturt (koridorun kenarları dağ eteğine çıkar).
        if (!_placed && IsInsideTree() && Terrain.At(GlobalPosition.X, GlobalPosition.Z) is TerrainMap tm && tm.Ready)
        {
            _placed = true;
            float baseY = WorldBuilder.GroundHeight(GlobalPosition.X, GlobalPosition.Z);
            foreach (var st in _stakes)
            {
                var g = st.GlobalPosition;
                float dy = WorldBuilder.GroundHeight(g.X, g.Z) - baseY;
                st.Position += new Vector3(0, dy, 0);
            }
        }
    }
}
