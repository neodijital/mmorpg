// Hazine Haritası'nın dünyadaki görüntüsü: üstüne gelince yerde beliren çarpı, kazarken toz ve dolan halka, nöbetçiler
// yenilince topraktan çıkan sandık. Yer sunucudan yalnız oyuncu yakınındayken gelir (TreasureState.spot).

using Godot;
using Mmo.Net.Proto;

public partial class HazineYeri : Node3D
{
    static Shader _golge;
    static HazineYeri _acik;

    ShaderMaterial _mat;
    CpuParticles3D _toz;
    float _ac, _kazi, _kaziSn = 3;
    double _vur;
    bool _kaziyor, _gidiyor;

    /// Yerde işaret var mı (denemeler için).
    public static bool Var => _acik != null && IsInstanceValid(_acik) && !_acik._gidiyor;

    /// Durum değişti: işaret gelir, kazı başlar ya da işaret gider.
    public static void Durum(TreasureState st)
    {
        var yer = st?.Spot;
        if (_acik != null && (!IsInstanceValid(_acik) || yer == null || new Vector2(yer.X - _acik.Position.X, yer.Z - _acik.Position.Z).Length() > 0.5f))
        {
            if (IsInstanceValid(_acik)) _acik._gidiyor = true;
            _acik = null;
        }
        if (yer == null || WorldView.Instance == null) return;
        if (_acik == null)
        {
            _acik = new HazineYeri { Name = "HazineYeri", Position = new Vector3(yer.X, WorldBuilder.GroundHeight(yer.X, yer.Z), yer.Z) };
            WorldView.Instance.AddChild(_acik);
            _acik.Kur(st.Ancient);
            Ses.Cal("bildirim", _acik.Position, -4);
        }
        _acik.Kazi(st.Phase == 1, st.LeftMs / 1000f);
        if (st.Phase == 2 && _acik._kazi > 0)   // toprak yarıldı
        {
            _acik._kazi = 0;
            Ses.Cal("yer_sarsinti", _acik.Position);
            _acik.Toz(0.9);
        }
    }

    public static void Temizle()
    {
        if (_acik != null && IsInstanceValid(_acik)) _acik.QueueFree();
        _acik = null;
    }

    void Kur(bool kadim)
    {
        _golge ??= GD.Load<Shader>("res://Stil/hazine_isareti.gdshader");
        _mat = new ShaderMaterial { Shader = _golge, RenderPriority = 1 };
        _mat.SetShaderParameter("kadim", kadim);
        AddChild(new MeshInstance3D { Name = "Isaret", Mesh = Orgu(), MaterialOverride = _mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _toz = ElementFx.ToynakTozu(this);
        if (_toz != null) _toz.Emitting = false;
    }

    /// Araziye oturan 4 m'lik ızgara.
    ArrayMesh Orgu()
    {
        const int n = 8;
        const float r = 2f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float x = -r + 2 * r * i / n, z = -r + 2 * r * j / n;
                st.SetUV(new Vector2(x, z));
                st.AddVertex(new Vector3(x, WorldBuilder.GroundHeight(Position.X + x, Position.Z + z) - Position.Y + 0.08f, z));
            }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, b = a + n + 1;
                foreach (int k in new[] { a, b, a + 1, a + 1, b, b + 1 }) st.AddIndex(k);
            }
        return st.Commit();
    }

    void Kazi(bool kaziyor, float kalan)
    {
        if (kaziyor && !_kaziyor) (_kazi, _kaziSn, _vur) = (0.001f, Mathf.Max(0.5f, kalan), 0);
        else if (!kaziyor && _kaziyor) _mat.SetShaderParameter("dolum", 0f);
        _kaziyor = kaziyor;
        if (_toz != null) _toz.Emitting = kaziyor;
    }

    async void Toz(double sn)
    {
        if (_toz == null) return;
        _toz.Emitting = true;
        await ToSignal(GetTree().CreateTimer(sn), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(this) && !_kaziyor) _toz.Emitting = false;
    }

    public override void _Process(double delta)
    {
        _ac = Mathf.MoveToward(_ac, _gidiyor ? 0 : 1, (float)delta * 2.5f);
        _mat.SetShaderParameter("acilma", _ac);
        if (_gidiyor && _ac <= 0) { QueueFree(); return; }
        if (!_kaziyor) return;
        _kazi = Mathf.Min(1, _kazi + (float)delta / _kaziSn);
        _mat.SetShaderParameter("dolum", _kazi);
        if ((_vur -= delta) > 0) return;
        _vur = 0.8;
        LocalPlayer.Instance?.View?.PlayAttack(false);
        Ses.Cal("darbe_1", Position, -8);
    }

    // ---------------- Sandık ----------------

    /// Hazine sandığı topraktan çıkar, ışığı birkaç saniye durur, sonra söner. Ödül sunucuda verilmiştir.
    public static void SandikCiksin(TreasureResult r)
    {
        if (WorldView.Instance is not { } dunya || r.Pos == null) return;
        var yer = new Vector3(r.Pos.X, 0, r.Pos.Z);
        // Oyuncu çoğu kez tam üstünde durur: sandık onun içinden değil, kameranın sağ önünden çıksın.
        if (LocalPlayer.Instance is { } o && new Vector2(o.GlobalPosition.X - yer.X, o.GlobalPosition.Z - yer.Z).Length() < 2.2f)
        {
            float a = Mathf.DegToRad((CameraRig.Instance?.Yaw ?? 0) - 50);
            yer = o.GlobalPosition + new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)) * 2.6f;
        }
        yer.Y = WorldBuilder.GroundHeight(yer.X, yer.Z);
        var c = new ChestView { Name = "HazineSandigi", Position = yer + Vector3.Down * 1.1f };
        dunya.AddChild(c);
        c.Setup(true, true);
        float olcek = r.Ancient ? 1.7f : 1.35f;
        c.Scale = Vector3.One * olcek;
        if (LocalPlayer.Instance is { } ben) c.Rotation = new Vector3(0, Mathf.Atan2(ben.GlobalPosition.X - yer.X, ben.GlobalPosition.Z - yer.Z), 0);
        Ses.Cal("nadir", yer);
        YapayIsik.Parla(yer + Vector3.Up * 1.5f, new Color(1f, 0.75f, 0.3f), 11, 5f, 1.1f);
        var t = c.CreateTween();
        t.TweenProperty(c, "position", yer, 0.7).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenInterval(6);
        t.TweenProperty(c, "scale", Vector3.One * 0.01f, 0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(c.QueueFree));
    }
}
