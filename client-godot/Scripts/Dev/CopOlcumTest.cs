// Kare başına çöp (GC) ölçümü (DevAutomation): --oto-test --tek-harita --cop-olcumu [--isim=…] (başsız da çalışır).
// Oyun dururken, dövüşürken kare başına kaç bayt bellek ayrıldığını ve bunun hangi betiklerden geldiğini yazar:
// her betik türünün _Process'i sırayla kapatılıp fark ölçülür. Telefonda çöp toplayıcı ne kadar az çalışırsa oyun o kadar
// akıcı olur; yeni bir _Process yazınca burada görünmüyorsa iyi demektir.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task CopOlcumTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        await Wait(3);

        async Task<double> Olc(int kare)
        {
            var tree = GetTree();
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            long b0 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < kare; i++) await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            return (GC.GetAllocatedBytesForCurrentThread() - b0) / (double)kare;
        }

        async Task Dokum(string ad)
        {
            int gc0 = GC.CollectionCount(0);
            double hepsi = await Olc(300);
            GD.Print($"[ÇÖP] {ad}: {hepsi:0} bayt/kare, 300 karede {GC.CollectionCount(0) - gc0} toplama");
            var turler = new Dictionary<Type, List<Node>>();
            void Gez(Node n)
            {
                if (n.IsProcessing() && n.GetScript().VariantType != Variant.Type.Nil && n is not DevAutomation)
                {
                    if (!turler.TryGetValue(n.GetType(), out var l)) turler[n.GetType()] = l = new();
                    l.Add(n);
                }
                foreach (var c in n.GetChildren()) Gez(c);
            }
            Gez(GetTree().Root);
            var sonuc = new List<(string, int, double)>();
            foreach (var (t, l) in turler)
            {
                double acik = await Olc(40);
                foreach (var n in l) if (IsInstanceValid(n)) n.SetProcess(false);
                double kapali = await Olc(40);
                foreach (var n in l) if (IsInstanceValid(n)) n.SetProcess(true);
                sonuc.Add((t.Name, l.Count, acik - kapali));
            }
            foreach (var (t, n, b) in sonuc.OrderByDescending(x => x.Item3).Take(14))
                if (b > 20) GD.Print($"[ÇÖP]   {t} x{n}: {b:0} bayt/kare");
        }

        await Dokum("şehirde dururken");
        OtoYuruyus.Instance.CanavaraGit("cayir_tavsani", 0, "deneme");
        await Wait(2);
        await Dokum("yürürken");
        for (int i = 0; i < 1200 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
        for (int i = 0; i < 100 && PlayerCombat.Instance.Target == null; i++)
        {
            PlayerCombat.Instance.AttackButton();
            await Wait(0.2);
        }
        PlayerCombat.Instance.AttackButton();
        await Dokum("canavar bölgesinde");
    }
}
