// --baglanti: oyun sürerken sunucu yeniden başlatılır (deneyen kişi elle yapar: "SUNUCUYU YENİDEN BAŞLAT" yazınca).
// Oyuncu giriş ekranına düşmeden aynı karakterle dönmeli, çantası dolu olmalı ve yürüyebilmeli.
// --kopma-saldiri: saldırırken kısa kopma (sunucuya dokunulmaz).

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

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

    /// Bağlantıyı keser ve aynı oturuma dönülmesini bekler. Yerel sunucuya dönüş birkaç kare sürdüğü için kopma olaydan izlenir.
    async Task KoparVeDon(GameClient client)
    {
        bool koptu = false;
        void Dinle(ClientState st) => koptu |= st == ClientState.Reconnecting;
        client.OnStateChanged += Dinle;
        client.DevKopar();
        for (int i = 0; i < 100 && !(koptu && client.State == ClientState.InWorld); i++) await Wait(0.1);
        for (int i = 0; i < 200 && client.State == ClientState.Reconnecting; i++) await Wait(0.1);
        client.OnStateChanged -= Dinle;
        if (!koptu) throw new Exception("kopma fark edilmedi");
        if (client.State != ClientState.InWorld || client.YeniOturum) throw new Exception("aynı oturuma dönülmedi: " + client.State);
        await Wait(1.5);
        GD.Print("[OTO-TEST] TAMAM: bağlantı koptu ve dönüldü");
    }

    /// --kopma-saldiri: saldırırken bağlantı kesilir; dönünce saldırı kaldığı yerden sürmeli (düğme ve sunucu aynı şeyi söylemeli).
    async Task KopmaSaldiriTest(GameClient client)
    {
        for (int i = 0; i < 300 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        var pc = PlayerCombat.Instance;
        RemoteEntity m = null;
        // Şehrin dışındaki tavşanlara oyuncunun "Git" düğmesiyle; varınca biri seçilir.
        OtoYuruyus.Instance.CanavaraGit("cayir_tavsani", 0, "deneme");
        for (int i = 0; i < 1200 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
        for (int i = 0; i < 30 && pc.Target == null; i++) await Wait(0.1);
        m = pc.Target ?? Nearest(EntityKind.Monster, null) ?? throw new Exception("yaratık bulunamadı");
        uint id = m.EntityId;
        pc.Select(m);
        if (!pc.Attacking) pc.AttackButton();
        await Wait(0.1);
        if (!pc.Attacking && !m.Dead) throw new Exception("saldırı başlamadı");
        if (m.Dead) { GD.Print("[OTO-TEST] tavşan kopmadan öldü, deneme atlandı"); return; }
        bool koptu = false;   // yerel sunucuya dönüş birkaç kare sürer
        client.OnStateChanged += st => koptu |= st == ClientState.Reconnecting;
        client.DevKopar();
        for (int i = 0; i < 50 && !koptu; i++) await Wait(0.1);
        if (!koptu) throw new Exception("kopma fark edilmedi");
        for (int i = 0; i < 300 && client.State == ClientState.Reconnecting; i++) await Wait(0.1);
        if (client.State != ClientState.InWorld || client.YeniOturum) throw new Exception("aynı oturuma dönülmedi: " + client.State);
        int vurus = 0;
        WorldView.Instance.OnCombat += c => { if (c.AttackerId == client.MyEntityId) vurus++; };
        bool surdu = false, oldu = false;
        for (int i = 0; i < 60 && !surdu && !oldu; i++)
        {
            await Wait(0.05);
            surdu = pc.Attacking && pc.TargetId == id;
            oldu = !WorldView.Instance.TryGet(id, out var e) ? i > 30 : e.Dead;
        }
        for (int i = 0; i < 120 && vurus == 0 && pc.Attacking; i++) await Wait(0.1);   // hedef uzaktaysa önce yürür
        await Wait(3.5);
        if (vurus == 0 && !oldu && pc.Attacking) throw new Exception("dönünce saldırı sürüyor görünüyor ama vuruş gelmedi");
        GD.Print($"[OTO-TEST] kopma sonrası: saldırı sürüyor {surdu}, hedef bu arada öldü {oldu}, vuruş {vurus}");
        if (!surdu && !oldu) throw new Exception("dönünce saldırı sürmedi");
        if (!pc.Attacking && !oldu) { int v = vurus; await Wait(3); if (vurus > v) throw new Exception("düğme Saldır diyor ama sunucu vuruyor"); }
    }
}
