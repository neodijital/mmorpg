// Yere atılan alan büyüleri (Meteor, Alev Yağmuru, Buz Kafesi: yetenekler.yaml → alan: yer) için yerdeki işaretler:
//   - Menzil halkası: oyuncunun çevresinde, büyünün en fazla atılabileceği uzaklık (ince beyaz çember).
//   - Hedef dairesi: büyünün düşeceği alan (skill'in yarıçapı kadar). Menzildeyse büyünün renginde, değilse kırmızı.
//   - Atılınca daire kısa bir parlamayla söner.
// Daireler arazinin yüksekliğini izler (tepede, yamaçta da yere yapışık görünür).

using Godot;

public partial class GroundAim : Node3D
{
    public static readonly Color Invalid = new(1f, 0.18f, 0.14f, 0.95f);
    public static readonly Color RangeColor = new(0.9f, 0.95f, 1f, 0.9f);

    GroundDisc _range, _area, _flash;
    double _flashLeft;
    const double FlashTime = 0.7;

    public override void _Ready()
    {
        _range = AddDisc(marker: false, fill: 0.06f, edge: 0.028f);
        _area = AddDisc(marker: true, fill: 0.2f, edge: 0.05f);
        _flash = AddDisc(marker: true, fill: 0.45f, edge: 0.06f);
        HideAim();
        _flash.Visible = false;
    }

    GroundDisc AddDisc(bool marker, float fill, float edge)
    {
        var d = new GroundDisc { Marker = marker, Fill = fill, Edge = edge };
        AddChild(d);
        return d;
    }

    /// Nişan alırken her kare: oyuncunun yeri ve menzili, dairenin merkezi ve yarıçapı, menzilde mi.
    public void ShowAim(Vector3 player, float range, Vector3 point, float radius, Color color, bool valid)
    {
        _range.Visible = _area.Visible = true;
        _range.Set(player, range, RangeColor);
        _area.Set(point, radius, valid ? color : Invalid);
    }

    public void HideAim() => _range.Visible = _area.Visible = false;

    /// Büyü atıldı: daire bir an parlayıp söner.
    public void Flash(Vector3 point, float radius, Color color)
    {
        _flashLeft = FlashTime;
        _flash.Visible = true;
        _flash.Set(point, radius, color);
    }

    public override void _Process(double delta)
    {
        if (_flashLeft <= 0) return;
        _flashLeft -= delta;
        float k = (float)Mathf.Max(_flashLeft / FlashTime, 0);
        _flash.SetAlpha(k);
        _flash.SetScale(1f + 0.15f * (1 - k));
        if (_flashLeft <= 0) _flash.Visible = false;
    }

    /// Büyünün elementine göre daire rengi.
    public static Color ElementColor(string element) => element switch
    {
        "alev" => new Color(1f, 0.55f, 0.15f, 0.95f),
        "buz" => new Color(0.45f, 0.85f, 1f, 0.95f),
        "yildirim" => new Color(0.75f, 0.6f, 1f, 0.95f),
        _ => new Color(1f, 0.85f, 0.35f, 0.95f),
    };
}

/// Araziye yapışık daire: kutupsal ızgara (halkalar × dilimler), her köşe arazi yüksekliğinde.
public partial class GroundDisc : MeshInstance3D
{
    public bool Marker; // hedef dairesi: içe akan halkalar ve ortada nişangâh
    public float Fill = 0.2f, Edge = 0.04f;

    const int Rings = 10, Segments = 72;
    const float Lift = 0.18f;
    static Shader _shader;
    ShaderMaterial _mat;
    ArrayMesh _mesh;
    Vector3 _center = new(float.NaN, 0, 0);
    float _radius, _scale = 1f;
    Color _color;

    const string Code = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;
uniform vec4 col : source_color = vec4(1.0, 0.6, 0.2, 1.0);
uniform float fill = 0.2;
uniform float edge = 0.04;
uniform float marker = 1.0;
uniform float fade = 1.0;
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float rimR = 1.0 - edge;
    float rim = smoothstep(edge, edge * 0.3, abs(r - rimR));
    float halo = smoothstep(edge * 3.5, 0.0, abs(r - rimR)) * 0.3;
    float pulse = 0.8 + 0.2 * sin(TIME * 4.0);
    float inner = fill * pulse * smoothstep(1.0, 0.85, r);
    // içe doğru akan halkalar (düşecek büyü)
    float wave = marker < 0.5 ? 0.0 : smoothstep(0.05, 0.0, abs(r - (1.0 - fract(TIME * 0.9)))) * 0.35;
    // ortada küçük nişangâh
    float cross = marker < 0.5 ? 0.0 : smoothstep(0.08, 0.06, r) * 0.6;
    float alpha = (rim * pulse + halo + inner + wave + cross) * smoothstep(1.02, 0.98, r);
    ALBEDO = mix(col.rgb, vec3(1.0), rim * 0.3);
    ALPHA = clamp(alpha, 0.0, 1.0) * col.a * fade;
}";

    public override void _Ready()
    {
        _shader ??= new Shader { Code = Code };
        _mat = new ShaderMaterial { Shader = _shader, RenderPriority = 2 };
        _mat.SetShaderParameter("fill", Fill);
        _mat.SetShaderParameter("edge", Edge);
        _mat.SetShaderParameter("marker", Marker ? 1f : 0f);
        MaterialOverride = _mat;
        CastShadow = ShadowCastingSetting.Off;
        TopLevel = true;
        _mesh = new ArrayMesh();
        Mesh = _mesh;
    }

    public void Set(Vector3 center, float radius, Color c)
    {
        if (c != _color)
        {
            _color = c;
            _mat?.SetShaderParameter("col", c);
        }
        float r = radius * _scale;
        if (Mathf.Abs(r - _radius) < 0.01f && new Vector2(center.X - _center.X, center.Z - _center.Z).LengthSquared() < 0.0025f) return;
        _center = center;
        _radius = r;
        Rebuild();
    }

    public void SetAlpha(float k) => _mat?.SetShaderParameter("fade", k);

    public void SetScale(float s)
    {
        if (Mathf.IsEqualApprox(s, _scale)) return;
        float baseR = _radius / _scale;
        _scale = s;
        _radius = baseR * s;
        Rebuild();
    }

    void Rebuild()
    {
        if (_mesh == null || float.IsNaN(_center.X) || _radius <= 0) return;
        int n = (Rings + 1) * Segments + 1;
        var verts = new Vector3[n];
        var uvs = new Vector2[n];
        float cy = Mathf.Max(_center.Y - 50f, WorldBuilder.GroundHeight(_center.X, _center.Z));
        verts[0] = new Vector3(_center.X, cy + Lift, _center.Z);
        uvs[0] = new Vector2(0.5f, 0.5f);
        // Halkalar dışa doğru sıklaşsın: kenar çizgisi düzgün dursun.
        for (int ri = 0; ri <= Rings; ri++)
        {
            float f = 1f - (1f - (ri + 1f) / (Rings + 1f)) * (1f - (ri + 1f) / (Rings + 1f));
            if (ri == Rings) f = 1.02f;
            for (int si = 0; si < Segments; si++)
            {
                float a = Mathf.Tau * si / Segments;
                var off = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * f;
                float x = _center.X + off.X * _radius, z = _center.Z + off.Y * _radius;
                int i = 1 + ri * Segments + si;
                verts[i] = new Vector3(x, WorldBuilder.GroundHeight(x, z) + Lift, z);
                uvs[i] = new Vector2(0.5f + off.X * 0.5f, 0.5f + off.Y * 0.5f);
            }
        }
        var idx = new System.Collections.Generic.List<int>(Segments * (Rings * 6 + 3));
        for (int si = 0; si < Segments; si++)
        {
            int s2 = (si + 1) % Segments;
            idx.Add(0); idx.Add(1 + s2); idx.Add(1 + si);
        }
        for (int ri = 0; ri < Rings; ri++)
            for (int si = 0; si < Segments; si++)
            {
                int s2 = (si + 1) % Segments;
                int a = 1 + ri * Segments + si, b = 1 + ri * Segments + s2;
                int c = a + Segments, d = b + Segments;
                idx.Add(a); idx.Add(b); idx.Add(c);
                idx.Add(b); idx.Add(d); idx.Add(c);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
        _mesh.ClearSurfaces();
        _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        GlobalTransform = Transform3D.Identity;
    }
}
