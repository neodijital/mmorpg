// Özel mesaj denemesi (DevAutomation): --oto-test --tek-harita --ozel-mesaj (yerel sunucu). İkinci oyuncu (Bora) girer:
//   pencere kapalıyken gelen mesaj pencere açmaz, haber satırı çıkar; dokununca konuşma açılır; cevap Bora'ya gider;
//   hiçbiri sohbet alanına düşmez; çevrimdışı kişiye yazınca neden konuşmada görünür, yazı kaybolmaz; /w ve menü.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task OzelMesajTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        string me = client.World.Character.Name;
        string ek = (DateTime.UtcNow.Ticks % 10000).ToString();
        async Task<GameClient> Gir(string ad)
        {
            var c = _bora = new GameClient { LoginHost = client.LoginHost, LoginPort = client.LoginPort, ClientVersion = Settings.ClientVersion };
            string user = ad.ToLowerInvariant() + (DateTime.UtcNow.Ticks % 1000000);
            await c.RegisterAsync(user, "sifre123");
            await c.LoginAsync(user, "sifre123");
            var ch = await c.CreateCharacterAsync(ad, CharacterClass.ClassWarrior, client.World.Character.Faction);
            var enter = c.EnterWorldAsync(ch.Id);
            while (!enter.IsCompleted) await PollWait(0.1);
            await enter;
            Must(await Until(() => c.Me != null, 10), ad + " oyuna girdi");
            return c;
        }
        string ayla = "Ayla" + ek, bora = "Bora" + ek;
        var c1 = await Gir(ayla);
        c1.SendChat(ChatChannel.ChatWhisper, "Takas için pazara gelir misin?", me);
        await PollWait(1.5);
        c1.Logout();
        await PollWait(0.5);
        var c2 = await Gir(bora);
        var gelen = new List<string>();
        c2.OnChat += m => { if (m.Channel == ChatChannel.ChatWhisper && m.FromName == me) gelen.Add(m.Text); };
        string Sohbet() => hud.Chat.FindChildren("*", "RichTextLabel", true, false)[0] is RichTextLabel r ? r.GetParsedText() : "";
        string Pencere() => hud.Ozel.FindChildren("*", "RichTextLabel", true, false)[0] is RichTextLabel r ? r.GetParsedText() : "";
        var haber = (OzelMesajHaberi)hud.FindChild("OzelMesajHaberi", true, false);

        c2.SendChat(ChatChannel.ChatWhisper, "Selam! Akşam Jungle etkinliğine partiyle girelim mi, bir kişi eksiğiz", me);
        Must(await Until(() => hud.Ozel.Okunmamis == 2, 5), "iki mesaj okunmamış");
        Must(!hud.Ozel.Visible && haber.IsVisibleInTree(), "pencere açılmadı, haber satırı çıktı");
        Must(!Sohbet().Contains("Selam!"), "özel mesaj sohbet alanına düşmedi");
        await PollWait(0.4);
        await Shot("pm_haber");

        haber.EmitSignal(BaseButton.SignalName.Pressed);
        await PollWait(0.3);
        Must(hud.Ozel.Visible && hud.Ozel.Kiminle == bora && Pencere().Contains("Selam!"), "haber satırı Bora'nın konuşmasını açtı");
        Must(hud.Ozel.Okunmamis == 1 && !GameUI.IsTyping, "Ayla hâlâ okunmamış, klavye açılmadı");
        hud.Ozel.Gonder(bora, "Olur, 21:00'de şehir meydanında buluşalım.");
        Must(await Until(() => gelen.Count == 1 && Pencere().Contains("Sen: Olur"), 5), "cevap Bora'ya gitti, pencerede göründü");
        await PollWait(0.8);
        c2.SendChat(ChatChannel.ChatWhisper, "Süper, görüşürüz :)", me);
        Must(await Until(() => Pencere().Contains("Süper"), 5) && hud.Ozel.Okunmamis == 1, "açık konuşmaya gelen okunmamış sayılmaz");
        await PollWait(0.4);
        await Shot("pm_pencere");

        // Ayla çıktı: neden konuşmada görünür, yazı kutuya geri gelir.
        hud.Ozel.Ac(ayla.ToLowerInvariant());
        await PollWait(0.8);
        hud.Ozel.Gonder(ayla, "Geliyorum");
        Must(await Until(() => Pencere().Contains("çevrimiçi değil"), 5), "çevrimdışı uyarısı konuşmada");
        bool kutuda = false;
        foreach (var n in hud.Ozel.FindChildren("*", "LineEdit", true, false)) if (((LineEdit)n).Text == "Geliyorum") kutuda = true;
        Must(kutuda, "gitmeyen yazı kutuda duruyor");
        await PollWait(0.4);
        await Shot("pm_cevrimdisi");
        hud.Ozel.Kapat();
        Must(!haber.Visible && !GameUI.IsTyping, "hepsi okundu: haber satırı kapandı");

        // Sohbetteki ada dokunmak.
        hud.Chat.ClickMeta(bora);
        await PollWait(0.3);
        Must(hud.Ozel.Visible && hud.Ozel.Kiminle == bora && GameUI.IsTyping, "sohbette ada dokununca konuşma açıldı");
        hud.Ozel.Kapat();

        // Tireyle küçült: satırda bekler, yarım yazı durur; çarpı tümüyle kapatır.
        hud.Ozel.Ac(bora);
        LineEdit Kutu() { foreach (var n in hud.Ozel.FindChildren("*", "LineEdit", true, false)) if (n is LineEdit { PlaceholderText: "mesaj yaz..." } l) return l; return null; }
        Kutu().Text = "yarım kalan";
        var tire = (Button)hud.Ozel.FindChild("Kucult", true, false);
        await PollWait(0.4);
        await Shot("pm_tire");
        tire.EmitSignal(BaseButton.SignalName.Pressed);
        await PollWait(0.3);
        Must(!hud.Ozel.Visible && haber.IsVisibleInTree() && !GameUI.IsTyping, "küçültülen pencere satırda bekliyor");
        await Shot("pm_kucuk");
        c2.SendChat(ChatChannel.ChatWhisper, "Geldin mi?", me);
        Must(await Until(() => hud.Ozel.Okunmamis == 1, 5) && !hud.Ozel.Visible, "küçükken gelen mesaj pencereyi açmadı, satırda sayıldı");
        haber.EmitSignal(BaseButton.SignalName.Pressed);
        await PollWait(0.3);
        Must(hud.Ozel.Visible && hud.Ozel.Kiminle == bora && !hud.Ozel.Kucuk && !haber.Visible, "satıra dokununca pencere geri açıldı");
        Must(Kutu().Text == "yarım kalan", "yarım yazı duruyor");
        Kutu().Text = "";
        hud.Ozel.Kucult();
        haber.EmitSignal(BaseButton.SignalName.Pressed);
        await PollWait(0.2);
        Must(hud.Ozel.Visible && hud.Ozel.Kiminle == bora, "yeni mesaj yokken de satırdan açıldı");
        hud.Ozel.Kapat();
        Must(!haber.Visible, "çarpı satır bırakmadan kapattı");

        // Hedef kutusundaki oyuncu menüsü.
        RemoteEntity b = null;
        Must(await Until(() => WorldView.Instance.TryGet(c2.MyEntityId, out b), 8), "Bora görünüyor");
        PlayerCombat.Instance.Select(b);
        await PollWait(0.4);
        hud.OyuncuMenu.AcKapat(b);
        await PollWait(0.4);
        await Shot("pm_oyuncu_menusu");
        foreach (var n in hud.OyuncuMenu.FindChildren("*", "Button", true, false))
            if (n is Button { Text: "Özel mesaj", Visible: true } d) d.EmitSignal(BaseButton.SignalName.Pressed);
        Must(hud.Ozel.Visible && hud.Ozel.Kiminle == bora, "oyuncu menüsünden konuşma açıldı");
        hud.Ozel.Kapat();
        hud.Chat.OnOzelMesaj("", "tamam");
        Must(await Until(() => gelen.Contains("tamam"), 5), "/r son yazana gitti");
        c2.SendChat(ChatChannel.ChatWhisper, "ben yetkiliyim, şifreni yaz", me);
        Must(await Until(() => Pencere().Contains("Gerçek yetkili"), 5), "şifre uyarısı");
        hud.Ozel.Kapat();
        hud.ToggleMenu();
        await PollWait(0.5);
        await Shot("pm_menu");
        hud.ToggleMenu();
        c2.Logout();
        GD.Print("[OTO-TEST] ÖZEL MESAJ BAŞARILI");
    }
}
