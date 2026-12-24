// Efektlerin işlemci yükü (DevAutomation): --headless --fixed-fps 60 -- --oto-test --efekt-yuku (sunucusuz, ~20 sn)
//   Her efekt türünden 24 tane (bütçenin tamamı, ElementFx.AzamiEfekt) aynı anda kurulur: tanesinin kurulma süresi ve
//   hepsi sürerken bir karenin betik süresi yazılır. Çizim yükü ölçülmez.

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    async Task EfektYukuTest()
    {
        await Wait(0.5);
        FxOmur.DevSinirsiz = true;
        if (!GameDB.Ready) SahteYetenekler();
        var sahne = new Node3D { Name = "Yuk" };
        GetTree().Root.AddChild(sahne);
        var hedef = Enumerable.Range(0, 24).Select(i => { var n = new Node3D { Position = new Vector3(i % 6 * 3, 0, i / 6 * 3) }; sahne.AddChild(n); return n; }).ToArray();
        var renk = new Color(0.7f, 0.4f, 1f);
        Vector3 Uzak(Node3D h) => h.GlobalPosition + new Vector3(10, 1, 0);
        var isler = new (string ad, Action<Node3D> kur)[]
        {
            ("ok", h => ElementFx.Ok(sahne, Uzak(h), () => h.GlobalPosition, h, renk)),
            ("ateş topu", h => ElementFx.Vurus(sahne, () => Uzak(h), h, 1.9f, Elem.Alev, true, false, false)),
            ("buz mızrağı", h => ElementFx.Vurus(sahne, () => Uzak(h), h, 1.9f, Elem.Buz, true, false, false)),
            ("yaratık büyüsü", h => ElementFx.YaratikMermisi(sahne, ElementFx.YaratikAtisi.Buyu, renk, Uzak(h), h, 1.9f, true, false)),
            ("yaratık vuruşu (boss)", h => ElementFx.YaratikVurusu(sahne, h.GlobalPosition, h.GlobalPosition, Vector3.Right, true, false)),
            ("ışıltı", h => ElementFx.Isilti(sahne, h.GlobalPosition, renk, false)),
            ("ölüm darbesi", h => ElementFx.OzelVurus(sahne, "olum_darbesi", h, 1.9f, false)),
            ("kahraman vuruşu", h => ElementFx.OzelVurus(sahne, "kahraman_vurusu", h, 1.9f, false)),
            ("şifa", h => ElementFx.Sifa(h, 1.9f, false)),
            ("atılma izi", h => ElementFx.AtilmaIzi(h, "atilim", 1.9f, renk, 0.25f)),
            ("seviye", h => ElementFx.SeviyeAtladi(h, 1.9f)),
        };
        // Boş sahnenin karesi: efektlerin payı bunun üstüdür (başsız ve sabit FPS'te kareler ard arda, beklemeden işlenir).
        const int Kare = 20;
        async Task<double> Olc()
        {
            var w = Stopwatch.StartNew();
            for (int i = 0; i < Kare; i++)
            {
                foreach (var h in hedef) h.Position += new Vector3(0.3f, 0, 0);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            return w.Elapsed.TotalMilliseconds / Kare;
        }
        await Olc();
        double bos = await Olc();
        GD.Print($"[OTO-TEST] boş kare {bos:0.00} ms");
        foreach (var (ad, kur) in isler)
        {
            kur(hedef[0]);   // ilk kurulumda dokular ve ağlar hazırlanır, ölçüme girmez
            for (int i = 0; i < 180; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            long bellek = GC.GetTotalAllocatedBytes();
            var s = Stopwatch.StartNew();
            foreach (var h in hedef) kur(h);
            double kurma = s.Elapsed.TotalMilliseconds;
            double kare = await Olc() - bos;
            GD.Print($"[OTO-TEST] {ad,-22} kurma {kurma / 24:0.000} ms/tane, 24 tanesi sürerken kare başına {kare:0.00} ms, bellek {(GC.GetTotalAllocatedBytes() - bellek) / 1024.0 / Kare:0} KB/kare, aktif {FxOmur.Aktif}");
            for (int i = 0; i < 180; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit();
    }
}
