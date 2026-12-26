// Dağların görünen biçimi: formülün pürüzsüz konileri (Terrain.cs, sunucuyla birebir aynı) sırt, oluk ve omuz kazanır.
// Yalnız görüntü ızgarası (MeshH) değişir ve yalnız YÜRÜNEMEYEN yerde: yürünen kareye değen köşe olduğu gibi kalır, oradan
// uzaklaştıkça kabartma artar. Sunucu, yürünebilirlik, canavar yerleri ve parmak izi bundan etkilenmez; köşe ve çizim
// sayısı da aynıdır (hesap arka planda, harita başına bir kez).

using System;

public sealed partial class TerrainMap
{
    const float KabartmaBaslangic = 13f;   // yürünen yerden bu kadar uzakta (m) kabartma tam gücünde

    /// Köşenin en yakın yürünebilir yere uzaklığı (m, yaklaşık); yürünen kareye değen köşede 0.
    float[] YurunenUzakligi(int mn)
    {
        var u = new float[mn * mn];
        for (int j = 0; j < mn; j++)
            for (int i = 0; i < mn; i++)
            {
                float x = i * MeshStep - Skirt, z = j * MeshStep - Skirt;
                bool yurunur = false;
                // Köşenin değdiği dört ızgara karesi (her biri 2×2 yürünebilirlik karesi).
                for (float dz = -3f; dz <= 3f && !yurunur; dz += 2f)
                    for (float dx = -3f; dx <= 3f && !yurunur; dx += 2f)
                        yurunur = WalkableLocal(x + dx, z + dz);
                u[j * mn + i] = yurunur ? 0f : 1e6f;
            }
        const float D = MeshStep, C = MeshStep * 1.4142f;
        void Bak(int i, int j, int di, int dj, float a)
        {
            int k = i + di, l = j + dj;
            if (k < 0 || l < 0 || k >= mn || l >= mn) return;
            float v = u[l * mn + k] + a;
            if (v < u[j * mn + i]) u[j * mn + i] = v;
        }
        for (int j = 0; j < mn; j++)
            for (int i = 0; i < mn; i++) { Bak(i, j, -1, 0, D); Bak(i, j, 0, -1, D); Bak(i, j, -1, -1, C); Bak(i, j, 1, -1, C); }
        for (int j = mn - 1; j >= 0; j--)
            for (int i = mn - 1; i >= 0; i--) { Bak(i, j, 1, 0, D); Bak(i, j, 0, 1, D); Bak(i, j, 1, 1, C); Bak(i, j, -1, 1, C); }
        return u;
    }

    static double Sirt(double x, double z, uint seed) => 1 - Math.Abs(2 * Noise(x, z, seed) - 1);

    /// Dağlara sırt, oluk ve omuz verir (Compute'un sonunda; hazır modelli haritada yok).
    void DagKabartma()
    {
        int mn = MeshN;
        var uzak = YurunenUzakligi(mn);
        uint seed = unchecked(_d.Seed + 9001u);
        for (int j = 0; j < mn; j++)
            for (int i = 0; i < mn; i++)
            {
                int k = j * mn + i;
                if (uzak[k] <= 0f) continue;
                double a = Smooth(0, KabartmaBaslangic, uzak[k]);
                double x = i * MeshStep - Skirt, z = j * MeshStep - Skirt, h = MeshH[k];
                // Tek dağlar (tür 1) iğne gibi sivri koni: gövdesi dolgunlaşır, tepesi kütleşir.
                foreach (var f in _d.Features)
                {
                    if (f.Kind != 1) continue;
                    double dx = x - f.X, dz = z - f.Z, t = Math.Sqrt(dx * dx + dz * dz) / f.R;
                    if (t >= 1) continue;
                    double q = 1 - t;
                    h += f.H * a * (0.62 * q * q * t * 2.2 - 0.30 * Smooth(0.34, 0, t));
                }
                // Sırtlar bükülmüş koordinatta: ızgara gibi düz sıralanmasın.
                double bx = x + 24 * (Noise(x / 48, z / 48, seed) - 0.5), bz = z + 24 * (Noise(x / 48, z / 48, unchecked(seed + 1u)) - 0.5);
                double r = 0.48 * Sirt(bx / 44, bz / 44, unchecked(seed + 2u)) + 0.34 * Sirt(bx / 21, bz / 21, unchecked(seed + 3u))
                    + 0.18 * Sirt(x / 11, z / 11, unchecked(seed + 4u));
                double guc = Yontu ? 5 : Math.Min(24, 3 + 0.5 * Math.Max(0, h));   // yontulan masaların katmanı bozulmasın
                MeshH[k] = (float)(h + a * guc * (r - 0.60) * 2.0);
            }
    }

    /// Köşenin oyukluğu: 1 düz ya da sırt, 0'a doğru oluk dibi (zemin gölgelendiricisi kayayı orada koyulaştırır).
    float Oyuk(int i, int j)
    {
        float h = MeshH[j * MeshN + i], t = 0;
        for (int dj = -1; dj <= 1; dj++)
            for (int di = -1; di <= 1; di++)
                if (di != 0 || dj != 0) t += MeshH[Math.Clamp(j + dj, 0, MeshN - 1) * MeshN + Math.Clamp(i + di, 0, MeshN - 1)];
        return Math.Clamp(1f - (t / 8f - h) * 0.45f, 0f, 1f);
    }
}
