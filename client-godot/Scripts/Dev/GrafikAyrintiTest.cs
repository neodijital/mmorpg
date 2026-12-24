// Ayrıntılı grafik ayarları denemesi (GraphicsQuality.Ayrinti.cs): --oto-test --grafik-ayrinti (başsız da çalışır).
// Akıcılık korumasıyla birlikte: --grafik-ayrinti --akici-koruma verilirse izleyici de açıktır (sıra önemli).

using System;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    async Task GrafikAyrintiTest(GameUI ui)
    {
        void Check(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA ")} ayrıntı: {ne} (kademe {GraphicsQuality.Etkin}, özel {GraphicsQuality.OzelSayisi}, " +
                     $"ölçek {GraphicsQuality.EtkinOlcek:0.00}, fps {Engine.MaxFps})");
            if (!ok) throw new Exception("ayrıntı: " + ne);
        }
        int No(string kod) => Array.FindIndex(GraphicsQuality.Satirlar, s => s.Kod == kod);
        var gi = GrafikIzleyici.Instance;
        GrafikIzleyici.TestFps = 60f;
        for (int i = 0; i < 1200 && gi.OlcumSuruyor; i++) await Wait(0.1);

        // Her satır her kademede tabloya döner: bütün satırlar X'e çekilince profil X'in aynısı olmalı (unutulan alan kalmasın).
        foreach (var bas in Enum.GetValues<GraphicsQuality.Level>())
            foreach (var son in Enum.GetValues<GraphicsQuality.Level>())
            {
                GraphicsQuality.Set(bas);
                var hedef = GraphicsQuality.Profiller[(int)son];
                for (int s = 0; s < GraphicsQuality.Satirlar.Length; s++)
                    GraphicsQuality.OzelSec(s, GraphicsQuality.Satirlar[s].Kademeden(hedef, son));
                foreach (var f in typeof(GraphicsQuality.Profil).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (!Equals(f.GetValue(GraphicsQuality.P), f.GetValue(hedef)))
                        throw new Exception($"ayrıntı: {bas} → {son}: {f.Name} hiçbir satırda yok ({f.GetValue(GraphicsQuality.P)} ≠ {f.GetValue(hedef)})");
                if (bas == son && GraphicsQuality.OzelSayisi != 0) throw new Exception("kademenin kendi değeri özel sayıldı");
            }
        Check(true, "bütün satırlar tablodaki her alanı kapsıyor");

        GraphicsQuality.Set(GraphicsQuality.Level.Dengeli);
        var vp = GetTree().Root;
        GraphicsQuality.OzelSec(No("golge"), 0);
        GraphicsQuality.OzelSec(No("cozunurluk"), 0);
        GraphicsQuality.OzelSec(No("efekt"), 0);
        GraphicsQuality.OzelSec(No("kenar"), 0);
        Check(GraphicsQuality.Current == GraphicsQuality.Level.Dengeli && GraphicsQuality.OzelSayisi == 4, "Orta kaldı, dört satır değişti");
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 0.7f) && vp.Msaa3D == Viewport.Msaa.Disabled
              && GraphicsQuality.Sun?.ShadowEnabled == false && GraphicsQuality.P.Efekt == 0.5f && GraphicsQuality.P.Glow > 0, "yalnız seçilenler uygulandı");
        Check(Settings.GrafikOzel("golge") == 0 && Settings.GrafikOzel("doga") == -1, "yalnız değişen satırlar kaydedildi");
        foreach (int f in new[] { 30, 60 })
        {
            GraphicsQuality.FpsSec(f);
            Check(Engine.MaxFps == f, $"{f} FPS sınırı uygulandı");
        }

        // Fotoğraf modu / ölçüm kademeyi olduğu gibi dener, çıkınca seçim geri gelir.
        GraphicsQuality.Apply(GraphicsQuality.Level.Yuksek, false);
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 1f) && GraphicsQuality.P.Golge, "geçici kademe denemesinde seçim yok sayıldı");
        GraphicsQuality.Apply();
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 0.7f) && !GraphicsQuality.P.Golge, "dönünce seçim geri geldi");

        // Akıcılık koruması üstünde çalışır, seçimi bozmaz.
        GraphicsQuality.AkiciSinir(0.76f, 30, true);
        Check(GraphicsQuality.EtkinOlcek < 0.7f && Engine.MaxFps == 30 && !GraphicsQuality.P.Golge && GraphicsQuality.P.Glow == 0f, "koruma geçici hafifletti");
        GraphicsQuality.AkiciSinir(1f, null, false);
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 0.7f) && Engine.MaxFps == 60 && GraphicsQuality.OzelSayisi == 4, "koruma kalkınca seçim aynen döndü");

        // Isınma: 120 seçiliyken önce 60'a iner.
        GraphicsQuality.FpsSec(120);
        Check(Engine.MaxFps == 120, "120 FPS sınırı uygulandı");
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--akici-koruma") >= 0)
        {
            Settings.IsinmaOto = true;
            gi.IsiSifirla();   // 15 sn'lik okuma aralığını bekleme
            GrafikIzleyici.TestIsiAralik = 1;
            GrafikIzleyici.TestIsi = 2;
            for (int i = 0; i < 100 && Engine.MaxFps == 120; i++) await Wait(0.1);
            Check(Engine.MaxFps == 60, "ısınınca 120 → 60");
            gi.IsiSifirla();
            GrafikIzleyici.TestIsi = null;
            GrafikIzleyici.TestIsiAralik = null;

            // 120 seçili, telefon 58 veriyor: görüntü bozulmaz.
            GrafikIzleyici.TestFps = 58f;
            GrafikIzleyici.AkiciTestHiz = 6;
            await Wait(5);
            Check(gi.AkiciBasamak == 0, "120 seçiliyken 58 FPS koruma başlatmadı");

            // Düşük + kendi yükselttiği satır: koruma yetmezse hazır değerlere dönme sorusu.
            GraphicsQuality.FpsSec(60);
            GraphicsQuality.Set(GraphicsQuality.Level.PilTasarrufu);
            GraphicsQuality.OzelSec(No("golge"), 2);
            gi.OyuncuSecti();
            gi.SoruSifirla();
            GrafikIzleyici.TestFps = 12f;
            for (int i = 0; i < 1200 && ui.MessageTitle == ""; i++) await Wait(0.1);
            Check(ui.MessageTitle != "", "Düşük'te özel ayarla kasınca soru geldi");
            await Shot("ayrinti_soru");
            ui.PressMessageOk();
            await Wait(0.3);
            Check(GraphicsQuality.OzelSayisi == 0 && !GraphicsQuality.P.Golge, "kabul edince Düşük'ün hazır değerleri");
            GrafikIzleyici.AkiciTestHiz = 1;
            GrafikIzleyici.TestFps = null;
        }

        // Ekranlar
        GraphicsQuality.FpsSec(60);
        GraphicsQuality.Set(GraphicsQuality.Level.Dengeli);
        ui.Hud.OpenSettings();
        await Wait(0.5);
        await Shot("ayarlar");
        ui.Hud.SettingsView.Goster(SettingsPanel.Sayfa.Ayrinti);
        await Wait(0.5);
        await Shot("ayrinti_hazir");
        GraphicsQuality.OzelSec(No("golge"), 0);
        GraphicsQuality.OzelSec(No("doga"), 2);
        ui.Hud.SettingsView.Goster(SettingsPanel.Sayfa.Ayrinti);
        await Wait(0.5);
        await Shot("ayrinti_secimli");
        ui.Hud.SettingsView.Goster(SettingsPanel.Sayfa.Ayarlar);
        await Wait(0.5);
        await Shot("ayarlar_secimli");
        ui.Hud.CloseSettings();
        await Wait(0.5);
        await Shot("oyun_secimli");
        GraphicsQuality.Set(GraphicsQuality.Level.Dengeli);
        Check(GraphicsQuality.OzelSayisi == 0 && Settings.GrafikOzel("golge") == -1, "hazır kademe seçince satırlar sıfırlandı");
        GD.Print("[OTO-TEST] BAŞARILI");
    }
}
