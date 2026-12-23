// Bütün kasklar yakından, dört sınıf ve iki ırkta: --oto-test --kasklar [--sinif-ad=savasci] [--zirh=titan|yok] [--elf] (sunucusuz)
//   Her karede bir sınıf: solda kasksız karakter, yanında o sınıfın giyebildiği kasklar (önden, yandan).

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KaskTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        string zirh = "titan", yalniz = "";
        var irk = Faction.First;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--zirh=")) zirh = a["--zirh=".Length..];
            if (a.StartsWith("--sinif-ad=")) yalniz = a["--sinif-ad=".Length..];
            if (a == "--elf") irk = Faction.Second;
        }
        var siniflar = new (CharacterClass sinif, string ad, string[] kasklar)[]
        {
            (CharacterClass.ClassWarrior, "savasci", new[] { "kara_plaka", "altin", "mithril", "valor", "titan", "dragonlord", "kor", "demir_kubbe", "warie" }),
            (CharacterClass.ClassRogue, "cevik", new[] { "cevik_plaka", "altin", "mithril", "valor", "titan", "dragonlord", "alev_tuyu", "demir_kubbe", "warie" }),
            (CharacterClass.ClassMage, "buyucu", new[] { "buyucu_deri", "altin", "mithril", "valor", "titan", "dragonlord", "kul_cadisi", "kor_taci", "warie" }),
            (CharacterClass.ClassPriest, "saglikci", new[] { "saglikci_pullu", "altin", "mithril", "valor", "titan", "dragonlord", "kor_taci", "demir_kubbe", "warie" }),
        };
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 1.75f };
        sahne.AddChild(cam);
        cam.MakeCurrent();
        foreach (var (sinif, ad, kasklar) in siniflar)
        {
            if (yalniz != "" && yalniz != ad) continue;
            var hepsi = new List<CharacterView>();
            for (int i = 0; i <= kasklar.Length; i++)
            {
                var v = new CharacterView { Name = $"kask_{i}", Position = new Vector3((i % 5 - 2) * 0.62f, i < 5 ? 0.85f : 0, i < 5 ? -2 : 0) };
                sahne.AddChild(v);
                v.Setup(sinif, irk);
                if (zirh != "yok") v.DevAttachGear(EquipSlot.EquipArmor, v.LoadGear("zirh_" + zirh), "zirh_" + zirh);
                ulong t0 = Time.GetTicksUsec();
                if (i > 0) v.DevAttachGear(EquipSlot.EquipHelmet, v.LoadGear("kask_" + kasklar[i - 1]), "kask_" + kasklar[i - 1]);
                if (i > 0) GD.Print($"[OTO-TEST] kask_{kasklar[i - 1]} {ad}: ilk takma {(Time.GetTicksUsec() - t0) / 1000f:F1} ms");
                hepsi.Add(v);
            }
            cam.Position = new Vector3(0, 2.1f, 6f);
            foreach (var (aci, yon) in new[] { (0f, "on"), (55f, "yan") })
            {
                foreach (var v in hepsi) v.RotationDegrees = new Vector3(0, aci, 0);
                await Wait(0.2);
                await Shot($"kask_{ad}_{(irk == Faction.Second ? "elf" : "insan")}_{zirh}_{yon}");
            }
            foreach (var v in hepsi) v.Free();
        }
        GetTree().Quit();
    }
}
