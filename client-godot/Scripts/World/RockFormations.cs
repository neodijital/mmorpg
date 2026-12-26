// Kızıl Kanyon'un kaya oluşumları: Meshy kumtaşı modelleri (Doga/Bitki/Kit_Kizil*, tools/meshy/kizil_kaya.py) haritaya
// rastgele değil, doğada olacağı yerlere kümeler halinde konur:
//   - yaylaların (düz tepeli kayalık platolar) uçurum kenarına aşınmış sütunlar ve kemerler, diplerine düşmüş kayalar,
//   - iç dağların eteğine sütun ve dikili taş öbekleri,
//   - kanyon duvarlarının (kenar dağları) dibine sıra sıra sütunlar, sivri kuleler ve yıkıntı,
//   - açık düzlükte seyrek kule öbekleri (eskiden rastgele saçılan büyük "kaya kütleleri"nin yerine) ve
//     küçük "taş bahçeleri" (birkaç kaya + bir dikili taş).
// Büyük parçalar çoğunlukla yürünemeyen yerlere (uçurum dibi, yamaç eteği) konur; dik yamacın ortasına konmaz.
// Oyun kuralı değişmez (yürünebilirlik sunucunun arazisinden gelir). Her açılışta aynı yerlere (sabit tohum).
// Çizim Nature.cs ile aynı: bir model + bir parça (Hucre) = tek MultiMesh.

using System.Collections.Generic;
using Godot;

public static class RockFormations
{
    const int KindMountain = 1, KindPlateau = 2; // TerrainFeature.kind: 0 tepe, 1 dağ, 2 yayla, 3 çukur

    // Modellerin en büyük boyu 1 m (kizil_kaya.py); oranları: Kule 0,95×1×0,87 (boy 1), Sivri 0,42×1×0,38 (boy 1),
    // KuleAlcak 1×0,49×0,77 (genişlik 1), Dikili 0,31×1×0,29 (boy 1), Kaya 1×0,75×1, KayaYassi 1×0,3×0,88, Kayrak 1×0,31×0,29.
    const string Kule = "Kit_KizilKule", Sivri = "Kit_KizilSivri", Kemer = "Kit_KizilKuleAlcak", Dikili = "Kit_KizilDikili";
    const string Kaya = "Kit_KizilKaya", Yassi = "Kit_KizilKayaYassi", Kayrak = "Kit_KizilKayrak";

    /// Kaya oluşumları yalnız Kızıl Kanyon'da (aynı temayı kullanan Er Meydanı gibi etkinlik haritalarında değil).
    public const int CanyonMapId = 4;

    /// Parçanın kenarı (m). Parça tek çizimdir: ya hepsi çizilir ya hiçbiri, ayrıntısı da en yakın köşesine göre seçilir.
    /// 256 m iken arkadaki ve uzaktaki kayalar da en ayrıntılı halleriyle çiziliyordu.
    const float Hucre = 165f;

    public static void Build(Node3D parent, int mapId, Nature.Theme th, Rect2 area, ulong seed, TerrainMap terrain,
        System.Func<Vector2, bool> keepOut)
    {
        if (mapId != CanyonMapId || th.Key != "kanyon" || terrain == null || !terrain.Ready) return;
        var rnd = new RandomNumberGenerator { Seed = seed * 7919 + 17 };
        float ox = terrain.OffX;
        // Kanyonun tabanı: dağların tepesindeki düzlükler "yürünen yer" sayılıp oraya sütun konmasın diye.
        float floorY = terrain.SurfaceLocal(area.Size.X * 0.5f, area.Position.Y + area.Size.Y * 0.5f);
        int cols = Mathf.CeilToInt(area.Size.X / Hucre), rows = Mathf.CeilToInt(area.Size.Y / Hucre);
        var buckets = new Dictionary<(string, int), List<(Transform3D, Color)>>();
        var placedBig = new List<Vector3>(); // (x, z, yarıçap): büyük parçalar iç içe geçmesin
        int nBig = 0, nSmall = 0;

        bool Walk(Vector2 p) => terrain.WalkableLocal(p.X - ox, p.Y);
        float Surf(Vector2 p) => terrain.SurfaceLocal(p.X - ox, p.Y);
        bool Inside(Vector2 p, float m) =>
            p.X > area.Position.X + m && p.X < area.End.X - m && p.Y > area.Position.Y + m && p.Y < area.End.Y - m;

        // En alçak köşeye oturt (yamaçta havada kalmasın); sink: boyun ne kadarı gömülsün.
        float Ground(Vector2 p, float r)
        {
            float y = Surf(p);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.Tau / 6f;
                y = Mathf.Min(y, Surf(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r));
            }
            return y;
        }

        // Nehrin içinde ya da hemen kıyısında mı (suyun ortasında kaya durmasın).
        bool Islak(Vector2 p, float r)
        {
            if (terrain.Sivi(p.X - ox, p.Y)) return true;
            for (int k = 0; k < 6; k++)
                if (terrain.Sivi(p.X - ox + Mathf.Cos(k * Mathf.Tau / 6f) * r, p.Y + Mathf.Sin(k * Mathf.Tau / 6f) * r)) return true;
            return false;
        }

        bool Free(Vector2 p, float r)
        {
            foreach (var q in placedBig)
                if (p.DistanceSquaredTo(new Vector2(q.X, q.Y)) < (r + q.Z) * (r + q.Z) * 0.9f) return false;
            return true;
        }

        void Add(string model, Vector2 p, float s, float yaw, float y, Vector3? stretch = null, Basis? tilt = null)
        {
            var basis = new Basis(Vector3.Up, yaw).Scaled(stretch.HasValue ? stretch.Value * s : new Vector3(s, s, s));
            if (tilt.HasValue) basis = tilt.Value * basis;
            int cell = Mathf.Clamp((int)((p.X - area.Position.X) / Hucre), 0, cols - 1)
                       + Mathf.Clamp((int)((p.Y - area.Position.Y) / Hucre), 0, rows - 1) * cols;
            float v = rnd.RandfRange(0.86f, 1.10f);
            var tint = new Color(v * rnd.RandfRange(0.97f, 1.05f), v, v * rnd.RandfRange(0.93f, 1.01f));
            if (!buckets.TryGetValue((model, cell), out var list)) buckets[(model, cell)] = list = new List<(Transform3D, Color)>();
            list.Add((new Transform3D(basis, new Vector3(p.X, y, p.Y)), tint));
        }

        // Büyük parça (sütun, kule, kemer, dikili taş): yalnız yürünemeyen yere. cliff: yaylanın uçurum dibi (dik olabilir);
        // değilse dik yamaca konmaz (dağın ortasına yapışmış gibi durmasın), yamacın eteğinde durur.
        // open: açık düzlükteki kule öbekleri (yürünen yerde; eskiden rastgele saçılan "kaya kütleleri"nin yerine).
        bool Big(string model, Vector2 p, float height, bool cliff = false, bool open = false)
        {
            if (!Inside(p, 10) || keepOut(p) || Islak(p, height * 0.5f)) return false;
            if (Walk(p) && !open) return false;
            if (!cliff && !open && terrain.NormalLocal(p.X - ox, p.Y).Y < 0.78f) return false;
            // Oranlar: modelin taban yarıçapı (boy 1'e göre) → yürünen yere taşmasın diye yarıçapın yarısı kontrol edilir.
            float foot = model switch { Kule => 0.48f, Kemer => 0.5f, Sivri => 0.21f, _ => 0.16f } * height;
            float s = model == Kemer ? height / 0.49f : height;
            if (model == Kemer) foot = 0.5f * s;
            if (!Free(p, foot)) return false;
            if (!cliff && !open)
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.Pi / 2f + 0.4f;
                    if (Walk(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * foot * 0.5f)) return false;
                }
            float y = Ground(p, foot * 0.7f) - height * 0.06f;
            // Hafif eğiklik: doğal dursun (dikili taş daha eğik).
            float lean = model == Dikili ? 0.16f : 0.05f;
            var tilt = new Basis(new Vector3(rnd.RandfRange(-1, 1), 0, rnd.RandfRange(-1, 1)).Normalized(), rnd.RandfRange(0, lean));
            // Aynı modelin farklı görünmesi için hafif en/boy oynaması.
            var st = new Vector3(rnd.RandfRange(0.85f, 1.2f), rnd.RandfRange(0.9f, 1.1f), rnd.RandfRange(0.85f, 1.2f));
            Add(model, p, s, rnd.RandfRange(0, Mathf.Tau), y, st, tilt);
            placedBig.Add(new Vector3(p.X, p.Y, foot));
            nBig++;
            return true;
        }

        // Küçük parça (kaya, yassı kaya, kayrak): her yere (yol ve geçit hariç), yamaca göre eğilir.
        bool Small(Vector2 p, float size)
        {
            if (!Inside(p, 8) || keepOut(p)) return false;
            if (Walk(p) && size > 3.6f) size = 3.6f; // yürünen yerde içinden geçilecek kadar büyük olmasın
            float r = rnd.Randf();
            string model = r < 0.45f ? Kaya : r < 0.75f ? Yassi : Kayrak;
            if (model == Kayrak && !Walk(p)) model = Kaya; // dik yamaçta kayrak tahta gibi dikilir
            var n = terrain.NormalLocal(p.X - ox, p.Y);
            var tilt = new Basis(new Quaternion(Vector3.Up, n));
            if (model == Kayrak)
            {
                // Kayrak bazen yamaca yaslanmış durur.
                tilt *= new Basis(Vector3.Forward, rnd.RandfRange(-0.35f, 0.35f));
            }
            float y = Ground(p, Mathf.Min(size * 0.4f, 2.5f)) - size * 0.05f;
            var st = new Vector3(rnd.RandfRange(0.85f, 1.15f), rnd.RandfRange(0.8f, 1.2f), rnd.RandfRange(0.85f, 1.15f));
            Add(model, p, size, rnd.RandfRange(0, Mathf.Tau), y, st, tilt);
            nSmall++;
            return true;
        }

        string PillarModel()
        {
            float r = rnd.Randf();
            return r < 0.42f ? Kule : r < 0.78f ? Sivri : Kemer;
        }

        Vector2 Around(Vector2 c, float r0, float r1, out float ang)
        {
            ang = rnd.RandfRange(0, Mathf.Tau);
            return c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rnd.RandfRange(r0, r1);
        }

        // 1) Yaylalar: uçurum kenarına aşınmış sütunlar ve kemerler, diplerine düşmüş kayalar.
        foreach (var f in terrain.Def.Features)
        {
            var c = new Vector2(ox + f.X, f.Z);
            if (f.Kind == KindPlateau && f.R >= 8f)
            {
                float top = Surf(c), lo = top;
                for (int s = 0; s < 12; s++)
                {
                    float a = s * Mathf.Tau / 12f;
                    lo = Mathf.Min(lo, Surf(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (f.R * 1.2f + 2f)));
                }
                float h = Mathf.Clamp(top - lo, 6f, 40f);
                int want = Mathf.Clamp(2 + (int)(f.R / 9f), 2, 6), got = 0;
                for (int t = 0; t < want * 8 && got < want; t++)
                {
                    var p = Around(c, f.R * 1.0f, f.R * 1.3f, out _);
                    // Uçurumun dibine yaslı: birkaç metre içinde yürünemeyen yer olsun.
                    bool hug = !Walk(p);
                    for (int k = 0; k < 6 && !hug; k++)
                    {
                        float a = k * Mathf.Tau / 6f;
                        hug = !Walk(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5f);
                    }
                    if (!hug) continue;
                    string m = PillarModel();
                    float hh = h * (m == Kemer ? rnd.RandfRange(0.35f, 0.6f) : rnd.RandfRange(0.55f, 1.15f));
                    if (Big(m, p, hh, true))
                    {
                        got++;
                        // Sütunun dibinde bir iki kaya.
                        for (int k = 0; k < 2; k++) Small(Around(p, hh * 0.25f, hh * 0.45f, out _), rnd.RandfRange(1.2f, 2.8f));
                    }
                }
                // Yaylanın eteğinde dağınık yıkıntı.
                int deb = Mathf.Clamp((int)(f.R / 4f), 3, 9);
                for (int k = 0; k < deb; k++) Small(Around(c, f.R * 1.12f, f.R * 1.5f, out _), rnd.RandfRange(1.4f, 3.6f));
            }
            else if (f.Kind == KindMountain && f.R >= 10f)
            {
                // 2) İç dağların eteğinde sütun ve dikili taş öbekleri.
                int groups = Mathf.Clamp((int)(f.R / 14f), 1, 4);
                for (int g = 0; g < groups; g++)
                {
                    var gc = Around(c, f.R * 0.55f, f.R * 0.85f, out _);
                    int k = rnd.RandiRange(2, 4);
                    for (int i = 0; i < k * 4 && k > 0; i++)
                    {
                        var p = Around(gc, 0, 9f, out _);
                        string m = rnd.Randf() < 0.3f ? Dikili : PillarModel();
                        float hh = m == Dikili ? rnd.RandfRange(5f, 9f) : m == Kemer ? rnd.RandfRange(5f, 8f) : rnd.RandfRange(9f, 18f);
                        if (Big(m, p, hh)) k--;
                    }
                    for (int i = 0; i < 4; i++) Small(Around(gc, 4f, 14f, out _), rnd.RandfRange(1.4f, 4f));
                }
            }
        }

        // 3) Kanyon duvarlarının dibi: yürünemeyen ama birkaç metre ötesi yürünen yerler (yamaç eteği), öbek öbek.
        {
            int groups = (int)(area.Size.X * area.Size.Y / 9000f), made = 0;
            for (int t = 0; t < groups * 30 && made < groups; t++)
            {
                var p = new Vector2(area.Position.X + rnd.RandfRange(12, area.Size.X - 12), area.Position.Y + rnd.RandfRange(12, area.Size.Y - 12));
                if (Walk(p)) continue;
                // Yakında yürünen yer var mı (8-14 m)? Yoksa dağın içi; orası görünmez.
                Vector2 open = Vector2.Zero;
                bool near = false;
                for (int k = 0; k < 8 && !near; k++)
                {
                    float a = k * Mathf.Tau / 8f;
                    var q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 11f;
                    if (Walk(q) && Surf(q) < floorY + 12f) { near = true; open = q; }
                }
                if (!near) continue;
                int k2 = rnd.RandiRange(1, 3), ok = 0;
                var back = (p - open).Normalized(); // duvara doğru
                for (int i = 0; i < k2 * 4 && ok < k2; i++)
                {
                    var q = p + back * rnd.RandfRange(-4f, 6f) + back.Orthogonal() * rnd.RandfRange(-14f, 14f);
                    float r = rnd.Randf();
                    string m = r < 0.2f ? Dikili : PillarModel();
                    float hh = m == Dikili ? rnd.RandfRange(4.5f, 8f) : m == Kemer ? rnd.RandfRange(4f, 9f) : rnd.RandfRange(8f, 20f);
                    if (Surf(q) - Surf(open) > hh * 0.3f) continue; // yamacın yukarısında değil, eteğinde
                    if (Big(m, q, hh, true)) ok++;
                }
                if (ok == 0) continue;
                made++;
                for (int i = 0; i < 3; i++) Small(p + (open - p) * rnd.RandfRange(0.2f, 0.7f) + back.Orthogonal() * rnd.RandfRange(-12f, 12f),
                    rnd.RandfRange(1.2f, 3.2f));
            }
        }

        // 4) Açık düzlükte kule öbekleri: 2-4 sütun/sivri kule bir arada, diplerinde kayalar (yoldan uzak).
        {
            int groups = (int)(area.Size.X * area.Size.Y / 75000f), made = 0;
            for (int t = 0; t < groups * 30 && made < groups; t++)
            {
                var c = new Vector2(area.Position.X + rnd.RandfRange(40, area.Size.X - 40), area.Position.Y + rnd.RandfRange(40, area.Size.Y - 40));
                if (!Walk(c) || keepOut(c) || !Free(c, 30f) || Surf(c) > floorY + 12f) continue;
                if (terrain.NormalLocal(c.X - ox, c.Y).Y < 0.9f) continue;
                int k = rnd.RandiRange(2, 4), ok = 0;
                for (int i = 0; i < k * 5 && ok < k; i++)
                {
                    var q = Around(c, 0, 11f, out _);
                    string m = rnd.Randf() < 0.5f ? Sivri : (rnd.Randf() < 0.7f ? Kule : Kemer);
                    float hh = m == Kemer ? rnd.RandfRange(4f, 7f) : rnd.RandfRange(7f, 15f);
                    if (Big(m, q, hh, false, true)) ok++;
                }
                if (ok == 0) continue;
                made++;
                for (int i = 0; i < 5; i++) Small(Around(c, 5f, 16f, out _), rnd.RandfRange(1.0f, 2.8f));
            }
        }

        // 5) Açık düzlükte taş bahçeleri: birkaç kaya ve bir dikili taş (dikili taş yürünen yerde ince ve alçak).
        {
            int gardens = (int)(area.Size.X * area.Size.Y / 40000f), made = 0;
            for (int t = 0; t < gardens * 20 && made < gardens; t++)
            {
                var c = new Vector2(area.Position.X + rnd.RandfRange(30, area.Size.X - 30), area.Position.Y + rnd.RandfRange(30, area.Size.Y - 30));
                if (!Walk(c) || keepOut(c) || !Free(c, 12f) || Surf(c) > floorY + 12f) continue;
                made++;
                int k = rnd.RandiRange(3, 6);
                for (int i = 0; i < k; i++) Small(Around(c, 1.5f, 7f, out _), rnd.RandfRange(1.0f, 3.0f));
                if (rnd.Randf() < 0.6f)
                {
                    float hh = rnd.RandfRange(3.0f, 4.5f);
                    var tilt = new Basis(new Vector3(rnd.RandfRange(-1, 1), 0, rnd.RandfRange(-1, 1)).Normalized(), rnd.RandfRange(0.05f, 0.2f));
                    Add(Dikili, c, hh, rnd.RandfRange(0, Mathf.Tau), Ground(c, 0.6f) - 0.3f, null, tilt);
                }
                placedBig.Add(new Vector3(c.X, c.Y, 8f));
            }
        }

        var root = new Node3D { Name = "KayaOlusumlari" };
        parent.AddChild(root);
        foreach (var kv in buckets)
        {
            var mesh = Nature.Model(kv.Key.Item1, th, null);
            if (mesh == null) continue;
            var items = kv.Value;
            bool big = kv.Key.Item1 == Kule || kv.Key.Item1 == Sivri || kv.Key.Item1 == Kemer || kv.Key.Item1 == Dikili;
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = mesh,
                InstanceCount = items.Count,
            };
            for (int i = 0; i < items.Count; i++)
            {
                mm.SetInstanceTransform(i, items[i].Item1);
                mm.SetInstanceColor(i, items[i].Item2);
            }
            var mmi = new MultiMeshInstance3D
            {
                Name = kv.Key.Item1 + "_" + kv.Key.Item2,
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
                VisibilityRangeEnd = big ? 450f : 280f,
                VisibilityRangeEndMargin = 10f,
            };
            KameraEngel.Izle(mmi);
            GolgeVekili.Kur(mmi);
            root.AddChild(mmi);
        }
        GD.Print($"[Kaya] {parent.Name} ({th.Key}): {nBig} büyük oluşum, {nSmall} kaya, {buckets.Count} çizim grubu");
    }
}
