// Hazine Haritası denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --hazine (GM karakteri, yerel sunucu)
// Harita alır, haritada bölgeyi gösterir, "Git" ile bölgeye yürür, pusulayla yeri bulur, kazar, kazıyı bir kez bozar,
// nöbetçileri yener, sandığın ve devam haritasının geldiğini denetler. Sonra kadim hazine ve bağlantı kopması.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task HazineTest(GameUI ui, GameClient client)
    {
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
        async Task Komut(string s) { client.SendChat(ChatChannel.ChatLocal, s); await Wait(1.1); }   // sohbet hızı sınırlı
        await Bekle(() => client.Me != null && GameDB.Ready, "oyuna girildi");
        var hud = ui.Hud;
        var g = hud.Hazine;
        TreasureResult sonuc = null;
        client.OnTreasureResult += r => sonuc = r;
        MapDef Burasi() => GameDB.MapAt(LocalPlayer.Instance.GlobalPosition.X, LocalPlayer.Instance.GlobalPosition.Z);
        float Uzak() => FlatDist(LocalPlayer.Instance.GlobalPosition, new Vector3(client.Treasure.Center.X, 0, client.Treasure.Center.Z));
        bool Sigar(Control c) => GetViewport().GetVisibleRect().Grow(1).Encloses(c.GetGlobalRect());

        Dogru(client.Treasure == null && !g.Visible, "harita yokken gösterge yok");
        // Av haritasına geç, sonra bulunduğu haritada bir yer çıkana kadar yenile.
        await Komut("/hazine");
        await Komut("/olmez");   // zırhsız deneme karakteri av haritasında beklerken ölmesin
        await Komut("/hazine git");
        await Bekle(() => client.Treasure?.MapId == Burasi()?.Id && WorldBuilder.Kuruldu(Burasi().Id) && !WorldBuilder.YuklemeEkraniAcik, "av haritasına geçildi", 60);
        await Komut("/hazine");
        for (int i = 0; i < 40 && (client.Treasure == null || client.Treasure.MapId != Burasi().Id); i++) await Komut("/hazine");
        Dogru(client.Treasure?.MapId == Burasi().Id && g.Visible && g.Kart.Visible, $"harita geldi: {client.Treasure?.CluePlace}. {client.Treasure?.ClueWay}");
        Dogru(client.Treasure.Spot == null, "kesin yer yollanmadı");
        await Wait(0.8);
        await Shot("bulundu");
        Dogru(Sigar(g.Kart) && Sigar(g.Degistir), "gösterge ekrana sığıyor");
        g.Degistir.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(0.8);
        Dogru(!g.Kart.Visible, "görev takipçisine dönüldü");
        await Shot("gorev_takipcisi");
        g.Degistir.EmitSignal(BaseButton.SignalName.Pressed);
        g.OnHarita();
        await Wait(1.2);
        await Shot("harita");
        hud.WorldMap.Close();
        await Wait(3);

        // "Git": bölgeye kadar yürür (yol uzunsa yalnız başladığına bakılır).
        g.GitDugmesi.EmitSignal(BaseButton.SignalName.Pressed);
        await Bekle(() => OtoYuruyus.Instance.Aktif && OtoYuruyus.Instance.Yol.Count > 0, "bölgeye yürünüyor");
        for (double t = 0; t < 60 && Uzak() > 40 && OtoYuruyus.Instance.Aktif; t += 0.2) await Wait(0.2);
        await Shot("yolda");
        OtoYuruyus.Instance.Birak();

        async Task<Vector3> Bul()
        {
            await Komut("/hazine git");
            await Bekle(() => client.Treasure?.Spot != null && WorldBuilder.Kuruldu(client.Treasure.MapId) && !WorldBuilder.YuklemeEkraniAcik, "hazinenin üstünde: yeri göründü", 120);
            await Bekle(() => g.Kaz.Visible, "KAZ düğmesi çıktı", 15);
            return new Vector3(client.Treasure.Spot.X, 0, client.Treasure.Spot.Z);
        }
        async Task Kaz(bool boz)
        {
            g.Kaz.EmitSignal(BaseButton.SignalName.Pressed);
            await Bekle(() => client.Treasure?.Phase == 1, "kazılıyor", 5);
            if (!boz) return;
            await Wait(1);
            var p = LocalPlayer.Instance.GlobalPosition;
            await WalkTo(p + new Vector3(6f, 0, 0), 0.4f);
            await Bekle(() => client.Treasure?.Phase == 0, "kıpırdayınca kazı kesildi", 5);
        }
        async Task Yen()
        {
            await Bekle(() => client.Treasure?.Phase == 2, "nöbetçiler çıktı", 8);
            await Wait(1.6);
            await Shot("nobetciler" + (client.Treasure.Ancient ? "_kadim" : ""));
            sonuc = null;
            if (client.Treasure.Ancient) for (double t = 0; t < 12 && YerUyari.Acik == 0; t += 0.05) await Wait(0.05);
            if (YerUyari.Acik > 0) { await Wait(0.8); await Shot("reis_uyarisi"); }
            if (!client.Treasure.Ancient)   // dövüşün ortasında bağlantı kopar, döner: nöbetçiler ve sayaç sürer
            {
                await KoparVeDon(client);
                await Bekle(() => client.Treasure?.Phase == 2, "dönünce dövüş kaldığı yerden sürüyor", 5);
            }
            await Komut("/hazine yen");
            await Bekle(() => sonuc != null, "hazine açıldı", 8);
            await Wait(1.3);
            await Shot("sandik" + (sonuc.Ancient ? "_kadim" : ""));
            if (sonuc.Ancient)   // sitenin resmi: arayüzsüz
            {
                hud.Visible = false;
                await Wait(0.3);
                await Shot("sandik_sade");
                hud.Visible = true;
            }
        }

        // Kayaların çevresinden dolaşarak yürür (arazi her koşuda başka).
        async Task Yuru(Vector3 p)
        {
            OtoYuruyus.Instance.Git(new Vector2(p.X, p.Z));
            for (int i = 0; i < 250 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
            OtoYuruyus.Instance.Birak();
        }

        var yer = await Bul();
        // Pusula: uzaklaşınca soğur, dönünce ısınır.
        int enSoguk = 4;
        var ben = LocalPlayer.Instance.GlobalPosition;
        foreach (var d in new[] { Vector3.Right, Vector3.Back, Vector3.Left, Vector3.Forward })
        {
            await Yuru(ben + d * 24);
            enSoguk = Math.Min(enSoguk, client.Treasure.Heat);
            if (enSoguk <= 2) break;
        }
        Dogru(enSoguk is >= 1 and <= 3 && client.Treasure.Spot == null, $"uzaklaşınca soğudu ({enSoguk}), yer gizlendi");
        await Wait(0.6);
        await Shot("pusula");
        await Yuru(yer);
        await Bekle(() => g.Kaz.Visible, "dönünce yine KAZ", 8);
        await Wait(1.2);
        await Shot("kaz");
        await Kaz(true);
        yer = await Bul();
        await Kaz(false);
        await Wait(1.6);
        await Shot("kaziliyor");
        long gold = client.Me.Gold;
        await Yen();
        await Bekle(() => client.Me.Gold > gold, "Gold geldi", 5);
        Dogru(sonuc.Items.Count > 0 && sonuc.NextMap == (client.Treasure != null), $"ödül: {sonuc.Gold} Gold, {sonuc.Xp} XP, {string.Join(", ", sonuc.Items)}; devam: {sonuc.NextMap}");

        await Komut("/hazine kadim");
        await Bekle(() => client.Treasure is { Ancient: true }, "kadim harita", 5);
        await Bul();
        await Kaz(false);
        await Yen();
        Dogru(sonuc.Ancient, "kadim hazine açıldı");
        await Wait(3);
        if (client.Treasure != null) await Shot("devam");
        GD.Print("[HAZİNE] bitti");
    }
}
