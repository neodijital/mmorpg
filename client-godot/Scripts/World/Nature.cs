// Bölge görünümü: zemin dokuları ve ağaç/bitki/kaya çeşitleri (Doga/ klasörü; kaynak ve lisanslar Doga/KAYNAKLAR.md).
// Her harita id'sine bir tema bağlıdır (1 Çayırlar, 2 Fısıldayan Orman, 3 Sisli Bataklık, 4 Kızıl Kanyon, 6 Kül Dağları).
// Yeni bir harita eklenirse ve burada teması yoksa, zemin rengi (haritalar.yaml → zemin) en yakın olan tema kullanılır.
//
// Telefon için: ağaçlar MultiMesh ile çizilir (bir çeşit + bir bölge parçası = tek çizim), harita 256 m'lik
// parçalara bölünür ve uzaktaki parçalar hiç çizilmez (görünürlük mesafesi). Küçük bitkiler gölge düşürmez.

using System.Collections.Generic;
using Godot;

public static class Nature
{
    public const string ModelDir = "res://Doga/Bitki/";
    public const string TexDir = "res://Doga/Zemin/";

    /// Bir süs çeşidi: bir veya birkaç model, ağırlık (ne sıklıkla çıktığı) ve boyut aralığı.
    public sealed class Decor
    {
        public string[] Models;
        public float Weight = 1f;
        public float MinScale = 1f, MaxScale = 1f;
        public bool Small;          // küçük: gölge yok, daha yakında kaybolur
        public bool Water;          // sadece bataklıkta su kenarına (nilüfer)
        public bool Tree;           // ağaç: korular halinde toplanır
        public bool Rock;           // kaya: dik yamaçlara da konur
        public bool Yerine;         // model rastgele değil yerinden seçilir: sonradan çeşit eklemek dizilişi değiştirmez
        public Color? Ton;          // bu süsün kendi renk çarpanı (temanın DecorTint'ine ek)
        public bool Cimen;          // rüzgârda sallanan çimen (Cimen.cs): giriş meydanında da biter
        public bool Dag;            // yalnız yürünmeyen dağ yamacına (Theme.DagSus): dik yamaç yasağı işlemez, gölge düşürmez
        public bool Edge;           // yol kenarı süsü (Theme.EdgeDecors): yolun boş tutulan şeridine girebilir
        public Decor(float weight, float minS, float maxS, params string[] models)
        { Weight = weight; MinScale = minS; MaxScale = maxS; Models = models; }
    }

    public sealed class Theme
    {
        public string Key;
        public Color RefGround;                 // tema seçimi için (haritalar.yaml zemin rengine en yakın)
        public string TexA, TexB, TexPath, TexPlaza;
        public string TexRock;                  // dağ yamaçları ve uçurumlar
        public float TileRock = 9f, RockHeight = 22f;
        public Color RockTint = Colors.White;
        public float TileA = 5f, TileB = 7f, TilePath = 6f;
        public float BAmount = 0.35f, Water, SigSu;   // SigSu: derin gölcüğün çevresindeki sığ su (yalnız görüntü)
        public Color? WaterColor;               // su lekelerinin rengi (yoksa bataklık suyu)
        public float WaterGlow;                 // > 0: su değil kendi ışığıyla parlayan lav (Kül Dağları)
        public Color DecorTint = Colors.White;  // bütün süslerin (ağaç, kaya, Meshy kit parçaları) renk çarpanı
        public Color Tint = Colors.White;
        /// Rüzgârın yığdığı örtünün rengi (kum, kül); verilmezse yok. OrtuGuc: örtünün en çok kapattığı oran.
        public Color? Ortu; public float OrtuGuc = 0.8f;
        public Color TintB = Colors.White;       // ikinci dokunun kendi tonu (turuncu yaprak lekesi çimenin yanında bağırmasın)
        public float Saturation = 1f, PathBright = 1f;
        public float PathWidth = 5f;
        public float PuruzAlt = 0.6f, SuPuruz = 0.45f;   // zeminin en düşük pürüzlülüğü ve suyunki (yüksek: güneşe karşı parlamaz)
        public Color? YolTonu;                  // verilirse yolun rengi Tint'ten bağımsız bu tonda (Jungle'ın aşamaları dikişsiz birleşsin)
        /// Malzeme adı → renk (modellerin kendi renklerinin yerine; yoksa modelin rengi kalır).
        public Dictionary<string, Color> Palette = new Dictionary<string, Color>();
        public Decor[] Decors;
        /// Yol kenarına dizilen küçük taş ve çimen tutamları (zemin.gdshader'daki yolun boyalı kenarının üstüne).
        /// Her model, görünen her 128 m'lik parçada bir çizim çağrısı: model sayısını az tut (2 çimen + 1 taş).
        public Decor[] EdgeDecors;
        public float EdgeEvery = 3.5f;          // yol boyunca, her yanda ortalama kaç metrede bir öbek (1-2 süs)
        public int Count = 900;                 // haritadaki toplam süs sayısı (sik = 1 iken)
        /// Dağ yamaçlarının ağacı (yürünmeyen yer): kameraya dönen kart, ağaç başına 8 üçgen, 128 m'lik parça başına tek çizim.
        public Decor DagSus;
        public float DagAralik = 9f;            // yamaçta iki ağaç arası ortalama (m)
        public int Groves = 45;                 // koru (ağaç kümesi) sayısı
        public float GroveRadius = 28f;         // bir korunun yaklaşık yarıçapı (metre)
        public float Hucre = CellSize;          // süs parçasının kenarı (m): parça tek çizim, görünmeyeni çizilmez, uzağı sadeleşir
        public int PeriHalkasi;                 // geceleri ışıldayan mantar halkalarının sayısı (orman, bataklık)
        public float KucukOran = 1f;            // küçük süslerin görünme mesafesi çarpanı (sık ormanda uzaktaki eğrelti zaten görünmez)
        public float GroveShare = 0.6f;         // ağaçların ne kadarı korularda (gerisi dağınık)
        /// 20 × 20 m'lik karede en çok kart ağaç (0: sınır yok). Üst üste binen korularda üst üste onlarca saydam kart
        /// çizilip kare süresi iki katına çıkıyordu; fazlası konmaz, öbür süslerin yeri değişmez.
        public int KartSinir;
        /// Seyrek çimen: haritanın her yerine tek tek serpilen kart çimen öbekleri (Meshy_Cimen_*), öbekler arası ortalama
        /// metre. 0: yok. Yavuz 19.12.2026: sık yakın çimen yerine seyrek, yaklaşınca sönmeyen kart çimen.
        public float CimenSerpme = 11f;
    }

    static Color C(string hex) => new Color(hex);

    /// Kendi rengi zaten kara olan modeller Kül Dağları'nın karartmasını (DecorTint) almasın.
    static readonly Color BazaltTonu = new(2.2f, 2.3f, 2.4f);

    public static readonly Theme[] Themes =
    {
        new Theme
        {
            Key = "cayirlar", RefGround = C("#456b36"),
            TexA = "grass004.jpg", TexB = "forrest_ground_01.jpg", TexPath = "rocky_trail.jpg", TexPlaza = "pavingstones009.jpg",
            TexRock = "aerial_rocks_02.jpg", RockTint = new Color(0.78f, 0.78f, 0.74f), RockHeight = 20f,
            TileA = 5f, TileB = 8f, BAmount = 0.30f, Tint = new Color(0.60f, 0.64f, 0.56f), PathWidth = 5f,
            Palette = { ["Green"] = C("#3d6a2b"), ["DarkGreen"] = C("#2c5223") },
            DagSus = new Decor(1f, 9f, 15f, "Kart_Cam") { Dag = true, Ton = new Color(0.72f, 0.78f, 0.70f) }, DagAralik = 11f,
            Count = 1700,
            EdgeDecors = new[]
            {
                new Decor(3.0f, 0.45f, 0.8f, "Meshy_Cimen_Yesil_a", "Meshy_Cimen_Basak_a") { Small = true, Edge = true },
                new Decor(1.0f, 0.4f, 0.8f, "Kit_TasYosun") { Small = true, Edge = true, Rock = true },
            },
            Decors = new[]
            {
                // Meshy fotoğraf kartları (Doga/Bitki/Meshy_*; _a/_b/_c üç farklı açıdan çekilmiş görüntü): gerçekçi huş ve
                // yapraklı ağaç, üç çeşit çimen. Kameraya dönen tek dörtgen (2 üçgen).
                new Decor(2.6f, 8.0f, 12.0f, "Meshy_Koru_a", "Meshy_Koru_b", "Meshy_Koru_c") { Tree = true },
                new Decor(1.6f, 9.0f, 13.0f, "Meshy_Hus_a", "Meshy_Hus_b", "Meshy_Hus_c") { Tree = true },
                // Yavuz'un Tripo modelleri (0.69.0, tools/meshy/kizil_kaya.py ile Kit_ OBJ): kadim ağaç (yapraklı, gerçek 3B, 7 bin üçgen).
                new Decor(0.12f, 13.0f, 17.0f, "Kit_KadimAgac") { Tree = true },
                // Tripo HD modelleri (0.142.0, tools/tripo/dekor_hazirla.py): granit, devrik ağaç, yıkık duvar.
                new Decor(0.45f, 1.2f, 3.8f, "Kit_Granit") { Rock = true },
                new Decor(0.15f, 4.5f, 7.0f, "Kit_Devrik"),
                new Decor(0.06f, 3.5f, 5.0f, "Kit_YikikDuvar"),
                new Decor(5.0f, 0.85f, 1.3f, "Meshy_Cimen_Yesil_a", "Meshy_Cimen_Yesil_b", "Meshy_Cimen_Yesil_c", "Meshy_Cimen_Basak_a", "Meshy_Cimen_Basak_b", "Meshy_Cimen_Basak_c") { Small = true },
                new Decor(0.4f, 1.6f, 2.4f, "Kit_KutukBos", "Kit_Kutuk"),
                new Decor(1.4f, 0.7f, 1.1f, "Kit_CicekMor", "Kit_CicekBeyaz") { Small = true },   // kart çimen kapalı: 0.8 → 1.4
            },
        },
        new Theme
        {
            CimenSerpme = 13f,
            Key = "orman", RefGround = C("#2f4a26"),
            TexA = "grass001.jpg", TexB = "brown_mud_leaves_01.jpg", TexPath = "forest_ground_04.jpg",
            TexRock = "aerial_rocks_02.jpg", RockTint = new Color(0.62f, 0.66f, 0.58f), RockHeight = 24f,
            TileA = 5f, TileB = 6f, BAmount = 0.50f, TintB = new Color(0.62f, 0.78f, 0.74f), Tint = new Color(0.56f, 0.60f, 0.52f), PathWidth = 5f,
            Palette = { ["Green"] = C("#2a5627"), ["DarkGreen"] = C("#1d4121") },
            DagSus = new Decor(1f, 10f, 17f, "Kart_Cam") { Dag = true, Ton = new Color(0.68f, 0.76f, 0.70f) }, DagAralik = 9f,
            Count = 1700, Groves = 55, GroveRadius = 32f, GroveShare = 0.85f, KartSinir = 6, PeriHalkasi = 130,
            Hucre = 64f, KucukOran = 0.6f,   // ormanda 80 m ötedeki eğrelti ağaçların arasında zaten seçilmiyor
            EdgeDecors = new[]
            {
                new Decor(3.0f, 0.5f, 0.85f, "Meshy_Cimen_Yesil_a", "Meshy_Cimen_Basak_a") { Small = true, Edge = true },
                new Decor(1.2f, 0.4f, 0.8f, "Kit_TasYosun") { Small = true, Edge = true, Rock = true },
            },
            Decors = new[]
            {
                // Çam (Poly Haven Fir Tree 01, CC0; tools/meshy/kart_ciz.py): ormanın asıl ağacı, dokusunda dört çeşit.
                new Decor(4.2f, 11.0f, 18.0f, "Kart_Cam") { Tree = true, Ton = new Color(0.68f, 0.76f, 0.70f) },
                new Decor(3.4f, 10.0f, 14.0f, "Meshy_Koru_a", "Meshy_Koru_b", "Meshy_Koru_c") { Tree = true },
                new Decor(1.2f, 10.0f, 14.0f, "Meshy_Hus_a", "Meshy_Hus_b", "Meshy_Hus_c") { Tree = true },
                // Meshy "Whispering Wetland Grove" ağaçları (gerçek 3B, dokulu): yosunlu yaşlı ağaç, kuru ağaç.
                new Decor(0.35f, 11.0f, 15.0f, "Kit_BatakAgac") { Tree = true },
                new Decor(0.35f, 9.0f, 13.0f, "Kit_BatakKuru") { Tree = true },
                // Yavuz'un Tripo modelleri (0.69.0): kadim ağaç ve kökleri kemer olmuş ağaç (altından geçilir, ölçek = genişlik).
                new Decor(0.25f, 13.0f, 17.0f, "Kit_KadimAgac") { Tree = true },
                new Decor(0.1f, 9.0f, 12.0f, "Kit_AgacKemer"),
                new Decor(0.5f, 1.4f, 4.0f, "Kit_Granit") { Rock = true },
                new Decor(0.45f, 5.0f, 8.0f, "Kit_Devrik"),
                new Decor(0.08f, 3.5f, 5.0f, "Kit_YikikDuvar"),
                new Decor(3.6f, 0.9f, 1.35f, "Meshy_Cimen_Yesil_a", "Meshy_Cimen_Yesil_b", "Meshy_Cimen_Yesil_c", "Meshy_Cimen_Basak_a", "Meshy_Cimen_Basak_b", "Meshy_Cimen_Basak_c") { Small = true },
                // Meshy "Enchanted Forest Mosaic" orman tabanı süsleri (dokulu 3B): mantarlar, eğrelti, çiçekler, yosunlu taş, kütükler.
                new Decor(0.6f, 1.6f, 2.6f, "Kit_TasYosun") { Rock = true },
                new Decor(0.8f, 1.6f, 3.2f, "Kit_Kutuk", "Kit_KutukBos"),
                new Decor(1.2f, 0.6f, 1.1f, "Kit_MantarKirmizi", "Kit_MantarMor", "Kit_MantarTuruncu") { Small = true },
                new Decor(2.0f, 1.4f, 2.2f, "Kit_Egrelti_a", "Kit_Egrelti_b") { Small = true, Yerine = true },   // kart çimen kapalı: 1.2 → 2.0
                new Decor(0.6f, 0.7f, 1.0f, "Kit_CicekBeyaz", "Kit_CicekMor") { Small = true },
            },
        },
        new Theme
        {
            CimenSerpme = 12f,
            Key = "bataklik", RefGround = C("#3a4a30"),
            TexA = "brown_mud_02.jpg", TexB = "mud_forest.jpg", TexPath = "forest_ground_04.jpg",
            TexRock = "mossy_rock.jpg", RockTint = new Color(0.62f, 0.64f, 0.56f), RockHeight = 18f,
            TileA = 6f, TileB = 7f, BAmount = 0.30f, Water = 0.30f, SigSu = 0.16f, Tint = new Color(0.66f, 0.70f, 0.62f), PathWidth = 4.5f,
            Palette = { ["Green"] = C("#4a5628"), ["DarkGreen"] = C("#3a4423"), ["Wood"] = C("#4a3a2c") },
            DagSus = new Decor(1f, 8f, 14f, "Kart_Cam") { Dag = true, Ton = new Color(0.62f, 0.62f, 0.46f) }, DagAralik = 13f,
            Count = 1900, Groves = 50, GroveRadius = 26f, GroveShare = 0.7f, PeriHalkasi = 70,
            Hucre = 64f, KucukOran = 0.6f,
            EdgeDecors = new[]
            {
                new Decor(3.0f, 0.55f, 0.9f, "Meshy_Cimen_Kuru_a", "Meshy_Cimen_Basak_a") { Small = true, Edge = true },
                new Decor(1.0f, 0.4f, 0.8f, "Kit_TasYosun") { Small = true, Edge = true, Rock = true },
            },
            Decors = new[]
            {
                // Meshy "Whispering Wetland Grove": söğüt, yosunlu bataklık ağacı, kuru ağaç (dokulu 3B, 2-4 bin üçgen).
                new Decor(2.0f, 9.0f, 12.0f, "Kit_Sogut") { Tree = true },
                new Decor(1.4f, 11.0f, 15.0f, "Kit_BatakAgac") { Tree = true },
                new Decor(2.0f, 8.0f, 13.0f, "Kit_BatakKuru") { Tree = true },
                // Yavuz'un Tripo modelleri (0.69.0): ağaç kemer ve kafatası süslü kabile totemi (sunak; ölçek = boy).
                new Decor(0.08f, 9.0f, 12.0f, "Kit_AgacKemer"),
                new Decor(0.03f, 5.0f, 6.5f, "Kit_Sunak"),
                new Decor(0.25f, 1.2f, 3.0f, "Kit_Granit") { Rock = true },
                new Decor(0.5f, 4.5f, 7.5f, "Kit_Devrik"),
                new Decor(3.2f, 1.0f, 1.5f, "Meshy_Cimen_Kuru_a", "Meshy_Cimen_Kuru_b", "Meshy_Cimen_Kuru_c", "Meshy_Cimen_Basak_a", "Meshy_Cimen_Basak_b", "Meshy_Cimen_Basak_c") { Small = true },
                new Decor(0.8f, 1.6f, 3.2f, "Kit_Kutuk", "Kit_KutukBos"),
                new Decor(0.8f, 0.6f, 1.0f, "Kit_MantarKirmizi", "Kit_MantarMor", "Kit_MantarTuruncu") { Small = true },
                new Decor(1.6f, 1.3f, 2.0f, "Kit_Egrelti_a", "Kit_Egrelti_b") { Small = true, Yerine = true },   // kart çimen kapalı: 0.6 → 1.6
            },
        },
        new Theme
        {
            CimenSerpme = 22f,
            Key = "kanyon", RefGround = C("#8a4a2a"),
            TexA = "red_sand.jpg", TexB = "cracked_red_ground.jpg", TexPath = "rocky_trail.jpg", Saturation = 0.72f, PathBright = 0.72f,
            TexRock = "cliff_side.jpg", TileRock = 12f, RockTint = new Color(0.92f, 0.78f, 0.70f), RockHeight = 14f,
            TileA = 6f, TileB = 7f, BAmount = 0.40f, Tint = new Color(0.80f, 0.72f, 0.68f), PathWidth = 6f, Ortu = C("#b8825a"),
            Palette = { ["Green"] = C("#5f7a3a"), ["Wood"] = C("#6a4a34") },
            Hucre = 64f, Count = 1100, Groves = 25, GroveRadius = 20f, GroveShare = 0.3f,
            EdgeDecors = new[]
            {
                new Decor(2.0f, 0.45f, 0.8f, "Meshy_Cimen_Kuru_a", "Meshy_Cimen_Kuru_b") { Small = true, Edge = true },
                new Decor(1.0f, 0.4f, 0.8f, "Kit_Kumtasi") { Small = true, Edge = true, Rock = true },
            },
            Decors = new[]
            {
                // Meshy kumtaşı kayaları (Doga/Bitki/Kit_Kizil*; tools/meshy/kizil_kaya.py). Büyük sütunlar, kemerler ve
                // dikili taşlar rastgele değil, yaylaların ve kanyon duvarlarının dibine kümeler halinde: RockFormations.cs.
                new Decor(2.0f, 1.4f, 3.4f, "Kit_Kumtasi") { Rock = true },
                new Decor(0.7f, 2.4f, 4.6f, "Kit_KizilKayrak"),   // kayrak uçuruma konmaz (dik durur), yalnız düzlükte
                new Decor(0.5f, 3.5f, 7.0f, "Kit_Kumtasi") { Rock = true },
                new Decor(0.8f, 6.0f, 9.0f, "Kit_KuruAgac") { Tree = true },
                new Decor(1.4f, 0.9f, 1.3f, "Meshy_Cimen_Kuru_a", "Meshy_Cimen_Kuru_b", "Meshy_Cimen_Kuru_c") { Small = true },
                new Decor(0.025f, 5.0f, 6.5f, "Kit_Sunak"),   // kabile totemi (Tripo, 0.69.0)
            },
        },
        new Theme
        {
            // Kül Dağları (id 6, seviye 34-60): kül kaplı kara toprak, kömürleşmiş ağaçlar, kara bazalt kayalar,
            // çukurlarda akkor lav gölleri (zemin.gdshader water_glow). Dokular var olanların soldurulup karartılmışı.
            CimenSerpme = 28f,
            Key = "kul", RefGround = C("#3a3430"),
            TexA = "brown_mud_02.jpg", TexB = "cracked_red_ground.jpg", TexPath = "rocky_trail.jpg",
            Saturation = 0.22f, PathBright = 0.70f,
            TexRock = "cliff_side.jpg", TileRock = 11f, RockTint = new Color(0.46f, 0.42f, 0.40f), RockHeight = 12f,
            TileA = 7f, TileB = 8f, BAmount = 0.35f, Tint = new Color(0.70f, 0.65f, 0.61f), PathWidth = 6f, Ortu = C("#5e636c"),
            Water = 0.28f, WaterColor = new Color(1.0f, 0.36f, 0.06f), WaterGlow = 1.8f,   // Water: sunucu lav.go lavMiktar ile aynı
            DecorTint = new Color(0.40f, 0.36f, 0.34f),
            Palette = { ["Wood"] = C("#2a2220"), ["Green"] = C("#3a3530"), ["DarkGreen"] = C("#2c2824"), ["Rock"] = C("#2c2826") },
            Hucre = 64f, Count = 1000, Groves = 22, GroveRadius = 22f, GroveShare = 0.45f,
            EdgeDecors = new[]
            {
                new Decor(1.2f, 0.45f, 0.75f, "Meshy_Cimen_Kuru_a", "Meshy_Cimen_Kuru_b") { Small = true, Edge = true },
                new Decor(1.0f, 0.4f, 0.8f, "Kit_Bazalt") { Small = true, Edge = true, Rock = true, Ton = BazaltTonu },
            },
            Decors = new[]
            {
                // Bazalt ve yanık ağaç kendi renginde (BazaltTonu, DecorTint'i geri alır); kanyon kayrakları DecorTint ile kararır.
                new Decor(2.2f, 1.4f, 3.6f, "Kit_Bazalt") { Rock = true, Ton = BazaltTonu },
                new Decor(0.8f, 2.4f, 4.6f, "Kit_KizilKayrak"),
                new Decor(0.7f, 3.5f, 8.0f, "Kit_Bazalt") { Rock = true, Ton = BazaltTonu },
                new Decor(0.5f, 2.2f, 3.6f, "Kit_KizilSivri") { Rock = true },
                // Yanmış orman: yanık çam (Tripo HD, 0.142.0) ve kömürleşmiş gövdeler.
                new Decor(1.8f, 7.0f, 12.0f, "Kit_YanikAgac") { Tree = true, Ton = BazaltTonu },
                new Decor(0.7f, 1.6f, 3.0f, "Kit_Kutuk", "Kit_KutukBos"),
                new Decor(0.9f, 0.8f, 1.2f, "Meshy_Cimen_Kuru_a", "Meshy_Cimen_Kuru_b", "Meshy_Cimen_Kuru_c") { Small = true },
            },
        },
    };

    public static Theme ThemeFor(int mapId, Color ground)
    {
        switch (mapId)
        {
            case KaleSahnesi.MapId: return KaleSahnesi.Tema;   // renge göre seçime (Themes) katılmaz
            case 1: return Themes[0];
            case 2: return Themes[1];
            case 3: return Themes[2];
            case Yontu.Kanyon: case Yontu.Kul: return Yontu.Tema(mapId);   // elle yontulan araziler (Yontu.cs)
        }
        Theme best = Themes[0];
        float bd = float.MaxValue;
        foreach (var t in Themes)
        {
            var g = t.RefGround;
            float d = (g.R - ground.R) * (g.R - ground.R) + (g.G - ground.G) * (g.G - ground.G) + (g.B - ground.B) * (g.B - ground.B);
            if (d < bd) { bd = d; best = t; }
        }
        return best;
    }

    // ---------------------------------------------------------------- zemin

    static Shader _groundShader;
    static ImageTexture _noise;
    static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

    /// Tek seferde üretilen, dikişsiz tekrar eden gri gürültü dokusu (zemindeki lekeler ve su için).
    public static Texture2D Noise()
    {
        if (_noise != null) return _noise;
        NoiseHazirla();
        _noiseImg = _noiseIs.Result;
        var img = (Image)_noiseImg.Duplicate();
        img.GenerateMipmaps();
        _noise = ImageTexture.CreateFromImage(img);
        return _noise;
    }

    static System.Threading.Tasks.Task<Image> _noiseIs;

    /// Gürültüyü arka planda hesaplamaya başlar (~0,1 sn sürer, ilk harita kurulurken yükleme ekranını dondurmasın).
    public static void NoiseHazirla() => _noiseIs ??= System.Threading.Tasks.Task.Run(NoiseHesapla);

    static Image NoiseHesapla()
    {
        var fn = new FastNoiseLite
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = 0.006f,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = 4,
            Seed = 1337,
        };
        var img = fn.GetSeamlessImage(512, 512);
        img.Convert(Image.Format.L8);
        // Kontrastı aç: 0..1 aralığını kullansın.
        float lo = 1f, hi = 0f;
        for (int y = 0; y < 512; y++)
        for (int x = 0; x < 512; x++) { float v = img.GetPixel(x, y).R; lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
        for (int y = 0; y < 512; y++)
        for (int x = 0; x < 512; x++)
        {
            float v = (img.GetPixel(x, y).R - lo) / Mathf.Max(0.001f, hi - lo);
            img.SetPixel(x, y, new Color(v, v, v));
        }
        return img;
    }

    public static Texture2D Tex(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        if (_tex.TryGetValue(file, out var t)) return t;
        t = ResourceLoader.Exists(TexDir + file) ? GD.Load<Texture2D>(TexDir + file) : null;
        _tex[file] = t;
        return t;
    }

    /// Renk dokusunun normal + pürüzlülük dokusu (<ad>_nor.jpg); yoksa null (gölgelendirici düz normal, pürüzlülük 1 kullanır).
    static Texture2D NorTex(string file) =>
        string.IsNullOrEmpty(file) ? null : Tex(System.IO.Path.GetFileNameWithoutExtension(file) + "_nor.jpg");

    public static Material GroundMaterial(Theme th, Rect2 area, Vector2? plaza, float plazaRadius, bool crossRoads)
    {
        _groundShader ??= ZeminSade.Yukle("res://Doga/zemin.gdshader");
        var m = new ShaderMaterial { Shader = _groundShader };
        m.SetShaderParameter("tex_a", Tex(th.TexA));
        m.SetShaderParameter("tex_b", Tex(th.TexB) ?? Tex(th.TexA));
        m.SetShaderParameter("tex_path", Tex(th.TexPath) ?? Tex(th.TexA));
        m.SetShaderParameter("tex_plaza", Tex(th.TexPlaza) ?? Tex(th.TexPath) ?? Tex(th.TexA));
        // Normal + pürüzlülük (Doga/Zemin/<ad>_nor.jpg: rg normal, b pürüzlülük); yalnız Orta/Yüksek'te yakında okunur.
        // Renk dokusu yedeğe düştüyse normali de aynı yedekten (renkle normal aynı dokudan gelsin).
        m.SetShaderParameter("tex_a_n", NorTex(th.TexA));
        m.SetShaderParameter("tex_b_n", NorTex(Tex(th.TexB) != null ? th.TexB : th.TexA));
        var path = Tex(th.TexPath) != null ? th.TexPath : th.TexA;
        m.SetShaderParameter("tex_path_n", NorTex(path));
        m.SetShaderParameter("tex_plaza_n", NorTex(Tex(th.TexPlaza) != null ? th.TexPlaza : path));
        m.SetShaderParameter("noise_tex", Noise());
        m.SetShaderParameter("tile_a", th.TileA);
        m.SetShaderParameter("tile_b", th.TileB);
        m.SetShaderParameter("tile_path", th.TilePath);
        m.SetShaderParameter("b_amount", th.BAmount);
        m.SetShaderParameter("b_tint", new Vector3(th.TintB.R, th.TintB.G, th.TintB.B));
        m.SetShaderParameter("tint", new Vector3(th.Tint.R, th.Tint.G, th.Tint.B));
        if (th.Ortu is { } ortu) { m.SetShaderParameter("ortu_ton", ortu); m.SetShaderParameter("ortu_guc", th.OrtuGuc); }
        m.SetShaderParameter("water_amount", th.Water);
        m.SetShaderParameter("su_sig", th.SigSu);
        if (th.WaterColor.HasValue)
        {
            var wc = th.WaterColor.Value;
            m.SetShaderParameter("water_color", new Vector3(wc.R, wc.G, wc.B));
        }
        m.SetShaderParameter("water_glow", th.WaterGlow);
        var rockTex = Tex(th.TexRock);
        if (rockTex != null)
        {
            m.SetShaderParameter("tex_rock", rockTex);
            m.SetShaderParameter("tile_rock", th.TileRock);
            m.SetShaderParameter("rock_tint", new Vector3(th.RockTint.R, th.RockTint.G, th.RockTint.B));
            m.SetShaderParameter("rock_height", th.RockHeight);
            m.SetShaderParameter("rock_amount", 1f);
            m.SetShaderParameter("tex_rock_n", NorTex(th.TexRock));
        }
        m.SetShaderParameter("saturation", th.Saturation);
        m.SetShaderParameter("path_bright", th.PathBright);
        m.SetShaderParameter("rough_min", th.PuruzAlt);
        m.SetShaderParameter("water_rough", th.SuPuruz);
        if (th.YolTonu is { } yt) m.SetShaderParameter("path_tint", new Vector3(yt.R / th.Tint.R, yt.G / th.Tint.G, yt.B / th.Tint.B));
        var center = plaza ?? area.GetCenter();
        m.SetShaderParameter("path_center", center);
        m.SetShaderParameter("path_width", th.PathWidth);
        m.SetShaderParameter("path_ns", 1f);
        m.SetShaderParameter("path_ew", crossRoads ? 1f : 0f);
        m.SetShaderParameter("path_z_range", new Vector2(area.Position.Y - 50, area.End.Y + 50));
        if (plaza.HasValue)
        {
            m.SetShaderParameter("plaza_center", plaza.Value);
            m.SetShaderParameter("plaza_radius", plazaRadius);
        }
        return m;
    }

    /// Gölgelendiricideki su lekeleriyle aynı yerleri bulmak için gürültü dokusu C#'ta da okunur (nilüferler).
    static Image _noiseImg;
    public static float NoiseAt(Vector2 p, float scale, float offset)
    {
        if (_noiseImg == null) Noise();
        float u = p.X * scale + offset, v = p.Y * scale + offset;
        u -= Mathf.Floor(u); v -= Mathf.Floor(v);
        return _noiseImg.GetPixel((int)(u * 511.99f), (int)(v * 511.99f)).R;
    }

    // Doga/arazi_ortak.gdshaderinc hash12/vnoise ve zemin_ortak.gdshaderinc'teki lav alanının C# eşi.
    static float Fract(float x) => x - Mathf.Floor(x);
    static float Hash12(float x, float y)
    {
        float a = Fract(x * 0.1031f), b = Fract(y * 0.1031f), c = Fract(x * 0.1031f);
        float d = a * (b + 33.33f) + b * (c + 33.33f) + c * (a + 33.33f);   // dot(p3, p3.yzx + 33.33)
        a += d; b += d; c += d;
        return Fract((a + b) * c);
    }
    static float VNoise(float x, float y)
    {
        float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
        float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
        float i0x = Mathf.PosMod(ix, 289f), i0y = Mathf.PosMod(iy, 289f);
        float i1x = Mathf.PosMod(ix + 1f, 289f), i1y = Mathf.PosMod(iy + 1f, 289f);
        return Mathf.Lerp(Mathf.Lerp(Hash12(i0x, i0y), Hash12(i1x, i0y), ux),
                          Mathf.Lerp(Hash12(i0x, i1y), Hash12(i1x, i1y), ux), uy);
    }
    static float LavAlani(Vector2 p) =>
        VNoise(p.X * 0.012f, p.Y * 0.012f) * 0.6f + VNoise(p.X * 0.03f + 3.1f, p.Y * 0.03f + 3.1f) * 0.28f
        + VNoise(p.X * 0.11f + 5.3f, p.Y * 0.11f + 5.3f) * 0.12f;

    // ---------------------------------------------------------------- bitkiler

    static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

    /// Modeli yükler ve malzemelerini telefona uygun (mat, tek renk) malzemelerle değiştirir. Tema paleti renkleri değiştirir.
    /// Sonra hepsi ortak toon stiline çevrilir (Stil.cs; MultiMesh örnek rengi korunur).
    public static Mesh Model(string name, Theme th, Color? rock)
    {
        string key = th.Key + "/" + name;
        if (_meshes.TryGetValue(key, out var cached)) return cached;
        string path = ModelDir + name + ".obj";
        if (!ResourceLoader.Exists(path)) { _meshes[key] = null; return null; }
        var src = GD.Load<Mesh>(path);
        if (src == null) { _meshes[key] = null; return null; }
        // Dokusuz (düz renkli, low-poly) süs haritaya konmaz: Yavuz'un kararı, 17.12.2026. Haritada yalnız Meshy
        // dokulu modeller durur; dokusuz kalabilecek tek şey yaratıklardır (MonsterView.cs).
        for (int s = 0; s < src.GetSurfaceCount(); s++)
            if ((src.SurfaceGetMaterial(s) as BaseMaterial3D)?.AlbedoTexture == null)
            {
                GD.PrintErr($"[Doğa] dokusuz model haritaya konmadı: {name}");
                _meshes[key] = null;
                return null;
            }
        var mesh = (Mesh)src.Duplicate();
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            var old = mesh.SurfaceGetMaterial(s) as BaseMaterial3D;
            if (old?.AlbedoTexture != null && (name.StartsWith("Kit_Egrelti") || name.StartsWith("Kit_Cicek")))
            {
                mesh.SurfaceSetMaterial(s, YaprakMat(old.AlbedoTexture, name.StartsWith("Kit_Cicek")));
                continue;
            }
            if (old?.AlbedoTexture != null && name.StartsWith("Kit_"))
            {
                // Meshy kit parçası (Doga/Bitki/Kit_*): gerçek 3B, ortak doku atlası; kart değil.
                var km = Ruzgarli(name, Stil.Cevir(KitMat(old.AlbedoTexture), Stil.Tur.Doga));
                if (name.StartsWith("Kit_Mantar") && km is ShaderMaterial isikli)
                {
                    km = isikli = (ShaderMaterial)isikli.Duplicate();
                    var ir = MantarIsigi(name).SrgbToLinear() * 2.6f;
                    isikli.SetShaderParameter("gece_isik", new Vector3(ir.R, ir.G, ir.B));
                }
                mesh.SurfaceSetMaterial(s, km);
                continue;
            }
            if (old?.AlbedoTexture != null)
            {
                // Fotoğraf kartı (Meshy ağaç/çimen): kendi dokusu, saydam yerler kesilir, iki yüzü de çizilir.
                // Çimen kartları da yakında sönmez (Yavuz, 19.12.2026: sık yakın çimen kaldırıldı).
                mesh.SurfaceSetMaterial(s, Ruzgarli(name, Stil.Cevir(CardMat(old.AlbedoTexture), Stil.Tur.Doga)));
                continue;
            }
            string mname = old?.ResourceName ?? "";
            int dot = mname.IndexOf('.');
            if (dot > 0) mname = mname.Substring(0, dot);
            Color c = old != null ? old.AlbedoColor.LinearToSrgb().Darkened(0.12f) : new Color(0.5f, 0.5f, 0.5f);
            if (th.Palette.TryGetValue(mname, out var pc)) c = pc;
            if (mname == "Rock" && rock.HasValue) c = rock.Value;
            mesh.SurfaceSetMaterial(s, Stil.Cevir(SharedMat(c), Stil.Tur.Doga));
        }
        _meshes[key] = mesh;
        return mesh;
    }

    // Rüzgârda sallanan ağaçlar ve gücü (Stil/ruzgar.gdshaderinc). Kemer ağaç kaya gibi kalındır, sallanmaz.
    static readonly Dictionary<string, float> Sallanan = new()
    {
        ["Kit_KadimAgac"] = 0.7f, ["Kit_Sogut"] = 1.2f, ["Kit_BatakAgac"] = 0.8f, ["Kit_KuruAgac"] = 0.4f, ["Kit_BatakKuru"] = 0.5f, ["Kit_YanikAgac"] = 0.3f, ["Meshy_Koru"] = 1f, ["Meshy_Hus"] = 1f, ["Kart_Cam"] = 0.7f,
        ["Kit_AgacKemer"] = 0f,
    };
    static readonly Dictionary<(ulong, float), Material> _ruzgarMats = new();

    /// Huş ve koru kartları (_a, _b, _c): aynı dörtgen, aynı 2×2'lik doku, yalnız dokudaki yerleri ayrı. Üçü tek MultiMesh'te
    /// çizilir (üç çizim çağrısı yerine bir); hangi görüntü olduğu örneğin kendi verisinde (toon_kart.gdshader → cesit).
    static bool KartAgac(string name) => name.StartsWith("Meshy_Koru") || name.StartsWith("Meshy_Hus");

    /// Kartın dokudaki yeri, _a'ya göre: b sağında, c altında.
    static Color KartYeri(string name) => name[^1] switch { 'b' => new Color(0.5f, 0f, 0f, 0f), 'c' => new Color(0f, 0.5f, 0f, 0f), _ => new Color(0f, 0f, 0f, 0f) };

    /// Ağaç modeliyse malzemenin sallanan kopyası (aynı malzemeyi kaya ve kütük de kullanır; onlar sallanmaz).
    static Material Ruzgarli(string name, Material m)
    {
        if (name.StartsWith("Meshy_") && name.LastIndexOf('_') > 6) name = name.Substring(0, name.LastIndexOf('_'));   // _a, _b, _c
        if (m is not ShaderMaterial sm || !Sallanan.TryGetValue(name, out float guc)) return m;
        if (_ruzgarMats.TryGetValue((m.GetInstanceId(), guc), out var r)) return r;
        var d = (ShaderMaterial)sm.Duplicate();
        d.SetShaderParameter("ruzgar", guc);
        if (name.StartsWith("Kit_") && d.Shader?.ResourcePath == Stil.ShaderPath) d.Shader = GD.Load<Shader>(Stil.AgacPath);   // kamerayla karakterin arasında seyrelir
        if (name == "Kart_Cam") d.SetShaderParameter("atlas", 4f);   // dokuda yan yana dört çam
        if (KartAgac(name)) d.SetShaderParameter("cesit", 1f);
        return _ruzgarMats[(m.GetInstanceId(), guc)] = d;
    }

    /// Önceki haritanın model, doku ve malzemelerini bırakır (HaritaYukleyici.cs).
    public static void Bosalt()
    {
        _ruzgarMats.Clear();
        _tex.Clear();
        _meshes.Clear();
        _mats.Clear();
        _kitMats.Clear();
        _yaprakMats.Clear();
        _cardMats.Clear();
    }

    /// Temanın zemin dokuları ve süs modelleri: yükleme ekranı bunları arka planda okur.
    public static IEnumerable<string> Dosyalar(Theme th)
    {
        foreach (var t in new[] { th.TexA, th.TexB, th.TexPath, th.TexRock, th.TexPlaza })
        {
            if (string.IsNullOrEmpty(t)) continue;
            yield return TexDir + t;
            yield return TexDir + System.IO.Path.GetFileNameWithoutExtension(t) + "_nor.jpg";
        }
        if (th.DagSus != null) foreach (var m in th.DagSus.Models) yield return ModelDir + m + ".obj";
        foreach (var liste in new[] { th.Decors, th.EdgeDecors })
            if (liste != null)
                foreach (var d in liste)
                    if (KartCimen || !KartCimenMi(d))
                        foreach (var m in d.Models) yield return ModelDir + m + ".obj";
    }

    static readonly Dictionary<Color, StandardMaterial3D> _mats = new Dictionary<Color, StandardMaterial3D>();
    static StandardMaterial3D SharedMat(Color c)
    {
        if (_mats.TryGetValue(c, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoColor = c,
            Roughness = 0.92f,
            MetallicSpecular = 0.2f,
            VertexColorUseAsAlbedo = true,   // MultiMesh örnek rengi (her ağaç biraz farklı ton)
        };
        _mats[c] = m;
        return m;
    }

    static readonly Dictionary<Texture2D, StandardMaterial3D> _kitMats = new Dictionary<Texture2D, StandardMaterial3D>();
    static StandardMaterial3D KitMat(Texture2D tex)
    {
        if (_kitMats.TryGetValue(tex, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoTexture = tex,
            Roughness = 0.9f,
            MetallicSpecular = 0.2f,
            VertexColorUseAsAlbedo = true,   // MultiMesh örnek rengi (her ağaç biraz farklı ton)
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        };
        // Kabartma (tools/meshy/kit_kabartma.py): dokunun yanında <ad>_normal.jpg varsa. Temas gölgesi renge işlidir.
        string nor = tex.ResourcePath.GetBaseName() + "_normal.jpg";
        if (ResourceLoader.Exists(nor))
        {
            m.NormalEnabled = true;
            m.NormalTexture = GD.Load<Texture2D>(nor);
        }
        _kitMats[tex] = m;
        return m;
    }

    static readonly Dictionary<Texture2D, ShaderMaterial> _yaprakMats = new();

    /// Eğrelti gibi saydam kenarlı, kıvrık yapraklı bitki (tools/meshy/egrelti_uret.py): şehir ağaçlarının yaprak malzemesi.
    static ShaderMaterial YaprakMat(Texture2D tex, bool cicek)
    {
        if (_yaprakMats.TryGetValue(tex, out var m)) return m;
        m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/Agac/agac_yaprak.gdshader") };
        m.SetShaderParameter("albedo_tex", tex);
        m.SetShaderParameter("boy", 1f);
        m.SetShaderParameter("ton", cicek ? new Color(0.94f, 0.94f, 0.94f) : new Color(0.80f, 0.81f, 0.74f));   // eğrelti: açık sarı-yeşil değil koyu yeşil
        m.SetShaderParameter("ruzgar", 4f);   // model alçak (boyu 0,4): sallanma boyun karesiyle azalır
        return _yaprakMats[tex] = m;
    }

    static readonly Dictionary<Texture2D, StandardMaterial3D> _cardMats = new Dictionary<Texture2D, StandardMaterial3D>();
    static StandardMaterial3D CardMat(Texture2D tex)
    {
        if (_cardMats.TryGetValue(tex, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoTexture = tex,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.45f,
            AlphaAntialiasingMode = BaseMaterial3D.AlphaAntiAliasing.AlphaToCoverage,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            // Kart hep kameraya döner (yalnız Y ekseninde): yukarıdan bakınca da çarpı gibi görünmez.
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            BillboardKeepScale = true,
            Roughness = 1f,
            MetallicSpecular = 0.1f,
            VertexColorUseAsAlbedo = true,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        };
        _cardMats[tex] = m;
        return m;
    }

    /// Düz kart çimenler (Meshy_Cimen_*, kameraya dönen tek dörtgen) haritaya konsun mu. Yavuz 19.12.2026: "3B olmayan
    /// çimenler çok kötü duruyor" — gerçek 3B çimen modeli gelene kadar kapalı. Açılırsa tema ağırlıkları olduğu gibi döner.
    public static bool KartCimen = false;
    static bool KartCimenMi(Decor d) => d.Models.Length > 0 && d.Models[0].StartsWith("Meshy_Cimen");

    public const float CellSize = 256f;
    public const float EdgeCell = 128f;

    /// Zemindeki boyalı yolun yeri (GroundMaterial'a verilenle aynı): yol kenarı süsleri bunun kenarına dizilir.
    public struct PathInfo
    {
        public Vector2 Center;      // kuzey-güney yolu x = Center.X, doğu-batı yolu z = Center.Y
        public float Width;
        public bool EastWest;       // doğu-batı yolu da var mı (şehirli harita)
        public Vector2 ZRange;      // kuzey-güney yolunun uzandığı z aralığı
        public TerrainMap Arazi;    // yontulan arazi: yollar kıvrılır, uzaklıkları arazi dosyasından (TerrainMap.YolUzakligi)
    }

    /// zemin.gdshader'daki yolun kıvrımı: wob = (nMid - 0.5) * 6, nMid = gürültü(p * 0.013 + 0.31).
    static float PathWobble(Vector2 p) => (NoiseAt(p, 0.013f, 0.31f) - 0.5f) * 6f;

    /// Bataklık suyunun alanı (zemin_ortak.gdshaderinc → w): 1 - Water'ı geçtiği yer su. y: zeminin yüksekliği.
    public static float SuAlani(Vector2 p, float y) =>
        NoiseAt(p, 0.0035f, 0f) * 0.55f + NoiseAt(p, 0.013f, 0.31f) * 0.45f - Mathf.Clamp(y, -2.5f, 3f) * 0.12f;

    /// Sığ su (zemin_ortak.gdshaderinc → su_sig): 0'ı geçtiği yer su. w: SuAlani.
    static float SigSuAlani(Theme th, Vector2 p, float w) =>
        w + (VNoise(p.X * 0.13f + 9f, p.Y * 0.13f + 9f) * 0.6f + VNoise(p.X * 0.41f + 4f, p.Y * 0.41f + 4f) * 0.4f - 0.5f) * 0.45f - (1f - th.Water - th.SigSu);

    /// Bu nokta bataklık suyunun içinde mi (ayak sesi ve sudaki halkalar).
    public static bool Suda(int mapId, float x, float z)
    {
        if (mapId != 3) return false;
        var (th, p) = (ThemeFor(3, Colors.Black), new Vector2(x, z));
        float w = SuAlani(p, WorldBuilder.GroundHeight(x, z));
        return w > 1f - th.Water || SigSuAlani(th, p, w) > 0.01f;
    }

    /// Çimen bu noktada ne kadar gür (0..1; Cimen.cs): yolda ve suda bitmez, ikinci dokunun (yaprak, çamur) lekelerinde
    /// seyrekleşir. zemin_ortak.gdshaderinc'teki yol, su ve leke hesabının C# eşi. y: zeminin yüksekliği.
    public static float CimenPayi(Theme th, Vector2 p, in PathInfo yol, float y)
    {
        float buyuk = NoiseAt(p, 0.0035f, 0f), kucuk = NoiseAt(p, 0.06f, 0.77f);
        float k = 1f - 0.6f * Mathf.SmoothStep(1f - th.BAmount - 0.08f, 1f - th.BAmount + 0.08f, buyuk * 0.65f + kucuk * 0.35f);
        if (yol.Arazi is { } ar)
        {
            // Yontulan arazi (Yontu.cs): yol ve sıvı dosyadan; ot nehrin kıyısında gür, kuru yerde seyrek.
            float lx = p.X - ar.OffX;
            if (ar.Sivi(lx, p.Y)) return 0f;
            float yesil = th.WaterGlow > 0f ? 0f : ar.ZeminTonu(lx, p.Y);
            k = th.WaterGlow > 0f ? k * (1f - Mathf.SmoothStep(0.25f, 0.5f, ar.ZeminTonu(lx, p.Y))) : Mathf.Max(k * 0.45f, yesil);
            return k * Mathf.SmoothStep(yol.Width * 0.5f - 0.2f, yol.Width * 0.5f + 2.2f, ar.YolUzakligi(lx, p.Y) + (kucuk - 0.5f) * 1.4f);
        }
        if (th.Water > 0f)
        {
            float w = SuAlani(p, y);
            k *= 1f - Mathf.SmoothStep(1f - th.Water - 0.05f, 1f - th.Water, w);
            if (th.SigSu > 0f)
            {
                float s = SigSuAlani(th, p, w);   // içinde ot bitmez, kıyısında saz gibi uzar
                k *= 1f - Mathf.SmoothStep(0f, 0.035f, s);
                k *= 1f + 1.1f * Mathf.SmoothStep(-0.09f, -0.01f, s);
            }
        }
        if (yol.Width > 0f)
        {
            float wob = PathWobble(p), d = float.MaxValue;
            if (p.Y > yol.ZRange.X && p.Y < yol.ZRange.Y) d = Mathf.Abs(p.X - yol.Center.X + wob);
            if (yol.EastWest) d = Mathf.Min(d, Mathf.Abs(p.Y - yol.Center.Y + wob));
            k *= Mathf.SmoothStep(yol.Width * 0.5f - 0.2f, yol.Width * 0.5f + 2.2f, d + (kucuk - 0.5f) * 1.4f);
        }
        return k;
    }

    /// Mantarın gece ışığı: yer kızarınca lav gibi duruyordu, o yüzden soğuk renkler ve bir altın sarısı.
    static Color MantarIsigi(string model) => model switch { "Kit_MantarMor" => new Color(0.60f, 0.45f, 1f), "Kit_MantarKirmizi" => new Color(0.25f, 0.92f, 0.85f), _ => new Color(0.95f, 0.80f, 0.40f) };

    /// Haritaya süsleri saçar. keepOut: bu noktaya true dönen yerlere hiçbir şey konmaz (yol, geçit, şehir).
    public static void Scatter(Node3D parent, Theme th, Rect2 area, float density, ulong seed, Color? rockColor,
        System.Func<Vector2, Decor, bool> keepOut, IList<Vector2> extraGroves = null, TerrainMap terrain = null,
        List<Vector3> trees = null, PathInfo? path = null)
    {
        var rnd = new RandomNumberGenerator { Seed = seed };
        float total = 0;
        foreach (var d in th.Decors) total += d.Weight;
        int n = (int)(th.Count * (density > 0 ? density : 1f));
        // (model, parça, yol kenarı mı) → örnekler
        var buckets = new Dictionary<(string, int, bool), List<(Transform3D, Color, Color)>>();
        var decorOf = new Dictionary<(string, bool, bool), Decor>();
        int ng = Mathf.Max(1, th.Groves), ne = extraGroves?.Count ?? 0;
        var groves = new Vector2[ng + ne];
        for (int g = 0; g < ne; g++) groves[ng + g] = extraGroves[g];
        for (int g = 0; g < ng; g++)
            groves[g] = new Vector2(area.Position.X + rnd.RandfRange(40, area.Size.X - 40), area.Position.Y + rnd.RandfRange(40, area.Size.Y - 40));
        int placed = 0, fazla = 0;
        var kartSayisi = new Dictionary<(int, int), int>();
        int edgeLine = 0;   // yol kenarı dizilirken 1: kuzey-güney yolu, 2: doğu-batı yolu

        bool Put(Vector2 p, Decor dec)
        {
            if (!KartCimen && KartCimenMi(dec)) return false;
            if (p.X < area.Position.X + 6 || p.X > area.End.X - 6 || p.Y < area.Position.Y + 6 || p.Y > area.End.Y - 6) return false;
            if (terrain is { Yontu: true })
            {
                if (terrain.Sivi(p.X - terrain.OffX, p.Y)) return false;
            }
            else if (dec.Water || th.WaterGlow > 0f)
            {
                // Nilüfer: gölgelendiricideki su lekesiyle aynı gürültü (yaklaşık). Lavın içine ise hiçbir şey konmaz.
                // Lav (Kül Dağları) gölgelendiricideki gibi pürüzsüz hesaplanmış gürültüden (LavAlani); yol çevresindeki
                // indirim burada yok (yol yanında lav yerine süssüz birkaç boşluk kalabilir, lavın içine yine bir şey konmaz).
                bool lav = th.WaterGlow > 0f;
                float w = lav ? LavAlani(p) : NoiseAt(p, 0.0035f, 0f) * 0.55f + NoiseAt(p, 0.013f, 0.31f) * 0.45f;
                if (terrain != null) w -= Mathf.Clamp(terrain.SurfaceLocal(p.X - terrain.OffX, p.Y), -2.5f, 3f) * (lav ? 0.04f : 0.12f);
                if (dec.Water && w < 1f - th.Water + 0.06f) return false;
                if (!dec.Water && w > 1f - th.Water - 0.08f) return false;
            }
            if (keepOut(p, dec)) return false;
            // Yerine: çeşit sayısı değişse de haritadaki diziliş aynı kalır (rastgele dizisi harcanmaz).
            string model = dec.Models[dec.Yerine ? (Mathf.Abs((int)(p.X * 7f) + (int)(p.Y * 11f)) % dec.Models.Length) : rnd.RandiRange(0, dec.Models.Length - 1)];
            float s = rnd.RandfRange(dec.MinScale, dec.MaxScale);
            var basis = new Basis(Vector3.Up, rnd.RandfRange(0, Mathf.Tau)).Scaled(new Vector3(s, s, s));
            int cell;
            if (dec.Edge)
                // Yol kenarı süsleri yol boyunca 128 m'lik parçalarda (EdgeCell), yolun iki yanı aynı parçada (tek çizim).
                // Görünürlük mesafesi parçanın ortasından ölçülür: 256 m'lik parçada kameranın yanındaki kenar da kaybolurdu.
                cell = path?.Arazi != null ? (int)((p.X - area.Position.X) / EdgeCell) + 100 * (int)((p.Y - area.Position.Y) / EdgeCell)
                    : edgeLine == 2 ? 100000 + (int)((p.X - area.Position.X) / EdgeCell) : (int)((p.Y - area.Position.Y) / EdgeCell);
            else
            {
                // Küçükler th.Hucre'lik, ağaç ve kayalar onun iki katı parçalarda (az çizim çağrısı).
                float h = dec.Small ? th.Hucre : Mathf.Min(CellSize, th.Hucre * 2f);
                int cols = Mathf.CeilToInt(area.Size.X / h), rows = Mathf.CeilToInt(area.Size.Y / h);
                cell = Mathf.Clamp((int)((p.X - area.Position.X) / h), 0, cols - 1)
                       + Mathf.Clamp((int)((p.Y - area.Position.Y) / h), 0, rows - 1) * cols;
            }
            float v = rnd.RandfRange(0.85f, 1.12f);
            var tintC = new Color(v * rnd.RandfRange(0.96f, 1.04f), v, v * rnd.RandfRange(0.94f, 1.02f)) * th.DecorTint * (dec.Ton ?? Colors.White);
            if (dec.Dag) cell += 1000000;   // aynı modeli düzlükte de kullanan temada ayrı parça (gölgesiz)
            // Küçük parçalı temada (orman, bataklık) mantar, çiçek ve eğreltinin parça başına tek çeşidi olur: her çeşit ayrı
            // çizim çağrısıydı. Sayıları ve yerleri aynı; rastgele dizisi yukarıda harcandı, öbür süsler kaymaz.
            if (dec.Small && !dec.Edge && th.Hucre < CellSize) model = dec.Models[cell % dec.Models.Length];
            var kart = new Color(0f, 0f, 0f, 0f);
            if (KartAgac(model)) { kart = KartYeri(model); model = model[..^1] + "a"; }
            var bkey = (model, cell, dec.Edge);
            if (!buckets.TryGetValue(bkey, out var list)) buckets[bkey] = list = new List<(Transform3D, Color, Color)>();
            float y = dec.Water ? 0.02f : -0.05f;
            if (terrain != null)
            {
                float lx = p.X - terrain.OffX;
                y += terrain.SurfaceLocal(lx, p.Y);
                // Yamaçta gövde havada kalmasın: en alçak köşeye otur.
                float r = dec.Small ? 0.3f : Mathf.Min(0.8f * s, 2.5f); // büyük ölçekli kart ağaçlar çok gömülmesin
                y = Mathf.Min(y, Mathf.Min(Mathf.Min(terrain.SurfaceLocal(lx - r, p.Y), terrain.SurfaceLocal(lx + r, p.Y)),
                    Mathf.Min(terrain.SurfaceLocal(lx, p.Y - r), terrain.SurfaceLocal(lx, p.Y + r))) - 0.05f);
                if (dec.Rock)
                {
                    // Kaya yamaca otursun: yüzey normaline göre eğ.
                    var n = terrain.NormalLocal(lx, p.Y);
                    var tilt = new Basis(new Quaternion(Vector3.Up, n));
                    basis = tilt * basis;
                }
            }
            if (th.KartSinir > 0 && dec.Tree && !model.StartsWith("Kit_"))
            {
                var kare = (Mathf.FloorToInt((p.X - area.Position.X) / 20f), Mathf.FloorToInt((p.Y - area.Position.Y) / 20f));
                kartSayisi.TryGetValue(kare, out int kac);
                if (kac >= th.KartSinir) { fazla++; return true; }   // konmuş sayılır: yerine başka yere ağaç aranmasın
                kartSayisi[kare] = kac + 1;
            }
            list.Add((new Transform3D(basis, new Vector3(p.X, y, p.Y)), tintC, kart));
            if (dec.Tree) trees?.Add(new Vector3(p.X, y, p.Y));   // ışık huzmeleri ağaç aralarına (IsikHuzmesi.cs)
            decorOf[(model, dec.Edge, dec.Dag)] = dec;
            return true;
        }

        for (int i = 0; i < n * 4 && placed < n; i++)
        {
            float r = rnd.Randf() * total;
            Decor dec = th.Decors[0];
            foreach (var d in th.Decors) { if (r < d.Weight) { dec = d; break; } r -= d.Weight; }
            // Kart çimen kapalıyken onun payı boş kalır (yerine öbür süsler çoğalmasın: ağaç sayısı aynı kalsın).
            if (!KartCimen && KartCimenMi(dec)) { placed++; continue; }
            Vector2 p;
            if (dec.Tree && rnd.Randf() < th.GroveShare)
            {
                // Koru: merkezin çevresinde (yakına daha sık).
                var g = groves[rnd.RandiRange(0, groves.Length - 1)];
                float ang = rnd.RandfRange(0, Mathf.Tau), rad = th.GroveRadius * Mathf.Sqrt(rnd.Randf()) * rnd.RandfRange(0.6f, 1.2f);
                p = g + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
            }
            else
                p = new Vector2(area.Position.X + rnd.RandfRange(10, area.Size.X - 10), area.Position.Y + rnd.RandfRange(10, area.Size.Y - 10));
            if (dec.Small)
            {
                // Küçük bitkiler 3-5'li öbekler halinde.
                int k = rnd.RandiRange(3, 5), ok = 0;
                for (int j = 0; j < k; j++) if (Put(p + new Vector2(rnd.RandfRange(-2.5f, 2.5f), rnd.RandfRange(-2.5f, 2.5f)), dec)) ok++;
                if (ok > 0) placed++;
            }
            else if (Put(p, dec)) placed++;
        }

        // Seyrek çimen: kart çimen öbekleri (1-3 tutam) haritaya serpilir. Ayrı tohum: öbür süslerin yeri kaymaz.
        Decor cimenDec = null;
        foreach (var d in th.Decors)
            if (d.Small && !d.Edge && d.Models.Length > 0 && d.Models[0].StartsWith("Meshy_Cimen")) { cimenDec = d; break; }
        if (cimenDec != null && th.CimenSerpme > 0f && KartCimen)
        {
            var anaRnd = rnd;
            rnd = new RandomNumberGenerator { Seed = seed ^ 0x51A7C1E3UL };
            int want = (int)(area.Size.X * area.Size.Y / (th.CimenSerpme * th.CimenSerpme));
            for (int i = 0; i < want; i++)
            {
                var p = new Vector2(area.Position.X + rnd.RandfRange(8, area.Size.X - 8), area.Position.Y + rnd.RandfRange(8, area.Size.Y - 8));
                int k = rnd.RandiRange(1, 3);
                for (int j = 0; j < k; j++) Put(p + new Vector2(rnd.RandfRange(-1.2f, 1.2f), rnd.RandfRange(-1.2f, 1.2f)), cimenDec);
            }
            rnd = anaRnd;
        }

        // Dağların dik yamaçlarına ve uçurumlara ek kayalar (dağlar çıplak görünmesin).
        if (terrain != null)
        {
            Decor rockDec = null;
            foreach (var d in th.Decors) if (d.Rock && (rockDec == null || d.MaxScale < rockDec.MaxScale)) rockDec = d;
            if (rockDec != null)
            {
                int want = (int)(th.Count * 0.22f), got = 0;
                for (int i = 0; i < want * 6 && got < want; i++)
                {
                    var p = new Vector2(area.Position.X + rnd.RandfRange(8, area.Size.X - 8), area.Position.Y + rnd.RandfRange(8, area.Size.Y - 8));
                    if (terrain.WalkableLocal(p.X - terrain.OffX, p.Y)) continue;
                    if (keepOut(p, rockDec)) continue;
                    if (Put(p, rockDec)) got++;
                }
            }
        }

        // Dağ yamaçlarına ağaç: uzaktan görünen dağlar ormanla kaplı dursun (oyuncu oraya çıkamaz). Ayrı tohum: öbür süslerin
        // yeri kaymaz. Öbek öbek (gürültü) ve çok dik kayada yok.
        if (terrain != null && th.DagSus != null)
        {
            var anaRnd = rnd;
            rnd = new RandomNumberGenerator { Seed = seed ^ 0xDA6A6ACUL };
            int want = (int)(area.Size.X * area.Size.Y / (th.DagAralik * th.DagAralik));
            for (int i = 0; i < want; i++)
            {
                var p = new Vector2(area.Position.X + rnd.RandfRange(8, area.Size.X - 8), area.Position.Y + rnd.RandfRange(8, area.Size.Y - 8));
                float lx = p.X - terrain.OffX;
                if (terrain.WalkableLocal(lx, p.Y) || terrain.NormalLocal(lx, p.Y).Y < 0.52f) continue;
                if (NoiseAt(p, 0.013f, 0.31f) * 0.6f + NoiseAt(p, 0.06f, 0.77f) * 0.4f < 0.40f) continue;
                Put(p, th.DagSus);
            }
            rnd = anaRnd;
        }

        // Peri halkaları: mantarlar halka olur, geceleri ışıldar. Ayrı tohum: öbür süslerin yeri kaymaz.
        Decor mantar = null;
        foreach (var d in th.Decors) if (d.Models.Length > 0 && d.Models[0].StartsWith("Kit_Mantar")) mantar = d;
        if (mantar != null && th.PeriHalkasi > 0)
        {
            var anaRnd = rnd;
            rnd = new RandomNumberGenerator { Seed = seed ^ 0x9E21A11UL };
            for (int i = 0, got = 0; i < th.PeriHalkasi * 8 && got < th.PeriHalkasi; i++)
            {
                var o = new Vector2(area.Position.X + rnd.RandfRange(20, area.Size.X - 20), area.Position.Y + rnd.RandfRange(20, area.Size.Y - 20));
                // Yarısı yolun yakınında: gece yürüyen görsün.
                if (i % 2 == 0 && path is { Width: > 0f, Arazi: null } py) o.X = py.Center.X + (rnd.Randf() < 0.5f ? -1f : 1f) * rnd.RandfRange(9f, 26f);
                if (keepOut(o, mantar) || terrain != null && (!terrain.WalkableLocal(o.X - terrain.OffX, o.Y) || terrain.NormalLocal(o.X - terrain.OffX, o.Y).Y < 0.93f)) continue;
                float r = rnd.RandfRange(1.8f, 3.2f), bas = rnd.Randf() * Mathf.Tau;
                int k = Mathf.RoundToInt(r * 3.6f);
                for (int j = 0; j < k; j++)
                {
                    if (rnd.Randf() < 0.15f) continue;   // kusursuz çember olmasın
                    float a = bas + Mathf.Tau * (j + rnd.RandfRange(-0.3f, 0.3f)) / k;
                    Put(o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + rnd.RandfRange(-0.25f, 0.25f)), mantar);
                }
                got++;
            }
            rnd = anaRnd;
        }

        // Yol kenarı: boyalı yolun (kıvrımıyla birlikte) iki kenarına küçük taş ve çimen tutamları, 2-3'lü öbekler.
        int edgePlaced = 0;
        if (path.HasValue && th.EdgeDecors != null && th.EdgeDecors.Length > 0 && path.Value.Width > 0f)
        {
            var pi = path.Value;
            float etotal = 0;
            foreach (var d in th.EdgeDecors) etotal += d.Weight;
            float hw = pi.Width * 0.5f;
            Decor PickEdge()
            {
                float r = rnd.Randf() * etotal;
                foreach (var d in th.EdgeDecors) { if (r < d.Weight) return d; r -= d.Weight; }
                return th.EdgeDecors[0];
            }
            // Yolun bir kenarındaki nokta: along yol boyunca konum, side -1/+1, off kenardan dışarı uzaklık.
            // Kıvrım konuma bağlı olduğu için iki adımda bulunur (gölgelendiricinin kenarıyla birkaç cm içinde örtüşür).
            Vector2 EdgePoint(bool ns, float along, float side, float off)
            {
                var c = pi.Center;
                Vector2 q = ns ? new Vector2(c.X, along) : new Vector2(along, c.Y);
                for (int k = 0; k < 2; k++)
                {
                    float w = PathWobble(q);
                    if (ns) q.X = c.X - w + side * (hw + off);
                    else q.Y = c.Y - w + side * (hw + off);
                }
                return q;
            }
            void Line(bool ns, float from, float to)
            {
                edgeLine = ns ? 1 : 2;
                for (float side = -1f; side <= 1f; side += 2f)
                    for (float a = from; a < to; a += th.EdgeEvery * rnd.RandfRange(0.5f, 1.5f))
                    {
                        if (rnd.Randf() < 0.3f) continue;    // ara ara boşluk: dizi gibi görünmesin
                        var dec = PickEdge();
                        int k = rnd.RandiRange(1, 2);
                        for (int j = 0; j < k; j++)
                        {
                            // Yolun kenarından omzun dışına kadar (kenar gürültüyle ±0,7 m oynar; tutamlar yolun ortasına düşmesin).
                            var p = EdgePoint(ns, a + rnd.RandfRange(-0.6f, 0.6f), side, rnd.RandfRange(0.2f, 1.6f));
                            if (Put(p, dec)) edgePlaced++;
                        }
                    }
            }
            if (pi.Arazi is { } ar)
            {
                // Kıvrılan yollar: kenar şeridine düşen rastgele noktalar.
                for (int i = 0; i < 14000; i++)
                {
                    var p = new Vector2(area.Position.X + rnd.RandfRange(8, area.Size.X - 8), area.Position.Y + rnd.RandfRange(8, area.Size.Y - 8));
                    float d = ar.YolUzakligi(p.X - ar.OffX, p.Y);
                    if (d > hw + 0.3f && d < hw + 2.2f && Put(p, PickEdge())) edgePlaced++;
                }
            }
            else
            {
            float z0 = Mathf.Max(area.Position.Y, pi.ZRange.X), z1 = Mathf.Min(area.End.Y, pi.ZRange.Y);
            Line(true, z0, z1);
            if (pi.EastWest) Line(false, area.Position.X, area.End.X);
            }
        }

        int inst = 0;
        foreach (var kv in buckets) inst += kv.Value.Count;
        // Mantar öbeklerinin gece yere vuran ışığı: 3 m'den yakın mantarlar tek ışık.
        var isiltilar = new List<(Vector3 yer, Vector3 normal, Color renk, float boy)>();
        foreach (var kv in buckets)
        {
            if (!kv.Key.Item1.StartsWith("Kit_Mantar")) continue;
            var renk = MantarIsigi(kv.Key.Item1);
            int ilk = isiltilar.Count;
            foreach (var (t, _, _) in kv.Value)
            {
                bool yakin = false;
                for (int i = ilk; i < isiltilar.Count && !yakin; i++) yakin = isiltilar[i].yer.DistanceSquaredTo(t.Origin) < 9f;
                if (!yakin) isiltilar.Add((t.Origin + Vector3.Up * 0.16f, terrain?.NormalLocal(t.Origin.X - terrain.OffX, t.Origin.Z) ?? Vector3.Up, renk, 7f));
            }
        }
        YapayIsik.Isiltilar(parent, "MantarIsigi", isiltilar);
        GD.Print($"[Doğa] {parent.Name} ({th.Key}): {placed} yerleşim, {edgePlaced} yol kenarı, {inst} nesne, {buckets.Count} çizim grubu" + (fazla > 0 ? $", {fazla} ağaç sık koruda atlandı" : ""));
        foreach (var kv in buckets)
        {
            if (kv.Value.Count == 0) continue;
            var mesh = Model(kv.Key.Item1, th, rockColor);
            if (mesh == null) continue;
            var dec = decorOf[(kv.Key.Item1, kv.Key.Item3, kv.Key.Item2 >= 1000000)];
            var items = kv.Value;
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                UseCustomData = KartAgac(kv.Key.Item1),
                Mesh = mesh,
                InstanceCount = items.Count,
            };
            for (int i = 0; i < items.Count; i++)
            {
                mm.SetInstanceTransform(i, items[i].Item1);
                mm.SetInstanceColor(i, items[i].Item2);
                if (mm.UseCustomData) mm.SetInstanceCustomData(i, items[i].Item3);
            }
            var mmi = new MultiMeshInstance3D
            {
                Name = kv.Key.Item1 + "_" + kv.Key.Item2 + (kv.Key.Item3 ? "_kenar" : ""),
                Multimesh = mm,
                CastShadow = dec.Small || dec.Dag ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
                VisibilityRangeEndMargin = 10f,
            };
            // Görünme mesafesi grafik kademesinden (GraphicsQuality.Profiller: SusKucuk / SusAgac / SusKenar).
            GraphicsQuality.SusKaydet(mmi, dec.Edge ? GraphicsQuality.SusTur.Kenar
                : dec.Small ? GraphicsQuality.SusTur.Kucuk : GraphicsQuality.SusTur.Agac, dec.Small && !dec.Edge ? th.KucukOran : 1f);
            if (!dec.Small && !dec.Tree && !dec.Dag) KameraEngel.Izle(mmi);
            if (!dec.Small && !dec.Dag) GolgeVekili.Kur(mmi);
            parent.AddChild(mmi);
        }
    }
}
