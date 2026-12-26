// 3B karakter vitrini: kendi dünyası olan küçük bir sahnede karakter (sınıf, ırk, silah, takılı eşyalar), parmakla
// sağa sola çevrilir. Karakter/çanta penceresi (EquipDoll), karakter seçme ve oluşturma ekranları kullanır.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class KarakterVitrin : SubViewportContainer
{
    public CharacterView Karakter { get; }

    /// Yalnız yansımada görünen stüdyo ışığı (üst açık, ufuk parlak, alt koyu); bütün vitrinler paylaşır.
    static readonly Sky Yansima = new Sky
    {
        RadianceSize = Sky.RadianceSizeEnum.Size64, ProcessMode = Sky.ProcessModeEnum.Quality,
        SkyMaterial = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.62f, 0.68f, 0.78f), SkyHorizonColor = new Color(0.95f, 0.93f, 0.88f), SkyCurve = 0.25f,
            GroundHorizonColor = new Color(0.55f, 0.52f, 0.48f), GroundBottomColor = new Color(0.16f, 0.16f, 0.18f), GroundCurve = 0.15f,
            EnergyMultiplier = 1.8f,
        },
    };

    readonly Camera3D _kamera;
    float _yon;
    bool _surukleniyor;

    /// kaide: ayağının altında yuvarlak taş (seçme/oluşturma ekranları).
    public KarakterVitrin(bool kaide = false)
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Stop;
        var vp = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenParentVisible,
        };
        AddChild(vp);
        vp.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.78f, 0.8f, 0.86f), AmbientLightEnergy = 0.9f,
                TonemapMode = Godot.Environment.ToneMapper.Filmic,
                // Metal plakalar parlasın: arka plan boşken zırhlar yansıtacak bir şey bulamayıp kararıyordu.
                Sky = Yansima, ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            },
        });
        vp.AddChild(new DirectionalLight3D { LightEnergy = 1.25f, ShadowEnabled = false, RotationDegrees = new Vector3(-35, 25, 0) });
        vp.AddChild(new DirectionalLight3D
        {
            LightEnergy = 0.55f, LightColor = new Color(0.75f, 0.85f, 1f), ShadowEnabled = false, RotationDegrees = new Vector3(-20, 200, 0),
        });
        Karakter = new CharacterView { Name = "Vitrin" };
        vp.AddChild(Karakter);
        _kamera = new Camera3D { Fov = 30, Current = true };
        vp.AddChild(_kamera);
        Kadraj(4.6f, 0.98f);
        if (kaide)
        {
            Halka(vp, 0.95f, 0.10f, -0.05f, new Color(0.62f, 0.63f, 0.68f), false);
            Halka(vp, 1.02f, 0.03f, -0.045f, new Color(HudArt.Gold, 1f), true);
            Halka(vp, 1.25f, 0.14f, -0.17f, new Color(0.46f, 0.47f, 0.53f), false);
            Halka(vp, 1.29f, 0.03f, -0.235f, new Color(HudArt.Gold, 1f), true);
            // Ayağın altındaki yumuşak gölge: karakter taşın üstünde dursun, havada değil.
            vp.AddChild(new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(1.25f, 1.0f) }, Position = new Vector3(0, 0.004f, 0),
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoTexture = new GradientTexture2D
                    {
                        Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
                        Gradient = new Gradient { Offsets = new[] { 0f, 0.45f, 1f }, Colors = new[] { new Color(0, 0, 0, 0.72f), new Color(0, 0, 0, 0.4f), new Color(0, 0, 0, 0) } },
                    },
                },
            });
        }
        GuiInput += Girdi;
    }

    static void Halka(Node parent, float yaricap, float boy, float y, Color renk, bool isikli) => parent.AddChild(new MeshInstance3D
    {
        Mesh = new CylinderMesh { TopRadius = yaricap, BottomRadius = yaricap, Height = boy, RadialSegments = 48, Rings = 1 },
        // isikli: hafif parlayan altın çember; değilse kale duvarının taşı.
        MaterialOverride = isikli
            ? new StandardMaterial3D { AlbedoColor = renk, Metallic = 0.85f, Roughness = 0.3f, EmissionEnabled = true, Emission = renk, EmissionEnergyMultiplier = 0.35f }
            : new StandardMaterial3D
            {
                AlbedoColor = renk, AlbedoTexture = GD.Load<Texture2D>("res://Doga/Zemin/castle_wall_varriation.jpg"), Roughness = 0.85f,
                NormalEnabled = true, NormalTexture = GD.Load<Texture2D>("res://Doga/Zemin/castle_wall_varriation_nor.jpg"),
                Uv1Triplanar = true, Uv1Scale = Vector3.One * 0.9f,
            },
        Position = new Vector3(0, y, 0),
    });

    /// Kameranın karaktere uzaklığı ve baktığı yükseklik.
    public void Kadraj(float uzak, float bak) =>
        _kamera.Transform = new Transform3D(Basis.Identity, new Vector3(0, bak + 0.07f, uzak)).LookingAt(new Vector3(0, bak, 0), Vector3.Up);

    /// Kaideli sahnenin kadrajı. Dar alanda (tablet, 16:9'da orta sütun) kaidenin iki yanı kesilmesin diye kamera geri çekilir.
    public void KaideyiSigdir()
    {
        void Sigdir() => Kadraj(5.5f * Mathf.Max(1f, Size.Y / Mathf.Max(1f, Size.X)), 0.84f);
        Resized += Sigdir;
        Sigdir();
    }

    /// Kamerayı karakterin yüzüne yaklaştırır (YuzPortre): baş kemiği karenin ortasının biraz üstünde kalır.
    public void YuzeBak()
    {
        float bas = 1.62f;
        if (Karakter.BasKemigi() is { } b) bas = b.Y;
        var hedef = new Vector3(0, bas + 0.07f, 0);
        if (Karakter.BasKemigi() is { } k) (hedef.X, hedef.Z) = (k.X, k.Z);
        _kamera.Fov = 24;
        _kamera.Transform = new Transform3D(Basis.Identity, hedef + new Vector3(0, 0.03f, 1.06f)).LookingAt(hedef, Vector3.Up);
    }

    public void Goster(CharacterClass sinif, Faction irk, IEnumerable<EquippedItem> esyalar)
    {
        string silah = "";
        int arti = 0;
        if (esyalar != null)
            foreach (var e in esyalar)
                if (e.Slot == EquipSlot.EquipWeapon) (silah, arti) = (e.ItemId, e.Plus);
        Karakter.Setup(sinif, irk);
        Karakter.SetWeapon(silah, arti);
        Karakter.SetGear(esyalar);
        Karakter.SetDead(false);
    }

    /// Öne döndür (başka karakter seçilince).
    public void Duzelt(float yon = 0)
    {
        _yon = yon;
        Karakter.RotationDegrees = new Vector3(0, _yon, 0);
    }

    void Girdi(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb: _surukleniyor = mb.Pressed; break;
            case InputEventScreenTouch st: _surukleniyor = st.Pressed; break;
            case InputEventMouseMotion mm when _surukleniyor: Cevir(mm.Relative.X); break;
            case InputEventScreenDrag sd: Cevir(sd.Relative.X); break;
        }
    }

    void Cevir(float dx)
    {
        Duzelt(_yon + dx * 0.6f);
        AcceptEvent();
    }
}
