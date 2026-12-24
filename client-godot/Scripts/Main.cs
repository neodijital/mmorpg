// Oyunun giriş noktası (Main.tscn'deki tek düğüm). Her şeyi koddan kurar:
//   Ağ (NetworkManager) → Dünya (zemin, ışık, dekor) → Diğer oyuncular (WorldView)
//   → Kendi karakterin (LocalPlayer) → Kamera (CameraRig) → Arayüz (GameUI)
// Giriş ekranının arkasında dünya önbellekteki veriyle kurulur ve GirisKamerasi üzerinde dolaşır; FotoModu oyun içi fotoğraf.
// Editörde sahne kurmaya gerek yok: F5 (Oynat) yeterli.

using Godot;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        CokmeKaydi.Kur(); // yakalanmayan hatalar user://cokme.log'a (en başta, sonraki her şey kapsansın)
        AddChild(new NetworkManager { Name = "Network" });
        // Giriş ekranının arkasındaki dünya: son oyun verisi önbellekten (DunyaOnbellek.cs). Otomatik testlerde
        // yalnız --giris-kamera ile (sunucusuz vitrinlerin görüntülerine dünya karışmasın).
#if DEV_ARACLARI
        bool oto = DevAutomation.Requested(out _, out _);
#else
        const bool oto = false; // APK'da deneme kodu yok (Mmorpg.csproj)
#endif
        bool girisTesti = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--giris-kamera") >= 0;
        GirisKamerasi.Kapali = oto && !girisTesti;
        // Testler birçok haritaya birden bakar: hepsi kurulur. --tek-harita: oyundaki gibi yalnız bulunulan harita.
        WorldBuilder.Hepsi = oto && System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--tek-harita") < 0;
        if (!GirisKamerasi.Kapali) DunyaOnbellek.Yukle();
        AddChild(new WorldBuilder { Name = "World" });
        AddChild(new WorldView { Name = "Players" });

        var player = new LocalPlayer { Name = "LocalPlayer" };
        AddChild(player);

        var cam = new CameraRig { Name = "Camera", Target = player };
        AddChild(cam);

        AddChild(new OtoYuruyus { Name = "OtoYuruyus" });           // görev hedefine / haritada dokunulan yere yürüme
        AddChild(new PlayerCombat { Name = "Dovus" });
        AddChild(new Olaylar { Name = "Olaylar" });                 // seviye, görev, eşya, can: tek yerden duyurulur
        AddChild(new Ses { Name = "Ses" });                         // efekt, ortam ve müzik
        AddChild(new GameUI { Name = "UI" });
        AddChild(new GrafikIzleyici { Name = "GrafikIzleyici" });   // ilk girişte kademe ölçümü, düşürme önerisi
        AddChild(new HizGostergesi { Name = "HizGostergesi" });     // Ayarlar → Hız göstergesi: FPS, ekran kartı ve işlemci süresi
        AddChild(new GirisKamerasi { Name = "GirisKamerasi" });     // giriş ekranının arkasında dolaşan kamera
        AddChild(new FotoModu { Name = "FotoModu" });               // oyun içi fotoğraf modu (Menü → Fotoğraf, F10)
        AddChild(new PilEkrani { Name = "PilEkrani" });             // boşta pil ekranı (Ayarlar → Boşta pil ekranı)
        AddChild(new PerformansOzeti { Name = "PerformansOzeti" }); // 50 sn'de bir FPS/ısı/bellek özeti sunucuya

        // Geliştirici aracı: "-- --oto-test" ile başlatılırsa oyunu kendi kendine oynatır.
#if DEV_ARACLARI
        if (oto) AddChild(new DevAutomation { Name = "OtoTest" });
#endif
    }
}
