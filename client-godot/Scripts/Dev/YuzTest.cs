// Sekiz karakterin yüzü yakından (sunucusuz): --oto-test --yuzler [--zirh=mithril|valor|...]
//   Üst sıra insan, alt sıra elf: Savaşçı, Çevik, Büyücü, Sağlıkçı. Önden, 40° ve 90° yandan, arkadan (zırhta kalan eski saç tutamı saçla aynı renk mi), bir de oyundaki uzaklıktan.
//   Yüzler birbirinden ayırt ediliyor mu diye bakılır (Yavuz, 25.12.2026). Yüzleri yapan araç: tools/meshy/yuz_yap.py.

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task YuzTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        string zirh = "";
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--zirh=")) zirh = a["--zirh=".Length..];

        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        var katman = new CanvasLayer { Layer = 50 };
        GetTree().Root.AddChild(katman);
        var izgara = new GridContainer { Columns = 4 };
        izgara.AddThemeConstantOverride("h_separation", 0);
        izgara.AddThemeConstantOverride("v_separation", 0);
        katman.AddChild(izgara);
        var ekran = GetViewport().GetVisibleRect().Size;
        var hucre = new Vector2I((int)ekran.X / 4, (int)ekran.Y / 2);

        var siniflar = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
        var hepsi = new List<(CharacterView v, Camera3D cam)>();
        foreach (var irk in new[] { Faction.First, Faction.Second })
            foreach (var sinif in siniflar)
            {
                var v = new CharacterView { Position = new Vector3(hepsi.Count * 6f, 0, 0) };
                sahne.AddChild(v);
                v.Setup(sinif, irk);
                if (zirh != "") v.DevAttachGear(EquipSlot.EquipArmor, v.LoadGear("zirh_" + zirh), "zirh_" + zirh);
                var kap = new SubViewportContainer { CustomMinimumSize = hucre, Stretch = true };
                izgara.AddChild(kap);
                var vp = new SubViewport { Size = hucre, Msaa3D = Viewport.Msaa.Msaa4X, World3D = sahne.GetWorld3D() };
                kap.AddChild(vp);
                var cam = new Camera3D { Fov = 24, Near = 0.05f };
                vp.AddChild(cam);
                hepsi.Add((v, cam));
            }
        await Wait(0.5);
        foreach (var (aci, uzak, ad) in new[] { (0f, 0.95f, "on"), (40f, 0.95f, "capraz"), (90f, 0.95f, "yan"), (155f, 1.3f, "arka"), (20f, 4.5f, "oyun") })
        {
            foreach (var (v, cam) in hepsi)
            {
                v.RotationDegrees = new Vector3(0, aci, 0);
                var isk = v.FindChildren("*", "Skeleton3D", true, false)[0] as Skeleton3D;
                int bas = isk.FindBone("Head");
                var hedef = isk.GlobalTransform * isk.GetBoneGlobalPose(bas).Origin + new Vector3(0, uzak > 2 ? -0.35f : 0.07f, 0);
                cam.GlobalPosition = hedef + new Vector3(0, uzak > 2 ? 1.2f : 0.02f, uzak);
                cam.LookAt(hedef);
            }
            await Wait(0.15);
            await Shot($"yuz_{ad}");
        }
    }
}
