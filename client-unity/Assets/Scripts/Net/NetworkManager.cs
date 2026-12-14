// Sahnede tek bir tane bulunur, sahne değişse de yok olmaz. GameClient'ı her karede çalıştırır.

using Mmo.Net;
using UnityEngine;

[DefaultExecutionOrder(-1000)] // diğer betiklerden önce hazır olsun
public class NetworkManager : MonoBehaviour
{
    public static NetworkManager Instance { get; private set; }

    [Tooltip("Login sunucusunun adresi (VPS IP'si veya alan adı)")]
    public string loginHost = "127.0.0.1";
    public int loginPort = 7000;
    public int clientVersion = 1;

    public GameClient Client { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Application.runInBackground = true;
        Client = new GameClient { LoginHost = loginHost, LoginPort = loginPort, ClientVersion = clientVersion };
    }

    void Update() => Client?.Poll();

    // Telefon arka plandan döndüğünde bağlantıyı kontrol et (kopmuşsa devam jetonuyla geri bağlanır).
    void OnApplicationPause(bool paused)
    {
        if (!paused) Client?.CheckConnection();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Client?.Dispose();
            Instance = null;
        }
    }
}
