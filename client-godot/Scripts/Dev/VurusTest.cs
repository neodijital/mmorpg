// Vuruş hissi denemesi (DevAutomation): --oto-test --vurus-hissi (sunucusuz)
//   Saat kare sayısıyla ilerler (her kare 1/60 sn, --fixed-fps 60 ile çalıştır): yavaş çizimde de savuruşun kareleri doğru
//   aralıkta görünür. Yürüyen savaşçı vururken bacaklar yürüyüşte, üst gövde saldırıda mı; duraksama ve toparlanma oluyor mu.

// --oto-test --savas (yerel sunucuyla, --tek-harita --sinif=1): geçitle Orman'a gider, girişin ilerisindeki
//   yaratıkla dövüşür. Denerken sunucunun data/bolgeler.yaml kopyasında orman 520,125'e zayıf bir yaratık koy.
//   --kamera-engel eklenirse dövüşü atlar, yalnız kütük/kaya önünde kameranın yaklaşmasını dener.

using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task VurusTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        SahteYetenekler();
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 40 };
        sahne.AddChild(cam);
        cam.MakeCurrent();
        int hata = 0;
        // --sadece=savasci: tek karakter (dördü ayrı süreçte aynı anda çalıştırılabilsin).
        string yalniz = "";
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--sadece=")) yalniz = a["--sadece=".Length..];
        void Bak(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "tamam" : "HATA")}: {ne}");
            if (!ok) hata++;
        }
        double saat = CharacterView.Saat;
        Vector3 yuru = Vector3.Zero;
        CharacterView v = null;
        // Görüntü alınan kareler de sayılsın diye saat her karede ilerler.
        void Ilerle() => CharacterView.DevSaat = saat += 1.0 / 60;
        GetTree().ProcessFrame += Ilerle;
        async Task Kare(int n = 1)
        {
            for (int i = 0; i < n; i++)
            {
                if (v != null)
                {
                    v.Position += yuru / 60f;
                    cam.Position = v.Position + new Vector3(3.6f, 1.5f, 2.6f);
                    cam.LookAt(sahne.Position + v.Position + new Vector3(0, 1f, 0.3f));
                }
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        // Vuruş anının çevresinde her karede bir görüntü.
        async Task Cek(string ad, string skill, int bas, int adet, int ara)
        {
            await Kare(bas);
            for (int i = 0; i < adet; i++) { await Shot($"{ad}_{i}"); await Kare(ara - 1); }
        }

        foreach (var (cls, skill, ad) in new[] {
            (CharacterClass.ClassWarrior, "", "savasci"), (CharacterClass.ClassWarrior, "yarma", "savasci_yarma"),
            (CharacterClass.ClassWarrior, "sersemletme_darbesi", "savasci_sersem"), (CharacterClass.ClassRogue, "", "cevik"), (CharacterClass.ClassPriest, "arindiran_vurus", "saglikci"),
            (CharacterClass.ClassMage, "", "buyucu_olagan"), (CharacterClass.ClassPriest, "", "saglikci_olagan"), (CharacterClass.ClassPriest, "", "saglikci_topuz") })
        {
            if (yalniz != "" && yalniz != ad) continue;
            v = new CharacterView { Name = ad };
            sahne.AddChild(v);
            v.Setup(cls, Faction.First);
            if (ad == "saglikci_topuz") v.SetWeapon("guc_topuzu", 0);   // yakın dövüş: topuz savurur
            var ap = (AnimationPlayer)v.FindChildren("*", "AnimationPlayer", true, false)[0];
            yuru = Vector3.Zero;
            await Kare(20);

            // 1) Ayakta: vuruş anı bilinir, duraksama vuruşta klibi durdurur, sonra kaldığı yerden sürer.
            v.PlaySkill(skill);
            double an = v.VurusAni(skill) - CharacterView.Saat;
            Bak(an > 0.1 && an < 0.45, $"{ad}: vuruş anı {an:0.00} sn sonra (0,1-0,45)");
            string klip = ap.CurrentAnimation;
            int kare = (int)(an * 60);
            await Cek(ad + "_ayakta", skill, Mathf.Max(0, kare - 5), 7, 3);
            v.Durakla(0.08f);
            double p0 = ap.CurrentAnimationPosition;
            await Kare(4);
            Bak(ap.CurrentAnimationPosition - p0 < 0.03, $"{ad}: vuruşta duraksadı ({p0:0.00} → {ap.CurrentAnimationPosition:0.00})");
            await Kare(8);
            Bak(ap.CurrentAnimationPosition - p0 > 0.05, $"{ad}: duraksama bitti ({ap.CurrentAnimationPosition:0.00})");

            // 2) Saldırı sürerken yürümeye başlar: bacak yürüyüşe geçer, üst gövde saldırıyı bitirir.
            yuru = new Vector3(0, 0, 2.6f);
            await Kare(15);
            Bak(ap.CurrentAnimation != klip, $"{ad}: yürürken bacaklar {ap.CurrentAnimation}");
            await Kare(90);

            // 3) Yürürken vurur: yürüyüş klibi kesilmez.
            string yuruyus = ap.CurrentAnimation;
            v.PlaySkill(skill);
            an = v.VurusAni(skill) - CharacterView.Saat;
            Bak(an > 0.1 && an < 0.45, $"{ad}: yürürken vuruş anı {an:0.00} sn sonra");
            await Cek(ad + "_yururken", skill, Mathf.Max(0, (int)(an * 60) - 5), 7, 3);
            Bak(ap.CurrentAnimation == yuruyus, $"{ad}: yürürken vurdu, bacaklar {ap.CurrentAnimation}");
            await Kare(90);

            // 4) Darbe alır: savrulur, sonra dövüş duruşunda bekler.
            yuru = Vector3.Zero;
            await Kare(40);
            v.PlayHit(v.GlobalPosition + new Vector3(0, 0, 2), 1f);
            await Kare(6);
            await Shot(ad + "_darbe");
            await Kare(130);
            if (!v.YayTutuyor) Bak(ap.CurrentAnimation.ToString().Contains("Combat"), $"{ad}: dövüş duruşu ({ap.CurrentAnimation})");
            await Shot(ad + "_durus");
            v.QueueFree();
            v = null;
        }
        GetTree().ProcessFrame -= Ilerle;
        CharacterView.DevSaat = null;
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA ({hata})");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }

    async Task SavasTest(Mmo.Net.GameClient client)
    {
        for (int i = 0; i < 200 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        var pc = PlayerCombat.Instance;
        RemoteEntity m = null;
        // Geçitle Orman'a (Çayırlar'da kapıya yürümek uzun sürer); yaratık varış yerinin yakınında olmalı.
        await WalkTo(new Vector3(577, 0, 492), 3f);
        for (int i = 0; i < 50 && Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId) == null; i++) await Wait(0.2);
        await WalkTo(Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId).GlobalPosition, 3f);
        await Wait(0.5);
        client.GateTravel(2);
        await Wait(3.0);
        for (int i = 0; i < 300 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--kamera-engel") >= 0) { await KameraEngelTest(); return; }   // yalnız kamera
        for (int k = 1; k <= 5 && m == null; k++)
        {
            m = Nearest(EntityKind.Monster, null);
            if (m == null) await WalkTo(LocalPlayer.Instance.GlobalPosition + new Vector3(0, 0, 12), 2f);
        }
        if (m == null) throw new System.Exception("yaratık bulunamadı");
        await WalkTo(m.GlobalPosition, 5f);
        // Yürürken yaratık ölmüş ya da görüşten çıkmış olabilir: varınca yeniden seç.
        if (!IsInstanceValid(m) || m.Dead) m = Nearest(EntityKind.Monster, null) ?? throw new System.Exception("yaratık yolda kayboldu, yenisi yok");
        int vurus = 0, darbe = 0;
        WorldView.Instance.OnCombat += c =>
        {
            if (c.AttackerId == client.MyEntityId) vurus++;
            else if (c.TargetId == client.MyEntityId) darbe++;
        };
        pc.Select(m);
        if (!pc.Attacking) pc.AttackButton();
        for (int i = 0; i < 14; i++)
        {
            await Wait(0.6);
            if (IsInstanceValid(m))   // kamera dövüşü yandan görsün
            {
                var d = m.GlobalPosition - LocalPlayer.Instance.GlobalPosition;
                CameraRig.Instance.Yaw = Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z)) + 115f;
            }
            await Shot("savas");
            if (!IsInstanceValid(m) || m.Dead)
            {
                m = Nearest(EntityKind.Monster, null);
                if (m == null) break;
                pc.Select(m);
                if (!pc.Attacking) pc.AttackButton();
            }
        }
        GD.Print($"[OTO-TEST] vuruş {vurus}, alınan darbe {darbe}");
        if (vurus == 0) throw new System.Exception("hiç vurulamadı");
        await KameraEngelTest();
    }

    /// Şehirde yürünen noktalarda sekiz yöne bakar; duvarın araya girdiği en kötü yerleri önce/sonra çeker.
    async Task KaleKameraTest(GameUI ui)
    {
        for (int i = 0; i < 200 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        var rig = CameraRig.Instance;
        var eski = rig.Target;
        ui.Hud.Visible = false;
        await Wait(5.0);   // üçgenler arka planda kurulur
        int bakis = 0, kapali = 0, dip = 0;
        var kotu = new System.Collections.Generic.List<(float d, Vector3 p, float yaw)>();
        var sw = new System.Diagnostics.Stopwatch();
        // Şehir ya da --arena ile düello arenasının içi (bütün haritalar kurulu olmalı: --tek-harita verme).
        float x0 = 462, x1 = 632, z0 = 362, z1 = 552, adim = 5;
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--arena") >= 0)
        {
            var ar = GetTree().Root.FindChild("Model_duello_arena", true, false) as Node3D ?? throw new System.Exception("arena kurulmadı");
            var m = ar.GlobalPosition;
            (x0, x1, z0, z1, adim) = (m.X - 45, m.X + 45, m.Z - 45, m.Z + 45, 3);
        }
        for (float x = x0; x < x1; x += adim)
            for (float z = z0; z < z1; z += adim)
            {
                if (!Terrain.Walkable(x, z)) continue;
                var bas = new Vector3(x, WorldBuilder.GroundHeight(x, z) + rig.LookHeight, z);
                for (int k = 0; k < 8; k++)
                {
                    var rot = Basis.FromEuler(new Vector3(Mathf.DegToRad(-rig.Pitch), Mathf.DegToRad(k * 45f), 0));
                    var son = bas + rot * new Vector3(0, 0, rig.Distance);
                    sw.Start();
                    float d = KameraEngel.Uzaklik(bas, son);
                    sw.Stop();
                    bakis++;
                    if (d < rig.Distance - 0.05f) { kapali++; kotu.Add((d, bas - Vector3.Up * rig.LookHeight, k * 45f)); }
                    if (d < 1.4f) dip++;
                }
            }
        GD.Print($"[OTO-TEST] kamera: {bakis} bakış, duvar araya giren {kapali}, 1,4 m'den yakın {dip}, sorgu ortalama {sw.Elapsed.TotalMilliseconds * 1000 / bakis:0} µs; bakılan süs {KameraEngel.Sayi / bakis}, üçgen araması {(float)KameraEngel.Cagri / bakis:0.0}");
        if (kapali == 0) throw new System.Exception("kale hiç engel sayılmadı");
        kotu.Sort((a, b) => a.d.CompareTo(b.d));
        var gov = new CharacterView { Name = "Deneme" };
        AddChild(gov);
        gov.Setup(CharacterClass.ClassWarrior, Faction.First);
        rig.Target = gov;
        int hata = 0;
        for (int i = 0; i < 6; i++)
        {
            var (d, p, yaw) = kotu[kotu.Count * (2 * i + 1) / 12];
            gov.GlobalPosition = p;
            gov.Rotation = new Vector3(0, Mathf.DegToRad(yaw + 180f), 0);
            rig.Yaw = yaw;
            KameraEngel.Kapali = true;
            await Wait(2.0);
            await Shot($"kale{i}_once");
            KameraEngel.Kapali = false;
            await Wait(2.0);
            await Shot($"kale{i}_sonra");
            var bak = p + Vector3.Up * rig.LookHeight;
            float son = rig.GlobalPosition.DistanceTo(bak);
            bool acik = son <= 1.6f || KameraEngel.Uzaklik(bak, rig.GlobalPosition, 0f) >= son - 0.01f;
            GD.Print($"[OTO-TEST] kale {i}: {p.X:0},{p.Z:0} yön {yaw:0}, engel {d:0.0} m, kamera {son:0.0} m, araya giren {(acik ? "yok" : "VAR")}");
            if (!acik) hata++;
        }
        rig.Target = eski;
        gov.QueueFree();
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA ({hata})");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }

    /// Kamera ile karakter arasına kütük/kaya girince kamera yaklaşmalı, engel yokken tam uzaklıkta kalmalı.
    async Task KameraEngelTest()
    {
        var rig = CameraRig.Instance;
        var eski = rig.Target;
        var yer = LocalPlayer.Instance.GlobalPosition;
        int sayi = 0;
        var yakin = new System.Collections.Generic.List<(float d, Vector3 c, float r)>();
        foreach (var (c, r) in KameraEngel.Hepsi())
        {
            sayi++;
            if (r > 2.2f && r < 6f) yakin.Add((c.DistanceTo(yer), c, r));
        }
        yakin.Sort((x, y) => x.d.CompareTo(y.d));
        var hedef = new Node3D();
        AddChild(hedef);
        rig.Target = hedef;
        int kisaldi = 0, goruntu = 0;
        for (int i = 0; i < 8 && i < yakin.Count; i++)
        {
            var (_, c, r) = yakin[i];
            var p = c + new Vector3(0, 0, r + 0.6f);
            p.Y = WorldBuilder.GroundHeight(p.X, p.Z);
            hedef.GlobalPosition = p;
            rig.Yaw = 0f;                       // engel arkada kalır: önü açık
            await Wait(1.5);
            float acik = rig.GlobalPosition.DistanceTo(p + Vector3.Up * rig.LookHeight);
            rig.Yaw = 180f;                     // engel arada
            await Wait(2.5);
            var bak = p + Vector3.Up * rig.LookHeight;
            float kapali = rig.GlobalPosition.DistanceTo(bak);
            float ilk = KameraEngel.Uzaklik(bak, rig.GlobalPosition, 0f);
            bool onAcik = ilk >= kapali - 0.01f || kapali < 1.6f;   // 1,4 m'den fazla yaklaşmaz
            GD.Print($"[OTO-TEST] kamera engeli {i}: önü açık {acik:0.0} m, engel arada {kapali:0.0} m, araya giren {(onAcik ? "yok" : "VAR")}");
            if (!onAcik) throw new System.Exception("kamera engelin arkasında kaldı");
            if (kapali < acik - 0.5f) { kisaldi++; if (goruntu++ < 2) await Shot("engel"); }
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++) KameraEngel.Uzaklik(yer + Vector3.Up, yer + new Vector3(0, 2, 5));
        GD.Print($"[OTO-TEST] kamera engeli: {sayi} süs, sorgu {sw.Elapsed.TotalMilliseconds:0.0} µs");
        rig.Target = eski;
        hedef.QueueFree();
        if (kisaldi == 0) throw new System.Exception("kamera hiçbir engelde yaklaşmadı");
    }
}
