// Kül Dağları'nın yanardağı: haritanın kuzeyinde, oyuncunun gidemediği yerde duran, her yerden görünen dağ. Kesik tepesinden
// ve oluklarından az az lav sızar, üstünde duman tüter. Yalnız görüntü: arazi, yürünen yer ve sunucu bunu bilmez.
//   - Tek örgü (dağ, ~5 bin üçgen) ve tek dörtgen (duman); doku yok, gölge yok (Stil/yanardag.gdshader, yanardag_duman.gdshader).
//   - Kamera 1200 m görür, dağ daha uzakta: gölgelendirici köşeleri aynı bakış çizgisinde yakına çeker, görüntü değişmez.
//   - Yalnız oyuncu bu haritadayken görünür (haritalar dünyada yan yana durur).

using Godot;

public partial class Yanardag : Node3D
{
    public const int MapId = 6;
    const float Yukseklik = 420f, Yaricap = 560f, Krater = 0.15f;   // Krater: tepedeki ağzın yarıçapı (Yaricap payı)
    static readonly Vector2 Yer = new(800f, 1850f);                 // haritanın kendi koordinatı

    double _bekle;

    public static void Kur(Node3D parent, TerrainMap t)
    {
        var d = new Yanardag { Name = "Yanardag", Position = new Vector3(t.OffX + Yer.X, -6f, Yer.Y) };
        parent.AddChild(d);
        var alan = new Aabb(new Vector3(-2200, -200, -2600), new Vector3(4400, 1400, 3600));   // uzak diye elenmesin
        d.AddChild(new MeshInstance3D
        {
            Name = "Dag", Mesh = Orgu(), CustomAabb = alan, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/yanardag.gdshader") },
        });
        d.AddChild(new MeshInstance3D
        {
            Name = "Duman", Mesh = new QuadMesh { Size = new Vector2(900, 620) }, CustomAabb = alan,
            Position = new Vector3(0, Yukseklik * 0.78f + 310f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/yanardag_duman.gdshader") },
        });
    }

    public override void _Process(double delta)
    {
        _bekle -= delta;
        if (_bekle > 0) return;
        _bekle = 0.5;
        var kam = GetViewport().GetCamera3D();
        if (kam != null && GameDB.Ready) Visible = GameDB.MapAt(kam.GlobalPosition.X, kam.GlobalPosition.Z)?.Id == MapId;
    }

    static float Sirt(float x, float y)
    {
        // Açı 0 ile 2π birleşsin diye gürültü çemberin üstünde okunur (Nature.NoiseAt döşenir, dikiş kalmaz).
        return 1f - Mathf.Abs(2f * Nature.NoiseAt(new Vector2(x, y), 1f, 0.37f) - 1f);
    }

    static ArrayMesh Orgu()
    {
        const int Dilim = 128, Halka = 20;
        var v = new Vector3[(Dilim + 1) * (Halka + 1)];
        var renk = new Color[v.Length];   // r: oluk (0 dip, 1 sırt), g: ağzın içi, b: tepeye yakınlık
        for (int h = 0; h <= Halka; h++)
            for (int i = 0; i <= Dilim; i++)
            {
                float t = h / (float)Halka;                     // 0: ağzın dibi, 1: etek
                float r = t < 0.1f ? Krater * t / 0.1f : Mathf.Lerp(Krater, 1f, Mathf.Pow((t - 0.1f) / 0.9f, 1.25f));
                float aci = (i % Dilim) / (float)Dilim * Mathf.Tau;
                var yon = new Vector2(Mathf.Cos(aci), Mathf.Sin(aci));
                float s = 0.6f * Sirt(yon.X * 0.030f + r * 0.012f, yon.Y * 0.030f) + 0.4f * Sirt(yon.X * 0.075f, yon.Y * 0.075f + r * 0.02f);
                float dis = Mathf.Clamp((r - Krater) / (1f - Krater), 0f, 1f);
                float y = Yukseklik * Mathf.Pow(1f - dis, 1.75f) * 0.86f;
                y += (s - 0.6f) * 130f * Mathf.SmoothStep(0f, 0.25f, dis) * (1f - 0.7f * dis);      // sırtlar ve oluklar
                y += (s - 0.6f) * 60f * (1f - Mathf.SmoothStep(0f, 0.2f, dis));                       // ağzın kırık kenarı
                bool ic = t < 0.1f;
                if (ic) y -= Yukseklik * 0.22f * (1f - r / Krater);
                int k = h * (Dilim + 1) + i;
                v[k] = new Vector3(yon.X * r * Yaricap, y, yon.Y * r * Yaricap);
                renk[k] = new Color(Mathf.Clamp((s - 0.35f) / 0.5f, 0f, 1f), ic ? 1f : 0f, 1f - dis);
            }
        var idx = new int[Dilim * Halka * 6];
        int n = 0;
        for (int h = 0; h < Halka; h++)
            for (int i = 0; i < Dilim; i++)
            {
                int a = h * (Dilim + 1) + i, b = a + 1, c = a + Dilim + 1, e = c + 1;
                idx[n++] = a; idx[n++] = b; idx[n++] = c;
                idx[n++] = b; idx[n++] = e; idx[n++] = c;
            }
        var normal = new Vector3[v.Length];
        for (int k = 0; k < idx.Length; k += 3)
        {
            var nr = (v[idx[k + 2]] - v[idx[k]]).Cross(v[idx[k + 1]] - v[idx[k]]);
            if (nr.Y < 0) nr = -nr;
            for (int m = 0; m < 3; m++) normal[idx[k + m]] += nr;
        }
        for (int h = 0; h <= Halka; h++)   // dikişin iki ucu aynı normal
        {
            int a = h * (Dilim + 1), b = a + Dilim;
            normal[a] = normal[b] = normal[a] + normal[b];
        }
        for (int k = 0; k < normal.Length; k++) normal[k] = normal[k].Normalized();
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v;
        arr[(int)Mesh.ArrayType.Normal] = normal;
        arr[(int)Mesh.ArrayType.Color] = renk;
        arr[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        return mesh;
    }
}
