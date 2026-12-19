using Godot;
using Mmo.Net.Proto;

/// Seçilen hedefin ayağının altındaki halka: yere yatık, yumuşak parlayan bir çember, dışında yavaşça dönen
/// üç yay ve hafif bir nabız. Renk hedefin türünü söyler (RingColors). Arazi eğimine göre yatar, seçilince
/// küçük bir "oturma" hareketiyle belirir. Compatibility çiziciyi kullandığımız için decal değil, düz bir düzlem + shader.
public partial class SelectionRing : MeshInstance3D
{
    static Shader _shader;
    ShaderMaterial _mat;
    float _radius = 0.8f;
    double _pop;
    bool _far;

    /// Renkler: düşman oyuncu kırmızı, kendi ırkından oyuncu (ve parti arkadaşı) mavi, canavar sarı (boss turuncu),
    /// NPC/tezgâh/sandık açık krem. Hedef 14 m'den uzaksa halka sönük (Far).
    public static readonly Color Enemy = new(1f, 0.2f, 0.15f);
    public static readonly Color Monster = new(1f, 0.85f, 0.2f);
    public static readonly Color Boss = new(1f, 0.5f, 0.1f);
    // Kendi ırkından oyuncu (parti dahil) mavi, öbür ırk kırmızı (Yavuz 17.12.2026). NPC mavisiyle karışmasın: NPC açık krem.
    public static readonly Color Party = new(0.3f, 0.6f, 1f);
    public static readonly Color Friend = new(0.3f, 0.6f, 1f);
    public static readonly Color Npc = new(0.95f, 0.92f, 0.8f);
    /// Bu uzaklıktan (m) ötedeki hedefin halkası sönük çizilir (menzil dışı olduğu ilk bakışta anlaşılsın).
    public const float FarDistance = 14f;

    const string Code = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;
uniform vec4 col : source_color = vec4(1.0, 0.25, 0.2, 1.0);
uniform float glow = 1.3;
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float a = atan(p.y, p.x) / 6.2831853 + 0.5;
    float pulse = 0.85 + 0.15 * sin(TIME * 4.0);
    // ana çember
    float core = smoothstep(0.09, 0.0, abs(r - 0.70));
    float halo = smoothstep(0.30, 0.0, abs(r - 0.70)) * 0.45;
    // içte çok hafif dolgu
    float fill = smoothstep(0.70, 0.30, r) * 0.10;
    // dışta dönen üç yay, uçları yumuşak
    float seg = fract(a * 3.0 + TIME * 0.12);
    float arcMask = smoothstep(0.0, 0.06, seg) * smoothstep(0.62, 0.56, seg);
    float arc = smoothstep(0.035, 0.0, abs(r - 0.88)) * arcMask;
    float alpha = (core * pulse + halo * pulse + fill + arc * 0.9) * glow;
    alpha *= smoothstep(1.0, 0.95, r);
    // Toon sahnesinin sıcak ışığında ve sisinde de doygun kalsın: çekirdek beyaza az kaçar.
    vec3 c = mix(col.rgb, vec3(1.0), core * 0.15);
    ALBEDO = c;
    ALPHA = clamp(alpha, 0.0, 1.0) * col.a;
}";

    public override void _Ready()
    {
        _shader ??= new Shader { Code = Code };
        _mat = new ShaderMaterial { Shader = _shader, RenderPriority = 1 };
        Mesh = new PlaneMesh { Size = new Vector2(2, 2) };
        MaterialOverride = _mat;
        CastShadow = ShadowCastingSetting.Off;
        TopLevel = true; // eğimi ve dönüşü kendimiz veriyoruz; karakterin bakış yönüyle dönmesin
        SetColor(Enemy);
    }

    /// radius: çemberin yarıçapı (m). Düzlem bundan biraz büyük (dış yaylar ve parıltı için).
    public void Setup(float radius, Color c)
    {
        _radius = radius;
        SetColor(c);
    }

    public void SetColor(Color c) => _mat?.SetShaderParameter("col", c);

    /// Halkayı sönük/parlak çizer (oyunda uzaklığa göre kendisi ayarlar; vitrin için).
    public void SetDim(bool dim) { _far = dim; _mat?.SetShaderParameter("glow", dim ? 0.4f : 1.3f); }

    /// Seçilince kısa bir büyükten küçülme hareketi.
    public void Pop() => _pop = 0.18;

    public override void _Process(double delta)
    {
        if (!Visible || GetParent() is not Node3D owner) return;
        var o = owner.GlobalPosition;
        // Arazi eğimi: dört noktadan yüzey normali.
        const float d = 0.6f;
        float hx1 = WorldBuilder.GroundHeight(o.X + d, o.Z), hx0 = WorldBuilder.GroundHeight(o.X - d, o.Z);
        float hz1 = WorldBuilder.GroundHeight(o.X, o.Z + d), hz0 = WorldBuilder.GroundHeight(o.X, o.Z - d);
        var n = new Vector3(hx0 - hx1, 2 * d, hz0 - hz1).Normalized();
        if (n.Y < 0.6f) n = Vector3.Up; // çok dik yerde (sur kenarı vb.) yatırma
        var x = Vector3.Forward.Cross(n).Normalized();
        var z = x.Cross(n).Normalized();

        float k = 1f;
        if (_pop > 0)
        {
            _pop -= delta;
            k = 1f + 0.35f * (float)Mathf.Max(_pop / 0.18, 0);
        }
        float s = _radius / 0.70f * k; // shader'da çember UV yarıçapı 0.70
        // Uzaktaki hedef: halka sönük (yarı saydam, nabızsız gibi).
        if (LocalPlayer.Instance is { } me && me != owner)
        {
            bool far = me.GlobalPosition.DistanceTo(o) > FarDistance;
            if (far != _far) { _far = far; _mat?.SetShaderParameter("glow", far ? 0.4f : 1.3f); }
        }
        float y = Mathf.Max(o.Y, WorldBuilder.GroundHeight(o.X, o.Z)) + 0.06f;
        GlobalTransform = new Transform3D(new Basis(x * s, n * s, z * s), new Vector3(o.X, y, o.Z));
    }
}
