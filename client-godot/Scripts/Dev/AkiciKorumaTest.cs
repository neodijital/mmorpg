// Akıcılık koruması denemesi (GrafikIzleyici.Akici.cs): --oto-test --akici-koruma (başsız çalışır, ~1 dk).
// Telefonun hızı taklit edilir: her karede geçerli ölçeğe ve hafif hale göre bir FPS uydurulur (TestFps), korumanın
// hangi basamakta durduğu, geri dönüşü ve oyuncunun ayarına dokunmadığı denetlenir. Süreler 6 kat hızlı.

using System;
using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    async Task AkiciKorumaTest(GameUI ui)
    {
        var gi = GrafikIzleyici.Instance ?? throw new Exception("GrafikIzleyici yok");
        GrafikIzleyici.TestFps = 60f;
        for (int i = 0; i < 1200 && gi.OlcumSuruyor; i++) await Wait(0.1);
        GrafikIzleyici.AkiciTestHiz = 6;
        Settings.IsinmaOto = true;

        void Check(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA ")} akıcılık: {ne} (basamak {gi.AkiciBasamak}, ölçek {GraphicsQuality.EtkinOlcek:0.00}, " +
                     $"fps {Engine.MaxFps}, hafif {GraphicsQuality.AkiciHafif}, kayıtlı {GraphicsQuality.Current})");
            if (!ok) throw new Exception("akıcılık: " + ne);
        }
        // sn boyunca telefon taklidi; dönen değer görülen en yüksek basamak.
        async Task<int> Oyna(double sn, Func<float> hiz)
        {
            int enCok = 0;
            double son = _oyunSaati + sn;
            while (_oyunSaati < son)
            {
                GrafikIzleyici.TestFps = hiz();
                await Wait(0.02);
                enCok = Math.Max(enCok, gi.AkiciBasamak);
            }
            return enCok;
        }
        async Task Basla(GraphicsQuality.Level lv)
        {
            GraphicsQuality.Set(lv);
            Settings.GraphicsAutoFps = -1;
            gi.AkiciSifirla();
            gi.SoruSifirla();
            await Wait(0.1);
        }
        float Olcek() => GraphicsQuality.EtkinOlcek;

        await Basla(GraphicsQuality.Level.Dengeli);
        await Oyna(6, () => 58);
        Check(gi.AkiciBasamak == 0 && Mathf.IsEqualApprox(Olcek(), 0.85f), "hızlı telefonda hiçbir şey değişmedi");

        // Piksel darboğazı: hız piksel sayısıyla ters orantılı, Orta'da 40 FPS.
        float Piksel(float tam) => Mathf.Min(60, tam * 0.85f * 0.85f / (Olcek() * Olcek()));
        await Oyna(8, () => Piksel(40));
        Check(gi.AkiciBasamak is 2 or 3 && !GraphicsQuality.AkiciHafif && Engine.MaxFps == 60, "40 FPS'lik telefon yalnız çözünürlükle hızlandı");
        Check(GraphicsQuality.Current == GraphicsQuality.Level.Dengeli && ui.MessageTitle == "", "kayıtlı kademe aynı, soru yok");
        int basamak = gi.AkiciBasamak;
        await Oyna(12, () => 60);
        Check(gi.AkiciBasamak < basamak, "yük kalkınca geri çıktı");

        // Piksel değil köşe/çizim darboğazı: çözünürlük işe yaramaz, hafif hal yarar.
        await Basla(GraphicsQuality.Level.Dengeli);
        await Oyna(8, () => GraphicsQuality.AkiciHafif ? 56 : 32);
        Check(GraphicsQuality.AkiciHafif && Mathf.IsEqualApprox(Olcek(), 0.85f), "çözünürlük işe yaramayınca geri verildi, hafif hale geçti");

        // Çok yavaş telefon (Oppo'nun bildirdiği 9 FPS): dibe iner, sonra düşürme sorusu.
        await Basla(GraphicsQuality.Level.Dengeli);
        int en = await Oyna(12, () => 9 / (Olcek() * Olcek()) * 0.72f);
        Check(en == GrafikIzleyici.AkiciSon && Engine.MaxFps == 30, "9 FPS'lik telefon en hafif hale ve 30 FPS'e indi");
        for (int i = 0; i < 900 && ui.MessageTitle == ""; i++) await Wait(0.1);
        Check(ui.MessageTitle != "", "o da yetmeyince düşürme sorusu geldi");
        ui.PressMessageOk();
        await Wait(0.3);
        Check(GraphicsQuality.Current == GraphicsQuality.Level.PilTasarrufu && gi.AkiciBasamak == 0, "kabul edince Düşük, koruma baştan");

        // Düşük, hedef 30 seçiliyken; ölçek 0,45'in altına inmez.
        Settings.FpsSiniri = 30;
        GraphicsQuality.Apply();
        await Oyna(12, () => 12);
        Check(Olcek() >= GraphicsQuality.EnAzOlcek - 0.001f && GraphicsQuality.AkiciHafif, "Düşük'te de hafifledi, ölçek sınırı korundu");
        Settings.FpsSiniri = 60;
        gi.AkiciSifirla();
        GraphicsQuality.Apply();
        Check(Engine.MaxFps == 60, "Düşük'te 60 FPS seçilebiliyor");
        await Oyna(10, () => 36);
        Check(Engine.MaxFps == 30, "Düşük'te 60 tutmayınca düzenli 30'a indi");
        Settings.FpsSiniri = 60;

        Settings.IsinmaOto = false;
        await Wait(0.3);
        Check(gi.AkiciBasamak == 0 && !GraphicsQuality.AkiciHafif, "anahtar kapanınca koruma kalktı");
        Settings.IsinmaOto = true;
        GrafikIzleyici.TestFps = null;
        GrafikIzleyici.AkiciTestHiz = 1;
        GD.Print("[OTO-TEST] BAŞARILI");
    }
}
