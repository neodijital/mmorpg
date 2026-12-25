// Arkadaş listesi ve posta denemesi (DevAutomation, --sosyal): oyuna girer (--isim=Yavuz, GM), aynı süreçte ikinci
// bir oyuncuyu (Bora, ayrı GameClient) sokar ve uçtan uca dener:
//   arkadaşlık isteği paneli → kabul → Arkadaşlar penceresi; posta yazma (eşya + Gold) → Bora alır;
//   Bora'dan yazı postası → bildirim ve menü rozeti → Posta penceresi; engelleme → Bora'nın özel mesajı gelmez.
// Sunucu deneme verisiyle çalışmalı: gm.karakterler'de Bora da olsun (ek göndermek için 20. seviye),
// takas.guven.en_az_oyun_saati 0 olsun (yeni karakter Gold gönderebilsin).

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    GameClient _bora;

    async Task PollWait(double seconds)
    {
        double end = Time.GetTicksMsec() / 1000.0 + seconds;
        while (Time.GetTicksMsec() / 1000.0 < end)
        {
            _bora?.Poll();
            await Wait(0.05);
        }
    }

    async Task<bool> Until(Func<bool> ok, double seconds)
    {
        double end = Time.GetTicksMsec() / 1000.0 + seconds;
        while (!ok() && Time.GetTicksMsec() / 1000.0 < end) await PollWait(0.1);
        return ok();
    }

    static void Must(bool ok, string what)
    {
        if (!ok) throw new Exception(what);
        GD.Print("[OTO-TEST] tamam: " + what);
    }

    async Task SocialTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        string me = client.World.Character.Name;

        // İkinci oyuncu: ayrı bağlantı, aynı ırk.
        _bora = new GameClient { LoginHost = client.LoginHost, LoginPort = client.LoginPort, ClientVersion = Settings.ClientVersion };
        string user = "bora" + (DateTime.UtcNow.Ticks % 1000000);
        await _bora.RegisterAsync(user, "sifre123");
        await _bora.LoginAsync(user, "sifre123");
        var bc = await _bora.CreateCharacterAsync("Bora", CharacterClass.ClassWarrior, client.World.Character.Faction);
        var enter = _bora.EnterWorldAsync(bc.Id);
        while (!enter.IsCompleted) await PollWait(0.1);
        await enter;
        Must(await Until(() => _bora.Me != null, 10), "Bora oyuna girdi");
        FriendInvite boraInv = null;
        MailNotice boraMail = null;
        var boraWhispers = new List<string>();
        _bora.OnFriendInvite += inv => boraInv = inv;
        _bora.OnMailNotice += n => { if (!string.IsNullOrEmpty(n.FromName)) boraMail = n; };
        var myWhispers = new List<string>();
        client.OnChat += m => { if (m.Channel == ChatChannel.ChatWhisper && m.FromName == "Bora") myWhispers.Add(m.Text); };

        // 1) Bora istek atar: bizde panel çıkar, kabul ederiz.
        _bora.FriendAdd(me);
        Must(await Until(() => hud.FriendInvite.Visible, 5), "arkadaşlık isteği paneli çıktı");
        await Shot("arkadas_istegi");
        hud.FriendInvite.Reply(true);
        Must(await Until(() => client.Friends != null && client.Friends.Friends.Count == 1 && client.Friends.Friends[0].Online, 5), "Bora listede, çevrimiçi");

        hud.ToggleMenu();
        await PollWait(0.5);
        await Shot("menu_arkadas_posta");
        hud.ToggleMenu();
        hud.Friends.Request();
        await PollWait(0.8);
        await Shot("arkadaslar_penceresi");
        hud.Friends.Close();

        // 2) Bora'ya eşya ve Gold gönder (GM: /gold, /ver).
        client.SendChat(ChatChannel.ChatLocal, "/gold 500000", "");
        await PollWait(1.5);
        client.SendChat(ChatChannel.ChatLocal, "/ver 20 kucuk_can_iksiri", "");
        await PollWait(1.5);
        client.SendChat(ChatChannel.ChatLocal, "/ver tepegoz_baltasi", "");
        Must(await Until(() => client.Inventory != null && client.Inventory.Items.Count >= 2 && client.Me.Gold >= 500000, 5), "çantaya eşya ve Gold geldi");
        hud.MailWin.ComposeTo("Bora");
        await PollWait(0.6);
        SetCompose(hud.MailWin, "Hediye", "Yolun açık olsun! İksirler ve balta senin.", "25000");
        foreach (var it in client.Inventory.Items) hud.MailWin.TestAttach(it.Slot);
        await PollWait(0.6);
        await Shot("posta_yaz");
        MailSendResult sent = null;
        client.OnMailSendResult += r => sent = r;
        hud.MailWin.TestSend();
        Must(await Until(() => sent != null, 5) && sent.Ok, "posta gönderildi: " + sent?.Message);
        Must(await Until(() => boraMail != null && _bora.UnreadMail == 1, 5), "Bora'ya bildirim geldi");
        await PollWait(0.6);
        await Shot("posta_gonderildi");
        hud.MailWin.Close(); // açık gelen kutusu yeni postayı hemen okundu sayar

        // Bora alır.
        _bora.MailListRequest();
        Must(await Until(() => _bora.Mail != null && _bora.Mail.Mails.Count == 1, 5), "Bora posta kutusunu gördü");
        long boraGold = _bora.Me.Gold;
        _bora.MailTake(_bora.Mail.Mails[0].Id, 0, true);
        Must(await Until(() => _bora.Me.Gold == boraGold + 25000 && _bora.Inventory.Items.Count >= 2, 5), "Bora ekleri aldı");

        // 3) Bora yazı postası atar: bize bildirim ve rozet.
        int pot = -1;
        foreach (var it in _bora.Inventory.Items) if (it.ItemId == "kucuk_can_iksiri") pot = it.Slot;
        _bora.MailSend(me, "Teşekkürler", "Çok sağ ol, akşam Jungle'a gelir misin? İksirlerin yarısı sende kalsın.", 5000,
            pot >= 0 ? new[] { (pot, 5) } : Array.Empty<(int, int)>());
        Must(await Until(() => client.UnreadMail == 1, 5), "bize yeni posta geldi");
        await PollWait(0.3);
        await Shot("yeni_posta_bildirimi");
        hud.ToggleMenu();
        await PollWait(0.5);
        await Shot("menu_posta_rozeti");
        hud.ToggleMenu();
        hud.MailWin.Request();
        await PollWait(1.0);
        await Shot("posta_kutusu");
        Must(await Until(() => client.UnreadMail == 0, 5), "posta okununca rozet söndü");
        await PollWait(0.4);
        await Shot("posta_okundu");
        long g0 = client.Me.Gold;
        hud.MailWin.TestTakeAll();
        Must(await Until(() => client.Me.Gold == g0 + 5000, 5), "Bora'nın ekleri alındı");
        await PollWait(0.5);
        await Shot("posta_ekler_alindi");
        hud.MailWin.Close();

        // 4) Bora çıkınca liste çevrimdışı gösterir.
        // 5) Engelle: Bora'nın özel mesajı gelmez.
        client.Block("Bora");
        Must(await Until(() => client.Friends.Blocked.Count == 1 && client.Friends.Friends.Count == 0, 5), "Bora engellendi, arkadaşlık bitti");
        _bora.SendChat(ChatChannel.ChatWhisper, "selam?", me);
        await PollWait(1.0);
        Must(myWhispers.Count == 0, "engellenenin özel mesajı gelmedi");
        hud.Friends.Request();
        hud.Friends.TestShowBlocked();
        await PollWait(0.6);
        await Shot("engellenenler");
        client.Unblock(client.Friends.Blocked[0].CharacterId);
        Must(await Until(() => client.Friends.Blocked.Count == 0, 5), "engel kalktı");
        _bora.FriendAdd(me);
        Must(await Until(() => client.Friends.Requests.Count == 1, 5), "istek listede bekliyor");
        hud.FriendInvite.Visible = false;
        hud.Friends.TestShowFriends();
        await PollWait(0.5);
        await Shot("bekleyen_istek");
        client.FriendReply("Bora", true);
        Must(await Until(() => client.Friends.Friends.Count == 1, 5), "yeniden arkadaş");
        _bora.Logout();
        Must(await Until(() => client.Friends.Friends.Count == 1 && !client.Friends.Friends[0].Online, 10), "Bora çevrimdışı görünüyor");
        await PollWait(0.5);
        await Shot("arkadas_cevrimdisi");
        hud.Friends.Close();
        GD.Print("[OTO-TEST] SOSYAL BAŞARILI");
    }

    static void SetCompose(MailWindow w, string subject, string body, string gold) => w.TestFill(subject, body, gold);
}
