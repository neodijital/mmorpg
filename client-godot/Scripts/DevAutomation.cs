// Geliştirici aracı: oyunu kendi kendine oynatıp ekran görüntüsü alır (normal oyunda çalışmaz).
// Kullanım (sunucular açıkken):
//   godot --path client-godot -- --oto-test --cikti=/tmp/ekranlar [--sunucu=127.0.0.1]
// Akış: giriş → kayıt → karakter oluştur → karakter seç → oyuna gir → sohbet → joystick ile yürü → kamera döndür.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation : Node
{
    string _out = "user://ekranlar";
    int _shot;

    public static bool Requested(out string outDir, out string host)
    {
        outDir = null;
        host = null;
        bool on = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--oto-test") on = true;
            else if (a.StartsWith("--cikti=")) outDir = a.Substring(8);
            else if (a.StartsWith("--sunucu=")) host = a.Substring(9);
        }
        return on;
    }

    public override async void _Ready()
    {
        Requested(out var dir, out var host);
        if (!string.IsNullOrEmpty(dir)) _out = dir;
        DirAccess.MakeDirRecursiveAbsolute(_out);
        try
        {
            await Run(host);
            GD.Print("[OTO-TEST] BAŞARILI");
        }
        catch (Exception e)
        {
            GD.PrintErr("[OTO-TEST] HATA: " + e);
            await Shot("hata");
        }
        GetTree().Quit();
    }

    async Task Run(string host)
    {
        var ui = GameUI.Instance;
        var client = NetworkManager.Instance.Client;
        if (!string.IsNullOrEmpty(host)) client.LoginHost = host;
        await Wait(1.0);
        await Shot("giris");

        ui.Show(ui.Register);
        await Wait(0.3);
        await Shot("kayit");

        string user = "test" + (DateTime.UtcNow.Ticks % 1000000);
        await client.RegisterAsync(user, "sifre123");
        await ui.LoginAndListAsync(user, "sifre123");
        await Wait(0.3);
        await Shot("karakter_olustur");

        var c = await client.CreateCharacterAsync("Deneme" + (DateTime.UtcNow.Ticks % 10000), CharacterClass.ClassMage, Faction.First);
        ui.SelectedCharacterId = c.Id;
        await ui.RefreshCharactersAsync();
        ui.Show(ui.CharacterSelect);
        await Wait(0.3);
        await Shot("karakter_sec");

        ui.EnterWorld(c.Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        if (client.State != ClientState.InWorld) throw new Exception("dünyaya girilemedi");
        await Wait(2.0);
        await Shot("oyun");

        client.SendChat(ChatChannel.ChatLocal, "Merhaba, burası yakın sohbet!");
        await Wait(1.2); // sunucudaki sohbet bekleme süresi (chat_cooldown) 700 ms
        client.SendChat(ChatChannel.ChatGlobal, "Herkese selam (genel)");
        await Wait(1.0);
        await Shot("sohbet");

        // Joystick: ekranın sol altına dokun, yukarı sürükle, 2 sn tut.
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.78f);
        var startPos = LocalPlayer.Instance.Position;
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++)
        {
            Drag(0, start + new Vector2(0, -win.Y * 0.03f * i), new Vector2(0, -win.Y * 0.03f));
            await Wait(0.05);
        }
        await Wait(2.0);
        await Shot("joystick");
        Touch(0, start + new Vector2(0, -win.Y * 0.15f), false);
        await Wait(0.3);
        float moved = LocalPlayer.Instance.Position.DistanceTo(startPos);
        GD.Print($"[OTO-TEST] joystick ile yürünen mesafe: {moved:0.0} m");
        if (moved < 3f) throw new Exception("joystick karakteri yürütmedi");

        // Kamera: sağ tarafta sürükle.
        var cstart = new Vector2(win.X * 0.7f, win.Y * 0.5f);
        float yaw0 = CameraRig.Instance.Yaw;
        Touch(1, cstart, true);
        for (int i = 1; i <= 10; i++)
        {
            Drag(1, cstart + new Vector2(win.X * 0.02f * i, 0), new Vector2(win.X * 0.02f, 0));
            await Wait(0.03);
        }
        Touch(1, cstart + new Vector2(win.X * 0.2f, 0), false);
        await Wait(0.8);
        GD.Print($"[OTO-TEST] kamera dönüşü: {Mathf.Abs(CameraRig.Instance.Yaw - yaw0):0} derece");
        await Shot("kamera");

        ui.Hud.Chat.StartWhisper("biri");
        await Wait(0.3);
        await Shot("fisilti_modu");
    }

    static void Touch(int index, Vector2 pos, bool pressed) =>
        Input.ParseInputEvent(new InputEventScreenTouch { Index = index, Position = pos, Pressed = pressed });

    static void Drag(int index, Vector2 pos, Vector2 rel) =>
        Input.ParseInputEvent(new InputEventScreenDrag { Index = index, Position = pos, Relative = rel });

    async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    async Task Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        string path = $"{_out}/{++_shot:00}_{name}.png";
        img.SavePng(path);
        GD.Print("[OTO-TEST] ekran: " + path);
    }
}
