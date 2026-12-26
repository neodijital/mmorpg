// Yağış: hangi haritada şu an ne yağıyor. Kar yalnız mevsimde (sunucu: server/data/mevsim.yaml), yağmur ormanda ve
// bataklıkta sunucu saatinin 20 dakikalık dilimlerinde; dilimin yağmurlu olup olmadığı saatten hesaplanır, bütün oyuncular
// aynı anda ıslanır, ağdan bir şey gelmez. Yalnız görüntü ve ses:
//   parçacık HavaParcacik.cs, ışık ve karın beyazı Stil.cs (StilOrtam), karlı çimen Cimen.cs, ses Ses.cs.

using Mmo.Net;
using Mmo.Net.Proto;

public static class Hava
{
    public enum Yagis { Yok, Kar, Yagmur }

    const long Dilim = 20 * 60 * 1000;
    const int YagmurYuzde = 30;

    /// Yağmur yağabilen haritalar: Fısıldayan Orman, Sisli Bataklık.
    static bool Yagmurlu(int harita) => harita is 2 or 3;

    /// Denemeler: doluysa her haritada bu yağar.
    public static Yagis? Dev;

    public static Season Mevsim => GameDB.Mevsim;

    public static bool MevsimAcik => Mevsim is { } m && SunucuSaati.SimdiMs >= m.StartMs && SunucuSaati.SimdiMs < m.EndMs;

    public static Yagis Haritada(int harita) => Haritada(harita, SunucuSaati.SimdiMs);

    public static Yagis Haritada(int harita, long ms)
    {
        if (Dev is { } d) return d;
        // Görsel ölçümde (--gorsel-olcum) hava hep açık: önce/sonra görüntüleri karşılaştırılıyor.
        if (StilOrtam.SabitBolge != null || harita <= 0) return Yagis.Yok;
        if (MevsimAcik && Mevsim.SnowMaps.Contains(harita)) return Yagis.Kar;
        return Yagmurlu(harita) && Karma(ms / Dilim * 31 + harita) % 100 < YagmurYuzde ? Yagis.Yagmur : Yagis.Yok;
    }

    /// Bölge anahtarının (StilOrtam.Bolge: "2", "1_sehir") haritasında yağan.
    public static Yagis Bolgede(string bolge)
    {
        int alt = bolge.IndexOf('_');
        return Haritada(int.TryParse(alt < 0 ? bolge : bolge[..alt], out int h) ? h : 0);
    }

    static ulong Karma(long v)
    {
        ulong x = (ulong)v * 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        return x ^ (x >> 31);
    }
}
