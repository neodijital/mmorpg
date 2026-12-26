// Güvercin denemesi (DevAutomation): --oto-test --tek-harita --kuslar (yerel sunucu)
// Sürüyü yakından, havalanırken ve oyunun kendi kamerasından çeker; üstlerine yürüyünce kaçtıklarını, başka yere
// konduklarını, gece çekilip sabah döndüklerini denetler. Ekransız da koşar.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    async Task KusTest(GameUI ui, GameClient client)
    {
        void Dogru(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA")}: {ne}");
            if (!ok) throw new Exception(ne);
        }
        async Task Bekle(Func<bool> f, string ne, double sn = 60)
        {
            for (double t = 0; t < sn && !f(); t += 0.05) await Wait(0.05);
            Dogru(f(), ne);
        }
        await Bekle(() => client.Me != null && LocalPlayer.Instance != null && Kuslar.Instance != null && !WorldBuilder.YuklemeEkraniAcik, "güvercinler kuruldu");
        var k = Kuslar.Instance;
        await Bekle(() => k.DevYerde(0) == 8, "sürü yerde");
        await Shot("oyundan");
        var cam = new Camera3D { Fov = 34 };
        GetTree().Root.AddChild(cam);
        var c = k.DevYer(0);
        cam.GlobalPosition = c + new Vector3(-3.4f, 1.5f, 3.4f);
        cam.LookAt(c + Vector3.Up * 0.1f);
        cam.MakeCurrent();
        ui.Hud.Visible = false;
        await Wait(1);
        await Shot("yakindan");
        cam.Fov = 60;
        cam.GlobalPosition = c + new Vector3(-6f, 1.3f, 6f);
        cam.LookAt(c + new Vector3(3, 1.8f, -3));
        k.DevKaldir();
        for (int i = 0; i < 5; i++) { await Wait(0.35); await Shot("ucus_" + i); }
        await Bekle(() => k.DevYerde(0) == 8, "sürü yeniden kondu", 30);
        c = k.DevYer(0);
        ui.Hud.Visible = true;
        cam.QueueFree();
        // Üstlerine yürü.
        OtoYuruyus.Instance.Git(new Vector2(c.X, c.Z));
        await Bekle(() => k.DevYerde(0) < 8, "yanına gelince havalandılar", 20);
        for (int i = 0; i < 6; i++) { await Shot("kacis_" + i); await Wait(0.35); }
        await Bekle(() => k.DevYerde(0) == 8, "başka yere kondular", 30);
        Dogru(k.DevYer(0).DistanceTo(c) > 5, "yeni yerleri eskisinden uzakta");
        var saat = GunDongusu.SabitSaat;
        GunDongusu.SabitSaat = 23;
        await Bekle(() => k.DevGizli, "gece çekildiler", 40);
        GunDongusu.SabitSaat = 12;
        await Bekle(() => k.DevYerde(0) == 8, "sabah döndüler", 40);
        GunDongusu.SabitSaat = saat;
    }
}
