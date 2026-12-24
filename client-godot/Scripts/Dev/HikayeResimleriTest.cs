// Hikâye görselleri (DevAutomation), sunucusuz:
//   --kisi-portreleri [--kisi=ad,ad]    konuşma kutusunun portreleri (Arayuz/kisiler/<ad>.png), oyunun kendi modellerinden.
//                                       (Ejder'inki açılıştaki resminden kesilir: isle.py)
//   --yaratik-resimleri [--kisi=kod,kod] Yaratık Defteri'nin resimleri (Arayuz/yaratiklar/<kod>.jpg): bütün canavarlar, boydan.
//   --giris-kamera --hikaye-resimleri --rota-dosyasi=tools/hikaye-resimleri/noktalar.json [--rota=ad]
//                                       açılış ve sonun resimleri (Arayuz/hikaye/<ad>.jpg): oyun dünyasında kurulmuş sahneler.
// Çıkanları yerine koyan betik: tools/hikaye-resimleri/isle.py.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    /// model: "npc:<kod>", "canavar:<kod>" ya da "oyuncu:<sınıf>:<ırk>:<zırh>". bas: kadrajın ortası (boyun oranı), en: kadrajın
    /// boya oranı, aci: modelin dönüşü, arka: zeminin rengi, ton: modelin renk çarpanı (bölge tüccarları aynı modeli kullanır).
    sealed record Kisi(string Ad, string Model, float Bas, float En, float Aci, string Arka, string Ton = null, float Yan = 0);

    static readonly Kisi[] Kisiler =
    {
        new("kahya", "npc:kahya", 0.95f, 0.36f, 20, "#6b4a2a"),
        new("demirci", "npc:demirci", 0.95f, 0.36f, -20, "#7a3a1c"),
        new("hazinedar", "npc:hazinedar", 0.95f, 0.36f, 18, "#6d5a1e"),
        new("bankaci", "npc:bankaci", 0.95f, 0.36f, -18, "#2d4a5e"),
        new("tuccar", "npc:tuccar", 0.95f, 0.36f, 22, "#3f5a34"),
        new("tellal", "npc:tellal", 0.95f, 0.36f, -22, "#6a2f38"),
        new("pvp_tuccar", "npc:pvp_tuccar", 0.95f, 0.36f, 20, "#5a2626"),
        new("silvanus", "npc:tuccar", 0.95f, 0.36f, -28, "#1f4a2c", "#c4e0b4"),
        new("charon", "npc:hazinedar", 0.95f, 0.36f, -26, "#2c4a50", "#a8c4cc"),
        new("ptolemaios", "npc:bankaci", 0.95f, 0.36f, 28, "#8a5a30", "#f0c088"),
        new("vulcanus", "npc:demirci", 0.95f, 0.36f, 30, "#7a2408", "#dca890"),
        new("haydut_reisi", "canavar:haydut_reisi", 0.90f, 0.40f, 18, "#4a3a20"),
        new("goblin_krali", "canavar:goblin_krali", 0.84f, 0.50f, -18, "#2f4a1e"),
        new("sis_cadisi", "canavar:sis_cadisi", 0.90f, 0.42f, 18, "#2a4654"),
        new("ork_savas_beyi", "canavar:ork_savas_beyi", 0.90f, 0.46f, -18, "#6a3a1a"),
        new("lanetli_ustabasi", "canavar:lanetli_ustabasi", 0.90f, 0.46f, 18, "#50301c"),
        new("kor_lordu", "canavar:kor_lordu", 0.86f, 0.55f, -16, "#5a1c08"),
        new("kor_bekcisi", "canavar:kor_bekcisi", 0.86f, 0.55f, 16, "#3a2018"),
        new("aurelian", "oyuncu:1:1:altin", 0.95f, 0.34f, 20, "#7a5a20"),
    };

    static Node3D KisiModeli(Node3D yer, string model)
    {
        var p = model.Split(':');
        if (p[0] == "npc")
        {
            var n = new NpcView();
            yer.AddChild(n);
            n.Setup(p[1]);
            return n;
        }
        if (p[0] == "canavar")
        {
            var m = new MonsterView();
            yer.AddChild(m);
            m.Setup(GameDB.Monster(p[1]));
            return m;
        }
        var v = new CharacterView();
        yer.AddChild(v);
        v.Setup((CharacterClass)int.Parse(p[1]), (Faction)int.Parse(p[2]));
        v.DevAttachGear(EquipSlot.EquipArmor, v.LoadGear("zirh_" + p[3]), "zirh_" + p[3]);
        return v;
    }

    async Task KisiPortreleri()
    {
        await Wait(0.5);
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        string yalniz = null;
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--kisi=")) yalniz = a["--kisi=".Length..];
        GetViewport().Disable3D = true;   // yalnız portre çizilsin
        GameUI.Instance.Visible = false;
        var vp = new SubViewport
        {
            Size = new Vector2I(512, 512), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        GetTree().Root.AddChild(vp);
        foreach (var k in Kisiler)
        {
            if (yalniz != null && Array.IndexOf(yalniz.Split(','), k.Ad) < 0) continue;
            var sahne = new Node3D();
            vp.AddChild(sahne);
            var arka = new Color(k.Arka);
            sahne.AddChild(new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = arka * 0.5f, AmbientLightSource = Godot.Environment.AmbientSource.Color,
                    AmbientLightColor = arka.Lerp(Colors.White, 0.55f), AmbientLightEnergy = 0.55f, TonemapMode = Godot.Environment.ToneMapper.Filmic,
                },
            });
            // Önden sıcak ana ışık, arkadan kişinin renginde kenar ışığı.
            sahne.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-28, 38, 0), LightEnergy = 1.5f, LightColor = new Color(1f, 0.93f, 0.82f), ShadowEnabled = true });
            sahne.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-18, -150, 0), LightEnergy = 1.7f, LightColor = arka.Lerp(Colors.White, 0.35f) * 1.6f });
            var model = KisiModeli(sahne, k.Model);
            if (k.Ton != null) MonsterView.Tint(model, new Color(k.Ton));
            model.RotationDegrees = new Vector3(0, k.Aci, 0);
            await Wait(0.8);
            var kutu = GovdeKutusu(model);
            float boy = kutu.End.Y;
            var orta = new Vector3(kutu.GetCenter().X + k.Yan * boy, boy * k.Bas, kutu.GetCenter().Z);
            var cam = new Camera3D { Fov = 26 };
            sahne.AddChild(cam);
            float uzak = boy * k.En / 2 / Mathf.Tan(Mathf.DegToRad(13)) + kutu.Size.Z * 0.35f;
            cam.Position = orta + new Vector3(0, boy * 0.02f, uzak);
            cam.LookAt(orta);
            cam.Current = true;
            await Wait(0.4);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            vp.GetTexture().GetImage().SavePng($"{_out}/{k.Ad}.png");
            GD.Print($"[OTO-TEST] portre: {k.Ad} boy {boy:0.00}");
            sahne.Free();
        }
        GetTree().Quit();
    }

    /// Haritaya göre arka renk (MapDef.id; 0: dünya bossları ve yeri belli olmayanlar).
    static readonly Dictionary<int, string> YaratikArka = new()
    {
        [0] = "#5a3a1a", [1] = "#5f6b34", [2] = "#2c5236", [3] = "#33525a", [4] = "#8a5a30", [6] = "#5e2a16",
    };

    async Task YaratikResimleri()
    {
        await Wait(0.5);
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        string yalniz = null;
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--kisi=")) yalniz = a["--kisi=".Length..];
        GetViewport().Disable3D = true;
        GameUI.Instance.Visible = false;
        var vp = new SubViewport
        {
            Size = new Vector2I(900, 900), OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        GetTree().Root.AddChild(vp);
        foreach (var y in GameDB.Hikaye.Beasts)
        {
            if (yalniz != null && Array.IndexOf(yalniz.Split(','), y.Id) < 0) continue;
            int harita = 0;
            foreach (var m in GameDB.Maps)
                foreach (var s in m.Spawns) if (harita == 0 && s.MonsterId == y.Id) harita = m.Id;
            var arka = new Color(YaratikArka.GetValueOrDefault(harita, YaratikArka[0]));
            var sahne = new Node3D();
            vp.AddChild(sahne);
            sahne.AddChild(new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    AmbientLightSource = Godot.Environment.AmbientSource.Color,
                    AmbientLightColor = arka.Lerp(Colors.White, 0.6f), AmbientLightEnergy = 0.7f, TonemapMode = Godot.Environment.ToneMapper.Filmic,
                },
            });
            sahne.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-32, 38, 0), LightEnergy = 1.6f, LightColor = new Color(1f, 0.94f, 0.84f), ShadowEnabled = true });
            sahne.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-18, -150, 0), LightEnergy = 1.6f, LightColor = arka.Lerp(Colors.White, 0.4f) * 1.5f });
            var model = KisiModeli(sahne, "canavar:" + y.Id);
            model.RotationDegrees = new Vector3(0, y.Id.Contains("trol") ? -32 : 32, 0);   // kambur trolün yüzü öbür yandan görünür
            await Wait(0.7);
            var kutu = GovdeKutusu(model);
            var orta = kutu.GetCenter();
            float yari = Mathf.Max(kutu.Size.Y, Mathf.Max(kutu.Size.X, kutu.Size.Z * 0.6f)) * 0.5f * 1.9f;   // kemik kutusu gövdeden küçüktür; fazla boşluğu isle.py keser
            var cam = new Camera3D { Fov = 24 };
            sahne.AddChild(cam);
            float uzak = yari / Mathf.Tan(Mathf.DegToRad(12)) + kutu.Size.Z * 0.35f;
            cam.Position = orta + new Vector3(0, yari * 0.35f, uzak);
            cam.LookAt(orta);
            cam.Current = true;
            await Wait(0.3);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            vp.GetTexture().GetImage().SavePng($"{_out}/{arka.ToHtml(false)}_{y.Id}.png");
            GD.Print($"[OTO-TEST] yaratık: {y.Id} {kutu.Size}");
            sahne.Free();
        }
        GetTree().Quit();
    }

    /// Kemiklerin o anki yerinden gövde kutusu (animasyonlu modelde kaba kutu duruşu bilmez).
    static Aabb GovdeKutusu(Node3D n)
    {
        Aabb? k = null;
        foreach (var s in n.FindChildren("*", "Skeleton3D", true, false))
        {
            var sk = (Skeleton3D)s;
            for (int i = 0; i < sk.GetBoneCount(); i++)
            {
                var p = sk.GlobalTransform * sk.GetBoneGlobalPose(i).Origin;
                k = k == null ? new Aabb(p, Vector3.Zero) : k.Value.Expand(p);
            }
        }
        return k ?? new Aabb(Vector3.Zero, new Vector3(1, 1.8f, 1));
    }

    // ---------------- Açılış ve son ----------------

    /// Rotanın baktığı noktaya sahnenin oyuncularını koyar.
    static Node3D HikayeSahnesi(string ad, GirisKamerasi.Rota r)
    {
        var n = r.Noktalar[0];
        MapDef m = null;
        foreach (var h in GameDB.Maps) if (h.Id == r.Harita) m = h;
        Vector3 Yer(float x, float z) => new(m.Min.X + x, WorldBuilder.GroundHeight(m.Min.X + x, m.Min.Z + z), m.Min.Z + z);
        var kok = new Node3D { Name = "HikayeSahnesi" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(kok);
        var cam = Yer(n.Konum.X, n.Konum.Z);
        var bak = Yer(n.Bakis.X, n.Bakis.Z);
        var ileri = (bak - cam with { Y = bak.Y }).Normalized();
        var sag = ileri.Cross(Vector3.Up);
        float geri = Mathf.RadToDeg(Mathf.Atan2(-ileri.X, -ileri.Z));   // kameraya dönük
        Node3D Koy(string model, Vector3 yer, float aci, float olcek = 1)
        {
            var o = KisiModeli(kok, model);
            o.GlobalPosition = yer;
            o.RotationDegrees = new Vector3(0, geri + aci, 0);
            o.Scale = Vector3.One * olcek;
            return o;
        }
        Vector3 Zemin(Vector3 p) => p with { Y = WorldBuilder.GroundHeight(p.X, p.Z) };
        void Isik(Vector3 yer, Color renk, float guc, float menzil) =>
            kok.AddChild(new OmniLight3D { Position = yer, LightColor = renk, LightEnergy = guc, OmniRange = menzil });
        switch (ad)
        {
            case "ejder":
                Koy("canavar:kul_ejderi", bak, 28, 2.2f);
                Isik(bak + Vector3.Up * 5 - ileri * 9, new Color(1f, 0.45f, 0.15f), 6, 40);
                break;
            case "muhur":
                Koy("oyuncu:1:1:altin", Zemin(cam + ileri * 7 - sag * 1.5f), 176);
                Koy("oyuncu:3:2:mithril", Zemin(cam + ileri * 7 + sag * 1.5f), 184);
                kok.AddChild(new MuhurDiski { Position = bak + Vector3.Up * 8f, RotationDegrees = new Vector3(0, geri, 0) });
                Isik(bak + Vector3.Up * 8 - ileri * 5, new Color(1f, 0.8f, 0.4f), 8, 45);
                break;
            case "kul":
                var gelen = new (string, float, float, float)[]
                {
                    ("kor_sovalyesi", 11, 0.4f, 1.15f), ("kul_kurdu", 8, -3.4f, 1.1f), ("cehennem_tazisi", 9, 3.8f, 1.1f),
                    ("curuk_zombi", 14, -6.2f, 1.1f), ("kor_sovalyesi", 17, 6.8f, 1.1f), ("kul_kurdu", 16, 2.6f, 1),
                };
                foreach (var (kod, uzak, yan, olcek) in gelen) Koy("canavar:" + kod, Zemin(cam + ileri * uzak + sag * yan), -yan * 3, olcek);
                Isik(cam + ileri * 20 + Vector3.Up * 3, new Color(1f, 0.42f, 0.12f), 7, 30);
                Isik(cam + ileri * 3 + Vector3.Up * 3, new Color(1f, 0.6f, 0.35f), 1.2f, 14);
                break;
        }
        return kok;
    }

    async Task HikayeResmi(GirisKamerasi gk, GameUI ui, GirisKamerasi.Rota r)
    {
        ui.Visible = false;
        var kok = HikayeSahnesi(r.Ad, r);
        await Wait(3.0);
        await Shot(r.Ad);
        kok.Free();
        ui.Visible = true;
    }
}

/// Güneş Mührü'nün üç boyutlu hâli: sekiz altın dilim, ortada parlak taş (yalnız resim için).
public partial class MuhurDiski : Node3D
{
    public override void _Ready()
    {
        var altin = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.66f, 0.25f), Metallic = 0.7f, Roughness = 0.35f, EmissionEnabled = true, Emission = new Color(1f, 0.55f, 0.15f), EmissionEnergyMultiplier = 0.55f };
        var isik = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.9f, 0.6f), EmissionEnabled = true, Emission = new Color(1f, 0.82f, 0.45f), EmissionEnergyMultiplier = 3f };
        for (int i = 0; i < 8; i++)
        {
            AddChild(new MeshInstance3D { Mesh = Dilim(i, 2.2f, 5.6f, 0.05f, 0.9f), MaterialOverride = altin });
            AddChild(new MeshInstance3D { Mesh = Dilim(i, 3.0f, 4.9f, 0.24f, 1.05f), MaterialOverride = isik });
            // Güneşin ışınları.
            float a = Mathf.Tau * (i + 0.5f) / 8;
            AddChild(new MeshInstance3D
            {
                Mesh = new PrismMesh { Size = new Vector3(1.5f, 1.8f, 0.5f) }, MaterialOverride = altin,
                Position = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 6.7f, Rotation = new Vector3(0, 0, a - Mathf.Pi / 2),
            });
        }
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.5f, Height = 3f }, MaterialOverride = isik, Scale = new Vector3(1, 1, 0.45f) });
    }

    static ArrayMesh Dilim(int i, float ic, float dis, float pay, float kalin)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);
        float a0 = Mathf.Tau * i / 8 + pay, a1 = Mathf.Tau * (i + 1) / 8 - pay;
        const int N = 8;
        Vector3 P(float a, float r, float z) => new(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
        void Dort(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            foreach (var p in new[] { a, c, b, a, d, c }) st.AddVertex(p);
        }
        float h = kalin / 2;
        for (int k = 0; k < N; k++)
        {
            float x = Mathf.Lerp(a0, a1, (float)k / N), y = Mathf.Lerp(a0, a1, (float)(k + 1) / N);
            Dort(P(x, ic, h), P(x, dis, h), P(y, dis, h), P(y, ic, h));
            Dort(P(x, dis, h), P(x, dis, -h), P(y, dis, -h), P(y, dis, h));
            Dort(P(x, ic, -h), P(x, ic, h), P(y, ic, h), P(y, ic, -h));
        }
        Dort(P(a0, ic, -h), P(a0, dis, -h), P(a0, dis, h), P(a0, ic, h));
        Dort(P(a1, ic, h), P(a1, dis, h), P(a1, dis, -h), P(a1, ic, -h));
        st.GenerateNormals();
        return st.Commit();
    }
}
