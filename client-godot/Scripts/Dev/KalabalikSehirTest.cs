// Kalabalık şehirde işlemci süresi: --headless -- --oto-test --kalabalik-sehir (başsız: çizimsiz, yalnız oyunun kendi işi).
//   Önce botlar: bot -n 60 -ramp 200ms -merkez 520,440 -spread 20 -fight=false
//   Oyuna girer, kare başına işlemci süresini alır; --dokum ile parçaları sırayla durdurup farkı yazar (animasyon, isim, arayüz…).
//   Bulutta sayılar yalnız iki sürümü aynı makinede karşılaştırmak içindir.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    async Task KalabalikSehirTest(GameUI ui)
    {
        await Wait(12);   // giysiler arka planda hazırlanır
        if (DisplayServer.GetName() != "headless")   // çizimli: yalnız görüntü (seyrek klipte kimse donuk ya da T pozunda kalmasın)
        {
            for (int i = 0; i < 3; i++) { await Shot("kalabalik_sehir"); await Wait(1.5); }
            GD.Print($"[KALABALIK] seyrek klip {SeyrekKlip.Seyrek}");
            return;
        }
        Engine.MaxFps = 0;

        List<T> Bul<T>() where T : Node
        {
            var l = new List<T>();
            void Gez(Node n) { if (n is T t) l.Add(t); foreach (var c in n.GetChildren()) Gez(c); }
            Gez(GetTree().Root);
            return l;
        }
        // Başsız Godot karede ~7 ms'yi doldurana dek uyur: duvar saati değil, ana iş parçacığının işlemcide geçirdiği süre (Linux).
        static double AnaIsMs() => long.Parse(System.IO.File.ReadAllText($"/proc/self/task/{System.Environment.ProcessId}/schedstat").Split(' ')[0]) / 1e6;
        async Task<double> Olc(int kare = 400)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double t0 = AnaIsMs();
            for (int i = 0; i < kare; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            return (AnaIsMs() - t0) / kare;
        }
        var varliklar = Bul<RemoteEntity>();
        GD.Print($"[KALABALIK] {varliklar.Count} varlık, {varliklar.Count(v => v.View != null)} oyuncu, {Bul<AnimationPlayer>().Count(a => a.IsPlaying())} oynayan klip");
        long c0 = GC.GetTotalAllocatedBytes();
        int gc0 = GC.CollectionCount(0);
        double hepsi = await Olc(1500);
        GD.Print($"[KALABALIK] kare {hepsi:0.00} ms; çöp {(GC.GetTotalAllocatedBytes() - c0) / 1500} bayt/kare, toplama {GC.CollectionCount(0) - gc0}");

        GD.Print($"[KALABALIK] seyrek klip {SeyrekKlip.Seyrek}");
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--dokum") < 0) return;

        async Task Fark(string ad, Action kapat, Action ac)
        {
            double a = await Olc();
            kapat();
            double b = await Olc();
            ac();
            GD.Print($"[KALABALIK]   {ad}: {a - b:0.00} ms (açık {a:0.00}, kapalı {b:0.00})");
        }
        var anim = Bul<AnimationPlayer>().Where(a => a.Active).ToList();
        await Fark("animasyon", () => { foreach (var a in anim) if (IsInstanceValid(a)) a.Active = false; }, () => { foreach (var a in anim) if (IsInstanceValid(a)) a.Active = true; });
        foreach (var grup in Bul<Node>().Where(n => n.GetScript().Obj != null && n.IsProcessing()).GroupBy(n => n.GetType()).ToList())
        {
            var l = grup.ToList();
            double a = await Olc(150);
            foreach (var n in l) if (IsInstanceValid(n)) n.SetProcess(false);
            double b = await Olc(150);
            foreach (var n in l) if (IsInstanceValid(n)) n.SetProcess(true);
            if (Math.Abs(a - b) > 0.05) GD.Print($"[KALABALIK]   {grup.Key.Name} x{l.Count}: {a - b:0.00} ms");
        }
        await Fark("arayüz çizimi", () => ui.Visible = false, () => ui.Visible = true);
    }
}
