// Resmî sitenin sınıf resimleri (yalnız geliştirme): her sınıf iki ırkta, saydam zeminde boydan.
//   godot --path client-godot -- --oto-test --sinif-resimleri   (önce bir kez oyuna girilmiş olmalı: eşya verisi önbellekten okunur)
// Çıktı <ırk>_<sınıf>.png; server/internal/login/web/resim/ için tools/site/resimler.py küçültür.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task SinifResimleri()
    {
        await Wait(0.5);
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        GetViewport().Disable3D = true;
        GameUI.Instance.Visible = false;
        var vp = new SubViewport
        {
            Size = new Vector2I(1400, 1400), OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        GetTree().Root.AddChild(vp);
        foreach (var irk in new[] { Faction.First, Faction.Second })
            foreach (var (sinif, kenar) in new[]
                     {
                         (CharacterClass.ClassWarrior, "#e0532a"), (CharacterClass.ClassRogue, "#4fae7a"),
                         (CharacterClass.ClassMage, "#5b8cff"), (CharacterClass.ClassPriest, "#ffd27a"),
                     })
            {
                var sahne = new Node3D();
                vp.AddChild(sahne);
                var arka = new Color(kenar);
                sahne.AddChild(new WorldEnvironment
                {
                    Environment = new Godot.Environment
                    {
                        AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.78f, 0.9f),
                        AmbientLightEnergy = 0.75f, TonemapMode = Godot.Environment.ToneMapper.Filmic,
                    },
                });
                sahne.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 35, 0), LightEnergy = 1.7f, LightColor = new Color(1f, 0.94f, 0.84f), ShadowEnabled = true });
                sahne.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-15, -150, 0), LightEnergy = 2.2f, LightColor = arka });
                var t = new TanitimSahnesi { Kok = sahne };
                var v = t.Kisi(sinif, irk, 0, 0, sinif == CharacterClass.ClassRogue ? -25 : 25, yay: irk == Faction.Second, kask: irk == Faction.First);
                v.GlobalPosition = Vector3.Zero;
                await Wait(2.5);
                var cam = new Camera3D { Fov = 24 };
                sahne.AddChild(cam);
                cam.Position = new Vector3(0, 1.2f, 5.6f);
                cam.LookAt(new Vector3(0, 1.12f, 0));
                cam.Current = true;
                await Wait(0.4);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                string ad = (irk == Faction.First ? "insan_" : "elf_") + sinif.ToString().Replace("Class", "").ToLowerInvariant();
                vp.GetTexture().GetImage().SavePng($"{_out}/{ad}.png");
                GD.Print("[OTO-TEST] sınıf: " + ad);
                sahne.Free();
            }
        GetTree().Quit();
    }
}
