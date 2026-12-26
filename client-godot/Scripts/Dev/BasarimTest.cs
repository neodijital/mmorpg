// Hareket, başarım, mevsim ve ölüm özeti denemesi (DevAutomation): --oto-test --tek-harita --basarim (yerel sunucu)
//   Kar ve havai fişek görüntüsü; ikinci oyuncu (Bora) oturur ve dans eder, bizde görünür; kendi hareketlerimiz sırayla;
//   dans ederken silah gizli, yürüyünce biter ve silah geri gelir; "Şenlik Var" başarımının haberi; sekme ve unvan seçimi.
//   --olum-ozeti eklenirse şehrin dışında bir canavara yürüyüp ölür (canavarların saldırısı yüksek deneme verisiyle hızlı).
//   --yalniz-hava yalnız yağış yükünü ölçer (çizim çağrısı ve üçgen: açık hava, kar, yağmur) ve havai fişeği çeker (--yuksuz: yalnız fişek).
//   Yolda surların dışındaki kar, yağmur da çekilir.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    /// Yağışın çizim yükü: aynı yerden açık hava, kar ve fırtına.
    async Task YagisYuku()
    {
        var acik = HavaDurumu.Sabit;
        foreach (var y in new[] { "açık", "kar", "fırtına" })
        {
            Hava.Dev = y == "kar" ? Hava.Yagis.Kar : Hava.Yagis.Yok;
            HavaDurumu.Sabit = y == "fırtına" ? new() { Tur = HavaDurumu.Turu.Firtina, Siddet = 1f, Islak = 1f } : acik;
            await PollWait(8);
            double cizim = 0, ucgen = 0, sure = 0;
            const int kare = 20;
            for (int i = 0; i < kare; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                cizim += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                ucgen += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
                sure += GetProcessDeltaTime() * 1000;
            }
            GD.Print($"[OTO-TEST] yük {y}: {cizim / kare:0} çizim, {ucgen / kare:0} üçgen, {sure / kare:0} ms");
        }
        Hava.Dev = null;
        HavaDurumu.Sabit = acik;
        await PollWait(6);
    }

    async Task FisekTest()
    {
        HavaiFisek.Dev = true;
        var fisek = (HavaiFisek)GetTree().Root.FindChild("HavaiFisek", true, false);
        int atilan = fisek.Atilan;
        Must(await Until(() => fisek.Atilan >= atilan + 5, 60), "fişekler atılıyor");
        for (int i = 0; i < 4; i++) { await PollWait(0.6); await Shot("fisek_" + i); }
        HavaiFisek.Dev = false;
    }

    async Task BasarimTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        var ben = LocalPlayer.Instance;
        var v = ben.View;
        Must(GameDB.Hareketler.Count >= 6 && GameDB.Basarimlar.Count > 10, $"{GameDB.Hareketler.Count} hareket, {GameDB.Basarimlar.Count} başarım geldi");
        foreach (var h in GameDB.Hareketler) Must(v.HasSkillClip("jest_" + h.Id), h.Id + " klibi var");
        GD.Print($"[OTO-TEST] mevsim: {GameDB.Mevsim?.Name ?? "yok"}, burada {Hava.Haritada(1)}");
        await Shot("sehir_kar");
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--yalniz-hava") >= 0) { if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--yuksuz") < 0) await YagisYuku(); await FisekTest(); return; }

        // İkinci oyuncu.
        string ad = "Bora" + DateTime.UtcNow.Ticks % 10000, user = "bora" + DateTime.UtcNow.Ticks % 1000000;
        var c2 = _bora = new GameClient { LoginHost = client.LoginHost, LoginPort = client.LoginPort, ClientVersion = Settings.ClientVersion };
        await c2.RegisterAsync(user, "sifre123");
        await c2.LoginAsync(user, "sifre123");
        var ch = await c2.CreateCharacterAsync(ad, CharacterClass.ClassMage, client.World.Character.Faction);
        c2.OnWorldUpdate += u => { };
        var gir = c2.EnterWorldAsync(ch.Id);
        while (!gir.IsCompleted) await PollWait(0.1);
        await gir;
        RemoteEntity bora = null;
        Must(await Until(() =>
        {
            foreach (var e in WorldView.Instance.Entities) if (e.DisplayName == ad) bora = e;
            return bora != null;
        }, 15), "Bora görünüyor");
        // Yeni gelenler şehir koruması ve yükleme süresinde hareket edemez.
        c2.SendMapLoaded(1);
        await PollWait(1.5);
        for (int i = 0; i < 12; i++) { c2.SendMove(ben.GlobalPosition.X + 0.25f * (i + 1), ben.GlobalPosition.Z, 180, i < 11); await PollWait(0.12); }
        await PollWait(1);
        c2.Emote("zeybek");
        Must(await Until(() => bora.View?.Jest == "zeybek", 5), "Bora'nın zeybeği görünüyor");

        // Kamera karşıdan yakın baksın.
        var cam = new Camera3D { Fov = 38 };
        GetTree().Root.AddChild(cam);
        void Bak(Node3D kim)
        {
            var on = kim.GlobalTransform.Basis.Z;
            cam.GlobalPosition = kim.GlobalPosition + on * 4.2f + Vector3.Up * 1.7f;
            cam.LookAt(kim.GlobalPosition + Vector3.Up * 1.0f);
        }
        Bak(bora);
        cam.MakeCurrent();
        await PollWait(1.0);
        await Shot("bora_zeybek");
        var haber = new System.Collections.Generic.List<string>();
        client.OnAchievementUnlocked += a => haber.Add(a.Id);
        foreach (var h in GameDB.Hareketler)
        {
            client.Emote(h.Id);
            Must(await Until(() => v.Jest == h.Id, 4), $"{h.Name} başladı");
            Bak(ben);
            await PollWait(h.Id is "selam" ? 0.6 : h.Id is "zafer" ? 0.5 : 1.1);
            bool silah = false;
            foreach (var n in v.FindChildren("*", "MeshInstance3D", true, false))
                if (n is MeshInstance3D { Mesh: not null } mi && mi.IsVisibleInTree() && (mi.Name == "Silah" || mi.GetParent().Name.ToString().Contains("Silah"))) silah = true;
            Must(!silah, "elde silah görünmüyor");
            await Shot("jest_" + h.Id);
            if (h.Loop) continue;
            Must(await Until(() => v.Jest == "", 4), $"{h.Name} kendiliğinden bitti");
            await PollWait(0.5);
        }
        Must(v.Jest == "otur", "oturma sürüyor");
        cam.QueueFree();
        CameraRig.Instance.GetViewport().GetCamera3D()?.MakeCurrent();
        await PollWait(0.3);
        await Shot("sehir_oturan");
        var bas = ben.GlobalPosition;
        // Yürümek hareketi bitirir, silah geri gelir.
        OtoYuruyus.Instance.KahyayaGit();
        Must(await Until(() => v.Jest == "" && ben.GlobalPosition.DistanceTo(bas) > 0.5f, 8), "yürüyünce kalktı");
        OtoYuruyus.Instance.Birak();
        Must(await Until(() => haber.Contains("hareket"), 15), "Şenlik Var başarımı geldi");
        await Until(() => hud.Kutlama.Gorunen.StartsWith("Başarım"), 6);
        await PollWait(0.4);
        await Shot("basarim_haberi");

        // Hareket menüsü.
        hud.Chat.Hareketler.AcKapat();
        await PollWait(0.4);
        Must(hud.Chat.Hareketler.Visible && GetViewport().GetVisibleRect().Encloses(hud.Chat.Hareketler.GetGlobalRect()), $"hareket menüsü ekranda {hud.Chat.Hareketler.GetGlobalRect()}");
        await Shot("hareket_menusu");
        hud.Chat.Hareketler.AcKapat();

        // Başarımlar sekmesi ve unvan.
        hud.Quests.OpenAchievements();
        Must(await Until(() => client.Achievements != null, 5), "başarım listesi geldi");
        await PollWait(0.6);
        await Shot("basarimlar");
        if (client.Achievements.Titles.Count > 0)
        {
            string u = client.Achievements.Titles[0];
            client.SelectTitle(u);
            Must(await Until(() => client.Achievements.Title == u, 5), "unvan seçildi: " + u);
            await PollWait(0.6);
            await Shot("unvan_secili");
        }
        hud.CloseWindows();
        await PollWait(0.8);
        await Shot("unvan_basta");

        await FisekTest();

        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--olum-ozeti") >= 0)
        {
            DeathRecap son = null;
            client.OnDeathRecap += r => son = r;
            OtoYuruyus.Instance.CanavaraGit("boz_kurt", 0, "deneme");
            var yer = ben.GlobalPosition;
            await Until(() => ben.GlobalPosition.DistanceTo(yer) > 95f || client.Me.Dead, 40);
            await Shot("kir_kar");
            var acik = HavaDurumu.Sabit;
            Hava.Dev = Hava.Yagis.Yok;
            HavaDurumu.Sabit = new() { Tur = HavaDurumu.Turu.Yagmur, Siddet = 1f, Islak = 1f };
            await PollWait(10);
            await Shot("kir_yagmur");
            Hava.Dev = null;
            HavaDurumu.Sabit = acik;
            Must(await Until(() => client.Me.Dead && son != null, 120), "öldün, özet geldi");
            GD.Print("[OTO-TEST] özet: " + son);
            await PollWait(1.0);
            await Shot("olum_ozeti");
            client.Revive();
            await Until(() => !client.Me.Dead, 10);
        }
        GD.Print("[OTO-TEST] BAŞARILI");
    }
}
