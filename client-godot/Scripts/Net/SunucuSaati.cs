// Sunucunun saati. Davet, etkinlik, ilan gibi süreli bilgiler sunucudan "şu ana kadar geçerli" (Unix ms) diye gelir.
// Telefonun saati yanlışsa (elle ayarlanmış, birkaç dakika ileri/geri) bunlar cihaz saatiyle karşılaştırılınca davet
// penceresi hiç görünmez ya da etkinliğin geri sayımı yanlış çıkar. Fark Ping/Pong'dan ölçülür (5 sn'de bir);
// kalan süre hesapları cihaz saatini değil SunucuSaati.SimdiMs'i kullanır.

using System;

namespace Mmo.Net
{
    public static class SunucuSaati
    {
        /// Bundan büyük sapma saatin elle değiştirildiğini gösterir: ölçüm ne kadar kaba olursa olsun yeniden kurulur.
        const long KopmaMs = 2000;

        static long _fark;             // sunucu − cihaz (ms)
        static int _enIyiPing = int.MaxValue;

        /// Sunucuya göre şu an (Unix ms). İlk Pong'a kadar cihazın saati.
        public static long SimdiMs => Cihaz + _fark;

        static long Cihaz => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// Pong geldi: sunucuMs cevabın yazıldığı an, pingMs gidiş geliş süresi. Ping ne kadar kısaysa ölçüm o kadar
        /// doğrudur; daha kabası öncekini bozmaz (geri sayımlar zıplamasın).
        internal static void Olc(long sunucuMs, int pingMs)
        {
            if (sunucuMs <= 0 || pingMs < 0) return;
            long fark = sunucuMs + pingMs / 2 - Cihaz;
            if (pingMs > _enIyiPing && Math.Abs(fark - _fark) < KopmaMs + pingMs) return;
            _fark = fark;
            _enIyiPing = pingMs;
        }
    }
}
