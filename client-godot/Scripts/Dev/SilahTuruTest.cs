// Silahların zırhlı karakterin elinde duruşu (DevAutomation): --oto-test --silah-turu (sunucusuz)
// Her resimde beş karakter, her biri başka silahla: önden çapraz ve koşarken yandan.
// --sinif-ad=savasci --tur=kilic,balta --silah=yay_valor,yay_titan --set=titan --elf --duruslar=0:25,kos@0.3:90,guclu_darbe@0.45:25

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task SilahTuruTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        string yalniz = "", tur = "", set = "titan", durus = "0:25,kos@0.3:90", secili = "";
        var irk = Faction.First;
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        var veri = GameDB.Onizleme;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--set=")) set = a["--set=".Length..];
            if (a.StartsWith("--sinif-ad=")) yalniz = a["--sinif-ad=".Length..];
            if (a.StartsWith("--tur=")) tur = a["--tur=".Length..];
            if (a.StartsWith("--silah=")) secili = a["--silah=".Length..];
            if (a.StartsWith("--duruslar=")) durus = a["--duruslar=".Length..];
            if (a == "--elf") irk = Faction.Second;
        }
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.4f, 0.36f) } },
        });
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 2.3f, Position = new Vector3(0, 3.2f, 8f) };
        sahne.AddChild(cam);
        cam.LookAt(sahne.Position + new Vector3(0, 1f, 0));
        cam.MakeCurrent();
        foreach (var (sinif, ad, turler) in new[]
        {
            (CharacterClass.ClassWarrior, "savasci", "kilic,pala,balta,gurz_trol,cekic"),
            (CharacterClass.ClassRogue, "cevik", "hancer,yay"),
            (CharacterClass.ClassMage, "buyucu", "asa"),
            (CharacterClass.ClassPriest, "saglikci", "topuz,gurz,cekic"),
        })
        {
            if (yalniz != "" && yalniz != ad) continue;
            var onekler = (tur != "" ? tur : turler).Split(',');
            var modeller = secili != "" ? secili.Split(',').ToList() : CharacterView.SilahModelleri
                .Where(m => onekler.Any(o => m.StartsWith(o)) && !m.EndsWith("yer_tutucu")).OrderBy(m => m).ToList();
            GD.Print($"[silah-turu] {ad}: {string.Join(", ", modeller)}");
            int sira = modeller.Exists(m => m.StartsWith("yay")) && secili + tur != "" ? 3 : 5;   // yay geniş: üçerli
            float ara = sira == 3 ? 1.35f : 0.8f;
            for (int bas = 0; bas < modeller.Count; bas += sira)
                foreach (var d in durus.Split(','))
                {
                    string klip = d.Split(':')[0];
                    float aci = float.Parse(d.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture);
                    var hepsi = new List<CharacterView>();
                    for (int i = 0; i < sira && bas + i < modeller.Count; i++)
                    {
                        var v = new CharacterView { Position = new Vector3((i - sira / 2) * ara, 0, 0), RotationDegrees = new Vector3(0, aci, 0) };
                        sahne.AddChild(v);
                        v.Setup(sinif, irk);
                        if (set != "yok")
                            foreach (var (yuva, on) in new[] { (EquipSlot.EquipArmor, "zirh_"), (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") })
                                v.DevAttachGear(yuva, v.LoadGear(on + set), on + set);
                        // Yayda duruş klipleri eşyanın türüne bakar: önce aynı türden bir eşya, sonra modelin kendisi.
                        string silah = modeller[bas + i];
                        v.SetWeapon(veri.Items.First(e => e.Type == "silah" && e.Classes.Contains(sinif) && GameDB.IsBow(e) == silah.StartsWith("yay")).Id);
                        v.SetWeaponLook(silah, null, false);
                        if (klip.Contains('@'))
                        {
                            float an = float.Parse(klip.Split('@')[1], System.Globalization.CultureInfo.InvariantCulture);
                            if (klip.StartsWith("kos@")) v.DevKos(an); else v.DevPlayClipRaw(klip.Split('@')[0], an);
                        }
                        hepsi.Add(v);
                    }
                    await Wait(0.3);
                    await Shot($"silah_{ad}_{(irk == Faction.Second ? "elf" : "insan")}_{bas / sira:00}_{klip.Split('@')[0]}{aci}");
                    foreach (var v in hepsi) v.Free();
                }
        }
        GetTree().Quit();
    }
}
