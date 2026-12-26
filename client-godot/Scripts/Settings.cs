// Ayarlar: sunucu adresi ve son kullanıcı adı cihazda saklanır (user://ayarlar.cfg).
// Şifre asla diske yazılmaz; "açık kal" için sunucunun verdiği iptal edilebilir anahtar saklanır.

using Godot;

public static class Settings
{
    /// Varsayılan login sunucusu (VPS). Giriş ekranının sağ altından değiştirilebilir.
    public const string DefaultServerHost = "185.210.93.176";
    public const int LoginPort = 7000;
    /// Sunucudaki min_client_version'dan küçükse giriş reddedilir.
    public const int ClientVersion = 18; // 18: Hazine Haritaları; 17: Nöbet Kulesi, büyük saldırı uyarıları, haftalık hedefler; 16: yontulan araziler (sunucu yontuMinClient); 15: süreli zindan; 14: sıkışık hareketler (sunucu packedMovesMinClient); 13: kiralık parti üyeleri; 12: Klan Kale Savaşı (sunucu castleMinClient); 11: yükleme ekranı, MapLoaded (sunucu loadingMinClient); 10: arkadaş listesi ve posta (sunucu socialMinClient); 9: klan (sunucu clanMinClient); 8: takas güven şartı (PR 126); 7: düelloda maç iksirleri; 6: Düello Sezonu ve Etkinlikler penceresi (duelMinClient); 2: geçitler ve çoklu harita (sunucu gateMinClient); 3: arazi (sunucu terrainMinClient); 4: geçit listesi (gateListMinClient); 5: etkinlik duyurusu (duyuruMinClient)
    /// Uygulama sürümü: TEK KAYNAK project.godot → [application] config/version ve config/version_code.
    /// APK'nın sürüm adı da oradan gelir (export_presets.cfg'de version/name boş); version/code ön ayarda da aynı olmalı.
    /// Açılışta sunucudaki (server/guncelleme) APK'nın kodu bundan büyükse "Güncelle" sorulur.
    public static readonly int AppVersionCode = (int)ProjectSettings.GetSetting("application/config/version_code", 0);
    public static readonly string AppVersionName = (string)ProjectSettings.GetSetting("application/config/version", "");

    const string Path = "user://ayarlar.cfg";
    static ConfigFile _cfg;

    static ConfigFile Cfg
    {
        get
        {
            if (_cfg == null)
            {
                _cfg = new ConfigFile();
                // Dosya yoksa boş kalır. Ana dosya okunamazsa (yazılırken uygulama kapanmış olabilir)
                // son başarılı geçici kayıt denenir.
                if (_cfg.Load(Path) != Error.Ok && FileAccess.FileExists(TmpPath))
                {
                    _cfg = new ConfigFile();
                    _cfg.Load(TmpPath);
                }
            }
            return _cfg;
        }
    }

    const string TmpPath = Path + ".tmp";

    /// Ayarları atomik olarak kaydeder: önce geçici dosyaya yazar, sonra asıl dosyanın yerine taşır.
    /// Yazma sırasında uygulama öldürülürse eski dosya bozulmadan kalır (doğrudan Save tüm ayarları sıfırlayabilirdi).
    static void Save()
    {
        var err = Cfg.Save(TmpPath);
        if (err != Error.Ok)
        {
            GD.PushWarning($"[Ayarlar] {TmpPath} yazılamadı: {err}");
            return;
        }
        err = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(TmpPath), ProjectSettings.GlobalizePath(Path));
        if (err != Error.Ok)
        {
            // Taşıma desteklenmiyorsa eski davranışa dön (doğrudan yaz).
            GD.PushWarning($"[Ayarlar] {Path} yerine taşınamadı: {err}");
            Cfg.Save(Path);
        }
    }

    public static string ServerHost
    {
        get => (string)Cfg.GetValue("sunucu", "adres", DefaultServerHost);
        set { Cfg.SetValue("sunucu", "adres", value); Save(); }
    }

    public static string LastUser
    {
        get => (string)Cfg.GetValue("hesap", "kullanici", "");
        set { Cfg.SetValue("hesap", "kullanici", value); Save(); }
    }

    /// "Bu cihazda açık kal": sunucunun verdiği, iptal edilebilir giriş anahtarı (şifre değil). Yalnız alındığı
    /// sunucu adresinde geçerlidir; yoksa boş.
    public static string CihazAnahtari
    {
        get => (string)Cfg.GetValue("hesap", "cihaz_sunucu", "") == ServerHost ? (string)Cfg.GetValue("hesap", "cihaz_anahtari", "") : "";
        set
        {
            Cfg.SetValue("hesap", "cihaz_anahtari", value ?? "");
            Cfg.SetValue("hesap", "cihaz_sunucu", string.IsNullOrEmpty(value) ? "" : ServerHost);
            Save();
        }
    }

    /// Giriş ekranındaki "Bu cihazda açık kal" seçimi.
    public static bool AcikKal
    {
        get
        {
            var v = Cfg.GetValue("hesap", "acik_kal", true);
            return v.VariantType != Variant.Type.Bool || (bool)v;
        }
        set { Cfg.SetValue("hesap", "acik_kal", value); Save(); }
    }

    /// En son oynanan harita: giriş ekranının arkasında o yüklenir, oyuna girince beklenmez (HaritaYukleyici.cs).
    public static int SonHarita
    {
        get
        {
            var v = Cfg.GetValue("oyun", "son_harita", 1);
            return v.VariantType == Variant.Type.Int ? (int)v : 1;
        }
        set { if (value != SonHarita) { Cfg.SetValue("oyun", "son_harita", value); Save(); } }
    }

    /// Grafik kalitesi (GraphicsQuality.Level): 0 düşük (pil tasarrufu), 1 orta (varsayılan), 2 yüksek.
    public static int GraphicsLevel
    {
        get
        {
            var v = Cfg.GetValue("grafik", "kalite", 1);
            return v.VariantType == Variant.Type.Int ? (int)v : 1;
        }
        set { Cfg.SetValue("grafik", "kalite", value); Save(); }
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
            Save();
        }
    }

    /// Otomatik kademe hangi çizicide seçildi ("mobile" / "gl_compatibility"; boş: 0.104.0 öncesi, Compatibility).
    /// Çizici değişince otomatik seçim bir kez yeniden ölçülür (GrafikIzleyici.cs); oyuncunun kendi seçimine dokunulmaz.
    public static string GraphicsRenderer
    {
        get
        {
            var v = Cfg.GetValue("grafik", "cizici", "");
            return v.VariantType == Variant.Type.String ? (string)v : "";
        }
        set { Cfg.SetValue("grafik", "cizici", value); Save(); }
    }

    /// Kamera duruşu (CameraRig.Durus): false karakterin arkasında alçak (varsayılan), true eski yüksek bakış.
    public static bool KameraYuksek
    {
        get
        {
            var v = Cfg.GetValue("kamera", "yuksek", false);
            return v.VariantType == Variant.Type.Bool && (bool)v;
        }
        set { Cfg.SetValue("kamera", "yuksek", value); Save(); }
    }

    /// Isınınca otomatik düşür (GrafikIzleyici.cs): termal durum 2+ olunca soru sormadan 3B çözünürlük ve FPS
    /// geçici kısılır. Kapalıyken eski davranış: "grafiği düşürelim mi?" sorusu. Varsayılan açık.
    public static bool IsinmaOto
    {
        get
        {
            var v = Cfg.GetValue("grafik", "isinma_oto", true);
            return v.VariantType != Variant.Type.Bool || (bool)v;
        }
        set { Cfg.SetValue("grafik", "isinma_oto", value); Save(); }
    }

    /// Kare hızı sınırı: 30, 60 (varsayılan; yetişemeyen telefonu Akici.cs 30'a indirir), 90 ya da 120. Kademeden bağımsız.
    /// 0.242.0 ve öncesinde yalnız Düşük için "dusuk_fps" vardı: orada 30 seçmiş oyuncu, kendisi yeni seçim yapana kadar
    /// Düşük'te 30'da kalır.
    public static int FpsSiniri
    {
        get
        {
            var v = Cfg.GetValue("grafik", "fps_siniri", 0);
            int f = v.VariantType == Variant.Type.Int ? (int)v : 0;
            if (System.Array.IndexOf(GraphicsQuality.FpsSecenekleri, f) >= 0) return f;
            var eski = Cfg.GetValue("grafik", "dusuk_fps", 60);
            return GraphicsLevel == 0 && eski.VariantType == Variant.Type.Int && (int)eski == 30 ? 30 : 60;
        }
        set { Cfg.SetValue("grafik", "fps_siniri", value); Save(); }
    }

    /// Ayrıntılı grafik ayarlarında oyuncunun kademeden farklı seçtiği satır (GraphicsQuality.Ayrinti.cs); -1 kademeden.
    public static int GrafikOzel(string kod)
    {
        var v = Cfg.GetValue("grafik_ozel", kod, -1);
        return v.VariantType == Variant.Type.Int ? Mathf.Max(-1, (int)v) : -1;
    }

    public static void SetGrafikOzel(string kod, int secenek)
    {
        if (secenek >= 0) Cfg.SetValue("grafik_ozel", kod, secenek);
        else if (Cfg.HasSectionKey("grafik_ozel", kod)) Cfg.EraseSectionKey("grafik_ozel", kod);
        Save();
    }

    /// Ekranın üstünde küçük hız yazısı (HizGostergesi.cs). Varsayılan kapalı.
    public static bool HizGoster
    {
        get
        {
            var v = Cfg.GetValue("grafik", "hiz_goster", false);
            return v.VariantType == Variant.Type.Bool && (bool)v;
        }
        set { Cfg.SetValue("grafik", "hiz_goster", value); Save(); }
    }

    /// Ekran düzeni (EkranDuzeni.cs): bölümün kayması ve boyu. Kayıt yoksa ya da bozuksa varsayılan yer.
    public static (Vector2 kayma, float boy) Duzen(string kod)
    {
        var v = Cfg.GetValue("duzen", kod, Vector3.Back);
        if (v.VariantType != Variant.Type.Vector3) return (Vector2.Zero, 1);
        var d = (Vector3)v;
        return d.IsFinite() ? (new Vector2(d.X, d.Y), Mathf.Clamp(d.Z, DuzenGrubu.EnAz, DuzenGrubu.EnCok)) : (Vector2.Zero, 1);
    }

    public static void SetDuzen(string kod, Vector2 kayma, float boy)
    {
        if (kayma != Vector2.Zero || !Mathf.IsEqualApprox(boy, 1)) Cfg.SetValue("duzen", kod, new Vector3(kayma.X, kayma.Y, boy));
        else if (Cfg.HasSectionKey("duzen", kod)) Cfg.EraseSectionKey("duzen", kod);
        Save();
    }

    /// Joystick yerinde sabit mi durur, yoksa parmağın değdiği yerde mi belirir (varsayılan)?
    public static bool JoystickSabit
    {
        get
        {
            _joySabit ??= Cfg.GetValue("duzen", "joystick_sabit", false) is { VariantType: Variant.Type.Bool } v && (bool)v;
            return _joySabit.Value;
        }
        set { _joySabit = value; Cfg.SetValue("duzen", "joystick_sabit", value); Save(); }
    }
    static bool? _joySabit;

    /// Ses ve müzik düzeyi (Ses.cs): 0 kapalı, 1 az, 2 orta, 3 yüksek.
    public static int SesDuzeyi { get => Duzey("efekt", 2); set { Cfg.SetValue("ses", "efekt", value); _duzey.Clear(); Save(); } }
    public static int MuzikDuzeyi { get => Duzey("muzik", 1); set { Cfg.SetValue("ses", "muzik", value); _duzey.Clear(); Save(); } }

    // Ses düzeyini her karede okuyan var (Ses.cs): değer değişene kadar ayar dosyasına sorulmaz.
    static readonly System.Collections.Generic.Dictionary<string, int> _duzey = new();

    static int Duzey(string ad, int varsayilan)
    {
        if (!_duzey.TryGetValue(ad, out int d)) _duzey[ad] = d = DuzeyOku(ad, varsayilan);
        return d;
    }

    static int DuzeyOku(string ad, int varsayilan)
    {
        var v = Cfg.GetValue("ses", ad, varsayilan);
        return v.VariantType == Variant.Type.Int ? Mathf.Clamp((int)v, 0, 3) : varsayilan;
    }

    /// Önemli anlarda (seviye, ölüm, can azalması) telefonu kısa titret.
    public static bool Titresim
    {
        get
        {
            var v = Cfg.GetValue("ses", "titresim", true);
            return v.VariantType != Variant.Type.Bool || (bool)v;
        }
        set { Cfg.SetValue("ses", "titresim", value); Save(); }
    }

    /// Oyun alanındaki yol işareti (UI/YolOku.cs). Sık okunur: değer bellekte durur.
    public static bool YolIsareti
    {
        get => _yolIsareti ??= Cfg.GetValue("oyun", "yol_isareti", true) is not { VariantType: Variant.Type.Bool } v || (bool)v;
        set { _yolIsareti = value; Cfg.SetValue("oyun", "yol_isareti", value); Save(); }
    }
    static bool? _yolIsareti;

    /// Yeni oyuncu ipuçlarından (IlkAdimlar.cs) bu cihazda bitirilenler.
    public static bool IpucuBitti(string ad)
    {
        var v = Cfg.GetValue("ipucu", ad, false);
        return v.VariantType == Variant.Type.Bool && (bool)v;
    }

    public static void IpucuBitir(string ad) { Cfg.SetValue("ipucu", ad, true); Save(); }

    /// Boşta pil ekranı (PilEkrani.cs): bu kadar dakika girdi yoksa açılır; 0 = kapalı. Seçenekler 0/1/2/5, varsayılan 2.
    public static int BostaPilDakika
    {
        get
        {
            var v = Cfg.GetValue("pil", "bosta_dk", PilEkrani.VarsayilanDakika);
            int dk = v.VariantType == Variant.Type.Int ? (int)v : PilEkrani.VarsayilanDakika;
            return System.Array.IndexOf(PilEkrani.Secenekler, dk) >= 0 ? dk : PilEkrani.VarsayilanDakika;
        }
        set { Cfg.SetValue("pil", "bosta_dk", value); Save(); }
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
        Save();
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
        Save();
    }
}
