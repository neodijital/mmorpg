// Ayarlar: sunucu adresi ve son kullanıcı adı cihazda saklanır (user://ayarlar.cfg).
// Şifre asla diske yazılmaz.

using Godot;

public static class Settings
{
    /// Varsayılan login sunucusu (VPS). Giriş ekranının sağ altından değiştirilebilir.
    public const string DefaultServerHost = "185.210.93.176";
    public const int LoginPort = 7000;
    /// Sunucudaki min_client_version'dan küçükse giriş reddedilir.
    public const int ClientVersion = 4; // 2: geçitler ve çoklu harita (sunucu gateMinClient); 3: arazi (sunucu terrainMinClient); 4: geçit listesi (gateListMinClient)
    /// Uygulama sürümü. export_presets.cfg'deki version/code ve version/name ile AYNI olmalı;
    /// açılışta sunucudaki (server/guncelleme) APK'nın kodu bundan büyükse "Güncelle" sorulur.
    public const int AppVersionCode = 46;
    public const string AppVersionName = "0.45.0";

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

    /// Grafik kalitesi (GraphicsQuality.Level): 0 pil tasarrufu, 1 dengeli (varsayılan), 2 yüksek.
    public static int GraphicsLevel
    {
        get
        {
            var v = Cfg.GetValue("grafik", "kalite", 1);
            return v.VariantType == Variant.Type.Int ? (int)v : 1;
        }
        set { Cfg.SetValue("grafik", "kalite", value); Cfg.Save(Path); }
    }

    /// Karakterin skill/iksir yuvalarının dizilişi (HudScreen: "skill:ates_topu", "iksir_can", "" ...).
    /// Her karakter için ayrı saklanır; hiç kaydedilmemişse null.
    public static string[] GetActionBar(long characterId)
    {
        var v = Cfg.GetValue("yuvalar", characterId.ToString(), "");
        string s = v.VariantType == Variant.Type.String ? (string)v : "";
        return s == "" ? null : s.Split('|');
    }

    public static void SetActionBar(long characterId, string[] slots)
    {
        if (slots == null) { if (Cfg.HasSectionKey("yuvalar", characterId.ToString())) Cfg.EraseSectionKey("yuvalar", characterId.ToString()); }
        else Cfg.SetValue("yuvalar", characterId.ToString(), string.Join("|", slots));
        Cfg.Save(Path);
    }
}
