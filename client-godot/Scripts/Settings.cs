// Ayarlar: sunucu adresi ve son kullanıcı adı cihazda saklanır (user://ayarlar.cfg).
// Şifre asla diske yazılmaz.

using Godot;

public static class Settings
{
    /// Varsayılan login sunucusu (VPS). Giriş ekranının sağ altından değiştirilebilir.
    public const string DefaultServerHost = "185.210.93.176";
    public const int LoginPort = 7000;
    /// Sunucudaki min_client_version'dan küçükse giriş reddedilir.
    public const int ClientVersion = 1;

    const string Path = "user://ayarlar.cfg";
    static ConfigFile _cfg;

    static ConfigFile Cfg
    {
        get
        {
            if (_cfg == null)
            {
                _cfg = new ConfigFile();
                _cfg.Load(Path); // dosya yoksa boş kalır
            }
            return _cfg;
        }
    }

    public static string ServerHost
    {
        get => (string)Cfg.GetValue("sunucu", "adres", DefaultServerHost);
        set { Cfg.SetValue("sunucu", "adres", value); Cfg.Save(Path); }
    }

    public static string LastUser
    {
        get => (string)Cfg.GetValue("hesap", "kullanici", "");
        set { Cfg.SetValue("hesap", "kullanici", value); Cfg.Save(Path); }
    }
}
