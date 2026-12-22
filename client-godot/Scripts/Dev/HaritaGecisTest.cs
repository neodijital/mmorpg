// Harita yükleme ekranı denemesi (DevAutomation): --oto-test --tek-harita --harita-gecis
//   Oyuna girer, geçitlerle Orman → Kanyon → Kül Dağları → Çayırlar turu atar (--isim=Yavuz ile, GM: Savaş Ovası da). Her geçişte: yükleme ekranı açılıyor mu,
//   yalnız bulunulan harita mı kurulu, geçiş kaç ms, görüntü belleği kaç MB, sonra yürünebiliyor mu. Sunucu gerekir.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task HaritaGecisTest(GameClient client)
    {
        async Task Bekle(string ne, Func<bool> kosul, double sn)
        {
            for (ulong t0 = Time.GetTicksMsec(); !kosul(); await Wait(0.05))
                if (Time.GetTicksMsec() - t0 > sn * 1000) throw new Exception("beklenen olmadı: " + ne);
        }
        void Durum(string ad, int id)
        {
            var kurulu = GetTree().Root.FindChildren("Harita*", "Node3D", true, false)
                .Where(n => n.GetParent() is WorldBuilder).Select(n => n.Name.ToString()).ToList();
            GD.Print($"[OTO-TEST] {ad}: kurulu {string.Join(",", kurulu)}, görüntü belleği " +
                     $"{Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576.0:0} MB, " +
                     $"motor belleği {OS.GetStaticMemoryUsage() / 1048576.0:0} MB");
            if (kurulu.Count != 1 || kurulu[0] != "Harita" + id) throw new Exception("yalnız Harita" + id + " kurulu olmalıydı");
        }

        await Bekle("ilk harita", () => WorldBuilder.TumuKuruldu && !WorldBuilder.YuklemeEkraniAcik, 60);
        await Wait(1.0);
        Durum("giriş", 1);
        await WalkTo(new Vector3(577, 0, 492), 3f);   // Çayırlar'ın geçidi (haritalar.yaml)
        foreach (int hedef in (client.Me?.Level ?? 1) >= 35 ? new[] { 2, 7, 4, 6, 1 } : new[] { 2, 4, 6, 1 })
        {
            await Bekle("geçit", () => Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId) != null, 10);
            await WalkTo(Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId).GlobalPosition, 3f);
            await Wait(0.5);
            ulong t0 = Time.GetTicksMsec();
            client.GateTravel(hedef);
            await Bekle("yükleme ekranı", () => WorldBuilder.YuklemeEkraniAcik, 10);
            await Wait(0.3);
            await Shot("yukleme_" + hedef);
            await Bekle("harita " + hedef, () => WorldBuilder.TumuKuruldu && !WorldBuilder.YuklemeEkraniAcik, 60);
            GD.Print($"[OTO-TEST] {hedef}: geçiş {Time.GetTicksMsec() - t0} ms");
            await Wait(1.5);
            await Shot("harita_" + hedef);
            Durum("harita " + hedef, hedef);
        }
    }
}
