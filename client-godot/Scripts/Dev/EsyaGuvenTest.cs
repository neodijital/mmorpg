// Eşya güvenliği denemesi (DevAutomation): --oto-test --tek-harita --hizli --esya-guven --isim=Yavuz (yerel sunucu, GM).
//   Kilit (satılmaz, silinmez), tüccara satılanı ve silineni geri alma, pazarda pahalı ilan uyarısı ve satış formunda bugünkü fiyat.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task EsyaGuvenTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        void Gm(string komut) => client.SendChat(ChatChannel.ChatLocal, komut, "");
        ItemStack Bul(string id) => client.Inventory?.Items.FirstOrDefault(x => x.ItemId == id);

        Gm("/temizle");
        await PollWait(1);
        Gm("/gold 1000000");
        await PollWait(1);
        Gm("/ver suvari_kilici");
        await PollWait(1);
        Gm("/ver kucuk_can_iksiri 30");
        Must(await Until(() => Bul("suvari_kilici") != null && Bul("kucuk_can_iksiri") != null, 6), "eşyalar geldi");
        int yuva = Bul("suvari_kilici").Slot;

        // Tüccarın yanına git.
        if (!await GoTo(PlayerCombat.Instance, "tuccar")) throw new Exception("tüccara varılamadı");
        hud.CloseWindows();
        Must(await Until(() => PlayerCombat.Instance.NearNpc("tuccar"), 20), "tüccarın yanında");

        hud.Inventory.Open();
        await PollWait(0.4);
        hud.Inventory.SlotPressed(yuva);
        await PollWait(0.4);
        await Shot("kart_kilitsiz");
        client.LockItem(yuva, EquipSlot.EquipNone, true);
        Must(await Until(() => Bul("suvari_kilici").Locked, 5), "kilitlendi");
        await PollWait(0.6);
        hud.Popup.Visible = false;
        await Shot("canta_kilitli");
        hud.Inventory.SlotPressed(yuva);
        await PollWait(0.4);
        await Shot("kart_kilitli");
        hud.Popup.Visible = false;
        client.ShopSell(yuva, 1);
        client.DeleteItem(yuva, 1);
        await PollWait(1);
        Must(Bul("suvari_kilici") != null, "kilitli eşya satılamadı, silinemedi");
        client.LockItem(yuva, EquipSlot.EquipNone, false);
        Must(await Until(() => !Bul("suvari_kilici").Locked, 5), "kilit açıldı");
        long g = client.Me.Gold;
        client.ShopSell(yuva, 1);
        Must(await Until(() => client.Sold?.Items.Count == 1 && Bul("suvari_kilici") == null, 5), "satıldı");
        hud.OpenShop();
        hud.Shop.DevSelect(true, null);
        await PollWait(0.5);
        await Shot("dukkan_sat");
        hud.Shop.DevSelect(false, null, geriAl: true);
        await PollWait(0.5);
        await Shot("dukkan_geri_al");
        client.ShopBuyback(client.Sold.Items[0].Id);
        Must(await Until(() => Bul("suvari_kilici") != null && client.Me.Gold == g, 5), "aynı fiyata geri alındı");
        yuva = Bul("suvari_kilici").Slot;
        hud.Shop.Close();
        hud.Inventory.Open();
        await PollWait(0.4);
        hud.Inventory.DevAskDelete(yuva);
        await PollWait(0.4);
        await Shot("sil_onay");
        ui.PressMessageOk();
        Must(await Until(() => client.Sold?.Items.Count == 1 && client.Sold.Items[0].Deleted && Bul("suvari_kilici") == null, 5), "silindi, geri alınabilir");
        long ucret = client.Sold.Items[0].Price;
        Must(ucret == GameDB.Item("suvari_kilici").SellPrice * 10, "geri alma 10 kat: " + ucret);
        hud.OpenShop();
        hud.Shop.DevSelect(false, null, geriAl: true);
        await PollWait(0.5);
        await Shot("dukkan_silinen");
        client.ShopBuyback(client.Sold.Items[0].Id);
        Must(await Until(() => Bul("suvari_kilici") != null && client.Me.Gold == g - ucret, 5), "silinen 10 katına geri alındı");
        hud.Shop.Close();

        // Pazar: dört ayrı satıcıdan ilan (üçü normal, biri pahalı).
        string ek = (DateTime.UtcNow.Ticks % 100000).ToString();
        long[] fiyat = { 1000, 1100, 1200, 12000 };
        for (int i = 0; i < 4; i++)
        {
            _bora = new GameClient { LoginHost = client.LoginHost, LoginPort = client.LoginPort, ClientVersion = Settings.ClientVersion };
            string user = "sat" + i + ek;
            await _bora.RegisterAsync(user, "sifre123");
            await _bora.LoginAsync(user, "sifre123");
            var bc = await _bora.CreateCharacterAsync("Sat" + "abcd"[i] + ek, CharacterClass.ClassWarrior, client.World.Character.Faction);
            var enter = _bora.EnterWorldAsync(bc.Id);
            while (!enter.IsCompleted) await PollWait(0.1);
            await enter;
            Must(await Until(() => _bora.Inventory != null && _bora.Inventory.Items.Any(x => x.ItemId == "kucuk_can_iksiri"), 10), "satıcı girdi");
            var it = _bora.Inventory.Items.First(x => x.ItemId == "kucuk_can_iksiri");
            var ilan = _bora.MarketListAsync(it.Slot, 1, fiyat[i]);
            while (!ilan.IsCompleted) await PollWait(0.05);
            Must((await ilan).Result == ResultCode.Ok, "ilan kondu");
            _bora.Logout();
            _bora = null;
        }
        hud.OpenMarket();
        await PollWait(2);
        await Shot("pazar_liste");
        var ara = await client.MarketSearchAsync(new MarketSearchRequest());
        Must(ara.Listings.Count == 4 && ara.Listings[3].TypicalPrice is >= 1000 and <= 1200, "tipik fiyat: " + ara.Listings[3].TypicalPrice);
        hud.Market.DevBuy(ara.Listings[3]);
        await PollWait(0.5);
        await Shot("pazar_pahali");
        Must(ui.MessageTitle == "Fiyat normalden yüksek", "pahalı ilanda uyardı");
        ui.PressMessageOk();
        Must(await Until(() => Bul("kucuk_can_iksiri").Count == 31, 5), "onaylayınca alındı");
        hud.Market.DevSell(Bul("kucuk_can_iksiri").Slot);
        await PollWait(1.2);
        await Shot("pazar_sat_fiyat");
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit();
    }
}
