// Savaşçının iri yapısı (CharacterView.Cusse.cs) denemesi: --oto-test --cusse (sunucusuz)
//   Aynı zırhla soldan sağa: Çevik (kıyas), Savaşçı eski hâli, Savaşçı yeni hâli. Önden, arkadan, saldırıda ve skill'lerde.
//   --set=yok,kara_plaka,altin,...: zırh setleri (Giyim/zirh_<set>), --elf: elf modelleri, --binek: at üstünde.

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task CusseTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var setler = new[] { "yok", "kara_plaka", "dragonlord" };
        var irk = Faction.First;
        bool binek = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--set=")) setler = a["--set=".Length..].Split(',');
            if (a == "--elf") irk = Faction.Second;
            if (a == "--binek") binek = true;
        }
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.4f, 0.36f) } },
        });
        var cam = new Camera3D { Fov = 30 };
        sahne.AddChild(cam);
        cam.Position = new Vector3(0, 1.35f, binek ? 11f : 7f);
        cam.LookAt(sahne.Position + new Vector3(0, binek ? 1.5f : 1.05f, 0));
        cam.MakeCurrent();
        foreach (var set in setler)
        {
            var hepsi = new List<CharacterView>();
            for (int i = 0; i < 3; i++)
            {
                var v = new CharacterView { Name = $"cusse_{i}", Position = new Vector3((i - 1) * (binek ? 2.4f : 1.7f), 0, 0) };
                sahne.AddChild(v);
                CharacterView.DevCusseKapali = i == 1;
                v.Setup(i == 0 ? CharacterClass.ClassRogue : CharacterClass.ClassWarrior, irk);
                if (i > 0) v.SetWeaponLook("kilic_titan", null, false);
                if (set != "yok")
                    foreach (var (yuva, tur) in new[] { (EquipSlot.EquipArmor, "zirh_"), (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") })
                        v.DevAttachGear(yuva, v.LoadGear(tur + set), tur + set);
                if (binek) v.SetMount("at");
                hepsi.Add(v);
            }
            CharacterView.DevCusseKapali = false;
            string ad = $"{(irk == Faction.Second ? "elf" : "insan")}_{set}{(binek ? "_binek" : "")}";
            foreach (var (aci, yon) in new[] { (0f, "on"), (55f, "yan"), (180f, "arka") })
            {
                foreach (var v in hepsi) v.RotationDegrees = new Vector3(0, aci, 0);
                await Wait(0.3);
                await Shot($"{ad}_{yon}");
            }
            if (!binek)
                foreach (var (klip, an) in new[] { ("guclu_darbe", 0.45f), ("yer_sarsintisi", 0.6f), ("blok", 0.5f) })
                {
                    foreach (var v in hepsi)
                    {
                        v.RotationDegrees = new Vector3(0, 25, 0);
                        v.DevPlayClipRaw(klip, an);
                    }
                    await Wait(0.2);
                    await Shot($"{ad}_{klip}");
                }
            foreach (var v in hepsi) v.QueueFree();
            await Wait(0.1);
        }
        GetTree().Quit();
    }
}
