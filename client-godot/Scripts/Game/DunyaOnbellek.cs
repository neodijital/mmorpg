// Giriş ve karakter seçme ekranının arkasındaki dünya için oyun verisi (GameData) önbelleği.
// Haritaların tanımı (arazi, bölgeler, kale) yalnız oyuna girerken sunucudan gelir; giriş ekranında dünya kurabilmek için
// son gelen veri diske yazılır (user://dunya_verisi.bin). İlk kurulumda o dosya yoksa APK'daki kopya kullanılır
// (res://Harita/giris_verisi.bin; üretmek: --oto-test --giris-verisi-yaz, bkz. DevAutomation → GirisVerisiYaz).
// Oyuna girince sunucunun verisi geçerli olur; haritaları önbellektekinden farklıysa dünya baştan kurulur (WorldBuilder).

using System.Security.Cryptography;
using Godot;
using Google.Protobuf;
using Mmo.Net.Proto;

public static class DunyaOnbellek
{
    const string KullaniciYolu = "user://dunya_verisi.bin";
    public const string PaketYolu = "res://Harita/giris_verisi.bin";

    /// Açılışta (Main) çağrılır: önbellekteki veriyi GameDB.Onizleme'ye koyar. Bulursa true.
    public static bool Yukle()
    {
        var d = Oku(KullaniciYolu) ?? Oku(PaketYolu);
        if (d == null) return false;
        GameDB.Onizleme = d;
        GD.Print($"[Giriş] dünya önbellekten kuruluyor ({d.Maps.Count} harita)");
        return true;
    }

    static GameData Oku(string yol)
    {
        if (!FileAccess.FileExists(yol)) return null;
        try
        {
            var b = FileAccess.GetFileAsBytes(yol);
            if (b == null || b.Length == 0) return null;
            var d = GameData.Parser.ParseFrom(b);
            return d.Maps.Count > 0 ? d : null;
        }
        catch (System.Exception e)
        {
            GD.PushWarning($"[Giriş] {yol} okunamadı: {e.Message}");
            return null;
        }
    }

    /// Sunucudan yeni veri geldi: diske yaz (bir sonraki açılışta giriş ekranı bununla kurulur).
    public static void Kaydet(GameData d) => Yaz(KullaniciYolu, d);

    public static void Yaz(string yol, GameData d)
    {
        if (d == null) return;
        using var f = FileAccess.Open(yol, FileAccess.ModeFlags.Write);
        if (f == null)
        {
            GD.PushWarning($"[Giriş] {yol} yazılamadı: {FileAccess.GetOpenError()}");
            return;
        }
        f.StoreBuffer(d.ToByteArray());
    }

    /// Dünyanın kurulumunu etkileyen kısmın (haritalar, şehir) parmak izi: ikisi aynıysa dünya yeniden kurulmaz.
    public static string Anahtar(GameData d)
    {
        if (d == null) return "";
        var k = new GameData { City = d.City };
        k.Maps.Add(d.Maps);
        return System.Convert.ToHexString(SHA1.HashData(k.ToByteArray()));
    }
}
