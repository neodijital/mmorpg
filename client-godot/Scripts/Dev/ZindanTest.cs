// Süreli zindan denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --zindan (GM karakteri, yerel sunucu)
// Etkinlikler penceresinden zindana girer, odaları /zindan komutuyla temizleyip kapıların açıldığını, süre şeridini,
// boss'u ve ödülü denetler; her odadan oyun kamerasıyla ve serbest kamerayla görüntü alır.
//   --zindan-yalniz=gez: dövüşmeden yalnız serbest kamerayla gezer, kralın afişini çeker; --zindan-yalniz=boss: odaları görüntüsüz geçer,
//   yalnız boss'u yakından çeker; --zindan-yalniz=kapi: oda temizlenirken kamera kapıya arkasını döner, sonra bakınca kapının
//   gerçekten açıldığını denetler ve açılışı kare kare çeker. --kademe=PilTasarrufu|Dengeli|Yuksek.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task ZindanTest(GameUI ui, GameClient client)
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
            for (double t = 0; t < sn && !f(); t += 0.1) await Wait(0.1);
            Dogru(f(), ne);
        }
        if (Arg("--kademe", "") is { Length: > 0 } kademe) GraphicsQuality.Set(Enum.Parse<GraphicsQuality.Level>(kademe, true));
        await Bekle(() => client.Me != null && ZindanSahnesi.Tarif != null, "zindan tarifi sunucudan geldi");
        var d = ZindanSahnesi.Tarif;
        DungeonInfo bilgi = null;
        EventStatus durum = null;
        client.OnDungeonInfo += b => bilgi = b;
        client.OnEventStatus += s => durum = s;

        var hud = ui.Hud;
        hud.Events.Request();
        await Wait(1.5);
        await Shot("etkinlikler");
        hud.Events.OnOpenDungeon();
        await Bekle(() => bilgi != null, "zindan bilgisi geldi");
        await Wait(0.5);
        Dogru(GetViewport().GetVisibleRect().Encloses(hud.ZindanWin.GetGlobalRect()), "pencere ekrana sığıyor");
        Dogru(bilgi.Blocked == "" && bilgi.RewardsLeft == d.DailyRewards, $"girilebiliyor, {bilgi.RewardsLeft} ödül hakkı");
        await Shot("zindan_pencere");
        var once = LocalPlayer.Instance.GlobalPosition;
        hud.ZindanWin.Close();
        client.DungeonEnter();
        await Bekle(() => WorldBuilder.Kuruldu(d.MapId) && !WorldBuilder.YuklemeEkraniAcik && GameDB.MapAt(LocalPlayer.Instance.GlobalPosition.X, LocalPlayer.Instance.GlobalPosition.Z)?.Id == d.MapId, "zindana girildi", 120);
        float ox = GameDB.MapAt(LocalPlayer.Instance.GlobalPosition.X, LocalPlayer.Instance.GlobalPosition.Z).Min.X;
        await Wait(1.5);
        await Shot("giris");
        Dogru(durum is { Active: true }, "süre şeridi açık");
        hud.ToggleWorldMap();
        await Wait(0.8);
        await Shot("harita");
        hud.ToggleWorldMap();

        var cam = new Camera3D { Fov = 60, Far = 600 };
        GetTree().Root.AddChild(cam);
        async Task Bak(string ad, Vector3 goz, Vector3 hedef)
        {
            hud.Visible = false;
            cam.GlobalPosition = goz + new Vector3(ox, 0, 0);
            cam.LookAt(hedef + new Vector3(ox, 0, 0));
            cam.MakeCurrent();
            await Wait(0.8);
            await Shot(ad);
            ulong R(RenderingServer.RenderingInfo i) => RenderingServer.GetRenderingInfo(i);
            GD.Print($"[ZİNDAN] {ad}: {R(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} çizim, {R(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000} bin üçgen, doku {R(RenderingServer.RenderingInfo.TextureMemUsed) >> 20} MB");
            CameraRig.Instance.MakeCurrent();
            hud.Visible = true;
        }
        bool gez = Arg("--zindan-yalniz", "") == "gez", yalnizBoss = Arg("--zindan-yalniz", "") == "boss", kapi = Arg("--zindan-yalniz", "") == "kapi";
        if (!kapi) await Bak("gez_giris", new(128, 3.2f, 19), new(128, 2.4f, 44));
        if (!kapi) await Bak("gez_kapi", new(125, 2.2f, 33), new(129, 3.2f, 44));
        if (gez)
        {
            await Bak("gez_oda1", new(110, 4.5f, 51), new(136, 1.5f, 78));
            await Bak("gez_oda2", new(93, 4.5f, 99), new(118, 1f, 126));
            await Bak("gez_oda3", new(134, 3.5f, 151), new(130, 2.5f, 186));
            await Bak("gez_taht", new(131, 4f, 208), new(128, 3f, 236));
            // Afiş: kral tahtının önünde tek başına (yükleme ekranı 12.jpg ve sitedeki zindan_kral buradan).
            var kral = KisiModeli(WorldView.Instance, "canavar:mezar_krali");
            kral.GlobalPosition = new Vector3(ox + 128, 0, 229);
            var isik = new OmniLight3D { OmniRange = 14, LightEnergy = 2.2f, LightColor = new Color(1f, 0.78f, 0.55f) };
            WorldView.Instance.AddChild(isik);
            isik.GlobalPosition = new Vector3(ox + 125, 4.5f, 223);
            int n = 0;
            foreach (var (don, goz, hedef) in new (float, Vector3, Vector3)[]
            {
                (200, new(125.6f, 1.5f, 222.8f), new(129.6f, 2.5f, 229)), (165, new(130.4f, 1.5f, 222.8f), new(126.4f, 2.5f, 229)),
                (180, new(128, 1.4f, 222), new(128, 2.7f, 229)), (205, new(126.8f, 2.6f, 224.2f), new(128.9f, 3.0f, 229)),
            })
            {
                kral.RotationDegrees = new Vector3(0, don, 0);
                await Bak("afis" + ++n, goz, hedef);
            }
            kral.QueueFree();
            isik.QueueFree();
            await Bak("gez_hava", new(128, 95, 90), new(128, 0, 140));
        }
        // Deneme karakteri zırhsızdır; kralın büyük saldırısı tek vuruşta düşürüyordu.
        if (!gez) client.SendChat(ChatChannel.ChatLocal, "/olmez");
        for (int i = 1; !gez && i < d.Rooms.Count; i++)
        {
            var o = d.Rooms[i];
            ZindanKapiView Kapi(int no) => WorldView.Instance.FindChildren("*", "", true, false).OfType<ZindanKapiView>().FirstOrDefault(k => Mathf.Abs(k.GlobalPosition.Z - d.Corridors[no - 1].MinZ - 4) < 3);
            await Bekle(() => Kapi(i) == null, $"{i}. kapı açıldı", 60);
            if (kapi && i == d.Rooms.Count - 1) { cam.QueueFree(); return; }
            if (client.Me.Hp <= 0)   // deneme karakteri zırhsız: ölürse girişte dirilip açık kapılardan yürür
            {
                client.Revive();
                await Bekle(() => client.Me.Hp > 0, "dirildi");
                await Wait(1);
                Dogru(LocalPlayer.Instance.GlobalPosition.Z < d.Rooms[0].MaxZ, "zindanın girişinde dirildi");
            }
            // Önce ortadaki yola dön: düz yürüyüş sütuna takılmasın.
            await WalkTo(new Vector3(ox + 128, 0, LocalPlayer.Instance.GlobalPosition.Z + 2), 1f);
            await WalkTo(new Vector3(ox + 128, 0, o.MinZ + 7), 1.5f);
            Dogru(LocalPlayer.Instance.GlobalPosition.Z > o.MinZ, $"{o.Name} girildi");
            await Bekle(() => Nearest(EntityKind.Monster, null) != null, "odanın yaratıkları göründü");
            if (kapi)
            {
                Dogru(Kapi(i + 1) != null, "sonraki kapı kapalı");
                var rig = CameraRig.Instance;
                rig.Yaw = 180;       // kapıya bak
                await Wait(1.5);
                await Shot($"kapi{i}_kapali");
                rig.Yaw = 0;              // arkanı dön
                await Wait(1.5);
                client.SendChat(ChatChannel.ChatLocal, "/zindan");
                await Wait(2.5);
                rig.Yaw = 180;
                for (int n = 1; n <= 6; n++) { await Wait(0.4); await Shot($"kapi{i}_acilis{n}"); }
                await Bekle(() => Kapi(i + 1) == null, $"arkası dönükken temizlenen {i}. odanın kapısı bakınca açıldı", 8);
                continue;
            }
            if (yalnizBoss && i < d.Rooms.Count - 1)
            {
                if (i == 1) await Bak("kapali_kapi", new(125, 2.4f, o.MaxZ - 9), new(128, 2.6f, o.MaxZ + 4));
                await Wait(2.5);   // sohbet hız sınırı
                client.SendChat(ChatChannel.ChatLocal, "/zindan");
                await Wait(0.6);
                continue;
            }
            client.SendChat(ChatChannel.ChatLocal, "/full");
            await Shot("oda" + i);
            await Wait(1);
            var m = Nearest(EntityKind.Monster, null);
            PlayerCombat.Instance.Select(m);
            PlayerCombat.Instance.AttackButton();
            await Wait(2.5);
            await Shot("dovus" + i);
            float mx = (o.MinX + o.MaxX) / 2, mz = (o.MinZ + o.MaxZ) / 2;
            await Bak("oda" + i + "_genel", new(o.MinX + 3, 5f, o.MinZ + 3), new(mx + 4, 1f, mz + 6));
            if (i == d.Rooms.Count - 1 && Nearest(EntityKind.Monster, null) is { } kral)
            {
                // Kral oyuncunun üstüne yürümüştür: kamera ikisinin yanından krala bakar, arkada taht odası kalır.
                var k = kral.GlobalPosition - new Vector3(ox, 0, 0);
                for (int n = 1; n <= 4; n++)
                    await Bak("boss" + n, k + new Vector3(n % 2 == 0 ? 3.6f : -3.6f, 2.0f, -6.2f), k + new Vector3(n % 2 == 0 ? -0.6f : 0.6f, 2.5f, 0));
            }
            PlayerCombat.Instance.StopAttack();
            await Wait(2.5);   // sohbet hız sınırı
            client.SendChat(ChatChannel.ChatLocal, "/zindan");
            await Wait(0.6);
            await Shot("kapi_acilis" + i);
        }
        if (!gez)
        {
            await Bekle(() => durum?.Info.Contains("yenildi", StringComparison.OrdinalIgnoreCase) == true || Nearest(EntityKind.Chest, null) != null, "boss yenildi");
            await Wait(1.5);
            await Shot("bitti");
        }
        bilgi = null;
        hud.ZindanWin.Request();
        await Bekle(() => bilgi != null, "içeride bilgi geldi");
        await Wait(0.4);
        await Shot("pencere_icerde");
        hud.ZindanWin.Close();
        if (!gez) Dogru(bilgi.RewardsLeft == d.DailyRewards - 1 && bilgi.BestSeconds > 0, $"ödül sayıldı, süre {bilgi.BestSeconds} sn");
        // Yalnız bu zindandan çıkan eşyaların kartları (GM ile verilir).
        client.SendChat(ChatChannel.ChatLocal, "/ver gravelord");
        await Wait(2.5);   // sohbet hız sınırı
        client.SendChat(ChatChannel.ChatLocal, "/ver mezar kralı");
        await Bekle(() => client.Inventory.Items.Any(e => e.ItemId == "mezar_krali_kolyesi"), "zindan eşyaları çantada");
        hud.Inventory.Open();
        foreach (var kod in new[] { "mezar_krali_kilici", "mezar_krali_hanceri", "mezar_krali_kolyesi" })
        {
            hud.Inventory.SlotPressed(client.Inventory.Items.First(e => e.ItemId == kod).Slot);
            await Wait(0.5);
            Dogru(GetViewport().GetVisibleRect().Encloses(hud.Popup.GetGlobalRect()), kod + " kartı ekrana sığıyor");
            await Shot("kart_" + kod);
        }
        hud.Popup.Visible = false;
        hud.Inventory.Close();
        client.DungeonLeave();
        await Bekle(() => FlatDist(LocalPlayer.Instance.GlobalPosition, once) < 30 && !WorldBuilder.YuklemeEkraniAcik, "çıkınca geldiği yere döndü", 120);
        await Wait(1);
        await Shot("donus");
        cam.QueueFree();
    }
}
