// GameClient'ı (saf C# ağ kodu) her karede çalıştırır ve telefon uykudan dönünce bağlantıyı kontrol eder.
// GameClient'ın olayları Poll() içinde, yani ana iş parçacığında tetiklenir.

using Godot;
using Mmo.Net;

public partial class NetworkManager : Node
{
    public static NetworkManager Instance { get; private set; }

    public GameClient Client { get; private set; }

    public override void _EnterTree()
    {
        Instance = this;
        ProcessPriority = -1000; // diğer düğümlerden önce çalışsın
        Client = new GameClient
        {
            LoginHost = Settings.ServerHost,
            LoginPort = Settings.LoginPort,
            ClientVersion = Settings.ClientVersion,
            AppCode = KodDene() ?? Settings.AppVersionCode,
            // Bir pencerenin ya da görünüşün olay işleyicisi hata verirse konsola yaz; diğer dinleyiciler çalışmaya devam eder.
            ListenerError = e => CokmeKaydi.Yaz("AĞ OLAYI DİNLEYİCİSİ", e), // oyun sürer; hata günlüğe ve cokme.log'a
        };
    }

    /// Deneme: --uygulama-kodu=N ile eski uygulama taklidi (zorunlu güncelleme).
    static int? KodDene()
    {
#if DEV_ARACLARI
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--uygulama-kodu=") && int.TryParse(a["--uygulama-kodu=".Length..], out int k)) return k;
#endif
        return null;
    }

    public override void _Process(double delta) => Client?.Poll();

    public override void _Notification(int what)
    {
        // Telefon arka plandan döndü: bağlantı kopmuşsa devam jetonuyla geri bağlan.
        if (what == NotificationApplicationResumed || what == NotificationApplicationFocusIn)
            Client?.CheckConnection();
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Client?.Dispose();
            Instance = null;
        }
    }
}
