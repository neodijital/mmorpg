// Grafik kalitesi (Menü → Ayarlar). Telefonun ısınması/pil tüketimi için asıl yük 3D çizim:
//   - Güneş gölgesi: Godot'nun varsayılanı 4 parçalı (PSSM4) gölge; sahne her karede gölge için 4 kez daha çizilir.
//   - 3D çözünürlük: telefon ekranının tam çözünürlüğü (S24 FE: 2340×1080) + MSAA.
//   - Kare hızı (FPS).
//   - Ortak toon stilinin ağır kısımları (kenar parlaklığı, palet çekme; Stil.cs) ve efekt parçacıkları (ElementFx.cs).
//   - Atmosfer (0.67.0): ağaç arası ışık huzmeleri (IsikHuzmesi.cs) Dengeli'de yarı sayıda, Yüksek'te tam, Pil'de yok;
//     glow (Stil.cs → StilOrtam) yalnız Yüksek'te. Yükseklik sisi, güneş parlaması ve renk tablosu her kademede açık
//     (son geçişte zaten yapılan hesaba eklenir, ek çizim yok).
// Arayüz (yazılar, butonlar) her zaman tam çözünürlükte çizilir; sadece 3D dünya küçültülür.

using System;
using Godot;

public static class GraphicsQuality
{
    public enum Level { PilTasarrufu = 0, Dengeli = 1, Yuksek = 2 }

    public static readonly string[] Names = { "Pil Tasarrufu", "Dengeli", "Yüksek" };
    public static readonly string[] Notes =
    {
        "30 FPS · gölge yok · 3D çözünürlük %67 · sade efekt. En serin ve en az pil.",
        "60 FPS · basit gölge · 3D çözünürlük %80. Önerilen.",
        "60 FPS · ayrıntılı gölge · tam çözünürlük. Telefon daha çok ısınır.",
    };

    /// StilOrtam güneşi kurunca buraya bırakır; ayar değişince gölgesi buradan güncellenir.
    public static DirectionalLight3D Sun;

    public static Level Current => (Level)Mathf.Clamp(Settings.GraphicsLevel, 0, 2);

    /// En son uygulanan kademe (görsel ölçüm ayar dosyasına yazmadan kademe dener; yakın çimen buna bakar).
    public static Level Applied { get; private set; } = (Level)(-1);

    public static void Set(Level level)
    {
        Settings.GraphicsLevel = (int)level;
        Apply();
    }

    public static void Apply() => Apply(Current);

    /// Kademeyi ayar dosyasına yazmadan uygular (görsel ölçüm --gorsel-olcum kademeleri böyle dener).
    public static void Apply(Level q)
    {
        Applied = q;
        Engine.MaxFps = q == Level.PilTasarrufu ? 30 : 60;

        if (Engine.GetMainLoop() is SceneTree tree && tree.Root != null)
        {
            var vp = tree.Root;
            vp.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
            vp.Scaling3DScale = q switch { Level.PilTasarrufu => 0.67f, Level.Dengeli => 0.8f, _ => 1f };
            vp.Msaa3D = q == Level.PilTasarrufu ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X;
        }

        RenderingServer.DirectionalShadowAtlasSetSize(q == Level.Yuksek ? 4096 : 2048, true);
        // Ortak toon gölgelendiricide kenar parlaklığı ve palet çekme (Stil.cs) düşük ayarda kapalı.
        Stil.KaliteUygula(q == Level.PilTasarrufu);
        IsikHuzmesi.KaliteUygula(q);
        StilOrtam.GlowUygula(q == Level.Yuksek);
        // Zemin normal haritaları (Doga/zemin, ada, sehir.gdshader) yalnız Yüksek'te ve kameraya yakın zeminde okunur.
        RenderingServer.GlobalShaderParameterSet("zemin_normal", q == Level.Yuksek ? 1f : 0f);
        ApplySun(q);
    }

    public static void ApplySun() => ApplySun(Current);

    static void ApplySun(Level q)
    {
        if (Sun == null || !GodotObject.IsInstanceValid(Sun)) return;
        Sun.ShadowEnabled = q != Level.PilTasarrufu;
        Sun.DirectionalShadowMode = q == Level.Yuksek
            ? DirectionalLight3D.ShadowMode.Parallel4Splits
            : DirectionalLight3D.ShadowMode.Parallel2Splits;
        Sun.DirectionalShadowMaxDistance = q == Level.Yuksek ? 60f : 45f;
    }
}
