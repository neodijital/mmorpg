// Yontulan arazide yürüyüş ve savaş denemesi (DevAutomation): --headless -- --oto-test --yontu-yuruyus --harita=4|6 --isim=… (yerel
// sunucuyla; karakter 50+ seviye olmalı, yoksa yaratıklar öldürür). Geçitle haritaya gider, uğrak yerlerini otomatik yürüyüşle
// sırayla dolaşır; sunucunun geri çekmesi, varılamayan yer ya da hiç vurulamayan yaratık hatadır.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    static readonly Vector2[] KanyonYolu = { new(446, 196), new(400, 280), new(300, 414), new(202, 430), new(410, 445), new(606, 434), new(660, 620), new(410, 690) };
    static readonly Vector2[] KulYolu = { new(300, 170), new(408, 240), new(412, 330), new(238, 488), new(424, 482), new(404, 606), new(560, 654), new(620, 680), new(410, 720) };

    async Task YontuYuruyusTest(GameClient client)
    {
        int harita = 4;
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--harita=")) harita = int.Parse(a[9..]);
        async Task Kurulsun()
        {
            for (int i = 0; i < 300 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        }
        await Kurulsun();
        await WalkTo(new Vector3(577, 0, 492), 3f);
        for (int i = 0; i < 50 && Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId) == null; i++) await Wait(0.2);
        await WalkTo(Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId).GlobalPosition, 3f);
        await Wait(0.5);
        client.GateTravel(harita);
        await Wait(3.0);
        await Kurulsun();
        var lp = LocalPlayer.Instance;
        var h = GameDB.MapAt(lp.Position.X, lp.Position.Z);
        if (h == null || h.Id != harita) throw new Exception($"haritaya geçilemedi ({h?.Id})");
        float ox = h.Min.X;

        int geri = 0, vurus = 0, hata = 0;
        client.OnCorrection += c => { geri++; GD.Print($"[OTO-TEST] geri çekildi: {c.Position.X - ox:0.0}, {c.Position.Z:0.0}"); };
        WorldView.Instance.OnCombat += c => { if (c.AttackerId == client.MyEntityId) vurus++; };
        // Çizimli çalıştırılırsa: ilk uğrak yerinin yaratıkları ve harita penceresi.
        if (DisplayServer.GetName() != "headless")
        {
            await WalkTo(lp.Position + new Vector3(0, 0, 35), 2f);
            await Shot("yontu_giris");
            GameUI.Instance.Hud.ToggleWorldMap();
            await Wait(1.5);
            await Shot("yontu_harita");
            GetTree().Quit(0);
            return;
        }
        foreach (var n in harita == 6 ? KulYolu : KanyonYolu)
        {
            var hedef = new Vector2(ox + n.X, n.Y);
            double t0 = Time.GetTicksMsec();
            OtoYuruyus.Instance.Git(hedef);
            for (int i = 0; i < 900 && OtoYuruyus.Instance.Aktif && !client.Me.Dead; i++) await Wait(0.1);
            var p = lp.Position;
            float kalan = new Vector2(p.X, p.Z).DistanceTo(hedef), yuk = p.Y - WorldBuilder.GroundHeight(p.X, p.Z);
            int once = vurus;
            var m = Nearest(EntityKind.Monster, x => !x.Dead);
            string ad = m?.DisplayName ?? "yok";
            if (m != null)
            {
                PlayerCombat.Instance.Select(m);
                if (!PlayerCombat.Instance.Attacking) PlayerCombat.Instance.AttackButton();
                await Wait(5.0);
                if (PlayerCombat.Instance.Attacking) PlayerCombat.Instance.AttackButton();   // saldırıyı kes
                if (vurus == once) GD.Print($"[OTO-TEST] UYARI {n}: {ad} vurulamadı");
            }
            GD.Print($"[OTO-TEST] {n}: {(Time.GetTicksMsec() - t0) / 1000:0} sn, kalan {kalan:0.0} m, yerden {yuk:0.00} m, {ad} vuruş {vurus - once}, geri çekilme {geri}");
            if (kalan > 6f) hata++;
        }
        if (hata > 0) throw new Exception($"{hata} yere varılamadı");
        if (vurus == 0) throw new Exception("hiç vurulamadı");
        if (geri > 3) throw new Exception($"sunucu {geri} kez geri çekti");
    }
}
