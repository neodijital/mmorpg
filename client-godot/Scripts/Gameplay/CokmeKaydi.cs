// Çökme kaydı: yakalanmayan C# hataları cihazdaki bir dosyaya yazılır (user://cokme.log), böylece telefonda
// oyun kapanınca ya da bir şey bozulunca sebebi sonradan okunabilir. Godot'nun kendi günlüğü de telefonda açık
// (project.godot → debug/file_logging; user://logs/godot.log, son 5 açılış): oyun içindeki hatalar
// (_Process vb. içinde atılan istisnalar, GameClient dinleyici hataları) oraya düşer.
// Okumak (debug imzalı APK): adb shell run-as com.neodijital.mmorpg cat files/cokme.log
//                            adb shell run-as com.neodijital.mmorpg cat files/logs/godot.log
// Sunucuya bir şey gönderilmez.

using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

public static class CokmeKaydi
{
    const string Yol = "user://cokme.log";
    const long EnFazlaBayt = 256 * 1024; // dosya bunu geçince eskisi cokme.log.1 olur
    static string _dosya;
    static bool _kuruldu;

    /// Oyunun en başında bir kez çağrılır (Main._Ready).
    public static void Kur()
    {
        if (_kuruldu) return;
        _kuruldu = true;
        _dosya = ProjectSettings.GlobalizePath(Yol);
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
}
