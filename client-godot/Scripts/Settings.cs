// Ayarlar: sunucu adresi ve son kullanıcı adı cihazda saklanır (user://ayarlar.cfg).
// Şifre asla diske yazılmaz.

using Godot;

public static class Settings
{
    /// Varsayılan login sunucusu (VPS). Giriş ekranının sağ altından değiştirilebilir.
    public const string DefaultServerHost = "185.210.93.176";
    public const int LoginPort = 7000;
    /// Sunucudaki min_client_version'dan küçükse giriş reddedilir.
    public const int ClientVersion = 10; // 10: arkadaş listesi ve posta (sunucu socialMinClient); 9: klan (sunucu clanMinClient); 8: takas güven şartı (PR 126); 7: düelloda maç iksirleri; 6: Düello Sezonu ve Etkinlikler penceresi (duelMinClient); 2: geçitler ve çoklu harita (sunucu gateMinClient); 3: arazi (sunucu terrainMinClient); 4: geçit listesi (gateListMinClient); 5: etkinlik duyurusu (duyuruMinClient)
    /// Uygulama sürümü. export_presets.cfg'deki version/code ve version/name ile AYNI olmalı;
    /// açılışta sunucudaki (server/guncelleme) APK'nın kodu bundan büyükse "Güncelle" sorulur.
    public const int AppVersionCode = 95;
    public const string AppVersionName = "0.91.0";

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

    /// Grafik kademesi kayıtlı mı (oyuncu seçti ya da ilk girişteki ölçüm seçti)? Değilse ilk girişte ölçülür
    /// (GrafikIzleyici.cs).
    public static bool HasGraphicsLevel => Cfg.HasSectionKey("grafik", "kalite");

    /// İlk girişteki ölçümün sonucu (ortalama FPS); ölçülmediyse -1. Oyuncu Ayarlar'dan seçince silinir.
    public static float GraphicsAutoFps
    {
        get
        {
            var v = Cfg.GetValue("grafik", "otomatik_fps", -1f);
            return v.VariantType is Variant.Type.Float or Variant.Type.Int ? (float)v.AsDouble() : -1f;
        }
        set
        {
            if (value < 0) { if (Cfg.HasSectionKey("grafik", "otomatik_fps")) Cfg.EraseSectionKey("grafik", "otomatik_fps"); }
            else Cfg.SetValue("grafik", "otomatik_fps", value);
            Cfg.Save(Path);
        }
    }

    /// Boşta pil ekranı (PilEkrani.cs): bu kadar dakika girdi yoksa açılır; 0 = kapalı. Seçenekler 0/1/2/5, varsayılan 2.
    public static int BostaPilDakika
    {
        get
        {
            var v = Cfg.GetValue("pil", "bosta_dk", PilEkrani.VarsayilanDakika);
            int dk = v.VariantType == Variant.Type.Int ? (int)v : PilEkrani.VarsayilanDakika;
            return System.Array.IndexOf(PilEkrani.Secenekler, dk) >= 0 ? dk : PilEkrani.VarsayilanDakika;
        }
        set { Cfg.SetValue("pil", "bosta_dk", value); Cfg.Save(Path); }
    }

    /// Karakterin skill/iksir yuvalarının dizilişi (HudScreen: "skill:ates_topu", "iksir_can", "" ...).
    /// Her karakter ve her mod (Normal / PvP) için ayrı saklanır; hiç kaydedilmemişse null.
    public static string[] GetActionBar(long characterId, bool pvp = false)
    {
        var v = Cfg.GetValue("yuvalar", BarKey(characterId, pvp), "");
        string s = v.VariantType == Variant.Type.String ? (string)v : "";
        return s == "" ? null : s.Split('|');
    }

    public static void SetActionBar(long characterId, string[] slots, bool pvp = false)
    {
        string key = BarKey(characterId, pvp);
        if (slots == null) { if (Cfg.HasSectionKey("yuvalar", key)) Cfg.EraseSectionKey("yuvalar", key); }
        else Cfg.SetValue("yuvalar", key, string.Join("|", slots));
        Cfg.Save(Path);
    }

    // Normal modun anahtarı eskisiyle aynı (karakter no): önceki sürümlerde kaydedilen diziliş kaybolmaz.
    static string BarKey(long characterId, bool pvp) => pvp ? characterId + "_pvp" : characterId.ToString();

    /// Karakter en son hangi moddaydı (skill barının solundaki Normal / PvP seçimi).
    public static bool GetPvpMode(long characterId)
    {
        var v = Cfg.GetValue("yuva_modu", characterId.ToString(), false);
        return v.VariantType == Variant.Type.Bool && (bool)v;
    }

    public static void SetPvpMode(long characterId, bool pvp)
    {
        Cfg.SetValue("yuva_modu", characterId.ToString(), pvp);
        Cfg.Save(Path);
    }
}
