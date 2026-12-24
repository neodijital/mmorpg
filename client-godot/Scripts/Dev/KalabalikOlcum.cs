// Zırhlı kalabalığın yükü: --oto-test --kalabalik-olcum [--adet=32] [--karisik] (sunucusuz; başsız işlemci süresini,
//   xvfb çizim sayılarını ölçer).
//   Dört sınıf ve iki ırktan --adet oyuncu tam zırhla koşar; örgü, yüzey, köşe ve üçgen sayıları, çizim çağrısı,
//   doku belleği ve kare süresi yazılır. --karisik: parçalar ayrı setlerden (ödünç parçalar da ölçülür).
//   Bulutta ekran kartı yok: kare süresi yalnız iki sürümü aynı makinede karşılaştırmak için.

using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KalabalikOlcum()
    {
        await Wait(0.5);
        int adet = 32;
        bool karisik = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--adet=")) adet = int.Parse(a["--adet=".Length..]);
            if (a == "--karisik") karisik = true;
        }
        var ilkSet = new Dictionary<CharacterClass, string>
        {
            [CharacterClass.ClassWarrior] = "kara_plaka", [CharacterClass.ClassRogue] = "cevik_plaka",
            [CharacterClass.ClassMage] = "buyucu_deri", [CharacterClass.ClassPriest] = "saglikci_pullu",
        };
        var siniflar = ilkSet.Keys.ToArray();
        var yuvalar = new (EquipSlot slot, string tur)[] { (EquipSlot.EquipArmor, "zirh_"), (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") };
        var veri = new GameData();
        foreach (var set in ilkSet.Values.Concat(new[] { "altin", "mithril", "valor", "titan", "dragonlord" }))
            foreach (var (_, tur) in yuvalar) veri.Items.Add(new ItemDef { Id = tur + set, Model = tur + set });
        GameDB.Onizleme = veri;
        var sahne = new Node3D { Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        var cam = new Camera3D { Fov = 55, Position = new Vector3(0, 6.5f, 11) };
        sahne.AddChild(cam);
        cam.LookAt(sahne.Position + new Vector3(0, 0.6f, 0));
        cam.MakeCurrent();
        sahne.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0), ShadowEnabled = true });
        Engine.MaxFps = 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        bool cizimsiz = DisplayServer.GetName() == "headless";   // başsız: çizimsiz, yalnız işlemci süresi
        await Wait(1);
        var (bosKare, bosCizim, bosUcgen) = await KareOlc(cizimsiz ? 300 : 5);
        double bosDoku = Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed);

        var rng = new System.Random(1);
        var hepsi = new List<CharacterView>();
        for (int i = 0; i < adet; i++)
        {
            var sinif = siniflar[i % 4];
            string[] setler = { "mithril", "valor", "titan", "dragonlord", "altin", ilkSet[sinif] };
            string set = setler[i / 8 % setler.Length];
            var v = new CharacterView { Position = new Vector3((i % 8 - 3.5f) * 1.3f, 0, (i / 8 - 1.5f) * 1.6f) };
            sahne.AddChild(v);
            v.Setup(sinif, i % 8 < 4 ? Faction.First : Faction.Second);
            v.SetGear(yuvalar.Select(y => new EquippedItem { Slot = y.slot, ItemId = y.tur + (karisik ? setler[rng.Next(setler.Length)] : set) }).ToList());
            hepsi.Add(v);
        }
        await Wait(1);
        foreach (var v in hepsi)
        {
            v.DevKos(0);
            foreach (var n in v.FindChildren("*", "AnimationPlayer", true, false)) ((AnimationPlayer)n).SpeedScale = 1f;   // DevKos dondurur
        }
        int parca = 0, yuzey = 0, kose = 0, ucgen = 0;
        var orguler = new HashSet<Mesh>();
        foreach (var v in hepsi)
            foreach (var n in v.FindChildren("*", "MeshInstance3D", true, false))
            {
                if (n is not MeshInstance3D mi || mi.Mesh is not ArrayMesh m || !mi.IsVisibleInTree()) continue;
                parca++;
                yuzey += m.GetSurfaceCount();
                orguler.Add(m);
                for (int s = 0; s < m.GetSurfaceCount(); s++) { kose += m.SurfaceGetArrayLen(s); ucgen += m.SurfaceGetArrayIndexLen(s) / 3; }
            }
        var (kare, cizim, cizilen) = await KareOlc(cizimsiz ? 1500 : 8);
        double doku = Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) - bosDoku;
        GD.Print($"[OTO-TEST] BAŞARILI kalabalık {adet}{(karisik ? " karışık" : "")}: parça {parca}, yüzey {yuzey}, ayrı örgü {orguler.Count}, köşe {kose}, üçgen {ucgen}; " +
                 $"çizim çağrısı {cizim - bosCizim:F0}, çizilen üçgen {cizilen - bosUcgen:F0}, doku {doku / 1048576:F0} MB; kare {kare:F2} ms (boş sahne {bosKare:F2} ms)");
        if (!cizimsiz) await Shot("kalabalik");
        GetTree().Quit();
    }

    /// n kare boyunca ortanca kare süresi (ms), kare başına çizim çağrısı ve üçgen.
    async Task<(double ms, double cizim, double ucgen)> KareOlc(int n)
    {
        var sureler = new List<double>();
        var sw = Stopwatch.StartNew();
        double cizim = 0, ucgen = 0;
        for (int i = 0; i < n; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            sureler.Add(sw.Elapsed.TotalMilliseconds);
            sw.Restart();
            cizim += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            ucgen += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        }
        sureler.Sort();
        return (sureler[n / 2], cizim / n, ucgen / n);
    }
}
