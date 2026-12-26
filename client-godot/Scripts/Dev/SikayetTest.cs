// Şikâyet ve ceza denemesi (DevAutomation): --oto-test --tek-harita --hizli --sikayet --isim=Yavuz (yerel sunucu, GM).
//   İkinci oyuncu (Bora) girer; dokunup şikâyet et → GM listesinde kanıtıyla görünür; susturulan yazamaz; süzgeç;
//   Destek sayfası; hesabı kapatılan Bora giriş ekranında sebebi görür ve itiraz eder; GM cevaplar.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task SikayetTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        string me = client.World.Character.Name;
        var bilgi = new List<string>();
        var genel = new List<string>();
        client.OnChat += m => { if (m.Channel == ChatChannel.ChatSystem) bilgi.Add(m.Text); else if (m.Channel == ChatChannel.ChatGlobal) genel.Add(m.Text); };
        bool Gordu(string s) => bilgi.Exists(x => x.Contains(s));
        void Gm(string komut) => client.SendChat(ChatChannel.ChatLocal, komut, "");

        _bora = new GameClient { LoginHost = client.LoginHost, LoginPort = client.LoginPort, ClientVersion = Settings.ClientVersion };
        string user = "bora" + (DateTime.UtcNow.Ticks % 1000000), ad = "Bora" + (DateTime.UtcNow.Ticks % 10000);
        await _bora.RegisterAsync(user, "sifre123");
        await _bora.LoginAsync(user, "sifre123");
        var bc = await _bora.CreateCharacterAsync(ad, CharacterClass.ClassWarrior, client.World.Character.Faction);
        var enter = _bora.EnterWorldAsync(bc.Id);
        while (!enter.IsCompleted) await PollWait(0.1);
        await enter;
        Must(await Until(() => _bora.Me != null, 10), "Bora oyuna girdi");
        var boraHata = new List<string>();
        _bora.OnServerError += e => boraHata.Add(e.Message);

        // Süzgeç: küfür yıldızlanır, reklam gitmez.
        _bora.SendChat(ChatChannel.ChatGlobal, "siktir git", "");
        Must(await Until(() => genel.Exists(x => x.Contains('*')), 5), "küfür yıldızlandı: " + string.Join("|", genel));
        await PollWait(1);
        _bora.SendChat(ChatChannel.ChatGlobal, "ucuz gold www.goldcu.com", "");
        Must(await Until(() => boraHata.Count == 1, 5) && !genel.Exists(x => x.Contains("gold")), "reklam gitmedi: " + string.Join("|", boraHata));

        // Dokun ve şikâyet et.
        RemoteEntity b = null;
        Must(await Until(() => WorldView.Instance.TryGet(_bora.MyEntityId, out b), 8), "Bora görünüyor");
        PlayerCombat.Instance.Select(b);
        await PollWait(0.6);
        // Oyuncu seçilince ekrana düğme çıkmaz; hedef kutusuna dokununca menü açılır, dışarı dokununca kapanır.
        Must(!hud.OyuncuMenu.Visible && hud.HedefDugmesi.IsVisibleInTree(), "seçince menü kapalı");
        await Shot("hedef_menusuz");
        await Tap(hud.HedefDugmesi.GetGlobalRect().GetCenter());
        Must(await Until(() => hud.OyuncuMenu.Visible, 3), "kutuya dokununca menü açıldı");
        await PollWait(0.3);
        await Shot("hedef_menusu");
        await Tap(hud.GetGlobalRect().Size * new Vector2(0.62f, 0.6f));
        Must(await Until(() => !hud.OyuncuMenu.Visible, 3), "dışarı dokununca kapandı");
        PlayerCombat.Instance.Select(b);
        await PollWait(0.3);
        await Tap(hud.HedefDugmesi.GetGlobalRect().GetCenter());
        await PollWait(0.3);
        Button sikayet = null;
        foreach (var n in hud.OyuncuMenu.FindChildren("*", "Button", true, false)) if (n is Button { Text: "Şikâyet" } d) sikayet = d;
        await Tap(sikayet.GetGlobalRect().GetCenter());
        Must(await Until(() => ui.Yazi.IsVisibleInTree(), 3) && !hud.OyuncuMenu.Visible, "menüden şikâyet kutusu açıldı");
        await PollWait(0.3);
        await Shot("sikayet_bos");
        ui.Yazi.Sec(0);
        ui.Yazi.YaziYaz("Genel sohbette küfrediyor.");
        await PollWait(0.3);
        await Shot("sikayet_dolu");
        ReportResult cevap = null;
        client.OnReportResult += r => cevap = r;
        ui.Yazi.Gonder();
        Must(await Until(() => cevap != null, 5) && cevap.Ok, "şikâyet alındı: " + cevap?.Message);
        await PollWait(0.4);
        await Shot("sikayet_gonderildi");
        await PollWait(1);
        Gm("/sikayetler");
        Must(await Until(() => Gordu("küfür/taciz"), 5), "GM listesinde");
        string satir = bilgi.FindLast(x => x.Contains("#"));
        string no = System.Text.RegularExpressions.Regex.Match(satir, "#(\\d+)[^#]*" + ad).Groups[1].Value;
        await PollWait(1);
        Gm("/sikayet " + no);
        Must(await Until(() => Gordu("siktir git"), 5), "kanıtta sohbet satırı var, kayıt " + no);
        await PollWait(1.2);   // sunucu art arda komutu geri çevirir (sohbet aralığı)
        await Shot("gm_kayit");

        // Sustur.
        Gm($"/sustur {ad} 60 Genel sohbette küfür");
        if (!await Until(() => Gordu("sustur kaydedildi"), 5)) throw new Exception("susturulamadı: " + string.Join(" / ", bilgi.TakeLast(3)));
        boraHata.Clear();
        await PollWait(1);
        _bora.SendChat(ChatChannel.ChatGlobal, "yazabiliyor muyum", "");
        Must(await Until(() => boraHata.Exists(x => x.Contains("Genel sohbette küfür")), 5), "sebep yazıyor: " + string.Join("|", boraHata));
        await PollWait(1);
        Gm($"/kapat {no} İncelendi, sohbeti 1 saat kapatıldı.");
        Must(await Until(() => client.UnreadMail > 0, 6), "şikâyet edene sonuç postası geldi");
        hud.MailWin.Request();
        await PollWait(1);
        await Shot("sonuc_postasi");
        hud.MailWin.Close();

        // Ekranlar: özel mesajda şikâyet düğmesi, arkadaşlar, destek.
        hud.Ozel.Ac(ad);
        await PollWait(0.4);
        await Shot("ozel_mesaj_sikayet");
        hud.Ozel.Kapat();
        hud.Friends.Request();
        await PollWait(0.6);
        await Shot("arkadaslar_sikayet");
        hud.Friends.Close();
        hud.OpenSettings();
        await PollWait(0.4);
        await Shot("ayarlar");
        hud.SettingsView.Goster(SettingsPanel.Sayfa.Destek);
        await PollWait(0.4);
        await Shot("destek");
        // Tiket: yeni talep, liste, yazışma, ekip cevabı.
        TalepWindow.YeniTalep();
        ui.Yazi.Sec(0);
        ui.Yazi.YaziYaz("Agora'daki çeşmenin yanında yürürken takılı kalıyorum.");
        await PollWait(0.3);
        await Shot("talep_yeni");
        cevap = null;
        ui.Yazi.Gonder();
        Must(await Until(() => cevap != null, 5) && cevap.Ok, "talep açıldı: " + cevap?.Message);
        await PollWait(1);
        TicketState durum = null;
        client.OnTicketState += s => durum = s;
        hud.SettingsView.OnTalepler();
        Must(await Until(() => durum?.Open != null, 6), "talep listesi ve yazışma geldi");
        await PollWait(0.5);
        await Shot("talepler_kapanan");
        var hata = await TalepBul(client, ReportReason.ReportBug);
        Must(hata != null && hata.Status == 0, "hata talebi inceleniyor");
        hud.Talepler.Ac(hata.Id);
        Must(await Until(() => durum.Open?.Id == hata.Id, 5), "hata talebi açıldı");
        hud.Talepler.Yaz("Bugün iki kez oldu, atla geçince düzeliyor.");
        Must(await Until(() => durum.Open?.Messages.Count == 1, 5), "oyuncu yazdı");
        await PollWait(0.5);
        await Shot("talep_yazisma");
        await PollWait(1);
        Gm($"/kapat {hata.Id} Teşekkürler, çeşmenin çevresi bir sonraki sürümde düzelecek.");
        await PollWait(2);
        hud.Talepler.Ac(hata.Id);
        Must(await Until(() => durum.Open?.Status == 2 && durum.Open.Messages.Count == 2, 5), "ekip cevabı göründü");
        await PollWait(0.5);
        await Shot("talep_kapandi");
        hud.Talepler.Close();

        // Hesabı kapat: oyundan çıkar, girişte sebep ve itiraz.
        string atildi = null;
        _bora.OnKicked += m => atildi = m;
        Gm($"/ban {ad} 7 Hile programı kullanmak");
        Must(await Until(() => atildi != null, 6) && atildi.Contains("Hile programı"), "Bora sebebiyle çıkarıldı: " + atildi);
        await PollWait(1);
        ui.Logout();
        await Wait(0.5);
        ui.Show(ui.Register);
        await Wait(0.4);
        await Shot("kayit_kurallar");
        ui.ShowMessage("Oyun kuralları", Kurallar.Metin + "\n\n" + Kurallar.Cezalar);
        await Wait(0.3);
        await Shot("kurallar");
        ui.PressMessageOk();
        ui.Show(ui.Login);
        ui.Run(() => ui.LoginAndListAsync(user, "sifre123"));
        for (int i = 0; i < 80 && ui.MessageTitle == ""; i++) await Wait(0.1);
        Must(ui.MessageTitle == "Hesabın kapatıldı", "ceza ekranı: " + ui.MessageTitle);
        await Wait(0.3);
        await Shot("ceza_ekrani");
        ui.PressMessageOk();
        await Wait(0.3);
        ui.Yazi.YaziYaz("Ben program kullanmadım, telefondan oynuyorum. Tekrar bakar mısınız?");
        await Wait(0.3);
        await Shot("itiraz");
        ui.Yazi.Gonder();
        for (int i = 0; i < 60 && ui.MessageTitle == ""; i++) await Wait(0.1);
        Must(ui.MessageTitle == "İtirazın alındı", "itiraz gitti: " + ui.MessageTitle);
        await Wait(0.3);
        await Shot("itiraz_alindi");
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit();
    }

    async Task<Ticket> TalepBul(GameClient client, ReportReason sebep)
    {
        Ticket t = null;
        Action<TicketState> al = s => { if (s.List) foreach (var x in s.Tickets) if (x.Reason == sebep) t = x; };
        client.OnTicketState += al;
        client.TicketList();
        await Until(() => t != null, 5);
        client.OnTicketState -= al;
        return t;
    }
}
