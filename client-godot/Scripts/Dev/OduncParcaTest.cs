// Kendi modeli olmayan kask/eldiven/çizmenin başka zırhla görünmesi (CharacterGear.OduncTak): --oto-test --odunc-parca (sunucusuz)
//   Önce bütün setlerin kask, eldiven ve çizmesi dört sınıf ve iki ırkta takılır; karakterde hiçbir şey çizmeyen parça
//   "[OTO-TEST] GÖRÜNMÜYOR" diye yazılır; oyundaki takma yolu (SetGear) da denenir. Sonra görüntü: her sınıfta yan yana iki karakter; solda yalnız zırh, sağda parçalarla (önden, arkadan, vuruşta).
//   --parca=altin: takılan parçaların seti, --zirh=mithril (ya da yok): giyilen zırh, --elf: elf modelleri.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task OduncParcaTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        string parca = "altin", zirh = "mithril";
        var irk = Faction.First;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--parca=")) parca = a["--parca=".Length..];
            if (a.StartsWith("--zirh=")) zirh = a["--zirh=".Length..];
            if (a == "--elf") irk = Faction.Second;
        }
        var siniflar = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
        var gumus = new[] { "kara_plaka", "cevik_plaka", "buyucu_deri", "saglikci_pullu" };
        var parcalar = new[] { (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") };
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);

        int bakilan = 0, eksik = 0;
        for (int s = 0; s < siniflar.Length; s++)
        {
            var v = new CharacterView();
            sahne.AddChild(v);
            v.Setup(siniflar[s], irk);
            foreach (var set in new[] { gumus[s], "altin", "mithril", "valor", "titan", "dragonlord" })
                foreach (var (yuva, tur) in parcalar)
                {
                    v.DevAttachGear(yuva, v.LoadGear(tur + set), tur + set);
                    bakilan++;
                    if (v.DevParcaUcgen(yuva) >= 50) continue;
                    eksik++;
                    GD.Print($"[OTO-TEST] GÖRÜNMÜYOR: {tur}{set} {siniflar[s]} {irk}");
                }
            v.Free();
        }
        GD.Print($"[OTO-TEST] ödünç parça: {bakilan} parça bakıldı, {eksik} görünmüyor ({irk})");

        // Oyundaki yol (SetGear): zırh ve kask değiştikçe ödünç kask her zırhla ayrı parçadır (kendi setinin zırhıyla da: boyu orada ayarlanır); çizme yalnız başka setin zırhıyla.
        var veri = new GameData();
        foreach (var m in new[] { "kask_altin", "zirh_altin", "zirh_mithril", "cizme_altin" }) veri.Items.Add(new ItemDef { Id = m, Model = m });
        GameDB.Onizleme = veri;
        var o = new CharacterView();
        sahne.AddChild(o);
        o.Setup(CharacterClass.ClassRogue, irk);
        var kaskE = new EquippedItem { Slot = EquipSlot.EquipHelmet, ItemId = "kask_altin" };
        var cizmeE = new EquippedItem { Slot = EquipSlot.EquipBoots, ItemId = "cizme_altin" };
        EquippedItem Zirh(string id) => new EquippedItem { Slot = EquipSlot.EquipArmor, ItemId = id };
        void Bak(string adim, bool kaskAyri, bool cizmeAyri, params EquippedItem[] takili)
        {
            o.SetGear(takili);
            bool k = o.DevParcaUcgen(EquipSlot.EquipHelmet) >= 50, c = o.DevParcaUcgen(EquipSlot.EquipBoots) >= 50;
            GD.Print($"[OTO-TEST] {(k == kaskAyri && c == cizmeAyri ? "tamam" : "HATA")}: {adim} (ayrı kask {k}, ayrı çizme {c}, zırh {o.DevParcaUcgen(EquipSlot.EquipArmor)} üçgen)");
        }
        Bak("mithril zırh + altın kask", true, false, Zirh("zirh_mithril"), kaskE);
        Bak("çizme de takıldı", true, true, Zirh("zirh_mithril"), kaskE, cizmeE);
        Bak("altın zırha geçildi", true, false, Zirh("zirh_altin"), kaskE, cizmeE);
        Bak("zırh çıkarıldı", true, true, kaskE, cizmeE);
        Bak("kask çıkarıldı", false, true, cizmeE);
        Bak("mithril zırh yeniden", true, false, Zirh("zirh_mithril"), kaskE);
        o.Free();

        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.4f, 0.36f) } },
        });
        var cam = new Camera3D { Fov = 24 };
        sahne.AddChild(cam);
        cam.MakeCurrent();
        var hepsi = new List<CharacterView>();
        for (int sira = 0; sira < 2; sira++)
            for (int s = 0; s < siniflar.Length; s++)
            {
                var v = new CharacterView { Name = $"odunc_{sira}_{s}", Position = new Vector3((s - 1.5f) * 2.5f + (sira - 0.5f) * 1.15f, 0, 0) };
                sahne.AddChild(v);
                v.Setup(siniflar[s], irk);
                if (zirh != "yok") v.DevAttachGear(EquipSlot.EquipArmor, v.LoadGear("zirh_" + zirh), "zirh_" + zirh);
                if (sira == 1)
                    foreach (var (yuva, tur) in parcalar)
                        v.DevAttachGear(yuva, v.LoadGear(tur + parca), tur + parca);
                hepsi.Add(v);
            }
        string ad = $"odunc_{parca}_{zirh}_{(irk == Faction.Second ? "elf" : "insan")}";
        for (int s = 0; s < siniflar.Length; s++)
        {
            float x = (s - 1.5f) * 2.5f;
            cam.Position = new Vector3(x, 1.2f, 5.2f);
            cam.LookAt(sahne.Position + new Vector3(x, 0.97f, 0));
            var ikisi = new[] { hepsi[s], hepsi[s + siniflar.Length] };
            foreach (var (aci, yon) in new[] { (20f, "on"), (200f, "arka"), (50f, "vurus") })
            {
                foreach (var v in ikisi)
                {
                    v.RotationDegrees = new Vector3(0, aci, 0);
                    if (yon == "vurus") v.DevPlayClipRaw("guclu_darbe", 0.45f);
                }
                await Wait(0.2);
                await Shot($"{ad}_{siniflar[s]}_{yon}");
            }
        }
        GetTree().Quit();
    }
}
