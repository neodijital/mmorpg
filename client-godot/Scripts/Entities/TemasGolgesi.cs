// Karakterin ve yaratığın altındaki temas gölgesi (0.148.0): araziye yatırılan tek karo, Stil/temas_golgesi.gdshader.
// Yalnız görünürken ve kameraya 32 m'den yakınken çizilir. Ayak yerlerini AyakZemin verir; olmayanda yalnız gövde lekesi.

using Godot;

public partial class TemasGolgesi : MeshInstance3D
{
    const float Gorunur = 32f;     // temas_golgesi.gdshader'daki sönmenin sonu
    const float Kalkik = 0.035f;   // yerden yükseklik: araziyle titreşmesin

    static PlaneMesh _karo;
    static ShaderMaterial _mat;
    static float _kat = 1f;

    float _r;
    Vector3 _yer = new(float.NaN, 0, 0);

    /// yaricap: gölgenin yarıçapı (m, dünya).
    public static TemasGolgesi Kur(Node3D sahip, float yaricap, float guc)
    {
        _karo ??= new PlaneMesh { Size = new Vector2(2, 2) };
        _mat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/temas_golgesi.gdshader"), RenderPriority = -10 };
        _mat.SetShaderParameter("kat", _kat);
        var g = new TemasGolgesi
        {
            Name = "TemasGolgesi", Mesh = _karo, MaterialOverride = _mat, _r = yaricap, TopLevel = true,
            CastShadow = ShadowCastingSetting.Off, VisibilityRangeEnd = Gorunur, ProcessPriority = 10,
        };
        sahip.AddChild(g);
        g.SetInstanceShaderParameter("guc", guc);
        g.SetInstanceShaderParameter("ayak_boy", 0.17f / yaricap);
        return g;
    }

    /// Güneş gölgesi yoksa (Düşük kademe) karakteri yere bağlayan tek gölge budur: koyulaşır.
    public static void GunesGolgesi(bool acik)
    {
        _kat = acik ? 1f : 1.6f;
        _mat?.SetShaderParameter("kat", _kat);
    }

    public void Yaricap(float r)
    {
        if (Mathf.IsEqualApprox(r, _r)) return;
        _r = r;
        _yer = new Vector3(float.NaN, 0, 0);
        SetInstanceShaderParameter("ayak_boy", 0.17f / r);
    }

    /// İki ayağın dünya yeri ve yere basma payı (0..1).
    public void Ayaklar(Vector3 sol, Vector3 sag, float solBasma, float sagBasma)
    {
        var o = GlobalPosition;
        SetInstanceShaderParameter("ayak", new Vector4(sol.X - o.X, sol.Z - o.Z, sag.X - o.X, sag.Z - o.Z) / _r);
        SetInstanceShaderParameter("basma", new Vector2(solBasma, sagBasma));
    }

    public void AyakYok() => SetInstanceShaderParameter("basma", Vector2.Zero);

    public override void _Process(double delta)
    {
        if (GetParent() is not Node3D s || !s.IsVisibleInTree()) return;
        var p = s.GlobalPosition;
        if (p.IsEqualApprox(_yer)) return;
        _yer = p;
        // Arazinin eğimine yatar: karonun dört kenarındaki yükseklikten.
        float h = AyakZemin.Yukseklik(p.X, p.Z), d = _r * 0.7f;
        float dx = (AyakZemin.Yukseklik(p.X + d, p.Z) - AyakZemin.Yukseklik(p.X - d, p.Z)) / (2f * d);
        float dz = (AyakZemin.Yukseklik(p.X, p.Z + d) - AyakZemin.Yukseklik(p.X, p.Z - d)) / (2f * d);
        GlobalTransform = new Transform3D(new Vector3(_r, dx * _r, 0), Vector3.Up, new Vector3(0, dz * _r, _r),
            new Vector3(p.X, h + Kalkik, p.Z));
    }
}
