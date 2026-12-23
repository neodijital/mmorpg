// Yol bulma: arazinin yürünebilirlik ızgarasında (Terrain.cs, 2 m'lik kareler; sunucudakiyle aynı) A* ile iki nokta arası yol.
// Otomatik yürüyüş (Gameplay/OtoYuruyus.cs) ve dokunulan hedefe yürüme (Gameplay/Dolasma.cs) kullanır: şehrin
// surları, kaya ve su çevresinden dolaşır.
// Ağır olabilir (uzun yolda yüz binlerce kare): arka planda (Task.Run) çağrılır, yalnız hazır ızgarayı okur.

using System;
using System.Collections.Generic;
using Godot;

public static class YolBul
{
    /// from'dan to'ya (dünya koordinatı: x, z) dönüş noktaları; ilk nokta başlangıçtan sonraki. Hedefin kendisi kapalıysa
    /// ya da ulaşılamıyorsa ona en çok yaklaşılan yere götürür. Hiç yol yoksa boş liste.
    public static List<Vector2> Bul(TerrainMap t, Vector2 from, Vector2 to)
    {
        var sonuc = new List<Vector2>();
        if (t == null || !t.Ready) return sonuc;
        const float C = (float)TerrainMap.CellSize;
        int n = t.N;
        bool Acik(int i, int j) => i >= 0 && j >= 0 && i < n && j < n && t.WalkableLocal((i + 0.5f) * C, (j + 0.5f) * C);
        (int, int) Kare(Vector2 p) => (Math.Clamp((int)((p.X - t.OffX) / C), 0, n - 1), Math.Clamp((int)(p.Y / C), 0, n - 1));
        Vector2 Orta(int k) => new Vector2((k % n + 0.5f) * C + t.OffX, (k / n + 0.5f) * C);

        var (si, sj) = Kare(from);
        var (hi, hj) = Kare(to);
        int bas = sj * n + si, hedef = hj * n + hi;
        if (bas == hedef) { sonuc.Add(to); return sonuc; }

        var g = new float[n * n];
        Array.Fill(g, float.MaxValue);
        var gelen = new int[n * n];
        var kapali = new bool[n * n];
        var kuyruk = new PriorityQueue<int, float>();
        // Sekiz yönlü ızgarada kalan yolun alt sınırı.
        float Kalan(int i, int j)
        {
            int dx = Math.Abs(i - hi), dy = Math.Abs(j - hj);
            return Math.Max(dx, dy) + 0.4142f * Math.Min(dx, dy);
        }
        g[bas] = 0;
        gelen[bas] = -1;
        kuyruk.Enqueue(bas, Kalan(si, sj));
        int enYakin = bas;
        float enYakinUzak = Kalan(si, sj);
        while (kuyruk.TryDequeue(out int k, out _))
        {
            if (kapali[k]) continue;
            kapali[k] = true;
            int i = k % n, j = k / n;
            float kalan = Kalan(i, j);
            if (kalan < enYakinUzak) { enYakinUzak = kalan; enYakin = k; }
            if (k == hedef) break;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int a = i + di, b = j + dj;
                    if (!Acik(a, b)) continue;
                    if (di != 0 && dj != 0 && (!Acik(i + di, j) || !Acik(i, j + dj))) continue;   // köşe kesme
                    int m = b * n + a;
                    if (kapali[m]) continue;
                    // Duvar dibi pahalı: yol biraz açıktan geçsin, köşelere sürtünmesin.
                    bool dar = !Acik(a - 1, b) || !Acik(a + 1, b) || !Acik(a, b - 1) || !Acik(a, b + 1);
                    float yeni = g[k] + (di != 0 && dj != 0 ? 1.4142f : 1f) * (dar ? 2.5f : 1f);
                    if (yeni >= g[m]) continue;
                    g[m] = yeni;
                    gelen[m] = k;
                    kuyruk.Enqueue(m, yeni + Kalan(a, b));
                }
        }

        bool vardi = kapali[hedef];
        if (!vardi && enYakin == bas) return sonuc;
        var kareler = new List<Vector2>();
        for (int k = vardi ? hedef : enYakin; k >= 0 && k != bas; k = gelen[k]) kareler.Add(Orta(k));
        kareler.Reverse();
        if (vardi) kareler[^1] = to;

        // Sadeleştir: görüş açıksa aradaki noktaları atla (karakter düz yürüsün, basamak basamak dönmesin).
        var simdi = from;
        int s = 0;
        while (s < kareler.Count)
        {
            int uzak = s;
            for (int e = Math.Min(kareler.Count - 1, s + 60); e > s; e--)
                if (Serbest(t, simdi, kareler[e])) { uzak = e; break; }
            simdi = kareler[uzak];
            sonuc.Add(simdi);
            s = uzak + 1;
        }
        return sonuc;
    }

    /// İki nokta arası, iki yanında yarım metre payla açık mı.
    public static bool Serbest(TerrainMap t, Vector2 a, Vector2 b)
    {
        var d = b - a;
        float l = d.Length();
        if (l < 0.01f) return true;
        d /= l;
        var yan = new Vector2(-d.Y, d.X) * 0.6f;
        for (float s = 0; s <= l; s += 0.5f)
        {
            var p = a + d * s;
            if (!t.WalkableLocal(p.X - t.OffX, p.Y)) return false;
            // Başlangıç ve bitiş duvar dibinde olabilir: yan pay yalnız ortada aranır.
            if (s < 1.5f || s > l - 1.5f) continue;
            if (!t.WalkableLocal(p.X + yan.X - t.OffX, p.Y + yan.Y) || !t.WalkableLocal(p.X - yan.X - t.OffX, p.Y - yan.Y)) return false;
        }
        return true;
    }

    public static float Uzunluk(Vector2 from, List<Vector2> yol)
    {
        float l = 0;
        foreach (var p in yol) { l += from.DistanceTo(p); from = p; }
        return l;
    }
}
