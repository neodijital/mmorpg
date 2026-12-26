// Arazi: haritaların yüksekliği (tepeler, dağlar, yaylalar/uçurumlar) ve yürünemeyen yerler.
//
// Sunucu her haritanın arazi tarifini (MapDef.Terrain) gönderir; buradaki hesap sunucudakiyle
// (server/internal/terrain/terrain.go) BİREBİR aynıdır: aynı gürültü, aynı sabitler, aynı sıra, double hesap.
// Birini değiştirirsen ötekini de aynen değiştir.
// Doğrulama: oyun sunucusu "-check-data" ile her haritanın parmak izini yazar; istemci günlüğündeki
// "[Arazi] harita N: ... parmak izi" satırı aynı olmalı (formül değişince terrain_test.go da bozulur).
//
// Telefon için: hesap arka planda (Task) yapılır; hazır olmayan haritada yükseklik 0, her yer yürünür sayılır
// (sunucu yine denetler). Görüntü 4 m'lik ızgaradan, 128 m'lik parçalar halinde çizilir (uzaktakiler çizilmez).

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public sealed partial class TerrainMap
{
    public const double CellSize = 2.0;
    public const double DefMaxSlope = 1.0;
    public const float MeshStep = 4f;     // görüntü ızgarası (m)
    public const float Skirt = 64f;       // haritanın dışına taşan kenar (boşluk görünmesin)

    public readonly int MapId;
    public readonly float OffX;
    readonly TerrainDef _d;
    public float Size => _d.Size;

    // Görüntü ızgarası: (-Skirt..Size+Skirt), MeshStep aralıklı.
    public int MeshN;           // bir kenardaki köşe sayısı
    public float[] MeshH;
    // Yürünebilirlik: CellSize'lık kareler.
    public int N;
    bool[] _blocked;

    public TerrainMap(int mapId, float offX, TerrainDef d)
    {
        MapId = mapId;
        OffX = offX;
        _d = d;
        if (!string.IsNullOrEmpty(d.Heightmap)) LoadHeightmap(d.Heightmap, d.HeightmapCrc);
    }

    // ------------------------------------------------------------ hazır yükseklik haritası (Go: heightmap.go)
    // Meshy adası gibi modelden çıkarılmış .ada dosyası (tools/meshy/ada_kur.py). Sunucudakiyle AYNI dosya
    // res://Harita/ altında durur; CRC uyuşmazsa uyarı yazılır ve düz zemine dönülür.

    int _hmN;
    ushort[] _hmRaw;
    byte[] _hmMask;
    public string HeightmapName { get; private set; }
    /// Hazır modelli harita (Meshy adası: zemin modelin kendisi, Island.cs). Yontulan arazi (Yontu) bunlardan değildir.
    public bool HasHeightmap => _hmRaw != null && !Yontu;
    /// Elle yontulan arazi (ADA2, tools/meshy/arazi_yontu.py; Kızıl Kanyon ve Kül Dağları): yüksekliği dosyadan gelir ama
    /// öbür haritalar gibi kendi ızgarasından çizilir. Yolları, sıvısı ve zemin tonu da dosyadadır (Yontu.cs).
    public bool Yontu { get; private set; }
    byte[] _yol, _ton;                 // (N+1)²: yola uzaklık (0,125 m), zemin tonu (0..255)
    const int MaskeEngel = 1, MaskeSivi = 2 | 4;
    public const float YolMenzil = 32f; // yola uzaklık bundan sonra hep bu

    void LoadHeightmap(string name, uint crc)
    {
        var path = "res://Harita/" + name;
        var b = Godot.FileAccess.GetFileAsBytes(path);
        if (b == null || b.Length < 12 || b[0] != 'A' || b[1] != 'D' || b[2] != 'A' || (b[3] != '1' && b[3] != '2'))
        {
            GD.PrintErr($"[Arazi] {path} yok ya da bozuk: uygulamayı güncelle");
            return;
        }
        if (Crc32(b) != crc)
        {
            GD.PrintErr($"[Arazi] {path} sunucudakiyle aynı değil (CRC): uygulamayı güncelle");
            return;
        }
        int n = (int)BitConverter.ToUInt32(b, 4), v = n + 1;
        bool yontu = b[3] == '2';
        int son = 12 + v * v * 2 + n * n;
        if (BitConverter.ToSingle(b, 8) != (float)CellSize || b.Length != son + (yontu ? 2 * v * v : 0)) return;
        var raw = new ushort[v * v];
        for (int i = 0; i < raw.Length; i++) raw[i] = BitConverter.ToUInt16(b, 12 + i * 2);
        var mask = new byte[n * n];
        Array.Copy(b, 12 + v * v * 2, mask, 0, mask.Length);
        _hmN = n;
        _hmRaw = raw;
        _hmMask = mask;
        HeightmapName = name;
        if (!yontu) return;
        _yol = b[son..(son + v * v)];
        _ton = b[(son + v * v)..];
        Yontu = true;
    }

    static uint[] _crcTable;
    static uint Crc32(byte[] data)
    {
        if (_crcTable == null)
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[i] = c;
            }
            _crcTable = t;
        }
        uint crc = 0xFFFFFFFFu;
        foreach (var x in data) crc = _crcTable[(crc ^ x) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    double HmAt(int i, int j) => (double)_hmRaw[j * (_hmN + 1) + i] / 50.0 - 200.0;

    float Katman(byte[] k, float x, float z)
    {
        float gx = Mathf.Clamp(x / (float)CellSize, 0, _hmN - 0.001f), gz = Mathf.Clamp(z / (float)CellSize, 0, _hmN - 0.001f);
        int i = (int)gx, j = (int)gz, v = _hmN + 1;
        float fx = gx - i, fz = gz - j;
        return Mathf.Lerp(Mathf.Lerp(k[j * v + i], k[j * v + i + 1], fx), Mathf.Lerp(k[(j + 1) * v + i], k[(j + 1) * v + i + 1], fx), fz);
    }

    /// Yontulan arazide en yakın yolun ekseni (m, en çok YolMenzil); öbürlerinde YolMenzil.
    public float YolUzakligi(float x, float z) => _yol == null ? YolMenzil : Katman(_yol, x, z) * 0.125f;

    /// Yontulan arazide zemin tonu (0..1): Kızıl Kanyon'da nehir kıyısının yeşili, Kül Dağları'nda lav kıyısının yanığı.
    public float ZeminTonu(float x, float z) => _ton == null ? 0f : Katman(_ton, x, z) / 255f;

    /// Yontulan arazide bu nokta nehrin ya da lavın içinde mi.
    public bool Sivi(float x, float z)
    {
        if (!Yontu || x < 0 || z < 0) return false;
        int i = (int)(x / (float)CellSize), j = (int)(z / (float)CellSize);
        return i < _hmN && j < _hmN && (_hmMask[j * _hmN + i] & MaskeSivi) != 0;
    }

    double HmHeight(double x, double z)
    {
        double gx = x / CellSize, gz = z / CellSize;
        int i = (int)Math.Floor(gx), j = (int)Math.Floor(gz);
        if (i < 0) i = 0;
        else if (i > _hmN - 1) i = _hmN - 1;
        if (j < 0) j = 0;
        else if (j > _hmN - 1) j = _hmN - 1;
        double fx = gx - i, fz = gz - j;
        double a = HmAt(i, j), b = HmAt(i + 1, j);
        double c = HmAt(i, j + 1), d = HmAt(i + 1, j + 1);
        double ab = a + (b - a) * fx;
        double cd = c + (d - c) * fx;
        return ab + (cd - ab) * fz;
    }

    // ------------------------------------------------------------ hesap (Go ile aynı)

    static double Hash(int ix, int iz, uint seed)
    {
        unchecked
        {
            uint h = (uint)ix * 374761393u + (uint)iz * 668265263u + seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (double)(h & 0xFFFFFF) / 16777216.0;
        }
    }

    static double Noise(double x, double z, uint seed)
    {
        double fx = Math.Floor(x), fz = Math.Floor(z);
        int ix = (int)fx, iz = (int)fz;
        double tx = x - fx, tz = z - fz;
        double ux = tx * tx * (3 - 2 * tx);
        double uz = tz * tz * (3 - 2 * tz);
        double a = Hash(ix, iz, seed);
        double b = Hash(ix + 1, iz, seed);
        double c = Hash(ix, iz + 1, seed);
        double d = Hash(ix + 1, iz + 1, seed);
        double ab = a + (b - a) * ux;
        double cd = c + (d - c) * ux;
        return ab + (cd - ab) * uz;
    }

    static double Fbm(double x, double z, uint seed, int oct)
    {
        double sum = 0, amp = 1, norm = 0;
        for (int i = 0; i < oct; i++)
        {
            unchecked { sum += amp * Noise(x, z, seed + (uint)i * 7919u); }
            norm += amp;
            amp *= 0.5;
            x *= 2.03;
            z *= 2.03;
        }
        return sum / norm;
    }

    static double Smooth(double e0, double e1, double x)
    {
        double t = (x - e0) / (e1 - e0);
        if (t < 0) t = 0;
        else if (t > 1) t = 1;
        return t * t * (3 - 2 * t);
    }

    static double SegDist(double px, double pz, double x0, double z0, double x1, double z1)
    {
        double dx = x1 - x0, dz = z1 - z0;
        double l2 = dx * dx + dz * dz;
        double t = 0;
        if (l2 > 0)
        {
            t = ((px - x0) * dx + (pz - z0) * dz) / l2;
            if (t < 0) t = 0;
            else if (t > 1) t = 1;
        }
        double ex = px - (x0 + t * dx), ez = pz - (z0 + t * dz);
        return Math.Sqrt(ex * ex + ez * ez);
    }

    /// Haritanın kendi koordinatında yükseklik (tariften, tam hesap).
    public double Height(double x, double z)
    {
        var d = _d;
        double s = d.Size;
        if (x < 0) x = 0;
        else if (x > s) x = s;
        if (z < 0) z = 0;
        else if (z > s) z = s;
        if (_hmRaw != null) return HmHeight(x, z);
        double h = (double)d.Rough * Fbm(x / 150, z / 150, d.Seed, 3);
        if (d.Mount > 0 && d.MountWidth > 0)
        {
            double e = Math.Min(Math.Min(x, z), Math.Min(s - x, s - z));
            double k = 1 - Smooth(0, d.MountWidth, e);
            if (k > 0)
            {
                double r = Fbm(x / 60, z / 60, unchecked(d.Seed + 101u), 3);
                h += (double)d.Mount * k * k * (0.45 + 1.1 * r);
            }
        }
        var fs = d.Features;
        for (int i = 0; i < fs.Count; i++)
        {
            var f = fs[i];
            double dx = x - f.X, dz = z - f.Z;
            double dist = Math.Sqrt(dx * dx + dz * dz);
            double r = f.R;
            if (dist >= r * 1.2) continue;
            double t = dist / r;
            double H = f.H;
            switch (f.Kind)
            {
                case 0:
                    if (t < 1) { double q = 1 - t * t; h += H * q * q; }
                    break;
                case 1:
                    if (t < 1)
                    {
                        double n = Fbm(x / 35, z / 35, unchecked(d.Seed + (uint)i * 31u + 7u), 2);
                        double k = 1 - t;
                        h += H * k * k * (0.5 + n);
                    }
                    break;
                case 2:
                {
                    double n = Fbm(x / 28, z / 28, unchecked(d.Seed + (uint)i * 31u + 13u), 2);
                    double rr = r * (0.85 + 0.3 * n);
                    h += H * (1 - Smooth(rr - 6, rr, dist)) * (0.92 + 0.16 * n);
                    break;
                }
                case 3:
                    if (t < 1) { double q = 1 - t * t; h -= H * q * q; }
                    break;
            }
        }
        double flat = 0;
        foreach (var f in d.Flats)
        {
            double dx = x - f.X, dz = z - f.Z;
            double v = 1 - Smooth(f.R, (double)f.R + (double)f.Blend, Math.Sqrt(dx * dx + dz * dz));
            if (v > flat) flat = v;
        }
        foreach (var r in d.Roads)
        {
            double dist = SegDist(x, z, r.X0, r.Z0, r.X1, r.Z1);
            double v = 1 - Smooth(r.W, (double)r.W + (double)r.Blend, dist);
            if (v > flat) flat = v;
        }
        return h * (1 - flat);
    }

    /// Ağır hesap (arka planda): yürünebilirlik ızgarası ve görüntü ızgarası.
    public void Compute()
    {
        var d = _d;
        int n = (int)Math.Ceiling(d.Size / CellSize);
        int v = n + 1;
        var hs = new double[v * v];
        for (int j = 0; j < v; j++)
            for (int i = 0; i < v; i++)
                hs[j * v + i] = Height(i * CellSize, j * CellSize);
        double ms = d.MaxSlope > 0 ? d.MaxSlope : DefMaxSlope;
        double lim = ms * CellSize;
        var blocked = new bool[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                double a = hs[j * v + i], b = hs[j * v + i + 1];
                double c = hs[(j + 1) * v + i], e = hs[(j + 1) * v + i + 1];
                if (Math.Abs(a - b) > lim || Math.Abs(c - e) > lim || Math.Abs(a - c) > lim || Math.Abs(b - e) > lim)
                    blocked[j * n + i] = true;
            }
        if (_hmRaw != null && _hmN == n)
            for (int k = 0; k < _hmMask.Length; k++)
                if ((_hmMask[k] & MaskeEngel) != 0) blocked[k] = true;
        foreach (var bx in d.Blocks)
        {
            int i0 = (int)Math.Floor(bx.MinX / CellSize), i1 = (int)Math.Floor(bx.MaxX / CellSize);
            int j0 = (int)Math.Floor(bx.MinZ / CellSize), j1 = (int)Math.Floor(bx.MaxZ / CellSize);
            for (int j = Math.Max(j0, 0); j <= Math.Min(j1, n - 1); j++)
                for (int i = Math.Max(i0, 0); i <= Math.Min(i1, n - 1); i++)
                    blocked[j * n + i] = true;
        }

        // Görüntü ızgarası: harita içindeki köşeler ince ızgaradan (aynı noktalar), dışı kenardan uzatılır.
        int mn = (int)Math.Round((d.Size + 2 * Skirt) / MeshStep) + 1;
        var mh = new float[mn * mn];
        int stepCells = (int)Math.Round(MeshStep / CellSize);
        int skirtCells = (int)Math.Round(Skirt / CellSize);
        for (int j = 0; j < mn; j++)
            for (int i = 0; i < mn; i++)
            {
                int fi = Math.Clamp(i * stepCells - skirtCells, 0, v - 1);
                int fj = Math.Clamp(j * stepCells - skirtCells, 0, v - 1);
                float h = (float)hs[fj * v + fi];
                // Kenarın dışı: biraz yükselsin (haritanın sonu boşluğa değil dağa baksın).
                int outI = Math.Max(0, Math.Max(skirtCells - i * stepCells, i * stepCells - skirtCells - (v - 1)));
                int outJ = Math.Max(0, Math.Max(skirtCells - j * stepCells, j * stepCells - skirtCells - (v - 1)));
                int outC = Math.Max(outI, outJ);
                if (outC > 0) h += outC * (float)CellSize * 0.6f;
                mh[j * mn + i] = h;
            }
        N = n;
        MeshN = mn;
        MeshH = mh;
        _blocked = blocked;
        if (!HasHeightmap) DagKabartma();   // yalnız görüntü, yalnız yürünmez yerde (DagBicimi.cs)
    }

    public bool Ready => _blocked != null;

    /// Sunucunun gönderdiği tarif (tepe/dağ/yayla listesi dahil).
    public TerrainDef Def => _d;

    /// Haritanın kendi koordinatında yürünebilir mi (Go'daki Walkable ile aynı).
    public bool WalkableLocal(float x, float z)
    {
        if (_blocked == null) return true;
        if (x < 0 || z < 0) return false;
        int i = (int)(x / (float)CellSize), j = (int)(z / (float)CellSize);
        if (i >= N || j >= N) return false;
        return !_blocked[j * N + i];
    }

    /// Görüntüdeki yüzeyin yüksekliği (karakterin ayağı tam üstünde dursun diye üçgenlerle aynı hesap).
    public float SurfaceLocal(float x, float z)
    {
        // Hazır yükseklik haritasında görünen yüzey modelin kendisi; 2 m'lik ızgara ona daha yakın.
        if (HasHeightmap) return (float)Height(x, z);
        if (MeshH == null) return 0f;
        float gx = (x + Skirt) / MeshStep, gz = (z + Skirt) / MeshStep;
        int i = Mathf.Clamp((int)Mathf.Floor(gx), 0, MeshN - 2), j = Mathf.Clamp((int)Mathf.Floor(gz), 0, MeshN - 2);
        float fx = Mathf.Clamp(gx - i, 0, 1), fz = Mathf.Clamp(gz - j, 0, 1);
        float a = MeshH[j * MeshN + i], b = MeshH[j * MeshN + i + 1];
        float c = MeshH[(j + 1) * MeshN + i], d = MeshH[(j + 1) * MeshN + i + 1];
        if (fx + fz <= 1f) return a + (b - a) * fx + (c - a) * fz;
        return d + (c - d) * (1f - fx) + (b - d) * (1f - fz);
    }

    /// Yüzeyin normali (yaklaşık).
    public Vector3 NormalLocal(float x, float z)
    {
        float s = MeshStep;
        float hl = SurfaceLocal(x - s, z), hr = SurfaceLocal(x + s, z);
        float hd = SurfaceLocal(x, z - s), hu = SurfaceLocal(x, z + s);
        return new Vector3(hl - hr, 2 * s, hd - hu).Normalized();
    }

    /// Parmak izi (Go'daki Fingerprint ile aynı).
    public (int blocked, double hsum) Fingerprint()
    {
        int b = 0;
        if (_blocked != null) foreach (var x in _blocked) if (x) b++;
        double hsum = 0;
        for (int j = 0; j <= 16; j++)
            for (int i = 0; i <= 16; i++)
                hsum += Height((double)i * _d.Size / 16, (double)j * _d.Size / 16);
        return (b, hsum);
    }

    // ------------------------------------------------------------ mini harita

    ImageTexture _relief;
    Texture2D _reliefTex;
    Color _reliefBase;

    /// Mini/büyük harita için gölgelendirilmiş kabartma görüntüsü (dağlar ve tepeler görünsün).
    public Texture2D Relief(Color baseColor)
    {
        // Hazır haritada üstten çekilmiş görüntü (ada_kur.py: <ad>_harita.jpg).
        if (Yontu) return _relief ??= YontuKabartma(baseColor);
        if (_hmRaw != null)
        {
            var p = "res://Harita/" + System.IO.Path.GetFileNameWithoutExtension(HeightmapName) + "_harita.jpg";
            return _reliefTex ??= ResourceLoader.Exists(p) ? ResourceLoader.Load<Texture2D>(p) : null;
        }
        if (MeshH == null) return null;
        if (_relief != null && _reliefBase == baseColor) return _relief;
        int skirt = (int)Math.Round(Skirt / MeshStep);
        int n = MeshN - 2 * skirt;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgb8);
        var light = new Vector3(-0.6f, 0.75f, -0.4f).Normalized();
        var rock = new Color(0.42f, 0.40f, 0.38f);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int gi = i + skirt, gj = j + skirt;
                float h = MeshH[gj * MeshN + gi];
                float hl = MeshH[gj * MeshN + Math.Max(gi - 1, 0)], hr = MeshH[gj * MeshN + Math.Min(gi + 1, MeshN - 1)];
                float hd = MeshH[Math.Max(gj - 1, 0) * MeshN + gi], hu = MeshH[Math.Min(gj + 1, MeshN - 1) * MeshN + gi];
                var nrm = new Vector3(hl - hr, 2 * MeshStep, hd - hu).Normalized();
                float shade = Mathf.Clamp(0.35f + 0.9f * nrm.Dot(light), 0.25f, 1.25f);
                var c = baseColor.Lerp(rock, Mathf.Clamp((h - 14f) / 30f, 0f, 0.85f));
                if (!WalkableLocal(i * MeshStep + 1f, j * MeshStep + 1f)) c = c.Lerp(rock.Darkened(0.2f), 0.5f);
                img.SetPixel(i, j, new Color(c.R * shade, c.G * shade, c.B * shade));
            }
        _relief = ImageTexture.CreateFromImage(img);
        _reliefBase = baseColor;
        return _relief;
    }

    /// Yontulan arazinin haritası: gölgeli kabartma, yürünmez kayalar koyu, yollar açık, nehir / lav kendi renginde.
    ImageTexture YontuKabartma(Color taban)
    {
        int n = _hmN;
        var px = new byte[n * n * 3];
        var isik = new Vector3(-0.6f, 0.75f, -0.4f).Normalized();
        var kaya = taban.Darkened(0.45f);
        var yol = taban.Lerp(new Color(0.93f, 0.84f, 0.66f), 0.72f);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float hl = (float)HmAt(Math.Max(i - 1, 0), j), hr = (float)HmAt(i + 1, j), hd = (float)HmAt(i, Math.Max(j - 1, 0)), hu = (float)HmAt(i, j + 1);
                float g = Mathf.Clamp(0.30f + 0.95f * new Vector3(hl - hr, 4f, hd - hu).Normalized().Dot(isik), 0.28f, 1.25f);
                int m = _hmMask[j * n + i], v = j * (n + 1) + i;
                Color c;
                if ((m & 2) != 0) { c = new Color(1f, 0.42f, 0.10f); g = 1f; }
                else if ((m & 4) != 0) { c = new Color(0.22f, 0.60f, 0.66f); g = 1f; }
                else if (_yol[v] < 26) { c = yol; g = Mathf.Lerp(g, 1f, 0.6f); }
                else c = (m & 1) != 0 ? kaya : taban.Lightened(0.10f);
                int k = (j * n + i) * 3;
                px[k] = (byte)(Mathf.Clamp(c.R * g, 0f, 1f) * 255f);
                px[k + 1] = (byte)(Mathf.Clamp(c.G * g, 0f, 1f) * 255f);
                px[k + 2] = (byte)(Mathf.Clamp(c.B * g, 0f, 1f) * 255f);
            }
        return ImageTexture.CreateFromImage(Image.CreateFromData(n, n, false, Image.Format.Rgb8, px));
    }

    // ------------------------------------------------------------ görüntü

    public const float ChunkSize = 128f;

    /// Zemini 128 m'lik parçalar halinde kurar (her parça ayrı çizim; uzaktakiler görünmez).
    /// zBas/zSon verilirse yalnız o şerit (haritanın kendi z'si, MeshStep'in katına yuvarlanır) kurulur: Jungle'ın
    /// aşamaları ayrı malzemeyle çizilir (JungleDekor.cs); komşu şeritler aynı satırda buluşur.
    public void BuildMeshes(Node3D parent, Material mat, float zBas = float.MinValue, float zSon = float.MaxValue)
    {
        int quadsPerChunk = (int)(ChunkSize / MeshStep);
        int quads = MeshN - 1;
        int Satir(float z) => (int)Math.Clamp(Math.Round((z + (double)Skirt) / MeshStep), 0, quads);
        int j0 = Satir(zBas), j1 = Satir(zSon);
        var uzakMat = UzakMalzeme(mat);
        for (int cj = j0; cj < j1; cj += quadsPerChunk)
            for (int ci = 0; ci < quads; ci += quadsPerChunk)
            {
                int qi = Math.Min(quadsPerChunk, quads - ci), qj = Math.Min(quadsPerChunk, j1 - cj);
                void Ekle(string ad, int adim, float bas, float son, Material m)
                {
                    var mesh = ParcaOrgusu(ci, cj, qi, qj, adim);
                    mesh.SurfaceSetMaterial(0, m);
                    parent.AddChild(new MeshInstance3D
                    {
                        Name = $"{ad}_{ci}_{cj}",
                        Mesh = mesh,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                        VisibilityRangeBegin = bas,
                        VisibilityRangeEnd = son,
                    });
                }
                // Yakında tam ızgara; uzakta dörtte bir üçgenli sade örgü, haritanın öbür ucuna kadar: dağlar yarısından
                // kesik durmasın (eskiden 520 m'den ötesi hiç çizilmiyordu).
                if (qi % UzakAdim != 0 || qj % UzakAdim != 0) { Ekle("Zemin", 1, 0f, 0f, mat); continue; }
                Ekle("Zemin", 1, 0f, UzakBaslangic, mat);
                Ekle("ZeminUzak", UzakAdim, UzakBaslangic, 0f, uzakMat);
            }
    }

    /// Zemin malzemesinin uzak parçalar için ucuz gölgelendiricili kopyası (Doga/zemin_uzak.gdshader).
    static Material UzakMalzeme(Material mat)
    {
        if (mat is not ShaderMaterial sm || sm.Shader != ZeminSade.Yukle("res://Doga/zemin.gdshader")) return mat;
        var u = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/zemin_uzak.gdshader") };
        foreach (var d in u.Shader.GetShaderUniformList())
        {
            var ad = d.AsGodotDictionary()["name"].AsString();
            var v = sm.GetShaderParameter(ad);
            if (v.VariantType != Variant.Type.Nil) u.SetShaderParameter(ad, v);
        }
        return u;
    }

    const float UzakBaslangic = 300f;   // parçanın ortası bundan uzaktaysa sade örgü
    const int UzakAdim = 2;             // sade örgünün ızgara adımı (MeshStep katı)

    /// Izgaranın (ci, cj) köşesinden başlayan qi × qj karelik parçası; adim: kaç karede bir köşe.
    ArrayMesh ParcaOrgusu(int ci, int cj, int qi, int qj, int adim)
    {
        qi /= adim;
        qj /= adim;
        int vw = qi + 1, vh = qj + 1;
        var verts = new Vector3[vw * vh];
        var norms = new Vector3[vw * vh];
        var renk = new Color[vw * vh];   // r: oyukluk (DagBicimi.cs)
        for (int j = 0; j < vh; j++)
            for (int i = 0; i < vw; i++)
            {
                int gi = ci + i * adim, gj = cj + j * adim;
                float x = gi * MeshStep - Skirt, z = gj * MeshStep - Skirt;
                verts[j * vw + i] = new Vector3(OffX + x, MeshH[gj * MeshN + gi], z);
                float hl = MeshH[gj * MeshN + Math.Max(gi - 1, 0)], hr = MeshH[gj * MeshN + Math.Min(gi + 1, MeshN - 1)];
                float hd = MeshH[Math.Max(gj - 1, 0) * MeshN + gi], hu = MeshH[Math.Min(gj + 1, MeshN - 1) * MeshN + gi];
                norms[j * vw + i] = new Vector3(hl - hr, 2 * MeshStep, hd - hu).Normalized();
                // g: yola uzaklık (YolMenzil'e bölünmüş), b: zemin tonu; yalnız yontulan arazide okunur (Yontu.cs).
                renk[j * vw + i] = Yontu ? new Color(Oyuk(gi, gj), YolUzakligi(x, z) / YolMenzil, ZeminTonu(x, z)) : new Color(Oyuk(gi, gj), 1f, 1f);
            }
        var idx = new int[qi * qj * 6];
        int k = 0;
        for (int j = 0; j < qj; j++)
            for (int i = 0; i < qi; i++)
            {
                int a = j * vw + i, b = a + 1, c = a + vw, d = c + 1;
                // SurfaceLocal ile aynı bölme: (a, b, c) ve (b, d, c). Godot'da ön yüz saat yönünde.
                idx[k++] = a; idx[k++] = b; idx[k++] = c;
                idx[k++] = b; idx[k++] = d; idx[k++] = c;
            }
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = verts;
        arr[(int)Mesh.ArrayType.Normal] = norms;
        arr[(int)Mesh.ArrayType.Color] = renk;
        arr[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        return mesh;
    }
}

/// Bütün haritaların arazisi (dünya koordinatıyla erişim).
public static class Terrain
{
    static readonly List<TerrainMap> _maps = new List<TerrainMap>();
    static readonly ConcurrentQueue<TerrainMap> _done = new ConcurrentQueue<TerrainMap>();
    static readonly HashSet<int> _started = new HashSet<int>();

    static int _calisan;

    /// Arka planda hesaplanan arazi var mı (WorldBuilder sıradakini bitince başlatır).
    public static bool Mesgul => System.Threading.Volatile.Read(ref _calisan) > 0;

    /// Haritanın arazisini arka planda hesaplamaya başlar (bir kez). Zaten başlamışsa ya da arazisi yoksa false.
    public static bool Start(MapDef m)
    {
        if (m.Terrain == null || m.Terrain.Size <= 0 || !_started.Add(m.Id)) return false;
        var t = new TerrainMap(m.Id, m.Min.X, m.Terrain);
        int nesil = _nesil;
        System.Threading.Interlocked.Increment(ref _calisan);
        Task.Run(() =>
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                t.Compute();
                var (fb, fh) = t.Fingerprint();
                GD.Print($"[Arazi] harita {t.MapId}: {sw.ElapsedMilliseconds} ms, parmak izi {fb} {fh:F6}");
                if (nesil == _nesil) _done.Enqueue(t);   // bu arada Sifirla çağrıldıysa eski veri
            }
            catch (Exception e) { GD.PrintErr($"[Arazi] harita {t.MapId}: {e}"); }
            finally { System.Threading.Interlocked.Decrement(ref _calisan); }
        });
        return true;
    }

    static volatile int _nesil;

    /// Bütün arazileri unut (giriş ekranının önbellek verisi sunucununkinden farklı çıktı: WorldBuilder.Yenile).
    public static void Sifirla()
    {
        _nesil++;
        lock (_maps) _maps.Clear();
        _started.Clear();
        while (_done.TryDequeue(out _)) { }
    }

    /// Hesabı biten haritaları devreye alır (ana iş parçacığında, her karede çağrılır).
    public static TerrainMap Poll()
    {
        if (_done.TryDequeue(out var t))
        {
            lock (_maps) _maps.Add(t);
            return t;
        }
        return null;
    }

    public static TerrainMap ForMap(int id)
    {
        foreach (var t in _maps) if (t.MapId == id) return t;
        return null;
    }

    public static TerrainMap At(float x, float z)
    {
        foreach (var t in _maps)
            if (x >= t.OffX - TerrainMap.Skirt && x <= t.OffX + t.Size + TerrainMap.Skirt) return t;
        return null;
    }

    public static float Height(float x, float z)
    {
        var t = At(x, z);
        return t != null ? t.SurfaceLocal(x - t.OffX, z) : 0f;
    }

    public static bool Walkable(float x, float z)
    {
        var t = At(x, z);
        return t == null || t.WalkableLocal(x - t.OffX, z);
    }

    /// Sunucudaki PathWalkable ile aynı: yol üstünde her metrede bakar.
    public static bool PathWalkable(float x0, float z0, float x1, float z1)
    {
        var t = At(x0, z0);
        if (t == null) return true;
        float lx0 = x0 - t.OffX, lx1 = x1 - t.OffX;
        float dx = lx1 - lx0, dz = z1 - z0;
        float l = Mathf.Sqrt(dx * dx + dz * dz);
        int steps = (int)l + 1;
        for (int s = 1; s <= steps; s++)
        {
            float k = (float)s / steps;
            if (!t.WalkableLocal(lx0 + dx * k, z0 + dz * k)) return false;
        }
        return true;
    }
}
