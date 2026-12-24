// Arayüz turu (DevAutomation): --oto-test --tek-harita --arayuz (yerel sunucuyla)
// Bütün pencereleri sırayla açar, ekran görüntüsünü alır ve ekrandan taşan pencereleri / kesilen yazıları günlüğe yazar.
// Telefon oranında denemek için pencereyi 1600x720 (20:9) aç. --hizli: HUD görüntüsünden sonra 3B dünya çizilmez
// (yazılımsal çizimde tur 5 dakika yerine 1 dakika); --bolum=canta,pazar yalnız bu pencereler.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    /// Takılıyla karşılaştırması olan ilk çanta yuvası (yoksa 0): eşya kartının iki sütunlu hâli de görünsün.
    static int KiyasYuvasi(GameClient client)
    {
        var inv = client.Inventory;
        if (inv == null) return 0;
        foreach (var s in inv.Items)
            if (GameDB.Karsilastir(GameDB.Item(s.ItemId), s.Plus).takili != null) return s.Slot;
        return 0;
    }

    async Task ArayuzTuru(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 100 && client.Me == null; i++) await Wait(0.1);
        for (int i = 0; i < 900 && WorldBuilder.YuklemeEkraniAcik; i++) await Wait(0.1);
        await Wait(1.5);
        var h = ui.Hud;
        await Shot("hud");
        Tasma(h, "hud");
        var args = OS.GetCmdlineUserArgs();
        if (Array.IndexOf(args, "--hizli") >= 0) GetViewport().Disable3D = true;
        var bolum = Array.Find(args, a => a.StartsWith("--bolum="))?["--bolum=".Length..].Split(',');
        // --dolu (GM: --isim=Yavuz): çanta her türden eşyayla dolar, bir kısmı takılır.
        if (Array.IndexOf(args, "--dolu") >= 0)
        {
            foreach (var k in DoluCanta) { client.SendChat(ChatChannel.ChatLocal, k); await Wait(0.75); }
            await Wait(0.5);
        }
        async Task Bak(string ad, Action ac, Control kok, Action kapat = null)
        {
            if (bolum != null && Array.IndexOf(bolum, ad) < 0) return;
            ac();
            await Wait(0.7);
            await Shot(ad);
            Tasma(kok, ad);
            (kapat ?? (() => (kok as GameWindow)?.Close()))();
            await Wait(0.1);
        }
        // Yalnız istenince (--bolum=hedef): en yakın tavşana yürü, seç; hedef kutusu ve seviye rengi 3B dünyayla görünsün.
        if (bolum != null && Array.IndexOf(bolum, "hedef") >= 0)
        {
            OtoYuruyus.Instance.CanavaraGit("cayir_tavsani", 0, "deneme");
            RemoteEntity m = null;
            for (int i = 0; i < 600 && m == null; i++)
            {
                await Wait(0.1);
                m = Nearest(EntityKind.Monster, x => x.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) < 12);
            }
            if (m == null) throw new Exception("yürüyünce canavar bulunamadı");
            OtoYuruyus.Instance.Birak();
            PlayerCombat.Instance.Select(m);
            GetViewport().Disable3D = false;
            await Wait(1.0);
            await Shot("hedef");
            Tasma(h, "hedef");
            // Dövüş yazıları ve düşen sandık.
            PlayerCombat.Instance.AttackButton();
            for (int i = 0; i < 100 && IsInstanceValid(m) && m.Hp >= m.MaxHp; i++) await Wait(0.05);
            await Wait(0.15);
            await Shot("dovus");
            for (int i = 0; i < 300 && IsInstanceValid(m) && !m.Dead; i++) await Wait(0.1);
            await Wait(1.0);
            await Shot("kesildi");
            var sandik = Nearest(EntityKind.Chest, e => e.OwnerId == client.MyEntityId);
            if (sandik != null)
            {
                PlayerCombat.Instance.Select(sandik);
                for (int i = 0; i < 100 && !h.Chest.Visible; i++) await Wait(0.1);
                await Wait(0.3);
                await Shot("sandik");
                h.Chest.Close();
            }
            if (Array.IndexOf(args, "--hizli") >= 0) GetViewport().Disable3D = true;
        }
        long biter = SunucuSaati.SimdiMs + 45000;
        await Bak("davet_parti", () => h.PartyInvite.Show(new PartyInvite { FromName = "Bora", Members = 3, ExpiresMs = biter }), h.PartyInvite, () => h.PartyInvite.Visible = false);
        await Bak("davet_klan", () => h.ClanInvite.Show(new ClanInvite { FromName = "Bora", ClanName = "Kurt Ordusu", ClanLevel = 3, Members = 24, ExpiresMs = biter }), h.ClanInvite, () => h.ClanInvite.Visible = false);
        await Bak("davet_takas", () => h.TradeInvite.Show(new TradeInvite { FromName = "Bora", ExpiresMs = biter }), h.TradeInvite, () => h.TradeInvite.Visible = false);
        await Bak("duyuru_seviye", () => h.Kutlama.Seviye(25, new System.Collections.Generic.List<SkillDef> { GameDB.Skill("savas_narasi") ?? new SkillDef { Name = "Savaş Narası" } }), h.Kutlama, () => { });
        await Bak("menu", h.ToggleMenu, h, h.ToggleMenu);
        await Bak("harita", h.ToggleWorldMap, h, h.ToggleWorldMap);
        await Bak("canta", h.Inventory.Open, h.Inventory);
        if (Array.IndexOf(args, "--dolu") >= 0)
            await Bak("canta_sirali", () => { h.Inventory.Open(); h.Inventory.Sirala(); }, h.Inventory, () => { });
        for (int i = 0; i < 40 && h.Inventory.Siraliyor; i++) await Wait(0.1);
        await Bak("canta_kart", () => { h.Inventory.Open(); h.Inventory.SlotPressed(KiyasYuvasi(client)); }, h.Popup, () => { h.Popup.Visible = false; h.Inventory.Close(); });
        await Bak("karakter", h.Stats.Open, h.Stats);
        await Bak("gorev_harita", h.Quests.OpenMap, h.Quests);
        await Bak("gorev_gunluk", h.Quests.OpenDaily, h.Quests);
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
        if (bolum != null && Array.IndexOf(bolum, "yukleme") >= 0)   // yükleme ekranı: her haritanın resmi
            foreach (var m in GameDB.Maps)
            {
                ui.Yukleme.Ac(m);
                ui.Yukleme.Ilerle(0.6f);
                await Wait(0.5);
                await Shot("yukleme_" + m.Id);
                ui.Yukleme.Visible = false;
            }
        await Bak("tuccar", h.OpenShop, h.Shop);
        await Bak("demirci", () => h.OpenSmith(), h.Smith);
        await Bak("banka", h.OpenBank, h.Bank);
        await Bak("kahya", h.OpenKahya, h.Kahya);
        await Bak("hazinedar", h.OpenTreasury, h.Treasury);
    }

    static readonly string[] DoluCanta =
    {
        "/gold 1250000", "/ver alp_kilici", "/ver kucuk_can_iksiri 40", "/ver bronz_kutu 3", "/ver kristal_asa", "/ver hafif_parsomen 5", "/ver kask", "/ver altin_kutu 1",
        "/ver buyuk_can_iksiri 120", "/ver altin_baslik", "/ver kehribar_altin_yuzuk", "/ver mithril_plaka_zirh", "/ver egitim_kilici",
        "/ver kahraman_alp_migferi", "/ver kan_emici_yuzuk", "/ver kucuk_can_iksiri 25", "/ver kor_kemeri", "/ver trol_disi_kolye",
    };

    /// --klavye: ekranın alt %55'i klavyeymiş gibi, görünen her yazı kutusuna yazılır; kutu klavyenin üstünde kalmalı.
    async Task KlavyeTuru(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Me == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var h = ui.Hud;
        var pay = ui.GetNode<KlavyePayi>("KlavyePayi");
        int hata = 0;
        async Task Bak(string ad, Control kok)
        {
            await Wait(0.7);
            foreach (string tur in new[] { "LineEdit", "TextEdit" })
                foreach (var n in kok.FindChildren("*", tur, true, false))
                {
                    if (n is not Control k || !k.IsVisibleInTree()) continue;
                    KlavyePayi.DenemeBoyu = DisplayServer.WindowGetSize().Y * 55 / 100;
                    k.GrabFocus();
                    await Wait(1.0);
                    float alt = k.GetGlobalRect().End.Y - pay.Kayma, ust = k.GetGlobalRect().Position.Y - pay.Kayma, sinir = k.GetViewportRect().Size.Y * 0.45f;
                    bool iyi = ust >= 0 && (alt <= sinir || k is TextEdit);
                    if (!iyi) hata++;
                    GD.Print($"[OTO-TEST] klavye {ad} '{(k as LineEdit)?.PlaceholderText}': kayma {pay.Kayma:0}, kutu {ust:0}-{alt:0}, klavye {sinir:0}: {(iyi ? "iyi" : "HATALI")}");
                    await Shot("klavye_" + ad);
                    k.ReleaseFocus();
                    await Wait(0.8);
                    if (pay.Kayma != 0) { hata++; GD.Print($"[OTO-TEST] HATALI: klavye kapandı, arayüz inmedi ({pay.Kayma})"); }
                }
        }
        await Bak("sohbet", h.Chat);
        h.OpenMarket(); await Bak("pazar", h.Market);
        h.CloseWindows(); h.MailWin.ComposeTo("Deneme"); await Bak("posta", h.MailWin);
        h.CloseWindows(); h.Market.StartSell(0); await Bak("satis", h.Market);
        h.CloseWindows(); h.Friends.Request(); await Bak("arkadas", h.Friends);
        KlavyePayi.DenemeBoyu = 0;
        GD.Print($"[OTO-TEST] KLAVYE TESTİ {(hata == 0 ? "BAŞARILI" : "BAŞARISIZ")}: {hata} hata");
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
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--hizli") >= 0) GetViewport().Disable3D = true;
        var secim = System.Array.Find(OS.GetCmdlineUserArgs(), a => a.StartsWith("--npc="))?["--npc=".Length..];
        foreach (var npc in (secim ?? "kahya,hazinedar,demirci,bankaci,tellal,tuccar,pvp_tuccar,gecit").Split(','))
        {
            h.CloseWindows();
            await Wait(0.3);
            // Tüccar ve geçit şehrin ortasından görünmez; oyundaki gibi bilinen yerlerine yürünür.
            if (npc == "tuccar") OtoYuruyus.Instance.TuccaraGit(true);
            else if (npc == "gecit") OtoYuruyus.Instance.HaritayaGit(2, npc);
            else OtoYuruyus.Instance.NpcyeGit(npc, npc + " bulunamadı");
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
