// Kalabalık dövüşte efekt yükü ve okunaklılık (DevAutomation): --fixed-fps 60 -- --oto-test --kalabalik-efekt (sunucusuz)
//   --kademe=0|1|2   --kisi=24   --cikti=DIR
//   Ortadaki oyuncunun çevresinde iki taraf saniyede bir skill kullanır (paketler WorldView'dan geçer, bütçe açık). Yazılan:
//   aynı anda süren efekt, parçacık, efekt düğümü ve çizim çağrısı; aynı karenin efektli ve efektsiz çizim süresi (yazılımsal
//   çizicide: mutlak değer telefonunki değildir, önce/sonra oranı anlamlıdır). Oyuncunun kamerasından kareler kaydedilir.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KalabalikEfektTest()
    {
        int kademe = 1, kisi = 24;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--kademe=")) kademe = a["--kademe=".Length..].ToInt();
            else if (a.StartsWith("--kisi=")) kisi = a["--kisi=".Length..].ToInt();
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GameUI.Instance.Visible = false;
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        YetenekleriOku();
        GraphicsQuality.Apply((GraphicsQuality.Level)kademe);
        RenderingServer.RenderLoopEnabled = false;
        await WorldBuilder.DevYukle(1);
        MapDef harita = GameDB.Maps.First(x => x.Id == 1);
        float ox = harita.Min.X + 540, oz = harita.Min.Z + 640;
        var orta = new Vector3(ox, WorldBuilder.GroundHeight(ox, oz), oz);
        var odak = new Node3D { Name = "KalabalikOdak" };
        GetTree().Root.AddChild(odak);
        odak.GlobalPosition = orta;
        if (LocalPlayer.Instance is { } yerel) { yerel.Visible = false; yerel.ProcessMode = ProcessModeEnum.Disabled; yerel.GlobalPosition = orta; }
        var rig = CameraRig.Instance;
        rig.Target = odak;
        rig.ProcessMode = ProcessModeEnum.Disabled;
        var cam = new Camera3D { Fov = 60, Far = 400 };
        GetTree().Root.AddChild(cam);
        cam.GlobalPosition = orta + new Vector3(-6.4f, 3.1f, 0.6f);   // oyundaki varsayılan duruşa yakın
        cam.LookAt(orta + new Vector3(0.5f, 1.5f, 0));
        cam.MakeCurrent();
        var dunya = WorldView.Instance;
        if (dunya == null) { dunya = new WorldView { Name = "KalabalikDunya" }; GetTree().Root.AddChild(dunya); }
        double saat = 1000;
        CharacterView.DevSaat = saat;
        GetTree().ProcessFrame += () => CharacterView.DevSaat = saat += 1.0 / 60;

        var rnd = new Random(7);
        uint tick = 1;
        var siniflar = new[] { (CharacterClass.ClassWarrior, "alp_silahi"), (CharacterClass.ClassMage, "kam_silahi"), (CharacterClass.ClassPriest, "otaci_silahi"), (CharacterClass.ClassRogue, "akinci_silahi"), (CharacterClass.ClassRogue, "akinci_yayi") };
        var kisiler = new List<(uint id, CharacterClass c, bool yay, Vector3 yer, Faction taraf)>();
        var u = new WorldUpdate { Tick = tick++ };
        for (int i = 0; i < kisi; i++)
        {
            var (c, silah) = siniflar[i % siniflar.Length];
            bool sol = i % 2 == 0;
            // 0: oyuncunun kendisi (ortada), 1: hedefi (2 m önünde); diğerleri iki yanda 3-12 m içinde.
            float x = i == 0 ? 0 : i == 1 ? 2f : (sol ? -1f : 1f) * (1.5f + (float)rnd.NextDouble() * 9f) + 1f;
            float z = i < 2 ? 0 : ((float)rnd.NextDouble() - 0.5f) * 14f;
            if (i > 1 && Mathf.Abs(z) < 1.6f) z += 2.4f * (z < 0 ? -1 : 1);
            var taraf = sol ? Faction.First : Faction.Second;
            uint id = (uint)(5000 + i);
            kisiler.Add((id, c, silah.EndsWith("yayi"), new Vector3(ox + x, 0, oz + z), taraf));
            u.Spawns.Add(new EntityInfo { EntityId = id, Kind = 1, Name = "", Class = c, Faction = taraf, Level = 60, Position = new Vec2 { X = ox + x, Z = oz + z }, Yaw = sol ? 90 : 270, Hp = 9000, MaxHp = 9000, Weapon = "kahraman_" + silah });
        }
        dunya.DevGuncelle(u);
        for (int i = 0; i < 90; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var skiller = kisiler.Select(k => GameDB.Onizleme.Skills.Where(s => s.Class == k.c && s.Kind is not ("hareket" or "diriltme") && s.Id is not ("golgeye_karis" or "atilim" or "arkadan_vurus")
            && (k.c != CharacterClass.ClassRogue || s.WeaponKind == (k.yay ? "yay" : s.WeaponKind == "yay" ? "-" : s.WeaponKind))).ToArray()).ToArray();
        long toplamParca = 0, enParca = 0, toplamAktif = 0, enAktif = 0;
        double efektli = 0, efektsiz = 0, betik = 0;
        long cagriE = 0, cagriB = 0;
        int ornek = 0, kareSay = 0;
        var kronometre = new Stopwatch();
        const int Sure = 8 * 60;
        for (int f = 0; f < Sure; f++)
        {
            u = new WorldUpdate { Tick = tick };
            for (int i = 0; i < kisi; i++)
            {
                if ((f + i * 17) % 60 != 0) continue;   // herkes saniyede bir (ortak bekleme)
                var k = kisiler[i];
                var sk = skiller[i][rnd.Next(skiller[i].Length)];
                // Hedef: dost skill'de kendisi, saldırıda karşı taraftan en yakın üç kişiden biri (oyuncu ile hedefi birbirine).
                bool dost = sk.Kind is "iyilestirme" or "guclendirme";
                var h = dost ? k : i == 0 ? kisiler[1] : i == 1 ? kisiler[0] : kisiler.Where(x => x.taraf != k.taraf).OrderBy(x => x.yer.DistanceTo(k.yer)).ElementAt(rnd.Next(3));
                u.Casts.Add(new SkillCast { CasterId = k.id, SkillId = sk.Id, TargetId = sk.Area is "yer" or "kendi_cevresi" ? 1u : h.id });   // 0 olmasın: sunucusuz denemede kendi kimliğimiz 0
                if (sk.Area == "yer") u.Areas.Add(new AreaCast { CasterId = k.id, SkillId = sk.Id, Center = new Vec2 { X = h.yer.X, Z = h.yer.Z } });
                if (k.yay)
                    for (int n = 0; n < Math.Max(1, sk.ArrowCount); n++)
                        u.Arrows.Add(new ArrowShot { CasterId = k.id, SkillId = sk.Id, From = new Vec2 { X = k.yer.X, Z = k.yer.Z }, To = new Vec2 { X = h.yer.X, Z = h.yer.Z + (n - (sk.ArrowCount - 1) / 2f) * 1.5f }, TargetId = n == sk.ArrowCount / 2 ? h.id : 0 });
                if (sk.Kind == "hasar") u.Combat.Add(new CombatEvent { AttackerId = k.id, TargetId = h.id, SkillId = sk.Id, Amount = 300, Kind = rnd.Next(5) == 0 ? CombatKind.Crit : CombatKind.Hit });
                else if (sk.Kind == "iyilestirme") u.Combat.Add(new CombatEvent { AttackerId = k.id, TargetId = h.id, SkillId = sk.Id, Amount = 300, Kind = CombatKind.Heal });
            }
            if (u.Casts.Count > 0) { tick++; dunya.DevGuncelle(u); }
            kronometre.Restart();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            betik += kronometre.Elapsed.TotalMilliseconds;
            if (f < 120) continue;
            kareSay++;
            toplamAktif += FxOmur.Aktif;
            enAktif = Math.Max(enAktif, FxOmur.Aktif);
            if (f % 30 != 0) continue;
            var fx = dunya.FindChildren("*", "", true, false).Where(n => n is FxOmur).Cast<Node3D>().ToList();
            long parca = 0;
            foreach (var n in fx) foreach (var p in n.FindChildren("*", "CPUParticles3D", true, false)) if (p is CpuParticles3D { Emitting: true } c && n == Kokteki(c)) parca += c.Amount;
            toplamParca += parca;
            enParca = Math.Max(enParca, parca);
            async Task<double> Ciz()
            {
                double t = 1e9;
                for (int i = 0; i < 3; i++)
                {
                    var s = Stopwatch.StartNew();
                    RenderingServer.ForceDraw(false);
                    t = Math.Min(t, s.Elapsed.TotalMilliseconds);
                }
                await Task.CompletedTask;
                return t;
            }
            if (f % 60 == 0)
            {
                RenderingServer.ForceDraw(false);
                GetViewport().GetTexture().GetImage().SaveJpg($"{_out}/kalabalik_{kademe}_{f / 60}.jpg", 0.9f);
            }
            efektli += await Ciz();
            cagriE += (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            var acik = fx.Where(n => n.Visible).ToList();
            foreach (var n in acik) n.Visible = false;
            efektsiz += await Ciz();
            cagriB += (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            foreach (var n in acik) n.Visible = true;
            ornek++;
        }
        GD.Print($"[OTO-TEST] kademe {kademe}, {kisi} kişi: aktif efekt ort {toplamAktif / (double)kareSay:0.0} en çok {enAktif}; parçacık ort {toplamParca / ornek} en çok {enParca}; "
            + $"çizim çağrısı {cagriE / ornek} (efektsiz {cagriB / ornek}); çizim {efektli / ornek:0.0} ms (efektsiz {efektsiz / ornek:0.0}); betik karesi {betik / Sure:0.00} ms");
        RenderingServer.RenderLoopEnabled = true;
        CharacterView.DevSaat = null;
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit();
    }

    /// Parçacığın en yakın FxOmur atası (iç içe efektte iki kez sayılmasın).
    static Node Kokteki(Node n)
    {
        for (n = n.GetParent(); n != null; n = n.GetParent()) if (n is FxOmur) return n;
        return null;
    }
}
