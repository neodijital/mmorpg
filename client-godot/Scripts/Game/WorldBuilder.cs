// Dünya: gökyüzü, güneş, sis, bölgelerin arazisi (tepeler, dağlar, uçurumlar: Terrain.cs), zemin dokuları,
// ağaç/bitki/kayaları (Nature.cs, Doga/ klasörü) ve şehrin kalesi (Castle.cs, Kale/ klasörü).
// Hazır yükseklik haritası olan bir haritanın (Aurelia'nın adası) zemini formülden değil modelden gelir (Island.cs).
// Gerçek harita (glTF/tscn sahnesi) gelince res://Harita/harita.tscn olarak kaydet; bu sınıf onu yükler.
// Şehrin haritası (Çayırlar) 0..1024 (X ve Z); doğma noktası genel.yaml → sehir (adanın ortasında, dağın eteği).
// Diğer haritalar (bölgeler) sunucudan GameData ile gelir; dünyada X ekseninde yan yana dizilir
// ve her biri kendi temasıyla (Nature.Themes: dokular ve bitki çeşitleri) çizilir. Karakterin bulunduğu haritanın
// sis rengi yavaşça uygulanır.

using Godot;

public partial class WorldBuilder : Node3D
{
    /// Hazır bir harita sahnesi varsa (örn. "res://Harita/harita.tscn" veya .glb) buraya yaz.
    [Export] public string MapScenePath = "res://Harita/harita.tscn";

    public const float MapSize = 1024f;

    WorldEnvironment _env;
    Color _fogTarget;
    double _mapCheck;
    readonly System.Collections.Generic.HashSet<int> _built = new System.Collections.Generic.HashSet<int>();
    bool _prebuilt;

    public override void _Ready()
    {
        BuildEnvironment();

        if (ResourceLoader.Exists(MapScenePath))
        {
            var map = ResourceLoader.Load<PackedScene>(MapScenePath);
            AddChild(map.Instantiate());
            return;
        }
    }

    void BuildEnvironment()
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.35f, 0.55f, 0.85f),
            SkyHorizonColor = new Color(0.70f, 0.78f, 0.85f),
            GroundBottomColor = new Color(0.25f, 0.30f, 0.25f),
            GroundHorizonColor = new Color(0.62f, 0.70f, 0.72f),
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.45f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            FogEnabled = true,
            FogLightColor = new Color(0.55f, 0.63f, 0.72f),
            FogDensity = 0.0025f,
            FogSkyAffect = 0.3f,
        };
        _env = new WorldEnvironment { Environment = env };
        _fogTarget = env.FogLightColor;
        AddChild(_env);

        var sun = new DirectionalLight3D
        {
            Name = "Gunes",
            LightEnergy = 1.0f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 60f,
        };
        AddChild(sun);
        sun.RotationDegrees = new Vector3(-50, -30, 0);
        GraphicsQuality.Sun = sun;
        GraphicsQuality.ApplySun();
    }

    public override void _Process(double delta)
    {
        _mapCheck -= delta;
        if (_mapCheck <= 0)
        {
            _mapCheck = 0.5;
            if (GameDB.Ready)
            {
                foreach (var m in GameDB.Maps)
                {
                    if (m.Terrain != null) Terrain.Start(m);          // arka planda hesaplanır, bitince kurulur
                    else if (_built.Add(m.Id)) BuildMap(m, null);      // eski sunucu: düz zemin
                }
                var me = LocalPlayer.Instance;
                var cur = me != null ? GameDB.MapAt(me.Position.X, me.Position.Z) : null;
                if (cur != null && !string.IsNullOrEmpty(cur.FogColor))
                    _fogTarget = GameDB.ParseColor(cur.FogColor, _fogTarget);
            }
        }
        // Arazisi hesaplanan haritayı kur (karede bir tane: takılma olmasın).
        if (GameDB.Ready)
        {
            var t = Terrain.Poll();
            if (t != null)
                foreach (var m in GameDB.Maps)
                    if (m.Id == t.MapId && _built.Add(m.Id)) BuildMap(m, t);
        }
        if (_env != null)
        {
            var e = _env.Environment;
            e.FogLightColor = e.FogLightColor.Lerp(_fogTarget, 1f - Mathf.Exp(-2f * (float)delta));
        }
    }

    /// Bir bölge haritasının zemini (bölgeye özel dokular, yol) ve ağaç/bitki/kayaları (Nature.cs).
    void BuildMap(Mmo.Net.Proto.MapDef m, TerrainMap terrain)
    {
        var area = new Rect2(m.Min.X, m.Min.Z, m.Max.X - m.Min.X, m.Max.Z - m.Min.Z);
        var ground = GameDB.ParseColor(m.GroundColor, new Color(0.27f, 0.42f, 0.21f));
        var th = Nature.ThemeFor(m.Id, ground);
        Vector2? city = m.City != null && m.CityRadius > 0 ? new Vector2(m.City.X, m.City.Z) : (Vector2?)null;
        var gates = new System.Collections.Generic.List<Vector2>();
        foreach (var g in m.Gates) gates.Add(new Vector2(g.Pos.X, g.Pos.Z));
        Color? rock = string.IsNullOrEmpty(m.RockColor) ? null : GameDB.ParseColor(m.RockColor, new Color(0.5f, 0.5f, 0.52f));
        float castleHalf = m.Castle != null ? m.Castle.Half : 0f;
        var node = BuildZone("Harita" + m.Id, th, area, m.Density, (ulong)(1000 + m.Id), rock, city, m.CityRadius, gates, terrain, castleHalf);
        if (m.Castle != null && m.Castle.Half > 0) Castle.Build(node, m.Castle);
        // Sunucunun yaylalarına Meshy platosu (Plateaus.cs).
        Plateaus.Build(node, m.Id, terrain);
        // Şehirde fener direkleri (CityDecor.cs).
        if (city.HasValue)
            CityDecor.Build(node, city.Value, Mathf.Max(12f, m.CityRadius * 0.4f), th.PathWidth,
                NetworkManager.Instance?.Client?.Data?.City, m.Castle, gates);
        // Pazar meydanı (şehrin bulunduğu haritada).
        var cityDef = NetworkManager.Instance?.Client?.Data?.City;
        if (cityDef?.BazaarCenter != null && cityDef.BazaarCenter.X >= m.Min.X && cityDef.BazaarCenter.X <= m.Max.X
            && cityDef.BazaarCenter.Z >= m.Min.Z && cityDef.BazaarCenter.Z <= m.Max.Z)
            Bazaar.Build(node, cityDef);
    }

    Node3D BuildZone(string name, Nature.Theme th, Rect2 area, float density, ulong seed, Color? rock,
        Vector2? city, float cityRadius, System.Collections.Generic.List<Vector2> gates, TerrainMap terrain, float castleHalf)
    {
        var node = new Node3D { Name = name };
        AddChild(node);
        float plazaR = city.HasValue ? Mathf.Max(12f, cityRadius * 0.4f) : 0f;
        var groundMat = Nature.GroundMaterial(th, area, city, plazaR, city.HasValue);
        // Hazır modelli harita (Meshy adası, Island.cs): zemin modelin kendisi, şehrin içi kendi döşemesiyle.
        if (terrain != null && terrain.HasHeightmap) Island.Build(node, terrain, groundMat, city, castleHalf);
        else if (terrain != null) terrain.BuildMeshes(node, groundMat);
        else
            node.AddChild(new MeshInstance3D
            {
                Name = "Zemin",
                Mesh = new PlaneMesh { Size = area.Size + new Vector2(40, 40) },
                MaterialOverride = groundMat,
                Position = new Vector3(area.GetCenter().X, 0, area.GetCenter().Y),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

        var center = city ?? area.GetCenter();
        float pathClear = th.PathWidth * 0.5f + 5f;
        var entry = new Vector2(area.GetCenter().X, area.Position.Y + 70);
        // Şehrin çevresinde, yolların arasında korular.
        System.Collections.Generic.List<Vector2> rings = null;
        if (city.HasValue)
        {
            rings = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < 12; i++)
            {
                float ang = Mathf.Pi / 4 + i * Mathf.Tau / 12, rad = 75f + (i % 3) * 25f;
                rings.Add(city.Value + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad);
            }
        }
        Nature.Scatter(node, th, area, density, seed, rock, (p, d) =>
        {
            // Yollar (şehirde dört yöne, bölgelerde güneyden kuzeye) ve geçitler açık kalsın.
            if (Mathf.Abs(p.X - center.X) < pathClear) return true;
            if (city.HasValue && Mathf.Abs(p.Y - center.Y) < pathClear) return true;
            foreach (var g in gates) if (p.DistanceSquaredTo(g) < 12f * 12f) return true;
            if (!city.HasValue && p.DistanceSquaredTo(entry) < 18f * 18f) return true;
            if (city.HasValue)
            {
                float dc = p.DistanceTo(city.Value);
                if (dc < plazaR + 3f) return true;                 // meydan
                if (dc < cityRadius + 4f && !d.Small) return true; // şehirde sadece çiçek/ot
            }
            // Dik yamaçta ve uçurumda ağaç/çalı olmaz (kayalar olabilir).
            if (terrain != null && !terrain.WalkableLocal(p.X - area.Position.X, p.Y) && !d.Rock) return true;
            return false;
        }, rings, terrain);
        return node;
    }

    /// Zemin yüksekliği (Terrain.cs: arazinin görünen yüzeyi; hazır değilse 0).
    public static float GroundHeight(float x, float z) => Terrain.Height(x, z);
}
