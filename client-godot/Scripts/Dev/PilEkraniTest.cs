// Boşta pil ekranı denemesi (DevAutomation): --oto-test --pil-ekrani
//   Oyuna girer, bekleme süresini 3 sn'ye indirir (PilEkrani.TestSureSn). Ekranın kendiliğinden açıldığını, FPS'in 10'a
//   indiğini, 3B'nin ve oyun arayüzünün kapandığını; yukarı kaydırınca kayıtlı FPS'in, 3B'nin ve arayüzün geri geldiğini;
//   hasar, özel mesaj, parti ve takas davetiyle kendiliğinden kapandığını; PvP haritasında, NPC penceresi açıkken ve
//   ayar "Kapalı" iken açılmadığını denetler. GM karakteriyle (--isim=Yavuz) açıkken Gold ve eşya verip özeti de dener.
// Sunucu gerekir (godot-test-ortami notu). 1280x720'de ~3 dk.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task PilEkraniTest(GameUI ui, GameClient client)
    {
        var pil = PilEkrani.Instance ?? throw new Exception("pil ekranı yok");
        for (int i = 0; i < 1800 && !WorldBuilder.TumuKuruldu; i++) await Wait(0.1);
        await Wait(2.0);
        int kayitliDk = Settings.BostaPilDakika;
        int hedefFps = GraphicsQuality.EtkinFps;
        GD.Print($"[OTO-TEST] pil: ayar {kayitliDk} dk, kademe {GraphicsQuality.Etkin}, fps {Engine.MaxFps}");
        if (kayitliDk != PilEkrani.VarsayilanDakika && kayitliDk != 0)
            GD.Print("[OTO-TEST] pil: ayar dosyasında eski seçim var (varsayılan 2 dk)");

        // GM ise önce iki SC kullan: buff satırı ve kalan süreler ekranda görünsün.
        bool gm = Array.IndexOf(OS.GetCmdlineUserArgs(), "--isim=Yavuz") >= 0;
        if (gm)
        {
            foreach (var kod in new[] { "atak_sc", "defans_sc" })
            {
                client.SendChat(ChatChannel.ChatLocal, "/ver " + kod);
                await Wait(1.2);
                foreach (var it in client.Inventory.Items)
                    if (it.ItemId == kod) { client.UseItem(it.Slot); break; }
                await Wait(0.8);
            }
        }

        PilEkrani.TestSureSn = 3.0;

        // 1) Kendiliğinden açılma
        await Acilsin(pil);
        if (Engine.MaxFps != PilEkrani.PilFps) throw new Exception($"FPS 10'a inmedi: {Engine.MaxFps}");
        if (!GetTree().Root.Disable3D) throw new Exception("3B çizim durmadı");
        if (ui.Visible) throw new Exception("oyun arayüzü gizlenmedi");
        await Wait(1.5);
        await Shot("pil_acik");

        // GM ise açıkken Gold ve eşya gelsin: ekranda ve özette görünmeli.
        if (gm)
        {
            client.SendChat(ChatChannel.ChatLocal, $"/gold {(client.Me?.Gold ?? 0) + 1240}");
            await Wait(1.0);
            client.SendChat(ChatChannel.ChatLocal, "/ver kucuk_can_iksiri 3");
            await Wait(2.0);
            if (!PilEkrani.Acik) throw new Exception($"GM komutu ekranı kapattı: {pil.SonKapanmaNedeni}");
            GD.Print($"[OTO-TEST] pil: toplanan {pil.ToplananGold} Gold, {pil.ToplananEsya} eşya");
            if (pil.ToplananGold != 1240) throw new Exception($"toplanan Gold yanlış: {pil.ToplananGold}");
            if (pil.ToplananEsya != 3) throw new Exception($"toplanan eşya yanlış: {pil.ToplananEsya}");
            await Shot("pil_toplanan");
        }

        // 2) Yukarı kaydırma
        var win = (Vector2)DisplayServer.WindowGetSize();
        var bas = new Vector2(win.X * 0.5f, win.Y * 0.8f);
        var son = new Vector2(win.X * 0.5f, win.Y * 0.3f);
        Touch(0, bas, true);
        await Wait(0.05);
        for (int i = 1; i <= 8; i++)
        {
            Drag(0, bas.Lerp(son, i / 8f), (son - bas) / 8f);
            await Wait(0.03);
        }
        Touch(0, son, false);
        await Wait(0.5);
        Kapandi(pil, "kaydırma");
        if (Engine.MaxFps != hedefFps) throw new Exception($"FPS geri gelmedi: {Engine.MaxFps} ≠ {hedefFps}");
        if (GetTree().Root.Disable3D) throw new Exception("3B çizim geri gelmedi");
        if (!ui.Visible) throw new Exception("oyun arayüzü geri gelmedi");
        if (!PilEkrani.YeniKapandi) throw new Exception("GrafikIzleyici bekleme süresi işlemiyor");
        await Wait(1.5);
        await Shot("pil_kapandi");

        // 3) Kendiliğinden kapanmalar
        await Acilsin(pil);
        pil.TestHasar();
        Kapandi(pil, "hasar");

        await Acilsin(pil);
        pil.Sohbet(new ChatMessage { Channel = ChatChannel.ChatWhisper, FromName = "Baskasi", Text = "selam" });
        Kapandi(pil, "özel mesaj");

        await Acilsin(pil);
        pil.TestDavet(true);
        Kapandi(pil, "parti daveti");

        await Acilsin(pil);
        pil.TestDavet(false);
        Kapandi(pil, "takas daveti");

        // 4) Engeller
        MapDef pvp = null;
        foreach (var m in GameDB.Maps) if (m.Pvp) { pvp = m; break; }
        if (pvp != null)
        {
            var orta = new Vector3((pvp.Min.X + pvp.Max.X) / 2, 0, (pvp.Min.Z + pvp.Max.Z) / 2);
            string e = pil.EngelNedeni(orta);
            GD.Print($"[OTO-TEST] pil: {pvp.Name} ortasında engel = {e}");
            if (e != "PvP haritası") throw new Exception($"PvP haritasında açılabiliyor ({e})");
        }
        else GD.Print("[OTO-TEST] pil: PvP haritası yok, atlandı");

        // Tüccar penceresi uzaktayken kendini kapatır: deneme boyunca açık tutulur.
        for (int i = 0; i < 40; i++)
        {
            ui.Hud.Shop.Visible = true;
            if (pil.EngelNedeni() != "NPC penceresi") throw new Exception($"NPC penceresi engellemiyor ({pil.EngelNedeni()})");
            await Wait(0.1);
            if (PilEkrani.Acik) throw new Exception("NPC penceresi açıkken ekran açıldı");
        }
        ui.Hud.Shop.Visible = false;

        // Ayar Kapalı: açılmaz.
        PilEkrani.TestSureSn = null;
        Settings.BostaPilDakika = 0;
        await Wait(0.2);
        if (pil.KalanSn >= 0) throw new Exception("ayar kapalıyken sayaç işliyor");
        Settings.BostaPilDakika = kayitliDk;

        // Ayarlar penceresindeki satır
        ui.Hud.OpenSettings();
        await Wait(1.0);
        await Shot("pil_ayarlar");
        ui.Hud.CloseSettings();
        GD.Print("[OTO-TEST] pil ekranı denemesi tamam");
    }

    async Task Acilsin(PilEkrani pil)
    {
        for (int i = 0; i < 150 && !PilEkrani.Acik; i++) await Wait(0.1);
        if (!PilEkrani.Acik) throw new Exception($"pil ekranı açılmadı (engel: {pil.EngelNedeni() ?? "yok"})");
    }

    static void Kapandi(PilEkrani pil, string neden)
    {
        if (PilEkrani.Acik) throw new Exception($"pil ekranı {neden} ile kapanmadı");
        if (pil.SonKapanmaNedeni != neden) throw new Exception($"kapanma nedeni {pil.SonKapanmaNedeni} ≠ {neden}");
        GD.Print($"[OTO-TEST] pil: {neden} ile kapandı");
    }
}
