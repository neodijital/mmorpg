// Vuruş hissi denemesi (DevAutomation): --oto-test --vurus-hissi (sunucusuz)
//   Saat kare sayısıyla ilerler (her kare 1/60 sn, --fixed-fps 60 ile çalıştır): yavaş çizimde de savuruşun kareleri doğru
//   aralıkta görünür. Yürüyen savaşçı vururken bacaklar yürüyüşte, üst gövde saldırıda mı; duraksama ve toparlanma oluyor mu.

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
            (CharacterClass.ClassWarrior, "sersemletme_darbesi", "savasci_sersem"), (CharacterClass.ClassRogue, "", "cevik"), (CharacterClass.ClassPriest, "arindiran_vurus", "saglikci") })
        {
            if (yalniz != "" && yalniz != ad) continue;
            v = new CharacterView { Name = ad };
            sahne.AddChild(v);
            v.Setup(cls, Faction.First);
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
}
