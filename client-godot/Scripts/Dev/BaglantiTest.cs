// --baglanti: oyun sürerken sunucu yeniden başlatılır (deneyen kişi elle yapar: "SUNUCUYU YENİDEN BAŞLAT" yazınca).
// Oyuncu giriş ekranına düşmeden aynı karakterle dönmeli, çantası dolu olmalı ve yürüyebilmeli.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    async Task BaglantiTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 600 && WorldBuilder.YuklemeEkraniAcik; i++) await Wait(0.1);

        // Joystick basılıyken mesaj kutusu açılırsa parmak kalkmış sayılır (karakter kendi kendine yürümez).
        var win = (Vector2)DisplayServer.WindowGetSize();
        var stick = new Vector2(win.X * 0.15f, win.Y * 0.47f);   // sohbet açıkken çizilen dairenin üst yarısı
        Touch(0, stick, true);
        Drag(0, stick + new Vector2(0, -win.Y * 0.12f), new Vector2(0, -win.Y * 0.12f));
        await Wait(0.3);
        if (!ui.Hud.Joystick.Engaged) throw new Exception("joystick dairesinin üst yarısı tutmuyor");
        ui.ShowMessage("Deneme", "Mesaj kutusu");
        await Wait(0.3);
        if (ui.Hud.Joystick.Engaged || LocalPlayer.Instance.MoveInput != Vector2.Zero)
            throw new Exception("mesaj kutusu açılınca joystick bırakılmadı");
        ui.PressMessageOk();
        Touch(0, stick, false);
        GD.Print("[OTO-TEST] joystick: üst yarı ve mesaj kutusu tamam");

        uint eski = client.MyEntityId;
        string ad = client.World.Character.Name;
        GD.Print("[OTO-TEST] SUNUCUYU YENİDEN BAŞLAT");
        for (int i = 0; i < 600 && client.State != ClientState.Reconnecting; i++) await Wait(0.1);
        if (client.State != ClientState.Reconnecting) throw new Exception("kopma fark edilmedi: " + client.State);
        await Wait(0.3);
        await Shot("yeniden_baglaniyor");
        for (int i = 0; i < 1500 && client.State == ClientState.Reconnecting; i++) await Wait(0.1);
        if (client.State != ClientState.InWorld || !client.YeniOturum) throw new Exception("oyuna dönülmedi: " + client.State);
        for (int i = 0; i < 50 && (client.Inventory == null || client.Me == null); i++) await Wait(0.1);
        await Wait(1.0);
        await Shot("geri_dondu");
        if (!ui.InGame || client.World.Character.Name != ad || client.Inventory == null || client.Me == null)
            throw new Exception("oyun ekranı ya da çanta eksik");
        var p0 = LocalPlayer.Instance.Position;
        LocalPlayer.Instance.MoveInput = Vector2.Zero;
        var hedef = new Node3D();
        AddChild(hedef);
        hedef.GlobalPosition = p0 + new Vector3(0, 0, -6);
        LocalPlayer.Instance.AutoStop = 0.5f;
        LocalPlayer.Instance.AutoTarget = hedef;
        await Wait(3.0);
        hedef.QueueFree();
        float yol = LocalPlayer.Instance.Position.DistanceTo(p0);
        GD.Print($"[OTO-TEST] dönüş: varlık {eski} → {client.MyEntityId}, çevrede {WorldView.Instance.Count} varlık, yürünen {yol:0.0} m");
        if (yol < 3f) throw new Exception("döndükten sonra yürünemiyor");
    }
}
