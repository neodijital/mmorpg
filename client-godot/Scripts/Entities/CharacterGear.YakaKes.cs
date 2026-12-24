// Tam zırhın miğferi/kukuletasıyla gövdesini ayıran düz kesik (Yavuz, 23.12.2026: zırh karakterde kusursuz dursun).
// Miğferli modellenmiş zırhlarda (Gümüş, Altın Kakmalı, Mithril) baş, kemik ağırlığına göre üçgen üçgen ayrılınca yakada
// tırtıklı kumaş, çenede vizör ya da maske parçası kalıyordu. Burada boyundan geçen, öne doğru alçalan bir düzlem kullanılır ve
// düzlemin üstüne denk gelen üçgenler ortasından bölünür: kenar düz bir yaka gibi biter.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    /// Düzlemin boyundaki yeri (0 = boyun kemiği, 1 = baş kemiği): zırhta kalan yaka ve ödünç kaskın alt kenarı.
    const float YakaZirh = 0.3f, YakaKask = -0.1f;
    /// Düzlemin öne doğru alçalması (m/m) ve boyun ekseninden etki uzaklığı (m; ötesi omuzluktur).
    const float YakaEgim = 0.35f, YakaYaricap = 0.2f;

    /// Zırhta kalan yakanın yeri farklı olan modeller.
    static readonly Dictionary<(string, CharacterClass, Faction), float> YakaAyar = new Dictionary<(string, CharacterClass, Faction), float>
    {
        [("zirh_mithril", CharacterClass.ClassWarrior, Faction.First)] = -0.15f,   // vizörlü boyunluk çeneye değiyordu
        [("zirh_altin", CharacterClass.ClassWarrior, Faction.First)] = -0.12f,
        [("zirh_mithril", CharacterClass.ClassMage, Faction.Second)] = 0.75f,         // sırttaki uzun saç başın saçına değsin
    };

    /// Geniş kenarı boyun hizasına inen şapkalar: başa bağlı uzak köşeler yükseklikten bağımsız şapkadan sayılır.
    static readonly HashSet<(string, CharacterClass, Faction)> SarkikSapka = new HashSet<(string, CharacterClass, Faction)>
    {
        ("zirh_buyucu_deri", CharacterClass.ClassMage, Faction.First),
    };

    /// Tacı başka zırhla takılınca saçla birlikte kendi yeşil yakası da gelen model (elf Büyücü): yaka renginden ayıklanır.
    static readonly HashSet<(string, CharacterClass, Faction)> YesilYaka = new HashSet<(string, CharacterClass, Faction)>
    {
        ("zirh_altin", CharacterClass.ClassMage, Faction.Second),
    };

    /// Omuzluğunun ucu boyna yakın modeller: taç ya da saçla birlikte omuzluk kırıntısı gelmesin (m).
    static readonly Dictionary<(string, CharacterClass, Faction), float> KaskYaricap = new Dictionary<(string, CharacterClass, Faction), float>
    {
        [("zirh_altin", CharacterClass.ClassPriest, Faction.Second)] = 0.14f,
        [("zirh_mithril", CharacterClass.ClassMage, Faction.Second)] = 0.15f,
        [("zirh_kara_plaka", CharacterClass.ClassWarrior, Faction.Second)] = 0.125f,
        [("zirh_cevik_plaka", CharacterClass.ClassRogue, Faction.First)] = 0.16f,
    };

    /// Şapkanın altındaki başın yarıçapı (m): dışı kendi cübbesinin yakasıdır.
    const float SapkaYaka = 0.094f;

    static bool Yesil(Image img, Vector2 u)
    {
        var c = img.GetPixel(Mathf.Clamp((int)(Mathf.PosMod(u.X, 1f) * img.GetWidth()), 0, img.GetWidth() - 1),
            Mathf.Clamp((int)(Mathf.PosMod(u.Y, 1f) * img.GetHeight()), 0, img.GetHeight() - 1));
        return c.H > 0.24f && c.H < 0.55f && c.S > 0.2f;
    }

    static readonly Dictionary<(ulong, bool, float), ArrayMesh> YakaCache = new Dictionary<(ulong, bool, float), ArrayMesh>();

    /// Mesh'in düzlemin altında (ust: üstünde) kalan parçası.
    ArrayMesh YakaKes(ArrayMesh asil, Skin skin, float yer, bool ust, bool sarkik, bool yesilsiz = false, float yaricap = YakaYaricap)
    {
        var anahtar = (asil.GetInstanceId(), ust, yer);
        if (YakaCache.TryGetValue(anahtar, out var hazir)) return hazir;
        var (ad, konum) = Baglar(skin);
        if (!konum.TryGetValue("neck", out var boyun) || !konum.TryGetValue("head", out var bas)) return asil;
        float yukari = yer * (bas.Y - boyun.Y);
        var mesh = new ArrayMesh();
        for (int s = 0; s < asil.GetSurfaceCount(); s++)
        {
            var arr = asil.SurfaceGetArrays(s);
            var kose = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var kemik = EnAgirKemik(arr, kose.Length);
            var uv = arr[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var img = yesilsiz && uv.Length == kose.Length && asil.SurfaceGetMaterial(s) is BaseMaterial3D { AlbedoTexture: { } tex }
                ? IncEldiven.ImageOf(tex) : null;
            // f > 0: düzlemin üstü. Eksenden uzakta yalnız başa bağlı olanlar (boynuz, şapka kenarı) üstte sayılır.
            var f = new float[kose.Length];
            for (int v = 0; v < kose.Length; v++)
            {
                var d = kose[v] - boyun;
                f[v] = d.Y - yukari + d.Z * YakaEgim;
                bool basta = kemik != null && kemik[v] >= 0 && kemik[v] < ad.Length && ad[kemik[v]].Contains("head");
                if (basta && sarkik && new Vector2(d.X, d.Z).Length() > 0.13f) f[v] = Mathf.Max(f[v], 0.01f);
                if (sarkik && !basta && d.Y > 0.03f && new Vector2(d.X, d.Z).Length() > 0.15f) { f[v] = ust ? 0.01f : -0.01f; continue; }
                // Şapka kendi cübbesinin dik yakasını yanında getirmesin (yüz öndedir, yaka yanlarda ve arkada).
                if (sarkik && ust && !basta && Mathf.Abs(Mathf.Atan2(d.X, d.Z)) > 0.35f)
                    f[v] = Mathf.Min(f[v], SapkaYaka - new Vector2(d.X, d.Z).Length());
                if (!basta) f[v] = Mathf.Min(f[v], yaricap - new Vector2(d.X, d.Z).Length());
                if (img != null && d.Y < 0.16f && Yesil(img, uv[v])) f[v] = Mathf.Min(f[v], -0.01f);
                if (!ust) f[v] = -f[v];
                if (f[v] == 0) f[v] = 1e-6f;
            }
            var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
            var kalan = new List<int>(idx.Length);
            var yeni = new List<(int a, int b, float t)>();       // kesik kenarlardaki yeni köşeler
            var kenar = new Dictionary<(int, int), int>();
            int Bol(int a, int b)
            {
                if (a > b) (a, b) = (b, a);
                if (kenar.TryGetValue((a, b), out int k)) return k;
                yeni.Add((a, b, f[a] / (f[a] - f[b])));
                return kenar[(a, b)] = kose.Length + yeni.Count - 1;
            }
            for (int q = 0; q + 2 < idx.Length; q += 3)
            {
                int a = idx[q], b = idx[q + 1], c = idx[q + 2];
                int ic = (f[a] > 0 ? 1 : 0) + (f[b] > 0 ? 1 : 0) + (f[c] > 0 ? 1 : 0);
                if (ic == 0) continue;
                if (ic == 3) { kalan.Add(a); kalan.Add(b); kalan.Add(c); continue; }
                // Tek kalan (ya da tek giden) köşe a olacak biçimde döndür; üçgenin yönü bozulmaz.
                while ((f[a] > 0) != (ic == 1) || (f[b] > 0) == (ic == 1) || (f[c] > 0) == (ic == 1)) (a, b, c) = (b, c, a);
                int ab = Bol(a, b), ca = Bol(c, a);
                if (ic == 1) { kalan.Add(a); kalan.Add(ab); kalan.Add(ca); }
                else { kalan.Add(ab); kalan.Add(b); kalan.Add(c); kalan.Add(ab); kalan.Add(c); kalan.Add(ca); }
            }
            if (kalan.Count == 0) { kalan.Add(0); kalan.Add(0); kalan.Add(0); }   // yüzey sırası (malzemeler) bozulmasın
            KoseEkle(arr, kose.Length, yeni);
            arr[(int)Mesh.ArrayType.Index] = kalan.ToArray();
            var bayrak = (Mesh.ArrayFormat)((long)asil.SurfaceGetFormat(s) & (long)Mesh.ArrayFormat.FlagUse8BoneWeights);
            mesh.AddSurfaceFromArrays(asil.SurfaceGetPrimitiveType(s), arr, null, null, bayrak);
            mesh.SurfaceSetMaterial(s, asil.SurfaceGetMaterial(s));
        }
        return YakaCache[anahtar] = mesh;
    }

    /// Dik yakalı cübbeler: omza inen saç yakayı arkadan delip çıkıyordu, yakanın içine alınır (SacIceri).
    static readonly HashSet<(string, CharacterClass, Faction)> EnseDar = new HashSet<(string, CharacterClass, Faction)>
    {
        ("zirh_valor", CharacterClass.ClassMage, Faction.First),
        ("zirh_mithril", CharacterClass.ClassMage, Faction.Second),
        ("zirh_titan", CharacterClass.ClassMage, Faction.First),
        ("zirh_altin", CharacterClass.ClassMage, Faction.First),
        ("zirh_mithril", CharacterClass.ClassMage, Faction.First),
        ("zirh_buyucu_deri", CharacterClass.ClassMage, Faction.First),
    };

    /// Ensesinde topuz olan gövdeler: kask takılıyken topuz kaskın altından taşmasın.
    static readonly HashSet<(CharacterClass, Faction)> EnseTopuz = new HashSet<(CharacterClass, Faction)>
    {
        (CharacterClass.ClassWarrior, Faction.Second),
    };

    /// Kendi giysisinin yakası boyunda kalan gövdeler: tam zırhın yakasından parça parça taşmasın diye boyna toplanır.
    static readonly HashSet<(CharacterClass, Faction)> YakaliGovde = new HashSet<(CharacterClass, Faction)>
    {
        (CharacterClass.ClassPriest, Faction.First),
        (CharacterClass.ClassRogue, Faction.Second),
    };

    static readonly Dictionary<(ulong, bool), ArrayMesh> SacCache = new Dictionary<(ulong, bool), ArrayMesh>();

    /// Gövdenin ensede kalan saçını boyna doğru toplar: baş kemiğinin hizasında hiç, boyun kemiğine inerken en çok.
    /// yaka: saç yerine boyundaki giysi yakası, her yönden.
    ArrayMesh SacIceri(ArrayMesh asil, Skin skin, bool yaka)
    {
        const float BoyunUzat = 0.09f, CeneOn = 0.105f;   // boyun ekseninin bundan önünde kalan boyna bağlı köşeler çenedir
        const float EnseCap = 0.055f;   // toplanan saçın boyun ekseninden en çok uzaklığı (m)
        if (SacCache.TryGetValue((asil.GetInstanceId(), yaka), out var hazir)) return hazir;
        var (ad, konum) = Baglar(skin);
        if (!konum.TryGetValue("neck", out var boyun) || !konum.TryGetValue("head", out var bas)) return asil;
        var mesh = new ArrayMesh();
        for (int s = 0; s < asil.GetSurfaceCount(); s++)
        {
            var arr = asil.SurfaceGetArrays(s);
            var kose = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var kemik = yaka ? EnAgirKemik(arr, kose.Length) : null;
            // Kısa saçlı insan Sağlıkçı'nın yakasının üst kenarı başa bağlı: ten renginde olmayanlar da yakadır.
            var uv = arr[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var img = yaka && Class == CharacterClass.ClassPriest && uv.Length == kose.Length &&
                      asil.SurfaceGetMaterial(s) is BaseMaterial3D { AlbedoTexture: { } tex } ? IncEldiven.ImageOf(tex) : null;
            bool kumas(int v) => img != null && kose[v].Y < bas.Y + 0.04f && !IncEldiven.Ten(img, uv[v]);
            // Aynı gövdenin boynu kısa kesik: aşağı uzatılır ki açık yakalı zırhta (Titan) başla gövde arasında boşluk kalmasın.
            if (yaka && Class == CharacterClass.ClassPriest)
                for (int v = 0; v < kose.Length; v++)
                    if (kose[v].Y < boyun.Y + 0.04f && kose[v].Y > boyun.Y - 0.12f && new Vector2(kose[v].X - boyun.X, kose[v].Z - boyun.Z).Length() < 0.2f &&
                        kemik != null && kemik[v] >= 0 && kemik[v] < ad.Length && (ad[kemik[v]].Contains("neck") || kumas(v)))
                        kose[v].Y -= BoyunUzat * Mathf.SmoothStep(boyun.Y + 0.04f, boyun.Y - 0.01f, kose[v].Y) *
                                     Mathf.SmoothStep(CeneOn, CeneOn - 0.02f, kose[v].Z - boyun.Z);
            for (int v = 0; v < kose.Length; v++)
            {
                var d = new Vector3(kose[v].X - boyun.X, 0, kose[v].Z - boyun.Z);
                float r = d.Length();
                if (r <= EnseCap || (yaka && d.Z > CeneOn - 0.01f) || r > 0.2f || kose[v].Y < boyun.Y - (yaka ? 0.2f : 0.08f)) continue;
                if (yaka && (kemik == null || kemik[v] < 0 || kemik[v] >= ad.Length || (ad[kemik[v]].Contains("head") && !kumas(v)))) continue;
                float k = yaka ? 1 : Mathf.SmoothStep(bas.Y + 0.05f, bas.Y - 0.02f, kose[v].Y) * Mathf.SmoothStep(0.03f, -0.02f, d.Z);
                kose[v] -= d * (k * (1 - (EnseCap + (r - EnseCap) * 0.25f) / r));
            }
            arr[(int)Mesh.ArrayType.Vertex] = kose;
            var bayrak = (Mesh.ArrayFormat)((long)asil.SurfaceGetFormat(s) & (long)Mesh.ArrayFormat.FlagUse8BoneWeights);
            mesh.AddSurfaceFromArrays(asil.SurfaceGetPrimitiveType(s), arr, null, null, bayrak);
            mesh.SurfaceSetMaterial(s, asil.SurfaceGetMaterial(s));
        }
        return SacCache[(asil.GetInstanceId(), yaka)] = mesh;
    }

    /// Yüzeyin bütün dizilerine a-b kenarı üzerindeki köşeleri ekler. Kemik ve ağırlık yakın olan köşeden alınır.
    internal static void KoseEkle(Godot.Collections.Array arr, int n, List<(int a, int b, float t)> yeni)
    {
        if (yeni.Count == 0 || n == 0) return;
        T[] Ekle<T>(T[] d, System.Func<T, T, float, T> ara)
        {
            int per = d.Length / n;
            var r = new T[d.Length + yeni.Count * per];
            System.Array.Copy(d, r, d.Length);
            for (int i = 0; i < yeni.Count; i++)
                for (int k = 0; k < per; k++)
                    r[d.Length + i * per + k] = ara(d[yeni[i].a * per + k], d[yeni[i].b * per + k], yeni[i].t);
            return r;
        }
        for (int k = 0; k < arr.Count; k++)
        {
            if (k == (int)Mesh.ArrayType.Index) continue;
            switch (arr[k].VariantType)
            {
                case Variant.Type.PackedVector3Array:
                    bool normal = k == (int)Mesh.ArrayType.Normal;
                    arr[k] = Ekle(arr[k].AsVector3Array(), (a, b, t) => normal ? a.Lerp(b, t).Normalized() : a.Lerp(b, t));
                    break;
                case Variant.Type.PackedVector2Array: arr[k] = Ekle(arr[k].AsVector2Array(), (a, b, t) => a.Lerp(b, t)); break;
                case Variant.Type.PackedColorArray: arr[k] = Ekle(arr[k].AsColorArray(), (a, b, t) => a.Lerp(b, t)); break;
                case Variant.Type.PackedFloat32Array: arr[k] = Ekle(arr[k].AsFloat32Array(), (a, b, t) => t < 0.5f ? a : b); break;
                case Variant.Type.PackedInt32Array: arr[k] = Ekle(arr[k].AsInt32Array(), (a, b, t) => t < 0.5f ? a : b); break;
                case Variant.Type.PackedByteArray: arr[k] = Ekle(arr[k].AsByteArray(), (a, b, t) => t < 0.5f ? a : b); break;
            }
        }
    }
}
