// Çökme kaydı: yakalanmayan C# hataları cihazdaki bir dosyaya yazılır (user://cokme.log), böylece telefonda
// oyun kapanınca ya da bir şey bozulunca sebebi sonradan okunabilir. Godot'nun kendi günlüğü de telefonda açık
// (project.godot → debug/file_logging; user://logs/godot.log, son 5 açılış): oyun içindeki hatalar
// (_Process vb. içinde atılan istisnalar, GameClient dinleyici hataları) oraya düşer.
// Yayımlanan APK hızlı (release) derlemedir, telefondaki dosya adb ile okunamaz: özet sunucuya gider (aşağıda). Dosyayı
// okumak gerekirse elle --export-debug ile derle: adb shell run-as com.neodijital.mmorpg cat files/cokme.log
//
// Son çökmenin özeti sunucuya da gider (PerformansOzeti.cs, oturumun ilk performans özetinde, bir kez):
//  - "C# hatası": cokme.log'daki henüz bildirilmemiş son kayıt (hata ve yığın izinin başı).
//  - "Beklenmedik kapanma": oyun önündeyken kapandı. Oyun açılınca user://oturum_acik işareti konur, arka plana
//    geçince ya da düzgün kapanınca kaldırılır; açılışta işaret duruyorsa önceki oturum ön planda bitmiştir (yerel
//    kod/ekran kartı sürücüsü çökmesi, donma (ANR) ya da bellek yetmeyince sistemin kapatması). Arka plandayken
//    sistemin uygulamayı kapatması sayılmaz. Bu durumda önceki açılışın Godot günlüğündeki son hata satırları eklenir.
// Özet gönderilene kadar user://cokme_bekleyen.txt'de durur (oyuncu 50 sn dolmadan çıkarsa bir sonraki açılışa kalır).

using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

public static class CokmeKaydi
{
    const string Yol = "user://cokme.log";
    const string IsaretYol = "user://oturum_acik";
    const string BekleyenYol = "user://cokme_bekleyen.txt";
    const string BildirilenYol = "user://cokme_bildirilen.txt";   // son bildirilen cokme.log kaydının başlığı
    const int OzetEnFazla = 1900;   // sunucu 2000 baytta keser
    const long EnFazlaBayt = 256 * 1024; // dosya bunu geçince eskisi cokme.log.1 olur
    static string _dosya;
    static bool _kuruldu;

    /// Oyunun en başında bir kez çağrılır (Main._Ready).
    public static void Kur()
    {
        if (_kuruldu) return;
        _kuruldu = true;
        _dosya = ProjectSettings.GlobalizePath(Yol);
        try { OncekiOturumuIncele(); } catch (Exception e) { GD.PushWarning("[Çökme] önceki oturum incelenemedi: " + e.Message); }
        OturumAcik(true);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Yaz("YAKALANMAYAN" + (e.IsTerminating ? " (oyun kapandı)" : ""), e.ExceptionObject as Exception, e.ExceptionObject?.ToString());
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Yaz("GÖZLENMEYEN GÖREV", e.Exception, null);
            e.SetObserved(); // arka plan görevindeki hata oyunu kapatmasın; kaydı yeter
        };
    }

    /// Bir hatayı dosyaya ve Godot günlüğüne yazar. Kendisi asla hata atmaz.
    public static void Yaz(string tur, Exception e, string ek = null)
    {
        string metin = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {tur} · sürüm {Settings.AppVersionName} ({Settings.AppVersionCode}) · " +
                       $"{OS.GetName()} {OS.GetModelName()}\n{e?.ToString() ?? ek ?? "(ayrıntı yok)"}\n\n";
        try { GD.PrintErr(metin); } catch { }
        try
        {
            _dosya ??= ProjectSettings.GlobalizePath(Yol);
            var fi = new FileInfo(_dosya);
            if (fi.Exists && fi.Length > EnFazlaBayt) File.Move(_dosya, _dosya + ".1", true);
            File.AppendAllText(_dosya, metin);
        }
        catch { }
    }

    // ------------------------------------------------------------ sunucuya giden son çökme özeti

    /// Sunucuya gönderilmeyi bekleyen son çökme özeti; yoksa null.
    public static string Bekleyen { get; private set; }

    /// Özet sunucuya gitti: bekleyen silinir.
    public static void Gonderildi()
    {
        Bekleyen = null;
        try { File.Delete(Mutlak(BekleyenYol)); } catch { }
    }

    /// Oyun önde (true) ya da arka planda/düzgün kapanıyor (false). PerformansOzeti çağırır.
    public static void OturumAcik(bool acik)
    {
        try
        {
            string yol = Mutlak(IsaretYol);
            if (acik) File.WriteAllText(yol, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} · sürüm {Settings.AppVersionName} ({Settings.AppVersionCode})");
            else File.Delete(yol);
        }
        catch { }
    }

    static string Mutlak(string yol) => ProjectSettings.GlobalizePath(yol);

    static void OncekiOturumuIncele()
    {
        string bekleyen = File.Exists(Mutlak(BekleyenYol)) ? File.ReadAllText(Mutlak(BekleyenYol)) : null;
        bool beklenmedik = File.Exists(Mutlak(IsaretYol));
        string acilis = beklenmedik ? File.ReadAllText(Mutlak(IsaretYol)).Trim() : "";

        // cokme.log'un bildirilmemiş son kaydı
        string kayit = SonKayit();
        string baslik = kayit == null ? null : kayit.Split('\n')[0];
        string bildirilen = File.Exists(Mutlak(BildirilenYol)) ? File.ReadAllText(Mutlak(BildirilenYol)).Trim() : "";
        if (baslik == bildirilen) kayit = null;

        string yeni = null;
        if (beklenmedik)
        {
            yeni = $"Beklenmedik kapanma (oturum açılışı {acilis})";
            string gunluk = GunlukHatalari();
            if (gunluk != null) yeni += "\nGünlük:\n" + gunluk;
            if (kayit != null) yeni += "\nC# hatası:\n" + kayit;
        }
        else if (kayit != null) yeni = "C# hatası:\n" + kayit;

        if (yeni != null)
        {
            if (baslik != null) File.WriteAllText(Mutlak(BildirilenYol), baslik);
            // Önceki açılıştan gönderilmemiş biri varsa yenisi öne geçer, eskisinin başı da kalır.
            if (!string.IsNullOrEmpty(bekleyen)) yeni += "\n(önceki bildirilmemiş: " + bekleyen.Split('\n')[0] + ")";
            bekleyen = yeni;
            if (bekleyen.Length > OzetEnFazla) bekleyen = bekleyen[..OzetEnFazla];
            File.WriteAllText(Mutlak(BekleyenYol), bekleyen);
            GD.Print("[Çökme] önceki oturumdan bildirilecek: " + bekleyen.Split('\n')[0]);
        }
        Bekleyen = string.IsNullOrEmpty(bekleyen) ? null : bekleyen;
    }

    /// cokme.log'daki son kayıt (başlık + ilk 25 satır); dosya yoksa null.
    static string SonKayit()
    {
        _dosya ??= Mutlak(Yol);
        if (!File.Exists(_dosya)) return null;
        string t = File.ReadAllText(_dosya).TrimEnd();
        if (t.Length == 0) return null;
        int i = t.LastIndexOf("\n\n[", StringComparison.Ordinal);
        string k = i >= 0 ? t[(i + 2)..] : t;
        var satir = k.Split('\n');
        return satir.Length > 25 ? string.Join('\n', satir[..25]) : k;
    }

    /// Önceki açılışın Godot günlüğündeki son hata satırları (en çok 12) ve son 3 satır. Godot açılışta eski
    /// godot.log'u tarihli bir adla saklar (logs/godot*.log); en yenisi önceki oturumdur.
    static string GunlukHatalari()
    {
        string klasor = Mutlak("user://logs");
        if (!Directory.Exists(klasor)) return null;
        FileInfo onceki = null;
        foreach (var f in new DirectoryInfo(klasor).GetFiles("godot*.log"))
            if (f.Name != "godot.log" && (onceki == null || f.LastWriteTimeUtc > onceki.LastWriteTimeUtc)) onceki = f;
        if (onceki == null) return null;
        string metin;
        using (var fs = new FileStream(onceki.FullName, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite))
        {
            long bas = Math.Max(0, fs.Length - 64 * 1024);
            fs.Seek(bas, SeekOrigin.Begin);
            using var sr = new StreamReader(fs);
            metin = sr.ReadToEnd();
        }
        var satirlar = metin.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var hatalar = new System.Collections.Generic.List<string>();
        foreach (var s in satirlar)
            if (s.Contains("ERROR") || s.Contains("Exception") || s.Contains("FATAL") || s.TrimStart().StartsWith("at:"))
                hatalar.Add(s.Trim());
        if (hatalar.Count > 12) hatalar = hatalar.GetRange(hatalar.Count - 12, 12);
        hatalar.Add("— son satırlar —");
        for (int i = Math.Max(0, satirlar.Length - 3); i < satirlar.Length; i++) hatalar.Add(satirlar[i].Trim());
        return string.Join('\n', hatalar);
    }
}
