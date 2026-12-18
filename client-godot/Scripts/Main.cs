// Oyunun giriş noktası (Main.tscn'deki tek düğüm). Her şeyi koddan kurar:
//   Ağ (NetworkManager) → Dünya (zemin, ışık, dekor) → Diğer oyuncular (WorldView)
//   → Kendi karakterin (LocalPlayer) → Kamera (CameraRig) → Arayüz (GameUI)
// Editörde sahne kurmaya gerek yok: F5 (Oynat) yeterli.

using Godot;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        AddChild(new NetworkManager { Name = "Network" });
        AddChild(new WorldBuilder { Name = "World" });
        AddChild(new WorldView { Name = "Players" });

        var player = new LocalPlayer { Name = "LocalPlayer" };
        AddChild(player);

        var cam = new CameraRig { Name = "Camera", Target = player };
        AddChild(cam);

        AddChild(new PlayerCombat { Name = "Dovus" });
        AddChild(new GameUI { Name = "UI" });
        AddChild(new GrafikIzleyici { Name = "GrafikIzleyici" });   // ilk girişte kademe ölçümü, düşürme önerisi

        // Geliştirici aracı: "-- --oto-test" ile başlatılırsa oyunu kendi kendine oynatır.
        if (DevAutomation.Requested(out _, out _)) AddChild(new DevAutomation { Name = "OtoTest" });
    }
}
