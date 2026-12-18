// Çiftlik yerleri: Yavuz'un Tripo köy süsleri (Doga/Bitki/Kit_Kuyu, Kit_TahtaCit, Kit_Fici, Kit_TasBank; tools/meshy/kizil_kaya.py)
// haritaya tek tek saçılmaz, kalenin çevresindeki çayırda küçük çiftlik avluları olarak durur: ortada taş kuyu, çevresinde
// yer yer kırık tahta çit, bir köşede fıçılar, kuyunun yanında taş bank. Yalnız Çayırlar'da (id 1), düz ve yürünen yerlerde;
// yol, geçit, kamp ve şehir (WorldBuilder.Blocked) dışında. Oyun kuralı değişmez (yalnız görüntü), sabit tohumla hep aynı yerde.
// Çizim Nature.cs ile aynı: bir model = tek MultiMesh.

using System.Collections.Generic;
using Godot;

public static class Homesteads
{
    public const int MapId = 1;
    const int Count = 7;

    // Modellerin en büyük boyu 1 (kizil_kaya.py): Kuyu 1×0,93×1 (genişlik), TahtaCit 1×0,6×0,18 (uzunluk, X boyunca),
    // Fici 0,82×1×0,82 (boy), TasBank 1×0,27×0,3 (uzunluk, X boyunca).
    const string Kuyu = "Kit_Kuyu", Cit = "Kit_TahtaCit", Fici = "Kit_Fici", Bank = "Kit_TasBank";

    public static void Build(Node3D parent, int mapId, Nature.Theme th, Rect2 area, ulong seed, TerrainMap terrain,
        System.Func<Vector2, bool> keepOut)
    {
        if (mapId != MapId || terrain == null || !terrain.Ready) return;
        var rnd = new RandomNumberGenerator { Seed = seed * 104729 + 31 };
        float ox = terrain.OffX;
        var items = new Dictionary<(string, int), List<Transform3D>>();   // (model, avlu): görünürlük mesafesi avlu başına ölçülsün
        var placed = new List<Vector2>();
        Merkezler.Clear();
        int made = 0;

        float Surf(Vector2 p) => terrain.SurfaceLocal(p.X - ox, p.Y);
        bool Flat(Vector2 p) => terrain.WalkableLocal(p.X - ox, p.Y) && !keepOut(p) && terrain.NormalLocal(p.X - ox, p.Y).Y > 0.96f;

        void Add(string model, Vector2 p, float s, float yaw, float sink = 0.04f)
        {
            if (!items.TryGetValue((model, made), out var list)) items[(model, made)] = list = new List<Transform3D>();
            // Yamaçta havada kalmasın: tabanın en alçak noktasına otur.
            float y = Surf(p);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.Pi / 2f + yaw;
                y = Mathf.Min(y, Surf(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * 0.45f));
            }
            list.Add(new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * s), new Vector3(p.X, y - s * sink, p.Y)));
        }

        for (int t = 0; t < 600 && made < Count; t++)
        {
            var c = new Vector2(rnd.RandfRange(area.Position.X + 40, area.End.X - 40), rnd.RandfRange(area.Position.Y + 40, area.End.Y - 40));
            bool ok = Flat(c);
            for (int k = 0; k < 8 && ok; k++)
            {
                float a = k * Mathf.Tau / 8f;
                ok = Flat(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 12f);
            }
            foreach (var q in placed) if (ok && c.DistanceSquaredTo(q) < 90f * 90f) ok = false;
            if (!ok) continue;
            placed.Add(c);
            Merkezler.Add(new Vector3(c.X, Surf(c), c.Y));

            float rot = rnd.RandfRange(0, Mathf.Tau);
            Vector2 Dir(float a) => new Vector2(Mathf.Cos(a + rot), Mathf.Sin(a + rot));
            Add(Kuyu, c, rnd.RandfRange(3.0f, 3.4f), rnd.RandfRange(0, Mathf.Tau), 0.02f);
            // Kuyunun yanında, ona dönük taş bank.
            var bp = c + Dir(0.6f) * 3.4f;
            Add(Bank, bp, 2.1f, -(0.6f + rot) + Mathf.Pi / 2f);
            // Çit: 8,5 m yarıçaplı avlunun kenarında 3 m'lik parçalar; giriş ve yer yer kırık kısımlar boş.
            float r = rnd.RandfRange(8f, 9.5f);
            int seg = Mathf.RoundToInt(Mathf.Tau * r / 3.0f);
            for (int i = 0; i < seg; i++)
            {
                if (i == 0 || i == 1 || rnd.Randf() < 0.18f) continue;   // kapı ve kırık yerler
                float a = (i + 0.5f) * Mathf.Tau / seg;
                var p = c + Dir(a) * r;
                if (!Flat(p)) continue;
                // Parçanın uzun ekseni (X) çembere teğet.
                Add(Cit, p, 3.0f * rnd.RandfRange(0.95f, 1.05f), -(a + rot) - Mathf.Pi / 2f + rnd.RandfRange(-0.06f, 0.06f));
            }
            // Fıçılar: avlunun bir köşesinde 2-4 tane öbek.
            var fc = c + Dir(Mathf.Pi + rnd.RandfRange(-0.5f, 0.5f)) * (r - 2.2f);
            int nf = rnd.RandiRange(2, 4);
            for (int i = 0; i < nf; i++)
                Add(Fici, fc + new Vector2(rnd.RandfRange(-1.1f, 1.1f), rnd.RandfRange(-1.1f, 1.1f)), rnd.RandfRange(1.0f, 1.2f), rnd.RandfRange(0, Mathf.Tau), 0.02f);
            made++;
        }

        var root = new Node3D { Name = "Ciftlikler" };
        parent.AddChild(root);
        foreach (var kv in items)
        {
            var (model, avlu) = kv.Key;
            var mesh = Nature.Model(model, th, null);
            if (mesh == null) continue;
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = kv.Value.Count };
            for (int i = 0; i < kv.Value.Count; i++) mm.SetInstanceTransform(i, kv.Value[i]);
            root.AddChild(new MultiMeshInstance3D
            {
                Name = model + "_" + avlu,
                Multimesh = mm,
                CastShadow = model == Kuyu ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = model == Kuyu ? 320f : 220f,
                VisibilityRangeEndMargin = 10f,
            });
        }
        GD.Print($"[Çiftlik] {parent.Name}: {made} avlu");
    }

    /// Geliştirici vitrini için: Build'in koyduğu avluların merkezleri (son kurulan harita).
    public static readonly List<Vector3> Merkezler = new();
}
