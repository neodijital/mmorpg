// Mağaza denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --magaza (GM karakteri, yerel sunucu; mağaza kapalı da
// olsa GM'e açıktır). Menüden mağazayı açar, her üründe vitrini çeker, SC ve kostüm alır, bakiyeyi ve çantayı denetler.
// GM olmayan karakterle: kapalı mağazada kutucuk "YAKINDA" kalmalı; açık mağazada (magaza.yaml → acik: true, hesapta en az
// 1000 Elmas) SC ve 30 günlük peri alır.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task MagazaTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        void Dogru(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA")}: {ne}");
            if (!ok) throw new Exception(ne);
        }
        async Task Bekle(Func<bool> f, string ne, double sn = 20)
        {
            for (double t = 0; t < sn && !f(); t += 0.1) await Wait(0.1);
            Dogru(f(), ne);
        }
        async Task Bas(string yazi)
        {
            foreach (var n in ui.FindChildren("*", "Button", true, false))
                if (n is Button { Disabled: false } b && b.IsVisibleInTree() && !b.IsQueuedForDeletion() && (b.Text == yazi || yazi.EndsWith("·") && b.Text.StartsWith(yazi)))
                {
                    b.EmitSignal(BaseButton.SignalName.Pressed);
                    await Wait(0.4);
                    return;
                }
            throw new Exception($"\"{yazi}\" düğmesi yok");
        }
        int Adet(string id) => client.Inventory?.Items.Where(i => i.ItemId == id).Sum(i => i.Count) ?? 0;

        await Bekle(() => client.Me != null && client.Inventory != null, "oyuncu bilgisi");
        bool gm = client.Me.Level >= 60;
        var st = await client.StoreInfoAsync();
        if (gm)
        {
            client.SendChat(ChatChannel.ChatLocal, "/temizle");
            await Wait(1.0);
        }
        hud.ToggleMenu();
        await Wait(1.5);
        await Shot("magaza_menu");
        MenuTile kutu = null;
        foreach (var n in hud.FindChildren("*", "", true, false))
            if (n is MenuTile { Caption: "Mağaza" } t) kutu = t;
        Dogru(kutu != null && kutu.Soon == !st.Enabled, st.Enabled ? "mağaza açık" : "kapalı mağaza YAKINDA");
        kutu.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(1.5);
        Dogru(hud.Magaza.Visible == st.Enabled, "kutucuk pencereyi yalnız açıkken açar");
        if (!st.Enabled) return;

        if (gm) client.SendChat(ChatChannel.ChatLocal, $"/elmas {1000 - st.Balance}");
        await Wait(1.0);
        hud.Magaza.Request();
        await Wait(1.5);
        foreach (var u in st.Products)
        {
            hud.Magaza.Sec(u.Id);
            await Wait(1.2);
            await Shot("magaza_" + u.Id);
        }
        hud.Magaza.Sec("can_sc_10");
        await Bas("Satın Al ·");
        await Shot("magaza_onay");
        await Bas("Satın Al");
        await Bekle(() => Adet("can_sc") == 10, "10 Can SC çantada");
        string urun = gm ? "warie_zirhi_30" : "peri_30";
        hud.Magaza.Sec(urun);
        await Bas("Satın Al ·");
        await Bas("Satın Al");
        if (gm) await Bekle(() => Adet(urun) == 1, "kostüm çantada");
        else await Bekle(() => GameDB.TimedUntil(client.Mounts, "yardimci", "peri") is { } t && t > DateTimeOffset.Now.AddDays(29), "peri 30 gün senin");
        await Wait(0.5);
        long harcanan = 120 + st.Products.First(u => u.Id == urun).Price;
        Dogru((await client.StoreInfoAsync()).Balance == 1000 - harcanan, $"{harcanan} Elmas düştü");
        await Shot("magaza_alindi");
        await Bas("Elmas");
        await Shot("magaza_elmas");
        hud.Magaza.Close();
        hud.Inventory.Open();
        await Wait(1.0);
        await Shot("magaza_canta");
        hud.Inventory.Close();
        hud.Mounts.Open();
        await Wait(1.0);
        await Shot("magaza_binek");
    }
}
