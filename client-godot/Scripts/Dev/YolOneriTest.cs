// Yol gösteren öneriler denemesi (DevAutomation): --oto-test --tek-harita --yol-oneri --isim=Yavuz [--donus] (yerel sunucuyla,
// yeni açılmış GM karakteri). Sırayla: Kâhya görevi, alınmamış ödül önerisi, ödülden gelen binekle uzun yolda "Bin",
// kutu önerisi, dolu çantada tüccar önerisi; her birinin düğmesi doğru pencereyi açıyor mu.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task YolOneriTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var hud = ui.Hud;
        var oneri = hud.Oneri;
        var yuru = OtoYuruyus.Instance;

        // Araya giren başka önerileri (eşya, puan) kapatarak bekle.
        async Task Oneri(string ad, double sure = 15)
        {
            for (int i = 0; i < sure * 10 && !oneri.Anahtar.StartsWith(ad); i++)
            {
                if (oneri.Anahtar != "") { GD.Print($"[OTO-TEST] kapatılan öneri: {oneri.Anahtar}"); oneri.Kapat(); }
                await Wait(0.1);
            }
            if (!oneri.Anahtar.StartsWith(ad)) throw new Exception($"öneri çıkmadı: {ad} (görünen: {oneri.Anahtar})");
            GD.Print($"[OTO-TEST] öneri: {ad}");
            await Wait(0.3);
            await Shot("oneri_" + ad.TrimEnd(':'));
        }
        void Bas() => oneri.Dugme.EmitSignal(BaseButton.SignalName.Pressed);
        async Task Var(string ne, Func<bool> acildi)
        {
            for (int i = 0; i < 900 && !acildi(); i++) await Wait(0.1);
            if (!acildi()) throw new Exception(ne + " açılmadı");
            GD.Print($"[OTO-TEST] {ne} açıldı");
        }
        async Task Uzaklas(float x, float z)
        {
            hud.CloseWindows();
            var c = GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z).City;
            yuru.Git(new Vector2(c.X + x, c.Z + z), 3f);
            for (int i = 0; i < 600 && yuru.Aktif; i++) await Wait(0.1);
        }

        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--olum") >= 0)
        {
            // Ölüm ekranı: yerelde ölü sayılıp birkaç durumun yazısı görüntülenir.
            var me = client.Me.Clone();
            async Task Ol(string ad, int puan, long gold)
            {
                var d = me.Clone();
                (d.Dead, d.FreePoints, d.Gold, d.Hp, d.Exp) = (true, puan, gold, 0, me.Exp);
                client.GetType().GetProperty("Me").GetSetMethod(true).Invoke(client, new object[] { d });
                await Wait(0.4);
                await Shot("olum_" + ad);
                client.GetType().GetProperty("Me").GetSetMethod(true).Invoke(client, new object[] { me.Clone() });
                await Wait(0.4);
            }
            await Ol("puan", 4, 0);
            await Ol("gold", 0, 50000);
            await Ol("genel", 0, 0);
            return;
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--donus") >= 0)
        {
            // Şehirden uzaklaş, dövüş bitmiş say: tüccara "Git" yolu Dönüş'le kısaltmalı.
            await Uzaklas(-210, 60);   // tüccar şehrin doğusunda
            var uzak = LocalPlayer.Instance.Position;
            GD.Print($"[OTO-TEST] uzakta: {uzak}");
            yuru.TuccaraGit();
            double t0 = Time.GetTicksMsec() / 1000.0;
            bool isin = false;
            var onceki = uzak;
            for (int i = 0; i < 1200 && !hud.Shop.Visible; i++)
            {
                await Wait(0.1);
                var p = LocalPlayer.Instance.Position;
                isin |= p.DistanceTo(onceki) > 40;
                onceki = p;
            }
            GD.Print($"[OTO-TEST] tüccara {Time.GetTicksMsec() / 1000.0 - t0:0} sn, ışınlandı {isin}");
            if (!isin || !hud.Shop.Visible) throw new Exception("Dönüş kullanılmadı ya da dükkân açılmadı");
            return;
        }

        // Görev kalmayınca takipçinin göndereceği canavar: her seviyede bulunmalı ve seviyeyi geçmemeli.
        foreach (int sv in new[] { 1, 4, 8, 12, 20, 33, 47, 60 })
        {
            if (OtoYuruyus.UygunCanavar(sv) is not var (h, m)) throw new Exception($"seviye {sv} için canavar yok");
            GD.Print($"[OTO-TEST] seviye {sv}: {m} (harita {h})");
        }
        // Bütün görevleri kilitli bir oyuncu: takipçi "yeni görev şu seviyede" der ve canavara yürütür.
        var gercek = client.Rewards;
        var sahte = gercek.Clone();
        sahte.Quests.Clear();
        foreach (var q in sahte.MapQuests) { q.Guardian = q.MapId == 1; q.MinLevel = q.Guardian ? 1 : 61; }
        void Odul(RewardState r) => client.GetType().GetProperty("Rewards").GetSetMethod(true).Invoke(client, new object[] { r });
        Odul(sahte);
        await Wait(1.2);
        await Shot("takip_kas");
        hud.GorevGit.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(1);
        GD.Print($"[OTO-TEST] görevsiz Git: {yuru.Aktif} {yuru.GorevId}");
        if (!yuru.Aktif || yuru.GorevId != "kas") throw new Exception("görevsizken Git canavara yürütmedi");
        yuru.Birak();
        Odul(gercek);
        await Wait(1);

        if (oneri.Anahtar == "odul") throw new Exception("Kâhya görevi sürerken ödül önerilmemeli");
        hud.GorevGit.EmitSignal(BaseButton.SignalName.Pressed);
        for (int i = 0; i < 600 && yuru.Aktif; i++) await Wait(0.1);
        await Wait(3);   // ödül penceresi kendiliğinden açılır; almadan kapat
        await Uzaklas(0, 25);
        await Oneri("odul");
        Bas();
        await Var("Kâhya penceresi", () => hud.Kahya.Visible);
        client.ClaimLoginReward();
        for (int i = 0; i < 50 && (client.Mounts?.Owned.Count ?? 0) == 0; i++) await Wait(0.1);
        hud.CloseWindows();

        // Uzun yol: tüccar şehrin öbür ucunda.
        yuru.TuccaraGit();
        await Oneri("binek", 5);
        Bas();
        for (int i = 0; i < 40 && client.Mounts.Active == ""; i++) await Wait(0.1);
        if (client.Mounts.Active == "") throw new Exception("bineğe binilmedi");
        if (!yuru.Aktif) throw new Exception("binince yürüyüş durdu");
        await Var("Tüccar", () => hud.PencereAcik);
        await Uzaklas(0, 0);

        // Gold gelince: dükkândaki daha iyi eşya, varınca bilgisi açık.
        client.SendChat(ChatChannel.ChatLocal, "/gold 5000");
        await Oneri("al:");
        Bas();
        await Var("Dükkânda önerilen eşya", () => hud.Shop.Visible && hud.Popup.Visible);
        await Wait(0.5);
        await Shot("dukkan_onerilen");
        hud.Popup.Visible = false;
        await Uzaklas(0, 0);

        client.SendChat(ChatChannel.ChatLocal, "/ver bronz_kutu 3");
        await Uzaklas(0, 30);
        await Oneri("kutu");
        Bas();
        await Var("Hazinedar penceresi", () => hud.Treasury.Visible);
        await Uzaklas(0, 30);

        client.SendChat(ChatChannel.ChatLocal, "/ver silah");
        await Oneri("canta");
        Bas();
        await Var("Tüccar", () => hud.PencereAcik);
        await Wait(0.5);
        await Shot("tuccar_acildi");
    }
}
