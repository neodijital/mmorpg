// Canavar, sandık, can çubuğu, hasar yazısı ve hedef halkası görünümleri.
// Modeli olan canavar ve sandık 3B modelle (res://Canavarlar/), olmayanlar basit şekillerle çizilir.
// Canavar modeli eklemek için: res://Canavarlar/<kod>.glb (kod: server/data/canavarlar.yaml'daki "kod").
// Meshy modelleri iskeletsizdir: yürüme, saldırı, darbe ve ölüm hareketi kodla verilir (MonsterView._Process).
// Modelde AnimationPlayer varsa (KayKit, Quaternius, Mixamo) hareketler onun animasyonlarıyla oynatılır;
// animasyon adları MonsterView.AnimAdlari tablosuyla eşlenir. Kaynaklar ve lisanslar: Canavarlar/KAYNAKLAR.md.
// Mixamo'dan alınan animasyonlar Canavarlar/mixamo/<model>/ klasöründen okunur (MonsterView.MixamoYukle).
// Bütün modeller yüklenirken ortak toon stiline çevrilir (Stil.cs).
// Bir modeli başka canavarlarda renk/boy farkıyla kullanmak için MonsterView.Models tablosuna satır ekle.

using Godot;
using Mmo.Net.Proto;

static class Mat
{
    /// Modeli ortak toon stiline çevirir (Stil.Uygula'nın kısayolu): canavar, karakter, NPC, bina, doğa hep buradan.
    public static void Toon(Node model, Stil.Tur tur, Color? tint = null) => Stil.Uygula(model, tur, tint);

    public static StandardMaterial3D Solid(Color c, float rough = 0.8f) =>
        new StandardMaterial3D { AlbedoColor = c, Roughness = rough };

    public static StandardMaterial3D Unshaded(Color c, bool noDepth = true) => new StandardMaterial3D
    {
        AlbedoColor = c,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = c.A < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        NoDepthTest = noDepth,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        BillboardKeepScale = true,
        RenderPriority = 10,
    };

    public static MeshInstance3D Part(Node3D parent, Mesh mesh, Material m, Vector3 pos, Vector3? rotDeg = null)
    {
        mesh.SurfaceSetMaterial(0, m);
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos };
        if (rotDeg.HasValue) mi.RotationDegrees = rotDeg.Value;
        parent.AddChild(mi);
        return mi;
    }
}

/// Canavarın görünüşü: 3B model (res://Canavarlar/) ya da basit şekiller, üstüne kodla verilen hareket.
public partial class MonsterView : Node3D
{
    public const string ModelDir = "res://Canavarlar/";

    /// Model kaydı. File: Canavarlar/ içindeki .glb (uzantısız). K: modelin dosyadaki boyuna çarpan
    /// (yaml'daki "boyut" bunun da üstüne çarpılır). Tint: dokuya çarpılan renk (aynı modelin koyu/açık türleri).
    /// Kind: hareket biçimi (dort: dört ayaklı, bocek: örümcek/akrep, iki: iki ayaklı).
    /// Wide: modeli yana (X ve Z) bu kadar genişletir (şişko boss).
    /// Boy: 0 değilse model K yerine bu boya (m) ölçeklenir (dosyadaki ölçeği farklı hazır paketler için).
    /// Yol: Canavarlar/ dışındaki tam yol (ör. karakter paketi). Doku: Quaternius karakter dokusu takılsın.
    /// Yuru/Kos: animasyonlu modelde yürüme/koşu klibinin dosyadaki ölçekte gittiği yol (m/sn). Verilirse klip hızı
    /// canavarın gerçek hızına uydurulur (ayak kaymaz) ve hızlı giderken koşu klibine geçilir. mixamo_canavar.py yazar.
    record ModelInfo(string File, float K, string Kind, Color? Tint = null, float Wide = 1f,
        float Boy = 0f, string Yol = null, bool Doku = false, float Yuru = 0f, float Kos = 0f);

    // Modellerin dosyadaki boyu (m): domuz 1,0; çekiçli goblin 1,2; çürük zombi 2,0; kara cam muhafız 1,9; kurt 1,3; ayı 1,6; örümcek 0,9; goblin 1,4; taş dev 3,0;
    // alev kartalı 1,6; kara cam akrebi 0,9; harpi 1,8; ateş semenderi 0,7; trol 2,0; ork savaşçısı 1,8; ork okçusu 1,7;
    // taş golem 2,0; ogre 2,0; kobra 0,9.
    static readonly System.Collections.Generic.Dictionary<string, ModelInfo> Models = new()
    {
        ["yaban_domuzu"] = new("yaban_domuzu", 1.0f, "dort"),
        ["boz_kurt"] = new("boz_kurt", 0.8f, "dort", new Color(0.66f, 0.65f, 0.62f)),
        ["suru_lideri_kurt"] = new("boz_kurt", 0.8f, "dort", new Color(0.42f, 0.4f, 0.38f)),
        ["dev_orumcek"] = new("dev_orumcek", 1.0f, "bocek"),
        ["boz_ayi"] = new("boz_ayi", 0.8f, "dort"),
        ["kara_ayi"] = new("boz_ayi", 0.8f, "dort", new Color(0.38f, 0.33f, 0.32f)),
        // Orman Goblini 0.61.0'dan beri Tripo modeli (çekiçli, 1,2 m); goblin okçusu, şamanı ve kralı eski Meshy goblinini kullanır.
        ["orman_goblini"] = new("goblin_cekicli", 1.0f, "iki"),
        ["goblin_okcusu"] = new("orman_goblini", 1.0f, "iki", new Color(0.85f, 1f, 0.8f)),
        ["goblin_samani"] = new("orman_goblini", 1.0f, "iki", new Color(0.85f, 0.75f, 1f)),
        ["goblin_krali"] = new("orman_goblini", 1.0f, "iki", new Color(1.15f, 1.0f, 0.75f)),
        // Taş Dev 0.94.0'dan beri Mixamo iskeletli ve animasyonlu (Creature Pack: bekleme, yürüme, koşu, yumruk, ölüm).
        ["tas_dev"] = new("tas_dev", 0.8f, "iki", Yuru: 1.89f, Kos: 3.38f),
        // Aralık 2026'nın ikinci model paketi (modeller dosyada son boylarında, K = 1):
        ["alev_kartali"] = new("alev_kartali", 1.0f, "iki"),
        ["kara_cam_akrebi"] = new("kara_cam_akrebi", 1.0f, "bocek"),
        ["kum_akrebi"] = new("kara_cam_akrebi", 1.0f, "bocek", new Color(0.95f, 0.8f, 0.6f)),
        ["dev_akrep"] = new("kara_cam_akrebi", 1.0f, "bocek", new Color(1.3f, 0.9f, 0.65f)),
        ["harpi"] = new("harpi", 1.0f, "iki", new Color(1.1f, 0.95f, 1.1f)),
        ["kanyon_akbabasi"] = new("harpi", 1.0f, "iki", new Color(1.5f, 1.15f, 0.9f)),
        ["ates_semenderi"] = new("ates_semenderi", 1.0f, "dort", new Color(1.35f, 0.75f, 0.45f)),
        ["yasli_semender"] = new("ates_semenderi", 1.0f, "dort", new Color(1.2f, 0.55f, 0.35f)),
        ["bataklik_trolu"] = new("bataklik_trolu", 1.0f, "iki", new Color(0.85f, 1.0f, 0.8f)),
        ["trol_sefi"] = new("bataklik_trolu", 1.0f, "iki", new Color(0.7f, 0.78f, 0.62f)),
        ["ork_savascisi"] = new("ork_savascisi", 1.0f, "iki"),
        ["ork_savas_beyi"] = new("ork_savascisi", 1.0f, "iki", new Color(1.15f, 1.0f, 0.75f)),
        ["ork_okcusu"] = new("ork_okcusu", 1.0f, "iki"),
        // Aralık 2026 üçüncü paket (Yavuz'un yüklediği modeller, istemci 0.61.0):
        // Çürük Zombi: Meshy "Corpulent Fiend" (dosyada 2,0 m); Kara Cam Muhafız ve Kolosu: Mixamo "Mutant" (1,9 m, camgöbeği kristal pençeler).
        ["curuk_zombi"] = new("curuk_zombi", 0.95f, "iki"),
        ["kara_cam_muhafiz"] = new("kara_cam_muhafiz", 0.85f, "iki"),
        ["kara_cam_kolosu"] = new("kara_cam_muhafiz", 0.85f, "iki", new Color(0.8f, 0.75f, 0.95f)),
        // Aralık 2026 dördüncü paket (Yavuz'un Tripo modelleri, istemci 0.69.0): taş golem (dosyada 2,0 m),
        // ogre (2,0 m), kobra (başı kalkık, 0,9 m). Kül Dağları'nın golem/devleri taş golemin renk tonlarıdır.
        ["komur_golemi"] = new("tas_golem", 1.0f, "iki", new Color(0.62f, 0.6f, 0.58f)),
        ["lav_golemi"] = new("tas_golem", 1.0f, "iki", new Color(1.3f, 0.82f, 0.62f)),
        ["lav_devi"] = new("tas_golem", 1.0f, "iki", new Color(1.35f, 0.74f, 0.52f)),
        ["volkan_devi"] = new("tas_golem", 1.0f, "iki", new Color(0.82f, 0.62f, 0.55f)),
        ["kul_devi"] = new("ogre", 1.0f, "iki", new Color(0.78f, 0.77f, 0.76f)),
        ["su_yilani"] = new("kobra", 1.4f, "bocek", new Color(0.62f, 0.95f, 1.05f)),
        // Jungle etkinliğinin yaratıkları (istemci 0.47.0): var olan modeller orman/çamur tonlarında.
        ["jungle_kertenkele"] = new("ates_semenderi", 1.4f, "dort", new Color(0.55f, 1.15f, 0.5f)),
        ["jungle_orumcek"] = new("dev_orumcek", 1.0f, "bocek", new Color(0.6f, 1.1f, 0.55f)),
        ["jungle_trol"] = new("bataklik_trolu", 1.0f, "iki", new Color(0.85f, 0.75f, 0.5f)),
        ["jungle_akrep"] = new("kara_cam_akrebi", 1.0f, "bocek", new Color(1.6f, 1.9f, 0.7f)),
        ["jungle_tas_muhafiz"] = new("tas_dev", 0.8f, "iki", new Color(0.7f, 1.0f, 0.62f), Yuru: 1.89f, Kos: 3.38f),
        ["jungle_harpi"] = new("harpi", 1.0f, "iki", new Color(0.7f, 1.15f, 1.0f)),
        ["kabile_savascisi"] = new("ork_savascisi", 1.0f, "iki", new Color(0.9f, 0.75f, 0.6f)),
        ["kabile_okcusu"] = new("ork_okcusu", 1.0f, "iki", new Color(0.9f, 0.8f, 0.65f)),
        ["kabile_sefi"] = new("ork_savascisi", 1.0f, "iki", new Color(1.25f, 0.7f, 0.5f)),
        // Jungle Fat Warrior: trol modeli, yana 1,7 kat geniş (şişko), boyut 3,2 ile ~6,4 m.
        ["jungle_fat_warrior"] = new("bataklik_trolu", 1.0f, "iki", new Color(0.9f, 0.85f, 0.6f), 1.7f),
        // Animasyonlu hazır modeller (Adım 3, CC0; Canavarlar/KAYNAKLAR.md). Boyları yaml'daki "boyut" ile çarpılır.
        ["gulyabani"] = new("kaykit/iskelet_minion", 1f, "iki", new Color(0.78f, 0.95f, 0.8f), Boy: 1.7f),
        ["ocak_hortlagi"] = new("kaykit/iskelet_rogue", 1f, "iki", new Color(1.15f, 0.78f, 0.6f), Boy: 1.9f),
        ["lanetli_ustabasi"] = new("kaykit/iskelet_warrior", 1f, "iki", new Color(0.95f, 0.8f, 0.75f), Boy: 1.9f),
        // Sinsi Tilki: Quaternius'un animasyonlu kurdu, küçük ve turuncuya boyalı (paketteki tilki animasyonsuz ve yan yatık).
        ["sinsi_tilki"] = new("quaternius/kurt", 1f, "dort", new Color(1.35f, 0.5f, 0.18f), Boy: 1.3f,
            Yol: "res://Canavarlar/quaternius/kurt.fbx"),
        ["kul_yarasasi"] = new("quaternius/yarasa", 1f, "iki", new Color(0.65f, 0.55f, 0.55f), Boy: 1.2f,
            Yol: "res://Canavarlar/quaternius/yarasa.fbx"),
        ["ejder_yavrusu"] = new("quaternius/ejder", 1f, "dort", new Color(1.15f, 0.7f, 0.6f), Boy: 1.6f,
            Yol: "res://Canavarlar/quaternius/ejder.fbx"),
        ["haydut_ciragi"] = new("Rogue", 1f, "iki", null, Boy: 1.75f, Yol: "res://Karakterler/Kaynak/Rogue.fbx", Doku: true),
        ["haydut_reisi"] = new("Rogue", 1f, "iki", new Color(1.2f, 1.05f, 0.8f), 1.15f, Boy: 1.6f,
            Yol: "res://Karakterler/Kaynak/Rogue.fbx", Doku: true),
    };

    /// Animasyon adı eşleme tablosu: hangi paketin hangi adı hangi harekete karşılık gelir. "Armature|Idle" gibi
    /// önekler atılır, büyük/küçük harf bakılmaz; ilk bulunan kullanılır. Yeni paket gelince buraya ad eklemek yeter.
    static readonly (string Rol, string[] Adlar)[] AnimAdlari =
    {
        ("idle", new[] { "idle", "idle_a", "idle_b", "unarmed_idle", "flying_idle", "idle_combat", "attacking_idle", "bekle" }),
        ("walk", new[] { "walk", "walking_a", "walking", "walk_forward", "fly", "flying", "yuru" }),
        ("run", new[] { "run", "running_a", "running", "gallop", "run_forward", "kos" }),
        ("attack", new[] { "attack", "1h_melee_attack_chop", "dagger_attack", "unarmed_melee_attack_punch_a", "bite_front",
            "bite", "punch", "sword_attack", "headbutt", "kick", "attack_1", "saldiri" }),
        ("hit", new[] { "hit", "hit_a", "hitreact", "hit_reaction", "recievehit", "receivehit", "hitrecieve", "damage", "darbe" }),
        ("death", new[] { "death", "death_a", "die", "dead", "dying", "olum" }),
    };

    /// Mixamo klasörü: Canavarlar/mixamo/<model>/model.fbx (kostümlü, "With Skin") ve aynı klasörde
    /// bekle/yuru/kos/saldiri/darbe/olum.fbx ("Without Skin"). Hepsi aynı Mixamo iskeletini kullanır.
    public const string MixamoDir = "res://Canavarlar/mixamo/";
    static readonly string[] MixamoAnimlar = { "bekle", "yuru", "kos", "saldiri", "darbe", "olum" };

    static readonly System.Collections.Generic.Dictionary<string, PackedScene> Cache = new();

    public static PackedScene LoadModel(string file)
    {
        if (Cache.TryGetValue(file, out var ps)) return ps;
        string path = file.StartsWith("res://") ? file : ModelDir + file + ".glb";
        ps = ResourceLoader.Exists(path) ? ResourceLoader.Load<PackedScene>(path) : null;
        Cache[file] = ps;
        return ps;
    }

    /// Modelin bütün yüzeylerine renk çarpanı verir (malzemenin kopyasıyla; aynı modeli kullanan diğerleri etkilenmez).
    public static void Tint(Node n, Color c)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                if (mi.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D bm)
                {
                    var d = (BaseMaterial3D)bm.Duplicate();
                    d.AlbedoColor = bm.AlbedoColor * c;
                    mi.SetSurfaceOverrideMaterial(i, d);
                }
        foreach (var ch in n.GetChildren()) Tint(ch, c);
    }

    public float Height { get; private set; } = 1.5f;
    /// Geliştirici vitrini için: sunucu olmadan yürüme hareketi.
    public bool DemoWalk;
    Node3D _body;   // ölünce yan yatan kök
    Node3D _pose;   // yürüme/saldırı/darbe hareketi bunun üstünde
    string _kind = "";
    float _len = 1f;            // gövde boyu (m): saldırı atılımı bununla ölçülür
    double _t, _attackT = -1, _hitT = -1, _deadT = -1;
    float _walk;                // 0..1 yürüme karışımı
    bool _dead;
    float _phase;
    float _k = 1f;              // modelin ölçeği (K × boyut)
    float _wide = 1f;           // yana genişlik çarpanı (ModelInfo.Wide)
    AnimationPlayer _anim;      // modelin kendi animasyonları (yoksa hareket kodla)
    readonly System.Collections.Generic.Dictionary<string, string> _roller = new();
    double _actionUntil;        // saldırı/darbe animasyonu bitene kadar yürüme/bekleme beklesin
    string _loco;
    float _yuru, _kos;          // klibin dosyadaki yürüme/koşu hızı (ModelInfo.Yuru/Kos)
    float _hiz;                 // canavarın ölçülen yatay hızı (m/sn, yumuşatılmış)
    Vector3 _sonYer;
    bool _sonYerVar;
    /// Hareketi modelin animasyonlarıyla mı oynatıyor (vitrin ve test için).
    public bool Animasyonlu => _anim != null;

    public void Setup(MonsterDef def)
    {
        foreach (var c in GetChildren()) c.QueueFree();
        float s = def?.Scale > 0 ? def.Scale : 1f;
        var color = GameDB.ParseColor(def?.Color, new Color(0.5f, 0.4f, 0.3f));
        _body = new Node3D { Name = "Govde" };
        AddChild(_body);
        _pose = new Node3D { Name = "Hareket" };
        _body.AddChild(_pose);
        _kind = "";
        _phase = GD.Randf() * 10f;   // aynı sürüdekiler aynı anda adım atmasın

        string id = def?.Id ?? "";
        var info = Models.TryGetValue(id, out var mi) ? mi : new ModelInfo(id, 1f, def?.Shape == "insansi" || def?.Shape == "dev" ? "iki" : "dort");
        _wide = info.Wide;
        _anim = null;
        _roller.Clear();
        _loco = null;
        _yuru = info.Yuru;
        _kos = info.Kos;
        _sonYerVar = false;
        var mixamo = def != null ? MixamoYukle(info.File) : null;
        if (def != null && (mixamo != null || LoadModel(info.Yol ?? info.File) is PackedScene))
        {
            var m = mixamo ?? LoadModel(info.Yol ?? info.File).Instantiate<Node3D>();
            // Blender'dan gelen FBX'lerde sahnenin ışığı ve kamerası da olabilir: oyuna girmesin.
            foreach (var x in m.FindChildren("*", "", true, false))
                if (x is Light3D or Camera3D) x.Free();
            _pose.AddChild(m);
            if (info.Doku) CharacterView.ApplyTextures(m, false);
            Stil.Uygula(m, Stil.Tur.Canavar, info.Tint);   // ortak toon stili + türün renk tonu
            var box = Bounds(m);
            float k = info.K * s;
            if (info.Boy > 0) k = info.Boy * s / Mathf.Max(box.Size.Y, 0.01f);
            else if (mixamo != null && LoadModel(info.File) is PackedScene asil)
            {
                // Mixamo'nun FBX'i başka ölçekte gelir: asıl (Meshy) modelin boyuna getir.
                var t = asil.Instantiate<Node3D>();
                k = Bounds(t).Size.Y * info.K * s / Mathf.Max(box.Size.Y, 0.01f);
                t.Free();
            }
            _k = k;
            _pose.Scale = new Vector3(k * _wide, k, k * _wide);
            Height = box.Size.Y * k;
            _len = Mathf.Max(box.Size.Z, box.Size.X) * k * _wide;
            _kind = info.Kind;
            AnimHazirla(m);
            return;
        }
        _pose = _body;
        var mat = Mat.Solid(color);
        var dark = Mat.Solid(color.Darkened(0.35f));
        var eye = Mat.Solid(new Color(1f, 0.85f, 0.2f), 0.3f);
        switch (def?.Shape)
        {
            case "domuz":
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.8f, 0.7f, 1.3f) }, mat, new Vector3(0, 0.6f, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.6f, 0.55f, 0.5f) }, dark, new Vector3(0, 0.7f, 0.8f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.08f, 0.08f, 0.25f) }, Mat.Solid(Colors.White), new Vector3(0.2f, 0.55f, 1.1f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.08f, 0.08f, 0.25f) }, Mat.Solid(Colors.White), new Vector3(-0.2f, 0.55f, 1.1f));
                Legs(dark, 0.3f, 0.45f, 0.35f);
                Height = 1.3f;
                break;
            case "kurt":
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.55f, 0.6f, 1.4f) }, mat, new Vector3(0, 0.85f, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.45f, 0.45f, 0.6f) }, mat, new Vector3(0, 1.15f, 0.9f));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(0.15f, 0.25f, 0.1f) }, dark, new Vector3(0.14f, 1.48f, 0.8f));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(0.15f, 0.25f, 0.1f) }, dark, new Vector3(-0.14f, 1.48f, 0.8f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 0.7f) }, dark, new Vector3(0, 1f, -0.95f), new Vector3(-25, 0, 0));
                Legs(dark, 0.22f, 0.55f, 0.55f);
                Height = 1.7f;
                break;
            case "orumcek":
                Mat.Part(_body, new SphereMesh { Radius = 0.55f, Height = 0.8f }, mat, new Vector3(0, 0.6f, -0.3f));
                Mat.Part(_body, new SphereMesh { Radius = 0.32f, Height = 0.5f }, dark, new Vector3(0, 0.55f, 0.4f));
                Mat.Part(_body, new SphereMesh { Radius = 0.06f, Height = 0.12f }, eye, new Vector3(0.12f, 0.65f, 0.68f));
                Mat.Part(_body, new SphereMesh { Radius = 0.06f, Height = 0.12f }, eye, new Vector3(-0.12f, 0.65f, 0.68f));
                for (int i = 0; i < 4; i++)
                {
                    float z = 0.35f - i * 0.25f;
                    foreach (int side in new[] { -1, 1 })
                        Mat.Part(_body, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 1.1f }, dark,
                            new Vector3(side * 0.6f, 0.45f, z), new Vector3(0, 0, side * 65));
                }
                Height = 1.3f;
                break;
            case "dev":
                Mat.Part(_body, new CapsuleMesh { Radius = 0.6f, Height = 2.2f }, mat, new Vector3(0, 1.1f, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(1.6f, 0.5f, 0.6f) }, dark, new Vector3(0, 1.75f, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.12f, Height = 0.24f }, eye, new Vector3(0, 2.0f, 0.5f));
                Height = 2.6f;
                break;
            case "kus": // akbaba, harpi: gövde, açık kanatlar, gaga
                Mat.Part(_body, new SphereMesh { Radius = 0.35f, Height = 0.8f }, mat, new Vector3(0, 1.6f, 0), new Vector3(70, 0, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.2f, Height = 0.4f }, dark, new Vector3(0, 1.8f, 0.45f));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(0.12f, 0.25f, 0.12f) }, Mat.Solid(new Color(0.9f, 0.75f, 0.3f)),
                    new Vector3(0, 1.78f, 0.7f), new Vector3(90, 0, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(1.4f, 0.06f, 0.5f) }, dark, new Vector3(0.75f, 1.7f, 0), new Vector3(0, 0, 15));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(1.4f, 0.06f, 0.5f) }, dark, new Vector3(-0.75f, 1.7f, 0), new Vector3(0, 0, -15));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.06f, 1.0f, 0.06f) }, dark, new Vector3(0.12f, 0.6f, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.06f, 1.0f, 0.06f) }, dark, new Vector3(-0.12f, 0.6f, 0));
                Height = 2.1f;
                break;
            case "yilan": // yılan, sülük, solucan: yerde kıvrılan halkalar ve kalkık baş
                for (int i = 0; i < 5; i++)
                    Mat.Part(_body, new SphereMesh { Radius = 0.3f - i * 0.03f, Height = 0.5f - i * 0.05f }, i % 2 == 0 ? mat : dark,
                        new Vector3(Mathf.Sin(i * 1.2f) * 0.35f, 0.22f, -i * 0.4f));
                Mat.Part(_body, new CapsuleMesh { Radius = 0.2f, Height = 0.9f }, mat, new Vector3(0, 0.55f, 0.3f), new Vector3(30, 0, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.24f, Height = 0.36f }, dark, new Vector3(0, 0.95f, 0.5f));
                Mat.Part(_body, new SphereMesh { Radius = 0.05f, Height = 0.1f }, eye, new Vector3(0.1f, 1.0f, 0.7f));
                Mat.Part(_body, new SphereMesh { Radius = 0.05f, Height = 0.1f }, eye, new Vector3(-0.1f, 1.0f, 0.7f));
                Height = 1.3f;
                break;
            case "bocek": // arı, akrep: parçalı gövde, bacaklar, iğne
                Mat.Part(_body, new SphereMesh { Radius = 0.3f, Height = 0.5f }, dark, new Vector3(0, 0.7f, 0.45f));
                Mat.Part(_body, new SphereMesh { Radius = 0.35f, Height = 0.55f }, mat, new Vector3(0, 0.7f, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.42f, Height = 0.7f }, mat, new Vector3(0, 0.75f, -0.55f));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(0.12f, 0.35f, 0.12f) }, dark, new Vector3(0, 1.1f, -0.95f), new Vector3(-40, 0, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.05f, Height = 0.1f }, eye, new Vector3(0.12f, 0.8f, 0.7f));
                Mat.Part(_body, new SphereMesh { Radius = 0.05f, Height = 0.1f }, eye, new Vector3(-0.12f, 0.8f, 0.7f));
                for (int i = 0; i < 3; i++)
                    foreach (int side in new[] { -1, 1 })
                        Mat.Part(_body, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = 0.8f }, dark,
                            new Vector3(side * 0.42f, 0.4f, 0.25f - i * 0.3f), new Vector3(0, 0, side * 55));
                Height = 1.4f;
                break;
            case "bitki": // sarmaşık: yerden çıkan kalın gövde ve yapraklar
                Mat.Part(_body, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.35f, Height = 1.6f }, dark, new Vector3(0, 0.8f, 0));
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.Tau / 5;
                    Mat.Part(_body, new SphereMesh { Radius = 0.35f, Height = 0.25f }, mat,
                        new Vector3(Mathf.Cos(a) * 0.45f, 0.6f + i * 0.22f, Mathf.Sin(a) * 0.45f));
                }
                Mat.Part(_body, new SphereMesh { Radius = 0.3f, Height = 0.5f }, Mat.Solid(new Color(0.75f, 0.2f, 0.35f)), new Vector3(0, 1.75f, 0));
                Height = 2.1f;
                break;
            case "elemental": // buz/ateş/lav: yüzen parlak taşlar
            {
                var glow = new StandardMaterial3D { AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = 0.8f };
                Mat.Part(_body, new SphereMesh { Radius = 0.55f, Height = 1.1f }, glow, new Vector3(0, 1.3f, 0));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.Tau / 4;
                    Mat.Part(_body, new BoxMesh { Size = new Vector3(0.35f, 0.35f, 0.35f) }, dark,
                        new Vector3(Mathf.Cos(a) * 0.8f, 1.2f + (i % 2) * 0.4f, Mathf.Sin(a) * 0.8f), new Vector3(45, i * 30, 45));
                }
                Height = 2.2f;
                break;
            }
            case "iskelet": // ince kemik gövde
            {
                var bone = Mat.Solid(color.Lightened(0.2f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.12f, 0.9f, 0.12f) }, bone, new Vector3(0, 1.15f, 0));
                for (int i = 0; i < 4; i++)
                    Mat.Part(_body, new BoxMesh { Size = new Vector3(0.55f, 0.05f, 0.25f) }, bone, new Vector3(0, 0.95f + i * 0.13f, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.22f, Height = 0.4f }, bone, new Vector3(0, 1.8f, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.05f, Height = 0.1f }, eye, new Vector3(0.08f, 1.82f, 0.18f));
                Mat.Part(_body, new SphereMesh { Radius = 0.05f, Height = 0.1f }, eye, new Vector3(-0.08f, 1.82f, 0.18f));
                foreach (int side in new[] { -1, 1 })
                {
                    Mat.Part(_body, new BoxMesh { Size = new Vector3(0.07f, 0.8f, 0.07f) }, bone, new Vector3(side * 0.38f, 1.15f, 0), new Vector3(0, 0, side * 10));
                    Mat.Part(_body, new BoxMesh { Size = new Vector3(0.08f, 0.75f, 0.08f) }, bone, new Vector3(side * 0.12f, 0.38f, 0));
                }
                Height = 2.1f;
                break;
            }
            case "ejder": // gövde, boyun, kanatlar, kuyruk
                Mat.Part(_body, new CapsuleMesh { Radius = 0.6f, Height = 2.4f }, mat, new Vector3(0, 1.1f, 0), new Vector3(90, 0, 0));
                Mat.Part(_body, new CapsuleMesh { Radius = 0.25f, Height = 1.4f }, mat, new Vector3(0, 1.9f, 1.1f), new Vector3(40, 0, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.45f, 0.4f, 0.7f) }, dark, new Vector3(0, 2.5f, 1.55f));
                Mat.Part(_body, new SphereMesh { Radius = 0.06f, Height = 0.12f }, eye, new Vector3(0.16f, 2.6f, 1.85f));
                Mat.Part(_body, new SphereMesh { Radius = 0.06f, Height = 0.12f }, eye, new Vector3(-0.16f, 2.6f, 1.85f));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(2.2f, 1.2f, 0.06f) }, dark, new Vector3(1.3f, 1.9f, 0), new Vector3(90, 0, -20));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(2.2f, 1.2f, 0.06f) }, dark, new Vector3(-1.3f, 1.9f, 0), new Vector3(90, 0, 20));
                Mat.Part(_body, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.3f, Height = 1.8f }, mat, new Vector3(0, 0.8f, -1.9f), new Vector3(-70, 0, 0));
                Legs(dark, 0.45f, 0.6f, 0.6f);
                Height = 3.0f;
                break;
            default: // insansi
                Mat.Part(_body, new CapsuleMesh { Radius = 0.4f, Height = 1.8f }, mat, new Vector3(0, 0.9f, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.07f, Height = 0.14f }, eye, new Vector3(0.14f, 1.5f, 0.35f));
                Mat.Part(_body, new SphereMesh { Radius = 0.07f, Height = 0.14f }, eye, new Vector3(-0.14f, 1.5f, 0.35f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.15f, 0.9f, 0.15f) }, dark, new Vector3(0.55f, 1.0f, 0.1f), new Vector3(20, 0, 10));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.15f, 0.9f, 0.15f) }, dark, new Vector3(-0.55f, 1.0f, 0.1f), new Vector3(20, 0, -10));
                Height = 2.0f;
                break;
        }
        _body.Scale = new Vector3(s, s, s);
        Height *= s;
        Stil.Uygula(_body, Stil.Tur.Canavar);
    }

    void Legs(Material m, float halfW, float halfL, float h)
    {
        foreach (var x in new[] { -halfW, halfW })
            foreach (var z in new[] { -halfL, halfL })
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.15f, h, 0.15f) }, m, new Vector3(x, h / 2, z));
    }

    static Aabb Bounds(Node n)
    {
        var box = new Aabb();
        bool any = false;
        void Walk(Node x, Transform3D t)
        {
            if (x is Node3D n3) t = t * n3.Transform;
            if (x is MeshInstance3D mi && mi.Mesh != null)
            {
                var b = t * mi.Mesh.GetAabb();
                box = any ? box.Merge(b) : b;
                any = true;
            }
            foreach (var c in x.GetChildren()) Walk(c, t);
        }
        Walk(n, Transform3D.Identity);
        return any ? box : new Aabb(Vector3.Zero, new Vector3(1, 1.5f, 1));
    }

    static T Bul<T>(Node n) where T : Node
    {
        if (n is T t) return t;
        foreach (var c in n.GetChildren())
            if (Bul<T>(c) is T r) return r;
        return null;
    }

    /// Mixamo'dan indirilen model ve animasyonlar (Canavarlar/mixamo/<model>/). Yoksa null.
    static readonly System.Collections.Generic.Dictionary<string, AnimationLibrary> MixamoCache = new();

    static Node3D MixamoYukle(string file)
    {
        string dir = MixamoDir + file + "/";
        if (LoadModel(dir + "model.fbx") is not PackedScene ps) return null;
        var m = ps.Instantiate<Node3D>();
        var ap = Bul<AnimationPlayer>(m);
        if (ap == null) { ap = new AnimationPlayer { Name = "AnimationPlayer" }; m.AddChild(ap); }
        if (MixamoCache.TryGetValue(file, out var hazir)) { ap.AddAnimationLibrary("mixamo", hazir); return m; }
        var lib = new AnimationLibrary();
        foreach (var ad in MixamoAnimlar)
        {
            if (LoadModel(dir + ad + ".fbx") is not PackedScene a) continue;
            var tmp = a.Instantiate<Node3D>();
            var src = Bul<AnimationPlayer>(tmp);
            if (src != null)
                foreach (var n in src.GetAnimationList())
                {
                    if (n.ToString().ToLowerInvariant().Contains("rest")) continue;   // T-poz kaydı
                    lib.AddAnimation(ad, (Animation)src.GetAnimation(n).Duplicate());
                    break;
                }
            tmp.Free();
        }
        // Her FBX aynı biçimde içe aktarıldığından iz yolları (Skeleton3D:mixamorig_Hips) birbirine uyar.
        MixamoCache[file] = lib;
        ap.AddAnimationLibrary("mixamo", lib);
        return m;
    }

    /// Modelin AnimationPlayer'ı varsa animasyonları rollere (bekle, yürü, koş, saldırı, darbe, ölüm) eşler.
    /// Beklemesi ya da yürümesi olmayan modelde hareket kodla verilmeye devam eder.
    void AnimHazirla(Node m)
    {
        var ap = Bul<AnimationPlayer>(m);
        if (ap == null) return;
        var adlar = new System.Collections.Generic.Dictionary<string, string>();
        foreach (var n in ap.GetAnimationList())
        {
            string tam = n.ToString();
            string kisa = tam;
            int bar = kisa.LastIndexOfAny(new[] { '|', '/' });
            if (bar >= 0) kisa = kisa[(bar + 1)..];
            adlar.TryAdd(kisa.ToLowerInvariant(), tam);
            // "Bat_Flying", "Dragon_Attack": modelin adıyla başlayan adlar önekisiz de aranır.
            int alt = kisa.IndexOf('_');
            if (alt > 0) adlar.TryAdd(kisa[(alt + 1)..].ToLowerInvariant(), tam);
        }
        foreach (var (rol, liste) in AnimAdlari)
            foreach (var a in liste)
                if (adlar.TryGetValue(a, out var tam)) { _roller[rol] = tam; break; }
        if (!_roller.ContainsKey("walk") && _roller.TryGetValue("run", out var r)) _roller["walk"] = r;
        // Uçan yaratıkta (yarasa, ejder) ayrı bekleme yok: havada kanat çırpması hem bekleme hem yürüme.
        if (!_roller.ContainsKey("idle") && _roller.TryGetValue("walk", out var w)) _roller["idle"] = w;
        if (!_roller.ContainsKey("idle") || !_roller.ContainsKey("walk")) { _roller.Clear(); return; }
        foreach (var rol in new[] { "idle", "walk", "run" })
            if (_roller.TryGetValue(rol, out var ad) && ap.GetAnimation(ad) is Animation an)
                an.LoopMode = Animation.LoopModeEnum.Linear;
        foreach (var rol in new[] { "attack", "hit", "death" })
            if (_roller.TryGetValue(rol, out var ad) && ap.GetAnimation(ad) is Animation an)
                an.LoopMode = Animation.LoopModeEnum.None;
        _anim = ap;
        _anim.Play(_roller["idle"]);
        _anim.Seek(GD.Randf() * 0.8f, true);   // sürüdekiler aynı anda kıpırdamasın
        _loco = "idle";
    }

    /// Bir kerelik animasyon (saldırı, darbe); bitene kadar yürüme/bekleme beklemeye alınır.
    bool Oynat(string rol, double karisim = 0.12)
    {
        if (_anim == null || !_roller.TryGetValue(rol, out var ad)) return false;
        _anim.SpeedScale = 1f;
        _anim.Play(ad, karisim);
        _anim.Seek(0, true);
        _actionUntil = _t + _anim.CurrentAnimationLength - karisim;
        _loco = null;
        return true;
    }

    /// Saldırı hareketi (öne atılma).
    public void PlayAttack()
    {
        if (_dead || _kind == "") return;
        if (_anim != null) { if (Oynat("attack")) return; }
        _attackT = 0;
    }

    /// Darbe alınca kısa sarsılma.
    public void PlayHit()
    {
        if (_dead || _kind == "") return;
        // Saldırı animasyonu darbeyle kesilmesin: o sırada yalnız kodla kısa sarsılma.
        if (_anim != null && _t >= _actionUntil && Oynat("hit", 0.05)) return;
        _hitT = 0;
    }

    /// Ölünce yan yatar (modelli canavarda yavaşça devrilir).
    public void SetDead(bool dead)
    {
        if (_body == null) return;
        if (_kind == "")
        {
            _body.RotationDegrees = dead ? new Vector3(0, 0, 90) : Vector3.Zero;
            _body.Position = dead ? new Vector3(0, 0.4f * _body.Scale.X, 0) : Vector3.Zero;
            return;
        }
        if (_anim != null && _roller.ContainsKey("death"))
        {
            if (dead && !_dead) Oynat("death", 0.1);   // son karede kalır (döngüsüz)
            if (!dead && _dead) { _actionUntil = 0; _loco = null; }
            _dead = dead;
            return;
        }
        if (dead && !_dead) _deadT = 0;
        if (!dead) { _deadT = -1; _body.Rotation = Vector3.Zero; _body.Position = Vector3.Zero; }
        _dead = dead;
    }

    public override void _Process(double delta)
    {
        if (_kind == "" || _pose == null) return;
        float dt = (float)delta;
        _t += dt;
        bool moving = (DemoWalk || GetParent() is RemoteEntity re && re.Moving) && !_dead;
        _walk = Mathf.MoveToward(_walk, moving ? 1f : 0f, dt * 5f);
        if (_anim != null && !_dead && _t >= _actionUntil)
        {
            string rol = moving ? "walk" : "idle";
            float hizOrani = 1f;
            if (!moving) _hiz = 0;
            if (_yuru > 0 && moving)
            {
                // Gerçek hız ölçülür; klip o hızda oynar. Yürümenin 1,4 katından hızlıysa koşu klibi.
                var yer = GlobalPosition;
                if (_sonYerVar && dt > 0)
                {
                    var d = yer - _sonYer;
                    d.Y = 0;
                    _hiz = Mathf.Lerp(_hiz, d.Length() / dt, Mathf.Min(1f, dt * 6f));
                }
                if (DemoWalk && _hiz < 0.1f) _hiz = _yuru * _k;   // vitrinde yerinde yürür
                if (_kos > 0 && _roller.ContainsKey("run") && _hiz > _yuru * _k * 1.4f) rol = "run";
                hizOrani = Mathf.Clamp(_hiz / ((rol == "run" ? _kos : _yuru) * _k), 0.6f, 1.6f);
            }
            if (rol != _loco) { _anim.Play(_roller[rol], 0.2); _loco = rol; }
            _anim.SpeedScale = hizOrani;
        }
        _sonYer = GlobalPosition;
        _sonYerVar = true;
        if (_anim != null && _deadT < 0)
        {
            // Animasyonlu modelde yalnız darbe sarsılması ve (saldırı animasyonu yoksa) öne atılma kodla.
            var sc = Vector3.One;
            var ileri = Vector3.Zero;
            if (_attackT >= 0)
            {
                _attackT += delta;
                float a = (float)(_attackT / 0.5);
                if (a >= 1f) _attackT = -1;
                else ileri.Z = Mathf.Sin(a * Mathf.Pi) * 0.2f * _len / _k;
            }
            _pose.Position = ileri;
            if (_hitT >= 0)
            {
                _hitT += delta;
                float a = (float)(_hitT / 0.25);
                if (a >= 1f) _hitT = -1;
                else sc *= 1f - Mathf.Sin(a * Mathf.Pi) * 0.04f;
            }
            _pose.Scale = new Vector3(_k * _wide, _k, _k * _wide) * sc;
            return;
        }

        float h = Height / _k;   // modelin kendi ölçeğinde boy
        float t = (float)_t + _phase;
        var pos = Vector3.Zero;
        var rot = Vector3.Zero;   // derece
        var scl = Vector3.One;

        // Durma: nefes alma.
        float breathe = Mathf.Sin(t * 2.2f) * 0.012f * (1f - _walk);
        scl.Y += breathe;
        scl.X -= breathe * 0.4f;
        scl.Z -= breathe * 0.4f;

        // Yürüme: adım hızı büyük hayvanda yavaş.
        float big = Mathf.Max(Height, 0.5f);
        float f = (_kind == "bocek" ? 16f : 9f) / Mathf.Sqrt(big);
        float step = Mathf.Sin(t * f);
        switch (_kind)
        {
            case "dort":
                pos.Y += Mathf.Abs(step) * 0.035f * h * _walk;
                rot.X += Mathf.Sin(t * f * 2f) * 2.5f * _walk;   // baş-kıç sallanması
                rot.Z += step * 2f * _walk;
                break;
            case "bocek":
                pos.Y += Mathf.Abs(Mathf.Sin(t * f)) * 0.02f * h * _walk;
                rot.Y += Mathf.Sin(t * f * 0.5f) * 3f * _walk;
                break;
            default: // iki ayaklı: yanlara yalpalama
                pos.Y += Mathf.Abs(step) * 0.03f * h * _walk;
                rot.Z += step * 4f * _walk;
                rot.X += 4f * _walk;
                rot.Y += step * 5f * _walk;
                break;
        }

        // Saldırı: 0,5 sn; geri çekil, öne atıl, dön.
        if (_attackT >= 0)
        {
            _attackT += delta;
            float a = (float)(_attackT / 0.5);
            if (a >= 1f) _attackT = -1;
            else
            {
                float wind = a < 0.35f ? a / 0.35f : 0f;
                float hit = a >= 0.35f ? Mathf.Sin((a - 0.35f) / 0.65f * Mathf.Pi) : 0f;
                float back = wind * (1f - wind) * 4f;
                pos.Z += (hit * 0.22f - back * 0.06f) * _len / _k;
                if (_kind == "iki") { rot.X += hit * 18f - back * 10f; rot.Y += hit * 15f; }
                else { rot.X += hit * 10f - back * 8f; pos.Y += hit * 0.05f * h; }
            }
        }

        // Darbe: 0,25 sn geriye sarsılma.
        if (_hitT >= 0)
        {
            _hitT += delta;
            float a = (float)(_hitT / 0.25);
            if (a >= 1f) _hitT = -1;
            else
            {
                float k = Mathf.Sin(a * Mathf.Pi);
                rot.X -= k * 8f;
                pos.Z -= k * 0.04f * h;
                scl *= 1f - k * 0.04f;
            }
        }

        _pose.Position = pos;
        _pose.RotationDegrees = rot;
        _pose.Scale = new Vector3(_k * _wide, _k, _k * _wide) * scl;

        // Ölüm: 0,6 sn'de yana devrilip yere oturur.
        if (_deadT >= 0)
        {
            _deadT += delta;
            float a = Mathf.Clamp((float)(_deadT / 0.6), 0f, 1f);
            float e = 1f - (1f - a) * (1f - a) * (1f - a);
            float tilt = _kind == "bocek" ? 180f : 90f;   // böcek sırtüstü döner
            _body.RotationDegrees = new Vector3(0, 0, tilt * e);
            float lift = _kind == "bocek" ? Height * 0.6f : Mathf.Min(_len, Height) * 0.35f;
            _body.Position = new Vector3(0, lift * Mathf.Sin(e * Mathf.Pi * 0.5f), 0);
        }
    }

}

/// Geçit taşı: üstüne yürüyen oyuncu başka bir haritaya (bölgeye) ışınlanır.
public partial class GateView : Node3D
{
    public const string TypeId = "gecit";
    /// Meshy.ai'de üretilmiş taş geçit (5 m, 14 bin üçgen). Dosya yoksa eski basit geçit çizilir.
    public const string ModelPath = "res://Gecit/gecit.glb";
    static PackedScene _model;
    static bool _modelChecked;
    MeshInstance3D _ring;
    double _t;

    public float Height => Model() != null ? 5.0f : 3.2f;

    static PackedScene Model()
    {
        if (!_modelChecked)
        {
            _modelChecked = true;
            if (ResourceLoader.Exists(ModelPath)) _model = ResourceLoader.Load<PackedScene>(ModelPath);
        }
        return _model;
    }

    public override void _Ready()
    {
        if (Model() is PackedScene ps)
        {
            var m = ps.Instantiate<Node3D>();
            m.Name = "Model";
            AddChild(m);
            Stil.Uygula(m, Stil.Tur.Bina);
            return;
        }

        var stone = Mat.Solid(new Color(0.45f, 0.45f, 0.5f));
        var glow = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.4f, 0.7f, 1f, 0.55f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        Mat.Part(this, new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.8f, Height = 0.2f }, stone, new Vector3(0, 0.1f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.35f, 2.6f, 0.35f) }, stone, new Vector3(1.3f, 1.3f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.35f, 2.6f, 0.35f) }, stone, new Vector3(-1.3f, 1.3f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(3.0f, 0.35f, 0.4f) }, stone, new Vector3(0, 2.7f, 0));
        _ring = Mat.Part(this, new TorusMesh { InnerRadius = 1.0f, OuterRadius = 1.25f, Rings = 24, RingSegments = 8 }, glow,
            new Vector3(0, 0.25f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(2.25f, 2.3f, 0.05f) }, glow, new Vector3(0, 1.3f, 0));
    }

    public override void _Process(double delta)
    {
        _t += delta;
        if (_ring != null) _ring.RotationDegrees = new Vector3(0, (float)_t * 40f, 0);
    }
}

/// Jungle'da aşamalar arasındaki sarmaşık kapısı: koridoru boydan boya kesen kazık çit ve parlayan yeşil sarmaşık
/// perdesi. Aşamanın yaratıkları ölünce sunucu kapıyı kaldırır. Eni (m) EntityInfo.hp'de gelir.
public partial class JungleGateView : Node3D
{
    public const string TypeId = "jungle_kapi";
    public const float Height = 5f;
    float _width = 80f;
    readonly System.Collections.Generic.List<MeshInstance3D> _stakes = new();
    MeshInstance3D _curtain;
    StandardMaterial3D _glow;
    bool _placed;
    double _t;

    public void Setup(int width) => _width = width > 4 ? width : 80f;

    public override void _Ready()
    {
        var wood = Mat.Solid(new Color(0.36f, 0.25f, 0.15f));
        var vine = Mat.Solid(new Color(0.18f, 0.42f, 0.16f));
        _glow = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.35f, 1f, 0.4f, 0.28f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        int n = Mathf.Max(2, (int)(_width / 2.5f));
        for (int i = 0; i <= n; i++)
        {
            float x = -_width / 2 + _width * i / n;
            float h = 4.2f + (i % 3) * 0.5f;
            var st = Mat.Part(this, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.28f, Height = h + 4f, RadialSegments = 6 },
                wood, new Vector3(x, h / 2 - 2f, 0), new Vector3(0, 0, (i % 2 == 0 ? 4 : -4)));
            _stakes.Add(st);
        }
        // Kazıkların arasında iki sıra sarmaşık ve önünde parlayan perde.
        Mat.Part(this, new BoxMesh { Size = new Vector3(_width, 0.25f, 0.25f) }, vine, new Vector3(0, 1.4f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(_width, 0.25f, 0.25f) }, vine, new Vector3(0, 3.0f, 0));
        _curtain = Mat.Part(this, new BoxMesh { Size = new Vector3(_width, 5.5f, 0.1f) }, _glow, new Vector3(0, 1.75f, 0));
    }

    public override void _Process(double delta)
    {
        _t += delta;
        if (_glow != null) _glow.AlbedoColor = new Color(0.35f, 1f, 0.4f, 0.2f + 0.1f * Mathf.Sin((float)_t * 2.5f));
        // Kazıkları arazinin yüksekliğine oturt (koridorun kenarları dağ eteğine çıkar).
        if (!_placed && IsInsideTree() && Terrain.At(GlobalPosition.X, GlobalPosition.Z) is TerrainMap tm && tm.Ready)
        {
            _placed = true;
            float baseY = WorldBuilder.GroundHeight(GlobalPosition.X, GlobalPosition.Z);
            foreach (var st in _stakes)
            {
                var g = st.GlobalPosition;
                float dy = WorldBuilder.GroundHeight(g.X, g.Z) - baseY;
                st.Position += new Vector3(0, dy, 0);
            }
        }
    }
}

/// Sınır Savaşı bayrağı: direk ve bez. Bezin rengi bayrağı tutan ırkın (EntityInfo.faction), kimse tutmuyorsa beyaz.
public partial class FlagView : Node3D
{
    public const string TypeId = "bayrak";
    public const float Height = 6.5f;
    MeshInstance3D _cloth;
    StandardMaterial3D _mat;
    Faction _owner;
    double _t;

    public override void _Ready()
    {
        var wood = Mat.Solid(new Color(0.4f, 0.3f, 0.2f));
        Mat.Part(this, new CylinderMesh { TopRadius = 1.4f, BottomRadius = 1.6f, Height = 0.25f }, Mat.Solid(new Color(0.45f, 0.42f, 0.4f)),
            new Vector3(0, 0.12f, 0));
        Mat.Part(this, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.1f, Height = 6f }, wood, new Vector3(0, 3f, 0));
        _mat = new StandardMaterial3D { AlbedoColor = Colors.White, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _cloth = Mat.Part(this, new BoxMesh { Size = new Vector3(1.8f, 1.1f, 0.04f) }, _mat, new Vector3(0.95f, 5.3f, 0));
        SetOwner(_owner);
    }

    public void SetOwner(Faction f)
    {
        _owner = f;
        if (_mat == null) return;
        _mat.AlbedoColor = f switch
        {
            Faction.First => new Color(0.25f, 0.45f, 0.95f),
            Faction.Second => new Color(0.3f, 0.8f, 0.35f),
            _ => new Color(0.92f, 0.92f, 0.9f),
        };
    }

    public override void _Process(double delta)
    {
        _t += delta;
        if (_cloth != null) _cloth.RotationDegrees = new Vector3(0, Mathf.Sin((float)_t * 2f) * 12f, 0);
    }
}

/// Yerdeki sandık. Kendi sandığın parlar; nadir eşyalı sandık altın rengidir.
public partial class ChestView : Node3D
{
    MeshInstance3D _glow;
    double _t;

    public void Setup(bool mine, bool rare)
    {
        foreach (var c in GetChildren()) c.QueueFree();
        _glow = null;
        // Meshy'de üretilmiş runik sandık (0,7 m, 4 bin üçgen). Nadir eşyalısı altın renge boyanır.
        if (MonsterView.LoadModel("sandik") is PackedScene ps)
        {
            var m = ps.Instantiate<Node3D>();
            m.Name = "Model";
            AddChild(m);
            Stil.Uygula(m, Stil.Tur.Bina, rare ? new Color(1.35f, 1.1f, 0.55f) : null);
            if (mine) AddGlow(rare);
            return;
        }
        var wood = Mat.Solid(rare ? new Color(0.85f, 0.65f, 0.2f) : new Color(0.45f, 0.28f, 0.14f));
        var band = Mat.Solid(new Color(0.75f, 0.72f, 0.65f), 0.4f);
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.9f, 0.5f, 0.6f) }, wood, new Vector3(0, 0.25f, 0));
        Mat.Part(this, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.9f, RadialSegments = 12 }, wood,
            new Vector3(0, 0.5f, 0), new Vector3(0, 0, 90));
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 0.05f) }, band, new Vector3(0, 0.45f, 0.31f));
        if (mine) AddGlow(rare);
    }

    void AddGlow(bool rare)
    {
        var c = rare ? new Color(1f, 0.8f, 0.2f, 0.35f) : new Color(0.5f, 1f, 0.5f, 0.3f);
        var m = new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _glow = Mat.Part(this, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.7f, Height = 2.5f }, m, new Vector3(0, 1.25f, 0));
    }

    public override void _Process(double delta)
    {
        if (_glow == null) return;
        _t += delta;
        _glow.Scale = new Vector3(1, 0.85f + 0.15f * Mathf.Sin((float)_t * 3), 1);
    }
}

/// Başın üstündeki can çubuğu (her zaman kameraya döner).
public partial class HpBar : Node3D
{
    MeshInstance3D _fill;
    StandardMaterial3D _fillMat;
    const float W = 1.1f, H = 0.11f;

    public override void _Ready()
    {
        Mat.Part(this, new QuadMesh { Size = new Vector2(W + 0.06f, H + 0.06f) }, Mat.Unshaded(new Color(0, 0, 0, 0.75f)), Vector3.Zero);
        _fillMat = Mat.Unshaded(new Color(0.85f, 0.2f, 0.2f));
        _fillMat.RenderPriority = 11;
        _fill = Mat.Part(this, new QuadMesh { Size = new Vector2(W, H) }, _fillMat, Vector3.Zero);
    }

    public void Set(int hp, int max, Color color)
    {
        if (_fill == null) return;
        float f = max > 0 ? Mathf.Clamp((float)hp / max, 0, 1) : 0;
        _fill.Scale = new Vector3(Mathf.Max(f, 0.001f), 1, 1);
        _fillMat.AlbedoColor = color;
    }
}

/// Seçilen hedefin ayağının altındaki halka: yere yatık, yumuşak parlayan bir çember, dışında yavaşça dönen
/// üç yay ve hafif bir nabız. Renk hedefin türünü söyler (RingColors). Arazi eğimine göre yatar, seçilince
/// küçük bir "oturma" hareketiyle belirir. Compatibility çiziciyi kullandığımız için decal değil, düz bir düzlem + shader.
public partial class SelectionRing : MeshInstance3D
{
    static Shader _shader;
    ShaderMaterial _mat;
    float _radius = 0.8f;
    double _pop;
    bool _far;

    /// Renkler: düşman oyuncu kırmızı, kendi ırkından oyuncu (ve parti arkadaşı) mavi, canavar sarı (boss turuncu),
    /// NPC/tezgâh/sandık açık krem. Hedef 14 m'den uzaksa halka sönük (Far).
    public static readonly Color Enemy = new(1f, 0.2f, 0.15f);
    public static readonly Color Monster = new(1f, 0.85f, 0.2f);
    public static readonly Color Boss = new(1f, 0.5f, 0.1f);
    // Kendi ırkından oyuncu (parti dahil) mavi, öbür ırk kırmızı (Yavuz 17.12.2026). NPC mavisiyle karışmasın: NPC açık krem.
    public static readonly Color Party = new(0.3f, 0.6f, 1f);
    public static readonly Color Friend = new(0.3f, 0.6f, 1f);
    public static readonly Color Npc = new(0.95f, 0.92f, 0.8f);
    /// Bu uzaklıktan (m) ötedeki hedefin halkası sönük çizilir (menzil dışı olduğu ilk bakışta anlaşılsın).
    public const float FarDistance = 14f;

    const string Code = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;
uniform vec4 col : source_color = vec4(1.0, 0.25, 0.2, 1.0);
uniform float glow = 1.3;
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float a = atan(p.y, p.x) / 6.2831853 + 0.5;
    float pulse = 0.85 + 0.15 * sin(TIME * 4.0);
    // ana çember
    float core = smoothstep(0.09, 0.0, abs(r - 0.70));
    float halo = smoothstep(0.30, 0.0, abs(r - 0.70)) * 0.45;
    // içte çok hafif dolgu
    float fill = smoothstep(0.70, 0.30, r) * 0.10;
    // dışta dönen üç yay, uçları yumuşak
    float seg = fract(a * 3.0 + TIME * 0.12);
    float arcMask = smoothstep(0.0, 0.06, seg) * smoothstep(0.62, 0.56, seg);
    float arc = smoothstep(0.035, 0.0, abs(r - 0.88)) * arcMask;
    float alpha = (core * pulse + halo * pulse + fill + arc * 0.9) * glow;
    alpha *= smoothstep(1.0, 0.95, r);
    // Toon sahnesinin sıcak ışığında ve sisinde de doygun kalsın: çekirdek beyaza az kaçar.
    vec3 c = mix(col.rgb, vec3(1.0), core * 0.15);
    ALBEDO = c;
    ALPHA = clamp(alpha, 0.0, 1.0) * col.a;
}";

    public override void _Ready()
    {
        _shader ??= new Shader { Code = Code };
        _mat = new ShaderMaterial { Shader = _shader, RenderPriority = 1 };
        Mesh = new PlaneMesh { Size = new Vector2(2, 2) };
        MaterialOverride = _mat;
        CastShadow = ShadowCastingSetting.Off;
        TopLevel = true; // eğimi ve dönüşü kendimiz veriyoruz; karakterin bakış yönüyle dönmesin
        SetColor(Enemy);
    }

    /// radius: çemberin yarıçapı (m). Düzlem bundan biraz büyük (dış yaylar ve parıltı için).
    public void Setup(float radius, Color c)
    {
        _radius = radius;
        SetColor(c);
    }

    public void SetColor(Color c) => _mat?.SetShaderParameter("col", c);

    /// Halkayı sönük/parlak çizer (oyunda uzaklığa göre kendisi ayarlar; vitrin için).
    public void SetDim(bool dim) { _far = dim; _mat?.SetShaderParameter("glow", dim ? 0.4f : 1.3f); }

    /// Seçilince kısa bir büyükten küçülme hareketi.
    public void Pop() => _pop = 0.18;

    public override void _Process(double delta)
    {
        if (!Visible || GetParent() is not Node3D owner) return;
        var o = owner.GlobalPosition;
        // Arazi eğimi: dört noktadan yüzey normali.
        const float d = 0.6f;
        float hx1 = WorldBuilder.GroundHeight(o.X + d, o.Z), hx0 = WorldBuilder.GroundHeight(o.X - d, o.Z);
        float hz1 = WorldBuilder.GroundHeight(o.X, o.Z + d), hz0 = WorldBuilder.GroundHeight(o.X, o.Z - d);
        var n = new Vector3(hx0 - hx1, 2 * d, hz0 - hz1).Normalized();
        if (n.Y < 0.6f) n = Vector3.Up; // çok dik yerde (sur kenarı vb.) yatırma
        var x = Vector3.Forward.Cross(n).Normalized();
        var z = x.Cross(n).Normalized();

        float k = 1f;
        if (_pop > 0)
        {
            _pop -= delta;
            k = 1f + 0.35f * (float)Mathf.Max(_pop / 0.18, 0);
        }
        float s = _radius / 0.70f * k; // shader'da çember UV yarıçapı 0.70
        // Uzaktaki hedef: halka sönük (yarı saydam, nabızsız gibi).
        if (LocalPlayer.Instance is { } me && me != owner)
        {
            bool far = me.GlobalPosition.DistanceTo(o) > FarDistance;
            if (far != _far) { _far = far; _mat?.SetShaderParameter("glow", far ? 0.4f : 1.3f); }
        }
        float y = Mathf.Max(o.Y, WorldBuilder.GroundHeight(o.X, o.Z)) + 0.06f;
        GlobalTransform = new Transform3D(new Basis(x * s, n * s, z * s), new Vector3(o.X, y, o.Z));
    }
}

/// Yükselip kaybolan hasar/iyileştirme yazısı. Kalabalıkta üst üste binmesin diye ekranda küçük rastgele kaydırma
/// alır ve aynı hedefe art arda gelenler bir satır yukarıdan başlar. Dirençli büyüde yanında küçük kalkan simgesi.
public partial class FloatingText : Label3D
{
    double _life;
    const double Duration = 1.1;
    Vector3 _start;
    uint _target;
    int _slot, _span = 1;

    Sprite3D _icon; // direnç kalkanı (varsa): yazıyla birlikte solar

    // Hedef başına son yazılar: yeni gelen, henüz yükselmemiş olanın üstüne binmesin.
    static readonly System.Collections.Generic.Dictionary<uint, System.Collections.Generic.List<FloatingText>> Live = new();

    public static void Spawn(Node parent, Vector3 pos, string text, Color color, float size = 1f) =>
        Spawn(parent, 0, pos, text, color, size);

    // Telefon için havuz: biten yazı silinmez, gizlenip burada bekler; yeni yazı önce buradan alınır
    // (kalabalık dövüşte saniyede onlarca Label3D yaratıp silmek yerine).
    static readonly System.Collections.Generic.Stack<FloatingText> Pool = new();
    const int PoolMax = 40;
    /// Havuzda bekliyor (görünmez, işlem görmüyor).
    public bool Idle { get; private set; }

    public static void Spawn(Node parent, uint target, Vector3 pos, string text, Color color, float size = 1f, Texture2D icon = null)
    {
        FloatingText t = null;
        while (Pool.Count > 0 && t == null)
        {
            var p = Pool.Pop();
            if (IsInstanceValid(p) && !p.IsQueuedForDeletion()) t = p;
        }
        if (t == null)
            t = new FloatingText
            {
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FixedSize = true,
                FontSize = 56,
                OutlineSize = 14,
                OutlineModulate = new Color(0, 0, 0, 0.9f),
                NoDepthTest = true,
                RenderPriority = 20,
            };
        t.Text = text;
        t.Modulate = color;
        t.PixelSize = 0.0009f * size;
        t._life = 0;
        t.Idle = false;
        t.Visible = true;
        t.SetProcess(true);
        // Önce ağaca (başka düğümden geliyorsa _ExitTree aşağıdaki Live kaydını silmesin).
        if (t.GetParent() != parent)
        {
            t.GetParent()?.RemoveChild(t);
            parent.AddChild(t);
        }
        // Aynı hedefin yazıları: ilk boş satır (0, 1, 2...; satır ekranda ~60 px yukarı). Büyük yazı (kritik) iki satır kaplar.
        int span = size > 1.2f ? 2 : 1;
        int slot = 0;
        if (target != 0)
        {
            if (!Live.TryGetValue(target, out var list)) Live[target] = list = new();
            list.RemoveAll(x => !IsInstanceValid(x) || x._life > 0.5);
            bool Busy(int s) => list.Exists(x => s >= x._slot && s < x._slot + x._span);
            while (slot < 6 && (Busy(slot) || (span == 2 && Busy(slot + 1)))) slot++;
            list.Add(t);
        }
        t._target = target;
        t._slot = slot;
        t._span = span;
        // Ekranda rastgele kaydırma (piksel; FixedSize olduğu için uzaklıktan bağımsız). Offset yazının kendi pikseliyle:
        // büyük yazıda aynı ekran mesafesi için size'a bölünür.
        float y = (slot + (span - 1) * 0.5f) * 60f + (float)GD.RandRange(-6, 6);
        t.Offset = new Vector2((float)GD.RandRange(-34, 34) / size, y / size);
        if (icon != null)
        {
            var font = t.Font ?? ThemeDB.FallbackFont;
            float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, t.FontSize).X;
            t.AddChild(t._icon = new Sprite3D
            {
                Texture = icon, Modulate = new Color(0.85f, 0.9f, 1f), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FixedSize = true, PixelSize = 0.0009f * size * 44f / 128f, Shaded = false, NoDepthTest = true, RenderPriority = 21,
                AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
                Offset = new Vector2((t.Offset.X + w * 0.5f + 28f) * 128f / 44f, t.Offset.Y * 128f / 44f),
            });
        }
        t._start = pos + new Vector3((float)GD.RandRange(-0.15, 0.15), 0, (float)GD.RandRange(-0.15, 0.15));
        t.GlobalPosition = t._start;
    }

    public override void _Process(double delta)
    {
        _life += delta;
        float k = (float)(_life / Duration);
        GlobalPosition = _start + new Vector3(0, k * 1.2f, 0);
        var m = Modulate;
        m.A = 1 - k * k;
        Modulate = m;
        if (_icon != null) _icon.Modulate = _icon.Modulate with { A = m.A }; // (önceden her karede GetChildren dizisi)
        if (_life >= Duration) Finish();
    }

    /// Süresi biten yazı: havuz doluysa silinir, değilse gizlenip havuza girer.
    void Finish()
    {
        Unlist();
        if (_icon != null) { _icon.QueueFree(); _icon = null; }
        if (Pool.Count >= PoolMax) { QueueFree(); return; }
        Idle = true;
        Visible = false;
        SetProcess(false);
        Pool.Push(this);
    }

    void Unlist()
    {
        if (_target != 0 && Live.TryGetValue(_target, out var list))
        {
            list.Remove(this);
            if (list.Count == 0) Live.Remove(_target);
        }
        _target = 0;
    }

    public override void _ExitTree() => Unlist();
}
