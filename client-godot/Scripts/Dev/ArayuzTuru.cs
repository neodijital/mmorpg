// Arayüz turu (DevAutomation): --oto-test --tek-harita --arayuz (yerel sunucuyla)
// Bütün pencereleri sırayla açar, ekran görüntüsünü alır ve ekrandan taşan pencereleri / kesilen yazıları günlüğe yazar.
// Telefon oranında denemek için pencereyi 1600x720 (20:9) aç.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task ArayuzTuru(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 100 && client.Me == null; i++) await Wait(0.1);
        for (int i = 0; i < 900 && WorldBuilder.YuklemeEkraniAcik; i++) await Wait(0.1);
        await Wait(1.5);
        var h = ui.Hud;
        await Shot("hud");
        Tasma(h, "hud");
        async Task Bak(string ad, Action ac, Control kok, Action kapat = null)
        {
            ac();
            await Wait(0.7);
            await Shot(ad);
            Tasma(kok, ad);
            (kapat ?? (() => (kok as GameWindow)?.Close()))();
            await Wait(0.1);
        }
        await Bak("menu", h.ToggleMenu, h, h.ToggleMenu);
        await Bak("harita", h.ToggleWorldMap, h, h.ToggleWorldMap);
        await Bak("canta", h.Inventory.Open, h.Inventory);
        await Bak("canta_kart", () => { h.Inventory.Open(); h.Inventory.SlotPressed(0); }, h.Popup, () => { h.Popup.Visible = false; h.Inventory.Close(); });
        await Bak("karakter", h.Stats.Open, h.Stats);
        await Bak("gorev_harita", h.Quests.OpenMap, h.Quests);
        await Bak("pazar", h.OpenMarket, h.Market);
        await Bak("parti", h.Party.Open, h.Party);
        await Bak("klan", h.Clan.Request, h.Clan);
        await Bak("arkadas", h.Friends.Request, h.Friends);
        await Bak("posta", h.MailWin.Request, h.MailWin);
        await Bak("binek", h.Mounts.Open, h.Mounts);
        await Bak("cark", h.Wheel.Request, h.Wheel);
        await Bak("etkinlik", h.Events.Request, h.Events);
        await Bak("yuvalar", h.OpenActionEditor, h.BarEditor, h.BarEditor.Close);
        await Bak("ayarlar", h.OpenSettings, h.SettingsView, h.CloseSettings);
        await Bak("tuccar", h.OpenShop, h.Shop);
        await Bak("demirci", () => h.OpenSmith(), h.Smith);
        await Bak("banka", h.OpenBank, h.Bank);
        await Bak("kahya", h.OpenKahya, h.Kahya);
        await Bak("hazinedar", h.OpenTreasury, h.Treasury);
    }

    /// --npc-turu: şehirdeki her NPC'ye yürür, penceresini açık görüntüler (bunlar uzaktan açılmaz); --npc=ad,ad ile seçilir. --isim=Yavuz (GM) ile
    /// çanta dolu olur.
    async Task NpcTuru(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var h = ui.Hud;
        foreach (var k in new[] { "/gold 25000", "/ver bronz_kutu 3", "/ver altin_kutu 1", "/ver kristal_asa", "/ver hafif_parsomen 5", "/ver kask" })
        {
            client.SendChat(ChatChannel.ChatLocal, k);
            await Wait(0.5);
        }
        var secim = System.Array.Find(OS.GetCmdlineUserArgs(), a => a.StartsWith("--npc="))?["--npc=".Length..];
        foreach (var npc in (secim ?? "kahya,hazinedar,demirci,bankaci,tellal,tuccar,pvp_tuccar,gecit").Split(','))
        {
            h.CloseWindows();
            await Wait(0.3);
            OtoYuruyus.Instance.NpcyeGit(npc, npc + " bulunamadı");
            for (int i = 0; i < 700 && !h.PencereAcik; i++) await Wait(0.1);
            if (!h.PencereAcik) { GD.Print($"[OTO-TEST] penceresi açılmadı: {npc}"); continue; }
            await Wait(1.2);
            await Shot(npc);
            Tasma(h, npc);
            if (npc == "tuccar")
            {
                h.Shop.DevSelect(true, null);
                await Wait(0.4);
                await Shot("tuccar_sat");
                Tasma(h, "tuccar_sat");
            }
        }
    }

    /// Ekranın dışına taşan görünür kontroller ve sığmayan (kesilen) tek satır yazılar.
    static void Tasma(Control kok, string ad)
    {
        var ekran = kok.GetViewportRect().Grow(1);
        void Gez(Node n, bool kayan)
        {
            if (n is Control c)
            {
                if (!c.IsVisibleInTree()) return;
                var r = c.GetGlobalRect();
                if (!kayan && r.Size.X > 0 && r.Size.Y > 0 && !ekran.Encloses(r) && c is PanelContainer or Button or Label)
                    GD.Print($"[OTO-TEST] TAŞMA {ad}: {c.GetType().Name} '{(c is Button bt ? bt.Text : c is Label lt ? lt.Text : c.Name)}' {r}");
                if (c is Label l && l.ClipText && l.GetThemeFont("font").GetStringSize(l.Text, HorizontalAlignment.Left, -1, l.GetThemeFontSize("font_size")).X > l.Size.X + 1)
                    GD.Print($"[OTO-TEST] KESİK {ad}: '{l.Text}'");
                if (c is ScrollContainer) kayan = true;
            }
            foreach (var k in n.GetChildren()) Gez(k, kayan);
        }
        Gez(kok, false);
    }
}
