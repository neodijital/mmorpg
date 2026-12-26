// Boss ve bekçilerin önceden görünen büyük saldırıları (sunucu: internal/game/uyari.go, server/data/saldirilar.yaml):
// yerde beliren alan dolar, dolunca içinde kalan vurulur. Alan araziye oturan tek bir örgüdür, biçimi gölgelendirici çizer
// (Stil/yer_uyari.gdshader). Kendi karakterin alandan zamanında çıkarsa "KAÇTIN!" yazar.
// friendly: oyuncunun kendi ışığı (Güneş Mührü lütfu); uyarı değil, yalnız parlar.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class YerUyari : MeshInstance3D
{
    const float PatlamaSn = 0.38f, Yukari = 0.10f, Pay = 0.35f;   // Pay: sunucudaki uyariPay
    static readonly Dictionary<uint, YerUyari> _acik = new();
    static Shader _golge;

    /// Ekrandaki uyarı sayısı (denemeler için) ve kaçılan son saldırının adı.
    public static int Acik => _acik.Count;
    public static string SonKacis = "";

    GroundWarning _g;
    ShaderMaterial _mat;
    WorldView _dunya;
    float _t, _sure;
    bool _patladi, _icindeydi;

    public static Color Renk(string ad) => ad switch
    {
        "buz" => new Color(0.30f, 0.72f, 1f),
        "zehir" => new Color(0.52f, 0.95f, 0.20f),
        "golge" => new Color(0.72f, 0.28f, 1f),
        "gunes" => new Color(1f, 0.78f, 0.25f),
        _ => new Color(1f, 0.22f, 0.08f),
    };

    public static void Ekle(WorldView dunya, GroundWarning g)
    {
        if (g.Pos == null || g.Radius <= 0.1f) return;
        var u = new YerUyari { _g = g, _dunya = dunya, _sure = Mathf.Max(0.05f, g.Ms / 1000f), CastShadow = ShadowCastingSetting.Off };
        _acik[g.Id] = u;
        dunya.AddChild(u);
        if (g.Friendly) return;
        Ses.Cal("zayiflat", new Vector3(g.Pos.X, 0, g.Pos.Z), -3);
        // Saldırının adı boss'un başının üstünde.
        if (g.EntityId != 0 && g.Name != "" && dunya.HeadOf(g.EntityId, out var bas))
            FloatingText.Spawn(dunya, g.EntityId, bas, g.Name, Renk(g.Color).Lerp(Colors.White, 0.35f), 0.95f);
    }

    public static void Iptal(uint id)
    {
        if (_acik.Remove(id, out var u) && IsInstanceValid(u)) u.QueueFree();
    }

    public static void Temizle()
    {
        foreach (var u in _acik.Values) if (IsInstanceValid(u)) u.QueueFree();
        _acik.Clear();
    }

    public override void _Ready()
    {
        _golge ??= GD.Load<Shader>("res://Stil/yer_uyari.gdshader");
        _mat = new ShaderMaterial { Shader = _golge, RenderPriority = 2 };
        _mat.SetShaderParameter("bicim", _g.Shape);
        _mat.SetShaderParameter("yaricap", _g.Radius);
        _mat.SetShaderParameter("ic", _g.Inner);
        _mat.SetShaderParameter("dost", _g.Friendly);
        _mat.SetShaderParameter("yari_aci", Mathf.DegToRad(_g.Angle * 0.5f));
        _mat.SetShaderParameter("yari_en", _g.Width * 0.5f);
        _mat.SetShaderParameter("renk", Renk(_g.Color));
        MaterialOverride = _mat;
        Position = new Vector3(_g.Pos.X, 0, _g.Pos.Z);
        Mesh = Orgu();
        CustomAabb = new Aabb(new Vector3(-_g.Radius, -30, -_g.Radius), new Vector3(2 * _g.Radius, 60, 2 * _g.Radius));
    }

    /// Araziye oturan ızgara; UV alanın kendi koordinatıdır (metre, y ileri).
    ArrayMesh Orgu()
    {
        float x0 = -_g.Radius, x1 = _g.Radius, y0 = -_g.Radius, y1 = _g.Radius;
        if (_g.Shape == 2) (x0, x1, y0) = (-_g.Width * 0.5f, _g.Width * 0.5f, 0);
        else if (_g.Shape == 1 && _g.Angle <= 180) y0 = 0;
        int nx = Mathf.Clamp(Mathf.CeilToInt((x1 - x0) / 0.8f), 1, 28), ny = Mathf.Clamp(Mathf.CeilToInt((y1 - y0) / 0.8f), 1, 28);
        float yon = Mathf.DegToRad(_g.Yaw);
        var ileri = new Vector2(Mathf.Sin(yon), Mathf.Cos(yon));
        var sag = new Vector2(ileri.Y, -ileri.X);
        var p = new Vector3[(nx + 1) * (ny + 1)];
        var uv = new Vector2[p.Length];
        var idx = new int[nx * ny * 6];
        int k = 0, t = 0;
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                var y = new Vector2(Mathf.Lerp(x0, x1, (float)i / nx), Mathf.Lerp(y0, y1, (float)j / ny));
                var d = sag * y.X + ileri * y.Y;
                uv[k] = y;
                p[k++] = new Vector3(d.X, WorldBuilder.GroundHeight(_g.Pos.X + d.X, _g.Pos.Z + d.Y) + Yukari, d.Y);
            }
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + nx + 1;
                idx[t++] = a; idx[t++] = b; idx[t++] = a + 1;
                idx[t++] = a + 1; idx[t++] = b; idx[t++] = b + 1;
            }
        var dizi = new Godot.Collections.Array();
        dizi.Resize((int)Mesh.ArrayType.Max);
        dizi[(int)Mesh.ArrayType.Vertex] = p;
        dizi[(int)Mesh.ArrayType.TexUV] = uv;
        dizi[(int)Mesh.ArrayType.Index] = idx;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dizi);
        return m;
    }

    /// Nokta alanın içinde mi (sunucudaki gamedata.AlandaMi ile aynı).
    bool Icinde(Vector3 yer)
    {
        float dx = yer.X - _g.Pos.X, dz = yer.Z - _g.Pos.Z, r = Mathf.Sqrt(dx * dx + dz * dz), yon = Mathf.DegToRad(_g.Yaw);
        float ileri = dx * Mathf.Sin(yon) + dz * Mathf.Cos(yon), yan = Mathf.Abs(dx * Mathf.Cos(yon) - dz * Mathf.Sin(yon));
        return _g.Shape switch
        {
            1 => r <= _g.Radius + Pay && (r < 0.8f || Mathf.Atan2(yan, ileri) <= Mathf.DegToRad(_g.Angle * 0.5f) + Pay / Mathf.Max(r, 1f)),
            2 => ileri >= -Pay && ileri <= _g.Radius + Pay && yan <= _g.Width * 0.5f + Pay,
            3 => r <= _g.Radius + Pay && r >= _g.Inner - Pay,
            _ => r <= _g.Radius + Pay,
        };
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        var ben = LocalPlayer.Instance;
        if (!_patladi)
        {
            _mat.SetShaderParameter("dolum", Mathf.Min(1f, _t / _sure));
            if (!_g.Friendly && ben != null && !_icindeydi) _icindeydi = Icinde(ben.GlobalPosition);
            if (_t < _sure) return;
            _patladi = true;
            _t = 0;
            _acik.Remove(_g.Id);
            Patla(ben);
        }
        _mat.SetShaderParameter("patlama", Mathf.Clamp(_t / PatlamaSn, 0.01f, 1f));
        if (_t >= PatlamaSn) QueueFree();
    }

    void Patla(LocalPlayer ben)
    {
        var yer = Position with { Y = WorldBuilder.GroundHeight(Position.X, Position.Z) };
        if (_g.Friendly)
        {
            Ses.Cal("sifa", yer, -10);
            return;
        }
        if (_g.EntityId != 0 && _dunya.TryGet(_g.EntityId, out var e)) e.Monster?.PlayAttack();
        Ses.Cal(_g.Color switch { "buz" => "buz", "zehir" => "zehir", "golge" => "yildirim", _ => "ates" }, yer, 0);
        if (_g.Shape is 0 or 3 && ElementFx.Cizilsin(false, yer)) ElementFx.YerSarsintisi(_dunya, yer, _g.Radius * 0.8f);
        _dunya.Sars(yer, _g.EntityId != 0 ? 0.9f : 0.4f);
        if (ben == null || !_icindeydi || (NetworkManager.Instance.Client.Me?.Dead ?? true) || Icinde(ben.GlobalPosition)) return;
        SonKacis = _g.Name;
        FloatingText.Spawn(_dunya, ben.GlobalPosition + new Vector3(0, ben.View.NameTagHeight, 0), "KAÇTIN!", new Color(0.55f, 1f, 0.75f), 1.15f);
    }
}
