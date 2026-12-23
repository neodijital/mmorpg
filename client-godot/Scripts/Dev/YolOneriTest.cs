// Yol gösteren öneriler denemesi (DevAutomation): --oto-test --tek-harita --yol-oneri --isim=Yavuz [--donus] (yerel sunucuyla,
// yeni açılmış GM karakteri). Sırayla: Kâhya görevi, alınmamış ödül önerisi, ödülden gelen binekle uzun yolda "Bin",
// kutu önerisi, dolu çantada tüccar önerisi; her birinin düğmesi doğru pencereyi açıyor mu.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task YolOneriTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var hud = ui.Hud;
        var oneri = hud.Oneri;
        var yuru = OtoYuruyus.Instance;

        // Araya giren başka önerileri (eşya, puan) kapatarak bekle.
        async Task Oneri(string ad, double sure = 15)
        {
            for (int i = 0; i < sure * 10 && !oneri.Anahtar.StartsWith(ad); i++)
            {
                if (oneri.Anahtar != "") { GD.Print($"[OTO-TEST] kapatılan öneri: {oneri.Anahtar}"); oneri.Kapat(); }
                await Wait(0.1);
            }
            if (!oneri.Anahtar.StartsWith(ad)) throw new Exception($"öneri çıkmadı: {ad} (görünen: {oneri.Anahtar})");
            GD.Print($"[OTO-TEST] öneri: {ad}");
            await Wait(0.3);
            await Shot("oneri_" + ad.TrimEnd(':'));
        }
        void Bas() => oneri.Dugme.EmitSignal(BaseButton.SignalName.Pressed);
        async Task Var(string ne, Func<bool> acildi)
        {
            for (int i = 0; i < 900 && !acildi(); i++) await Wait(0.1);
            if (!acildi()) throw new Exception(ne + " açılmadı");
            GD.Print($"[OTO-TEST] {ne} açıldı");
        }
        async Task Uzaklas(float x, float z)
        {
            hud.CloseWindows();
            var c = GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z).City;
            yuru.Git(new Vector2(c.X + x, c.Z + z), 3f);
            for (int i = 0; i < 600 && yuru.Aktif; i++) await Wait(0.1);
        }

        async Task TopluSatis()
        {
            // Gereksizleri Sat: işe yaramayan sıradan eşya gider; takı, nadir, yükseltilmiş ve ilerisi için olanlar kalır.
            hud.CloseWindows();
            client.SendChat(ChatChannel.ChatLocal, "/temizle");
            await Wait(1.5);
            // Kendi sınıfının (Büyücü) eşyası: takılıdan kötüsü gider, boş yuvaya uyanı kalır.
            client.SendChat(ChatChannel.ChatLocal, "/ver altin_cubbe");
            await Wait(1.2);
            foreach (var s in client.Inventory.Items) if (s.ItemId == "altin_cubbe") { client.UseItem(s.Slot); break; }
            await Wait(1);
            foreach (var k in new[] { "gumus_cubbe", "gumus_sapka", "gumus_migfer", "gumus_baslik", "gumus_plaka_zirh", "gumus_hancer", "kurt_disi_kolye", "kucuk_can_iksiri 5" })
            {
                client.SendChat(ChatChannel.ChatLocal, "/ver " + k);
                await Wait(1.2);
            }
            int once = client.Inventory.Items.Count;
            long gold = client.Me.Gold;
            hud.OpenShop();
            hud.Shop.DevSelect(true, null);
            await Wait(0.5);
            await Shot("toplu_sat");
            Button top = null;
            foreach (var n in hud.Shop.FindChildren("*", "Button", true, false))
                if (n is Button b && b.IsVisibleInTree() && b.Text.StartsWith("Gereksizleri Sat")) top = b;
            if (top == null) throw new Exception("Gereksizleri Sat düğmesi yok");
            GD.Print($"[OTO-TEST] {top.Text}");
            top.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.5);
            await Shot("toplu_sat_onay");
            ui.PressMessageOk();
            await Wait(2);
            var duran = new System.Collections.Generic.List<string>();
            foreach (var s in client.Inventory.Items) duran.Add(s.ItemId);
            GD.Print($"[OTO-TEST] {once} eşyadan duran: {string.Join(", ", duran)}; Gold +{client.Me.Gold - gold}");
            if (duran.Contains("gumus_migfer") || duran.Contains("gumus_hancer") || duran.Contains("gumus_cubbe") || !duran.Contains("gumus_sapka") || !duran.Contains("kurt_disi_kolye") || !duran.Contains("kucuk_can_iksiri") || client.Me.Gold <= gold)
                throw new Exception("toplu satış yanlış");
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--toplu") >= 0)
        {
            // Açılış şehrin ortasında: önce tüccara.
            yuru.TuccaraGit(silahli: true);
            await Var("Tüccar", () => hud.Shop.Visible);
            await TopluSatis();
            return;
        }

        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--yollar") >= 0)
        {
            // Her haritada girişten (ilk geçit; şehir varsa meydan) her canavar bölgesine, tüccara ve geçide yol var mı.
            int kotu = 0, bakilan = 0;
            foreach (var m in GameDB.Maps)
            {
                var bas = m.City != null && m.CityRadius > 0 ? new Vector2(m.City.X, m.City.Z) : m.Gates.Count > 0 ? new Vector2(m.Gates[0].Pos.X, m.Gates[0].Pos.Z) : Vector2.Zero;
                if (bas == Vector2.Zero) { GD.Print($"[OTO-TEST] {m.Name}: giriş yok, atlandı"); continue; }
                var t = Terrain.At(bas.X, bas.Y);
                if (t == null || !t.Ready) { GD.Print($"[OTO-TEST] {m.Name}: arazi hazır değil"); continue; }
                var hedefler = new System.Collections.Generic.List<(string, Vector2, float)>();
                foreach (var s in m.Spawns) hedefler.Add((s.MonsterId, new Vector2(s.Center.X, s.Center.Z), Mathf.Max(6, s.Radius * 0.8f)));
                foreach (var s in m.Shops) hedefler.Add(("tüccar", new Vector2(s.Pos.X, s.Pos.Z), 6));
                foreach (var g in m.Gates) hedefler.Add(("geçit", new Vector2(g.Pos.X, g.Pos.Z), 4));
                double enUzunMs = 0;
                foreach (var (ad, yer, pay) in hedefler)
                {
                    ulong u0 = Time.GetTicksUsec();
                    var yol = await Task.Run(() => YolBul.Bul(t, bas, yer));
                    enUzunMs = Math.Max(enUzunMs, (Time.GetTicksUsec() - u0) / 1000.0);
                    bakilan++;
                    float kalan = yol.Count == 0 ? bas.DistanceTo(yer) : yol[^1].DistanceTo(yer);
                    if (kalan <= pay) continue;
                    kotu++;
                    GD.Print($"[OTO-TEST] ULAŞILMIYOR {m.Name}: {ad} ({yer.X - m.Min.X:0}, {yer.Y:0}) kalan {kalan:0} m");
                }
                GD.Print($"[OTO-TEST] {m.Name}: {hedefler.Count} hedef, en uzun hesap {enUzunMs:0} ms");
            }
            GD.Print($"[OTO-TEST] toplam {bakilan} hedef, ulaşılamayan {kotu}");
            return;
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--olum") >= 0)
        {
            // Ölüm ekranı: yerelde ölü sayılıp birkaç durumun yazısı görüntülenir.
            var me = client.Me.Clone();
            async Task Ol(string ad, int puan, long gold)
            {
                var d = me.Clone();
                (d.Dead, d.FreePoints, d.Gold, d.Hp, d.Exp) = (true, puan, gold, 0, me.Exp);
                client.GetType().GetProperty("Me").GetSetMethod(true).Invoke(client, new object[] { d });
                await Wait(0.4);
                await Shot("olum_" + ad);
                client.GetType().GetProperty("Me").GetSetMethod(true).Invoke(client, new object[] { me.Clone() });
                await Wait(0.4);
            }
            await Ol("puan", 4, 0);
            await Ol("gold", 0, 50000);
            await Ol("genel", 0, 0);
            return;
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--donus") >= 0)
        {
            // Şehirden uzaklaş, dövüş bitmiş say: tüccara "Git" yolu Dönüş'le kısaltmalı.
            await Uzaklas(-210, 60);   // tüccar şehrin doğusunda
            var uzak = LocalPlayer.Instance.Position;
            GD.Print($"[OTO-TEST] uzakta: {uzak}");
            yuru.TuccaraGit();
            double t0 = Time.GetTicksMsec() / 1000.0;
            bool isin = false;
            var onceki = uzak;
            for (int i = 0; i < 1200 && !hud.Shop.Visible; i++)
            {
                await Wait(0.1);
                var p = LocalPlayer.Instance.Position;
                isin |= p.DistanceTo(onceki) > 40;
                onceki = p;
            }
            GD.Print($"[OTO-TEST] tüccara {Time.GetTicksMsec() / 1000.0 - t0:0} sn, ışınlandı {isin}");
            if (!isin || !hud.Shop.Visible) throw new Exception("Dönüş kullanılmadı ya da dükkân açılmadı");
            return;
        }

        // İksir seçimi: eksiği kapatan en küçük iksir, kapatan yoksa en büyüğü; çantadaki sıradan bağımsız.
        foreach (var sira in new[] { "kucuk,orta,dev", "dev,orta,kucuk", "orta,dev,kucuk" })
        {
            var canta = new InventoryState();
            foreach (var ad in sira.Split(',')) canta.Items.Add(new ItemStack { Slot = canta.Items.Count, ItemId = ad + "_can_iksiri", Count = 5 });
            foreach (var (eksik, beklenen) in new[] { (0, "kucuk"), (50, "kucuk"), (100, "orta"), (300, "dev"), (2000, "dev") })
                if (canta.Items[PlayerCombat.IksirYuvasi(canta, true, eksik)].ItemId != beklenen + "_can_iksiri")
                    throw new Exception($"iksir seçimi yanlış: {sira}, eksik {eksik}");
        }
        GD.Print("[OTO-TEST] iksir seçimi doğru");

        // Görev kalmayınca takipçinin göndereceği canavar: her seviyede bulunmalı ve seviyeyi geçmemeli.
        foreach (int sv in new[] { 1, 4, 8, 12, 20, 33, 47, 60 })
        {
            if (OtoYuruyus.UygunCanavar(sv) is not var (h, m)) throw new Exception($"seviye {sv} için canavar yok");
            GD.Print($"[OTO-TEST] seviye {sv}: {m} (harita {h})");
        }
        // Bütün görevleri kilitli bir oyuncu: takipçi "yeni görev şu seviyede" der ve canavara yürütür.
        var gercek = client.Rewards;
        var sahte = gercek.Clone();
        sahte.Quests.Clear();
        foreach (var q in sahte.MapQuests) { q.Guardian = q.MapId == 1; q.MinLevel = q.Guardian ? 1 : 61; }
        void Odul(RewardState r) => client.GetType().GetProperty("Rewards").GetSetMethod(true).Invoke(client, new object[] { r });
        Odul(sahte);
        await Wait(1.2);
        await Shot("takip_kas");
        hud.GorevGit.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(1);
        GD.Print($"[OTO-TEST] görevsiz Git: {yuru.Aktif} {yuru.GorevId}");
        if (!yuru.Aktif || yuru.GorevId != "kas") throw new Exception("görevsizken Git canavara yürütmedi");
        yuru.Birak();
        Odul(gercek);
        await Wait(1);

        if (oneri.Anahtar == "odul") throw new Exception("Kâhya görevi sürerken ödül önerilmemeli");
        hud.GorevGit.EmitSignal(BaseButton.SignalName.Pressed);
        for (int i = 0; i < 600 && yuru.Aktif; i++) await Wait(0.1);
        await Wait(3);   // ödül penceresi kendiliğinden açılır; almadan kapat
        await Uzaklas(0, 25);
        await Oneri("odul");
        Bas();
        await Var("Kâhya penceresi", () => hud.Kahya.Visible);
        client.ClaimLoginReward();
        for (int i = 0; i < 50 && (client.Mounts?.Owned.Count ?? 0) == 0; i++) await Wait(0.1);
        hud.CloseWindows();

        // Uzun yol: tüccar şehrin öbür ucunda.
        yuru.TuccaraGit();
        await Oneri("binek", 5);
        Bas();
        for (int i = 0; i < 40 && client.Mounts.Active == ""; i++) await Wait(0.1);
        if (client.Mounts.Active == "") throw new Exception("bineğe binilmedi");
        if (!yuru.Aktif) throw new Exception("binince yürüyüş durdu");
        await Var("Tüccar", () => hud.PencereAcik);
        await Uzaklas(0, 0);

        // Gold gelince: dükkândaki daha iyi eşya, varınca bilgisi açık.
        client.SendChat(ChatChannel.ChatLocal, "/gold 5000");
        await Oneri("al:");
        Bas();
        await Var("Dükkânda önerilen eşya", () => hud.Shop.Visible && hud.Popup.Visible);
        await Wait(0.5);
        await Shot("dukkan_onerilen");
        hud.Popup.Visible = false;
        await Uzaklas(0, 0);

        client.SendChat(ChatChannel.ChatLocal, "/ver bronz_kutu 3");
        await Uzaklas(0, 30);
        await Oneri("kutu");
        Bas();
        await Var("Hazinedar penceresi", () => hud.Treasury.Visible);
        await Uzaklas(0, 30);

        client.SendChat(ChatChannel.ChatLocal, "/ver silah");
        await Oneri("canta");
        Bas();
        await Var("Tüccar", () => hud.PencereAcik);
        await Wait(0.5);
        await Shot("tuccar_acildi");
        if (!hud.Shop.SatisAcik) throw new Exception("dolu çantada dükkân Sat sayfasında açılmadı");
        await TopluSatis();
    }
}
