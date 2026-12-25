// Hesap işlemleri denemesi (DevAutomation): --oto-test --tek-harita --hizli --hesap (yerel sunucu).
//   Kurtarma kodu, şifre değiştirme, karakter silme ve geri alma, unutulan şifre, hesap silme ve girişle iptali.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task HesapTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        client.Logout();
        await Wait(0.5);
        string user = "hesap" + (DateTime.UtcNow.Ticks % 1000000), ad = "Can" + (DateTime.UtcNow.Ticks % 10000);
        await client.RegisterAsync(user, "ilksifre1");
        await ui.LoginAndListAsync(user, "ilksifre1");
        await client.CreateCharacterAsync(ad, CharacterClass.ClassRogue, Faction.First);
        await ui.RefreshCharactersAsync();
        ui.Show(ui.CharacterSelect);
        await Wait(1);
        await Shot("karakter_sec_hesap");
        ui.Hesap.Ac();
        await Wait(0.4);
        await Shot("hesap");

        async Task Gonder(params string[] alanlar)
        {
            for (int i = 0; i < alanlar.Length; i++) ui.Form.Yaz(i, alanlar[i]);
            ui.Form.Gonder();
            await Until(() => !ui.Mesgul, 10);
            await Wait(0.4);
        }

        ui.Hesap.SifreDegistir();
        await Wait(0.3);
        await Shot("sifre_bos");
        await Gonder("ilksifre1", "ikincisifre", "baska12");
        Must(ui.Form.Hata.Contains("aynı değil"), "şifre tekrarı denetleniyor");
        await Gonder("ilksifre1", "ikincisifre", "ikincisifre");
        Must(!ui.Form.Visible, "şifre değişti");
        await Shot("sifre_degisti");
        ui.MesajKapat();

        ui.Hesap.KodAl();
        await Gonder("yanlissifre");
        Must(ui.Form.Visible && ui.Form.Hata.Contains("yanlış"), "yanlış şifrede kod yok: " + ui.Form.Hata);
        await Shot("kod_yanlis_sifre");
        await Gonder("ikincisifre");
        string kod = System.Text.RegularExpressions.Regex.Match(ui.MesajYazisi, "[A-Z2-9]{4}(-[A-Z2-9]{4}){3}").Value;
        Must(!ui.Form.Visible && kod != "", "kurtarma kodu gösterildi");
        await Shot("kod");
        ui.MesajKapat();

        var c = ui.Characters.Characters[0];
        ui.Hesap.KarakterSil(c);
        await Wait(0.3);
        await Shot("karakter_sil");
        await Gonder(ad);
        await Until(() => ui.Characters.Deleted.Count == 1, 10);
        Must(ui.Characters.Characters.Count == 0 && ui.Characters.Deleted.Count == 1, "karakter silindi, geri alınabilir");
        await Wait(0.5);
        await Shot("silinen_karakter");
        ui.Hesap.GeriAl(ui.Characters.Deleted[0]);
        Must(await Until(() => ui.Characters.Characters.Count == 1 && ui.Characters.Deleted.Count == 0, 10), "karakter geri geldi");
        await Wait(0.5);

        ui.Hesap.HesapSil();
        await Wait(0.3);
        await Shot("hesap_sil");
        await Gonder("ikincisifre");
        Must(!ui.Hesap.Visible && ui.Login.Visible, "hesap silinecek, giriş ekranına dönüldü");
        await Shot("hesap_silinecek");
        ui.MesajKapat();

        ui.Login.SifremiUnuttum();
        await Wait(0.3);
        await Shot("sifremi_unuttum");
        await Gonder(user, kod.ToLowerInvariant(), "ucuncusifre", "ucuncusifre");
        Must(!ui.Form.Visible, "şifre kurtarma koduyla yenilendi");
        ui.MesajKapat();
        await Shot("giris");
        bool eski = false;
        try { await ui.LoginAndListAsync(user, "ikincisifre"); } catch (NetException e) { eski = e.Code == ResultCode.ErrInvalidCredentials; }
        Must(eski, "eski şifre geçmiyor");
        await ui.LoginAndListAsync(user, "ucuncusifre");
        await Wait(0.5);
        Must(ui.MesajYazisi.Contains("silme iptal") && ui.CharacterSelect.Visible, "giriş hesap silmeyi iptal etti");
        await Shot("silme_iptal");
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit();
    }
}
