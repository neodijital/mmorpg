// Baştan oynama denemesi (DevAutomation): --oto-test --tek-harita --bastan-oyna [--sure=1500] [--kare=12] [--sinif=1..4]
// Yeni bir karakteri oyuncunun gördüğü düğmelerle oynar: görev takipçisinde "Git", "Saldır", skill, "Topla", iksir,
// öneri kartı. GM komutu kullanmaz. Her görevin süresini, ölümleri ve iksirleri yazar; amaç yeni oyuncunun takılacağı yeri
// ve boşlukları bulmak (denge ölçümü değildir). Görev 6 dakika ilerlemezse neden takıldığını yazıp durur.

using System;
using System.Globalization;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task BastanOynaTest(GameUI ui, GameClient client, string[] args)
    {
        double sure = 1500;
        foreach (var a in args)
            if (a.StartsWith("--sure=")) sure = double.Parse(a.Substring(7), CultureInfo.InvariantCulture);
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var hud = ui.Hud;
        var pc = PlayerCombat.Instance;
        var sinif = client.World.Character.Class;
        double Saat() => Time.GetTicksMsec() / 1000.0;
        double t0 = Saat(), gorevBasi = t0, ilerleme = t0, sonGit = 0, sonIksir = 0, sonSkill = 0;
        string gorev = "";
        int sayac = -1, olum = 0, iksir = 0, seviye = client.Me.Level, siradaki = 0;
        bool olu = false;
        ulong kare0 = Engine.GetProcessFrames();
        // Takılan kareler: 50 ms'yi aşanlar ve en uzunu.
        _uzunKare ??= new UzunKare(GetTree());
        void Yaz(string s) => GD.Print($"[OTO-TEST] {Saat() - t0,5:0} sn  {(Engine.GetProcessFrames() - kare0) / Mathf.Max(1, Saat() - t0):0} fps  sv {client.Me.Level}  {s}");
        // Bağlantı durumu değişince yazılır (kopma, oyuna dönüş, giriş ekranı).
        var durum = client.State;
        GetTree().ProcessFrame += () => { if (client.State != durum) { Yaz($"bağlantı: {durum} → {client.State}"); durum = client.State; } };

        // Dakikada bir bellek ve düğüm sayısı: sürekli artıyorsa bir şey bırakılmıyordur.
        double sonOlcum = 0;
        // --kare=SN: bu aralıkla ekran görüntüsü (arada 3B çizilmez, yavaş makinede oyun akar).
        double kareAra = 0, sonKare = 0;
        foreach (var a in args) if (a.StartsWith("--kare=")) kareAra = double.Parse(a.Substring(7), CultureInfo.InvariantCulture);
        if (kareAra > 0) GetViewport().Disable3D = true;
        void Olc()
        {
            if (Saat() - sonOlcum < 60) return;
            sonOlcum = Saat();
            _uzunKare.Atla = true;
            double M(Performance.Monitor m) => Performance.GetMonitor(m);
            Yaz($"bellek: motor {M(Performance.Monitor.MemoryStatic) / 1048576:0} MB, C# {GC.GetTotalMemory(true) / 1048576.0:0} MB, nesne {M(Performance.Monitor.ObjectCount):0}, " +
                $"kaynak {M(Performance.Monitor.ObjectResourceCount):0}, düğüm {M(Performance.Monitor.ObjectNodeCount):0}, sahipsiz {M(Performance.Monitor.ObjectOrphanNodeCount):0}");
        }

        // --bolum=N: önce geçitle o haritaya geç, oradaki bölümü oyna (GM karakteriyle hızlı bakış).
        int bolum = 0;
        foreach (var a in args) if (a.StartsWith("--bolum=")) bolum = int.Parse(a.Substring(8));
        if (bolum > 1)
        {
            // GM donansın: her türden verilenlerin takılmaya değer olanlarını tak, kalanını sil.
            foreach (var st in new[] { StatType.StatInt, StatType.StatVit, StatType.StatDex })
                for (int k = 0; k < 40 && client.Me.FreePoints >= 5; k++) { client.AddStat(st, 5); await Wait(0.1); }
            foreach (var tur in new[] { "silah buyucu", "zirh", "zirh", "zirh", "kask", "kask", "eldiven", "eldiven", "cizme", "cizme", "kolye" })
            {
                client.SendChat(ChatChannel.ChatLocal, "/ver " + tur);
                await Wait(1.2);
                for (int k = 0; k < 6; k++)
                {
                    int en = 0, yuva = -1;
                    foreach (var st in client.Inventory.Items)
                    {
                        int f = OneriKarti.Fayda(GameDB.Item(st.ItemId), st.Plus, client.Inventory, out _);
                        if (f > en) (en, yuva) = (f, st.Slot);
                    }
                    if (yuva < 0) break;
                    client.UseItem(yuva);
                    await Wait(0.6);
                }
                client.SendChat(ChatChannel.ChatLocal, "/temizle");
                await Wait(0.6);
            }
            await Wait(1.5);   // sunucu art arda komutları yutar
            client.SendChat(ChatChannel.ChatLocal, "/ver buyuk_can_iksiri 200");
            await Wait(1.5);
            Yaz($"can iksiri {PlayerCombat.Instance.PotionCount(true)}");
            var g = GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z).Gates[0].Pos;
            OtoYuruyus.Instance.Git(new Vector2(g.X, g.Z), 2f);
            for (int i = 0; i < 900 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
            client.GateTravel(bolum);
            for (int i = 0; i < 600 && (GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z)?.Id != bolum || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
            Yaz($"harita {GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z)?.Id}");
        }

        while (Saat() - t0 < sure)
        {
            await Wait(0.25);
            Olc();
            if (kareAra > 0 && Saat() - sonKare > kareAra)
            {
                sonKare = Saat();
                GetViewport().Disable3D = false;
                await Wait(0.3);
                await Shot($"an_{Saat() - t0:000}");
                GetViewport().Disable3D = true;
            }
            var me = client.Me;
            if (me.Dead)
            {
                if (!olu) { olu = true; olum++; Yaz($"ÖLDÜ ({olum}), görev {gorev}"); await Wait(1); await Shot("oldu_" + olum); }
                client.Revive();
                await Wait(1);
                continue;
            }
            olu = false;
            if (me.Level != seviye) { seviye = me.Level; Yaz($"seviye {seviye}, Gold {me.Gold}, can iksiri {pc.PotionCount(true)}"); }
            if (me.FreePoints > 0)
            {
                var ana = sinif switch { CharacterClass.ClassWarrior => StatType.StatStr, CharacterClass.ClassRogue => StatType.StatDex, _ => StatType.StatInt };
                client.AddStat(ana, me.FreePoints);
                await Wait(0.5);
            }
            if (me.Hp < me.MaxHp * 0.4f && Saat() - sonIksir > 2 && pc.PotionCount(true) > 0) { sonIksir = Saat(); iksir++; pc.DrinkPotion(true); }
            if (me.Mp < me.MaxMp * 0.2f && Saat() - sonIksir > 2 && pc.PotionCount(false) > 0) { sonIksir = Saat(); pc.DrinkPotion(false); }

            string o = hud.Oneri.Anahtar;
            if (o.StartsWith("esya") || o == "binek") { Yaz("öneri: " + o); hud.Oneri.Dugme.EmitSignal(BaseButton.SignalName.Pressed); }
            if (o.StartsWith("al:") && !pc.Attacking)
            {
                Yaz("öneri: " + o);
                hud.Oneri.Dugme.EmitSignal(BaseButton.SignalName.Pressed);
                for (int i = 0; i < 1200 && OtoYuruyus.Instance.Aktif && !client.Me.Dead; i++) await Wait(0.1);
                for (int i = 0; i < 50 && !hud.Popup.Visible; i++) await Wait(0.1);
                if (!hud.Popup.Visible) { Yaz("dükkân eşyayı açmadı"); await Shot("dukkan_acilmadi"); }
                else { client.ShopBuy(o.Substring(3), 1); Yaz("alındı: " + o.Substring(3)); }
                await Wait(1);
                // Dükkândayken "Seninkinden iyi" işaretli öbür eşyalar da alınır (iksire 500 Gold kalsın).
                foreach (var id in GameDB.ShopItems)
                    if (GameDB.Item(id) is { } it && it.Price + 500 <= client.Me.Gold && OneriKarti.Fayda(it, 0, client.Inventory, out _) > 0)
                    {
                        client.ShopBuy(id, 1);
                        await Wait(0.6);
                        foreach (var s in client.Inventory.Items) if (s.ItemId == id) { client.UseItem(s.Slot); break; }
                        await Wait(0.6);
                        Yaz("dükkândan: " + id);
                    }
                hud.Popup.Visible = false;
                hud.CloseWindows();
                sonGit = 0;
                continue;
            }
            if (o.StartsWith("iksir") && !pc.Attacking)
            {
                var ik = OneriKarti.UygunIksir(me, o == "iksir");
                Yaz($"öneri: {o} ({ik?.Id})");
                hud.Oneri.Dugme.EmitSignal(BaseButton.SignalName.Pressed);
                for (int i = 0; i < 1200 && OtoYuruyus.Instance.Aktif && !client.Me.Dead; i++) await Wait(0.1);
                for (int i = 0; i < 50 && !hud.Popup.Visible; i++) await Wait(0.1);
                if (!hud.Popup.Visible) { Yaz("dükkân iksiri açmadı"); await Shot("dukkan_acilmadi"); }
                else { int n = (int)System.Math.Min(60, client.Me.Gold / 2 / ik.Price); client.ShopBuy(ik.Id, n); Yaz($"alındı: {ik.Id} x{n}"); }
                await Wait(1);
                hud.Popup.Visible = false;
                hud.CloseWindows();
                sonGit = 0;
                continue;
            }
            if (o == "odul") { client.ClaimLoginReward(); }

            if (hud.Kahya.Visible && !client.Rewards.LoginClaimed) { Yaz("giriş ödülü alındı"); client.ClaimLoginReward(); await Wait(1); hud.CloseWindows(); }
            // Görev yoksa takipçi seviyeye uygun canavara gönderir: o zaman sayaç XP'dir.
            var q = QuestLogWindow.Current(client.Rewards, me.Level, GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z))
                    ?? new MapQuestInfo { Id = "kas" + me.Level, Have = (int)me.Exp };
            if (q.Id != gorev)
            {
                if (gorev != "") Yaz($"bitti: {gorev}, {Saat() - gorevBasi:0} sn, Gold {me.Gold}");
                if (q.Id.StartsWith("kas")) await Shot(q.Id);
                gorev = q.Id;
                (gorevBasi, ilerleme, sayac, sonGit) = (Saat(), Saat(), -1, 0);
            }
            if (q.Have != sayac) { if (sayac >= 0 && q.MonsterId != "") Yaz($"{q.MonsterId} {q.Have}/{q.Need}, can {me.Hp}/{me.MaxHp}"); sayac = q.Have; ilerleme = Saat(); }
            if (Saat() - ilerleme > 360)
            {
                Yaz($"TAKILDI: {gorev} {q.Have}/{q.Need}, yer {LocalPlayer.Instance.Position}, hedef {pc.Target?.DisplayName}");
                await Shot("takildi");
                throw new Exception("görev ilerlemiyor: " + gorev);
            }

            if (hud.Gates.Visible)
            {
                // Listede görevin haritası en üstte: ilk açık "Git".
                await Wait(1);
                Button git = null;
                foreach (var n in hud.Gates.FindChildren("*", "Button", true, false))
                    if (git == null && n is Button { Text: "Git", Disabled: false } b) git = b;
                if (git == null) { Yaz("geçitte açık harita yok"); await Shot("gecit"); return; }
                int eski = GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z)?.Id ?? 0;
                git.EmitSignal(BaseButton.SignalName.Pressed);
                int yeni = eski;
                for (int i = 0; i < 600 && (yeni == eski || WorldBuilder.YuklemeEkraniAcik); i++)
                {
                    await Wait(0.1);
                    yeni = GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z)?.Id ?? 0;
                }
                Yaz($"harita {eski} → {yeni}");
                if (yeni == eski) throw new Exception("geçitten geçilemedi");
                sonGit = 0;
                continue;
            }
            if (hud.ToplaDugmesi.Visible && !pc.Attacking) { hud.ToplaDugmesi.EmitSignal(BaseButton.SignalName.Pressed); await Wait(0.8); continue; }
            if (OtoYuruyus.Instance.Aktif) continue;
            var t = pc.Target;
            if (!q.HasTarget && t != null && !t.Dead && t.Kind == EntityKind.Monster)
            {
                if (!pc.Attacking) pc.AttackButton();
                if (Saat() - sonSkill > 1.2)
                {
                    sonSkill = Saat();
                    var sk = GameDB.SkillsOf(sinif);
                    for (int i = 0; i < sk.Count; i++)
                    {
                        var s = sk[siradaki++ % sk.Count];
                        if (s.Level > me.Level || s.Target == "yer" || s.Area == "yer" || s.Target == "olu_dost" || pc.CooldownLeft(s.Id) > 0 || me.Mp < GameDB.SkillMp(s)) continue;
                        if (s.Target == "dost" && me.Hp > me.MaxHp * 0.7f) continue;
                        pc.UseSkill(s);
                        break;
                    }
                }
                continue;
            }
            if (Saat() - sonGit > 2 && hud.GorevGit != null)
            {
                sonGit = Saat();
                hud.CloseWindows();
                hud.GorevGit.EmitSignal(BaseButton.SignalName.Pressed);
            }
        }
        Yaz($"süre doldu; görev {gorev}, ölüm {olum}, içilen can iksiri {iksir}, Gold {client.Me.Gold}, bağlantı {client.State}, takılan kare {_uzunKare.Sayi}, en uzunu {_uzunKare.EnUzun:0} ms");
    }

    /// --uzun-kare: her denemede 50 ms'yi aşan kareleri nedeniyle yazar.
    UzunKare _uzunKare;

    class UzunKare
    {
        public int Sayi;
        public double EnUzun;
        /// Sıradaki kare sayılmasın (dakikalık bellek ölçümü çöp toplamayı zorlar).
        public bool Atla;

        public UzunKare(SceneTree tree)
        {
            // Uzun karede ağaca giren düğümler ve çöp toplama: takılmanın nedeni buradan görülür.
            var giren = new System.Collections.Generic.List<string>();
            tree.NodeAdded += n => { if (giren.Count < 400) giren.Add(n.GetType().Name + ":" + n.Name); };
            double onceki = Time.GetTicksUsec() / 1000.0;
            int cop = GC.CollectionCount(0), cop2 = GC.CollectionCount(2);
            tree.ProcessFrame += () =>
            {
                double t = Time.GetTicksUsec() / 1000.0, d = t - onceki;
                onceki = t;
                int c0 = GC.CollectionCount(0), c2 = GC.CollectionCount(2);
                if (!Atla)
                {
                    EnUzun = Math.Max(EnUzun, d);
                    if (d > 50)
                    {
                        Sayi++;
                        GD.Print($"[OTO-TEST] uzun kare {d:0} ms (çöp {c0 - cop}/{c2 - cop2}), yeni {giren.Count} düğüm: {string.Join(" ", giren.GetRange(0, Math.Min(giren.Count, 14)))}");
                    }
                }
                Atla = false;
                (cop, cop2) = (c0, c2);
                giren.Clear();
            };
        }
    }
}
