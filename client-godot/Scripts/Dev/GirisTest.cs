// Giriş denemesi (DevAutomation): --oto-test --tek-harita --giris (yerel sunucuyla, yeni hesap).
// Karakter oluşturma ve seçme ekranlarında 3B görünüş, "bu cihazda açık kal" ile şifresiz giriş, çıkınca anahtarın
// iptali, doğuş yerinden dokunulan Kâhya'ya binanın çevresinden dolaşarak yürüme.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task GirisTest(GameUI ui, GameClient client)
    {
        async Task Bekle(string ne, Func<bool> kosul, double sure = 20)
        {
            for (int i = 0; i < sure * 10 && !kosul(); i++) await Wait(0.1);
            if (!kosul()) throw new Exception("olmadı: " + ne);
        }

        if (Settings.CihazAnahtari == "") throw new Exception("girişte cihaz anahtarı saklanmadı");
        if (!GameDB.Ready) DunyaOnbellek.Yukle();   // oyuncuda açılışta yüklenir (yetenek listesi bundan)
        ui.Show(ui.CharacterCreate);
        foreach (var (sinif, irk) in new[] { (0, 0), (1, 1), (2, 0), (3, 1) })
        {
            ui.CharacterCreate.DevSec(sinif, irk);
            if (sinif > 0) ui.CharacterCreate.DevYetenek(sinif);
            await Wait(0.7);
            await Shot($"olustur_{sinif}_{irk}");
        }

        // Uygulama kapanıp açılmış gibi: bağlantı yok, şifre bilinmiyor.
        client.Logout();
        ui.Characters = null;
        ui.Show(ui.Login);
        await Wait(0.4);
        await Shot("devam_et");
        ui.Login.DevamEt();
        await Bekle("şifresiz giriş", () => ui.Characters != null && ui.CharacterSelect.Visible);
        await Wait(0.6);
        await Shot("devam_edildi");

        ui.EnterWorld(ui.SelectedCharacterId);
        await Bekle("dünya", () => client.State == ClientState.InWorld && client.Rewards != null && !WorldBuilder.YuklemeEkraniAcik, 90);
        RemoteEntity kahya = null;
        await Bekle("Kâhya'nın görünmesi", () =>
        {
            foreach (var e in WorldView.Instance.Entities)
                if (IsInstanceValid(e) && e.Kind == EntityKind.Npc && e.TypeId == "kahya") kahya = e;
            return kahya != null;
        });
        var lp = LocalPlayer.Instance;
        GD.Print($"[OTO-TEST] buradan {lp.Position} Kâhya'ya {kahya.GlobalPosition}");
        PlayerCombat.Instance.Select(kahya);
        bool dolasti = false;
        await Bekle("dokunulan Kâhya'ya varmak", () =>
        {
            dolasti |= lp.Dolasma.Dolasiyor;
            return new Vector2(lp.Position.X - kahya.GlobalPosition.X, lp.Position.Z - kahya.GlobalPosition.Z).Length() < GameDB.ShopRange - 1f;
        }, 40);
        GD.Print($"[OTO-TEST] Kâhya'ya varıldı {lp.Position}, dolaştı {dolasti}");

        string anahtar = Settings.CihazAnahtari;
        ui.BackToCharacterSelect();
        await Bekle("karakter seçmeye dönüş", () => ui.CharacterSelect.Visible && client.State == ClientState.LoggedIn);
        ui.Logout();
        if (Settings.CihazAnahtari != "") throw new Exception("çıkışta cihaz anahtarı telefonda kaldı");
        await Wait(1.5);
        try
        {
            await client.LoginWithDeviceAsync(anahtar);
            throw new Exception("çıkış yapılan anahtarla girilebildi");
        }
        catch (NetException e) when (e.Code == ResultCode.ErrInvalidToken) { GD.Print("[OTO-TEST] eski anahtar reddedildi"); }
        await Shot("cikis");
    }
}
