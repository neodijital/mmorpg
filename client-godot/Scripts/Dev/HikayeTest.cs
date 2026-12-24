// Hikâye denemesi (DevAutomation): --oto-test --tek-harita --hikaye (yerel sunucu, yeni karakter).
//   Açılışın kareleri, Kâhya'nın ilk sözleri (sonra ödül penceresi), bölüm girişi, kısa söz, Görevler → Hikâye sekmesi,
//   NPC selamı. --isim=Yavuz (GM) ile: bütün görevler bitmiş gibi gösterilip Hikâye sekmesinin dolu hâli ve son.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task HikayeTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var hud = ui.Hud;
        var h = GameDB.Hikaye ?? throw new Exception("sunucu hikâyeyi göndermedi");
        foreach (var k in h.People)
            if (k.Name != "" && HikayeKutusu.Portre(k) == null) throw new Exception("portresi yok: " + k.Id);
        foreach (var kareler in new[] { h.Opening, h.Ending })
            foreach (var k in kareler)
                if (!ResourceLoader.Exists($"res://Arayuz/hikaye/{k.Image}.jpg")) throw new Exception("hikâye resmi yok: " + k.Image);

        if (_myName == "Yavuz") { await HikayeDolu(ui, client, h); return; }

        for (int i = 0; i < 100 && !ui.Anlatim.Visible; i++) await Wait(0.1);
        if (!ui.Anlatim.Visible) throw new Exception("açılış başlamadı");
        for (int i = 0; i < h.Opening.Count; i++)
        {
            if (ui.Anlatim.Sira != i) throw new Exception($"kare sırası {ui.Anlatim.Sira}, beklenen {i}");
            await Wait(1.2);
            ui.Anlatim.Devam();   // yazıyı tamamla
            await Wait(0.2);
            await Shot("acilis_" + i);
            ui.Anlatim.Devam();
            await Wait(0.1);
        }
        if (ui.Anlatim.Visible) throw new Exception("açılış kapanmadı");
        for (int i = 0; i < 50 && !client.Rewards.StorySeen.Contains(Hikaye.Acilis); i++) await Wait(0.1);
        if (!client.Rewards.StorySeen.Contains(Hikaye.Acilis)) throw new Exception("açılışın görüldüğü sunucuya yazılmadı");

        // Kâhya: söz, ardından ödül penceresi.
        OtoYuruyus.Instance.GoreveGit(client.Rewards.MapQuests[0]);
        bool selam = false;
        for (int i = 0; i < 600 && hud.Konusma.Gorunen == ""; i++)
        {
            await Wait(0.1);
            if (!selam && Hikaye.Instance.SelamVeren != 0) { selam = true; await Wait(0.3); await Shot("selam"); }
        }
        if (hud.Konusma.Gorunen == "") throw new Exception("Kâhya konuşmadı");
        for (int n = 0; n < 6 && hud.Konusma.Gorunen != ""; n++)
        {
            string soz = hud.Konusma.Gorunen;
            await Wait(0.5);
            hud.Konusma.Ilerlet();
            await Wait(0.2);
            await Shot("kahya_" + n);
            if (hud.Kahya.Visible) throw new Exception("ödül penceresi söz bitmeden açıldı");
            GD.Print("[OTO-TEST] söz: " + soz);
            hud.Konusma.Ilerlet();
            await Wait(0.2);
        }
        for (int i = 0; i < 80 && !hud.Kahya.Visible; i++) await Wait(0.1);
        if (!hud.Kahya.Visible) throw new Exception("sözden sonra ödül penceresi açılmadı");
        hud.CloseWindows();

        // Şehir turu ve ilk bölümün girişi.
        for (int g = 0; g < 7 && !client.Rewards.StorySeen.Contains("cayirlar"); g++)
        {
            var q = QuestLogWindow.Current(client.Rewards, client.Me.Level, GameDB.MapAt(LocalPlayer.Instance.GlobalPosition.X, LocalPlayer.Instance.GlobalPosition.Z));
            if (q == null) break;
            GD.Print($"[OTO-TEST] görev: {q.Name}");
            OtoYuruyus.Instance.GoreveGit(q);
            for (int i = 0; i < 900 && client.Rewards.MapQuests[0].Id == q.Id; i++)
            {
                await Wait(0.1);
                if (hud.Konusma.Gorunen != "") hud.Konusma.Ilerlet();
            }
            await Wait(1.0);
            await Shot("sehir_" + g);
        }
        for (int i = 0; i < 200 && !client.Rewards.StorySeen.Contains("cayirlar"); i++)
        {
            await Wait(0.1);
            if (hud.Konusma.Gorunen != "") hud.Konusma.Ilerlet();
        }
        if (!client.Rewards.StorySeen.Contains("cayirlar")) throw new Exception("ilk bölümün girişi görülmedi");
        for (int i = 0; i < 30 && hud.Konusma.Gorunen == ""; i++) await Wait(0.1);
        await Wait(1);
        await Shot("bolum_girisi");
        hud.Quests.OpenStory();
        await Wait(0.5);
        if (hud.Konusma.Visible) throw new Exception("pencere açıkken konuşma kutusu görünüyor");
        await Shot("hikaye_sekmesi");
        await Defter(hud, client);
        await Shot("defter_bos");
        hud.CloseWindows();
    }

    async Task Defter(HudScreen hud, GameClient client)
    {
        hud.Quests.OpenBeasts();
        for (int i = 0; i < 50 && client.Beasts == null; i++) await Wait(0.1);
        if (client.Beasts == null) throw new Exception("Yaratık Defteri gelmedi");
        await Wait(0.5);
    }

    async Task HikayeDolu(GameUI ui, GameClient client, Story h)
    {
        var hud = ui.Hud;
        void Doldur(RewardState st)
        {
            foreach (var q in st.MapQuests) { q.Done = q.ChainId != "eski_devler"; q.Step = q.Done ? q.Steps : 3; }
        }
        client.OnRewardState += Doldur;   // sunucu gerçek durumu yolladıkça yeniden
        Doldur(client.Rewards);
        for (int i = 0; i < 100 && !ui.Anlatim.Visible; i++) await Wait(0.1);
        if (!ui.Anlatim.Visible) throw new Exception("sekiz parçayla son başlamadı");
        for (int i = 0; i < h.Ending.Count; i++)
        {
            await Wait(1.0);
            ui.Anlatim.Devam();
            await Wait(0.2);
            await Shot("son_" + i);
            ui.Anlatim.Devam();
            await Wait(0.1);
        }
        hud.Quests.OpenStory();
        await Wait(0.5);
        await Shot("hikaye_dolu");
        // Alttaki bölümün "Oku"su listeyi başa sarmasın.
        var kaydir = hud.Quests.FindChildren("*", "ScrollContainer", true, false)[0] as ScrollContainer;
        kaydir.ScrollVertical = 1100;
        await Wait(0.2);
        int once = kaydir.ScrollVertical;
        hud.Quests.Oku("kul_zirve");
        await Wait(0.5);
        await Shot("hikaye_okuma");
        if (once < 500 || Mathf.Abs(kaydir.ScrollVertical - once) > 5) throw new Exception($"liste kaydı: {once} → {kaydir.ScrollVertical}");
        // Yaratık Defteri'nin dolu hâli: her harita ve bosslar.
        await Defter(hud, client);
        int sayi = 3;
        foreach (var y in h.Beasts) client.Beasts.Kills[y.Id] = sayi += 7;
        client.Beasts.Kills.Remove("boz_ayi");
        foreach (int harita in new[] { 1, 2, 3, 4, 6, -1, -2 })
        {
            hud.Quests.DefterAc(harita);
            await Wait(0.5);
            await Shot("defter_" + harita);
        }
        hud.CloseWindows();
        // En uzun söz kutuya sığıyor mu.
        StoryLine uzun = null;
        foreach (var b in h.Chapters)
            foreach (var g in b.Quests)
                foreach (var l in g.Lines) if (uzun == null || l.Text.Length > uzun.Text.Length) uzun = l;
        hud.Konusma.Ekle(new[] { uzun, uzun }, true);
        for (int i = 0; i < 50 && hud.Konusma.Gorunen == ""; i++) await Wait(0.1);
        hud.Konusma.Ilerlet();
        await Wait(0.3);
        await Shot("en_uzun_soz");
        if (hud.Konusma.Tasan is { } t) throw new Exception("söz kutuya sığmıyor: " + t);
        // Sözü olan unique eşyaların bilgi kartı ekrana sığıyor mu (en uzun kart: set eşyası).
        foreach (var kod in new[] { "efsane_akinci_zirhi", "efsane_alp_silahi", "kahraman_otaci_silahi", "tulpar_nali_kolye", "zumrut_yildiz_asasi" })
        {
            hud.Popup.Show(kod, 1, new (string, Action)[] { ("Tak", () => { }), ("Sil", () => { }) }, 7);
            hud.Popup.Kilit(true, () => { });
            await Wait(0.3);
            await Shot("kart_" + kod);
            float boy = hud.Popup.Size.Y, ekran = hud.GetViewportRect().Size.Y;
            GD.Print($"[OTO-TEST] kart {kod}: {boy:0}/{ekran:0}");
            if (boy > ekran) throw new Exception($"{kod} kartı ekrana sığmıyor: {boy:0} > {ekran:0}");
        }
        hud.Popup.Visible = false;
        hud.Quests.OpenMap();
        await Wait(0.5);
        await Shot("harita_gorevleri");
        hud.Quests.OpenDaily();
        await Wait(0.5);
        await Shot("gunluk");
        hud.CloseWindows();
    }

    /// --bolge-tuccarlari (GM ile: --isim=Yavuz): geçitle bölge bölge gezer, tüccarların yanında görüntü alır.
    async Task BolgeTuccarlari(GameClient client)
    {
        foreach (int harita in new[] { 2, 3, 4, 6 })
        {
            var gecit = GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z).Gates[0].Pos;
            OtoYuruyus.Instance.Git(new Vector2(gecit.X, gecit.Z), 2f);
            for (int i = 0; i < 900 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
            client.GateTravel(harita);
            for (int i = 0; i < 600 && (GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z)?.Id != harita || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
            RemoteEntity t = null;
            for (int i = 0; t == null && i < 100; i++) { await Wait(0.1); t = Nearest(EntityKind.Npc, x => x.TypeId == "tuccar"); }
            if (t == null) throw new Exception($"{harita}: bölge tüccarı görünmüyor");
            var once = LocalPlayer.Instance.GlobalPosition;
            // Biraz yanında dur ki karakter tüccarı örtmesin.
            var yon = (once - t.GlobalPosition).Normalized();
            var yer = t.GlobalPosition + yon * 2.5f + yon.Cross(Vector3.Up) * 1.8f;
            OtoYuruyus.Instance.Git(new Vector2(yer.X, yer.Z), 0.5f);
            for (int i = 0; i < 300 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
            await Wait(1.5);
            GD.Print($"[OTO-TEST] {t.DisplayName}: {GameDB.KisiKodu(t.DisplayName)}, {FlatDist(t.GlobalPosition, LocalPlayer.Instance.GlobalPosition):0.0} m");
            await Shot("tuccar_" + GameDB.KisiKodu(t.DisplayName));
        }
    }
}
