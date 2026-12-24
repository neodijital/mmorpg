// Bütün zırh setleri her yönden ve hareket hâlinde: --oto-test --zirh-turu [--sinif-ad=savasci] [--set=altin,titan] [--elf] (sunucusuz)
//   Set başına iki kare: boydan (ön, çapraz, yan, arka, koşu, vuruş) ve aynı duruşların baş-göğüs yakını.
//   --set=x+y: x zırhının üstüne y setinin kask, eldiven ve çizmesi (karışık giyim).
//   --duruslar=binek: at üstünde altı yön; --duruslar=klip@an,...: o skill kliplerinin donmuş kareleri (ör. blok@0.5).
//   --yalniz-zirh: kask, eldiven ve çizme takılmaz.
//   --uzak=7: modeller uzaktaki seyrek hâliyle çizilir (yaklaşık 7 kat uzaktan bakış, yakından incelenir).

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    /// Kask, eldiven ve çizme eşyası olmayan gövde zırhları: karakterin kendi başıyla giyilir.
    static readonly HashSet<string> Tek = new HashSet<string> { "komutan", "akrep", "kara_cam", "alev", "magma" };

    async Task ZirhTuruTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        string yalniz = "", setler = "", durus = "";
        var irk = Faction.First;
        bool yalnizZirh = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--set=")) setler = a["--set=".Length..];
            if (a.StartsWith("--sinif-ad=")) yalniz = a["--sinif-ad=".Length..];
            if (a.StartsWith("--duruslar=")) durus = a["--duruslar=".Length..];
            if (a == "--elf") irk = Faction.Second;
            if (a == "--yalniz-zirh") yalnizZirh = true;
            if (a.StartsWith("--uzak=")) GetViewport().MeshLodThreshold = float.Parse(a["--uzak=".Length..], System.Globalization.CultureInfo.InvariantCulture);
        }
        var siniflar = new (CharacterClass sinif, string ad, string setler)[]
        {
            (CharacterClass.ClassWarrior, "savasci", "yok,kara_plaka,altin,mithril,valor,titan,dragonlord,komutan,akrep,warie"),
            (CharacterClass.ClassRogue, "cevik", "yok,cevik_plaka,altin,mithril,valor,titan,dragonlord,kara_cam,warie"),
            (CharacterClass.ClassMage, "buyucu", "yok,buyucu_deri,altin,mithril,valor,titan,dragonlord,alev,warie"),
            (CharacterClass.ClassPriest, "saglikci", "yok,saglikci_pullu,altin,mithril,valor,titan,dragonlord,magma,warie"),
        };
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.4f, 0.36f) } },
        });
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal };
        sahne.AddChild(cam);
        cam.MakeCurrent();
        var duruslar = new (float aci, string klip, float an)[]
            { (0, "", 0), (45, "", 0), (90, "", 0), (180, "", 0), (35, "kos", 0.3f), (25, "guclu_darbe", 0.45f) };
        bool binek = durus == "binek";
        if (binek) duruslar = new (float, string, float)[] { (0, "", 0), (50, "", 0), (90, "", 0), (180, "", 0), (140, "", 0), (-50, "", 0) };
        else if (durus != "" && durus != "pencere")
            duruslar = Array.ConvertAll(durus.Split(','), d =>   // klip@saniye[:açı]
            {
                var p = d.Split('@', ':');
                float S(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
                return (p.Length > 2 ? S(2) : 25f, p[0], S(1));
            });
        float ara = binek ? 1.9f : 1.2f;
        foreach (var (sinif, ad, hepsiSet) in siniflar)
        {
            if (yalniz != "" && yalniz != ad) continue;
            if (durus == "pencere") { await PencereTuru(sinif, irk, ad, (setler != "" ? setler : hepsiSet).Split(',')); continue; }
            foreach (var set in (setler != "" ? setler : hepsiSet).Split(','))
            {
                string zirh = set.Split('+')[0], parca = set.Contains('+') ? set.Split('+')[1] : zirh;
                var hepsi = new List<CharacterView>();
                for (int i = 0; i < duruslar.Length; i++)
                {
                    var v = new CharacterView { Name = $"zirh_{i}", Position = new Vector3((i % 3 - 1) * ara, 0, 0) };
                    sahne.AddChild(v);
                    v.Setup(sinif, irk);
                    if (zirh != "yok") v.DevAttachGear(EquipSlot.EquipArmor, v.LoadGear("zirh_" + zirh), "zirh_" + zirh);
                    if (parca != "yok" && !yalnizZirh && !Tek.Contains(parca))
                        foreach (var (yuva, tur) in new[] { (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") })
                            v.DevAttachGear(yuva, v.LoadGear(tur + parca), tur + parca);
                    if (binek) v.SetMount("at");
                    v.RotationDegrees = new Vector3(0, duruslar[i].aci, 0);
                    if (duruslar[i].klip != "") { if (duruslar[i].klip == "kos") v.DevKos(duruslar[i].an); else v.DevPlayClipRaw(duruslar[i].klip, duruslar[i].an); }
                    hepsi.Add(v);
                }
                await Wait(0.3);
                string dosya = $"zirh_{ad}_{(irk == Faction.Second ? "elf" : "insan")}_{set}{(yalnizZirh ? "_yalniz" : "")}{(binek ? "_binek" : durus != "" ? "_skill" : "")}";
                for (int yari = 0; yari < 2; yari++)
                {
                    for (int i = 0; i < hepsi.Count; i++) hepsi[i].Position = new Vector3((i % 3 - 1) * ara, 0, i / 3 == yari ? 0 : -500);
                    cam.Size = binek ? 3.2f : 2.3f;
                    cam.Position = new Vector3(0, 3.2f, 8f);   // oyundaki gibi hafif yukarıdan
                    cam.LookAt(sahne.Position + new Vector3(0, binek ? 1.3f : 1.0f, 0));
                    await Shot($"{dosya}_boy{yari + 1}");
                    if (binek) continue;
                    for (int i = 0; i < hepsi.Count; i++) hepsi[i].Position = new Vector3((i % 3 - 1) * 0.72f, 0, i / 3 == yari ? 0 : -500);
                    cam.Size = 1.25f;
                    cam.Position = new Vector3(0, 1.7f, 8f);
                    cam.LookAt(sahne.Position + new Vector3(0, 1.5f, 0));
                    await Shot($"{dosya}_bas{yari + 1}");
                }
                foreach (var v in hepsi) v.Free();
            }
        }
        GetTree().Quit();
    }

    /// --duruslar=pencere: setler karakter penceresindeki vitrinde (EquipDoll'un ışığı ve kadrajı), tek resimde yan yana.
    async Task PencereTuru(CharacterClass sinif, Faction irk, string ad, string[] setler)
    {
        var katman = new CanvasLayer { Layer = 100 };
        GetTree().Root.AddChild(katman);
        katman.AddChild(new ColorRect { Color = new Color(0.12f, 0.13f, 0.17f), Size = new Vector2(1600, 900) });
        for (int i = 0; i < setler.Length && i < 10; i++)
        {
            string zirh = setler[i].Split('+')[0], parca = setler[i].Contains('+') ? setler[i].Split('+')[1] : zirh;
            var kutu = new KarakterVitrin { Position = new Vector2(i % 5 * 320, i / 5 * 450), Size = new Vector2(318, 448) };
            katman.AddChild(kutu);
            var v = kutu.Karakter;
            kutu.Goster(sinif, irk, null);
            if (zirh != "yok") v.DevAttachGear(EquipSlot.EquipArmor, v.LoadGear("zirh_" + zirh), "zirh_" + zirh);
            if (parca != "yok" && !Tek.Contains(parca))
                foreach (var (yuva, tur) in new[] { (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") })
                    v.DevAttachGear(yuva, v.LoadGear(tur + parca), tur + parca);
            kutu.Duzelt(20);
        }
        await Wait(0.6);
        await Shot($"pencere_{ad}_{(irk == Faction.Second ? "elf" : "insan")}");
        katman.Free();
    }
}
