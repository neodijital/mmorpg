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
    public static Color ElementColor(string element) => Element.Parse(element) switch
    {
        Elem.Yok => new Color(1f, 0.85f, 0.35f, 0.95f),
        var e => Element.Renk(e) with { A = 0.95f },   // ortak element renkleri (Element.cs)
    };
}

/// Araziye yapışık daire: kutupsal ızgara (halkalar × dilimler), her köşe arazi yüksekliğinde.
public partial class GroundDisc : MeshInstance3D
{
    public bool Marker; // hedef dairesi: içe akan halkalar ve ortada nişangâh
    public float Fill = 0.2f, Edge = 0.04f;
    public int Tur;     // 0 düz halka, 1 yanan yer (köz, is), 2 kırağı, 3 yarılan yer, 4 kutsal mühür, 5 lanet mührü (büyünün bıraktığı iz; nişan daireleri hep 0)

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
uniform int tur = 0;
varying vec3 yer;
float karma(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float gur(vec2 p) {
    vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(karma(i), karma(i + vec2(1.0, 0.0)), f.x), mix(karma(i + vec2(0.0, 1.0)), karma(i + vec2(1.0)), f.x), f.y);
}
void vertex() { yer = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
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
    if (tur > 0) {
        // Kenarı düzensiz leke: büyünün yerde bıraktığı iz. Alanın sınırı okunur kalır.
        float n = gur(yer.xz * 1.6) * 0.6 + gur(yer.xz * 4.3) * 0.4;
        float ince = gur(yer.xz * 9.0) * 0.6 + gur(yer.xz * 21.0) * 0.4;
        float leke = smoothstep(1.0, 0.72, r + (n - 0.5) * 0.3);
        float kenar = smoothstep(0.16, 0.0, abs(r - 0.9 + (n - 0.5) * 0.16)) * smoothstep(0.2, 0.6, ince);
        if (tur == 3) {
            // Yarılan yer: gürültüyle kırılan ışınsal çatlaklar, aralarında kısa bağlantılar; dışa doğru incelir.
            float aci = atan(p.y, p.x) / 6.2832;
            float kir = (gur(vec2(r * 5.0, aci * 6.0 + 9.0)) - 0.5) * 0.055 + (gur(vec2(r * 17.0, 3.0)) - 0.5) * 0.02;
            float d1 = abs(fract((aci + kir) * 9.0) - 0.5) / 9.0 * 6.2832 * r;
            float isin = smoothstep(0.022 * (1.1 - r), 0.004, d1) * smoothstep(0.98, 0.6, r + (n - 0.5) * 0.5) * smoothstep(0.9, 0.72, r);
            float bag = smoothstep(0.035, 0.0, abs(n - 0.5)) * smoothstep(0.55, 0.15, r);
            ALBEDO = vec3(0.07, 0.05, 0.035);
            ALPHA = clamp(max(isin, bag * 0.8) * 0.9 + leke * smoothstep(0.8, 0.0, r) * 0.25, 0.0, 0.92) * fade;
        } else if (tur >= 4) {
            // Dönen mühür: çift halka, çentikler ve ortada yıldız (4: sekiz kollu, 5: beş kollu ve ters döner).
            float kol = tur == 4 ? 8.0 : 5.0;
            float don = TIME * (tur == 4 ? 0.35 : -0.6);
            float aci = atan(p.y, p.x) + don;
            float halkalar = smoothstep(0.034, 0.01, abs(r - 0.955)) + smoothstep(0.022, 0.007, abs(r - 0.84)) * 0.85
                + smoothstep(0.02, 0.006, abs(r - 0.46)) * 0.8;
            float centik = smoothstep(0.25, 0.12, abs(fract(aci / 6.2832 * kol * 4.0) - 0.5)) * step(0.865, r) * step(r, 0.935) * 0.7;
            // Yıldız: kolların arasındaki açıya katlanan doğru.
            float dilim = 6.2832 / kol;
            float ka = abs(mod(aci, dilim) - dilim * 0.5);
            float yildiz = smoothstep(0.03, 0.009, abs(r * cos(ka - dilim * 0.5) * 1.0 - (tur == 4 ? 0.62 : 0.4) + ka * 0.32));
            yildiz *= step(r, 0.84) * step(0.3, r) * 0.75;
            float ic = 0.1 + smoothstep(0.3, 0.0, abs(r - 0.9)) * 0.24;
            float desen = clamp(halkalar + centik + yildiz, 0.0, 1.0);
            float nab = 0.85 + 0.15 * sin(TIME * 5.0 - r * 6.0);
            ALBEDO = mix(col.rgb, col.rgb * 0.5 + vec3(0.75), desen * 0.55);
            ALPHA = clamp((desen + ic) * nab, 0.0, 1.0) * col.a * fade * smoothstep(1.02, 0.98, r);
        } else if (tur == 1) {
            // Is, arasında yanıp sönen köz öbekleri, kenarda ilerleyen alev çizgisi.
            float koz = clamp(smoothstep(0.62, 0.86, ince * 0.5 + n * 0.75 - 0.03) * (0.7 + 0.3 * sin(TIME * 4.0 + n * 30.0)) + kenar, 0.0, 1.0) * fade;
            ALBEDO = mix(vec3(0.035, 0.025, 0.02), vec3(1.5, 0.42, 0.05), koz);
            ALPHA = clamp(leke * 0.62 + koz * 0.7, 0.0, 0.92) * smoothstep(1.02, 0.95, r) * smoothstep(0.0, 0.5, fade);
        } else {
            ALBEDO = mix(vec3(0.55, 0.78, 0.9), vec3(0.95, 0.99, 1.0), clamp(kenar + ince * 0.9 - 0.15, 0.0, 1.0));
            ALPHA = clamp(leke * (0.2 + 0.75 * smoothstep(0.25, 0.8, ince * 0.6 + n * 0.4)) + kenar * 0.4, 0.0, 0.9) * smoothstep(1.02, 0.95, r) * fade;
        }
    }
}";

    public override void _Ready()
    {
        _shader ??= new Shader { Code = Code };
        _mat = new ShaderMaterial { Shader = _shader, RenderPriority = 2 };
        _mat.SetShaderParameter("fill", Fill);
        _mat.SetShaderParameter("edge", Edge);
        _mat.SetShaderParameter("marker", Marker ? 1f : 0f);
        _mat.SetShaderParameter("tur", Tur);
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

    /// Duvarın üstü de arazi yüksekliğine sayılır: ani yükselişte halka duvara tırmanmaz, dibinde düz kalır.
    /// Basamak ve yamaç geçer. Yükseliş geçerliyse yer, değilse float.MinValue.
    static float Tirmanma(float son, float yer, float adim) => yer - son > 0.03f + 0.9f * adim ? float.MinValue : yer;

    /// (x, z) noktasının yüksekliği; merkezle arasında duvar varsa duvarın dibi.
    public static float YerDuz(Vector3 merkez, float x, float z)
    {
        var d = new Vector2(x - merkez.X, z - merkez.Z);
        float boy = d.Length();
        int n = Mathf.Max(1, Mathf.CeilToInt(boy / 0.4f));
        float son = WorldBuilder.GroundHeight(merkez.X, merkez.Z), sonK = 0f;
        for (int i = 1; i <= n; i++)
        {
            float k = (float)i / n;
            float y = Tirmanma(son, WorldBuilder.GroundHeight(merkez.X + d.X * k, merkez.Z + d.Y * k), (k - sonK) * boy);
            if (y > float.MinValue) (son, sonK) = (y, k);
        }
        return son;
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
        // Her ışının son geçerli noktası: x merkeze uzaklık, y yükseklik.
        var kenar = new Vector2[Segments];
        System.Array.Fill(kenar, new Vector2(0f, cy));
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
                float yatay = f * _radius;
                float y = Tirmanma(kenar[si].Y, WorldBuilder.GroundHeight(x, z), yatay - kenar[si].X);
                if (y > float.MinValue) kenar[si] = new Vector2(yatay, y);
                verts[i] = new Vector3(x, kenar[si].Y + Lift, z);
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
