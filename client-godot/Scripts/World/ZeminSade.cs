using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// Ekran kartı ağır zemin gölgelendiricisini çizemeyen telefonlar için sade zemin: aynı .gdshader dosyası ZEMIN_SADE
/// tanımıyla derlenir; kabartma dokuları (beş doku daha az), su yansıması ve lav plakaları çıkar, renk ve maskeler aynı kalır.
/// Oppo Reno 3 Pro'da (CPH2009, Snapdragon 765G, Adreno 620) gölgeli kademelerde (Orta, Yüksek) yakın zemin hiç çizilmiyordu (24.12.2026, Yavuz);
/// aynı telefonda yalnız renk dokularını okuyan Doga/zemin_uzak.gdshader sorunsuzdu; sade zemin onunla aynı yapıdadır (aynı altı doku,
/// aynı render_mode).
public static class ZeminSade
{
    static readonly string[] Kartlar = { "PowerVR", "Adreno (TM) 620" };
    static readonly string[] Modeller = { "CPH2009", "PCRM00", "PCRT00", "CPH2035", "CPH2036", "CPH2037" };   // Oppo Reno 3 Pro (Snapdragon'lular ve P95'liler)
    static readonly Dictionary<string, Shader> _yuklu = new();
    static bool? _acik;

    /// --sade-zemin: her cihazda sade zemin (görüntü denemesi).
    public static bool Acik => _acik ??= OS.GetCmdlineUserArgs().Contains("--sade-zemin")
        || Kartlar.Any(k => (RenderingServer.GetVideoAdapterName() ?? "").Contains(k, StringComparison.OrdinalIgnoreCase))
        || Modeller.Any(m => (OS.GetModelName() ?? "").Contains(m, StringComparison.OrdinalIgnoreCase));

    /// Zemin gölgelendiricisi; gerekiyorsa sade hali. Aynı yol hep aynı nesneyi verir.
    public static Shader Yukle(string yol)
    {
        if (_yuklu.TryGetValue(yol, out var hazir)) return hazir;
        var sh = GD.Load<Shader>(yol);
        if (sh != null && Acik)
        {
            // Tanım render_mode satırının ardına: ilk satır shader_type kalmalı.
            string kod = sh.Code;
            if (yol == "res://Doga/zemin.gdshader") kod = kod.Replace("diffuse_lambert, specular_schlick_ggx;", "diffuse_lambert, specular_disabled;");
            int i = kod.IndexOf(';', kod.IndexOf("\nrender_mode", StringComparison.Ordinal)) + 1;
            sh = new Shader { Code = kod.Insert(i, "\n#define ZEMIN_SADE\n") };
            GD.Print("[ZEMIN] sade: ", yol);
        }
        return _yuklu[yol] = sh;
    }
}
