// Nöbet Kulesi denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --kule (GM karakteri, yerel sunucu)
// Pencereden kuleye çıkar, katları /kule ile temizler, lütuf seçer, bekçinin yerdeki uyarısını ve kaçışı denetler; sonuç
// ekranını, yeniden çıkmayı, sıralamayı, günlüğü ve haftalık hedefleri dolaşır.
//   --kule-yalniz=gok: dövüşmeden on kuşağın göğünü serbest kamerayla çeker. --kule-yalniz=arayuz: gök turu olmadan.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KuleTest(GameUI ui, GameClient client)
    {
        var args = OS.GetCmdlineUserArgs();
        string Arg(string k, string d) => args.FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
        void Dogru(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA")}: {ne}");
            if (!ok) throw new Exception(ne);
        }
        async Task Bekle(Func<bool> f, string ne, double sn = 30)
        {
            for (double t = 0; t < sn && !f(); t += 0.05) await Wait(0.05);
            Dogru(f(), ne);
        }
        if (Arg("--kademe", "") is { Length: > 0 } kademe) GraphicsQuality.Set(Enum.Parse<GraphicsQuality.Level>(kademe, true));
        await Bekle(() => client.Me != null && KuleSahnesi.Tarif != null, "kule tarifi sunucudan geldi");
        var d = KuleSahnesi.Tarif;
        TowerInfo bilgi = null;
        TowerResult sonuc = null;
        GroundWarning uyari = null;
        client.OnTowerInfo += b => bilgi = b;
        client.OnTowerResult += r => sonuc = r;
        client.OnWorldUpdate += u => { foreach (var g in u.Warnings) if (!g.Friendly) uyari = g; };
        string yalniz = Arg("--kule-yalniz", "");
        var hud = ui.Hud;
        bool Sigar(Control c) => GetViewport().GetVisibleRect().Grow(1).Encloses(c.GetGlobalRect());
        async Task Komut(string s) { client.SendChat(ChatChannel.ChatLocal, s); await Wait(0.3); }

        hud.Events.Request();
        await Wait(1.2);
        await Shot("etkinlikler");
        hud.Events.OnOpenTower();
        // Haritaya yeni girene sunucu birkaç saniye "Harita yükleniyor" der; pencere o arada açılmışsa yeniden sorulur.
        for (int i = 0; i < 20 && (bilgi == null || bilgi.Blocked == "Harita yükleniyor."); i++) { await Task.Delay(500); bilgi = null; hud.Events.OnOpenTower(); await Bekle(() => bilgi != null, "kule bilgisi yeniden"); }
        await Bekle(() => bilgi != null, "kule bilgisi geldi");
        await Wait(0.4);
        Dogru(Sigar(hud.KuleWin), "pencere ekrana sığıyor");
        Dogru(bilgi.Blocked == "", "girilebiliyor " + bilgi.Blocked);
        await Shot("pencere");
        var once = LocalPlayer.Instance.GlobalPosition;
        hud.KuleWin.Close();
        client.TowerEnter();
        await Bekle(() => client.InTower && WorldBuilder.Kuruldu(d.MapId) && !WorldBuilder.YuklemeEkraniAcik, "kuleye çıkıldı", 120);
        var h = GameDB.MapAt(LocalPlayer.Instance.GlobalPosition.X, LocalPlayer.Instance.GlobalPosition.Z);
        var orta = new Vector3((h.Min.X + h.Max.X) / 2, 0, (h.Min.Z + h.Max.Z) / 2);
        await Wait(1);
        await Shot("giris");
        await Komut("/olmez");

        // Adlar ve hasar yazıları, tanıtım resminde görünmesin.
        var gizli = new System.Collections.Generic.List<Node3D>();
        void Yazisiz(bool ac)
        {
            void Tara(Node n, int d)
            {
                foreach (var c in n.GetChildren())
                    if (c is NameTag or FloatingText) { if (((Node3D)c).Visible) { gizli.Add((Node3D)c); ((Node3D)c).Visible = false; } }
                    else if (d < 2) Tara(c, d + 1);
            }
            if (ac) { Tara(WorldView.Instance, 0); Tara(LocalPlayer.Instance, 0); return; }
            foreach (var g in gizli) if (IsInstanceValid(g) && g is not FloatingText) g.Visible = true;
            gizli.Clear();
        }

        var cam = new Camera3D { Fov = 62, Far = 1200 };
        GetTree().Root.AddChild(cam);
        async Task Bak(string ad, Vector3 goz, Vector3 hedef, double bekle = 0.5)
        {
            hud.Visible = false;
            cam.GlobalPosition = orta + goz;
            cam.LookAt(orta + hedef);
            cam.MakeCurrent();
            await Wait(bekle);
            await Shot(ad);
            ulong R(RenderingServer.RenderingInfo i) => RenderingServer.GetRenderingInfo(i);
            GD.Print($"[KULE] {ad}: {R(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} çizim, {R(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000} bin üçgen, doku {R(RenderingServer.RenderingInfo.TextureMemUsed) >> 20} MB");
            CameraRig.Instance.MakeCurrent();
            hud.Visible = true;
        }
        if (yalniz == "alan")
        {
            // Uyarı alanları eğimli arazide de yere oturuyor mu: çevredeki en dik yerde dört biçim.
            client.TowerLeave();
            await Wait(0.5);
            client.TowerLeave();
            await Bekle(() => !client.InTower && WorldBuilder.Kuruldu(1) && !WorldBuilder.YuklemeEkraniAcik, "dışarı çıkıldı", 120);
            var ben = LocalPlayer.Instance.GlobalPosition;
            (float dik, Vector3 yer) = (0, ben);
            for (float x = -140; x <= 140; x += 7)
                for (float z = -140; z <= 140; z += 7)
                {
                    float Y(float a, float b) => WorldBuilder.GroundHeight(ben.X + x + a, ben.Z + z + b);
                    float e = Mathf.Abs(Y(8, 0) - Y(-8, 0)) + Mathf.Abs(Y(0, 8) - Y(0, -8));
                    if (e > dik && e < 7) (dik, yer) = (e, new Vector3(ben.X + x, Y(0, 0), ben.Z + z));
                }
            GD.Print($"[KULE] eğim {dik:0.0} m / 16 m, yer {yer}");
            string[] renk = { "kor", "buz", "zehir", "golge" };
            for (int i = 0; i < 4; i++)
                YerUyari.Ekle(WorldView.Instance, new GroundWarning { Id = (uint)(900000 + i), Shape = i, Radius = i == 2 ? 14 : 7, Inner = 3, Angle = 100, Width = 4, Yaw = 40, Ms = 4000, Color = renk[i], Name = "Deneme", Pos = new Vec2 { X = yer.X + (i % 2) * 16 - 8, Z = yer.Z + (i / 2) * 16 - 8 } });
            await Wait(1.6);
            orta = Vector3.Zero;
            await Bak("alan_egim", yer + new Vector3(-20, 16, -20), yer, 0.4);
            await Bak("alan_egim_yan", yer + new Vector3(24, 7, -6), yer, 0.2);
            return;
        }
        if (yalniz == "gok")
        {
            foreach (var b in d.Belts)
            {
                StilOrtam.SabitBolge = d.MapId + "_" + b.Sky;
                KuleSahnesi.GokSec(b.Sky);
                await Wait(2);
                if (b == d.Belts[0]) await Bak("yukleme", new(-31, 10, -34), new(0, -1, 2));
                await Bak("gok_" + b.Sky, new(-15, 5.5f, -17), new(4, 0.5f, 6));
            }
            await Bak("tepeden", new(0, 34, -26), new(0, 0, 0));
            await Bak("disaridan", new(-44, 13, -52), new(0, -6, 0));
            StilOrtam.SabitBolge = null;
            cam.QueueFree();
            return;
        }
        await Bekle(() => client.Tower?.Phase == 1 && Nearest(EntityKind.Monster, null) != null, "ilk kat başladı");
        PlayerCombat.Instance.Select(Nearest(EntityKind.Monster, null));
        PlayerCombat.Instance.AttackButton();
        await Wait(3);
        await Shot("dovus");
        PlayerCombat.Instance.StopAttack();
        await Komut("/full");
        async Task Temizle()
        {
            for (int i = 0; i < 12 && client.Tower?.Phase == 1; i++) { await Komut("/kule"); await Wait(2.3); }   // sohbet hız sınırı
            await Bekle(() => hud.Lutuflar.Visible, "lütuf kartları açıldı", 10);
        }
        await Temizle();
        await Wait(0.6);
        await Shot("lutuf");
        var ilk = hud.Lutuflar.Secim.Options.ToArray();
        Dogru(ilk.Length == 3 && ilk.Distinct().Count() == 3, "üç ayrı lütuf: " + string.Join(", ", ilk));
        int hak = hud.Lutuflar.Secim.Rerolls;
        client.TowerReroll();
        await Bekle(() => hud.Lutuflar.Secim is { } c && c.Rerolls == hak - 1, "yeniden dağıtıldı");
        string al = hud.Lutuflar.Secim.Options[0];
        hud.Lutuflar.Sec(al);
        await Bekle(() => client.Tower.Boons.Any(b => b.Id == al), "lütuf alındı: " + al);
        await Bekle(() => client.Tower.Phase == 1 && client.Tower.Floor == 2, "ikinci kat başladı");

        // Bekçi: uzakta durur, yerdeki alanı görür; bir kez kaçar, bir kez içinde kalır.
        foreach (int kat in new[] { 5, 10 })
        {
            await Wait(2.3);
            uyari = null;
            await Komut("/kule " + kat);
            await Bekle(() => client.Tower.Floor == kat && client.Tower.Boss, $"{kat}. kat: bekçi", 20);
            await Komut("/full");
            await Wait(1);
            var bekci = Nearest(EntityKind.Monster, null);
            PlayerCombat.Instance.Select(bekci);
            PlayerCombat.Instance.AttackButton();
            for (int i = 0; i < 12 && uyari == null; i++) { await Komut("/full"); for (double t = 0; t < 2.3 && uyari == null; t += 0.05) await Wait(0.05); }
            Dogru(uyari != null, "yerde uyarı alanı belirdi: " + uyari?.Name);
            await Wait(uyari.Ms / 1000.0 * 0.6);
            await Shot($"uyari{kat}");
            await Wait(uyari.Ms / 1000.0 * 0.45 + 0.15);
            await Shot($"patlama{kat}");
            if (kat == 5)
            {
                // Sitenin ve haberin resmi: bekçi ve alanı, yazısız.
                uyari = null;
                for (double t = 0; t < 14 && uyari == null; t += 0.05) await Wait(0.05);
                if (uyari != null)
                {
                    await Wait(uyari.Ms / 1000.0 * 0.35);
                    Yazisiz(true);
                    var b = new Vector3(uyari.Pos.X, 0, uyari.Pos.Z) - orta;
                    await Bak("bekci", b + new Vector3(-7.5f, 3.2f, -8.5f), b + new Vector3(0, 1.2f, 0), 0.1);
                    Yazisiz(false);
                }
            }
            if (client.Me.Hp <= 0) break;
            await Komut("/full");
        }
        PlayerCombat.Instance.StopAttack();
        // Kaçış: alan belirince yana koş.
        YerUyari.SonKacis = "";
        for (int i = 0; i < 6 && YerUyari.SonKacis == "" && client.Tower?.Phase == 1; i++)
        {
            uyari = null;
            for (double t = 0; t < 20 && uyari == null; t += 0.05) await Wait(0.05);
            if (uyari == null) break;
            var ben = LocalPlayer.Instance.GlobalPosition;
            var kac = uyari.Shape == 3 ? new Vector3(uyari.Pos.X, 0, uyari.Pos.Z) : ben + (orta - ben).Normalized().Rotated(Vector3.Up, 0.5f) * 11f;
            _ = WalkTo(kac, 0.5f);
            await Wait(uyari.Ms / 1000.0 + 0.25);
            if (YerUyari.SonKacis != "") await Shot("kacti");
            await Komut("/full");
        }
        Dogru(YerUyari.SonKacis != "", "alandan kaçıldı: " + YerUyari.SonKacis);

        // Birkaç lütuf birikince gösterge.
        await Wait(2.3);
        await Komut("/kule 26");
        await Komut("/full");
        for (int i = 0; i < 4; i++)
        {
            await Bekle(() => client.Tower?.Phase == 1, "kat sürüyor", 15);
            await Wait(2.3);
            await Temizle();
            hud.Lutuflar.Sec(hud.Lutuflar.Secim.Options[i % 3]);
            await Wait(0.5);
        }
        await Bekle(() => client.Tower?.Phase == 1, "sıradaki kat", 15);
        await Wait(2);
        await Shot("gosterge");
        // Katın ortasında bağlantı kopar, döner: kat ve lütuflar durur.
        int kopmaKat = client.Tower.Floor, lutuf = client.Tower.Boons.Count;
        await KoparVeDon(client);
        Dogru(client.Tower?.Floor == kopmaKat && client.Tower.Boons.Count == lutuf && client.Tower.Phase == 1, $"dönünce {kopmaKat}. kat sürüyor, {lutuf} lütuf duruyor");
        await Bak("sahne", new(-15, 5.5f, -17), new(4, 0.5f, 6));

        client.TowerLeave();
        await Bekle(() => sonuc != null && hud.KuleBitis.Visible, "sonuç ekranı", 10);
        await Wait(0.4);
        Dogru(Sigar(hud.KuleBitis), "sonuç ekrana sığıyor");
        Dogru(sonuc.Floor > 0 && sonuc.NewBest, $"{sonuc.Floor}. kat sayıldı");
        await Shot("sonuc");
        client.TowerEnter();
        await Bekle(() => client.Tower is { Phase: 0 or 1 } && !hud.KuleBitis.Visible, "yeniden çıkıldı", 10);
        await Wait(1);
        client.TowerLeave();
        await Bekle(() => hud.KuleBitis.Visible, "ikinci sonuç", 10);
        await Wait(0.4);
        hud.KuleBitis.Close();
        await Bekle(() => !client.InTower && FlatDist(LocalPlayer.Instance.GlobalPosition, once) < 30 && !WorldBuilder.YuklemeEkraniAcik, "geldiği yere döndü", 120);
        for (int s = 1; s <= 2; s++)
        {
            bilgi = null;
            hud.KuleWin.Request(s);
            await Bekle(() => bilgi != null, "bilgi yenilendi");
            await Wait(0.4);
            await Shot(s == 1 ? "siralama" : "gunluk");
        }
        Dogru(bilgi.Ranking.Any(r => r.Me) && bilgi.Pages.Count > 0, $"sıralamada var, {bilgi.Pages.Count} sayfa");
        hud.KuleWin.Sekme(0);
        await Wait(0.3);
        await Shot("pencere_sonra");
        hud.KuleWin.Close();
        hud.Quests.OpenWeekly();
        await Bekle(() => client.Weekly != null, "haftalık hedefler geldi");
        await Wait(0.5);
        Dogru(Sigar(hud.Quests), "görevler penceresi sığıyor");
        await Shot("haftalik");
        cam.QueueFree();
    }
}
