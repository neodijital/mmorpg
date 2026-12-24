// Kaskın içindeki baş dolgusu ve kaskın başa göre boyu (Yavuz, 23.12.2026: "kaskı yüzle birlikte bir bütün oturtmalıyız").
// - Kendi modeli olan kask (Giyim/kask_*.glb): karakterin başı, ten rengi ve yüzü aynı kalarak kaskın iç duvarına göre
//   küçülür; saç, kulak ve yanak kaskı delemez. Kaskın açık yerinden (yüz, tacın üstü) görünen kısım değişmez.
// - Tam zırhtan alınan kask (OduncTak) kendi yüzüyle gelir. O modellerde kasklı baş, kasksız baş kadar yapıldığı ve baş
//   kemiği 4 cm yukarıda durduğu için küçük ve omuzlara gömük kalıyordu: burada büyütülüp giyenin baş tepesine oturtulur.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    /// Kaskın altında kalan baş. Kaska: gövde mesh'inin uzayından kask uzayına (metre, göz hizası 0). Orta: başın ortası,
    /// Ic: ondan her yöne kaskın iç duvarına uzaklık (Enlem × Boylam; kask olmayan yönde sonsuz); ikisi kask uzayında.
    class BasDolgu
    {
        public string Anahtar;
        public Transform3D Kaska;
        public Vector3 Orta;
        public float[] Ic;
    }

    const int DolguEnlem = 36, DolguBoylam = 72;
    /// Dolgu, kaskın iç duvarından bu oranda ve bu kadar (metre) içeride kalır.
    const float DolguPay = 0.95f, DolguBosluk = 0.004f;
    /// Başın ortasının göz hizasına (kask uzayında 0) göre yeri: şapkaların altı kapalı siperinin altında kalır.
    const float DolguOrta = -0.015f;
    /// Kask kenarından her adımda (5°) dolgunun genişleyebileceği oran.
    const float DolguArtis = 1.08f;
    static readonly Dictionary<string, BasDolgu> DolguCache = new Dictionary<string, BasDolgu>();
    static readonly Dictionary<(ulong, string), ArrayMesh> DolguluCache = new Dictionary<(ulong, string), ArrayMesh>();

    static int DolguYon(Vector3 d, out int enlem)
    {
        enlem = Mathf.Clamp((int)((Mathf.Asin(Mathf.Clamp(d.Y / d.Length(), -1f, 1f)) / Mathf.Pi + 0.5f) * DolguEnlem), 0, DolguEnlem - 1);
        return Mathf.PosMod((int)Mathf.Floor((Mathf.Atan2(d.X, d.Z) / Mathf.Tau + 0.5f) * DolguBoylam), DolguBoylam);
    }

    /// İçi kenar hizasında kapalı şapkalar: bu taban duvar sayılırsa başın tepesi basılır, şapka havada kalır.
    static readonly HashSet<string> TabanliSapka = new HashSet<string> { "kask_dragonlord|ClassMage" };
    const float TabanYaricap = 0.12f, TabanUst = 0.12f;

    /// Kendi modeli olan kaskın dolgusu.
    BasDolgu DolguKur(string model, Node3D kask, Transform3D kaska)
    {
        string anahtar = model + "|" + Class + "|" + Race;
        if (DolguCache.TryGetValue(anahtar, out var hazir)) return hazir;
        var parcalar = new List<(Mesh, Transform3D)>();
        foreach (var mi in MeshesUnder(kask))
        {
            var xf = Transform3D.Identity;
            for (Node3D n = mi; n != null && n != kask; n = n.GetParent() as Node3D) xf = n.Transform * xf;
            if (mi.Mesh != null) parcalar.Add((mi.Mesh, xf));
        }
        return DolguKur(anahtar, parcalar, kaska);
    }

    /// parcalar: kaskın mesh'leri ve kask uzayına dönüşümleri.
    BasDolgu DolguKur(string anahtar, List<(Mesh mesh, Transform3D xf)> parcalar, Transform3D kaska)
    {
        if (BasOlcu(_gearBody.Mesh as ArrayMesh, _gearBody.Skin) is not { } bas) return null;
        var o = kaska * (bas.kemik + new Vector3(0, 0, (bas.on + bas.arka) * 0.5f));
        o.Y = DolguOrta;
        var ic = new float[DolguEnlem * DolguBoylam];
        System.Array.Fill(ic, float.PositiveInfinity);
        bool tabanli = TabanliSapka.Contains(anahtar[..anahtar.LastIndexOf('|')]);
        foreach (var (mesh, xf) in parcalar)
        {
            var ucgen = mesh.GetFaces();
            for (int i = 0; i + 2 < ucgen.Length; i += 3)
            {
                Vector3 a = xf * ucgen[i] - o, b = xf * ucgen[i + 1] - o, c = xf * ucgen[i + 2] - o;
                if (tabanli)
                {
                    var g = (a + b + c) / 3f;
                    if (new Vector2(g.X, g.Z).Length() < TabanYaricap && Mathf.Abs((b - a).Cross(c - a).Normalized().Y) > 0.7f && g.Y < TabanUst) continue;
                }
                float kenar = Mathf.Max((b - a).Length(), Mathf.Max((c - b).Length(), (a - c).Length()));
                float yakin = Mathf.Max(Mathf.Min(a.Length(), Mathf.Min(b.Length(), c.Length())), 0.02f);
                int adim = Mathf.Clamp(Mathf.CeilToInt(kenar / (yakin * 0.05f)), 1, 24);
                for (int p = 0; p <= adim; p++)
                    for (int q = 0; q <= adim - p; q++)
                    {
                        var d = a + (b - a) * ((float)p / adim) + (c - a) * ((float)q / adim);
                        float r = d.Length();
                        if (r < 1e-4f) continue;
                        int boylam = DolguYon(d, out int enlem);
                        ref float h = ref ic[enlem * DolguBoylam + boylam];
                        if (r < h) h = r;
                    }
            }
        }
        // Kaskın kenarında dolgu duvarın içinden geçmesin: ilk komşu duvar kadar, sonrakiler yavaş yavaş genişler.
        for (int tur = 0; tur < 5; tur++)
        {
            var once = (float[])ic.Clone();
            float artis = tur == 0 ? 1f : DolguArtis;
            for (int e = 0; e < DolguEnlem; e++)
                for (int b = 0; b < DolguBoylam; b++)
                {
                    ref float m = ref ic[e * DolguBoylam + b];
                    for (int de = -1; de <= 1; de++)
                        for (int db = -1; db <= 1; db++)
                            m = Mathf.Min(m, once[Mathf.Clamp(e + de, 0, DolguEnlem - 1) * DolguBoylam + Mathf.PosMod(b + db, DolguBoylam)] * artis);
                }
        }
        return DolguCache[anahtar] = new BasDolgu { Anahtar = anahtar, Kaska = kaska, Orta = o, Ic = ic };
    }

    /// Göz delikli kapalı kasklar: içerideki baş ve boyun gölgede çizilir.
    static readonly HashSet<string> GolgeliKask = new HashSet<string>
    {
        "kask_dragonlord|ClassWarrior", "kask_titan|ClassWarrior", "kask_titan|ClassRogue", "kask_dragonlord|ClassRogue", "kask_valor|ClassRogue",
    };
    /// Koyu, hafif ten renginde gölge.
    static readonly StandardMaterial3D KaskGolgesi = new StandardMaterial3D { AlbedoColor = new Color(0.075f, 0.05f, 0.04f), Roughness = 1f };

    /// zirhli: tam zırh takılı, gövdeden yalnız baş ve boyun görünüyor.
    /// Gövdenin, başı kaskın içine sığdırılmış kopyası.
    ArrayMesh BasDolgulu(ArrayMesh asil, Skin skin, BasDolgu dolgu, bool zirhli)
    {
        if (asil == null || dolgu == null) return asil;
        var anahtar = (asil.GetInstanceId(), dolgu.Anahtar + (zirhli ? "|zirhli" : ""));
        if (DolguluCache.TryGetValue(anahtar, out var hazir)) return hazir;
        var (ad, _) = Baglar(skin);
        var geri = dolgu.Kaska.AffineInverse();
        var mesh = new ArrayMesh { BlendShapeMode = asil.BlendShapeMode };
        for (int b = 0; b < asil.GetBlendShapeCount(); b++) mesh.AddBlendShape(asil.GetBlendShapeName(b));
        var golgeler = new List<(int, List<int>, Godot.Collections.Array, Godot.Collections.Array<Godot.Collections.Array>, Mesh.ArrayFormat)>();
        for (int s = 0; s < asil.GetSurfaceCount(); s++)
        {
            var arr = asil.SurfaceGetArrays(s);
            var kose = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var kemik = EnAgirKemik(arr, kose.Length);
            if (kemik != null)
            {
                for (int v = 0; v < kose.Length; v++)
                {
                    if (kemik[v] < 0 || kemik[v] >= ad.Length || !ad[kemik[v]].Contains("head")) continue;
                    var d = dolgu.Kaska * kose[v] - dolgu.Orta;
                    float r = d.Length();
                    if (r < 1e-4f) continue;
                    int boylam = DolguYon(d, out int enlem);
                    float sinir = dolgu.Ic[enlem * DolguBoylam + boylam] * DolguPay - DolguBosluk;
                    if (r > sinir) kose[v] = geri * (dolgu.Orta + d * (Mathf.Max(sinir, 0.02f) / r));
                }
                arr[(int)Mesh.ArrayType.Vertex] = kose;
            }
            var sekil = new Godot.Collections.Array<Godot.Collections.Array>();
            foreach (var sh in asil.SurfaceGetBlendShapeArrays(s)) sekil.Add(sh);
            var bayrak = (Mesh.ArrayFormat)((long)asil.SurfaceGetFormat(s) & (long)Mesh.ArrayFormat.FlagUse8BoneWeights);
            // Göz delikli kapalı kaskta giyenin gözü deliğe denk gelmez, delikte düz ten görünürdü: baş ve boyun gölgede kalır.
            var golge = new List<int>();
            if (kemik != null && GolgeliKask.Contains(dolgu.Anahtar[..dolgu.Anahtar.LastIndexOf('|')]))
            {
                bool Icte(int v) => kemik[v] >= 0 && kemik[v] < ad.Length && (ad[kemik[v]].Contains("head") || ad[kemik[v]].Contains("neck"));
                var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
                var kalan = new List<int>(idx.Length);
                for (int i = 0; i + 2 < idx.Length; i += 3)
                    {
                    int say = (Icte(idx[i]) ? 1 : 0) + (Icte(idx[i + 1]) ? 1 : 0) + (Icte(idx[i + 2]) ? 1 : 0);
                    (say >= (zirhli ? 1 : 3) ? golge : kalan).AddRange(new[] { idx[i], idx[i + 1], idx[i + 2] });
                }
                if (kalan.Count == 0) kalan.AddRange(new[] { 0, 0, 0 });   // yüzey sırası bozulmasın
                arr[(int)Mesh.ArrayType.Index] = kalan.ToArray();
            }
            mesh.AddSurfaceFromArrays(asil.SurfaceGetPrimitiveType(s), arr, sekil, null, bayrak);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, asil.SurfaceGetMaterial(s));
            if (golge.Count > 0) golgeler.Add((s, golge, arr, sekil, bayrak));
        }
        foreach (var (s, golge, arr, sekil, bayrak) in golgeler)
        {
            arr[(int)Mesh.ArrayType.Index] = golge.ToArray();
            mesh.AddSurfaceFromArrays(asil.SurfaceGetPrimitiveType(s), arr, sekil, null, bayrak);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, KaskGolgesi);
        }
        return DolguluCache[anahtar] = mesh;
    }

    static readonly Dictionary<ulong, (Vector3, float, float, float)?> BasOlcuCache = new Dictionary<ulong, (Vector3, float, float, float)?>();

    /// Mesh'in başı: baş kemiğinin yeri ve başın orta şeridinin ondan yukarı, öne ve arkaya uzaklığı.
    (Vector3 kemik, float ust, float on, float arka)? BasOlcu(ArrayMesh mesh, Skin skin)
    {
        if (mesh == null || skin == null) return null;
        if (BasOlcuCache.TryGetValue(mesh.GetInstanceId(), out var hazir)) return hazir;
        var (ad, yer) = Baglar(skin);
        (Vector3, float, float, float)? sonuc = null;
        if (yer.TryGetValue("head", out var h))
        {
            float ust = 0, on = 0, arka = 0;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                var arr = mesh.SurfaceGetArrays(s);
                var kose = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var kemik = EnAgirKemik(arr, kose.Length);
                if (kemik == null) continue;
                for (int v = 0; v < kose.Length; v++)
                {
                    if (kemik[v] < 0 || kemik[v] >= ad.Length || !ad[kemik[v]].Contains("head")) continue;
                    var d = kose[v] - h;
                    if (Mathf.Abs(d.X) > 0.04f) continue;
                    ust = Mathf.Max(ust, d.Y); on = Mathf.Max(on, d.Z); arka = Mathf.Min(arka, d.Z);
                }
            }
            if (ust > 0.01f) sonuc = (h, ust, on, arka);
        }
        return BasOlcuCache[mesh.GetInstanceId()] = sonuc;
    }

    /// Tam zırhtan alınan kaskın büyütmesi ve tepesinin karakterin saç tepesinden yüksekliği (m).
    const float OduncKaskBoy = 1.22f, OduncKaskTepe = 0.015f;
    /// dolgu: yüzü örten ama çenesi olmayan kask; giyenin başı içinde dolgu olarak kalır.
    static readonly Dictionary<(string, CharacterClass, Faction), (float boy, float tepe, bool dolgu)> OduncKaskAyar =
        new Dictionary<(string, CharacterClass, Faction), (float, float, bool)>
    {
        { ("zirh_mithril", CharacterClass.ClassWarrior, Faction.Second), (1.4f, -0.065f, true) }, // boynuzlu: başı iyice küçük yapılmış
        { ("zirh_altin", CharacterClass.ClassMage, Faction.First), (1.12f, 0.015f, false) },     // yüzü açık başlık
        { ("zirh_buyucu_deri", CharacterClass.ClassMage, Faction.First), (1.08f, 0.25f, false) }, // sivri şapka: tepesi başın çok üstünde
        { ("zirh_mithril", CharacterClass.ClassPriest, Faction.First), (1.14f, 0.05f, false) },   // yüksek taç: alnı örtüp gözlere iniyordu
        { ("zirh_mithril", CharacterClass.ClassRogue, Faction.First), (1.12f, 0.01f, false) },   // sivri kukuleta
    };

    /// Ödünç kaskı giyenin başına göre büyütür ve oturtur.
    void OduncKaskOturt(MeshInstance3D mi, ArrayMesh asil, string zirh, GearPiece parca)
    {
        if (_gearBody == null || BasOlcu(asil, mi.Skin) is not { } k || BasOlcu(_gearBody.Mesh as ArrayMesh, _gearBody.Skin) is not { } b) return;
        var (boy, tepe, dolgu) = OduncKaskAyar.TryGetValue((zirh, Class, Race), out var a) ? a : (OduncKaskBoy, OduncKaskTepe, false);
        // Kemiğe göre: tepe tepeye, önden arkaya ortası başın ortasına.
        var kay = new Vector3(0, b.ust + tepe - k.ust * boy, (b.on + b.arka - (k.on + k.arka) * boy) * 0.5f);
        var xf = new Transform3D(Basis.Identity.Scaled(Vector3.One * boy), k.kemik + kay - k.kemik * boy);
        parca.KaskXf = xf;
        var skin = (Skin)mi.Skin.Duplicate();
        for (int i = 0; i < skin.GetBindCount(); i++) skin.SetBindPose(i, skin.GetBindPose(i) * xf);
        mi.Skin = skin;
        if (!dolgu || !_sockets.TryGetValue("bas", out var soket) || soket.Count == 0) return;
        string anahtar = zirh + "|odunc|" + Class + "|" + Race;
        if (!DolguCache.TryGetValue(anahtar, out parca.Bas))
        {
            var kaska = soket[0].Mesh.AffineInverse();
            var govdeye = new Transform3D(Basis.Identity, b.kemik - k.kemik) * xf; // zırhın uzayından gövdeninkine
            parca.Bas = DolguKur(anahtar, new List<(Mesh, Transform3D)> { (mi.Mesh, kaska * govdeye) }, kaska);
        }
    }

    static readonly Dictionary<ulong, ArrayMesh> KaskliCache = new Dictionary<ulong, ArrayMesh>();
    /// Büyütmenin boyunda başladığı ve tamamlandığı yer (0 = boyun kemiği, 1 = baş kemiği) ve boyun ekseninden uzaklığı (m).
    const float KaskliAlt = -0.7f, KaskliUst = 0.6f, KaskliIc = 0.15f, KaskliDis = 0.24f;

    /// Tam zırhın, kasklı başı giyene göre büyütülmüş (kask: OduncKaskOturt'un dönüşümü) kopyası. Büyütme omuzdan başa
    /// yumuşak artar: kukuleta ve boyunluk, başı ayrı parça olarak takılmış gibi ortasından yırtılmaz.
    ArrayMesh KaskliZirh(ArrayMesh asil, Skin skin, Transform3D kask)
    {
        if (KaskliCache.TryGetValue(asil.GetInstanceId(), out var hazir)) return hazir;
        var (ad, yer) = Baglar(skin);
        if (!yer.TryGetValue("neck", out var boyun) || !yer.TryGetValue("head", out var bas)) return asil;
        var mesh = new ArrayMesh();
        for (int s = 0; s < asil.GetSurfaceCount(); s++)
        {
            var arr = asil.SurfaceGetArrays(s);
            var kose = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var bo = arr[(int)Mesh.ArrayType.Bones].AsInt32Array();
            var w = arr[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            int per = kose.Length > 0 ? bo.Length / kose.Length : 0;
            for (int v = 0; v < kose.Length; v++)
            {
                float basta = 0;
                for (int k = 0; k < per; k++)
                    if (bo[v * per + k] is var b && b >= 0 && b < ad.Length && ad[b].Contains("head")) basta += w[v * per + k];
                var ab = bas - boyun;
                float t = (kose[v] - boyun).Dot(ab) / ab.LengthSquared();
                float uzak = new Vector2(kose[v].X - boyun.X, kose[v].Z - boyun.Z).Length();
                float g = Mathf.SmoothStep(KaskliAlt, KaskliUst, t) * (1 - Mathf.SmoothStep(KaskliIc, KaskliDis, uzak));
                g = Mathf.Max(g, Mathf.SmoothStep(0f, 1f, Mathf.Min(basta, 1f)));
                if (g > 0) kose[v] = kose[v].Lerp(kask * kose[v], g);
            }
            arr[(int)Mesh.ArrayType.Vertex] = kose;
            var bayrak = (Mesh.ArrayFormat)((long)asil.SurfaceGetFormat(s) & (long)Mesh.ArrayFormat.FlagUse8BoneWeights);
            mesh.AddSurfaceFromArrays(asil.SurfaceGetPrimitiveType(s), arr, null, null, bayrak);
            mesh.SurfaceSetMaterial(s, asil.SurfaceGetMaterial(s));
        }
        return KaskliCache[asil.GetInstanceId()] = mesh;
    }

    /// Dik durmayan kask modellerinin düzeltmesi (derece: öne/arkaya, sağa/sola).
    static readonly Dictionary<string, Vector2> KaskDon = new Dictionary<string, Vector2>
    {
        // elf taçlarının önü kalkık, arkası ensede durur
        { "kask_altin|ClassMage", new Vector2(-10, 0) }, { "kask_mithril|ClassMage", new Vector2(-10, 0) },
        { "kask_saglikci_pullu|ClassPriest", new Vector2(-10, 0) }, { "kask_altin|ClassPriest", new Vector2(-10, 0) },
        { "kask_mithril|ClassPriest", new Vector2(-10, 0) }, { "kask_buyucu_deri|ClassMage|Second", new Vector2(-10, 0) },
    };
}
