// Oyundaki tüm görünen isimler ve hata mesajları tek yerde.
// Sunucu sınıf ve ırkı sadece numara olarak bilir; isimleri burada istediğin gibi değiştirebilirsin.

using System.IO;
using System.Net.Sockets;
using Mmo.Net;
using Mmo.Net.Proto;
using Godot;

public static class GameTexts
{
    /// Seviye ilerlemesi: "XP %12,5".
    public static string XpYuzde(float oran) => "XP %" + (oran * 100).ToString("0.0", UiKit.Tr);

    /// Giriş ekranında görünen oyun adı.
    public const string GameTitle = "Elvoras Online";
    public const string GameSubtitle = "Güneş Mührü";

    /// Şehirdeki kişinin mesleği: haritada, yerler listesinde ve rehberde ("" : tanınmayan tür).
    public static string KisiIsi(string tur) => tur switch
    {
        "kahya" => "Kâhya", "tuccar" => "Tüccar", "demirci" => "Demirci", "bankaci" => "Bankacı",
        "hazinedar" => "Hazinedar", "tellal" => "Tellal", "pvp_tuccar" => "PvP Tüccarı", _ => "",
    };

    /// O kişide ne yapılır.
    public static string KisiNeYapar(string tur) => tur switch
    {
        "kahya" => "Giriş ödülü, günlük görevler, puan sıfırlama",
        "tuccar" => "İksir, silah ve zırh al, eşyanı sat",
        "demirci" => "Eşyanı +1, +2 diye yükselt, birleştir",
        "bankaci" => "Eşyanı sakla, öbür karakterlerin de alsın",
        "hazinedar" => "Kutuları burada aç",
        "tellal" => "Pazarı aç, oyunculardan al",
        "pvp_tuccar" => "PvP puanınla alışveriş, haftalık sıralama",
        _ => "",
    };

    public static string KisiSimgesi(string tur) => tur switch
    {
        "kahya" => "gorev", "tuccar" => "canta", "demirci" => "kilic", "bankaci" => "kilit",
        "hazinedar" => "store", "tellal" => "pazar", "pvp_tuccar" => "klan", _ => "kisi",
    };

    /// Uzaktan görünen yapının haritadaki adı (haritalar.yaml → isaret_yapilari); adı yazılmayan yapı gösterilmez.
    public static string YapiAdi(string kod) => kod switch
    {
        "yikik_katedral" => "Yıkık Katedral", "cokmus_kule" => "Çökmüş Kule", "tas_kemer" => "Taş Kemer",
        "kul_tapinagi" => "Yanık Katedral", "devasa_agac" => "Devasa Ağaç", "dev_mese" => "Dev Meşe", "banyan" => "Kadim Banyan",
        _ => null,
    };

    public static string ClassName(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.ClassWarrior: return "Savaşçı";
            case CharacterClass.ClassRogue: return "Çevik";
            case CharacterClass.ClassMage: return "Büyücü";
            case CharacterClass.ClassPriest: return "Sağlıkçı";
            default: return "?";
        }
    }

    public static string ClassDescription(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.ClassWarrior: return "Ağır zırh ve kalkan. Ön safta durur, darbeleri karşılar.";
            case CharacterClass.ClassRogue: return "Hançerle yakından ya da yayla uzaktan vurur. Kritik hasarı yüksek.";
            case CharacterClass.ClassMage: return "Ateş ve buzla uzaktan büyük hasar, ama kırılgan.";
            case CharacterClass.ClassPriest: return "İyileştirir, dostlarını ayakta tutar. Orta hasar.";
            default: return "";
        }
    }

    public static Color ClassColor(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.ClassWarrior: return new Color(0.75f, 0.35f, 0.25f);
            case CharacterClass.ClassRogue: return new Color(0.35f, 0.65f, 0.35f);
            case CharacterClass.ClassMage: return new Color(0.35f, 0.45f, 0.90f);
            case CharacterClass.ClassPriest: return new Color(0.92f, 0.85f, 0.55f);
            default: return Colors.Gray;
        }
    }

    public static string FactionName(Faction f)
    {
        switch (f)
        {
            case Faction.First: return "İnsanlar";
            case Faction.Second: return "Elfler";
            default: return "Tarafsız";
        }
    }

    /// Süreli etkinin adı (kurgu 4.1; sunucu kodu → ekranda görünen).
    public static string EffectName(string code) => code switch
    {
        "sersem" => "Sersem",
        "don" => "Donmuş",
        "kok" => "Kafeste",
        "kor" => "Kör",
        "yavas" => "Yavaş",
        "gorunmez" => "Görünmez",
        "alinan_hasar" => "Korunuyor",
        "saldiri" => "Saldırı",
        "zirh" => "Zırh",
        "buyu_hasari" => "Büyü",
        "kalkan" => "Kalkan",
        "mana_kalkani" => "Mana Kalkanı",
        "dayaniklilik" => "Kutsandı",
        "kontrol_bagisikligi" => "Bağışık",
        "susturma" => "Susturuldu",
        "iyilestirme_azaltma" => "Zehirli",
        "sc_atak" => "Atak SC",
        "sc_defans" => "Defans SC",
        "sc_can" => "Can SC",
        "sifaci_can" => "Can Buff'ı",
        "sifaci_defans" => "Defans Buff'ı",
        _ => code,
    };

    /// Hareket edemezken (sersem, donmuş, kafeste) joystick çalışmaz.
    public static bool Immobile(System.Collections.Generic.IEnumerable<string> codes)
    {
        if (codes == null) return false;
        foreach (var c in codes) if (c == "sersem" || c == "don" || c == "kok") return true;
        return false;
    }

    public static string FactionDescription(Faction f)
    {
        switch (f)
        {
            case Faction.First: return "Krallıklar kuran, her yola uyum sağlayan halk.";
            case Faction.Second: return "Kadim ormanların uzun ömürlü, büyüye yatkın halkı.";
            default: return "";
        }
    }

    public static Color FactionColor(Faction f)
    {
        switch (f)
        {
            case Faction.First: return new Color(0.45f, 0.70f, 1f);
            case Faction.Second: return new Color(1f, 0.45f, 0.40f);
            default: return Colors.White;
        }
    }

    public static string Error(ResultCode code)
    {
        switch (code)
        {
            case ResultCode.ErrVersionMismatch: return "Oyunun yeni bir sürümü var. Lütfen güncelle.";
            case ResultCode.ErrRateLimited: return "Çok fazla deneme yaptın. Biraz bekleyip tekrar dene.";
            case ResultCode.ErrNotAuthenticated: return "Oturum süresi doldu. Tekrar giriş yap.";
            case ResultCode.ErrInvalidCredentials: return "Kullanıcı adı veya şifre yanlış.";
            case ResultCode.ErrUsernameTaken: return "Bu kullanıcı adı alınmış.";
            case ResultCode.ErrInvalidUsername: return "Kullanıcı adı 3-20 karakter olmalı; sadece İngilizce harf, rakam ve _ içerebilir.";
            case ResultCode.ErrInvalidPassword: return "Şifre 6-64 karakter olmalı; kullanıcı adın ya da 123456 gibi kolay bir şifre olamaz.";
            case ResultCode.ErrAccountBanned: return "Hesabın kapatılmış. Sebebini görmek için yeniden giriş yap.";
            case ResultCode.ErrNameTaken: return "Bu karakter adı alınmış.";
            case ResultCode.ErrInvalidName: return "Karakter adı 2-16 harf/rakam olmalı, harfle başlamalı, boşluk içermemeli, harfler tek alfabeden olmalı. Küfür ve yetkili adı (GM, Admin) olamaz.";
            case ResultCode.ErrCharacterLimit: return "Karakter sınırına ulaştın.";
            case ResultCode.ErrCharacterNotFound: return "Karakter bulunamadı.";
            case ResultCode.ErrInvalidToken: return "Oturum geçersiz. Tekrar giriş yap.";
            case ResultCode.ErrServerFull: return "Sunucu dolu. Biraz sonra tekrar dene.";
            case ResultCode.ErrBadRequest: return "Geçersiz istek.";
            case ResultCode.ErrNotEnoughMp: return "Yeterli MP yok.";
            case ResultCode.ErrCooldown: return "Henüz hazır değil.";
            case ResultCode.ErrOutOfRange: return "Çok uzak.";
            case ResultCode.ErrNotEnoughGold: return "Yeterli Gold yok.";
            case ResultCode.ErrInventoryFull: return "Envanterin dolu.";
            case ResultCode.ErrDead: return "Ölüyken bunu yapamazsın.";
            case ResultCode.ErrLevelTooLow: return "Seviyen yetmiyor.";
            case ResultCode.ErrStatTooLow: return "Statın bu silah için yetmiyor.";
            case ResultCode.ErrWrongClass: return "Bu senin sınıfın için değil.";
            case ResultCode.ErrInvalidTarget: return "Geçersiz hedef.";
            case ResultCode.ErrNotFound: return "Bulunamadı.";
            case ResultCode.ErrLimitReached: return "Sınıra ulaştın.";
            case ResultCode.ErrMissingItem: return "Gereken eşya çantanda yok.";
            default: return "Sunucuda bir hata oluştu (" + code + ").";
        }
    }

    /// Ağ veya sunucu hatasını oyuncunun anlayacağı cümleye çevirir.
    public static string Describe(System.Exception e)
    {
        if (e is System.AggregateException ag && ag.InnerException != null) e = ag.InnerException;
        if (e is NetException ne) return Error(ne.Code);
        if (e is SocketException || e is System.TimeoutException)
            return "Sunucuya bağlanılamadı. İnternet bağlantını ve sunucu adresini kontrol et.";
        if (e is IOException) return "Sunucuyla bağlantı koptu. Tekrar dene.";
        return "Beklenmeyen hata: " + e.Message;
    }

    // Sunucudaki kurallarla aynı (server/internal/login/server.go).
    public static string CheckUsername(string u)
    {
        if (u.Length < 3 || u.Length > 20) return "Kullanıcı adı 3-20 karakter olmalı.";
        foreach (char ch in u)
            if (!(ch == '_' || (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z')))
                return "Kullanıcı adında sadece İngilizce harf, rakam ve _ olabilir.";
        return null;
    }

    public static string CheckPassword(string p)
    {
        if (p.Length < 6 || p.Length > 64) return "Şifre 6-64 karakter olmalı.";
        return null;
    }

    public static string CheckCharacterName(string n)
    {
        if (n.Length < 2 || n.Length > 16) return "Karakter adı 2-16 karakter olmalı.";
        if (!char.IsLetter(n[0])) return "Karakter adı harfle başlamalı.";
        foreach (char ch in n)
            if (!char.IsLetterOrDigit(ch)) return "Karakter adında boşluk veya sembol olamaz.";
        return null;
    }
}
