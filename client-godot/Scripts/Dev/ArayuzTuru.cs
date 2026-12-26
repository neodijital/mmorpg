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
        // --acilis: resim çekilmez; her pencerenin ilk ve ikinci açılışındaki en uzun kare yazılır (yazılımsal çizicide değil, başsız ölç).
        bool olc = Array.IndexOf(args, "--acilis") >= 0;
        // --dokun [--tohum=N]: resim çekilmez; her pencere açılınca 15 rastgele dokunuş (RastgeleDokunusTest.cs), hata aranır.
        bool dokun = Array.IndexOf(args, "--dokun") >= 0;
        var rast = new Random(int.Parse(Array.Find(args, a => a.StartsWith("--tohum="))?[8..] ?? "1"));
        async Task<double> AcilisSuresi(Action ac)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double onceki = Time.GetTicksUsec() / 1000.0, en = 0;
            ac();
            for (int i = 0; i < 40; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                double t = Time.GetTicksUsec() / 1000.0;
                (en, onceki) = (Math.Max(en, t - onceki), t);
            }
            return en;
        }
        async Task Bak(string ad, Action ac, Control kok, Action kapat = null)
        {
            if (bolum != null && Array.IndexOf(bolum, ad) < 0) return;
            if (dokun)
            {
                GD.Print("[OTO-TEST] pencere: " + ad);
                ac();
                await Wait(0.3);
                for (int i = 0; i < 15; i++)
                {
                    await RastgeleDokun(rast, new());
                    await Wait(0.1);
                }
                h.CloseWindows();
                (kapat ?? (() => (kok as GameWindow)?.Close()))();
                await Wait(0.1);
                return;
            }
            if (olc)
            {
                double ilk = await AcilisSuresi(ac);
                (kapat ?? (() => (kok as GameWindow)?.Close()))();
                await Wait(0.3);
                GD.Print($"[OTO-TEST] açılış {ad}: ilk {ilk:0} ms, ikinci {await AcilisSuresi(ac):0} ms");
                (kapat ?? (() => (kok as GameWindow)?.Close()))();
                await Wait(0.3);
                return;
            }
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
            GetViewport().Disable3D = Array.IndexOf(args, "--hizli") >= 0;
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
            // Dolu parti (uydurma üyeler): biri ölmek üzere, biri ölü, biri kopuk, biri uzakta; skill'ler beklemede.
            var parti = new PartyState { MaxMembers = 8, ShareRange = 40 };
            var adlar = new[] { "Yavuz", "Boraçelikkalkan", "Selin", "Kürşat", "Gökçe", "Tolga", "İpek", "Mert" };
            for (int i = 0; i < adlar.Length; i++)
                parti.Members.Add(new PartyMember
                {
                    EntityId = i == 0 ? client.MyEntityId : 900000u + (uint)i, Name = adlar[i], Class = (CharacterClass)(i % 4 + 1), Level = 58 + i % 3,
                    Leader = i == 1, Online = i != 6, Dead = i == 5, NextLoot = i == 3, MaxHp = 2000, Hp = i == 2 ? 380 : i == 5 ? 0 : 2000 - i * 170, MaxMp = 500, Mp = 500 - i * 50,
                });
            h.PartyFrame.Set(parti);
            for (int i = 0; i < 4; i++) if (h.ActionBar[i].StartsWith("skill:")) { PlayerCombat.Instance.UseSkill(GameDB.Skill(h.ActionBar[i][6..])); await Wait(0.8); }
            await Shot("dovus_parti");
            Tasma(h, "dovus_parti");
            h.PartyFrame.Set(null);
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
        // --bolum=boss: boss (bosslar.yaml'ın deneme kopyasıyla Çayırlar 417, 349'da) seçili, dövüşürken ve can azken ekran.
        if (bolum != null && Array.IndexOf(bolum, "boss") >= 0)
        {
            OtoYuruyus.Instance.Git(new Vector2(417, 372), 3f);
            for (int i = 0; i < 900 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
            RemoteEntity b = null;
            for (int i = 0; i < 2400 && b == null; i++)
            {
                await Wait(0.1);
                b = Nearest(EntityKind.Monster, x => GameDB.Monster(x.TypeId)?.Boss ?? false);
            }
            if (b == null) throw new Exception("boss çıkmadı");
            await Shot("boss_cikti");
            PlayerCombat.Instance.Select(b);
            await Wait(0.6);
            await Shot("boss_hedef");
            Tasma(h, "boss_hedef");
            bool az = false;
            PlayerCombat.Instance.AttackButton();
            for (int i = 0; i < 400 && !(client.Me?.Dead ?? true) && IsInstanceValid(b); i++)
            {
                foreach (var a in h.ActionBar)
                    if (a.StartsWith("skill:") && PlayerCombat.Instance.CooldownLeft(a[6..]) <= 0) { PlayerCombat.Instance.UseSkill(GameDB.Skill(a[6..])); break; }
                await Wait(0.3);
                if (i is 6 or 12 or 24) await Shot("boss_dovus");
                if (!az && client.Me.Hp < client.Me.MaxHp * 0.3f) { az = true; await Shot("boss_can_az"); Tasma(h, "boss_can_az"); }
            }
            await Wait(1.5);
            await Shot("boss_oldun");
        }
        long biter = SunucuSaati.SimdiMs + 45000;
        await Bak("davet_parti", () => h.PartyInvite.Show(new PartyInvite { FromName = "Bora", Members = 3, ExpiresMs = biter }), h.PartyInvite, () => h.PartyInvite.Visible = false);
        await Bak("davet_klan", () => h.ClanInvite.Show(new ClanInvite { FromName = "Bora", ClanName = "Kurt Ordusu", ClanLevel = 3, Members = 24, ExpiresMs = biter }), h.ClanInvite, () => h.ClanInvite.Visible = false);
        await Bak("davet_takas", () => h.TradeInvite.Show(new TradeInvite { FromName = "Bora", ExpiresMs = biter }), h.TradeInvite, () => h.TradeInvite.Visible = false);
        await Bak("duyuru_seviye", () => h.Kutlama.Seviye(25, new System.Collections.Generic.List<SkillDef> { GameDB.Skill("savas_narasi") ?? new SkillDef { Name = "Savaş Narası" } }), h.Kutlama, () => { });
        await Bak("menu", h.ToggleMenu, h, h.ToggleMenu);
        await Bak("harita", h.ToggleWorldMap, h, h.ToggleWorldMap);
        await Bak("harita_yerler", h.WorldMap.OpenYerler, h.WorldMap, h.ToggleWorldMap);
        await Bak("harita_canavar", () => { h.WorldMap.OpenYerler(); h.WorldMap.ListeSec(true); }, h.WorldMap, h.ToggleWorldMap);
        await Bak("harita_yakin", () => { h.WorldMap.OpenYerler(); h.WorldMap.YakinDene(); }, h.WorldMap, h.ToggleWorldMap);
        for (int i = 0; i < h.Rehber.KonuSayisi; i++)
        {
            int no = i;
            await Bak("rehber_" + h.Rehber.KonuKodu(i), () => { h.Rehber.Open(); h.Rehber.Sec(no); }, h.Rehber);
        }
        await Bak("gecit", () => h.Gates.DevGoster(OrnekGecit()), h.Gates);
        // Çantaya girenler ve eşya takınca değişen değerler (--dolu ile gerçek eşya; GM komutlarıyla).
        if (bolum == null || Array.IndexOf(bolum, "ganimet") >= 0)
        {
            foreach (var k in new[] { "/ver buyuk_can_iksiri 20", "/gold 3450", "/ver kor_kemeri", "/ver bronz_kutu 2" }) { client.SendChat(ChatChannel.ChatLocal, k); await Wait(0.75); }
            await Wait(0.2);
            await Shot("ganimet");
            for (int i = 0; i < 100 && h.Ganimet.Adet > 1; i++) await Wait(0.05);
            await Shot("ganimet_ucus");
            foreach (var st in client.Inventory.Items)
                if (st.ItemId == "kor_kemeri") { OneriKarti.Tak(st); break; }
            for (int i = 0; i < 60 && h.StatFark.Gorunen == ""; i++) await Wait(0.05);
            GD.Print("[OTO-TEST] stat farkı: " + h.StatFark.Gorunen);
            await Wait(0.8);
            await Shot("stat_farki");
        }
        // Kırda dövüş anı ve ölüm ekranı (yavaştır: yalnız adı verilince).
        if (bolum != null && Array.IndexOf(bolum, "savas") >= 0)
        {
            // Yol boyunca 3B çizilmez (bulutta kare bir saniye sürüyor), dövüşte açılır.
            GetViewport().Disable3D = true;
            OtoYuruyus.Instance.CanavaraGit("yaban_domuzu", 0, "deneme");
            for (int i = 0; i < 700 && PlayerCombat.Instance?.EnYakinTur("yaban_domuzu", 10f) == null; i++) await Wait(0.1);
            OtoYuruyus.Instance.Birak();
            GetViewport().Disable3D = Array.IndexOf(args, "--hizli") >= 0;
            PlayerCombat.Instance.SelectNearestEnemy();
            await Wait(0.3);
            await Shot("savas_hedef");
            PlayerCombat.Instance.AttackButton();
            for (int i = 0; i < 4; i++) { await Wait(0.9); await Shot("savas_" + i); }
        }
        if (bolum != null && Array.IndexOf(bolum, "olum") >= 0)
        {
            h.DevOlum(new DeathRecap { Killer = "Gri Kurt", KillerLevel = 4, Seconds = 10, Total = 184, Damage =
            {
                new DeathDamage { Source = "Gri Kurt", Amount = 132, Hits = 6 }, new DeathDamage { Source = "Yaban Domuzu", Amount = 52, Hits = 3 },
            } });
            await Wait(0.4);
            await Shot("olum");
            h.DevOlum(null);
        }
        await Bak("canta", h.Inventory.Open, h.Inventory);
        if (Array.IndexOf(args, "--dolu") >= 0)
            await Bak("canta_sirali", () => { h.Inventory.Open(); h.Inventory.Sirala(); }, h.Inventory, () => { });
        for (int i = 0; i < 40 && h.Inventory.Siraliyor; i++) await Wait(0.1);
        await Bak("canta_kart", () => { h.Inventory.Open(); h.Inventory.SlotPressed(KiyasYuvasi(client)); }, h.Popup, () => { h.Popup.Visible = false; h.Inventory.Close(); });
        await Bak("karakter", h.Stats.Open, h.Stats);
        await Bak("gorev_harita", h.Quests.OpenMap, h.Quests);
        await Bak("gorev_gunluk", h.Quests.OpenDaily, h.Quests);
        await Bak("gorev_hafta", h.Quests.OpenWeekly, h.Quests);
        await Bak("gorev_hikaye", h.Quests.OpenStory, h.Quests);
        await Bak("gorev_yaratik", h.Quests.OpenBeasts, h.Quests);
        await Bak("gorev_basarim", h.Quests.OpenAchievements, h.Quests);
        await Bak("pazar", h.OpenMarket, h.Market);
        await Bak("parti", h.Party.Open, h.Party);
        await Bak("klan", h.Clan.Request, h.Clan);
        await Bak("klan_ad", () => { h.Clan.Request(); h.Clan.DevAdYaz("Kızıl Kartallar"); }, h.Clan);
        // --dolu (GM): klan gerçekten kurulur, öteki sekmeleri de görülür.
        if (Array.IndexOf(args, "--dolu") >= 0)
        {
            client.ClanCreate("Kızıl Kartal" + client.World.Character.Id % 1000);
            await Wait(0.8);
            for (int t = 0; t < 3; t++)
            {
                int no = t;
                await Bak("klan_" + new[] { "uyeler", "bagis", "dukkan" }[t], () => { h.Clan.Request(); h.Clan.ShowTab(no); }, h.Clan);
            }
        }
        await Bak("klan_davet", () => h.ClanInvite.Show(new ClanInvite { ClanName = "Gece Bekçileri", FromName = "Bora", ClanLevel = 3, Members = 14, ExpiresMs = SunucuSaati.SimdiMs + 45000 }), h.ClanInvite, () => h.ClanInvite.Visible = false);
        await Bak("pvp", () => h.Pvp.DevGoster(OrnekSiralama(client)), h.Pvp);
        await Bak("zindan", h.ZindanWin.Request, h.ZindanWin);
        await Bak("arkadas", h.Friends.Request, h.Friends);
        await Bak("posta", h.MailWin.Request, h.MailWin);
        await Bak("binek", h.Mounts.Open, h.Mounts);
        foreach (var k in new[] { "binek:ayi", "yardimci:peri" })
            await Bak("binek_" + k.Split(':')[1], () => { h.Mounts.Open(); h.Mounts.DevSec(k); }, h.Mounts);
        await Bak("cark", h.Wheel.Request, h.Wheel);
        await Bak("magaza", () => h.Magaza.Request(), h.Magaza);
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

    static GateListResponse OrnekGecit()
    {
        var r = new GateListResponse();
        foreach (var (id, ad, en, cok) in new[] { (2, "Fısıldayan Orman", 9, 17), (3, "Sisli Bataklık", 17, 25), (4, "Kızıl Kanyon", 25, 33), (6, "Kül Dağları", 34, 60) })
            r.Entries.Add(new GateListEntry { MapId = id, Name = ad, MinLevel = en, MaxLevel = cok, Available = true });
        r.Entries.Add(new GateListEntry { MapId = 7, Name = "Savaş Ovası", MinLevel = 35, MaxLevel = 60, Available = true, Pvp = true, Note = "PvP · en az 35. seviye" });
        r.Entries.Add(new GateListEntry { MapId = 8, Name = "War Camp Area", Available = false, Event = true, Note = "Cumartesi 21.00'de açılır" });
        return r;
    }

    static PvpRankingResponse OrnekSiralama(GameClient client)
    {
        var r = new PvpRankingResponse { Week = "2026-12-21", MyRank = 4, MyWeek = 120, MyTotal = 860 };
        int i = 0;
        foreach (var (ad, sinif, puan) in new[] { ("Karanlık Ok", CharacterClass.ClassRogue, 410), ("Alparslan", CharacterClass.ClassWarrior, 335), ("Mirza", CharacterClass.ClassMage, 220),
                     (client.World.Character.Name, client.World.Character.Class, 120), ("Şifacı Defne", CharacterClass.ClassPriest, 90) })
            r.Top.Add(new PvpRankEntry { Rank = ++i, Name = ad, Class = sinif, Faction = i % 2 == 0 ? Faction.First : Faction.Second, Level = 60 - i, Points = puan });
        return r;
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
        h.Ozel.AcListe(); await Bak("ozel_mesaj", h.Ozel); h.Ozel.Kapat();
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
        Binisme(kok, ad);
    }

    /// Üst üste binen düğmeler: iki düğmenin ortak alanı küçüğünün %15'inden büyükse yazar (iç içe olanlar ve kayan listeler sayılmaz).
    static void Binisme(Control kok, string ad)
    {
        var dugmeler = new System.Collections.Generic.List<Control>();
        void Gez(Node n)
        {
            if (n is Control c && !c.IsVisibleInTree() || n is ScrollContainer) return;
            if (n is BaseButton b) dugmeler.Add(b);
            foreach (var k in n.GetChildren()) Gez(k);
        }
        Gez(kok);
        for (int i = 0; i < dugmeler.Count; i++)
            for (int j = i + 1; j < dugmeler.Count; j++)
            {
                var (a, b) = (dugmeler[i], dugmeler[j]);
                if (a.IsAncestorOf(b) || b.IsAncestorOf(a)) continue;
                var (ra, rb) = (a.GetGlobalRect(), b.GetGlobalRect());
                float ortak = ra.Intersection(rb).Area, kucuk = Mathf.Min(ra.Area, rb.Area);
                if (kucuk > 0 && ortak > kucuk * 0.15f)
                    GD.Print($"[OTO-TEST] BİNİŞME {ad}: {kok.GetPathTo(a)} {ra} / {kok.GetPathTo(b)} {rb}");
            }
    }
}
