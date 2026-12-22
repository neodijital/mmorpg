// Sunucuyla tek bir TCP bağlantısı. Unity'den bağımsız saf C#.
// Kablo formatı: [4 bayt uzunluk, big-endian][Envelope baytları] (sunucudaki netx paketiyle aynı).
//
// Okuma arka plan iş parçacığında yapılır; gelen paketler kuyruğa girer ve
// ana iş parçacığında (Unity Update) TryDequeue ile alınır.

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Google.Protobuf;
using Mmo.Net.Proto;

namespace Mmo.Net
{
    public sealed class NetConnection : IDisposable
    {
        const int MaxPacket = 1024 * 1024;

        readonly TcpClient _tcp;
        readonly NetworkStream _stream;
        readonly object _writeLock = new object();
        readonly ConcurrentQueue<Envelope> _inbox = new ConcurrentQueue<Envelope>();
        readonly ConcurrentDictionary<uint, TaskCompletionSource<Envelope>> _pending =
            new ConcurrentDictionary<uint, TaskCompletionSource<Envelope>>();
        readonly Thread _readThread;
        int _seq;
        volatile bool _closed;

        /// Bağlantı koptuysa veya kapatıldıysa true.
        public bool IsClosed => _closed;

        long _sonAlinan = Environment.TickCount64;
        /// Sunucudan en son paket geldiği an (Environment.TickCount64).
        public long SonAlinanMs => Interlocked.Read(ref _sonAlinan);

        /// Kopma nedeni (varsa).
        public Exception CloseReason { get; private set; }

        NetConnection(TcpClient tcp)
        {
            _tcp = tcp;
            _tcp.NoDelay = true;
            _stream = tcp.GetStream();
            _readThread = new Thread(ReadLoop) { IsBackground = true, Name = "NetConnection.Read" };
            _readThread.Start();
        }

        public static async Task<NetConnection> ConnectAsync(string host, int port, int timeoutMs = 5000)
        {
            var tcp = new TcpClient();
            var connect = tcp.ConnectAsync(host, port);
            if (await Task.WhenAny(connect, Task.Delay(timeoutMs)) != connect)
            {
                tcp.Close();
                throw new TimeoutException($"{host}:{port} bağlantı zaman aşımı");
            }
            await connect; // hata varsa fırlat
            return new NetConnection(tcp);
        }

        /// Yanıt beklemeden paket gönderir (hareket, sohbet, ping).
        public bool Send(Envelope env)
        {
            if (_closed) return false;
            try
            {
                byte[] body = env.ToByteArray();
                byte[] packet = new byte[4 + body.Length];
                packet[0] = (byte)(body.Length >> 24);
                packet[1] = (byte)(body.Length >> 16);
                packet[2] = (byte)(body.Length >> 8);
                packet[3] = (byte)body.Length;
                Buffer.BlockCopy(body, 0, packet, 4, body.Length);
                lock (_writeLock)
                {
                    _stream.Write(packet, 0, packet.Length);
                }
                return true;
            }
            catch (Exception e)
            {
                Close(e);
                return false;
            }
        }

        /// İstek gönderir ve aynı sıra numarasıyla gelen yanıtı bekler.
        public async Task<Envelope> RequestAsync(Envelope env, int timeoutMs = 10000)
        {
            uint seq = (uint)Interlocked.Increment(ref _seq);
            env.Seq = seq;
            var tcs = new TaskCompletionSource<Envelope>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[seq] = tcs;
            if (!Send(env))
            {
                _pending.TryRemove(seq, out _);
                throw new IOException("bağlantı kapalı", CloseReason);
            }
            var done = await Task.WhenAny(tcs.Task, Task.Delay(timeoutMs));
            _pending.TryRemove(seq, out _);
            if (done != tcs.Task) throw new TimeoutException("sunucu yanıt vermedi");
            return await tcs.Task;
        }

        /// Ana iş parçacığında çağır: sunucunun kendiliğinden gönderdiği paketleri alır.
        public bool TryDequeue(out Envelope env) => _inbox.TryDequeue(out env);

        void ReadLoop()
        {
            var header = new byte[4];
            try
            {
                while (!_closed)
                {
                    ReadExactly(header, 4);
                    int len = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
                    if (len < 0 || len > MaxPacket) throw new IOException("geçersiz paket boyu: " + len);
                    var body = new byte[len];
                    ReadExactly(body, len);
                    var env = Envelope.Parser.ParseFrom(body);
                    Interlocked.Exchange(ref _sonAlinan, Environment.TickCount64);

                    if (env.Seq != 0 && _pending.TryRemove(env.Seq, out var tcs))
                        tcs.TrySetResult(env);
                    else
                        _inbox.Enqueue(env);
                }
            }
            catch (Exception e)
            {
                Close(e);
            }
        }

        void ReadExactly(byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int n = _stream.Read(buf, off, count - off);
                if (n <= 0) throw new EndOfStreamException("sunucu bağlantıyı kapattı");
                off += n;
            }
        }

        void Close(Exception reason)
        {
            if (_closed) return;
            _closed = true;
            CloseReason = reason;
            try { _tcp.Close(); } catch { /* yoksay */ }
            foreach (var kv in _pending)
                kv.Value.TrySetException(new IOException("bağlantı koptu", reason));
            _pending.Clear();
        }

        public void Dispose() => Close(null);
    }
}
