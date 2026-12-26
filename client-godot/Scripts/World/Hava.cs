// Mevsim karı: hangi haritada şu an kar yağıyor (sunucu: server/data/mevsim.yaml). Yağmur, fırtına, kum ve kül
// HavaDurumu.cs'te; kar yağan haritada onlar olmaz. Yalnız görüntü ve ses:
//   parçacık HavaParcacik.cs, karın beyazı Stil.cs (StilOrtam), karlı çimen Cimen.cs.

using Mmo.Net;
using Mmo.Net.Proto;

public static class Hava
{
    public enum Yagis { Yok, Kar }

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
        return Yagis.Yok;
    }

    /// Bölge anahtarının (StilOrtam.Bolge: "2", "1_sehir") haritasında yağan.
    public static Yagis Bolgede(string bolge)
    {
        int alt = bolge.IndexOf('_');
        return Haritada(int.TryParse(alt < 0 ? bolge : bolge[..alt], out int h) ? h : 0);
    }
}
