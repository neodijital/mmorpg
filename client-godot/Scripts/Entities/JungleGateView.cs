using Godot;
using Mmo.Net.Proto;

/// Jungle'da aşamalar arasındaki sarmaşık kapısı: koridoru boydan boya kesen sivri kazıklar, aralarında yapraklı
/// sarmaşıklar ve yerden yükselen yeşil büyü (Stil/sarmasik_perde.gdshader). Aşamanın yaratıkları ölünce sunucu kapıyı
/// kaldırır. Eni (m) EntityInfo.hp'de gelir. Duvar, yan yana dizilen Tripo parçasıdır (Kit_SarmasikKapi, tek MultiMesh);
/// model yoksa kazık ve yapraklar kodla çizilir. Üstüne yerden yükselen büyü perdesi gelir.
public partial class JungleGateView : Node3D
{
    public const string TypeId = "jungle_kapi";
    public const float Height = 5f;
    const float Aralik = 1.6f;   // kazıkların arası (m)
    float _width = 80f;
    static StandardMaterial3D _kabuk;
    static ShaderMaterial _yaprak, _buyu;

    public void Setup(int width) => _width = width > 4 ? width : 80f;

    public override void _Process(double delta)
    {
        // Koridorun kenarları dağ eteğine çıkar: arazi hazır olunca kazıklar yerin yüksekliğine göre dikilir.
        if (!IsInsideTree() || Terrain.At(GlobalPosition.X, GlobalPosition.Z) is not { Ready: true }) return;
        SetProcess(false);
        Kur();
    }

    const float ParcaEn = 6.1f;   // duvar parçasının dizilme aralığı (model 6,7 m: komşusuna biner)

    /// Duvar parçalarını dizer; her parça yerin eğimine göre kayar. Model yoksa false.
    bool Duvar()
    {
        if (Nature.Model("Kit_SarmasikKapi", new Nature.Theme { Key = "jungle_kapi" }, null) is not { } mesh) return false;
        int n = Mathf.Max(1, Mathf.RoundToInt(_width / ParcaEn));
        float en = _width / n;
        var r = new RandomNumberGenerator { Seed = 41 };
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = n };
        for (int i = 0; i < n; i++)
        {
            float x0 = -_width / 2 + en * i, y0 = Yer(x0), y1 = Yer(x0 + en);
            float yon = i % 2 == 0 ? 1f : -1f, s = en / ParcaEn;   // her ikinci parça arkası öne döner: tekrar belli olmasın
            var b = new Basis(new Vector3(s, (y1 - y0) / ParcaEn, 0) * yon, new Vector3(0, r.RandfRange(0.97f, 1.08f), 0), new Vector3(0, 0, yon));
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(x0 + en / 2, (y0 + y1) / 2 - 0.25f, r.RandfRange(-0.12f, 0.12f))));
            float v = r.RandfRange(0.88f, 1.08f);
            mm.SetInstanceColor(i, new Color(v, v, v));
        }
        AddChild(new MultiMeshInstance3D { Name = "Duvar", Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.On });
        return true;
    }

    float Yer(float x)
    {
        var g = GlobalTransform * new Vector3(x, 0, 0);
        return WorldBuilder.GroundHeight(g.X, g.Z) - GlobalPosition.Y;
    }

    void Kur()
    {
        bool hazir = Duvar();
        _kabuk ??= new StandardMaterial3D
        {
            AlbedoTexture = GD.Load<Texture2D>("res://Doga/Agac/kabuk.jpg"), AlbedoColor = new Color(0.62f, 0.55f, 0.46f),
            Roughness = 1f, MetallicSpecular = 0.1f,
        };
        if (_yaprak == null)
        {
            _yaprak = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/Agac/agac_yaprak.gdshader") };
            _yaprak.SetShaderParameter("albedo_tex", GD.Load<Texture2D>("res://Doga/Agac/yaprak.png"));
            _yaprak.SetShaderParameter("boy", Height);
            _yaprak.SetShaderParameter("ton", new Color(0.75f, 0.85f, 0.6f));
        }
        if (_buyu == null)
        {
            _buyu = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/sarmasik_perde.gdshader") };
            _buyu.SetShaderParameter("boy", Height);
        }
        var r = new RandomNumberGenerator { Seed = 41 };
        var odun = new SurfaceTool();
        var yaprak = new SurfaceTool();
        var buyu = new SurfaceTool();
        foreach (var st in new[] { odun, yaprak, buyu }) st.Begin(Mesh.PrimitiveType.Triangles);

        int n = Mathf.Max(2, Mathf.RoundToInt(_width / Aralik));
        var tepe = new Vector3[n + 1];
        var dip = new Vector3[n + 1];
        for (int i = 0; i <= n && !hazir; i++)
        {
            float x = -_width / 2 + _width * i / n + r.RandfRange(-0.25f, 0.25f);
            float y = Yer(x), h = r.RandfRange(3.6f, 5.2f), kal = r.RandfRange(0.15f, 0.24f);
            dip[i] = new Vector3(x, y, r.RandfRange(-0.2f, 0.2f));
            tepe[i] = dip[i] + new Vector3(r.RandfRange(-0.35f, 0.35f), h, r.RandfRange(-0.3f, 0.3f));
            var omuz = dip[i].Lerp(tepe[i], 0.86f);
            Boru(odun, new[] { dip[i] - Vector3.Up * 0.6f, dip[i].Lerp(tepe[i], 0.45f), omuz, tepe[i] }, new[] { kal * 1.15f, kal, kal * 0.85f, 0.01f }, 7);
        }
        for (int i = 0; i < n; i++)
        {
            // Komşu kazıklar arasında sarkan sarmaşıklar; üstlerinde yaprak öbekleri.
            for (int k = 0; k < 3 && !hazir; k++)
            {
                var a = dip[i].Lerp(tepe[i], r.RandfRange(0.12f, 0.9f));
                var b = dip[i + 1].Lerp(tepe[i + 1], r.RandfRange(0.12f, 0.9f));
                float sark = r.RandfRange(0.15f, 0.6f);
                var yol = new Vector3[6];
                var en = new float[6];
                for (int j = 0; j < 6; j++)
                {
                    float t = j / 5f;
                    yol[j] = a.Lerp(b, t) + new Vector3(0, -sark * 4 * t * (1 - t), (k - 1) * 0.16f + r.RandfRange(-0.05f, 0.05f));
                    en[j] = 0.045f;
                }
                Boru(odun, yol, en, 4);
                for (int j = 0; j < 3; j++) YaprakObegi(yaprak, r, yol[r.RandiRange(0, 5)], r.RandfRange(0.7f, 1.25f));
            }
            // Dipte çalı: kapı yere bağlansın.
            if (!hazir) YaprakObegi(yaprak, r, dip[i].Lerp(dip[i + 1], r.Randf()) + Vector3.Up * 0.25f, r.RandfRange(1.1f, 1.6f));

            float x0 = -_width / 2 + _width * i / n, x1 = -_width / 2 + _width * (i + 1) / n;
            float y0 = Yer(x0), y1 = Yer(x1);
            void Kose(float x, float yer, float yy) { buyu.SetUV(new Vector2(x, yy)); buyu.AddVertex(new Vector3(x, yer + yy, 0)); }
            Kose(x0, y0, -0.3f); Kose(x0, y0, Height); Kose(x1, y1, Height);
            Kose(x0, y0, -0.3f); Kose(x1, y1, Height); Kose(x1, y1, -0.3f);
        }
        if (!hazir)
        {
            odun.Index();
            Ekle(odun.Commit(), _kabuk, true);
            Ekle(yaprak.Commit(), _yaprak, false);
        }
        Ekle(buyu.Commit(), _buyu, false);
    }

    void Ekle(Mesh m, Material mat, bool golge) => AddChild(new MeshInstance3D
    {
        Mesh = m, MaterialOverride = mat,
        CastShadow = golge ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
    });

    /// Yol boyunca değişen kalınlıkta boru (kazık ya da sarmaşık dalı).
    static void Boru(SurfaceTool st, Vector3[] yol, float[] en, int kenar)
    {
        float uz = 0;
        var halka = new (Vector3 p, Vector3 n, Vector2 uv)[2][];
        for (int i = 0; i < yol.Length; i++)
        {
            if (i > 0) uz += yol[i].DistanceTo(yol[i - 1]);
            var ileri = (yol[Mathf.Min(i + 1, yol.Length - 1)] - yol[Mathf.Max(i - 1, 0)]).Normalized();
            var yan = ileri.Cross(Mathf.Abs(ileri.Z) > 0.9f ? Vector3.Up : Vector3.Back).Normalized();
            var ust = yan.Cross(ileri);
            var h = new (Vector3, Vector3, Vector2)[kenar + 1];
            for (int k = 0; k <= kenar; k++)
            {
                float a = Mathf.Tau * k / kenar;
                var d = yan * Mathf.Cos(a) + ust * Mathf.Sin(a);
                h[k] = (yol[i] + d * en[i], d, new Vector2((float)k / kenar, uz * 0.7f));
            }
            halka[0] = halka[1];
            halka[1] = h;
            if (i == 0) continue;
            for (int k = 0; k < kenar; k++)
                foreach (var (s, j) in new[] { (0, k), (1, k), (1, k + 1), (0, k), (1, k + 1), (0, k + 1) })
                {
                    var (p, nn, uv) = halka[s][j];
                    st.SetNormal(nn);
                    st.SetUV(uv);
                    st.AddVertex(p);
                }
        }
    }

    /// Yaprak öbeği: atlastan bir kart, kapının önüne ya da arkasına rastgele yatık.
    static void YaprakObegi(SurfaceTool st, RandomNumberGenerator r, Vector3 p, float boy)
    {
        var b = Basis.FromEuler(new Vector3(r.RandfRange(-0.7f, 0.7f), r.RandfRange(-0.8f, 0.8f), r.RandfRange(0, Mathf.Tau)));
        var uv0 = new Vector2(r.RandiRange(0, 1), r.RandiRange(0, 1)) * 0.5f;
        var ton = r.RandfRange(0.55f, 1f);
        p.Z += r.RandfRange(-0.3f, 0.3f);
        foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (-1, -1), (1, 1), (1, -1) })
        {
            st.SetNormal((Vector3.Up * 0.8f + Vector3.Back * Mathf.Sign(p.Z)).Normalized());
            st.SetColor(new Color(ton, ton, ton));
            st.SetUV(uv0 + new Vector2((x + 1) * 0.25f, (1 - y) * 0.25f));
            st.AddVertex(p + b * new Vector3(x, y, 0) * (boy * 0.5f));
        }
    }
}
