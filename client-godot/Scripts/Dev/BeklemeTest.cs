// Bekleme duruşu vitrini (DevAutomation): --oto-test --bekleme (sunucusuz)
//   Sekiz karakter silahıyla ve yaylı iki Çevik: boşta bekleme, sonra dövüş beklemesi; önden, yandan, arkadan.
//   Duruş ölçülür (Yavuz 23.12.2026: "dik, kafası öne eğik olmamalı"): diz bükümü, gövdenin ve bakışın eğimi.

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task BeklemeTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var veri = new GameData();
        foreach (var (id, tur, model) in new[] { ("kilic", "kilic", "kilic_celik"), ("hancer", "hancer", "hancer_celik"), ("asa", "asa", "asa_gumus"), ("topuz", "topuz", "gurz_demir"), ("yay", "yay", "yay_valor") })
            veri.Items.Add(new ItemDef { Id = id, Type = "silah", WeaponKind = tur, Model = model, Color = "#c8c8d0" });
        GameDB.Onizleme = veri;
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(300, 300), Material = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.34f, 0.20f) } },
        });
        var liste = new List<(Node3D yer, CharacterView v, string ad, bool elf)>();
        foreach (var (sinif, silah) in new[] { (CharacterClass.ClassWarrior, "kilic"), (CharacterClass.ClassRogue, "hancer"), (CharacterClass.ClassRogue, "yay"), (CharacterClass.ClassMage, "asa"), (CharacterClass.ClassPriest, "topuz") })
            foreach (bool elf in new[] { false, true })
            {
                var n = new Node3D { Position = new Vector3(-3.0f + liste.Count / 2 * 1.5f, 0, 0) };
                sahne.AddChild(n);
                var v = new CharacterView { Name = "View" };
                n.AddChild(v);
                v.Setup(sinif, elf ? Faction.Second : Faction.First);
                v.SetWeapon(silah);
                liste.Add((n, v, $"{silah}_{(elf ? "elf" : "insan")}", elf));
            }
        var cam = new Camera3D { Fov = 26, Position = new Vector3(0, 1.5f, 11.5f) };
        sahne.AddChild(cam);
        cam.LookAt(sahne.Position + new Vector3(0, 0.95f, 0));
        cam.MakeCurrent();
        int hata = 0;
        foreach (bool dovus in new[] { false, true })
        {
            foreach (bool elf in new[] { false, true })
                foreach (var (aci, ad) in new[] { (20f, "on"), (90f, "yan"), (200f, "arka") })
                {
                    foreach (var k in liste) { k.yer.Visible = k.elf == elf; k.yer.RotationDegrees = new Vector3(0, aci, 0); }
                    // Dövüş beklemesi oyunda vuruştan sonra 2,5 sn sürer; burada klip doğrudan oynatılır (yaylı Çevik'te yoktur).
                    if (dovus) foreach (var k in liste)
                    {
                        if (k.ad.StartsWith("yay")) continue;
                        k.v.SetProcess(false);
                        ((AnimationPlayer)k.v.FindChildren("*", "AnimationPlayer", true, false)[0]).Play("Idle_Combat");
                    }
                    await Wait(0.6);
                    await Shot($"{(dovus ? "dovus" : "bos")}_{(elf ? "elf" : "insan")}_{ad}");
                }
            foreach (var (_, v, ad, _) in liste)
            {
                var sk = (Skeleton3D)v.FindChildren("*", "Skeleton3D", true, false)[0];
                Vector3 P(string k) => sk.GetBoneGlobalPose(sk.FindBone(k)).Origin;
                float Diz(string y) => Mathf.RadToDeg((P(y + "Leg") - P(y + "UpLeg")).AngleTo(P(y + "Foot") - P(y + "Leg")));
                int bas = sk.FindBone("Head");
                float bakis = Mathf.RadToDeg(Mathf.Asin((sk.GetBoneGlobalPose(bas).Basis.Orthonormalized() * sk.GetBoneGlobalRest(bas).Basis.Orthonormalized().Inverse() * Vector3.Back).Y));
                float govde = Mathf.RadToDeg((P("neck") - P("Hips")).AngleTo(Vector3.Up)), diz = Mathf.Max(Diz("Left"), Diz("Right"));
                bool ok = bakis > -6f && govde < 10f && diz < (dovus && !ad.StartsWith("yay") ? 40f : 25f);
                if (!ok) hata++;
                GD.Print($"[OTO-TEST] {(ok ? "tamam" : "HATA")}: {(dovus ? "dövüş" : "boşta")} {ad}: diz {diz:0}°, gövde {govde:0}°, bakış {bakis:0}°");
            }
        }
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA ({hata})");
    }
}
