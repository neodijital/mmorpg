// Yeni APK'yı indirir. Godot'dan bağımsız saf C#; arka plan iş parçacığında çalışır (UpdateChecker.cs başlatır).
//
// Küçük güncelleme: sunucu yeni APK'nın dökümünü verir (server/internal/login/fark.go). Kurulu APK'da aynısı olan
// dosyalar oradan kopyalanır, yalnız değişenler iner; sonuç yeni APK'nın bayt bayt aynısıdır (SHA-256 ile bakılır).
// Kurulu APK okunamaz ya da sunucu döküm vermezse dosyanın tamamı iner.
//
// Dosya hep baştan sona sırayla yazılır, yani yarım .part yeni APK'nın geçerli bir başıdır: bağlantı kopsa da uygulama
// kapansa da kalan yerden sürer.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Mmo.Net
{
    public sealed class ApkIndir
    {
        const int Tampon = 256 * 1024;
        const int BaglantiMs = 8000, OkumaMs = 20000;
        /// Hiç ilerlemeden art arda bu kadar deneme başarısız olursa vazgeçilir (oyuncu "Tekrar"a basınca kalan yerden sürer).
        const int EnCokDeneme = 8;
        /// Araları bundan kısa olan indirilecek parçalar tek istekte alınır.
        const long BirlesmeBoslugu = 64 * 1024;

        /// Dosyanın bir parçası: Kaynak 0 ağdan, 1 kurulu APK'dan (Yer oradaki konumu), 2 dökümün içinden.
        readonly struct Parca
        {
            public readonly long Bas, Son, Yer;
            public readonly int Kaynak;
            public Parca(long bas, long son, int kaynak, long yer) { Bas = bas; Son = son; Kaynak = kaynak; Yer = yer; }
        }

        readonly string _host, _yol, _farkYol, _eskiApk;
        readonly int _port;
        readonly long _boyut;
        List<Parca> _plan;
        byte[] _iskelet, _sha;
        long _inen;
        volatile bool _dur;

        /// Ağdan indirilecek toplam (küçük güncellemede dosyanın boyundan çok az).
        public long Toplam { get; private set; }
        /// Şimdiye kadar inen (önceki denemelerde inenler dahil).
        public long Inen => Interlocked.Read(ref _inen);
        /// Yalnız değişenler mi iniyor.
        public bool Kucuk { get; private set; }

        /// yol: "/indir/<dosya>". eskiApk: kurulu APK'nın yolu (bilinmiyorsa null).
        public ApkIndir(string host, int port, string yol, long boyut, string eskiApk)
        {
            _host = host;
            _port = port;
            _yol = yol;
            _farkYol = "/fark/" + yol.Substring(yol.LastIndexOf('/') + 1);
            _boyut = boyut;
            _eskiApk = eskiApk;
            TamPlan();
        }

        public void Dur() => _dur = true;

        void TamPlan()
        {
            _plan = new List<Parca> { new Parca(0, _boyut, 0, 0) };
            Toplam = _boyut;
            Kucuk = false;
        }

        /// Dökümü alıp ne kadar ineceğini hesaplar. Olmazsa hata vermez, dosyanın tamamı inecek demektir.
        public void Hazirla()
        {
            Dictionary<(uint, int, long), long> eski = null;
            try { if (!string.IsNullOrEmpty(_eskiApk)) eski = KuruluDosyalar(_eskiApk); }
            catch (Exception e) { Hata = "kurulu APK okunamadı: " + e.Message; }
            try
            {
                using var sikisik = new MemoryStream();
                Istek(_farkYol, 0, -1, 60000, (b, n) => sikisik.Write(b, 0, n));
                sikisik.Position = 0;
                using var acik = new MemoryStream();
                using (var gz = new GZipStream(sikisik, CompressionMode.Decompress)) gz.CopyTo(acik);
                PlanKur(acik.ToArray(), eski);
            }
            catch (Exception e)
            {
                Hata = "küçük güncelleme olmadı: " + e.Message;
                TamPlan();
            }
        }

        /// Son sorunun yazısı (günlük için).
        public string Hata { get; private set; }

        void PlanKur(byte[] d, Dictionary<(uint, int, long), long> eski)
        {
            if (Encoding.ASCII.GetString(d, 0, 4) != "FRK1") throw new InvalidDataException("döküm tanınmadı");
            using var r = new BinaryReader(new MemoryStream(d));
            r.BaseStream.Position = 36;
            if (r.ReadInt64() != _boyut) throw new InvalidDataException("döküm başka dosyanın");
            _sha = d.AsSpan(4, 32).ToArray();
            if (eski == null) return;   // tamamı iner, yalnız özetine bakılır
            int n = r.ReadInt32();
            var kayitlar = new List<(uint crc, int yontem, long yer, long boy)>(n);
            for (int i = 0; i < n; i++)
            {
                int ad = r.ReadUInt16();
                r.BaseStream.Position += ad;   // ad gerekmez: eşleme içerikle yapılır
                uint crc = r.ReadUInt32();
                int yontem = r.ReadUInt16();
                kayitlar.Add((crc, yontem, r.ReadInt64(), r.ReadInt64()));
            }
            _iskelet = d.AsSpan((int)r.BaseStream.Position).ToArray();

            var plan = new List<Parca>();
            long pos = 0, iskelet = 0, agdan = 0;
            foreach (var k in kayitlar)
            {
                if (k.yer > pos) { plan.Add(new Parca(pos, k.yer, 2, iskelet)); iskelet += k.yer - pos; }
                pos = k.yer + k.boy;
                if (eski.TryGetValue((k.crc, k.yontem, k.boy), out long yer)) plan.Add(new Parca(k.yer, pos, 1, yer));
                else plan.Add(new Parca(k.yer, pos, 0, 0));
            }
            if (pos < _boyut) { plan.Add(new Parca(pos, _boyut, 2, iskelet)); iskelet += _boyut - pos; }
            if (iskelet != _iskelet.Length) throw new InvalidDataException("döküm eksik");

            // Yakın duran indirilecek parçaları birleştir: yüzlerce küçük istek yerine birkaç tane.
            _plan = new List<Parca>();
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Kaynak != 0) { _plan.Add(plan[i]); continue; }
                int son = i;
                for (int j = i + 1; j < plan.Count && plan[j].Bas - plan[son].Son <= BirlesmeBoslugu; j++)
                    if (plan[j].Kaynak == 0) son = j;
                _plan.Add(new Parca(plan[i].Bas, plan[son].Son, 0, 0));
                agdan += plan[son].Son - plan[i].Bas;
                i = son;
            }
            Toplam = agdan;
            Kucuk = true;
        }

        /// Zip'teki dosyalar: (crc, sıkıştırma, sıkışık boy) → verinin yeri.
        static Dictionary<(uint, int, long), long> KuruluDosyalar(string apk)
        {
            using var f = new FileStream(apk, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 64 * 1024);
            using var r = new BinaryReader(f);
            // Dizinin sonu: son 64 KB + 22 bayt içinde "PK\5\6".
            int kuyruk = (int)Math.Min(f.Length, 65536 + 22);
            f.Position = f.Length - kuyruk;
            var b = r.ReadBytes(kuyruk);
            int e = b.Length - 22;
            while (e >= 0 && BitConverter.ToUInt32(b, e) != 0x06054b50) e--;
            if (e < 0) throw new InvalidDataException("zip dizini yok");
            int sayi = BitConverter.ToUInt16(b, e + 10);
            f.Position = BitConverter.ToUInt32(b, e + 16);
            var dizin = r.ReadBytes((int)BitConverter.ToUInt32(b, e + 12));
            var sonuc = new Dictionary<(uint, int, long), long>(sayi);
            for (int i = 0, p = 0; i < sayi; i++)
            {
                if (BitConverter.ToUInt32(dizin, p) != 0x02014b50) throw new InvalidDataException("zip dizini bozuk");
                int yontem = BitConverter.ToUInt16(dizin, p + 10);
                uint crc = BitConverter.ToUInt32(dizin, p + 16);
                long boy = BitConverter.ToUInt32(dizin, p + 20);
                long yerel = BitConverter.ToUInt32(dizin, p + 42);
                p += 46 + BitConverter.ToUInt16(dizin, p + 28) + BitConverter.ToUInt16(dizin, p + 30) + BitConverter.ToUInt16(dizin, p + 32);
                if (boy == 0) continue;
                f.Position = yerel + 26;
                int ad = r.ReadUInt16(), ek = r.ReadUInt16();
                sonuc[(crc, yontem, boy)] = yerel + 30 + ad + ek;
            }
            return sonuc;
        }

        /// Dosyayı hedefe indirir (önce hedef.part). Yarım .part varsa kaldığı yerden sürer. Olmazsa hata fırlatır.
        public void Indir(string hedef)
        {
            string part = hedef + ".part";
            try
            {
                Yaz(part);
                Denetle(part);
            }
            catch (InvalidDataException e)
            {
                // Dosya tutmadı (bozuk yarım dosya ya da kurulu APK): bir kez baştan, tamamını indir.
                Hata = e.Message;
                File.Delete(part);
                TamPlan();
                Yaz(part);
                Denetle(part);
            }
            File.Move(part, hedef, true);
        }

        void Yaz(string part)
        {
            using var cikti = new FileStream(part, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read, Tampon);
            if (cikti.Length > _boyut) cikti.SetLength(0);
            cikti.Position = cikti.Length;
            long onceden = 0;
            foreach (var p in _plan)
                if (p.Kaynak == 0) onceden += Math.Clamp(cikti.Length - p.Bas, 0, p.Son - p.Bas);
            Interlocked.Exchange(ref _inen, onceden);

            using var eski = Kucuk ? new FileStream(_eskiApk, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1) : null;
            var tampon = new byte[Tampon];
            foreach (var p in _plan)
            {
                if (cikti.Position >= p.Son) continue;
                long atla = cikti.Position - p.Bas;
                if (p.Kaynak == 2) cikti.Write(_iskelet, (int)(p.Yer + atla), (int)(p.Son - p.Bas - atla));
                else if (p.Kaynak == 1)
                {
                    eski.Position = p.Yer + atla;
                    for (long kalan = p.Son - cikti.Position; kalan > 0;)
                    {
                        if (_dur) throw new OperationCanceledException();
                        int n = eski.Read(tampon, 0, (int)Math.Min(kalan, tampon.Length));
                        if (n <= 0) throw new InvalidDataException("kurulu APK kısa çıktı");
                        cikti.Write(tampon, 0, n);
                        kalan -= n;
                    }
                }
                else AgdanAl(p, cikti);
            }
            cikti.Flush(true);
        }

        void AgdanAl(Parca p, FileStream cikti)
        {
            int deneme = 0;
            while (cikti.Position < p.Son)
            {
                long once = cikti.Position;
                try
                {
                    Istek(_yol, cikti.Position, p.Son - 1, OkumaMs, (b, n) =>
                    {
                        cikti.Write(b, 0, n);
                        Interlocked.Add(ref _inen, n);
                    });
                }
                catch (Exception e) when ((e is IOException or SocketException or TimeoutException) && !YerKalmadi(e))
                {
                    Hata = e.Message;
                    if (cikti.Position > once) deneme = 0;
                    if (++deneme >= EnCokDeneme) throw;
                    Thread.Sleep(Math.Min(1000 * deneme, 5000));
                }
            }
        }

        /// Telefonun depolaması dolu mu (ENOSPC 28, kota EDQUOT 122)? İnternet hatasıyla karışmasın: beklemek işe yaramaz.
        public static bool YerKalmadi(Exception e) =>
            e is IOException && (e.HResult is 28 or 122 || e.Message.Contains("No space left", StringComparison.OrdinalIgnoreCase));

        void Denetle(string part)
        {
            using var f = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read, Tampon);
            if (f.Length != _boyut) throw new InvalidDataException($"dosya eksik ({f.Length}/{_boyut})");
            if (_sha == null) return;
            using var sha = SHA256.Create();
            if (!sha.ComputeHash(f).AsSpan().SequenceEqual(_sha)) throw new InvalidDataException("dosyanın özeti tutmadı");
        }

        /// HTTP GET; bas..son (dahil) aralığı, son -1 ise dosyanın tamamı. Gelen baytlar sırayla "al"a verilir.
        /// Oyunun kullandığı düz TCP soketiyle: .NET'in HttpClient'ı Android'de ek kütüphane ister.
        void Istek(string yol, long bas, long son, int okumaMs, Action<byte[], int> al)
        {
            using var tcp = new TcpClient();
            var baglan = tcp.ConnectAsync(_host, _port);
            if (System.Threading.Tasks.Task.WaitAny(new[] { baglan }, BaglantiMs) != 0) throw new TimeoutException("bağlantı zaman aşımı");
            baglan.GetAwaiter().GetResult();   // hata varsa fırlat
            tcp.ReceiveTimeout = okumaMs;
            tcp.SendTimeout = BaglantiMs;
            using var s = new BufferedStream(tcp.GetStream(), 64 * 1024);
            string aralik = son >= 0 ? $"Range: bytes={bas}-{son}\r\n" : "";
            var istek = Encoding.ASCII.GetBytes($"GET {yol} HTTP/1.1\r\nHost: {_host}:{_port}\r\n{aralik}Connection: close\r\n\r\n");
            s.Write(istek, 0, istek.Length);
            s.Flush();

            string Satir()
            {
                var sb = new StringBuilder();
                for (int c; (c = s.ReadByte()) != '\n';)
                {
                    if (c < 0 || sb.Length > 4096) throw new IOException("yanıt yarıda kesildi");
                    if (c != '\r') sb.Append((char)c);
                }
                return sb.ToString();
            }
            var ilk = Satir().Split(' ');
            int kod = ilk.Length > 1 && int.TryParse(ilk[1], out int k) ? k : 0;
            long boy = -1;
            for (string h; (h = Satir()) != "";)
                if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) boy = long.Parse(h.Substring(15).Trim());
            if (kod != (son >= 0 ? 206 : 200)) throw new InvalidOperationException("sunucu yanıtı " + kod);
            if (boy < 0 || son >= 0 && boy != son - bas + 1) throw new InvalidOperationException("sunucu yanlış boyda gönderdi");

            var tampon = new byte[64 * 1024];
            while (boy > 0)
            {
                if (_dur) throw new OperationCanceledException();
                int n = s.Read(tampon, 0, (int)Math.Min(boy, tampon.Length));
                if (n <= 0) throw new IOException("bağlantı koptu");
                al(tampon, n);
                boy -= n;
            }
        }
    }
}
