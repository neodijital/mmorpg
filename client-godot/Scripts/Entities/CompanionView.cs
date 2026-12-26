// Yardımcı (peri) görünüşü: oyuncunun omzunun yanında süzülen küçük, parlak bir peri.
// Sahibini biraz gecikmeyle izler, inip çıkarak uçar, kanatları çırpar, arkasında ışık tozu bırakır.
// Yardımcı sahibinin sandığını toplayınca (CompanionPickup) FlyTo ile sandığa uçar, ışık saçıp geri döner.
//
// Görünüş kodla çizilir (model: "peri"). 3B model gelince client-godot/Yardimcilar/<model>.glb olarak konur;
// dosya varsa çizim yerine o kullanılır (boyu Height'a ölçeklenir, "Idle"/"Fly" animasyonu varsa oynar).

using System;
using Godot;

public partial class CompanionView : Node3D
{
    /// Perinin boyu (m): oyuncunun dörtte biri kadar, büyük değil.
    public const float Height = 0.45f;

    /// Yönü ve konumu izlenen düğüm (karakter görünüşü).
    public Node3D Anchor;
    /// Binekteyken omuz yükselir.
    public Func<float> Lift;

    public string Model { get; private set; }

    Node3D _body;
    Node3D[] _wings = Array.Empty<Node3D>();
    CpuParticles3D _trail, _burst;
    AnimationPlayer _anim;
    float _t, _side = 1f;
    bool _placed;

    // Sandığa uçuş: 0 → yok; sonra gidiş, dönme, dönüş.
    Vector3 _flyTarget;
    float _fly = -1f;
    const float FlyOut = 0.35f, FlyStay = 0.3f, FlyBack = 0.45f;

    public static CompanionView Create(string model, Color color)
    {
        var v = new CompanionView { Name = "Yardimci", Model = model, TopLevel = true };
        v.Build(model, color);
        return v;
    }

    void Build(string model, Color color)
    {
        _body = new Node3D { Name = "Govde" };
        AddChild(_body);
        string path = $"res://Yardimcilar/{model}.glb";
        if (ResourceLoader.Exists(path) && GD.Load<PackedScene>(path)?.Instantiate() is Node3D m)
        {
            _body.AddChild(m);
            Stil.Uygula(m, Stil.Tur.Npc);
            var box = MeshBounds(m);
            if (box.Size.Y > 0.001f)
            {
                float s = Height / box.Size.Y;
                m.Scale = Vector3.One * s;
                m.Position = -box.GetCenter() * s;
            }
            _anim = m.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
            foreach (var a in new[] { "Fly", "Idle" })
                if (_anim != null && _anim.HasAnimation(a)) { _anim.Play(a); break; }
            // Peri modeli kanatsızdır: kanatlar ve hale kodla (çırpar, içinden ışık geçer). Omuz hizası, sırt -Z.
            if (model == "peri")
            {
                Hale(color, 0.6f);
                Kanatlar(color, 1.35f, 0.075f, -0.03f);
            }
        }
        else
        {
            BuildFairy(color);
            _body.Scale = Vector3.One * 1.5f; // çizim ~0,3 m; uzaktan da seçilsin
        }

        // Işık tozu: arkasında kalan küçük parıltılar (dünya uzayında).
        _trail = Sparkles(color, 16, 0.9f, 0.012f);
        _trail.LocalCoords = false;
        _trail.Emitting = true;
        _body.AddChild(_trail);
        _burst = Sparkles(color.Lightened(0.3f), 40, 0.7f, 0.02f);
        _burst.OneShot = true;
        _burst.Explosiveness = 0.9f;
        _burst.InitialVelocityMin = 0.6f;
        _burst.InitialVelocityMax = 1.6f;
        _burst.Emitting = false;
        AddChild(_burst);

        // Gerçek ışık (OmniLight3D) yok: Mobile çizicide ışık yeni bir yüzeye ilk değdiğinde şehir döşemesi birkaç saniye
        // kapkara çiziliyordu; gündüz ışığında perinin kendi parıltısı ve halesi yetiyor.
    }

    /// Modeli yoksa kodla çizilen peri: parlayan gövde, baş, saç, etek ve iki çift ince, yarı saydam kanat.
    void BuildFairy(Color color)
    {
        var skin = Glow(new Color(1f, 0.9f, 0.82f), 0.35f);
        var dress = Glow(color, 1.6f);
        var hair = Glow(new Color(1f, 0.86f, 0.45f), 0.5f);

        Hale(color, 0.42f);

        // Etek (koni) ve gövde.
        Part(new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.05f, Height = 0.11f, RadialSegments = 10, Rings = 1 },
            dress, new Vector3(0, -0.045f, 0));
        Part(new CapsuleMesh { Radius = 0.022f, Height = 0.08f, RadialSegments = 8, Rings = 2 }, dress, new Vector3(0, 0.02f, 0));
        // Baş ve saç (topuz).
        Part(new SphereMesh { Radius = 0.032f, Height = 0.064f, RadialSegments = 10, Rings = 6 }, skin, new Vector3(0, 0.085f, 0));
        Part(new SphereMesh { Radius = 0.036f, Height = 0.06f, RadialSegments = 10, Rings = 6 }, hair, new Vector3(0, 0.095f, -0.008f));
        Part(new SphereMesh { Radius = 0.018f, Height = 0.036f, RadialSegments = 8, Rings = 4 }, hair, new Vector3(0, 0.125f, -0.02f));
        // Kollar: iki ince kapsül, hafif açık.
        for (int s = -1; s <= 1; s += 2)
        {
            var arm = Part(new CapsuleMesh { Radius = 0.008f, Height = 0.06f, RadialSegments = 6, Rings = 1 }, skin,
                new Vector3(0.028f * s, 0.02f, 0.004f));
            arm.RotationDegrees = new Vector3(0, 0, 28 * s);
        }

        Kanatlar(color, 1f, 0f, 0f);
    }

    /// Pencere vitrini için: saydam zeminde toplamalı ışık siyah kare bırakır, hale ve toz gizlenir; peri iyi görünsün diye büyür.
    public void Vitrinde()
    {
        if (_body.GetNodeOrNull<Node3D>("Hale") is { } h) h.Visible = false;
        _trail.Visible = _burst.Visible = false;
        _body.Scale *= 1.25f;
    }

    /// Hale: her yöne bakan yumuşak ışık topu.
    void Hale(Color color, float boy) => _body.AddChild(new MeshInstance3D
    {
        Name = "Hale",
        Mesh = new QuadMesh { Size = Vector2.One * boy },
        MaterialOverride = HaloMaterial(color),
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    });

    /// Sırttaki iki çift kanat; olcek ve yer modele göre.
    void Kanatlar(Color color, float olcek, float ust, float sirt)
    {
        // Kanatlar: sırtta, üst çift büyük, alt çift küçük. Pivot gövdede; çırpınca Y ekseninde döner.
        var wingMat = WingMaterial(color);
        var wings = new System.Collections.Generic.List<Node3D>();
        foreach (var (size, y, tilt) in new[] { (new Vector2(0.17f, 0.13f), 0.05f, 22f), (new Vector2(0.11f, 0.085f), -0.005f, -24f) })
            for (int s = -1; s <= 1; s += 2)
            {
                var pivot = new Node3D { Position = new Vector3(0.006f * s, y * olcek + ust, -0.02f + sirt) };
                pivot.SetMeta("side", s);
                _body.AddChild(pivot);
                var w = new MeshInstance3D
                {
                    Mesh = new QuadMesh { Size = size * olcek },
                    MaterialOverride = wingMat,
                    Position = new Vector3(size.X * olcek * 0.5f * s, 0, 0),
                    RotationDegrees = new Vector3(0, 0, tilt * s),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                pivot.AddChild(w);
                wings.Add(pivot);
            }
        _wings = wings.ToArray();
    }

    MeshInstance3D Part(Mesh mesh, Material mat, Vector3 pos)
    {
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = pos, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _body.AddChild(mi);
        return mi;
    }

    static StandardMaterial3D Glow(Color c, float emission) => new StandardMaterial3D
    {
        AlbedoColor = c,
        EmissionEnabled = true,
        Emission = c,
        EmissionEnergyMultiplier = emission,
        Roughness = 0.6f,
    };

    static Shader _wingShader, _haloShader;

    static ShaderMaterial WingMaterial(Color c)
    {
        _wingShader ??= new Shader
        {
            Code = @"shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;
uniform vec4 tint : source_color;
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float d = length(p * vec2(1.0, 1.15));
    float edge = smoothstep(1.0, 0.78, d);
    float rim = smoothstep(0.62, 0.95, d) * edge;
    float vein = (1.0 - smoothstep(0.0, 0.05, abs(p.y - p.x * 0.35))) * 0.5 * edge;
    float shimmer = 0.5 + 0.5 * sin(TIME * 3.0 + p.x * 4.0);
    vec3 col = mix(tint.rgb, vec3(1.0, 0.85, 1.0), 0.35 * shimmer);
    ALBEDO = mix(col, vec3(1.0), rim * 0.6 + vein);
    ALPHA = edge * 0.45 + rim * 0.5 + vein;
}",
        };
        var m = new ShaderMaterial { Shader = _wingShader };
        m.SetShaderParameter("tint", c);
        return m;
    }

    static ShaderMaterial HaloMaterial(Color c)
    {
        _haloShader ??= new Shader
        {
            Code = @"shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;
uniform vec4 tint : source_color;
void vertex() {
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}
void fragment() {
    float d = length(UV * 2.0 - 1.0);
    float a = pow(max(0.0, 1.0 - d), 2.2);
    ALBEDO = tint.rgb * a * (0.8 + 0.2 * sin(TIME * 5.0));
}",
        };
        var m = new ShaderMaterial { Shader = _haloShader };
        m.SetShaderParameter("tint", c);
        return m;
    }

    static CpuParticles3D Sparkles(Color c, int amount, float life, float size)
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = c,
        };
        var fade = new Gradient();
        fade.SetColor(0, new Color(1, 1, 1, 1));
        fade.SetColor(1, new Color(c, 0));
        return new CpuParticles3D
        {
            Amount = amount,
            Lifetime = life,
            Mesh = new QuadMesh { Size = new Vector2(size, size) * 2f, Material = mat },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.05f,
            Direction = Vector3.Down,
            Spread = 60,
            Gravity = new Vector3(0, -0.25f, 0),
            InitialVelocityMin = 0.02f,
            InitialVelocityMax = 0.12f,
            ColorRamp = fade,
        };
    }

    static Aabb MeshBounds(Node3D root)
    {
        Aabb box = default;
        bool any = false;
        foreach (var n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            var b = mi.Transform * mi.GetAabb();
            box = any ? box.Merge(b) : b;
            any = true;
        }
        return box;
    }

    /// Sahibin yanındaki periyi istenen yardımcıya getirir (id boşsa ya da ölüyse kaldırır); yeni görünüşü döner.
    public static CompanionView Sync(Node3D owner, CompanionView cur, string id, Node3D anchor, Func<float> lift)
    {
        var def = GameDB.Companion(id);
        string model = def?.Model;
        if (cur != null && IsInstanceValid(cur) && cur.Model == model) return cur;
        if (cur != null && IsInstanceValid(cur)) cur.QueueFree();
        if (def == null) return null;
        var v = Create(model, GameDB.ParseColor(def.Color, new Color(0.62f, 0.9f, 1f)));
        v.Anchor = anchor;
        v.Lift = lift;
        owner.AddChild(v);
        return v;
    }

    /// Sahibinin topladığı sandığa uç, ışık saç, geri dön.
    public void FlyTo(Vector3 world)
    {
        _flyTarget = world + new Vector3(0, 0.7f, 0);
        _fly = 0f;
    }

    Vector3 Home()
    {
        if (Anchor == null || !IsInstanceValid(Anchor)) return GlobalPosition;
        var b = Anchor.GlobalBasis.Orthonormalized();
        float lift = Lift?.Invoke() ?? 0f;
        // Sağ omzun biraz arkası ve üstü; ara sıra öbür omza geçer.
        var off = b * new Vector3(-0.8f * _side, 2.0f + lift, -0.1f);
        return Anchor.GlobalPosition + off;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        if (Mathf.PosMod(_t, 14f) < dt) _side = -_side; // 14 sn'de bir omuz değiştir

        var home = Home();
        var bob = new Vector3(Mathf.Sin(_t * 1.3f) * 0.06f, Mathf.Sin(_t * 2.1f) * 0.07f, Mathf.Cos(_t * 1.7f) * 0.05f);
        Vector3 target = home + bob;
        float follow = 4.5f;
        if (_fly >= 0f)
        {
            _fly += dt;
            if (_fly < FlyOut) { target = _flyTarget; follow = 14f; }
            else if (_fly < FlyOut + FlyStay)
            {
                if (_fly - dt < FlyOut) _burstAt(_flyTarget);
                float a = (_fly - FlyOut) / FlyStay * Mathf.Tau;
                target = _flyTarget + new Vector3(Mathf.Cos(a) * 0.25f, 0.05f, Mathf.Sin(a) * 0.25f);
                follow = 16f;
            }
            else if (_fly < FlyOut + FlyStay + FlyBack) follow = 9f;
            else _fly = -1f;
        }
        if (!_placed)
        {
            GlobalPosition = target;
            _placed = true;
        }
        var prev = GlobalPosition;
        // Çok uzakta kaldıysa (ışınlanma, geçit) hemen yanına gel.
        GlobalPosition = prev.DistanceTo(target) > 25f ? target : prev.Lerp(target, 1f - Mathf.Exp(-follow * dt));

        // Yön: uçuyorsa gittiği yere, durunca sahibinin baktığı yere.
        var vel = (GlobalPosition - prev) / Mathf.Max(dt, 0.001f);
        Vector3 fwd = vel.LengthSquared() > 0.5f ? vel : Anchor != null && IsInstanceValid(Anchor) ? Anchor.GlobalBasis.Z : Vector3.Back;
        fwd.Y = 0;
        if (fwd.LengthSquared() > 0.0001f)
        {
            float yaw = Mathf.Atan2(fwd.X, fwd.Z);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, 1f - Mathf.Exp(-6f * dt)), 0);
        }
        // Hafif öne eğilme (hızla) ve kanat çırpma.
        _body.Rotation = new Vector3(Mathf.Clamp(vel.Length() * 0.05f, 0f, 0.5f), 0, Mathf.Sin(_t * 1.1f) * 0.08f);
        float flap = Mathf.Sin(_t * (_fly >= 0 ? 38f : 24f)) * 0.75f + 0.35f;
        foreach (var w in _wings)
        {
            int s = (int)w.GetMeta("side");
            w.Rotation = new Vector3(0, -flap * s, 0);
        }
    }

    void _burstAt(Vector3 at)
    {
        _burst.GlobalPosition = at;
        _burst.Restart();
        _burst.Emitting = true;
    }
}
