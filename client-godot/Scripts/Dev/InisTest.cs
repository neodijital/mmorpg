// Giriş inişi denemesi (DevAutomation): --oto-test --tek-harita --inis (yerel sunucu; CameraRig.Inis)
// Oyuna girerken kameranın gökten karakterin arkasına inişini kare kare çeker; bitince kameranın yerinde olduğunu, geçitten
// sonra yeniden oynadığını, oyuncu yürüyünce hemen bittiğini denetler. Ekransız da koşar (--inis-yalniz: geçitler olmadan).

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    async Task InisTest(GameUI ui, GameClient client)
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
        var cam = CameraRig.Instance;
        float Uzak() => cam.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition);
        async Task Cek(string ad)
        {
            for (int i = 0; i < 40 && cam.Iniyor; i++) { await Shot($"{ad}_{i}"); await Wait(0.8); }
        }
        await Cek("inis");
        await Bekle(() => !cam.Iniyor, "iniş bitti", 30);
        await Wait(0.5);
        Dogru(Uzak() < 8f, $"kamera karakterin arkasında ({Uzak():0.0} m)");
        await Shot("inis_sonu");
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--inis-yalniz") >= 0) return;
        await WalkTo(new Vector3(577, 0, 492), 3f);
        foreach (int hedef in new[] { 2, 4, 1 })
        {
            await Bekle(() => Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId) != null, "geçit", 10);
            await WalkTo(Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId).GlobalPosition, 3f);
            await Wait(0.5);
            client.GateTravel(hedef);
            await Bekle(() => WorldBuilder.YuklemeEkraniAcik, "yükleme ekranı", 10);
            await Bekle(() => !WorldBuilder.YuklemeEkraniAcik, "harita kuruldu");
            Dogru(cam.Iniyor && Uzak() > (hedef == 1 ? 25f : 12f), $"{hedef}: uzaktan başladı ({Uzak():0} m)");
            if (hedef == 4)
            {
                ulong t0 = Time.GetTicksMsec();
                LocalPlayer.Instance.MoveInput = new Vector2(0, -1);
                await Bekle(() => !cam.Iniyor, "yürüyünce iniş bitti", 10);
                LocalPlayer.Instance.MoveInput = Vector2.Zero;
                if (DisplayServer.GetName() == "headless") Dogru(Time.GetTicksMsec() - t0 < 900, $"hemen bitti ({Time.GetTicksMsec() - t0} ms)");
            }
            else await Cek("harita" + hedef);
            await Bekle(() => !cam.Iniyor, "iniş bitti", 30);
            await Wait(0.5);
            Dogru(Uzak() < 14f, $"kamera yerinde ({Uzak():0.0} m)");
        }
    }
}
