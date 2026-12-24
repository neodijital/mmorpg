// Giriş kamerası ve fotoğraf modu denemeleri (DevAutomation):
//   --giris-kamera        sunucusuz (önbellekteki oyun verisiyle): her rotanın başından, ortasından, sonundan kare;
//                         sonra giriş ve karakter seçme ekranı dünyanın önünde. Önbellek yoksa önce --giris-verisi-yaz.
//                         --rota=ad1,ad2 yalnız o rotalar.
//                         --yukleme-resmi --rota-dosyasi=<json>: yükleme ekranının harita resimleri (tools/yukleme-resimleri).
//   --giris-verisi-yaz    oyuna girer, sunucunun oyun verisini res://Harita/giris_verisi.bin'e yazar (APK'daki kopya;
//                         ilk kurulumda giriş ekranının arkası bununla kurulur). Haritalar değişince yeniden üret.
//   --foto                oyuna girer, fotoğraf modunu açar: alçak açı, adlar açık/gizli, yüksek çözünürlüklü çekim,
//                         çıkınca kademenin ve oyun kamerasının geri geldiğini denetler.

using System;
using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    async Task GirisKameraTest()
    {
        var gk = GirisKamerasi.Instance ?? throw new Exception("giriş kamerası yok");
        if (GameDB.Onizleme == null) throw new Exception("önbellekte oyun verisi yok (önce --giris-verisi-yaz)");
        var ui = GameUI.Instance;
        ui.Show(ui.Login);
        string tek = null;
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--rota=")) tek = a.Substring(7);

        bool resim = Array.IndexOf(OS.GetCmdlineUserArgs(), "--yukleme-resmi") >= 0;
        bool hikaye = Array.IndexOf(OS.GetCmdlineUserArgs(), "--hikaye-resimleri") >= 0;   // HikayeResimleriTest.cs
        resim |= hikaye;
        if (resim) GraphicsQuality.Set(GraphicsQuality.Level.Yuksek);

        // Bütün haritalar kurulsun (arazi arka planda hesaplanıyor).
        for (int i = 0; i < 1800 && !WorldBuilder.TumuKuruldu; i++) await Wait(0.1);
        GD.Print($"[OTO-TEST] haritalar kuruldu: {WorldBuilder.TumuKuruldu}");

        // Giriş ekranından görünüm (rotanın ortası).
        foreach (var r in gk.Rotalar)
        {
            if (tek != null && Array.IndexOf(tek.Split(','), r.Ad) < 0) continue;
            gk.Zorla = r.Ad;
            gk.Sabitle = 0.02f;
            // Rotayı değiştirmek için mevcut olanı bitir.
            await RotaBekle(gk, r.Ad);
            if (hikaye) { await HikayeResmi(gk, ui, r); continue; }
            if (resim)   // yükleme ekranının harita resimleri: arayüzsüz tek kare (tools/yukleme-resimleri)
            {
                ui.Visible = false;
                await Wait(3.0);
                await Shot(r.Ad);
                ui.Visible = true;
                continue;
            }
            foreach (var k in new[] { 0.1f, 0.5f, 0.9f })
            {
                gk.Sabitle = k;
                await Wait(2.5);   // çimen, sis ve palet otursun
                await Shot($"rota_{r.Ad}_{(int)(k * 100):00}");
            }
        }
        if (resim) return;
        gk.Zorla = null;
        gk.Sabitle = 0.5f;
        await Wait(1.0);
        await Shot("giris_ekrani");
        // Dünya gerçekten görünüyor mu (perdenin üstüne opak bir şey gelirse ekranın üstü düz koyu olur).
        var kare = GetViewport().GetTexture().GetImage();
        float isik = 0;
        for (int i = 0; i < 40; i++) isik = Mathf.Max(isik, kare.GetPixel(kare.GetWidth() * i / 80, kare.GetHeight() / 8).Luminance);
        if (isik < 0.2f) throw new Exception($"giriş ekranında dünya görünmüyor (en parlak nokta {isik:0.00})");
        ui.Show(ui.CharacterSelect);
        await Wait(1.0);
        await Shot("karakter_sec");
        // Akan hâli: birkaç kare, karartma ve rota değişimi.
        gk.Sabitle = null;
        ui.Show(ui.Login);
        for (int i = 0; i < 4; i++)
        {
            await Wait(1.0);
            await Shot($"akis_{i}");
        }
        GD.Print($"[OTO-TEST] giriş kamerası: {gk.Rotalar.Count} rota, şu an {gk.Simdiki?.Ad}");
    }

    async Task RotaBekle(GirisKamerasi gk, string ad)
    {
        for (int i = 0; i < 600; i++)
        {
            if (gk.Gorunuyor && gk.Simdiki?.Ad == ad) return;
            // Başka rota sürüyorsa bitir: Sabitle 1 → süre doldu, sıradaki Zorla'dan seçilir.
            if (gk.Simdiki != null && gk.Simdiki.Ad != ad) { gk.Sabitle = 1f; await Wait(0.1); gk.Sabitle = 0.02f; }
            await Wait(0.1);
        }
        throw new Exception("rota başlamadı: " + ad);
    }

    async Task GirisVerisiYaz()
    {
        var d = NetworkManager.Instance.Client.Data ?? throw new Exception("oyun verisi gelmedi");
        string yol = ProjectSettings.GlobalizePath(DunyaOnbellek.PaketYolu);
        DunyaOnbellek.Yaz(yol, d);
        GD.Print($"[OTO-TEST] oyun verisi yazıldı: {yol} ({d.Maps.Count} harita, anahtar {DunyaOnbellek.Anahtar(d)})");
        await Wait(0.1);
    }

    async Task FotoTest(GameUI ui)
    {
        var f = FotoModu.Instance ?? throw new Exception("fotoğraf modu yok");
        for (int i = 0; i < 1800 && !WorldBuilder.TumuKuruldu; i++) await Wait(0.1);
        var kademe = GraphicsQuality.Etkin;
        await Wait(2.0);
        await Shot("foto_once");
        if (!f.Ac()) throw new Exception("fotoğraf modu açılmadı");
        if (GraphicsQuality.Etkin != GraphicsQuality.Level.Yuksek) throw new Exception("Yüksek kademeye geçmedi");
        if (!f.Kamera.Current) throw new Exception("serbest kamera etkin değil");
        await Wait(2.0);
        await Shot("foto_acik");

        // Alçak açı: karakterin önüne, yere yakın, karaktere ve arkasına bak.
        var me = LocalPlayer.Instance;
        var ileri = -me.GlobalBasis.Z;
        var p = me.GlobalPosition + ileri * 4f + me.GlobalBasis.X * 1.5f;
        f.Kamera.GlobalPosition = new Vector3(p.X, WorldBuilder.GroundHeight(p.X, p.Z) + 0.35f, p.Z);
        FotoBak(f, me.GlobalPosition + Vector3.Up * 1.4f);
        await Wait(2.0);
        await Shot("foto_alcak_aci");

        // Sınır: 100 m öteye götürmeye çalış, 40 m'de kalmalı.
        f.Kamera.GlobalPosition = me.GlobalPosition + ileri * 100f + Vector3.Up * 5f;
        await Wait(0.3);
        float uzak = f.Kamera.GlobalPosition.DistanceTo(me.GlobalPosition + Vector3.Up * 1.5f);
        GD.Print($"[OTO-TEST] serbest kamera uzaklığı: {uzak:0.0} m");
        if (uzak > 40.5f) throw new Exception("kamera 40 m sınırını aştı");

        // Yukarıdan geniş açı, adlar açık.
        var u = me.GlobalPosition - ileri * 14f + Vector3.Up * 6f;
        f.Kamera.GlobalPosition = u;
        FotoBak(f, me.GlobalPosition + ileri * 30f);
        await Wait(2.0);
        await Shot("foto_genis");

        string yol = await f.Cek($"{ProjectSettings.GlobalizePath(_out)}/{++_shot:00}_foto_cekim.png");
        if (yol == null) throw new Exception("fotoğraf kaydedilmedi");
        var img = Image.LoadFromFile(yol);
        var win = DisplayServer.WindowGetSize();
        GD.Print($"[OTO-TEST] fotoğraf {img.GetWidth()}x{img.GetHeight()} (pencere {win.X}x{win.Y})");
        if (img.GetWidth() != win.X * 2) throw new Exception("fotoğraf 2 kat çözünürlükte değil");
        await Wait(0.3);
        await Shot("foto_kaydedildi");

        f.Kapat();
        await Wait(1.0);
        if (GraphicsQuality.Etkin != kademe) throw new Exception($"kademe geri dönmedi: {GraphicsQuality.Etkin} ≠ {kademe}");
        if (!CameraRig.Instance.Current) throw new Exception("oyun kamerası geri gelmedi");
        if (!ui.Visible) throw new Exception("arayüz geri gelmedi");
        await Shot("foto_sonra");
    }

    /// Fotoğraf modunun kamerasını bir noktaya çevir (yaw/pitch'i de günceller).
    static void FotoBak(FotoModu f, Vector3 hedef)
    {
        f.Kamera.LookAt(hedef, Vector3.Up);
        f.BakisiAl();
    }
}
