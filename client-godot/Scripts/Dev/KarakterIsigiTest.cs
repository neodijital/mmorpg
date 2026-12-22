// Karakterlerin parlaklığı (DevAutomation): --oto-test --karakter-isigi (sunucusuz)
//   Gümüş setli dört sınıf (PvP işaretleriyle), sonra Mithril ve Valor setleri; bölgelerin kendi güneşinde.
//   Her görüntüde karakterlerin kapladığı yerin parlaklığı ve beyaza patlayan payı yazılır: dokular seçilsin diye bu pay
//   küçük kalmalı (Yavuz 22.12.2026: "parlaklık nedeniyle seçilmez halde").

using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KarakterIsigiTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(300, 300), Material = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.34f, 0.20f) } },
        });
        var siniflar = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
        var set = new[] { "kara_plaka", "cevik_plaka", "buyucu_deri", "saglikci_pullu" };
        for (int sira = 0; sira < 3; sira++)
            for (int i = 0; i < 4; i++)
            {
                var n = new Node3D { Position = new Vector3(-2.7f + i * 1.8f, 0, -sira * 2.4f) };
                sahne.AddChild(n);
                var v = new CharacterView { Name = "View" };
                n.AddChild(v);
                v.Setup(siniflar[i], Faction.First);
                if (sira == 0)
                    foreach (var (yuva, on) in new[] { (EquipSlot.EquipArmor, "zirh_"), (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") })
                    {
                        if (v.LoadGear(on + set[i]) is { } sc) v.DevAttachGear(yuva, sc, on + set[i]);
                    }
                else
                {
                    string zirh = sira == 1 ? "zirh_mithril" : "zirh_valor";
                    if (v.LoadGear(zirh) is { } vs) v.DevAttachGear(EquipSlot.EquipArmor, vs, zirh);
                }
                if (sira == 2) continue;
                var pvp = new PvpIsaret { Name = "PvpIsaret", Zorla = true };
                n.AddChild(pvp);
                pvp.Setup(v, Faction.First);
            }
        var cam = new Camera3D { Fov = 40 };
        sahne.AddChild(cam);
        cam.MakeCurrent();
        foreach (var bolge in new[] { "7", "4", "3" })
        {
            StilOrtam.SabitBolge = bolge;
            StilOrtam.Instance?.Gec(bolge, true);
            foreach (var (aci, ad) in new[] { (-50f, "gunese"), (130f, "golgeye") })
            {
                // Karakterler kameraya bakar; kamera güneşin önünde (aydınlık yüz) ya da karşısında (gölgeli yüz).
                foreach (var c in sahne.GetChildren())
                    if (c is Node3D n && c.HasNode("View")) n.RotationDegrees = new Vector3(0, aci + 25f, 0);
                var yon = new Vector3(Mathf.Sin(Mathf.DegToRad(aci)), 0, Mathf.Cos(Mathf.DegToRad(aci)));
                foreach (int sira in new[] { 0, 1, 2 })
                {
                    int i = 0;
                    foreach (var c in sahne.GetChildren())
                    {
                        if (c is not Node3D n || !c.HasNode("View")) continue;
                        // İstenen sıra kameraya dik bir çizgide durur, öbürleri görünmez.
                        bool goster = i / 4 == sira;
                        n.Visible = goster;
                        if (goster) n.Position = yon.Rotated(Vector3.Up, Mathf.Pi / 2f) * (-2.4f + i % 4 * 1.6f);
                        i++;
                    }
                    cam.Position = yon * 6.8f + new Vector3(0, 2.6f, 0);
                    cam.LookAt(sahne.Position + new Vector3(0, 0.95f, 0));
                    await Wait(0.8);
                    var img = GetViewport().GetTexture().GetImage();
                    foreach (var c in sahne.GetChildren()) if (c is Node3D n && c.HasNode("View")) n.Visible = false;
                    await Wait(0.2);
                    var bos = GetViewport().GetTexture().GetImage();
                    i = 0;
                    foreach (var c in sahne.GetChildren()) if (c is Node3D n && c.HasNode("View")) n.Visible = i++ / 4 == sira;
                    await Wait(0.2);
                    Olc(img, bos, $"{bolge}_{ad}_{(sira == 0 ? "gumus" : sira == 1 ? "mithril" : "valor")}");
                    await Shot($"isik_{bolge}_{ad}_{sira}");
                }
            }
        }
        StilOrtam.SabitBolge = null;
        GD.Print("[OTO-TEST] BAŞARILI");

        // Karaktersiz görüntüden belirgin farklı pikseller karakterdir (gölgesi ve ışıma halesi dahil).
        void Olc(Image img, Image bos, string ad)
        {
            int say = 0, patlak = 0;
            double top = 0;
            for (int y = img.GetHeight() / 5; y < img.GetHeight() * 9 / 10; y += 2)
                for (int x = img.GetWidth() / 6; x < img.GetWidth() * 5 / 6; x += 2)
                {
                    var c = img.GetPixel(x, y);
                    var z = bos.GetPixel(x, y);
                    if (Mathf.Abs(c.R - z.R) + Mathf.Abs(c.G - z.G) + Mathf.Abs(c.B - z.B) < 0.12f) continue;
                    float l = c.R * 0.299f + c.G * 0.587f + c.B * 0.114f;
                    say++; top += l;
                    if (l > 0.85f) patlak++;
                }
            GD.Print($"[OTO-TEST] karakter ışığı {ad}: ortalama {top / Mathf.Max(say, 1):0.00}, beyaza yakın %{100.0 * patlak / Mathf.Max(say, 1):0.0}");
        }
    }
}
