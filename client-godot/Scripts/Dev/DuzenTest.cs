// --duzen: ekran düzeni (UI/EkranDuzeni.cs). Skill bölümü sürüklenir ve büyütülür, joystick taşınır ve sabitlenir; düğmeler
// yeni yerlerinde basılmalı, düzen kaydedilmeli, solak düzeninde hiçbir bölüm ekrandan taşmamalı, varsayılana dönülmeli.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    async Task DuzenTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var h = ui.Hud;
        var d = h.Duzen;
        var ekran = GetViewport().GetVisibleRect().Size;
        Vector2 Pencere(Vector2 v) => v * (Vector2)DisplayServer.WindowGetSize() / ekran;
        void Emin(bool tamam, string ne)
        {
            if (!tamam) throw new Exception("düzen: " + ne);
            GD.Print("[OTO-TEST] düzen tamam: " + ne);
        }
        async Task Surukle(Vector2 a, Vector2 b)
        {
            Touch(0, Pencere(a), true);
            await Wait(0.05);
            for (int i = 1; i <= 5; i++)
            {
                Drag(0, Pencere(a.Lerp(b, i / 5f)), Pencere((b - a) / 5));
                await Wait(0.03);
            }
            Touch(0, Pencere(b), false);
            await Wait(0.15);
        }
        Button Dugme(string yazi)
        {
            foreach (var n in d.FindChildren("*", "Button", true, false))
                if (n is Button b && b.Text.StartsWith(yazi)) return b;
            throw new Exception("düğme yok: " + yazi);
        }

        d.Sifirla();   // önceki denemeden kalan düzen
        h.OpenSettings();
        await Wait(0.3);
        await Shot("ayarlar");
        h.OpenDuzen();
        await Wait(0.3);
        Emin(d.Visible && !h.SettingsView.Visible, "Ayarlar'dan açılıyor");
        await Shot("duzen_varsayilan");

        var saldir0 = h.SaldirDugmesi.GetGlobalRect();
        await Surukle(saldir0.GetCenter(), saldir0.GetCenter() + new Vector2(-150, -120));
        var saldir1 = h.SaldirDugmesi.GetGlobalRect();
        Emin(saldir1.GetCenter().DistanceTo(saldir0.GetCenter() + new Vector2(-150, -120)) < 4, $"skill bölümü parmakla gelir ({saldir0.GetCenter()} → {saldir1.GetCenter()})");
        await Tap(Dugme("+").GetGlobalRect().GetCenter());
        await Tap(Dugme("+").GetGlobalRect().GetCenter());
        Emin(Mathf.Abs(h.SaldirDugmesi.GetGlobalRect().Size.X / saldir0.Size.X - 1.2f) < 0.01f, "büyür");

        var joy0 = h.Joystick.DurusAlani;
        await Surukle(joy0.GetCenter(), joy0.GetCenter() + new Vector2(80, 60));
        Emin(h.Joystick.DurusAlani.GetCenter().DistanceTo(joy0.GetCenter() + new Vector2(80, 60)) < 4, "joystick parmakla gelir");
        await Tap(Dugme("Joystick:").GetGlobalRect().GetCenter());
        Emin(Settings.JoystickSabit, "joystick sabitlenir");
        await Shot("duzen_degisik");
        await Tap(Dugme("Tamam").GetGlobalRect().GetCenter());
        Emin(!d.Visible && h.SettingsView.Visible, "Tamam, Ayarlar'a döner");
        h.CloseSettings();
        await Wait(0.3);
        await Shot("hud_degisik");

        // Yeni yerinde basılıyor mu; sabit joystick dairesinin dışından tutulmuyor mu?
        Emin(Settings.Duzen("beceri").boy > 1.15f && Settings.Duzen("joystick").kayma.X > 70, "cihaza kaydedildi");
        bool pvp = h.PvpMode;
        await Tap(h.ModeSwitchButton.GetGlobalRect().GetCenter());
        await Wait(0.2);
        Emin(h.PvpMode != pvp, "büyüyen bölümde Normal/PvP düğmesi basılıyor");
        h.SetPvpMode(pvp, false);
        var orta = h.Joystick.DurusAlani.GetCenter();
        Touch(1, Pencere(orta + new Vector2(260, 0)), true);
        await Wait(0.1);
        Emin(!h.Joystick.Engaged, "sabit joystick dışından tutulmuyor");
        Touch(1, Pencere(orta + new Vector2(260, 0)), false);
        Touch(1, Pencere(orta + new Vector2(0, -90)), true);
        await Wait(0.1);
        Emin(h.Joystick.Engaged && h.Joystick.Value.Y > 0.5f, "sabit joystick merkezinden ölçüyor");
        Touch(1, Pencere(orta), false);
        await Wait(0.1);

        h.OpenDuzen();
        d.Sifirla();
        await Wait(0.2);
        Emin(h.SaldirDugmesi.GetGlobalRect().Position.DistanceTo(saldir0.Position) < 1 && h.Joystick.DurusAlani.Position.DistanceTo(joy0.Position) < 1, "varsayılana döner");
        d.Solak();
        await Wait(0.3);
        await Shot("duzen_solak");
        var tam = new Rect2(Vector2.Zero, ekran).Grow(1);
        foreach (var (ad, r) in new[] { ("Saldır", h.SaldirDugmesi.GetGlobalRect()), ("mod", h.ModeSwitchButton.GetGlobalRect()), ("sohbet", h.Chat.GetGlobalRect()), ("kayıt", h.CombatLog.GetGlobalRect()), ("joystick", h.Joystick.DurusAlani) })
            Emin(tam.Encloses(r), $"solak: {ad} ekranda {r}");
        Emin(h.Joystick.Sagda && h.SaldirDugmesi.GetGlobalRect().GetCenter().X < ekran.X / 2, "solak: yerleri değişti");
        d.Close();
        h.CloseSettings();
        await Wait(0.3);
        await Shot("hud_solak");
        var konusma = h.Konusma.GetGlobalRect();
        Emin(tam.Encloses(konusma) && !konusma.Intersects(h.SaldirDugmesi.GetGlobalRect()) && !konusma.Intersects(h.Joystick.DurusYeri), $"solak: konuşma kutusu tuşları örtmüyor {konusma}");
        orta = h.Joystick.DurusAlani.GetCenter() + new Vector2(-250, 80);
        Touch(1, Pencere(orta), true);
        await Wait(0.1);
        Emin(h.Joystick.Engaged, "solak: joystick bölgesi sağ altta");
        Touch(1, Pencere(orta), false);
        h.OpenDuzen();
        d.Sifirla();
        d.Close();
        h.CloseSettings();
        h.Inventory.Open();
        await Wait(0.4);
        await Shot("canta_perde");
    }
}
