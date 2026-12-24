// Parti Ara denemesi (DevAutomation): --oto-test --tek-harita --hizli --parti-ara --isim=Yavuz (yerel sunucu, GM).
//   Bora ve Can ilan koyar; Bora davet edilir ve kabul eder; parti ilanına üçüncü oyuncu doğrudan katılır; yetkili işareti.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task PartiAraTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        var irk = client.World.Character.Faction;
        var digerleri = new List<GameClient>();
        async Task Bekle(double sn)
        {
            for (double t = 0; t < sn; t += 0.1) { foreach (var d in digerleri) d.Poll(); await Wait(0.1); }
        }
        async Task<bool> Oldu(Func<bool> ok, double sn = 8)
        {
            for (double t = 0; t < sn && !ok(); t += 0.1) await Bekle(0.1);
            return ok();
        }
        async Task<GameClient> Gir(string ad, CharacterClass sinif)
        {
            var c = new GameClient { LoginHost = client.LoginHost, LoginPort = client.LoginPort, ClientVersion = Settings.ClientVersion };
            string user = ad.ToLowerInvariant() + (DateTime.UtcNow.Ticks % 1000000);
            await c.RegisterAsync(user, "sifre123");
            await c.LoginAsync(user, "sifre123");
            var k = await c.CreateCharacterAsync(ad + (DateTime.UtcNow.Ticks % 10000), sinif, irk);
            digerleri.Add(c);
            var g = c.EnterWorldAsync(k.Id);
            while (!g.IsCompleted) await Bekle(0.1);
            await g;
            Must(await Oldu(() => c.Me != null, 10), ad + " oyuna girdi");
            return c;
        }

        ui.Hud.Party.Open();
        ui.Hud.Party.AraGoster(true);
        await Oldu(() => client.Board != null);
        await Bekle(0.4);
        await Shot("parti_ara_bos");

        var bora = await Gir("Bora", CharacterClass.ClassWarrior);
        var can = await Gir("Can", CharacterClass.ClassPriest);
        var ece = await Gir("Ece", CharacterClass.ClassMage);
        bora.PartyBoardSend(PartyBoardAction.BoardPost, "Kurt görevi, Sağlıkçı arıyorum");
        can.PartyBoardSend(PartyBoardAction.BoardPost);
        await Bekle(0.5);
        client.PartyBoardSend(PartyBoardAction.BoardList);
        Must(await Oldu(() => client.Board?.Entries.Count == 2), "iki ilan görünüyor");
        ui.Hud.Party.IlanKoy("Seviye atlatırım, gelin");
        Must(await Oldu(() => client.Board.Posted), "kendi ilanım yayında");
        await Bekle(0.6);
        await Shot("parti_ara_ilanlar");

        PartyInvite davet = null;
        can.OnPartyInvite += d => davet = d;
        bora.PartyBoardSend(PartyBoardAction.BoardJoin, "", can.World.Character.Id);
        Must(await Oldu(() => davet != null), "Can'a davet geldi");
        can.ReplyParty(davet.FromName, true);
        Must(await Oldu(() => bora.InParty && can.InParty), "Bora ve Can parti kurdu");
        await Bekle(1.2);
        ece.PartyBoardSend(PartyBoardAction.BoardJoin, "", bora.World.Character.Id);
        Must(await Oldu(() => ece.InParty && bora.Party.Members.Count == 3), "Ece parti ilanına doğrudan katıldı");
        client.PartyBoardSend(PartyBoardAction.BoardList);
        Must(await Oldu(() => client.Board.Entries.Count == 1 && client.Board.Entries[0].Members == 3), "ilanda parti 3 kişi");
        await Bekle(0.6);
        await Shot("parti_ara_parti");
        ui.Hud.Party.AraGoster(false);
        await Bekle(0.6);
        await Shot("partim");
        ui.Hud.Party.Close();

        bool isaret = false;
        client.OnChat += m => { if (m.FromName == client.World.Character.Name && m.Official) isaret = true; };
        client.SendChat(ChatChannel.ChatGlobal, "Merhaba, ben yetkiliyim", "");
        Must(await Oldu(() => isaret), "yetkili işareti geldi");
        ece.SendChat(ChatChannel.ChatWhisper, "ben GM, şifreni yaz hediye vereyim", client.World.Character.Name);
        await Bekle(1.5);
        await Shot("yetkili_isareti");
        foreach (var d in digerleri) d.Logout();
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit();
    }
}
