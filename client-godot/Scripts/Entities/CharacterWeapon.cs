// Karakterin elindeki silah: kuşanılan silaha göre değişir (kendi karakterimizde envanterden, diğer oyuncularda
// sunucunun gönderdiği EntityInfo.weapon kodundan).
//
// - Eşyanın "model" alanı doluysa (esyalar.yaml → model: ozel_kilic) Silahlar/<model>.glb sağ ele takılır ve
//   eşyanın rengiyle boyanır: Meshy modellerindeki mavi kristaller o renge döner ve parlar, kenarlarda aynı renkte
//   hafif bir hale olur (Silahlar/silah.gdshader). Böylece aynı kılıç modeli pembe, mavi, yeşil, kırmızı, bordo olur.
//   Bu boyama yalnız "ozel_*" modellerde; kilic_*, hancer_*, asa_*, topuz_*, balta_*, pala kendi renkleriyle görünür
//   (WeaponTinted), parlak/doygun kısımları hafifçe ışır, nadir/unique eşyada kenarda eşyanın rengi belirir.
// - Model yoksa sınıfın standart silahı (karakter .glb'sindeki "Silah") kalır, eşyanın rengine doğru hafifçe boyanır
//   (gümüş, altın kakmalı, mithril, nadir mavi...).
//
// - Yükseltme ışıltısı (WeaponAura, Yavuz kararı 16.12.2026): silahta artıya göre renkli bir parıltı.
//   Unique silah +0'da bile beyaz-altın hafif ışır, +1'den itibaren kendi renginde; nadir silah +8'den itibaren kendi
//   renginde; diğerleri yüksek kademede +7'den itibaren kendi renginde, orta ve hafif kademede +8'den itibaren pembe.
//   Knight Online tarzı yumuşak parıltı (0.107.0): ışık yalnız EMISSION'dan, silahın ağzında/başında ve kenarlarında
//   (Silahlar/isilti_ortak.gdshaderinc: eksen maskesi + Fresnel; kabza ve sap sönük). Özel modelde silah.gdshader'ın
//   içinde (ek çizim yok), standart silahta toplamalı ek geçiş (isilti.gdshader). Yayılmayı ortamın glow'u verir
//   (Stil.cs, eşik 1,0); kenar eşiğin hemen üstünde. Kademe: +0 çok hafif kenar, +1..+6 renk ve güç yavaşça artar,
//   +7'den itibaren ağız boyunca akan ışık bandı, +10 uçta ince parlama, +9/+10 uçtan arada bir kıvılcım (AuraSparks).
//   Başkalarının silahının artısı sunucudan EntityInfo.weapon_plus ile gelir.
//
// Silahlar/<model>.glb biçimi (tools/meshy/silah_hazirla.py): uzun eksen +Y, sap ucu y=0, baş/uç y=1 (boy 1 birim),
// bıçağın geniş yüzü X ekseninde. Elde tutulan yer GripAt tablosunda (boyun oranı).
// Yeni modelin yeri, karakterdeki standart silahtan ölçülür: onun uzun ekseni, el kemiğine yakın ucu ve geniş yüzü.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    public const string WeaponDir = "res://Silahlar/";

    /// Silah boyu, karakter boyuna oranla (20.12.2026, Yavuz: "savaşçının silahı neredeyse kendisi kadar"): tür başına
    /// tek ölçü, böylece her sınıfta ve her modelde aynı oran. Karakterler ~1,85 m: kılıç ~0,95 m, hançer ~0,4 m (küçük
    /// bıçak), asa ~1,5 m, topuz ~0,8 m. Standart silah (karakter .glb'sindeki "Silah") da bu boya küçültülür.
    static readonly Dictionary<string, float> KindLength = new Dictionary<string, float>
    {
        { "kilic", 0.50f }, { "pala", 0.48f }, { "balta", 0.45f }, { "hancer", 0.22f },
        { "asa", 0.80f }, { "topuz", 0.42f }, { "gurz", 0.45f }, { "yay", 0.68f },
    };

    /// Modelin türü (KindLength anahtarı): adın ilk parçası; ozel_* için ikinci parça, cekic_* gürz sayılır.
    public static string WeaponKind(string model)
    {
        if (string.IsNullOrEmpty(model)) return "";
        var parts = model.Split('_');
        string k = parts[0] == "ozel" && parts.Length > 1 ? parts[1] : parts[0];
        return k == "cekic" ? "gurz" : k;
    }

    /// Sınıfın standart silahının türü (karakter .glb'sindeki "Silah").
    static string StdKind(CharacterClass c) => c switch
    {
        CharacterClass.ClassWarrior => "kilic",
        CharacterClass.ClassRogue => "hancer",
        _ => "asa",
    };

    /// Çevik hançerleri iki elde taşır (Yavuz, 20.12.2026): sol ele aynı hançerin aynası takılır.
    bool DualWield(string kind) => Class == CharacterClass.ClassRogue && kind == "hancer";

    /// Modelin elde tutulduğu yer (sap ucundan boyun oranı), türünün boyuna (KindLength) göre çarpan ve başı yukarı mı
    /// (asa/topuz ortasından tutulur: baş, dinlenme pozunda yukarı bakan uçtur; kılıç/hançerde baş, elden uzak uçtur).
    static readonly Dictionary<string, (float grip, float scale, bool headUp)> WeaponFit = new Dictionary<string, (float, float, bool)>
    {
        { "ozel_kilic", (0.11f, 1f, false) },
        { "ozel_hancer", (0.14f, 1f, false) },
        { "ozel_asa", (0.40f, 1f, true) },
        { "ozel_topuz", (0.30f, 1f, true) },
        // Güç topuzları ve gürzler (0.81.0): cekic_safir'in kopyası, safir başı eşyanın rengine boyanır (Zekâ topuzundan ayrı görünsün).
        { "ozel_gurz", (0.22f, 1f, true) },
        // Kendi renkleriyle gelen modeller (Aralık 2026, Meshy): boyanmaz, eşyanın rengi yalnız kenar halesinde görünür.
        { "kilic_celik", (0.10f, 1f, false) },
        { "kilic_kizil", (0.14f, 1f, false) },
        { "kilic_mor", (0.14f, 1f, false) },
        { "kilic_pembe", (0.12f, 1f, false) },
        { "kilic_sovalye", (0.17f, 1f, false) },
        { "kilic_suvari", (0.30f, 1.25f, false) }, // uzun saplı pala (Doomthorn Reaver): sapın ortasından tutulur
        { "pala", (0.14f, 1f, false) },
        { "balta_demir", (0.12f, 1f, false) },
        { "balta_buz", (0.12f, 1f, false) },
        { "hancer_celik", (0.17f, 1f, false) },
        { "hancer_buz", (0.20f, 1f, false) },
        { "hancer_kizil", (0.14f, 1f, false) },
        { "hancer_kukri", (0.14f, 1f, false) },
        { "hancer_mor", (0.17f, 1f, false) },
        { "hancer_pembe", (0.20f, 1f, false) },
        { "asa_mese", (0.40f, 1f, true) },
        { "asa_demir", (0.40f, 1f, true) },
        { "asa_buz", (0.40f, 1f, true) },
        { "asa_kizil", (0.40f, 1f, true) },
        { "asa_mor", (0.40f, 1f, true) },
        { "asa_pembe", (0.40f, 1f, true) },
        { "asa_ulu_agac", (0.40f, 1f, true) },
        { "asa_basbuyucu", (0.40f, 1f, true) },
        { "topuz_buz", (0.30f, 1f, true) },
        { "topuz_kizil", (0.30f, 1f, true) },
        // Aralık 2026, Yavuz'un Tripo silahları (fantasy weapon sayfasından ayrıldı, çevik silah):
        { "kilic_runlu", (0.15f, 1f, false) },
        { "balta_kizil", (0.12f, 1f, false) },
        { "hancer_yesil", (0.20f, 1f, false) },
        { "hancer_kor", (0.14f, 1f, false) },
        { "cekic_safir", (0.30f, 1f, true) },
        { "topuz_altin", (0.30f, 1f, true) },
        { "asa_yesil", (0.40f, 1f, true) },
        // Okçu yolu (18.12.2026): yer tutucu yay (tools/meshy/yay_yer_tutucu.py), ortasından tutulur.
        { "yay_yer_tutucu", (0.50f, 1f, true) },
        { "topuz_valor", (0.25f, 0.85f, true) }, // iri başlı: biraz küçük
        { "hancer_valor", (0.17f, 1f, false) }, // silah_ekle.py, hançer varsayılanı
        { "kilic_titan", (0.12f, 1f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "hancer_titan", (0.17f, 1f, false) }, // silah_ekle.py, hançer varsayılanı
        { "asa_titan", (0.40f, 1f, true) }, // silah_ekle.py, asa varsayılanı
        { "topuz_titan", (0.25f, 0.9f, true) }, // iri başlı: biraz küçük
        { "kilic_dragonlord", (0.12f, 1f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "asa_dragonlord", (0.40f, 1f, true) }, // silah_ekle.py, asa varsayılanı
        { "topuz_dragonlord", (0.28f, 0.95f, true) }, // iri başlı: biraz küçük
        { "yay_valor", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_titan", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_dragonlord", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_mahzen", (0.50f, 1.0f, true) }, { "topuz_mahzen", (0.30f, 1f, true) }, { "kilic_mahzen", (0.14f, 1f, false) },
        { "hancer_mahzen", (0.17f, 1f, false) }, { "asa_mahzen", (0.40f, 1f, true) }, // silah_boya.py
        { "yay_egitim", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_avci", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_gumus", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_mithril", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_runlu", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_yildiz", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_goksel", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_haydut", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_gulyabani", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_gece", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_akrep", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_kara_cam", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "yay_cark", (0.50f, 1.0f, true) }, // silah_ekle.py, yay varsayılanı
        { "kilic_reis", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_gumus", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_kertenkele", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_mithril", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_yildiz", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "hancer_keskin", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "hancer_gulyabani", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "hancer_gumus", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "hancer_runlu", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "hancer_yildiz", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "asa_gumus", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_mithril", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_totem", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_runlu", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_yildiz", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_ruh_atesi", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "topuz_egitim", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_kutsal", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_dal", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_gumus", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_runlu", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_yildiz", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_goksel", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_kor_isigi", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "gurz_tunc", (0.27f, 0.85f, true) }, // iri başlı: biraz küçük
        { "gurz_demir", (0.27f, 0.85f, true) }, // iri başlı: biraz küçük
        { "gurz_trol", (0.27f, 0.88f, true) }, // iri başlı: biraz küçük
        { "gurz_runlu", (0.27f, 0.85f, true) }, // iri başlı: biraz küçük
        { "gurz_yildiz", (0.28f, 0.92f, true) }, // iri başlı: biraz küçük
        { "gurz_goksel", (0.28f, 0.92f, true) }, // iri başlı: biraz küçük
        { "kilic_safir", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_yakut", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_gul", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_firtina", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "kilic_cark", (0.12f, 1.0f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "hancer_zumrut", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "hancer_gece_gulu", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "hancer_buz_kesen", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "hancer_kan", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
        { "asa_gul", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_buzul", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_alev", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_zumrut", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "asa_cark", (0.40f, 1.0f, true) }, // silah_ekle.py, asa varsayılanı
        { "topuz_yaprak", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_gul", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_gok", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_bordo", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "topuz_cark", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "gurz_cark", (0.27f, 0.85f, true) }, // iri başlı: biraz küçük
        { "hancer_cark", (0.17f, 1.0f, false) }, // silah_ekle.py, hançer varsayılanı
    };

    /// Elde duruşu tanımlı bütün modeller (SilahTuruTest).
    public static IEnumerable<string> SilahModelleri => WeaponFit.Keys;

    /// Model eşyanın rengine boyanır mı: yalnız eski "ozel_*" modeller (mavi kristalleri eşyanın rengine döner).
    /// Diğerleri Meshy'de kendi renkleriyle üretildi (kızıl, buz, pembe, mor...), dokuları olduğu gibi kalır.
    public static bool WeaponTinted(string model) => model != null && model.StartsWith("ozel_");

    static Shader _weaponShader;

    string _weaponId = "";
    readonly List<Node3D> _weaponNodes = new List<Node3D>(); // takılan modeller/kopyalar (BoneAttachment3D), sol el dahil
    MeshInstance3D _stdWeapon;
    Material _stdWeaponMat;  // standart silahın kendi malzemesi (boyamadan önce)
    bool _fitReady;
    Transform3D _fitBind;    // el kemiğinin bind pozu (mesh uzayı → kemik uzayı)
    Vector3 _fitHand, _fitAxis, _fitWide; // standart silahın elde tutulduğu nokta, uç yönü, geniş yüzü (mesh uzayı)
    float _fitLen, _fitUc;   // boy; elden uca uzaklık
    string _fitBone;
    float _bodyH;            // karakterin boyu (mesh uzayı, silahla aynı ölçü)
    string _leftBone;        // sol el kemiği (çift hançer)
    Transform3D _leftBind;   // mesh uzayı → sol el kemiği

    /// Elde görünecek silahı ayarlar (eşya kodu; boşsa sınıfın standart silahı) ve yükseltme artısı (ışıltı için).
    public void SetWeapon(string itemId, int plus = 0)
    {
        itemId ??= "";
        if (itemId == _weaponId && plus == _weaponPlus) return;
        _weaponId = itemId;
        _weaponPlus = plus;
        var item = GameDB.Item(itemId);
        if (item == null) SetWeaponLook("", null, false);
        else SetWeaponLook(item.Model, GameDB.ItemColor(item), item.Unique || item.Rare, WeaponAura(item, plus));
        YayDurusu(); // yay ↔ hançer: duruş, yürüme, koşma klipleri değişir
    }

    int _weaponPlus;

    /// Yakın dövüş ışıltısının rengi (ElementFx.Isilti): yükseltme ışıltısı varsa onun, yoksa silahın rengi; silah
    /// boyasızsa sıcak beyaz.
    public Color VurusRengi => _wAura?.color ?? _wColor ?? new Color(1f, 0.95f, 0.82f);

    /// Büyü hazırlığı için el noktası (ElementFx.Hazirlik): sağ (silah eli) ya da sol el kemiğine bağlı düğüm; ilk
    /// istenişte kurulur. Kemik bilinmiyorsa null.
    public Node3D ElNoktasi(bool sol)
    {
        string bone = sol ? _leftBone : _fitBone;
        var skel = Model != null ? FindNode<Skeleton3D>(Model) : null;
        if (skel == null || string.IsNullOrEmpty(bone) || skel.FindBone(bone) < 0) return null;
        string ad = sol ? "ElFxSol" : "ElFxSag";
        if (skel.GetNodeOrNull<BoneAttachment3D>(ad) is BoneAttachment3D eski && eski.BoneName == bone) return eski;
        skel.GetNodeOrNull(ad)?.QueueFree();
        var att = new BoneAttachment3D { Name = ad, BoneName = bone };
        skel.AddChild(att);
        return att;
    }

    /// Sol eldeki yayın tutma noktası çevresindeki dönüşü (radyan, model x ekseni).
    public static float YayDonus = Mathf.Pi / 2;

    /// Yayın kabzası modelin orta çizgisinde değil (model, kutusunun ortasına göre durur): kabzanın x'i (boyun oranı) ve
    /// kirişi öne bakan modeller (ters: 180° çevrilir). Yoksa yay avucun yanında havada duruyordu.
    static readonly Dictionary<string, (float kabza, bool ters)> YayKabza = new Dictionary<string, (float, bool)>
    {
        { "yay_akrep", (0.15f, false) }, { "yay_avci", (0.11f, false) }, { "yay_cark", (0.03f, false) }, { "yay_dragonlord", (-0.13f, true) },
        { "yay_egitim", (0.13f, false) }, { "yay_gece", (0.02f, false) }, { "yay_goksel", (-0.02f, false) }, { "yay_gulyabani", (0.04f, false) },
        { "yay_gumus", (0.04f, false) }, { "yay_haydut", (0.04f, false) }, { "yay_kara_cam", (0.03f, false) }, { "yay_mithril", (0.04f, false) },
        { "yay_runlu", (0.06f, false) }, { "yay_titan", (-0.29f, true) }, { "yay_valor", (-0.25f, true) }, { "yay_mahzen", (0.06f, false) }, { "yay_yildiz", (0.13f, false) },
    };

    /// Elinde yay var mı (Okçu yolu): yakın dövüş ışıltısı almaz.
    public bool YayTutuyor => GameDB.IsBow(GameDB.Item(_weaponId));

    string _wModel = "";
    Color? _wColor;
    bool _wGlow;
    (Color color, float power, int plus)? _wAura;

    /// Görünüşü doğrudan ayarlar: model (Silahlar/<model>.glb, boşsa standart silah), renk (null: boyasız),
    /// ışıltı (null: yok; WeaponAura).
    public void SetWeaponLook(string model, Color? color, bool glow, (Color color, float power, int plus)? aura = null)
    {
        _wModel = model ?? "";
        _wColor = color;
        _wGlow = glow;
        _wAura = aura;
        ApplyWeapon();
    }

    // ------------------------------------------------------------ yükseltme ışıltısı

    /// Orta ve hafif kademe silahların +8'den itibaren ışıltısı.
    public static readonly Color AuraPink = new Color(1f, 0.42f, 0.78f);
    /// Unique silahın +0'daki ışıltısı (kendi rengi +1'den itibaren).
    public static readonly Color AuraUniqueBase = new Color(1f, 0.93f, 0.78f);

    /// Silahın yükseltme ışıltısı (renk, güç 0..1); ışımıyorsa null. Kurallar dosyanın başında.
    public static (Color color, float power, int plus)? WeaponAura(Mmo.Net.Proto.ItemDef it, int plus)
    {
        if (it == null || it.Type != "silah") return null;
        plus = Mathf.Clamp(plus, 0, 10);
        if (it.Unique)
        {
            if (plus == 0) return (AuraUniqueBase, 0.32f, 0);
            return (AuraColor(GameDB.ItemColor(it)), 0.45f + 0.055f * plus, plus); // +1: 0.5 … +10: 1.0
        }
        if (it.Rare)
            return plus >= 8 ? (AuraColor(GameDB.ItemColor(it)), 0.6f + 0.2f * (plus - 8), plus) : null;
        if (it.Tier == "yuksek")
            return plus >= 7 ? (AuraColor(GameDB.ItemColor(it)), 0.5f + 0.5f / 3f * (plus - 7), plus) : null;
        return plus >= 8 ? (AuraPink, 0.6f + 0.2f * (plus - 8), plus) : null;
    }

    /// Eşya rengini ışıltıya uygun yapar: soluk/gri renkler biraz doygunlaşır, koyu renkler aydınlanır
    /// (toplamalı ışıkta koyu renk görünmez).
    static Color AuraColor(Color c)
    {
        float s = Mathf.Max(c.S, 0.35f);
        return Color.FromHsv(c.H, s, Mathf.Max(c.V, 0.95f));
    }

    static Shader _auraShader, _sparkShader;

    /// Işıltının eksendeki kapsamı: ağzın başladığı yer (boyun oranı; kabza ve sap bunun altında sönük kalır) ve yayda
    /// tutulan yer (iki kol ortadan uçlara parlar; diğerlerinde -1). grip: elde tutulan yer (sap ucundan boyun oranı).
    static (float from, float center) AuraSpan(string kind, float grip) => kind switch
    {
        "yay" => (0.15f, grip),
        "asa" => (0.6f, -1f),                    // baş
        "topuz" or "gurz" => (0.55f, -1f),       // baş
        "balta" => (0.45f, -1f),                 // ağız
        _ => (Mathf.Clamp(grip + 0.08f, 0.1f, 0.5f), -1f),   // kılıç, pala, hançer: kabzanın ve balçağın üstü
    };

    /// Işıltı değerlerini malzemeye yazar (silah.gdshader ya da isilti.gdshader; ikisi de isilti_ortak'ı içerir).
    /// Eksen malzemenin model uzayında: origin sap ucu, dir uca doğru, len boy.
    static void SetAuraParams(ShaderMaterial m, (Color color, float power, int plus)? aura, Vector3 origin, Vector3 dir,
        float len, (float from, float center) span)
    {
        if (aura == null) { m.SetShaderParameter("aura_power", 0f); return; }
        var a = aura.Value;
        m.SetShaderParameter("aura_color", new Vector3(a.color.R, a.color.G, a.color.B));
        m.SetShaderParameter("aura_power", a.power);
        m.SetShaderParameter("aura_level", (float)a.plus);
        m.SetShaderParameter("axis_origin", origin);
        m.SetShaderParameter("axis_dir", dir);
        m.SetShaderParameter("axis_len", len);
        m.SetShaderParameter("aura_from", span.from);
        m.SetShaderParameter("aura_center", span.center);
    }

    /// Standart silahın ışıltı geçişi (karakterin malzemesinin üstüne toplamalı, yalnız EMISSION).
    static ShaderMaterial AuraMaterial((Color color, float power, int plus) aura, Vector3 origin, Vector3 dir, float len,
        (float from, float center) span)
    {
        _auraShader ??= ResourceLoader.Load<Shader>(WeaponDir + "isilti.gdshader");
        if (_auraShader == null) return null;
        var m = new ShaderMaterial { Shader = _auraShader };
        SetAuraParams(m, aura, origin, dir, len, span);
        return m;
    }

    static QuadMesh _sparkMesh;

    /// +9 ve +10: silahın ucundan arada bir kopan küçük kıvılcımlar (+9'da 2, +10'da 3 parçacık; çift hançerde en çok 6).
    /// CPUParticles3D: bu kadar az parçacıkta GPU parçacığının her karelik işlem geçişinden ucuz, OpenGL'de de aynı.
    /// Tek çizim çağrısı; dünya uzayında uçar (silah sallanınca geride kalır). tip: parent uzayında silahın ucu.
    static CpuParticles3D AuraSparks((Color color, float power, int plus) aura, Vector3 tip, Vector3 up)
    {
        if (aura.plus < 9) return null;
        _sparkShader ??= ResourceLoader.Load<Shader>(WeaponDir + "kivilcim.gdshader");
        if (_sparkShader == null) return null;
        if (_sparkMesh == null)
        {
            var sm = new ShaderMaterial { Shader = _sparkShader };
            _sparkMesh = new QuadMesh { Size = new Vector2(0.05f, 0.05f), Material = sm };
        }
        var hot = aura.color.Lerp(Colors.White, 0.45f);
        // Ömrün ilk ~%35'inde görünür, sonra söner: 2,4 sn'de 2-3 kıvılcım, aralarında boşluk ("arada bir").
        var curve = new Curve();
        curve.AddPoint(new Vector2(0f, 0.6f));
        curve.AddPoint(new Vector2(0.08f, 1f));
        curve.AddPoint(new Vector2(0.35f, 0f));
        curve.AddPoint(new Vector2(1f, 0f));
        return new CpuParticles3D
        {
            Name = "Kivilcim",
            Amount = aura.plus >= 10 ? 3 : 2,
            Lifetime = 2.4,
            Randomness = 0.6f,
            LocalCoords = false,
            Mesh = _sparkMesh,
            Position = tip,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.03f,
            Direction = up,
            Spread = 50f,
            InitialVelocityMin = 0.15f,
            InitialVelocityMax = 0.35f,
            Gravity = new Vector3(0, -0.25f, 0),
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.0f,
            ScaleAmountCurve = curve,
            Color = hot,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// node altındaki mesh'lerin, eksen (origin, dir) boyunca en küçük ve en büyük konumu (node uzayında).
    static (float min, float max) AxisExtent(Node n, Transform3D xf, Vector3 origin, Vector3 dir)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        void Walk(Node c, Transform3D t)
        {
            if (c is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    foreach (var v in mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                    {
                        float d = (t * v - origin).Dot(dir);
                        lo = Mathf.Min(lo, d);
                        hi = Mathf.Max(hi, d);
                    }
            foreach (var k in c.GetChildren())
                if (k is Node3D k3) Walk(k3, t * k3.Transform);
        }
        Walk(n, xf);
        return lo <= hi ? (lo, hi) : (0f, 0f);
    }

    /// Mesh uzayında karakterin orta düzlemine (x=0) göre ayna: sağ eldeki yerleşimden sol elinkini çıkarır.
    static readonly Basis MirrorX = new Basis(new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1));

    /// Silah yerleşimini (geometri → mesh uzayı) sol ele aynalar. Dönüşüm aynalı olmasın (yüzler ters dönmesin) diye
    /// geometri de kendi kalınlık ekseninde (flip) aynalanır: bıçak o eksende simetrik olduğundan aynı görünür.
    static Transform3D MirrorPlacement(Transform3D place, Transform3D flip)
    {
        var m = new Transform3D(MirrorX, Vector3.Zero);
        return m * place * flip;
    }

    /// Takılan bir silah kopyası/modeli için el kemiğine bağlı düğüm.
    BoneAttachment3D NewAttachment(Skeleton3D skel, string bone, string name)
    {
        var att = new BoneAttachment3D { Name = name, BoneName = bone };
        skel.AddChild(att);
        _weaponNodes.Add(att);
        return att;
    }

    /// Standart silah, türünün boyuna küçültülmüş sabit bir kopya olarak (deri bağsız) el kemiğine takılır; çevikte sol ele
    /// de. Boyu zaten uygunsa (asalar) deri bağlı asıl silah görünür kalır, ışıltı onun kopyasına eklenir.
    void AttachStd(Material mat, (Color color, float power, int plus)? aura)
    {
        var skel = _stdWeapon.GetNodeOrNull<Skeleton3D>(_stdWeapon.Skeleton) ?? FindNode<Skeleton3D>(Model);
        if (skel == null || _stdWeapon.Mesh == null) return;
        string kind = StdKind(Class);
        float s = Mathf.Min(1f, _bodyH * KindLength[kind] / _fitLen);
        bool dual = DualWield(kind) && _leftBone != null;
        bool copy = s < 0.97f || dual;
        _stdWeapon.Visible = !copy;
        if (!copy && aura == null) return;
        // El noktası çevresinde küçült (mesh uzayı).
        var place = new Transform3D(Basis.Identity.Scaled(Vector3.One * s), _fitHand - _fitHand * s);
        var n = _fitWide.Cross(_fitAxis).Normalized();
        var flipB = new Basis(Vector3.Right - 2 * n * n.X, Vector3.Up - 2 * n * n.Y, Vector3.Back - 2 * n * n.Z);
        var flip = new Transform3D(flipB, 2 * n * n.Dot(_fitHand));
        // Işıltı ekseni: sap ucundan (eksendeki en küçük konum) uca; el bunun grip oranında.
        ShaderMaterial auraMat = null;
        Vector3 tip = Vector3.Zero;
        if (aura != null)
        {
            var (lo, hi) = AxisExtent(_stdWeapon, Transform3D.Identity, _fitHand, _fitAxis);
            float len = Mathf.Max(hi - lo, 0.01f);
            auraMat = AuraMaterial(aura.Value, _fitHand + _fitAxis * lo, _fitAxis, len, AuraSpan(kind, -lo / len));
            tip = _fitHand + _fitAxis * hi;
        }

        void One(string bone, Transform3D bind, Transform3D xf, string name)
        {
            var att = NewAttachment(skel, bone, name);
            var mi = new MeshInstance3D { Mesh = _stdWeapon.Mesh, Transform = bind * xf };
            att.AddChild(mi);
            if (copy) IzEkle(mi, _fitHand + _fitAxis * (_fitUc * 0.3f), _fitHand + _fitAxis * _fitUc, kind);
            if (copy) mi.MaterialOverride = mat;
            else { mi.MaterialOverride = auraMat; mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
            if (copy && auraMat != null)
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    var m = (Material)(mat ?? mi.Mesh.SurfaceGetMaterial(i))?.Duplicate();
                    if (m != null) { m.NextPass = auraMat; mi.SetSurfaceOverrideMaterial(i, m); }
                }
            if (aura == null) return;
            var sparks = AuraSparks(aura.Value, tip, _fitAxis);
            if (sparks != null) mi.AddChild(sparks);
        }
        One(_fitBone, _fitBind, place, "StdSilah");
        if (dual) One(_leftBone, _leftBind, MirrorPlacement(place, flip), "StdSilahSol");
    }

    /// Model kurulunca (Setup) çağrılır: standart silahı bul, ölç, seçili silahı tak.
    void InitWeapon()
    {
        _weaponNodes.Clear(); // eski modeller Model ile birlikte silindi
        _stdWeapon = null;
        _stdWeaponMat = null;
        _fitReady = false;
        if (Model == null) return;
        _stdWeapon = FindWeaponMesh(Model);
        if (_stdWeapon != null)
        {
            _stdWeaponMat = _stdWeapon.GetActiveMaterial(0);
            _fitReady = MeasureStdWeapon();
            if (_fitReady) MeasureBody();
        }
        ApplyWeapon();
    }

    static MeshInstance3D FindWeaponMesh(Node n)
    {
        if (n is MeshInstance3D mi && mi.Name == "Silah") return mi;
        foreach (var c in n.GetChildren())
        {
            var r = FindWeaponMesh(c);
            if (r != null) return r;
        }
        return null;
    }

    void ApplyWeapon()
    {
        TakSilah();
        BinekSilahi();
        if (!_silahGizli) return;
        _silahGizli = false;
        SilahGizle();
    }

    void TakSilah()
    {
        foreach (var n in _weaponNodes)
            if (IsInstanceValid(n))
            {
                n.GetParent()?.RemoveChild(n);
                n.QueueFree();
            }
        _weaponNodes.Clear();
        IzSil();
        if (_stdWeapon == null) return;

        if (_wModel != "" && _fitReady && AttachModel(_wModel, _wColor ?? Colors.White, _wGlow, _wAura))
        {
            _stdWeapon.Visible = false;
            return;
        }
        _stdWeapon.Visible = true;
        TintStd(_wColor);
        if (_fitReady) AttachStd(_stdWeapon.MaterialOverride, _wAura);
    }

    /// Karakterin boyu (gövde mesh'lerinin en yüksek AABB'si, silahla aynı mesh uzayında) ve sol el kemiği.
    void MeasureBody()
    {
        _bodyH = 0;
        void Walk(Node n)
        {
            if (n is MeshInstance3D mi && mi != _stdWeapon && mi.Mesh != null && mi.Skin != null)
                _bodyH = Mathf.Max(_bodyH, mi.Mesh.GetAabb().Size.Y);
            foreach (var c in n.GetChildren()) Walk(c);
        }
        Walk(Model);
        if (_bodyH < 0.5f) _bodyH = 1.85f;

        _leftBone = null;
        var skel = _stdWeapon.GetNodeOrNull<Skeleton3D>(_stdWeapon.Skeleton) ?? FindNode<Skeleton3D>(Model);
        if (skel == null || !_fitBone.Contains("Right")) return;
        string left = _fitBone.Replace("Right", "Left");
        int li = skel.FindBone(left), ri = skel.FindBone(_fitBone);
        if (li < 0 || ri < 0) return;
        // Sağ elin bind pozu üzerinden mesh uzayı → iskelet uzayı, oradan sol elin dinlenme pozuna.
        _leftBind = skel.GetBoneGlobalRest(li).AffineInverse() * skel.GetBoneGlobalRest(ri) * _fitBind;
        _leftBone = left;
    }

    // ------------------------------------------------------------ standart silah

    void TintStd(Color? c)
    {
        if (c == null || _stdWeaponMat is not BaseMaterial3D src)
        {
            _stdWeapon.MaterialOverride = null;
            return;
        }
        var m = (BaseMaterial3D)src.Duplicate();
        // Rengine doğru hafif ton: gri/gümüş silah neredeyse aynı kalır, altın ve nadir mavi belli olur.
        m.AlbedoColor = src.AlbedoColor * Colors.White.Lerp(c.Value.Lightened(0.15f), 0.55f);
        _stdWeapon.MaterialOverride = m;
    }

    /// Standart silahın mesh uzayındaki ekseni, eli ve boyu. Silah tek kemiğe (sağ el) deri bağlıdır.
    bool MeasureStdWeapon()
    {
        var mi = _stdWeapon;
        var skin = mi.Skin;
        var skel = mi.GetNodeOrNull<Skeleton3D>(mi.Skeleton) ?? FindNode<Skeleton3D>(Model);
        if (skin == null || skel == null || mi.Mesh == null) return false;
        var arrays = mi.Mesh.SurfaceGetArrays(0);
        var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if (verts.Length < 8) return false;

        // Hangi kemiğe bağlı: ilk köşenin en ağır kemiği (skin bind sırası).
        int bindIdx = 0;
        var bones = arrays[(int)Mesh.ArrayType.Bones];
        var weights = arrays[(int)Mesh.ArrayType.Weights];
        if (bones.VariantType == Variant.Type.PackedInt32Array && weights.VariantType == Variant.Type.PackedFloat32Array)
        {
            var b = bones.AsInt32Array();
            var w = weights.AsFloat32Array();
            int per = b.Length / verts.Length;
            if (per > 0)
            {
                int best = 0;
                for (int k = 1; k < per; k++) if (w[k] > w[best]) best = k;
                bindIdx = b[best];
            }
        }
        if (bindIdx < 0 || bindIdx >= skin.GetBindCount()) return false;
        _fitBind = skin.GetBindPose(bindIdx);
        int boneIdx = skin.GetBindBone(bindIdx);
        string boneName = skin.GetBindName(bindIdx);
        if (string.IsNullOrEmpty(boneName) && boneIdx >= 0) boneName = skel.GetBoneName(boneIdx);
        if (string.IsNullOrEmpty(boneName)) return false;
        _fitBone = boneName;

        // Ana eksenler (kovaryansın en büyük iki özvektörü, kuvvet yöntemi).
        var c = Vector3.Zero;
        foreach (var v in verts) c += v;
        c /= verts.Length;
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var v0 in verts)
        {
            var v = v0 - c;
            xx += v.X * v.X; xy += v.X * v.Y; xz += v.X * v.Z;
            yy += v.Y * v.Y; yz += v.Y * v.Z; zz += v.Z * v.Z;
        }
        var cov = new Basis(new Vector3(xx, xy, xz), new Vector3(xy, yy, yz), new Vector3(xz, yz, zz));
        var a = PowerIter(cov, new Vector3(0.3f, 0.9f, 0.4f));
        float la = a.Dot(cov * a);
        var deflated = new Basis(
            cov.Column0 - a * (la * a.X),
            cov.Column1 - a * (la * a.Y),
            cov.Column2 - a * (la * a.Z));
        var wide = PowerIter(deflated, a.Cross(Vector3.Up).LengthSquared() > 0.01f ? a.Cross(Vector3.Up) : a.Cross(Vector3.Right));
        wide = (wide - a * wide.Dot(a)).Normalized();

        float min = float.MaxValue, max = float.MinValue;
        foreach (var v in verts)
        {
            float s = (v - c).Dot(a);
            if (s < min) min = s;
            if (s > max) max = s;
        }
        var hand = _fitBind.AffineInverse().Origin; // kemiğin dinlenme pozundaki yeri (mesh uzayı)
        float sh = (hand - c).Dot(a);
        // El, silahın sap ucuna yakın: eksen sap ucundan başa doğru baksın.
        if (Mathf.Abs(sh - min) > Mathf.Abs(sh - max))
        {
            a = -a;
            (min, max) = (-max, -min);
            sh = -sh;
        }
        sh = Mathf.Clamp(sh, min, max);
        _fitAxis = a;
        _fitWide = wide;
        _fitLen = max - min;
        _fitUc = max - sh;
        _fitHand = c + a * sh;
        return _fitLen > 0.05f;
    }

    static Vector3 PowerIter(Basis m, Vector3 v)
    {
        v = v.Normalized();
        for (int i = 0; i < 40; i++)
        {
            var n = m * v;
            if (n.LengthSquared() < 1e-12f) break;
            v = n.Normalized();
        }
        return v;
    }

    /// Binekte silah elinin duruşu: asa ve topuz dik, yay bacağın dışında dik; kılıç ve hançer klipteki gibi (null).
    /// Dönen değer elin iskelet uzayındaki yönü: silahın eksenleri (x geniş yüz, y uç, z kalınlık) istenen yöne gelir.
    void BinekSilahi()
    {
        if (_mount == null || !_fitReady) return;
        Basis? el = null;
        string tur = _wModel != "" ? WeaponKind(_wModel) : Class is CharacterClass.ClassMage or CharacterClass.ClassPriest ? "asa" : "";
        bool yay = YayTutuyor && _leftBone != null;
        if (yay || tur is "asa" or "topuz" or "gurz")
        {
            Basis silah;
            Node3D dugum = null;
            foreach (var n in _weaponNodes) if (IsInstanceValid(n) && n.Name.ToString().StartsWith("OzelSilah")) dugum = n;
            if (dugum != null && dugum.GetChildCount() > 0 && dugum.GetChild(0) is Node3D m) silah = m.Transform.Basis.Orthonormalized();
            else silah = (_fitBind.Basis * new Basis(_fitWide, _fitAxis, _fitWide.Cross(_fitAxis))).Orthonormalized();
            if (dugum == null && _fitAxis.Y < 0) silah = new Basis(-silah.X, -silah.Y, silah.Z);   // standart asanın başı yukarı
            if (silah.Determinant() < 0) silah.Z = -silah.Z;   // sol eldeki model aynalı
            var y = (yay ? new Vector3(0.42f, 0.86f, 0.3f) : new Vector3(-0.22f, 0.94f, 0.24f)).Normalized();
            var z = (yay ? Vector3.Right : Vector3.Back).Slide(y).Normalized();
            var hedef = new Basis(y.Cross(z), y, z);
            el = hedef * silah.Inverse();
        }
        _mount.SilahEli(yay, el);
    }

    // ------------------------------------------------------------ özel model

    bool AttachModel(string model, Color color, bool glowing, (Color color, float power, int plus)? aura)
    {
        var scene = LoadFirst(WeaponDir + model);
        if (scene == null) return false;
        var skel = _stdWeapon.GetNodeOrNull<Skeleton3D>(_stdWeapon.Skeleton) ?? FindNode<Skeleton3D>(Model);
        if (skel == null) return false;

        var fit = WeaponFit.TryGetValue(model, out var f) ? f : (0.15f, 1f, false);
        string kind = WeaponKind(model);
        float len = (KindLength.TryGetValue(kind, out var kl) ? _bodyH * kl : _fitLen) * fit.Item2;
        var axis = _fitAxis;
        // Savaşçı gürzü ve çekici kılıç gibi tutar (klipleri kılıç klipleri): başı yukarı bakınca önkolun içinde kayboluyordu.
        if (fit.Item3 && axis.Y < 0 && Class != CharacterClass.ClassWarrior) axis = -axis;
        var y = axis * len;
        var x = _fitWide * len;
        var z = _fitWide.Cross(axis).Normalized() * len;
        var origin = _fitHand - axis * (fit.Item1 * len);
        var meshXf = new Transform3D(new Basis(x, y, z), origin);

        // Meshy modeli: sap y=0, uç y=1, boy 1 birim.
        // Işıltı silah.gdshader'ın içinde (ek çizim yok); eksen model uzayında: sap y=0, uç y=1.
        var span = AuraSpan(kind, fit.Item1);
        void One(string bone, Transform3D bind, Transform3D xf, string name)
        {
            var att = NewAttachment(skel, bone, name);
            var inst = scene.Instantiate<Node3D>();
            inst.Transform = bind * xf;
            att.AddChild(inst);
            IzEkle(inst, Vector3.Up * Mathf.Lerp(fit.Item1, 1f, 0.3f), Vector3.Up, kind);
            PaintWeapon(inst, color, glowing ? 1.6f : 1.0f, WeaponTinted(model), aura, span);
            if (aura == null) return;
            // Kıvılcım ucu: yayda üst kol, asa/topuzda baş, kılıçta uç (hepsi y=1).
            var sparks = AuraSparks(aura.Value, Vector3.Up, Vector3.Up);
            if (sparks != null) inst.AddChild(sparks);
        }
        // Yay, Longbow klipleri olan karakterde (Mixamo, sol elde yay) sol elde; öbür silahlar sağ elde.
        bool solYay = kind == "yay" && Class == CharacterClass.ClassRogue && !_builtIn && _leftBone != null;
        if (!solYay) One(_fitBone, _fitBind, meshXf, "OzelSilah");
        // Sol el: model uzayında kalınlık ekseni z (geniş yüz x'te), onda aynalanır.
        if ((DualWield(kind) || solYay) && _leftBone != null)
        {
            var sol = MirrorPlacement(meshXf, new Transform3D(Basis.Identity.Scaled(new Vector3(1, 1, -1)), Vector3.Zero));
            // Yay: kılıç gibi yerleşince Longbow bekleme pozunda yatay kalıyor; tutma noktası çevresinde model x ekseninde
            // 90° döner, kollar yukarı-aşağı olur (--okcu ölçümü).
            if (solYay)
            {
                var (kabza, ters) = YayKabza.TryGetValue(model, out var yk) ? yk : (0f, false);
                sol *= new Transform3D(Basis.Identity, new Vector3(0, fit.Item1, 0)) * new Transform3D(new Basis(Vector3.Right, YayDonus), Vector3.Zero)
                    * new Transform3D(ters ? new Basis(Vector3.Up, Mathf.Pi) : Basis.Identity, new Vector3(ters ? kabza : -kabza, -fit.Item1, 0));
            }
            One(_leftBone, _leftBind, sol, "OzelSilahSol");
        }
        return true;
    }

    /// Geliştirici aracı (ikon çizimi) için: bir silah modelini eşya rengiyle boyar.
    public static void PaintWeaponNode(Node n, string model, Color color, float glow) => PaintWeapon(n, color, glow, WeaponTinted(model), null, default);

    static void PaintWeapon(Node n, Color color, float glow, bool tinted, (Color color, float power, int plus)? aura,
        (float from, float center) span)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var src = mi.Mesh.SurfaceGetMaterial(i) as BaseMaterial3D;
                var tex = src?.AlbedoTexture;
                _weaponShader ??= ResourceLoader.Load<Shader>(WeaponDir + "silah.gdshader");
                if (_weaponShader == null) return;
                var m = new ShaderMaterial { Shader = _weaponShader };
                if (tex != null) m.SetShaderParameter("albedo_tex", tex);
                if (src?.NormalTexture != null)
                {
                    m.SetShaderParameter("normal_tex", src.NormalTexture);
                    if (src.RoughnessTexture != null) m.SetShaderParameter("orm_tex", src.RoughnessTexture);
                    m.SetShaderParameter("ayrinti", 1f);
                }
                m.SetShaderParameter("tint", color);
                m.SetShaderParameter("glow", glow);
                m.SetShaderParameter("tint_mix", tinted ? 1.0f : 0.0f);
                // Model uzayı = silahın kendi uzayı (glb'de mesh düğümü kökte, dönüşümsüz).
                SetAuraParams(m, aura, Vector3.Zero, Vector3.Up, 1f, span);
                mi.SetSurfaceOverrideMaterial(i, m);
            }
        }
        foreach (var c in n.GetChildren()) PaintWeapon(c, color, glow, tinted, aura, span);
    }
}
