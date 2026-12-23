// Arayüz turu (DevAutomation): --oto-test --tek-harita --arayuz (yerel sunucuyla)
// Bütün pencereleri sırayla açar, ekran görüntüsünü alır ve ekrandan taşan pencereleri / kesilen yazıları günlüğe yazar.
// Telefon oranında denemek için pencereyi 1600x720 (20:9) aç.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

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
