// Canavar, sandık, can çubuğu, hasar yazısı ve hedef halkası görünümleri.
// Modeli olan canavar ve sandık 3B modelle (res://Canavarlar/), olmayanlar basit şekillerle çizilir.
// Canavar modeli eklemek için: res://Canavarlar/<kod>.glb (kod: server/data/canavarlar.yaml'daki "kod").
// Buradaki yaratıkların hepsi iskeletli ve animasyonludur; klip taşımayan bir model eklenirse yürüme, saldırı, darbe ve
// ölüm hareketi kodla verilir (MonsterView._Process). Klipleri yazan araçlar: tools/tripo/canavar_hareket.py, olum_aktar.py.
// Modelde AnimationPlayer varsa (KayKit, Quaternius, Mixamo) hareketler onun animasyonlarıyla oynatılır;
// animasyon adları MonsterView.AnimAdlari tablosuyla eşlenir. Kaynaklar ve lisanslar: Canavarlar/KAYNAKLAR.md.
// Mixamo'dan alınan animasyonlar Canavarlar/mixamo/<model>/ klasöründen okunur (MonsterView.MixamoYukle).
// Bütün modeller yüklenirken ortak toon stiline çevrilir (Stil.cs).
// Bir modeli başka canavarlarda renk/boy farkıyla kullanmak için MonsterView.Models tablosuna satır ekle.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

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
    /// canavarın gerçek hızına uydurulur (ayak kaymaz) ve hızlı giderken koşu klibine geçilir. Verilmezse KlipHizi tablosundan.
    /// Silah: eline takılan silah (Canavarlar/Silah/<ad>.glb, yoksa Silahlar/<ad>.glb); Atak: saldırı klibinin adı ("attack" yerine, ör. okçuda yay çekme).
    record ModelInfo(string File, float K, string Kind, Color? Tint = null, float Wide = 1f,
        float Boy = 0f, string Yol = null, bool Doku = false, float Yuru = 0f, float Kos = 0f,
        string Silah = null, string Atak = null);

    // Modellerin dosyadaki boyu (m): domuz 1,0; çekiçli goblin 1,2; çürük zombi 2,0; kara cam muhafız 1,9; kurt 1,3; ayı 1,6; örümcek 0,9; goblin 1,4; taş dev 3,0;
    // alev kartalı 1,6; kara cam akrebi 0,9; harpi 1,8; ateş semenderi 0,7; trol 2,0; ork savaşçısı 1,8; ork okçusu 1,7;
    // taş golem 2,0; ogre 2,0; kobra 0,9.
    static readonly System.Collections.Generic.Dictionary<string, ModelInfo> Models = new()
    {
        ["yaban_domuzu"] = new("yaban_domuzu", 1.0f, "dort"),
        ["boz_kurt"] = new("boz_kurt", 0.8f, "dort"),
        ["suru_lideri_kurt"] = new("suru_lideri_kurt", 0.8f, "dort"),
        ["dev_orumcek"] = new("dev_orumcek", 1.0f, "bocek"),
        ["boz_ayi"] = new("boz_ayi", 0.8f, "dort"),
        ["kara_ayi"] = new("kara_ayi", 0.8f, "dort"),
        // Orman Goblini 0.61.0'dan beri Tripo modeli (çekiçli, 1,2 m); goblin okçusu, şamanı ve kralı eski Meshy goblinini kullanır.
        ["orman_goblini"] = new("goblin", 1f, "iki", Silah: "topuz_dal"),
        ["goblin_okcusu"] = new("goblin_okcusu", 1f, "iki", Silah: "yay_egitim", Atak: "attack_yay"),
        ["goblin_samani"] = new("goblin_samani", 1f, "iki", Silah: "asa_totem", Atak: "attack_asa"),
        ["goblin_krali"] = new("goblin_krali", 1f, "iki", Silah: "balta_demir"),
        // Taş Dev 0.147.0'dan beri Tripo modeli (kızıl kanyon taşı); hareketleri Mixamo Creature Pack'ten (olum_aktar.py).
        ["tas_dev"] = new("tas_dev", 0.8f, "iki", Yuru: 1.79f, Kos: 3.2f),
        // Aralık 2026'nın ikinci model paketi (modeller dosyada son boylarında, K = 1):
        ["alev_kartali"] = new("alev_kartali", 1.0f, "iki"),
        ["kara_cam_akrebi"] = new("kara_cam_akrebi", 1.0f, "bocek"),
        ["kum_akrebi"] = new("kum_akrebi", 1.0f, "bocek"),
        ["dev_akrep"] = new("dev_akrep", 1.0f, "bocek"),
        ["harpi"] = new("harpya", 1f, "iki"),
        ["kanyon_akbabasi"] = new("akbaba", 1f, "iki"),
        ["ates_semenderi"] = new("ates_semenderi", 1.0f, "dort", new Color(1.35f, 0.75f, 0.45f)),
        ["yasli_semender"] = new("yasli_semender", 1.0f, "dort"),
        ["bataklik_trolu"] = new("bataklik_trolu", 1.0f, "iki", new Color(0.85f, 1.0f, 0.8f)),
        ["trol_sefi"] = new("trol_sefi", 1.0f, "iki"),
        ["ork_savascisi"] = new("ork_savascisi", 1.0f, "iki"),
        ["ork_savas_beyi"] = new("ork_savas_beyi", 1.0f, "iki"),
        ["ork_okcusu"] = new("ork_okcusu", 1.0f, "iki"),
        // Aralık 2026 üçüncü paket (Yavuz'un yüklediği modeller, istemci 0.61.0):
        // Çürük Zombi: Meshy "Corpulent Fiend" (dosyada 2,0 m); Kara Cam Muhafız ve Kolosu: Mixamo "Mutant" (1,9 m, camgöbeği kristal pençeler).
        ["curuk_zombi"] = new("curuk_zombi", 0.95f, "iki"),
        ["kara_cam_muhafiz"] = new("kara_cam_muhafiz", 0.85f, "iki"),
        ["kara_cam_kolosu"] = new("kara_cam_kolosu", 0.85f, "iki"),
        // Aralık 2026 dördüncü paket (Yavuz'un Tripo modelleri, istemci 0.69.0): taş golem (dosyada 2,0 m),
        // ogre (2,0 m), kobra (başı kalkık, 0,9 m). Kül Dağları'nın golem/devleri taş golemin renk tonlarıdır.
        ["komur_golemi"] = new("tas_golem", 1.0f, "iki", new Color(0.62f, 0.6f, 0.58f)),
        ["lav_golemi"] = new("lav_golemi", 1.0f, "iki"),   // kendi modeli (26.12.2026)
        ["lav_devi"] = new("lav_devi", 1.0f, "iki"),
        ["volkan_devi"] = new("volkan_devi", 1.0f, "iki"),
        ["kul_devi"] = new("ogre", 1.0f, "iki", new Color(0.78f, 0.77f, 0.76f)),
        ["su_yilani"] = new("kobra", 1.4f, "bocek", new Color(0.62f, 0.95f, 1.05f)),
        // Aralık 2026 beşinci paket (Tripo Studio, istemci 0.99.0): modeli olmayan 34 canavar 20 yeni modelle kapandı.
        // Modeller dosyada son boylarında (K = 1; bosslarda K boyu küçültür, yaml'daki büyük "boyut" çarpılınca dev kalsın).
        // Tavşan 1,0; sarmaşık 1,6; ağaç ruhu 2,2; eşekarısı 1,2; kurbağa 1,0; sülük 1,2; kertenkele 1,9; cadı 1,7;
        // solucan 1,8; ork büyücüsü 1,8; kükürt böceği 1,0; elemental 2,0; iblis 2,0; kanatlı iblis 1,7; kor şövalyesi 2,0.
        ["cayir_tavsani"] = new("tavsan", 1f, "dort"),
        ["zehirli_sarmasik"] = new("zehirli_sarmasik", 1.0f, "bocek"),
        ["agac_ruhu"] = new("agac_ruhu", 1.0f, "iki"),
        ["yasli_agac_ruhu"] = new("yasli_agac_ruhu", 1.0f, "iki"),
        ["dev_esekarisi"] = new("dev_esekarisi", 1.0f, "bocek"),
        ["bataklik_kurbagasi"] = new("bataklik_kurbagasi", 1.0f, "dort"),
        ["suluk_yigini"] = new("suluk_yigini", 1.0f, "bocek"),
        ["kertenkele_adam"] = new("kertenkele", 1f, "iki"),
        ["kertenkele_savascisi"] = new("kertenkele_savascisi", 1f, "iki", Silah: "kilic_kertenkele"),
        ["bataklik_cadisi"] = new("cadi", 1.0f, "iki"),
        ["sis_cadisi"] = new("sis_cadisi", 1.0f, "iki"),
        ["kul_cadisi"] = new("kul_cadisi", 1.0f, "iki"),
        ["kum_solucani"] = new("solucan", 0.75f, "bocek"),
        ["magma_solucani"] = new("magma_solucani", 0.75f, "bocek"),
        ["ork_buyucusu"] = new("ork_buyucusu", 1.0f, "iki"),
        ["kukurt_bocegi"] = new("kukurt_bocegi", 1.0f, "bocek"),
        ["ates_elementali"] = new("ates_elementali", 1.0f, "iki"),
        ["alev_cini"] = new("alev_cini", 1.0f, "iki"),
        ["ruh_yakan"] = new("ruh_yakan", 1.0f, "iki"),
        ["kor_lordu"] = new("kor_lordu", 1.0f, "iki"),
        ["kor_bekcisi"] = new("kor_bekcisi", 1.0f, "iki"),
        ["karabasan"] = new("iblis", 1.0f, "iki"),
        ["iblis_okcusu"] = new("iblis_okcusu", 1.0f, "iki"),
        ["iblis_komutani"] = new("iblis_komutani", 1.0f, "iki"),
        ["kanatli_iblis"] = new("kanatli_iblis", 1.0f, "iki"),
        ["kor_sovalyesi"] = new("kor_sovalyesi", 1.0f, "iki"),
        ["kor_generali"] = new("kor_generali", 1.0f, "iki"),
        // Kül Kurdu ve Cehennem Tazısı yeni model istemedi: boz kurdun külrengi ve kor tonları.
        ["kul_kurdu"] = new("kul_kurdu", 0.8f, "dort"),
        ["cehennem_tazisi"] = new("cehennem_tazisi", 0.8f, "dort"),
        // Bosslar (Tripo HD v3.5, 10 bin üçgen): Kiklop 2,4 m; Demir Aygır 1,9; Yılan Kraliçesi 2,4; Lav Titanı 2,6; Kül Ejderi 2,6.
        ["tepegoz"] = new("tepegoz", 0.75f, "iki"),
        ["demir_tulpar"] = new("demir_tulpar", 1.0f, "dort"),
        ["sahmeran"] = new("sahmeran", 0.85f, "iki"),
        ["lav_titani"] = new("lav_titani", 0.75f, "iki"),
        ["kul_ejderi"] = new("kul_ejderi", 0.7f, "dort"),
        // Jungle etkinliğinin yaratıkları (istemci 0.47.0): var olan modeller orman/çamur tonlarında.
        ["jungle_kertenkele"] = new("zehirli_kertenkele", 1.0f, "iki"),   // kendi modeli (boynuzlu, iki ayaklı; 26.12.2026)
        ["jungle_orumcek"] = new("jungle_orumcek", 1.0f, "bocek"),
        ["jungle_trol"] = new("jungle_trol", 1.0f, "iki"),
        ["jungle_akrep"] = new("jungle_akrep", 1.0f, "bocek"),
        ["jungle_tas_muhafiz"] = new("jungle_tas_muhafiz", 0.8f, "iki", Yuru: 1.79f, Kos: 3.2f),
        ["jungle_harpi"] = new("jungle_harpi", 1f, "iki"),
        ["kabile_savascisi"] = new("kabile_savascisi", 1.0f, "iki"),
        ["kabile_okcusu"] = new("kabile_okcusu", 1.0f, "iki"),
        ["kabile_sefi"] = new("kabile_sefi", 1.0f, "iki"),
        // Jungle Fat Warrior: kendi modeli (Tripo HD v3.5, iskeletli; 21.12.2026), yana biraz geniş (göbekli), boyut 3,2 ile ~6,4 m.
        ["jungle_fat_warrior"] = new("jungle_fat_warrior", 1.0f, "iki", Wide: 1.12f),
        // Animasyonlu hazır modeller (Adım 3, CC0; Canavarlar/KAYNAKLAR.md). Boyları yaml'daki "boyut" ile çarpılır.
        ["gulyabani"] = new("gulyabani", 1f, "iki"),
        ["ocak_hortlagi"] = new("ocak_hortlagi", 1f, "iki"),
        // Unutulmuş Mahzen (süreli zindan): var olan modeller soğuk, solgun tonlarda; kral kendi modeliyle.
        ["mahzen_zombisi"] = new("mahzen_zombisi", 0.95f, "iki"),
        ["mahzen_hortlagi"] = new("mahzen_hortlagi", 1f, "iki"),
        ["mezar_orumcegi"] = new("mezar_orumcegi", 1.0f, "bocek"),
        ["mezar_cadisi"] = new("mezar_cadisi", 1.0f, "iki"),
        ["mezar_sovalyesi"] = new("mezar_sovalyesi", 1.0f, "iki"),
        ["mezar_krali"] = new("mezar_krali", 0.9f, "iki", new Color(1.35f, 1.3f, 1.3f), Silah: "kilic_mahzen"),   // elindeki, ödülünden çıkan Gravelord Blade
        ["lanetli_ustabasi"] = new("ustabasi", 1f, "iki", Silah: "gurz_demir"),
        // Sinsi Tilki: Quaternius'un animasyonlu kurdu, küçük ve turuncuya boyalı (paketteki tilki animasyonsuz ve yan yatık).
        // Önü +Z'ye çevrilmiş .glb (tools/canavar-modelleri/kurt_glb.py); 0,6 m gerçek boydur, eski FBX'te kutu şişkin ölçülüyordu.
        ["sinsi_tilki"] = new("tilki", 1f, "dort"),
        ["kul_yarasasi"] = new("yarasa", 1f, "iki", new Color(0.8f, 0.76f, 0.76f)),
        ["ejder_yavrusu"] = new("ejder_yavrusu", 1f, "iki"),
        ["haydut_ciragi"] = new("haydut", 1f, "iki", Silah: "kilic_celik"),
        ["haydut_reisi"] = new("haydut_reisi", 1f, "iki", Silah: "kilic_reis"),
    };

    /// Yürüme ve koşu kliplerinin dosyadaki boyda yerde aldığı yol (m/sn); tools/tripo/klip_hizi.py ölçer, klip değişince
    /// yeniden yazılır. Koşu klibi olmayanda ikinci sayı 0. Tabloda olmayan (uçan, sürünen) yaratığın klibi hep aynı hızda oynar.
    static readonly System.Collections.Generic.Dictionary<string, (float Yuru, float Kos)> KlipHizi = new()
    {
        ["agac_ruhu"] = (1.09f, 3.92f), ["ates_elementali"] = (1.11f, 4.02f), ["ates_semenderi"] = (0.91f, 0.00f),
        ["bataklik_kurbagasi"] = (0.56f, 0.00f), ["bataklik_trolu"] = (1.43f, 5.18f), ["boz_ayi"] = (1.57f, 5.04f),
        ["boz_kurt"] = (0.61f, 6.74f), ["cadi"] = (0.90f, 3.20f), ["curuk_zombi"] = (0.77f, 2.77f),
        ["demir_tulpar"] = (0.62f, 8.23f), ["dev_orumcek"] = (1.25f, 0.00f), ["goblin"] = (0.80f, 2.88f),
        ["gulyabani"] = (1.17f, 4.32f), ["haydut"] = (1.18f, 4.28f), ["haydut_reisi"] = (1.27f, 4.59f),
        ["iblis"] = (0.98f, 3.53f), ["jungle_fat_warrior"] = (1.05f, 3.78f), ["kanatli_iblis"] = (0.83f, 2.98f),
        ["kara_cam_akrebi"] = (1.14f, 0.00f), ["kara_cam_muhafiz"] = (1.20f, 4.34f), ["kertenkele"] = (1.17f, 4.17f),
        ["kor_sovalyesi"] = (1.26f, 4.54f), ["kukurt_bocegi"] = (1.27f, 0.00f), ["kul_ejderi"] = (1.11f, 6.18f),
        ["lav_golemi"] = (1.46f, 2.62f), ["lav_titani"] = (1.44f, 5.21f), ["mezar_krali"] = (1.45f, 5.26f), ["ogre"] = (1.47f, 5.33f), ["ork_buyucusu"] = (0.78f, 2.83f),
        ["ork_okcusu"] = (1.06f, 3.84f), ["ork_savascisi"] = (1.21f, 4.37f), ["tas_golem"] = (1.08f, 3.91f),
        ["tavsan"] = (1.57f, 0.00f), ["tepegoz"] = (1.33f, 4.82f), ["tilki"] = (0.53f, 3.20f), ["ustabasi"] = (1.26f, 4.55f),
        ["yaban_domuzu"] = (0.85f, 5.73f), ["zehirli_kertenkele"] = (1.05f, 1.88f),
        // varyant.py modelleri: iskeleti ve klipleri kaynak modelinkiyle aynı.
        ["cehennem_tazisi"] = (0.61f, 6.74f), ["goblin_krali"] = (0.80f, 2.88f), ["kara_cam_kolosu"] = (1.20f, 4.34f), ["volkan_devi"] = (1.08f, 3.91f),
        ["lav_devi"] = (1.08f, 3.91f), ["kabile_savascisi"] = (1.21f, 4.37f), ["kabile_sefi"] = (1.21f, 4.37f), ["kabile_okcusu"] = (1.06f, 3.84f),
        ["ork_savas_beyi"] = (1.21f, 4.37f), ["mezar_sovalyesi"] = (1.26f, 4.54f), ["kor_generali"] = (1.26f, 4.54f), ["mahzen_hortlagi"] = (1.17f, 4.32f),
        ["ocak_hortlagi"] = (1.17f, 4.32f), ["mezar_cadisi"] = (0.90f, 3.20f), ["kul_cadisi"] = (0.90f, 3.20f), ["sis_cadisi"] = (0.90f, 3.20f),
        ["alev_cini"] = (1.11f, 4.02f), ["ruh_yakan"] = (1.11f, 4.02f), ["kor_bekcisi"] = (1.11f, 4.02f), ["kor_lordu"] = (1.11f, 4.02f),
        ["iblis_komutani"] = (0.98f, 3.53f), ["iblis_okcusu"] = (0.98f, 3.53f), ["suru_lideri_kurt"] = (0.61f, 6.74f), ["kul_kurdu"] = (0.61f, 6.74f),
        ["kara_ayi"] = (1.57f, 5.04f), ["jungle_orumcek"] = (1.25f, 0.00f), ["mezar_orumcegi"] = (1.25f, 0.00f), ["kum_akrebi"] = (1.14f, 0.00f),
        ["dev_akrep"] = (1.14f, 0.00f), ["jungle_akrep"] = (1.14f, 0.00f), ["yasli_agac_ruhu"] = (1.09f, 3.92f), ["yasli_semender"] = (0.91f, 0.00f),
        ["kertenkele_savascisi"] = (1.17f, 4.17f), ["mahzen_zombisi"] = (0.77f, 2.77f), ["trol_sefi"] = (1.43f, 5.18f), ["jungle_trol"] = (1.43f, 5.18f),
        ["goblin_samani"] = (0.80f, 2.88f), ["goblin_okcusu"] = (0.80f, 2.88f),
    };

    /// Animasyon adı eşleme tablosu: hangi paketin hangi adı hangi harekete karşılık gelir. "Armature|Idle" gibi
    /// önekler atılır, büyük/küçük harf bakılmaz; ilk bulunan kullanılır. Yeni paket gelince buraya ad eklemek yeter.
    static readonly (string Rol, string[] Adlar)[] AnimAdlari =
    {
        ("idle", new[] { "idle", "idle_a", "idle_b", "unarmed_idle", "flying_idle", "idle_combat", "attacking_idle", "bekle" }),
        ("walk", new[] { "walk", "walking_a", "walking", "walk_forward", "fly", "flying", "yuru" }),
        ("run", new[] { "run", "running_a", "running", "gallop", "run_forward", "kos" }),
        ("attack", new[] { "attack", "1h_melee_attack_chop", "dagger_attack", "unarmed_melee_attack_punch_a", "bite_front",
            "bite", "punch", "sword_attack", "headbutt", "kick", "attack_1", "saldiri", "slash", "chop", "cast_a_spell", "box_01" }),
        ("attack2", new[] { "attack2" }),   // ikinci vuruş (olum_aktar.py HEPSI): saldırılar tekdüze olmasın
        ("hit", new[] { "hit", "hit_a", "hitreact", "hit_reaction", "recievehit", "receivehit", "hitrecieve", "damage", "darbe", "hit_to_body_01" }),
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

    /// Harita boşaltılınca (HaritaYukleyici.cs): canavar modelleri ve dokuları bırakılır.
    public static void Bosalt()
    {
        Cache.Clear();
        MixamoCache.Clear();
    }

    /// Canavarın model dosyası (modeli yoksa var olmayan bir yol döner).
    public static string Dosya(string id)
    {
        var info = Models.TryGetValue(id, out var mi) ? mi : new ModelInfo(id, 1f, "");
        string f = info.Yol ?? info.File;
        return f.StartsWith("res://") ? f : ModelDir + f + ".glb";
    }

    /// Canavarın modelini önbelleğe alır (yükleme ekranı): ilk göründüğünde oyun takılmasın.
    public static void OnYukle(string id)
    {
        var info = Models.TryGetValue(id, out var mi) ? mi : new ModelInfo(id, 1f, "");
        LoadModel(info.Yol ?? info.File);
    }

    /// Türün renk tonu (yoksa null); yaratık vitrini aynı modelin türlerini yan yana göstersin diye.
    public static Color? Ton(string id) => Models.TryGetValue(id, out var mi) ? mi.Tint : null;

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
    bool _idleDur;   // bekleme klibi yok, yürüme klibi durdurulup bekleme sayılır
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

    MonsterDef _def;            // kurulu modelin tanımı

    /// Modeli kurar. Üstündeki etki değişen yaratık sunucudan yeniden gelir (RemoteEntity.Init): aynı tanımla model
    /// yeniden kurulmaz. Kurulsaydı yatan ceset ayağa kalkar, yaşayanın saldırı/yürüme klibi yarıda kesilirdi.
    public void Setup(MonsterDef def)
    {
        if (def != null && ReferenceEquals(def, _def) && IsInstanceValid(_body)) return;
        _def = def;
        _silahDus?.Kill();
        _silahDus = null;
        _dead = false;          // yeni model ayakta başlar; ölüyse ardından gelen SetDead yatırır
        _deadT = _attackT = _hitT = -1;
        _actionUntil = 0;
        _donuk = false;
        _golgeliler = null;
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
        _silah = _silahBag = null;
        (_yuru, _kos) = info.Yuru > 0 ? (info.Yuru, info.Kos) : KlipHizi.GetValueOrDefault(info.File);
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
            var box = Bounds(m, info.Yol == null && mixamo == null);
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
            GozleriBagla(m);
            AnimHazirla(m, info.Atak);
            if (info.Silah != null) SilahTak(m, info.Silah);
            // Kanat ve kuyruk gölgeyi büyütmesin diye boy da hesaba girer.
            if (def != null) TemasGolgesi.Kur(this, Mathf.Clamp(Mathf.Min(_len * 0.55f, Height * 0.6f + 0.25f), 0.35f, 3f), 0.55f);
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

    /// deri: iskeletli .glb'de (Tripo) kutu dinlenme pozundan hesaplanır. FBX'ler eski ölçüyle kalır (Boy değerleri ona göre).
    static Aabb Bounds(Node n, bool deri = false)
    {
        var box = new Aabb();
        bool any = false;
        void Walk(Node x, Transform3D t)
        {
            if (x is Node3D n3) t = t * n3.Transform;
            if (x is MeshInstance3D mi && mi.Mesh != null)
            {
                var mt = t;
                // İskeletli mesh'in köşeleri bağlama uzayında: dinlenme pozundaki yeri kemik × ters bağlama ile bulunur
                // (yoksa kutu Tripo iskeletli modellerde 1,6-2,5 kat büyük çıkar, ad etiketi ve devrilme yanlış olur).
                if (deri && mi.Skin is Skin sk && sk.GetBindCount() > 0 && mi.GetParent() is Skeleton3D sp)
                {
                    int kb = sk.GetBindBone(0);
                    if (kb < 0) kb = sp.FindBone(sk.GetBindName(0));
                    if (kb >= 0) mt = t * mi.Transform.AffineInverse() * sp.GetBoneGlobalRest(kb) * sk.GetBindPose(0);
                }
                var b = mt * mi.Mesh.GetAabb();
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

    /// Quaternius yarasası ve ejderinde gözler ayrı, hareketsiz bir iskelettedir ("EyeArmature"): yüz kemiğine bağlanır,
    /// yoksa saldırırken ve ölürken gözler havada asılı kalır.
    static void GozleriBagla(Node3D m)
    {
        if (m.FindChild("EyeArmature*", true, false) is not Node3D goz) return;
        foreach (var x in m.FindChildren("*", "Skeleton3D", true, false))
        {
            if (x is not Skeleton3D sk || sk == goz || goz.IsAncestorOf(sk)) continue;
            int kemik = sk.FindBone("Face");
            if (kemik < 0) continue;
            var yer = (Yer(sk, m) * sk.GetBoneGlobalRest(kemik)).AffineInverse() * Yer(goz, m);
            var bag = new BoneAttachment3D { Name = "GozBagi", BoneName = "Face" };
            sk.AddChild(bag);
            goz.GetParent().RemoveChild(goz);
            goz.Owner = null;
            bag.AddChild(goz);
            goz.Transform = yer;
            return;
        }
    }

    /// Düğümün köke göre yeri (sahne ağacına girmeden de çalışır).
    static Transform3D Yer(Node3D n, Node kok)
    {
        var t = n.Transform;
        for (var p = n.GetParent(); p != null && p != kok; p = p.GetParent()) if (p is Node3D p3) t = p3.Transform * t;
        return t;
    }

    /// Modelin AnimationPlayer'ı varsa animasyonları rollere (bekle, yürü, koş, saldırı, darbe, ölüm) eşler.
    /// Beklemesi ya da yürümesi olmayan modelde hareket kodla verilmeye devam eder.
    void AnimHazirla(Node m, string atak = null)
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
        if (atak != null && adlar.TryGetValue(atak, out var ozel)) { _roller["attack"] = ozel; _roller.Remove("attack2"); }
        if (!_roller.ContainsKey("walk") && _roller.TryGetValue("run", out var r)) _roller["walk"] = r;
        // Uçan yaratıkta (yarasa, ejder) ayrı bekleme yok: havada kanat çırpması hem bekleme hem yürüme.
        // Tripo'nun dört/altı/sekiz ayaklı hazır klibi yalnız yürüme (canavar_klip.py artık bekleme de yazıyor; bu yedek):
        // beklemesi olmayan uçmayan yaratıkta beklerken yürüme ilk karesinde durur.
        _idleDur = !_roller.ContainsKey("idle") && _roller.TryGetValue("walk", out var yk) && !yk.ToLowerInvariant().Contains("fly");
        if (!_roller.ContainsKey("idle") && _roller.TryGetValue("walk", out var w)) _roller["idle"] = w;
        if (!_roller.ContainsKey("idle") || !_roller.ContainsKey("walk")) { _roller.Clear(); return; }
        foreach (var rol in new[] { "idle", "walk", "run" })
            if (_roller.TryGetValue(rol, out var ad) && ap.GetAnimation(ad) is Animation an)
            {
                an.LoopMode = Animation.LoopModeEnum.Linear;
                KaymayiAl(an);
            }
        foreach (var rol in new[] { "attack", "attack2", "hit", "death" })
            if (_roller.TryGetValue(rol, out var ad) && ap.GetAnimation(ad) is Animation an)
                an.LoopMode = Animation.LoopModeEnum.None;
        _anim = ap;
        SeyrekKlip.Ekle(ap, this);
        _anim.Play(_roller["idle"]);
        _anim.Seek(GD.Randf() * 0.8f, true);   // sürüdekiler aynı anda kıpırdamasın
        _loco = "idle";
    }

    /// Silahların gerçek boyu (m; yaratık 1,8 m iken) ve elin tuttuğu yer (kabzadan itibaren boyun oranı).
    static readonly System.Collections.Generic.Dictionary<string, (float Boy, float Tutus)> SilahBoyu = new()
    {
        ["kilic_celik"] = (0.9f, 0.1f), ["kilic_reis"] = (0.95f, 0.1f), ["kilic_kertenkele"] = (0.9f, 0.1f),
        ["gurz_demir"] = (0.68f, 0.18f), ["topuz_dal"] = (0.75f, 0.15f), ["balta_demir"] = (0.8f, 0.2f),
        ["yay_egitim"] = (1.3f, 0.5f), ["asa_totem"] = (1.45f, 0.45f), ["kilic_mahzen"] = (0.85f, 0.14f),
    };

    /// Yaratığın eline silah takar. Tripo iskeletlerinde el kemiğinin eksenleri modelden modele değişir; bu yüzden yön
    /// parmaklardan bulunur: kabza serçe parmaktan işaret parmağına uzanır, avucun ortasından geçer. Yay sol eldedir.
    void SilahTak(Node3D m, string ad)
    {
        var sk = Bul<Skeleton3D>(m);
        if (sk == null || (LoadModel("Silah/" + ad) ?? LoadModel("res://Silahlar/" + ad + ".glb")) is not PackedScene ps) return;   // yoksa oyuncuların silahından
        bool yay = ad.StartsWith("yay");
        string y = yay ? "L_" : "R_";
        int el = sk.FindBone(y + "Hand"), isaret = sk.FindBone(y + "Index1"), serce = sk.FindBone(y + "Pinky1"), orta = sk.FindBone(y + "Mid1");
        if (el < 0 || isaret < 0 || serce < 0 || orta < 0) return;
        Vector3 Yer(int b) => sk.GetBoneGlobalRest(b).Origin;
        var elYeri = Yer(orta).Lerp(Yer(el), 0.25f);
        var parmak = (Yer(orta) - Yer(el)).Normalized();
        var kabza = Yer(isaret) - Yer(serce);
        kabza = (kabza - parmak * kabza.Dot(parmak)).Normalized();
        var avuc = kabza.Cross(parmak).Normalized() * (yay ? -1f : 1f);   // avuç içinin baktığı yön
        // Kol sarkarken silah dümdüz ileri uzanmasın, ucu öne aşağı baksın: kabza bilekten parmaklara doğru yatık durur.
        if (!yay) (kabza, parmak) = (kabza.Rotated(avuc, 0.55f), parmak.Rotated(avuc, 0.55f));
        // İskeletin birimi modelden modele değişir: boylar modelin dünya boyundan geri hesaplanır.
        float olcek = 1f;
        for (Node3D n = sk; n != null && n != m.GetParent(); n = n.GetParent() as Node3D) olcek *= n.Scale.Y;
        var (boy, tutus) = SilahBoyu.GetValueOrDefault(ad, (1f, 0.12f));
        float kemikBoy = Bounds(m).Size.Y / Mathf.Max(olcek, 1e-4f);     // iskelet biriminde yaratığın boyu
        float uzun = boy / 1.8f * kemikBoy;
        // Silah dosyasında uzun eksen +Y, ağız ±X: ağız parmakların baktığı yöne gelir.
        var b = new Basis(parmak, kabza, parmak.Cross(kabza)).Scaled(Vector3.One * uzun);
        var tut = elYeri + avuc * kemikBoy * 0.016f - kabza * uzun * tutus;
        var bag = new BoneAttachment3D { Name = "Silah", BoneName = sk.GetBoneName(el) };
        sk.AddChild(bag);
        var s = ps.Instantiate<Node3D>();
        Stil.Uygula(s, Stil.Tur.Canavar);
        // Uzakta silah birkaç piksel: ayrı çizim çağrısına değmez.
        foreach (var g in s.FindChildren("*", "GeometryInstance3D", true, false))
            if (g is GeometryInstance3D gi) (gi.VisibilityRangeEnd, gi.VisibilityRangeEndMargin) = (32f, 3f);
        s.Transform = sk.GetBoneGlobalRest(el).AffineInverse() * new Transform3D(b, tut);
        bag.AddChild(s);
        _silah = s;
        _silahElde = s.Transform;
        _silahBag = bag;
    }

    Node3D _silah, _silahBag;     // eldeki silah ve bağlı olduğu el
    Transform3D _silahElde;       // eldeki yeri (yeniden doğunca geri konur)
    Tween _silahDus;

    /// Ölünce silah elden düşüp yere yatar (elde kalırsa ceset yatarken gürz havaya dikiliyor); dirilince ele döner.
    void SilahBirak(bool dus)
    {
        if (_silah == null || !IsInstanceValid(_silah) || !_silah.IsInsideTree()) return;
        _silahDus?.Kill();
        _silahDus = null;
        if (!dus)
        {
            if (_silah.GetParent() != _silahBag) _silah.Reparent(_silahBag, false);
            _silah.Transform = _silahElde;
            return;
        }
        if (_silah.GetParent() == this) return;
        _silah.Reparent(this);
        var ilk = _silah.Transform;
        var olcek = ilk.Basis.Scale;
        var uzun = ilk.Basis.Y.Normalized();
        uzun.Y = 0;
        if (uzun.LengthSquared() < 0.02f) uzun = Vector3.Back;
        uzun = uzun.Normalized();
        // Yassı yüzü (Z) yukarı bakacak biçimde yatar; ağırlık merkezi olduğu yere düşer.
        var yatik = new Basis(uzun.Cross(Vector3.Up), uzun, Vector3.Up);
        var orta = ilk * new Vector3(0, 0.5f, 0);
        orta.Y = 0.06f * olcek.Y;
        var q0 = ilk.Basis.Orthonormalized().GetRotationQuaternion();
        var q1 = yatik.Orthonormalized().GetRotationQuaternion();
        var orta0 = ilk * new Vector3(0, 0.5f, 0);
        var silah = _silah;
        _silahDus = CreateTween();
        _silahDus.TweenInterval(0.45);
        _silahDus.TweenMethod(Callable.From((float a) =>
        {
            if (!IsInstanceValid(silah)) return;
            var b = new Basis(q0.Slerp(q1, Mathf.Min(1f, a * 1.15f))).Scaled(olcek);
            var o = orta0.Lerp(orta, a);
            o.Y = Mathf.Lerp(orta0.Y, orta.Y, a * a);     // serbest düşüş
            silah.Transform = new Transform3D(b, o - b * new Vector3(0, 0.5f, 0));
        }), 0f, 1f, 0.42);
    }

    /// Tripo'nun hazır yürüme ve koşu klipleri kalçayı ileri taşır; canavarın yerini oyun verdiği için model önden gider,
    /// döngü başa sarınca geri sıçrar. İlk ve son kare arasındaki kayma kareler boyunca çıkarılır: klip yerinde yürür.
    /// Klip aynı modelin bütün canavarlarında ortaktır; ilk seferden sonra kayma kalmadığı için yeniden işlenmez.
    static void KaymayiAl(Animation an)
    {
        for (int iz = 0; iz < an.GetTrackCount(); iz++)
        {
            int son = an.TrackGetKeyCount(iz) - 1;
            if (son < 1 || an.TrackGetType(iz) != Animation.TrackType.Position3D || an.TrackIsCompressed(iz)) continue;
            var ilk = an.TrackGetKeyValue(iz, 0).AsVector3();
            var kayma = an.TrackGetKeyValue(iz, son).AsVector3() - ilk;
            if (kayma.Length() < 0.01f) continue;
            double t0 = an.TrackGetKeyTime(iz, 0), uzun = an.TrackGetKeyTime(iz, son) - t0;
            for (int k = 1; k <= son; k++)
                an.TrackSetKeyValue(iz, k, an.TrackGetKeyValue(iz, k).AsVector3() - kayma * (float)((an.TrackGetKeyTime(iz, k) - t0) / uzun));
        }
    }

    /// Bir kerelik animasyon (saldırı, darbe); bitene kadar yürüme/bekleme beklemeye alınır.
    /// vurusOnce > 0: klip, vuruşun en hızlı anından en çok bu kadar (gerçek sn) önce başlar.
    bool Oynat(string rol, double karisim = 0.12, float vurusOnce = 0f)
    {
        if (_anim == null || !_roller.TryGetValue(rol, out var ad)) return false;
        _anim.Play(ad, karisim);
        _anim.Seek(0, true);
        // Tripo hazır klipleri uzun (slash ~5 sn): saldırı en çok 1,3 sn, darbe 0,6 sn sürsün diye hızlandırılır.
        float uzun = (float)_anim.CurrentAnimationLength, sinir = rol is "attack" or "attack2" ? 1.4f : rol == "hit" ? 0.6f : 99f;
        _anim.SpeedScale = uzun > sinir ? uzun / sinir : 1f;
        float bas = 0f;
        if (vurusOnce > 0f)
        {
            float vurus = VurusTepesi(_anim.GetAnimation(ad));
            bas = Mathf.Max(0f, vurus - vurusOnce * _anim.SpeedScale);
            if (bas > 0f) _anim.Seek(bas, true);
            _vurusSuresi = (vurus - bas) / _anim.SpeedScale;
        }
        _actionUntil = _t + (uzun - bas) / _anim.SpeedScale - karisim;
        _loco = null;
        return true;
    }

    bool _donuk, _ikinciVurus;

    Vector3 ItkiYerel() =>
        _itki.LengthSquared() + _savrul.LengthSquared() < 1e-6f || _pose.GetParent() is not Node3D ust ? Vector3.Zero : ust.GlobalBasis.Inverse() * (_itki + _savrul);

    float _vurusSuresi;
    static readonly System.Collections.Generic.Dictionary<ulong, float> _tepeler = new();

    /// Saldırı klibinde vuruşun geldiği an (sn): gövdeye göre en hızlı giden kemiğin (pençe, silah eli, kafa) hızının tepesi.
    float VurusTepesi(Animation a)
    {
        ulong id = a.GetInstanceId();
        if (_tepeler.TryGetValue(id, out float v)) return v;
        var iskeletler = _pose.FindChildren("*", "Skeleton3D", true, false);
        if (iskeletler.Count == 0) return _tepeler[id] = 0f;
        var sk = (Skeleton3D)iskeletler[0];
        int n = sk.GetBoneCount();
        var donme = new int[n];
        var yer = new int[n];
        System.Array.Fill(donme, -1);
        System.Array.Fill(yer, -1);
        for (int t = 0; t < a.GetTrackCount(); t++)
        {
            if (a.TrackGetPath(t) is not { } y || y.GetSubNameCount() == 0) continue;
            int b = sk.FindBone(y.GetSubName(0));
            if (b < 0) continue;
            if (a.TrackGetType(t) == Animation.TrackType.Rotation3D) donme[b] = t;
            else if (a.TrackGetType(t) == Animation.TrackType.Position3D) yer[b] = t;
        }
        var dip = new Transform3D[n];
        var ust = new int[n];
        for (int b = 0; b < n; b++) { dip[b] = sk.GetBoneRest(b); ust[b] = sk.GetBoneParent(b); }
        var sira = new System.Collections.Generic.List<int>();   // üst kemik hep önce
        var bekleyen = new System.Collections.Generic.Queue<int>(sk.GetParentlessBones());
        while (bekleyen.TryDequeue(out int b))
        {
            sira.Add(b);
            foreach (int c in sk.GetBoneChildren(b)) bekleyen.Enqueue(c);
        }
        var simdi = new Transform3D[n];
        var once = new Vector3[n];
        const float Adim = 1f / 24f;
        float an = 0f, enHizli = 0f;
        for (float t = 0f; t <= a.Length; t += Adim)
        {
            float hizli = 0f;
            foreach (int b in sira)
            {
                var q = donme[b] >= 0 ? a.RotationTrackInterpolate(donme[b], t).Normalized() : dip[b].Basis.GetRotationQuaternion();
                var p = yer[b] >= 0 ? a.PositionTrackInterpolate(yer[b], t) : dip[b].Origin;
                var yerel = new Transform3D(new Basis(q), p);
                simdi[b] = ust[b] >= 0 ? simdi[ust[b]] * yerel : yerel;
                if (t > 0f) hizli = Mathf.Max(hizli, simdi[b].Origin.DistanceSquaredTo(once[b]));
                once[b] = simdi[b].Origin;
            }
            if (hizli > enHizli) { enHizli = hizli; an = t; }
        }
        return _tepeler[id] = Mathf.Min(an + 0.04f, (float)a.Length);
    }

    /// Saldırı hareketi. Döndürdüğü: vuruşun değmesine kalan süre (sn); hasar yazısı ve hedefin sarsılması o ana bekler.
    public float PlayAttack()
    {
        const float Once = 0.3f;
        if (_dead || _kind == "") return 0f;
        if (_anim != null)
        {
            // İki vuruşu olan yaratık çoğunlukla sırayla, arada bir aynısını yineleyerek saldırır.
            if (GD.Randf() < 0.7f) _ikinciVurus = !_ikinciVurus;
            if (_ikinciVurus && Oynat("attack2", vurusOnce: Once)) return _vurusSuresi;
            if (Oynat("attack", vurusOnce: Once)) return _vurusSuresi;
        }
        _attackT = 0;
        return 0.2f;   // öne atılışın en ileri anı
    }

    Vector3 _itki;           // darbede geriye itilme (dünya yönü × m), kendiliğinden söner; yalnız görüntü
    Vector3 _savrul, _savrulHedef;   // öldüren vuruş gövdeyi geri savurur, yattığı yerde kalır (yalnız görüntü)
    double _oluT = 9;
    double _durT;            // vuruş duraksaması: animasyon bu kadar daha donuk (sn)

    /// Darbe alınca kısa sarsılma. yon: darbenin gittiği yön (dünya; sıfırsa itilme yok), guc 0..1, dur: duraksama (sn).
    public void PlayHit(Vector3 yon = default, float guc = 0.45f, float dur = 0f)
    {
        yon.Y = 0;
        if (_dead && _oluT < 0.25 && _savrulHedef == Vector3.Zero && yon.LengthSquared() > 1e-6f) Savur(yon);   // ölüm haberi vuruştan bir an önce işlendi
        if (_dead || _kind == "") return;
        // Küçük yaratık çok, dev yaratık az savrulur.
        if (yon.LengthSquared() > 1e-6f) _itki = yon.Normalized() * (0.1f + 0.2f * guc) / Mathf.Max(1f, Height * 0.6f);
        if (dur > 0f && _durT <= 0) _durT = dur;
        // Saldırı animasyonu darbeyle kesilmesin: o sırada yalnız kodla kısa sarsılma.
        if (_anim != null && _t >= _actionUntil && Oynat("hit", 0.05)) return;
        _hitT = 0;
    }

    void Savur(Vector3 yon) => _savrulHedef = yon.Normalized() * Mathf.Clamp(1.5f / Mathf.Max(1f, Height * 0.8f), 0.25f, 1.1f);

    /// Ölünce yan yatar (modelli canavarda yavaşça devrilir).
    public void SetDead(bool dead)
    {
        if (_body == null) return;
        if (dead && !_dead)
        {
            _oluT = 0;
            if (_itki.LengthSquared() > 1e-4f) Savur(_itki);
        }
        if (!dead) _savrul = _savrulHedef = Vector3.Zero;
        if (dead != _dead) SilahBirak(dead);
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
        // Ölüm klibi yoksa (Tripo'nun "fall" klibi yere yatmıyor) gövde kodla yana devrilir, animasyon donar.
        if (dead && !_dead) { _deadT = 0; _anim?.Pause(); }
        if (!dead) { _deadT = -1; _body.Rotation = Vector3.Zero; _body.Position = Vector3.Zero; if (_anim != null && _dead) { _anim.Play(); _actionUntil = 0; _loco = null; } }
        _dead = dead;
    }

    const float DevBoy = 3f;            // bundan uzun yaratığın gölgesi uzakta da belli olur: hiç kapanmaz (m)
    List<GeometryInstance3D> _golgeliler;   // gölge düşüren parçalar; null: daha bakılmadı
    bool _golgesiz;
    double _golgeBak;

    /// Uzaktaki yaratık gölge haritasına çizilmez: kalabalık av yerinde yaratık başına iki kat üçgen demekti.
    void GolgeGuncelle(double delta)
    {
        if ((_golgeBak -= delta) > 0 || Height > DevBoy || GetViewport()?.GetCamera3D() is not { } kamera) return;
        _golgeBak = 0.25 + GD.Randf() * 0.1;   // hepsi aynı karede bakmasın
        if (_golgeliler == null)
        {
            _golgeliler = new();
            _golgesiz = false;
            foreach (var n in _body.FindChildren("*", "GeometryInstance3D", true, false))
                if (n is GeometryInstance3D { CastShadow: GeometryInstance3D.ShadowCastingSetting.On } gi) _golgeliler.Add(gi);
        }
        float sinir = GraphicsQuality.P.YaratikGolge - (_golgesiz ? 2f : 0f);   // sınırda yanıp sönmesin
        bool golgesiz = kamera.GlobalPosition.DistanceSquaredTo(GlobalPosition) > sinir * sinir;
        if (golgesiz == _golgesiz) return;
        _golgesiz = golgesiz;
        foreach (var gi in _golgeliler)
            if (IsInstanceValid(gi)) gi.CastShadow = golgesiz ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
    }

    public override void _Process(double delta)
    {
        if (_kind == "" || _pose == null) return;
        GolgeGuncelle(delta);
        float dt = (float)delta;
        // Duraksama: klip donar, saat ilerlemez (saldırı/darbe klibi kaldığı yerden sürer).
        if (_durT > 0)
        {
            _durT -= delta;
            if (_anim != null && !_dead)
            {
                if (_durT > 0) { if (_anim.IsPlaying()) { _donuk = true; _anim.Pause(); } return; }
            }
        }
        if (_donuk) { _donuk = false; if (_anim != null && !_dead) _anim.Play(); }
        _itki *= Mathf.Exp(-11f * dt);
        _oluT += dt;
        if (_dead) _savrul = _savrul.Lerp(_savrulHedef, 1f - Mathf.Exp(-7f * dt));
        _t += dt;
        bool moving = (DemoWalk || GetParent() is RemoteEntity re && (re.Moving || re.Kayiyor)) && !_dead;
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
                if (_kos > 0 && _roller.ContainsKey("run") && _hiz > _yuru * _k * (_loco == "run" ? 1.15f : 1.4f)) rol = "run";
                hizOrani = Mathf.Clamp(_hiz / ((rol == "run" ? _kos : _yuru) * _k), 0.6f, 2.2f);
            }
            if (rol != _loco) { _anim.Play(_roller[rol], 0.2); if (_idleDur && rol == "idle") _anim.Seek(0, true); _loco = rol; }
            _anim.SpeedScale = _idleDur && rol == "idle" ? 0f : hizOrani;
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
            _pose.Position = ileri + ItkiYerel();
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

        _pose.Position = pos + ItkiYerel();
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
            float lift = _kind == "bocek" ? Height * 0.6f : _kind == "iki" ? Mathf.Min(_len, Height * 0.4f) * 0.35f : Mathf.Min(_len, Height) * 0.35f;   // iki ayaklı yan yatınca gövde kalınlığı kadar kalkar
            _body.Position = new Vector3(0, lift * Mathf.Sin(e * Mathf.Pi * 0.5f), 0);
        }
    }

}
