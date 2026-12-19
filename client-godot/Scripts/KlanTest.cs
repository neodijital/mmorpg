// Klan denemesi (DevAutomation): --oto-test --klan --isim=Yavuz
//   GM karakteriyle (Yavuz, 60. sv) oyuna girer: Klan Bilgisi'ni klansız açar (kurma formu), Gold verip klan kurar,
//   üyeler sekmesi, /klanxp ile 3. seviye, bağış (sınır sayacı), /klanpara ile dükkândan alım, /k sohbet ve adın
//   altındaki klan adının ekran görüntülerini alır. Sunucu gerekir (godot-test-ortami notu). 1280x720'de ~3 dk.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KlanTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 1800 && !WorldBuilder.TumuKuruldu; i++) await Wait(0.1);
        await Wait(2.0);
        async Task Gm(string cmd) { client.SendChat(ChatChannel.ChatLocal, cmd); await Wait(1.0); }

        hud.Clan.Request();
        for (int i = 0; i < 50 && client.Clan == null; i++) await Wait(0.1);
        if (client.Clan == null) throw new Exception("ClanInfo gelmedi");
        await Wait(0.5);
        await Shot("klan_kurma_formu");

        await Gm("/gold 50000000");
        string name = "Kurt Ordusu " + (DateTime.UtcNow.Ticks % 100);
        client.ClanCreate(name);
        for (int i = 0; i < 50 && !client.InClan; i++) await Wait(0.1);
        if (!client.InClan) throw new Exception("klan kurulamadı");
        GD.Print($"[OTO-TEST] klan: {client.Clan.Name} sv {client.Clan.Level}, gold {client.Me?.Gold}");
        await Wait(0.5);
        await Shot("klan_uyeler");

        await Gm("/klanxp 7800");
        hud.Clan.ShowTab(1);
        client.ClanDonate(2);
        await Wait(1.0);
        if (client.Clan.DonationsLeft != client.Clan.DailyDonations - 1) throw new Exception("bağış sayılmadı");
        GD.Print($"[OTO-TEST] klan: bağıştan sonra sv {client.Clan.Level}, XP {client.Clan.Xp}, para {client.Clan.Points}");
        await Shot("klan_bagis");

        await Gm("/klanpara 400");
        hud.Clan.ShowTab(2);
        client.ClanShopBuy("gumus_kutu");
        await Wait(1.0);
        await Shot("klan_dukkan");

        hud.Clan.ShowTab(0);
        hud.Clan.Close();
        client.SendChat(ChatChannel.ChatClan, "Selam klan!");
        await Wait(1.5);
        await Shot("klan_sohbet_ad");
        GD.Print("[OTO-TEST] klan: bitti");
    }
}
