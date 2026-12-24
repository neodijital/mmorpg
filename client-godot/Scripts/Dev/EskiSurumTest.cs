// Zorunlu güncelleme denemesi (UpdateChecker, sunucu game/surum.go): eski uygulamayla ne girilebilmeli ne oyunda kalınabilmeli.
//   --oto-test --guncelleme-test --eski-surum --apk-klasor=DIR --sunucu=IP   (DIR: yerel sunucunun boş update_dir klasörü)
// Oyuna girer, klasöre daha yeni kodlu sahte APK koyar: 1 dakikalık uyarı, sonra oyundan çıkıp güncelleme ekranı beklenir;
// eski kodla (ve kodunu bildirmeyen uygulamayla) giriş reddedilmeli, yeni kodla olmalı.
//   --yeniden: APK'yı kendisi koymaz; "[HAZIR]" yazınca dışarıdan APK konup sunucu yeniden başlatılır. Kendiliğinden yeniden
//   giriş reddedilip güncelleme ekranı açılmalı.

using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task EskiSurumTest(GameUI ui, GameClient client)
    {
        void Check(bool ok, string ne)
        {
            if (!ok) throw new Exception("olmadı: " + ne);
            GD.Print("[OTO-TEST] tamam: " + ne);
        }
        var args = OS.GetCmdlineUserArgs();
        bool yeniden = Array.IndexOf(args, "--yeniden") >= 0;
        string klasor = "";
        foreach (var a in args)
            if (a.StartsWith("--apk-klasor=")) klasor = a["--apk-klasor=".Length..];

        await Wait(2);
        Check(ui.Guncelleme.Yazi == "", "yeni sürüm yokken güncelleme ekranı kapalı");
        string ad = "eski" + DateTime.Now.ToString("HHmmss");
        await client.RegisterAsync(ad, "sifre123");
        await client.LoginAsync(ad, "sifre123");
        var k = await client.CreateCharacterAsync("Eski" + (char)('a' + DateTime.Now.Minute % 26) + DateTime.Now.ToString("HHmmss"),
            CharacterClass.ClassWarrior, Faction.First);
        await client.EnterWorldAsync(k.Id);
        for (int i = 0; i < 900 && WorldBuilder.YuklemeEkraniAcik; i++) await Wait(0.1);
        Check(client.State == ClientState.InWorld, "oyuna girildi");

        string apk = Path.Combine(klasor, "diyarlar-9.9.9-9999.apk");
        if (yeniden) GD.Print("[HAZIR]");
        else
        {
            File.WriteAllText(apk, "sahte");
            for (int i = 0; i < 100 && !ui.ToastText.StartsWith("Yeni sürüm"); i++) await Wait(0.1);
            Check(ui.ToastText.StartsWith("Yeni sürüm") && client.State == ClientState.InWorld, "önce uyarı geldi: " + ui.ToastText);
            await Shot("uyari");
        }
        for (int i = 0; i < 900 && !ui.Guncelleme.Yazi.Contains("9.9.9 çıktı. Sende"); i++) await Wait(0.1);
        Check(ui.Guncelleme.Yazi.Contains("9.9.9 çıktı. Sende"), "güncelleme ekranı açıldı: " + ui.Guncelleme.Yazi.Replace('\n', ' '));
        Check(client.State == ClientState.Disconnected && !ui.InGame, "oyundan çıkarıldı");
        await Wait(0.5);
        await Shot("guncelleme_ekrani");

        int gercek = client.AppCode;
        foreach (int kod in new[] { gercek, 0 })
        {
            client.AppCode = kod;
            ResultCode sonuc = ResultCode.Ok;
            try { await client.LoginAsync(ad, "sifre123"); }
            catch (NetException e) { sonuc = e.Code; }
            Check(sonuc == ResultCode.ErrVersionMismatch, $"{kod} koduyla giriş reddedildi ({sonuc})");
        }
        client.AppCode = 9999;
        await client.LoginAsync(ad, "sifre123");
        await client.EnterWorldAsync(k.Id);
        Check(client.State == ClientState.InWorld, "yeni sürümle girildi");
    }
}
