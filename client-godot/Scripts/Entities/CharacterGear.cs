// Karakterin üstünde görünen takılı eşyalar (silah dışında): kask, zırh, eldiven, çizme, yüzük, küpe, kemer, kolye.
// Silah ayrı sistemde (CharacterWeapon.cs). Kendi karakterimizde envanterden, diğer oyuncularda sunucunun gönderdiği
// EntityInfo.gear listesinden gelir (0.59.0+).
//
// Eşyanın "model" alanı doluysa (esyalar.yaml → model: kask_demir) Giyim/<model>.glb karakterin vücudundaki yerine
// takılır; boşsa eşya karakterde görünmez (yalnız pencerede ikonu). Yerleşim ve model biçimi: Giyim/OKU.md.
//
// Soketler (anatomiye uygun takma yerleri) her karakter modelinde kendiliğinden ölçülür: dinlenme pozunda her kemiğe
// bağlı köşelerin kutusu çıkarılır (baş, boyun, göğüs, eller, kalça, ayaklar) ve yerler bu kutulardan bulunur:
//   Kask      baş kutusunun ortası               Küpe 1 / 2  sağ / sol kulak (baş kutusunun yanları)
//   Kolye     boynun dibi, önü                    Zırh        göğsün ortası
//   Eldiven   iki el (sol el aynalanır)           Yüzük 1 / 2 sağ / sol elin parmak hizası
//   Kemer     belin ortası                        Çizme       iki ayağın tabanı (sol aynalanır)
// (1 numaralar sağ tarafta: Karakter penceresinde karakter bize bakar, sağ eli ekranın solunda; 1'li yuvalar da solda.)
// Böylece aynı yüzük modeli insan ve elf, savaşçı ve büyücü karakterlerin hepsinde parmağa denk gelir.
//
// Soket uzayı: +Y yukarı, +X karakterin sağı, +Z karakterin arkası (Godot'ta karakter -Z'ye bakar), 1 birim = 1 m,
// 1,8 m boyunda bir karaktere göre. Karakter daha kısa/uzunsa model aynı oranda küçülür/büyür.
//
// Tam zırh (giyilen gövde): Giyim/<model>.glb kendi iskeletini (karakterlerle aynı kemik adları: Hips, Spine02, Head,
// LeftHand...) ve deriye bağlı mesh'lerini içeriyorsa, mesh'ler karakterin iskeletine bağlanır ve animasyonla birlikte
// hareket eder. Zırh yuvasında böyle bir model takılınca karakterin kendi gövdesi gizlenir (Meshy'de "aynı karakter,
// başka zırhla" üretilip aynı iskelete bağlanan model). Kask/eldiven/çizmede deriye bağlı model gövdenin üstüne giyilir.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    public const string GearDir = "res://Giyim/";

    /// Soket uzayının ölçeği: modeller 1,8 m boyundaki karaktere göre yapılır.
    const float GearRefHeight = 1.8f;

    /// Silah dışında karakterde görünebilen yuvalar (Karakter penceresindeki yerleşim de bu yuvalar).
    public static readonly EquipSlot[] GearSlots =
    {
        EquipSlot.EquipHelmet, EquipSlot.EquipEarring1, EquipSlot.EquipEarring2, EquipSlot.EquipNecklace,
        EquipSlot.EquipArmor, EquipSlot.EquipGloves, EquipSlot.EquipRing1, EquipSlot.EquipRing2,
        EquipSlot.EquipBelt, EquipSlot.EquipBoots,
    };

    /// Modele özel ince ayar: soket uzayında kaydırma (m) ve boy çarpanı. Tabloda yoksa (0, 1).
    static readonly Dictionary<string, (Vector3 offset, float scale)> GearFit = new Dictionary<string, (Vector3, float)>
    {
        // Büyücü şapkaları: başa küçük geliyor, tepede asılı duruyordu.
        { "kask_valor|ClassMage", (new Vector3(0, -0.025f, 0), 1.22f) },
        { "kask_titan|ClassMage", (new Vector3(0, -0.005f, 0), 1.18f) },
        { "kask_dragonlord|ClassMage", (new Vector3(0, -0.06f, -0.01f), 1.28f) },
        // Çevik maskeli kaskları: çene maskenin altından taşıyordu (insanın çenesi elfinkinden aşağıda).
        { "kask_valor|ClassRogue|First", (new Vector3(0, -0.035f, 0.005f), 1.1f) },
        { "kask_titan|ClassRogue|First", (new Vector3(0, -0.04f, 0.005f), 1.12f) },
        { "kask_dragonlord|ClassRogue|First", (new Vector3(0, -0.065f, 0.005f), 1.14f) },
        { "kask_dragonlord|ClassRogue|Second", (new Vector3(0, -0.015f, 0), 1.04f) },
        // Elf taçları alında durur (altı kaşların üstünde), kulaklar ve yüz açık kalır.
        { "kask_altin|ClassMage|Second", (new Vector3(0, 0.055f, 0), 1.08f) },
        { "kask_mithril|ClassMage|Second", (new Vector3(0, 0.065f, 0), 1.08f) },
        { "kask_saglikci_pullu|ClassPriest|Second", (new Vector3(0, 0.055f, 0), 1.08f) },
        { "kask_buyucu_deri|ClassMage|Second", (new Vector3(0, 0.055f, 0), 1.08f) },
        { "kask_altin|ClassPriest|Second", (new Vector3(0, 0.075f, 0), 1.17f) },
        { "kask_mithril|ClassPriest|Second", (new Vector3(0, 0.09f, 0), 1.14f) },
        { "kask_titan|ClassPriest|First", (new Vector3(0, 0.055f, 0), 1f) },   // taç gözlere iniyordu
    };

    /// Bir soket: bağlı olduğu kemik, kemiğin bind pozu (mesh uzayı → kemik uzayı) ve soketin mesh uzayındaki dönüşümü.
    struct GearSocket
    {
        public string Bone;
        public Transform3D Bind;
        public Transform3D Mesh;
        /// Statik modeli o anda kemiklere bağlamak için kemik parçaları: (kemiğin asıl adı, bind pozu, parçanın iki ucu
        /// mesh uzayında). Eldiven: önkol, el; çizme: baldır, ayak, parmak; zırh: kalça, omurga, boyun, omuz, kol, uyluk.
        public List<(string bone, Transform3D bind, Vector3 a, Vector3 b)> Chain;
    }

    /// Bir yuvadaki görünen eşya: eşya kodu, artısı ve takılan düğümler.
    class GearPiece
    {
        public string ItemId = "";
        public string Model = "";
        public int Plus;
        public readonly List<Node> Nodes = new List<Node>();
        /// Kapalı eldiven/çizmenin (KapaliUzuv) örttüğü uzuvlar: altta kalan gövde ve zırh üçgenleri çizilmez.
        public readonly List<Ortu> Ortuler = new List<Ortu>();
        /// Kaskın içine sığdırılan baş (KaskDolgu.cs).
        public BasDolgu Bas;
        /// Kapalı çizmelerin (KapaliUzuv) dizi ve ayak bileği, gövde mesh'inin uzayında; Nodes ile aynı sırada.
        public readonly List<(Vector3 diz, Vector3 bilek)> Konc = new List<(Vector3, Vector3)>();
        /// Kendi modeli olmayan kask/eldiven/çizme setin tam zırhından alındıysa (OduncTak) o bölge; değilse 0.
        public int Odunc;
        /// Ödünç eldiven/çizmenin alındığı zırh mesh'i ve derisi (OduncOturt).
        public ArrayMesh OduncAsil;
        public Skin OduncSkin;
        /// Ödünç kaskın zırhın uzayında büyütülüp oturtulması (OduncKaskOturt).
        public Transform3D? KaskXf;
    }

    /// Örtülen uzuv: üst kemik (baldır/önkol), alt kemikler (ayak ve parmak / el) ve üst kemikte örtünün başladığı yer
    /// (0 = diz/dirsek, 1 = ayak bileği/bilek). Boy: T'nin ölçüldüğü uzvun boyu (ödünç parçada alındığı zırhınki; örtülen
    /// gövdenin uzvu daha kısaysa kesim aynı yere gelsin diye çevrilir), 0 ise örtülen mesh'in kendi uzvu.
    record struct Ortu(string Ust, string Alt, string Uc, float T, float Boy = 0);

    readonly Dictionary<EquipSlot, (string id, int plus)> _gearWant = new Dictionary<EquipSlot, (string, int)>();
    readonly Dictionary<EquipSlot, GearPiece> _gear = new Dictionary<EquipSlot, GearPiece>();
    Dictionary<string, List<GearSocket>> _sockets; // soket adı → (eldiven/çizme gibi çiftlerde iki) soket
    Skeleton3D _gearSkel;
    MeshInstance3D _gearBody; // soketlerin ölçüldüğü gövde mesh'i (deriye bağlanan eldiven/çizme bu mesh'in uzayında)
    readonly List<MeshInstance3D> _bodyMeshes = new List<MeshInstance3D>();

    /// Silah dışındaki takılı eşyaları ayarlar (eksik yuvalar boşalır). Kendi karakterimizde envanterden,
    /// diğer oyuncularda EntityInfo.gear'den.
    public void SetGear(IEnumerable<EquippedItem> items)
    {
        var want = new Dictionary<EquipSlot, (string, int)>();
        if (items != null)
            foreach (var e in items)
                if (e != null && e.Slot != EquipSlot.EquipWeapon && !string.IsNullOrEmpty(e.ItemId))
                    want[e.Slot] = (e.ItemId, e.Plus);
        KostumUygula(want);
        bool same = want.Count == _gearWant.Count;
        if (same)
            foreach (var kv in want)
                if (!_gearWant.TryGetValue(kv.Key, out var o) || o != kv.Value) { same = false; break; }
        if (same) return;
        _gearWant.Clear();
        foreach (var kv in want) _gearWant[kv.Key] = kv.Value;
        ApplyGear();
    }

    /// Süreli kostüm gerçek zırhın yerine görünür: kostüm kaskı kaskın, kostüm zırhı gövde, eldiven, çizme ve kemerin
    /// yerine (elleri ve ayakları da kaplar). Kostümün modeli bu sürümde yoksa altındaki eşya görünmeye devam eder.
    void KostumUygula(Dictionary<EquipSlot, (string id, int plus)> want)
    {
        bool Al(EquipSlot kostum, EquipSlot yuva)
        {
            if (!want.Remove(kostum, out var k)) return false;
            string model = GameDB.Item(k.id)?.Model;
            if (string.IsNullOrEmpty(model) || LoadGear(model) == null) return false;
            want[yuva] = (k.id, 0);
            return true;
        }
        Al(EquipSlot.EquipCostumeHelmet, EquipSlot.EquipHelmet);
        if (!Al(EquipSlot.EquipCostumeArmor, EquipSlot.EquipArmor)) return;
        want.Remove(EquipSlot.EquipGloves);
        want.Remove(EquipSlot.EquipBoots);
        want.Remove(EquipSlot.EquipBelt);
    }

    /// Model kurulunca (Setup) çağrılır: soketleri ölç, takılı eşyaları yeniden tak.
    void InitGear()
    {
        _gear.Clear();      // eski düğümler eski Model ile birlikte silindi
        _sockets = null;
        _gearBody = null;
        _bodyMeshes.Clear();
        _bodyTrim = -1;
        _bodyOrtu = "";
        _bodyOrig.Clear();
        _yuzeyMalzeme.Clear();
        _gearSkel = Model == null ? null : FindNode<Skeleton3D>(Model);
        if (_gearSkel == null) return;
        CollectBodyMeshes(Model);
        _sockets = MeasureSockets();
        CusseKur(_gearSkel);
        foreach (var m in _bodyMeshes) CusseUygula(m, true);
        ApplyGear();
    }

    void CollectBodyMeshes(Node n)
    {
        if (n is MeshInstance3D mi && mi.Skin != null && mi.Name != "Silah") _bodyMeshes.Add(mi);
        foreach (var c in n.GetChildren())
            if (c is not BoneAttachment3D) CollectBodyMeshes(c);
    }

    void ApplyGear()
    {
        if (_sockets == null) return;
        MeshVeri.Basla();
        try { GiyimiTak(); }
        finally { MeshVeri.Bitir(); }
    }

    void GiyimiTak()
    {
        // Değişen yuvaları sök.
        foreach (var slot in new List<EquipSlot>(_gear.Keys))
        {
            var p = _gear[slot];
            if (_gearWant.TryGetValue(slot, out var w) && w.id == p.ItemId && w.plus == p.Plus) continue;
            foreach (var n in p.Nodes)
                if (IsInstanceValid(n))
                {
                    n.GetParent()?.RemoveChild(n);
                    n.QueueFree();
                }
            _gear.Remove(slot);
        }
        // Yenilerini tak.
        foreach (var kv in _gearWant)
        {
            if (_gear.ContainsKey(kv.Key)) continue;
            var piece = new GearPiece { ItemId = kv.Value.id, Plus = kv.Value.plus };
            _gear[kv.Key] = piece;
            var item = GameDB.Item(kv.Value.id);
            if (item == null || string.IsNullOrEmpty(item.Model)) continue;
            piece.Model = item.Model;
            var scene = LoadGear(item.Model);
            if (scene != null) AttachGear(kv.Key, item.Model, scene, piece);
            else OduncTak(kv.Key, item.Model, piece);
        }
        ApplyGearVisibility();
    }

    /// Eşyanın modeli: önce bu sınıf ve ırka özel olanı (Giyim/<model>_<sınıf>_<ırk>.glb), sonra sınıfa özel olanı
    /// (ör. tam karakter zırhı zirh_kara_plaka_savasci), sonra ırka özel olanı, yoksa ortak Giyim/<model>.glb.
    public PackedScene LoadGear(string model)
    {
        string race = RaceFile(Race);
        string cls = ClassFile(Class);
        return LoadFirst(GearDir + model + "_" + cls + "_" + race) ?? LoadFirst(GearDir + model + "_" + cls) ??
               LoadFirst(GearDir + model + "_" + race) ?? LoadFirst(GearDir + model);
    }

    /// Çalışma anında kemiklere bağlanmış (gövdenin üstüne giyilen) mesh'lerin işareti.
    const string UstuneMeta = "giyim_ustune";
    /// Bölgesi kesilen tam zırh mesh'inin asıl (kesilmemiş) hâli.
    const string AsilMeta = "giyim_asil";

    /// Tam karakter zırhının bölgeleri ve o bölgenin yuvası: miğfer (baş), eldiven (eller), çizme (ayaklar).
    static readonly (EquipSlot slot, int region)[] FullArmorRegions =
        { (EquipSlot.EquipHelmet, KeepHead), (EquipSlot.EquipGloves, KeepHands), (EquipSlot.EquipBoots, KeepFeet) };

    /// Görünürlük kuralları:
    /// - Tam zırh (kendi iskeletiyle gelen tam karakter modeli, ör. zirh_kara_plaka_savasci) baştan ayağa her şeyi içerir.
    ///   Modelin miğfer, eldiven ve çizme bölgesi yalnız o yuvada AYNI setin parçası takılıyken görünür (kask_kara_plaka
    ///   ↔ zirh_kara_plaka: aynı "_kara_plaka" eki). Yuva boşsa ya da başka bir parça takılıysa o bölge zırhtan kesilir,
    ///   yerine karakterin kendi başı/eli/ayağı (ve takılıysa o başka parça) görünür. Gövdenin geri kalanı gizlenir.
    ///   OwnExtremities setlerinde boş eldiven/çizme yuvası zırhın kendi el/ayağını gösterir.
    /// - İç giysisiyle gelen parçalı zırh (CoversBody): gövdeden yalnız baş, boyun ve takılı değilse eller/ayaklar kalır.
    void ApplyGearVisibility()
    {
        bool full = _gear.TryGetValue(EquipSlot.EquipArmor, out var armor) && armor.Nodes.Count > 0 &&
                    armor.Nodes[0] is MeshInstance3D { Skin: not null } am && !am.HasMeta(UstuneMeta);
        int mask = -1; // -1: gövde olduğu gibi; 0: gizli; diğer: yalnız bu bölgeler
        var ortuler = new List<Ortu>();
        // Setin kendi zırhıyla giyilen ödünç parça gizlidir (bölge zırhın kendisinde görünür), bir şey örtmez.
        foreach (var p in _gear.Values)
            if (p.Odunc == 0 || !full || !SameSet(armor.Model, p.Model)) ortuler.AddRange(p.Ortuler);
        BasDolgu bas = _gear.TryGetValue(EquipSlot.EquipHelmet, out var kask) ? kask.Bas : null;
        // Uzun cübbenin altında yüksek çizmenin koncu kumaştan taşar: baldırın üst yarısı kesilir.
        bool uzunEtek = full && armor.Nodes[0] is MeshInstance3D ea && UzunEtek(ea);
        if (uzunEtek)
            for (int i = 0; i < ortuler.Count; i++)
                if (ortuler[i].Alt == "leftfoot" || ortuler[i].Alt == "rightfoot") ortuler[i] = ortuler[i] with { T = Mathf.Max(ortuler[i].T, EtekKonc) };
        // Ödünç eldiven/çizmenin üstüne inen bol yen ya da etek ortadan kesilmez, parçanın koncu altında kalır.
        if (full && armor.Nodes[0] is MeshInstance3D zm)
        {
            var za = (zm.HasMeta(AsilMeta) ? zm.GetMeta(AsilMeta).As<ArrayMesh>() : null) ?? zm.Mesh as ArrayMesh;
            foreach (var (slot, kol) in new[] { (EquipSlot.EquipGloves, true), (EquipSlot.EquipBoots, false) })
                if (_gear.TryGetValue(slot, out var op) && op.Odunc != 0 && Gevsek(za, zm.Skin, kol))
                    for (int i = 0; i < ortuler.Count; i++)
                        if (ortuler[i].Ust.EndsWith("forearm") == kol) ortuler[i] = ortuler[i] with { T = Mathf.Max(ortuler[i].T, 1f) };
        }
        if (_gear.TryGetValue(EquipSlot.EquipBoots, out var cizme))
            for (int i = 0; i < cizme.Konc.Count && i < cizme.Nodes.Count; i++)
            {
                if (cizme.Nodes[i] is not MeshInstance3D cm || !IsInstanceValid(cm)) continue;
                if (!cm.HasMeta(AsilMeta)) cm.SetMeta(AsilMeta, cm.Mesh);
                var asil = cm.GetMeta(AsilMeta).As<ArrayMesh>();
                var (diz, bilek) = cizme.Konc[i];
                var ab = bilek - diz;
                if (!uzunEtek) { MeshTak(cm, asil); continue; }
                if (!KoncCache.TryGetValue(asil.GetInstanceId(), out var kisa))
                    KoncCache[asil.GetInstanceId()] = kisa = UcgenEle(asil, (arr, verts) =>
                        System.Array.ConvertAll(verts, v => (v - diz).Dot(ab) / ab.LengthSquared() < EtekKonc));
                MeshTak(cm, kisa);
            }
        // Ödünç kask başın tamamıdır (yüzüyle birlikte): karakterin kendi başı çizilmez, boynu kalır.
        bool oduncBas = kask != null && kask.Odunc != 0 && kask.Bas == null;
        string ortuKey = string.Join(";", ortuler) + "|" + bas?.Anahtar + (oduncBas ? "|odunc" : "") + (full ? "|zirhli" : "");
        if (full)
        {
            int setRegions = 0;
            foreach (var (slot, region) in FullArmorRegions)
            {
                bool worn = _gear.TryGetValue(slot, out var p) && p.Nodes.Count > 0;
                // Unique setlerin miğferi ayrı modeldir (tam zırh başsız üretildi): zırhın baş bölgesi açılmaz, miğfer görünür.
                bool own = OwnExtremities.Contains(armor.Model);
                bool same = p != null && SameSet(armor.Model, p.Model) && !(region == KeepHead && (own || (p.Odunc == 0 && AyriTac.Contains((p.Model, Class, Race))) || (p.Odunc != 0 && p.KaskXf == null)));
                if (same || (!worn && region != KeepHead && own)) setRegions |= region;
                if (p != null)
                    foreach (var n in p.Nodes)
                        if (n is Node3D n3 && IsInstanceValid(n3)) n3.Visible = !same;
            }
            mask = (KeepHead | KeepHands | KeepFeet) & ~setRegions;
            int cut = mask;
            // Kendi setinin kaskıyla: baş zırhtan kesilmez, zırhla tek parça büyütülür (KaskliZirh). Yüzü örtüp çenesi olmayan
            // kaskta giyenin başı içeride dolgu olarak kalır.
            Transform3D? kaskXf = (cut & KeepHead) == 0 ? kask?.KaskXf : null;
            if (kaskXf != null) { oduncBas = false; if (bas != null) mask |= KeepHead; }
            // Kapalı eldiven/çizme takılıyken altından karakterin kendi eli/ayağı gösterilmez.
            if (Kapali(EquipSlot.EquipGloves)) mask &= ~KeepHands;
            if (Kapali(EquipSlot.EquipBoots)) mask &= ~KeepFeet;
            foreach (var n in armor.Nodes)
            {
                if (n is not MeshInstance3D mi || !IsInstanceValid(mi) || mi.Skin == null) continue;
                if (!mi.HasMeta(AsilMeta)) mi.SetMeta(AsilMeta, mi.Mesh);
                var orig = mi.GetMeta(AsilMeta).As<ArrayMesh>();
                if (orig == null) continue;
                var kesik = kaskXf is { } kx ? KaskliZirh(orig, mi.Skin, kx) : orig;
                int kes = cut;
                if ((cut & KeepHead) != 0 && !OwnExtremities.Contains(armor.Model))
                {
                    kesik = YakaKes(orig, mi.Skin, YakaAyar.TryGetValue((armor.Model, Class, Race), out float yy) ? yy : YakaZirh, false,
                        SarkikSapka.Contains((armor.Model, Class, Race)));
                    kes &= ~KeepHead;
                }
                else if ((cut & KeepHead) != 0 && MigferAltta.TryGetValue((armor.Model, Class, Race), out float mb))
                {
                    if (!MigfersizCache.TryGetValue(orig.GetInstanceId(), out kesik))
                        MigfersizCache[orig.GetInstanceId()] = kesik = OduncBolge(orig, mi.Skin, new List<Ortu>(), mb, true);
                }
                MeshTak(mi, Ortulu(kes == 0 ? kesik : TrimmedBody(kesik, mi.Skin, _gearSkel, kes, true), mi.Skin, ortuler));
            }
        }
        else
        {
            foreach (var (slot, _) in FullArmorRegions)
                if (_gear.TryGetValue(slot, out var p))
                    foreach (var n in p.Nodes)
                        if (n is Node3D n3 && IsInstanceValid(n3)) n3.Visible = true;
            if (armor != null && armor.Nodes.Count > 0 && CoversBody.Contains(armor.Model))
            {
                mask = KeepHead;
                if (!Worn(EquipSlot.EquipGloves)) mask |= KeepHands;
                if (!Worn(EquipSlot.EquipBoots)) mask |= KeepFeet;
            }
        }
        if (full && armor.Nodes[0] is MeshInstance3D zo)
            OduncOturt((zo.HasMeta(AsilMeta) ? zo.GetMeta(AsilMeta).As<ArrayMesh>() : null) ?? zo.Mesh as ArrayMesh, zo.Skin);
        else if (_gearBody != null && IsInstanceValid(_gearBody))
            OduncOturt(AsilGovde, _gearBody.Skin);
        if (mask == _bodyTrim && ortuKey == _bodyOrtu) return;
        _bodyTrim = mask;
        _bodyOrtu = ortuKey;
        foreach (var m in _bodyMeshes)
        {
            if (!IsInstanceValid(m)) continue;
            m.Visible = mask != 0;
            if (!_bodyOrig.TryGetValue(m, out var orig)) _bodyOrig[m] = orig = m.Mesh as ArrayMesh;
            if (orig == null || m.Skin == null) continue;
            bool yakali = YakaliGovde.Contains((Class, Race));
            bool topla = full && (yakali || EnseDar.Contains((armor.Model, Class, Race)) || (bas != null && EnseTopuz.Contains((Class, Race))));
            var kafa = BasDolgulu(topla ? SacIceri(orig, m.Skin, yakali) : orig, m.Skin, bas, full);
            var govde = Ortulu(mask <= 0 ? kafa : TrimmedBody(kafa, m.Skin, _gearSkel, mask), m.Skin, ortuler);
            MeshTak(m, oduncBas ? TrimmedBody(govde, m.Skin, _gearSkel, KeepHead, true) : govde);
        }
    }

    bool Kapali(EquipSlot slot) => _gear.TryGetValue(slot, out var p) && p.Ortuler.Count > 0;

    /// Uzun cübbe altında üst yarısı kesilmiş çizme koncu.
    static readonly ConcurrentDictionary<ulong, ArrayMesh> KoncCache = new();
    static readonly ConcurrentDictionary<string, ArrayMesh> OrtuCache = new();

    /// Ödünç eldiven ve çizmenin başladığı yer (Ortu.T): eldiven önkolun, çizme baldırın alt yarısını kaplar.
    const float OduncEldiven = 0.6f;

    /// Kendi .glb'si olmayan kask, eldiven ya da çizme (Altın Kakmalı, Mithril... yalnız tam zırhın bölgesi olarak
    /// modellendi) setin tam zırhından (zirh_<set>) alınır: zırhın o bölgesi ayrı parça olarak karakterin iskeletine
    /// takılır. Böylece parça başka bir zırhla ya da zırhsız da görünür.
    void OduncTak(EquipSlot slot, string model, GearPiece piece)
    {
        int bolge = 0;
        foreach (var (s, region) in FullArmorRegions) if (s == slot) bolge = region;
        int ek = model.IndexOf('_');
        if (bolge == 0 || ek <= 0) return;
        string zirh = "zirh" + model.Substring(ek);
        var scene = LoadGear(zirh);
        if (scene == null) return;
        var deneme = MeshVeri.Kopya(scene);
        var skinned = new List<MeshInstance3D>();
        CollectSkinned(deneme, skinned);
        bool tam = skinned.Count > 0;
        deneme.Free();
        if (!tam) return; // parçalı (iskeletsiz) zırhın bölgesi yok
        AttachGear(slot, zirh, scene, piece);
        piece.Odunc = bolge;
        foreach (var n in piece.Nodes)
        {
            if (n is not MeshInstance3D { Mesh: ArrayMesh am } mi) continue;
            if (slot != EquipSlot.EquipHelmet && piece.Ortuler.Count == 0)
            {
                bool eldiven = slot == EquipSlot.EquipGloves;
                float t = Gevsek(am, mi.Skin, eldiven) ? 1f : eldiven ? OduncEldiven : EtekKonc;
                var (_, yer) = Baglar(mi.Skin);
                foreach (var (ust, alt, uc) in eldiven ? Onkollar : Baldirlar)
                    piece.Ortuler.Add(new Ortu(ust, alt, uc, t, yer.ContainsKey(ust) && yer.ContainsKey(alt) ? (yer[alt] - yer[ust]).Length() : 0));
                (piece.OduncAsil, piece.OduncSkin) = (am, mi.Skin);
            }
            if (!OduncCache.TryGetValue((am.GetInstanceId(), bolge), out var parca))
                OduncCache[(am.GetInstanceId(), bolge)] = parca = Sikistir(slot == EquipSlot.EquipHelmet
                    ? YakaKes(am, mi.Skin, MigferAltta.TryGetValue((zirh, Class, Race), out float mb) ? Mathf.Min(mb, YakaKask) : YakaKask, true, SarkikSapka.Contains((zirh, Class, Race)),
                        YesilYaka.Contains((zirh, Class, Race)),
                        KaskYaricap.TryGetValue((zirh, Class, Race), out float ky) ? ky : YakaYaricap)
                    : OduncBolge(am, mi.Skin, piece.Ortuler));
            mi.Mesh = parca;
            if (slot == EquipSlot.EquipHelmet) OduncKaskOturt(mi, am, zirh, piece);
        }
    }

    static readonly (string ust, string alt, string uc)[] Onkollar = { ("leftforearm", "lefthand", ""), ("rightforearm", "righthand", "") };
    static readonly (string ust, string alt, string uc)[] Baldirlar = { ("leftleg", "leftfoot", "lefttoebase"), ("rightleg", "rightfoot", "righttoebase") };

    /// Ödünç parçanın üçgenleri: ortuler boşsa baş (Head kemiği ve boynun üst ucu: bazı miğferlerin alt yarısı boyna
    /// bağlı), değilse el/ayak ve üst kemiğin örtülen ucu. Uzvun ekseninden uzak köşeler (cübbe eteği, bol yen) girmez.
    /// tersi: o bölge dışında kalan üçgenler.
    ArrayMesh OduncBolge(ArrayMesh orig, Skin skin, List<Ortu> ortuler, float boyun = OduncBoyun, bool tersi = false)
    {
        var (ad, yer) = Baglar(skin);
        return UcgenEle(orig, (arr, verts) =>
        {
            var al = new bool[verts.Length];
            var kemik = EnAgirKemik(arr, verts.Length);
            if (kemik == null) return al;
            for (int v = 0; v < verts.Length; v++)
            {
                string k = kemik[v] >= 0 && kemik[v] < ad.Length ? ad[kemik[v]] : "";
                if (ortuler.Count == 0)
                {
                    al[v] = k.Contains("head") || (k == "neck" && yer.TryGetValue("head", out var bas) &&
                                                   Uzuvda(verts[v], yer["neck"], bas).t > boyun);
                    continue;
                }
                foreach (var o in ortuler)
                {
                    if ((k != o.Ust && k != o.Alt && k != o.Uc) || !yer.ContainsKey(o.Ust) || !yer.ContainsKey(o.Alt)) continue;
                    var (t, uzak) = Uzuvda(verts[v], yer[o.Ust], yer[o.Alt]);
                    al[v] = (k != o.Ust || t > o.T) && uzak < (t > 0.85f ? AyakUzaklik : GevsekUzaklik);
                }
            }
            return al;
        }, !tersi);
    }

    /// Ortu.T'nin, boyu verilen uzuvdaki karşılığı; ödünç parça altındakine biraz biner (arada boşluk kalmasın).
    static float OrtuYeri(Ortu o, float boy) =>
        o.Boy <= 0 || o.T >= 1 || boy <= 1e-5f ? o.T : Mathf.Min(o.T * o.Boy / boy + OduncBinme, 1f);
    const float OduncBinme = 0.06f;

    static readonly ConcurrentDictionary<(ulong, string), Vector3?> HalkaCache = new();

    /// Bileğin (el ya da ayak) ortasının kemik eksenine göre yeri: modellerin uzuvları kemiğe birkaç cm kayık oturur.
    Vector3? BilekKaymasi(ArrayMesh mesh, Skin skin, string ust, string alt)
    {
        if (HalkaCache.TryGetValue((mesh.GetInstanceId(), ust), out var hazir)) return hazir;
        var (ad, yer) = Baglar(skin);
        Vector3? sonuc = null;
        if (yer.ContainsKey(ust) && yer.ContainsKey(alt))
        {
            Vector3 a = yer[ust], ab = yer[alt] - a;
            var (x, y, z) = (new List<float>(), new List<float>(), new List<float>());
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                var arr = MeshVeri.Al(mesh, s);
                var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var kemik = EnAgirKemik(arr, verts.Length);
                if (kemik == null) continue;
                for (int v = 0; v < verts.Length; v++)
                {
                    if (kemik[v] < 0 || kemik[v] >= ad.Length || (ad[kemik[v]] != ust && ad[kemik[v]] != alt)) continue;
                    var (t, uzak) = Uzuvda(verts[v], a, a + ab);
                    if (t < 0.75f || t > 1f || uzak > GevsekUzaklik) continue;
                    var d = verts[v] - a - ab * t;
                    x.Add(d.X); y.Add(d.Y); z.Add(d.Z);
                }
            }
            if (x.Count >= 8)
            {
                x.Sort(); y.Sort(); z.Sort();
                sonuc = new Vector3(x[x.Count / 2], y[y.Count / 2], z[z.Count / 2]);
            }
        }
        return HalkaCache[(mesh.GetInstanceId(), ust)] = sonuc;
    }

    /// Ödünç eldiven ve çizmeyi giyenin bileğine oturtur: parça, alındığı zırhtaki bilek ile giyilen zırhın (yoksa gövdenin)
    /// bileği arasındaki fark kadar kaydırılır.
    void OduncOturt(ArrayMesh hedef, Skin hedefSkin)
    {
        if (hedef == null || hedefSkin == null) return;
        foreach (var (slot, uzuvlar) in new[] { (EquipSlot.EquipGloves, Onkollar), (EquipSlot.EquipBoots, Baldirlar) })
        {
            if (!_gear.TryGetValue(slot, out var p) || p.OduncAsil == null || p.Nodes[0] is not MeshInstance3D mi || !IsInstanceValid(mi)) continue;
            var skin = (Skin)p.OduncSkin.Duplicate();
            var (ad, _) = Baglar(skin);
            foreach (var (ust, alt, uc) in uzuvlar)
            {
                if (BilekKaymasi(hedef, hedefSkin, ust, alt) is not { } h || BilekKaymasi(p.OduncAsil, p.OduncSkin, ust, alt) is not { } k) continue;
                var fark = (h - k).LimitLength(0.1f);
                for (int i = 0; i < ad.Length; i++)
                    if (ad[i] == ust || ad[i] == alt || ad[i] == uc)
                        skin.SetBindPose(i, skin.GetBindPose(i) * new Transform3D(Basis.Identity, fark));
            }
            mi.Skin = skin;
        }
    }

    /// Boynun bu oranından (0 = boyun, 1 = baş kemiği) yukarısı ödünç kaska girer.
    const float OduncBoyun = 0.3f;
    /// Miğferinin alt yarısı (vizör) boyun hizasına inen zırhlar → miğferin başladığı oran. Bu zırhlarda miğfer takılı
    /// değilken de o parça yüzde kalmaz.
    static readonly Dictionary<(string, CharacterClass, Faction), float> MigferAltta = new Dictionary<(string, CharacterClass, Faction), float>
    {
        { ("zirh_mithril", CharacterClass.ClassWarrior, Faction.First), -0.6f },
        { ("zirh_mithril", CharacterClass.ClassWarrior, Faction.Second), -1f }, // yüzün alt yarısı ve çene boyunda
        { ("zirh_mithril", CharacterClass.ClassPriest, Faction.First), 0.3f }, // modelin kendi çenesi
    };
    /// Uzvun ekseninden uzaklık / uzvun boyu: bundan uzak köşe uzvu sarmaz (etek ya da bol yen).
    const float GevsekUzaklik = 0.36f;
    /// Bilekten aşağıda sınır ayağın boyu kadardır (ötesi etek ucu kırıntısı).
    const float AyakUzaklik = 0.75f;

    static readonly ConcurrentDictionary<ulong, ArrayMesh> MigfersizCache = new();
    static readonly ConcurrentDictionary<(ulong, bool), bool> GevsekCache = new();

    /// Zırhın önkolu (kol) ya da baldırı bol kumaş mı: uzvun örtülecek ucundaki köşelerin belirgin bölümü eksenden uzak.
    /// Böyle zırhta yen/etek ortasından kesilmez, yalnız el ya da ayak değişir.
    bool Gevsek(ArrayMesh asil, Skin skin, bool kol)
    {
        if (asil == null || skin == null) return false;
        if (GevsekCache.TryGetValue((asil.GetInstanceId(), kol), out bool gevsek)) return gevsek;
        var (ad, yer) = Baglar(skin);
        int say = 0, uzakta = 0;
        for (int s = 0; s < asil.GetSurfaceCount(); s++)
        {
            var arr = MeshVeri.Al(asil, s);
            var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var kemik = EnAgirKemik(arr, verts.Length);
            if (kemik == null) continue;
            foreach (var (ust, alt, _) in kol ? Onkollar : Baldirlar)
            {
                if (!yer.ContainsKey(ust) || !yer.ContainsKey(alt)) continue;
                for (int v = 0; v < verts.Length; v++)
                {
                    if (kemik[v] < 0 || kemik[v] >= ad.Length || ad[kemik[v]] != ust) continue;
                    var (t, uzak) = Uzuvda(verts[v], yer[ust], yer[alt]);
                    if (t < (kol ? OduncEldiven : EtekKonc)) continue;
                    say++;
                    if (uzak > GevsekUzaklik) uzakta++;
                }
            }
        }
        return GevsekCache[(asil.GetInstanceId(), kol)] = uzakta > say * 0.02f;
    }

    /// Noktanın a→b uzvundaki yeri (0 = a, 1 = b) ve eksenden uzaklığı (uzvun boyuna oranla).
    static (float t, float uzak) Uzuvda(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float t = (p - a).Dot(ab) / ab.LengthSquared();
        return (t, (p - a - ab * t).Length() / ab.Length());
    }

    /// Derinin bağları: kemik adları (Norm) ve kemiklerin mesh uzayındaki yerleri.
    (string[] ad, Dictionary<string, Vector3> yer) Baglar(Skin skin)
    {
        var ad = new string[skin.GetBindCount()];
        var yer = new Dictionary<string, Vector3>();
        for (int i = 0; i < ad.Length; i++)
        {
            string name = skin.GetBindName(i);
            int bi = skin.GetBindBone(i);
            if (string.IsNullOrEmpty(name) && bi >= 0) name = _gearSkel.GetBoneName(bi);
            ad[i] = Norm(name ?? "");
            yer[ad[i]] = skin.GetBindPose(i).AffineInverse().Origin;
        }
        return (ad, yer);
    }

    /// Her köşenin en ağır bağlı olduğu bağın sırası; ağırlık yoksa null.
    static int[] EnAgirKemik(Godot.Collections.Array arr, int n)
    {
        var bv = arr[(int)Mesh.ArrayType.Bones];
        var wv = arr[(int)Mesh.ArrayType.Weights];
        if (n == 0 || bv.VariantType != Variant.Type.PackedInt32Array || wv.VariantType != Variant.Type.PackedFloat32Array) return null;
        var bo = bv.AsInt32Array();
        var w = wv.AsFloat32Array();
        int per = bo.Length / n;
        var sonuc = new int[n];
        for (int v = 0; v < n; v++)
        {
            int best = 0;
            for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
            sonuc[v] = bo[v * per + best];
        }
        return sonuc;
    }

    static readonly ConcurrentDictionary<(ulong, int), ArrayMesh> OduncCache = new();

    /// Mesh'in, hiçbir üçgenin kullanmadığı köşeleri atılmış kopyası (tam zırhın bütün köşeleri boşuna işlenmesin).
    static ArrayMesh Sikistir(ArrayMesh orig) => orig.GetBlendShapeCount() > 0 ? orig : Ciz(orig).mesh;

    static readonly ConcurrentDictionary<ulong, (ArrayMesh mesh, int[] yuzey)> CizCache = new();

    /// Kesilmiş mesh'in çizilecek hâli: kullanılmayan köşeler ve boş kalan yüzeyler atılır. Kesim adımları köşe ve yüzey
    /// sırasını korur; gizli gövdenin 7-17 bin köşesi yine her karede kemiklerle taşınıp ayrı çizilirdi.
    /// yuzey: kalan yüzeylerin orig'deki sırası (düğümün kendi malzemeleri için).
    static (ArrayMesh mesh, int[] yuzey) Ciz(ArrayMesh orig)
    {
        if (CizCache.TryGetValue(orig.GetInstanceId(), out var hazir)) return hazir;
        int sayi = orig.GetSurfaceCount();
        var veri = new Godot.Collections.Array[sayi];
        var kalan = new List<int>();
        bool fazla = false;
        for (int s = 0; s < sayi; s++)
        {
            veri[s] = MeshVeri.Al(orig, s);
            int n = veri[s][(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
            var iv = veri[s][(int)Mesh.ArrayType.Index];
            var idx = iv.VariantType == Variant.Type.PackedInt32Array ? iv.AsInt32Array() : System.Array.Empty<int>();
            if (idx.Length == 0) { kalan.Add(s); continue; }                  // sırasız yüzey: olduğu gibi
            if (System.Array.TrueForAll(idx, i => i == idx[0])) { fazla = true; continue; } // boş yüzey
            kalan.Add(s);
            fazla |= new HashSet<int>(idx).Count < n * 0.95f;
        }
        if (!fazla) return CizCache[orig.GetInstanceId()] = (orig, Enumerable.Range(0, sayi).ToArray());
        if (kalan.Count == 0) kalan.Add(0);
        var mesh = new ArrayMesh();
        for (int b = 0; b < orig.GetBlendShapeCount(); b++) mesh.AddBlendShape(orig.GetBlendShapeName(b));
        mesh.BlendShapeMode = orig.BlendShapeMode;
        foreach (int s in kalan)
        {
            var arr = veri[s];
            var sekil = new Godot.Collections.Array<Godot.Collections.Array>();
            if (orig.GetBlendShapeCount() > 0) foreach (var sh in MeshVeri.AnaIs(() => orig.SurfaceGetBlendShapeArrays(s))) sekil.Add(sh);
            int n = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
            var iv = arr[(int)Mesh.ArrayType.Index];
            if (iv.VariantType == Variant.Type.PackedInt32Array)
            {
                var idx = iv.AsInt32Array();
                var yeni = new int[n];
                System.Array.Fill(yeni, -1);
                var eski = new List<int>();
                for (int i = 0; i < idx.Length; i++)
                {
                    if (yeni[idx[i]] < 0) { yeni[idx[i]] = eski.Count; eski.Add(idx[i]); }
                    idx[i] = yeni[idx[i]];
                }
                KoseSec(arr, n, eski);
                foreach (var sh in sekil) KoseSec(sh, n, eski);
                arr[(int)Mesh.ArrayType.Index] = idx;
            }
            var flags = (Mesh.ArrayFormat)((long)orig.SurfaceGetFormat(s) & (long)Mesh.ArrayFormat.FlagUse8BoneWeights);
            MeshVeri.Ekle(mesh, orig.SurfaceGetPrimitiveType(s), arr, sekil, null, flags);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, orig.SurfaceGetMaterial(s));
        }
        return CizCache[orig.GetInstanceId()] = (mesh, kalan.ToArray());
    }

    /// Yüzey (ya da şekil) verisinde yalnız verilen köşeleri, verilen sırayla bırakır.
    static void KoseSec(Godot.Collections.Array arr, int n, List<int> koseler)
    {
        T[] Sec<T>(T[] a)
        {
            int per = a.Length / n;
            var b = new T[koseler.Count * per];
            for (int i = 0; i < koseler.Count; i++) System.Array.Copy(a, koseler[i] * per, b, i * per, per);
            return b;
        }
        for (int k = 0; k < arr.Count; k++)
        {
            if (k == (int)Mesh.ArrayType.Index) continue;
            switch (arr[k].VariantType)
            {
                case Variant.Type.PackedVector3Array: arr[k] = Sec(arr[k].AsVector3Array()); break;
                case Variant.Type.PackedVector2Array: arr[k] = Sec(arr[k].AsVector2Array()); break;
                case Variant.Type.PackedColorArray: arr[k] = Sec(arr[k].AsColorArray()); break;
                case Variant.Type.PackedFloat32Array: arr[k] = Sec(arr[k].AsFloat32Array()); break;
                case Variant.Type.PackedInt32Array: arr[k] = Sec(arr[k].AsInt32Array()); break;
                case Variant.Type.PackedByteArray: arr[k] = Sec(arr[k].AsByteArray()); break;
            }
        }
    }

    /// Düğümün kendi malzemeleri (asıl mesh'in yüzey sırasıyla) ve şu an çizilen yüzeylerin o sıradaki yerleri.
    readonly Dictionary<MeshInstance3D, (Material[] malzeme, int[] yuzey)> _yuzeyMalzeme = new();

    /// Kesilmiş mesh'i düğüme çizilecek hâliyle takar; düğümün kendi malzemeleri kalan yüzeylere yeniden dağıtılır.
    void MeshTak(MeshInstance3D mi, ArrayMesh kesik)
    {
        if (!_yuzeyMalzeme.TryGetValue(mi, out var kayit))
        {
            foreach (var eski in _yuzeyMalzeme.Keys.Where(k => !IsInstanceValid(k)).ToList()) _yuzeyMalzeme.Remove(eski);
            int n = mi.GetSurfaceOverrideMaterialCount();
            kayit = (new Material[n], Enumerable.Range(0, n).ToArray());
        }
        // Malzeme bu arada değişmiş olabilir (PvP'de ırk tonu, Stil.Ton): eskisine dönmesin.
        for (int i = 0; i < kayit.yuzey.Length && i < mi.GetSurfaceOverrideMaterialCount(); i++)
            if (kayit.yuzey[i] < kayit.malzeme.Length) kayit.malzeme[kayit.yuzey[i]] = mi.GetSurfaceOverrideMaterial(i);
        var (mesh, yuzey) = Ciz(kesik);
        mi.Mesh = mesh;
        for (int i = 0; i < yuzey.Length; i++) mi.SetSurfaceOverrideMaterial(i, yuzey[i] < kayit.malzeme.Length ? kayit.malzeme[yuzey[i]] : null);
        _yuzeyMalzeme[mi] = (kayit.malzeme, yuzey);
    }

    /// Gövdenin kesilmemiş mesh'i (ölçüler bundan alınır; takılı mesh'in örtülü köşeleri atılmış olabilir).
    ArrayMesh AsilGovde => _bodyOrig.TryGetValue(_gearBody, out var m) ? m : _gearBody.Mesh as ArrayMesh;

    /// Mesh'in, kapalı eldiven, çizme ve kaskın örttüğü üçgenleri (üç köşesi de örtünün altında) atılmış kopyası.
    ArrayMesh Ortulu(ArrayMesh orig, Skin skin, List<Ortu> ortuler)
    {
        if (orig == null || skin == null || ortuler.Count == 0) return orig;
        string key = orig.GetInstanceId() + "|" + string.Join(";", ortuler);
        if (OrtuCache.TryGetValue(key, out var cached)) return cached;
        int n = skin.GetBindCount();
        var ad = new string[n];
        var yer = new Dictionary<string, Vector3>();
        for (int i = 0; i < n; i++)
        {
            string name = skin.GetBindName(i);
            int bi = skin.GetBindBone(i);
            if (string.IsNullOrEmpty(name) && bi >= 0) name = _gearSkel.GetBoneName(bi);
            ad[i] = Norm(name ?? "");
            yer[ad[i]] = skin.GetBindPose(i).AffineInverse().Origin;
        }
        var ust = new (Vector3 a, Vector3 ab, float t)?[n]; // baldır/önkol: örtünün altı t'den sonra
        var tam = new bool[n];                              // ayak, parmak, el: tamamı örtülü
        foreach (var o in ortuler)
            for (int i = 0; i < n; i++)
            {
                if (ad[i] == o.Ust && yer.TryGetValue(o.Alt, out var b)) ust[i] = (yer[o.Ust], b - yer[o.Ust], OrtuYeri(o, (b - yer[o.Ust]).Length()));
                else if (ad[i] == o.Alt || ad[i] == o.Uc) tam[i] = true;
            }
        var mesh = UcgenEle(orig, (arr, verts) =>
        {
            var ortuk = new bool[verts.Length];
            var bv = arr[(int)Mesh.ArrayType.Bones];
            var wv = arr[(int)Mesh.ArrayType.Weights];
            if (bv.VariantType != Variant.Type.PackedInt32Array || wv.VariantType != Variant.Type.PackedFloat32Array) return ortuk;
            var bo = bv.AsInt32Array();
            var w = wv.AsFloat32Array();
            int per = bo.Length / verts.Length;
            for (int v = 0; v < verts.Length; v++)
            {
                int best = 0;
                for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
                int bind = bo[v * per + best];
                if (bind < 0 || bind >= n) continue;
                ortuk[v] = tam[bind] || (ust[bind] is var (a, ab, t) && (verts[v] - a).Dot(ab) / ab.LengthSquared() > t);
            }
            return ortuk;
        });
        OrtuCache[key] = mesh;
        return mesh;
    }

    /// Mesh'in, üç köşesi de sec'te işaretli üçgenleri atılmış (tersi: yalnız onlar kalmış) kopyası (yüzey sırası, malzeme ve ağırlıklar aynı kalır).
    static ArrayMesh UcgenEle(ArrayMesh orig, System.Func<Godot.Collections.Array, Vector3[], bool[]> sec, bool tersi = false)
    {
        var mesh = new ArrayMesh();
        for (int b = 0; b < orig.GetBlendShapeCount(); b++) mesh.AddBlendShape(orig.GetBlendShapeName(b));
        mesh.BlendShapeMode = orig.BlendShapeMode;
        for (int s = 0; s < orig.GetSurfaceCount(); s++)
        {
            var arr = MeshVeri.Al(orig, s);
            var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var iv = arr[(int)Mesh.ArrayType.Index];
            if (iv.VariantType == Variant.Type.PackedInt32Array && verts.Length > 0)
            {
                var at = sec(arr, verts);
                var idx = iv.AsInt32Array();
                var kept = new List<int>(idx.Length);
                for (int q = 0; q + 2 < idx.Length; q += 3)
                    if ((at[idx[q]] && at[idx[q + 1]] && at[idx[q + 2]]) == tersi)
                    {
                        kept.Add(idx[q]); kept.Add(idx[q + 1]); kept.Add(idx[q + 2]);
                    }
                if (kept.Count == 0) { kept.Add(0); kept.Add(0); kept.Add(0); }   // yüzey sırası (malzemeler) bozulmasın
                arr[(int)Mesh.ArrayType.Index] = kept.ToArray();
            }
            var shapes = new Godot.Collections.Array<Godot.Collections.Array>();
            if (orig.GetBlendShapeCount() > 0) foreach (var sh in MeshVeri.AnaIs(() => orig.SurfaceGetBlendShapeArrays(s))) shapes.Add(sh);
            var flags = (Mesh.ArrayFormat)((long)orig.SurfaceGetFormat(s) & (long)Mesh.ArrayFormat.FlagUse8BoneWeights);
            MeshVeri.Ekle(mesh, orig.SurfaceGetPrimitiveType(s), arr, shapes, null, flags);
            mesh.SurfaceSetMaterial(s, orig.SurfaceGetMaterial(s));
        }
        return mesh;
    }

    /// Uzun cübbe altında çizmenin göründüğü yer: baldırın bu oranından (0 = diz, 1 = bilek) aşağısı.
    const float EtekKonc = 0.55f;
    static readonly ConcurrentDictionary<ulong, bool> EtekCache = new();

    /// Tam zırh diz altına inen cübbe mi: bacağın dışında kalan etek köşelerinden (kalça ya da uyluk kemiğine bağlı) yeterince
    /// çoğu dizin belirgin altında. Yalnız ortadan sarkan önlük (iki bacağın arası) sayılmaz.
    bool UzunEtek(MeshInstance3D zirh)
    {
        var asil = (zirh.HasMeta(AsilMeta) ? zirh.GetMeta(AsilMeta).As<ArrayMesh>() : null) ?? zirh.Mesh as ArrayMesh;
        if (asil == null || zirh.Skin == null) return false;
        if (EtekCache.TryGetValue(asil.GetInstanceId(), out bool uzun)) return uzun;
        int n = zirh.Skin.GetBindCount();
        var etek = new bool[n];
        Vector3 diz = default, bilek = default;
        for (int i = 0; i < n; i++)
        {
            string name = zirh.Skin.GetBindName(i);
            int bi = zirh.Skin.GetBindBone(i);
            if (string.IsNullOrEmpty(name) && bi >= 0) name = _gearSkel.GetBoneName(bi);
            name = Norm(name ?? "");
            etek[i] = name is "hips" or "leftupleg" or "rightupleg";
            var yer = zirh.Skin.GetBindPose(i).AffineInverse().Origin;
            if (name == "leftleg") diz = yer;
            if (name == "leftfoot") bilek = yer;
        }
        var baldir = bilek - diz;
        int say = 0;
        if (baldir.LengthSquared() > 1e-10f)
            for (int s = 0; s < asil.GetSurfaceCount(); s++)
            {
                var arr = MeshVeri.Al(asil, s);
                var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var bo = arr[(int)Mesh.ArrayType.Bones].AsInt32Array();
                var w = arr[(int)Mesh.ArrayType.Weights].AsFloat32Array();
                if (verts.Length == 0 || bo.Length == 0) continue;
                int per = bo.Length / verts.Length;
                for (int v = 0; v < verts.Length; v++)
                {
                    int best = 0;
                    for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
                    int bind = bo[v * per + best];
                    if (bind < 0 || bind >= n || !etek[bind]) continue;
                    if (Mathf.Abs(verts[v].X) > Mathf.Abs(diz.X) && (verts[v] - diz).Dot(baldir) / baldir.LengthSquared() > 0.25f) say++;
                }
            }
        EtekCache[asil.GetInstanceId()] = uzun = say > 100;
        return uzun;
    }

    /// Kapalı eldiven/çizmeyi uzva oturtan kaydırma. Modelin koncu düz durur, baldır ve önkol ise dinlenme pozunda eğiktir:
    /// koncun her yükseklikteki ortası, kemiğin o yükseklikteki yerine kaydırılır (bilekte yumuşak geçişle; el ve ayak yerinde
    /// kalır). yon: koncun uzandığı yön (mesh uzayı). Dönen T: örtünün üst kemikte başladığı yer (Ortu.T).
    static (System.Func<Vector3, Vector3> kaydir, float t) OturtUzva(Node3D root, Transform3D xf, Vector3 yon, float unit,
        List<(string bone, Transform3D bind, Vector3 a, Vector3 b)> chain)
    {
        const int Dilim = 12;
        Vector3 ustEklem = chain[0].a, altEklem = chain[1].a, uzuv = ustEklem - altEklem;
        float boy = uzuv.Dot(yon);
        var e1 = yon.Cross(Mathf.Abs(yon.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        var e2 = yon.Cross(e1).Normalized();
        var pts = new List<Vector3>();
        float hMax = 0;
        foreach (var src in MeshesUnder(root))
        {
            if (src.Mesh == null) continue;
            var nodeXf = xf * RelativeTo(src, root);
            for (int si = 0; si < src.Mesh.GetSurfaceCount(); si++)
                foreach (var v in MeshVeri.Al(src.Mesh, si)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                {
                    var p = nodeXf * v - altEklem;
                    var q = new Vector3(p.Dot(yon), p.Dot(e1), p.Dot(e2));
                    pts.Add(q);
                    hMax = Mathf.Max(hMax, q.X);
                }
        }
        if (boy <= 1e-5f || hMax <= 1e-5f) return (null, 1f);
        // Koncun ortası: her dilimde köşelerin kutusunun ortası; boş dilim komşusundan alır, sonra komşularla yumuşatılır.
        var mn = new Vector2[Dilim]; var mx = new Vector2[Dilim]; var dolu = new bool[Dilim];
        foreach (var q in pts)
        {
            if (q.X < 0) continue;
            int k = Mathf.Min((int)(q.X / hMax * Dilim), Dilim - 1);
            var c = new Vector2(q.Y, q.Z);
            (mn[k], mx[k]) = dolu[k] ? (mn[k].Min(c), mx[k].Max(c)) : (c, c);
            dolu[k] = true;
        }
        var orta = new Vector2[Dilim];
        for (int k = 0; k < Dilim; k++) orta[k] = dolu[k] ? (mn[k] + mx[k]) * 0.5f : k > 0 ? orta[k - 1] : Vector2.Zero;
        var yum = new Vector2[Dilim];
        for (int k = 0; k < Dilim; k++) yum[k] = (orta[Mathf.Max(k - 1, 0)] + orta[k] * 2 + orta[Mathf.Min(k + 1, Dilim - 1)]) / 4;
        Vector3 Kaydir(Vector3 p)
        {
            float h = (p - altEklem).Dot(yon);
            float g = Mathf.SmoothStep(-0.07f * unit, 0.03f * unit, h);
            if (g <= 0) return p;
            float hh = Mathf.Max(h, 0), kf = Mathf.Clamp(hh / hMax * Dilim - 0.5f, 0, Dilim - 1);
            int k0 = (int)kf, k1 = Mathf.Min(k0 + 1, Dilim - 1);
            var c = yum[k0].Lerp(yum[k1], kf - k0);
            var u = uzuv * (hh / boy);
            return p + (e1 * (u.Dot(e1) - c.X) + e2 * (u.Dot(e2) - c.Y)) * g;
        }
        return (Kaydir, Mathf.Clamp(1 - (hMax - 0.04f * unit) / boy, 0, 1));
    }

    /// İki giyim modeli aynı setten mi: tür önekinden (zirh_, kask_, eldiven_, cizme_) sonraki ad aynı.
    static bool SameSet(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        int ia = a.IndexOf('_'), ib = b.IndexOf('_');
        return ia > 0 && ib > 0 && a.Substring(ia) == b.Substring(ib);
    }

    bool Worn(EquipSlot slot) => _gear.TryGetValue(slot, out var p) && p.Nodes.Count > 0;

    /// Zırh modelindeki baş taçlı ama yüzü ve saçı başka bir karakterin olan setler: taç ayrı modeldir (Giyim/<model>_<sınıf>_<ırk>.glb),
    /// setin kendi zırhıyla da karakterin kendi başına takılır (yüz ve saç rengi taçla değişmez). Açık halka oldukları için
    /// başa dolgu yapılmaz: saç tacın içinden doğal boyuyla çıkar.
    static readonly HashSet<(string, CharacterClass, Faction)> AyriTac = new HashSet<(string, CharacterClass, Faction)>
    {
        ("kask_altin", CharacterClass.ClassMage, Faction.Second),
        ("kask_buyucu_deri", CharacterClass.ClassMage, Faction.Second),
        ("kask_mithril", CharacterClass.ClassMage, Faction.Second),
        ("kask_saglikci_pullu", CharacterClass.ClassPriest, Faction.Second),
        ("kask_altin", CharacterClass.ClassPriest, Faction.Second),
        ("kask_mithril", CharacterClass.ClassPriest, Faction.Second),
    };

    /// Yalnız zırhı olan (miğfer/eldiven/çizme eşyası olmayan) unique setler: yuva boşken zırhın kendi
    /// eldiven ve çizmesi görünür; başka bir eldiven/çizme takılınca o bölge kesilir. Baş her zaman karakterin.
    public static readonly HashSet<string> OwnExtremities = new HashSet<string>
    {
        "zirh_valor", "zirh_titan", "zirh_dragonlord",
        "zirh_komutan", "zirh_akrep", "zirh_kara_cam", "zirh_alev", "zirh_magma", // set dışı nadir gövdeler (23.12.2026)
        "zirh_warie", // süreli kostüm: eller ve ayaklar kostümün parçası
    };

    /// Kendi iç giysisiyle gelen (gövdeyi baştan ayağa saran) parçalı zırhlar.
    static readonly HashSet<string> CoversBody = new HashSet<string> { "zirh_kara_plaka" };

    /// Eli ya da ayağı tamamen saran eldiven ve çizmeler: koninin ekseni karakterin önkoluna/baldırına oturtulur (OturtUzva)
    /// ve altında kalan el, ayak, kendi giysisi ya da zırh parçası çizilmez (içinden taşmaz).
    static readonly HashSet<string> KapaliUzuv = new HashSet<string>
    {
        "eldiven_ork_deri", "eldiven_semender", "eldiven_alev_oku", "eldiven_yavru_pulu", "eldiven_kertenkele",
        "cizme_kurbaga", "cizme_solucan", "cizme_kul_postu", "cizme_magma_derisi", "cizme_tavsan",
    };

    const int KeepHead = 1, KeepHands = 2, KeepFeet = 4;
    int _bodyTrim = -1;
    string _bodyOrtu = "";
    readonly Dictionary<MeshInstance3D, ArrayMesh> _bodyOrig = new Dictionary<MeshInstance3D, ArrayMesh>();
    static readonly ConcurrentDictionary<(ulong, int), ArrayMesh> TrimCache = new();

    /// Gövde mesh'inin, köşesi en çok "tutulan" kemiklere (baş/boyun, eller, ayaklar) bağlı üçgenlerinden oluşan kopyası.
    /// cut: tersi, bu bölgelere değen üçgenler atılır (tam zırhtan miğfer/eldiven/çizme kesmek; baş bölgesine boyun
    /// (zırhın boyunluğu) girmez).
    static ArrayMesh TrimmedBody(ArrayMesh orig, Skin skin, Skeleton3D skel, int mask, bool cut = false)
    {
        var key = (orig.GetInstanceId(), mask | (cut ? 8 : 0));
        if (TrimCache.TryGetValue(key, out var cached)) return cached;
        var keepBind = new bool[skin.GetBindCount()];
        for (int i = 0; i < keepBind.Length; i++)
        {
            string name = skin.GetBindName(i);
            int bi = skin.GetBindBone(i);
            if (string.IsNullOrEmpty(name) && bi >= 0 && skel != null) name = skel.GetBoneName(bi);
            name = Norm(name ?? "");
            bool head = name.Contains("head") || (!cut && name.Contains("neck")) || name.Contains("hair") || name.Contains("eye") || name.Contains("jaw");
            bool hand = name.Contains("hand") || name.Contains("thumb") || name.Contains("index") || name.Contains("middle") ||
                        name.Contains("ring") || name.Contains("pinky");
            bool foot = name.Contains("foot") || name.Contains("toe");
            keepBind[i] = (head && (mask & KeepHead) != 0) || (hand && (mask & KeepHands) != 0) || (foot && (mask & KeepFeet) != 0);
        }
        var mesh = new ArrayMesh();
        for (int b = 0; b < orig.GetBlendShapeCount(); b++) mesh.AddBlendShape(orig.GetBlendShapeName(b));
        mesh.BlendShapeMode = orig.BlendShapeMode;
        for (int s = 0; s < orig.GetSurfaceCount(); s++)
        {
            var arr = MeshVeri.Al(orig, s);
            var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var bv = arr[(int)Mesh.ArrayType.Bones];
            var wv = arr[(int)Mesh.ArrayType.Weights];
            var keepV = new bool[verts.Length];
            if (bv.VariantType == Variant.Type.PackedInt32Array && wv.VariantType == Variant.Type.PackedFloat32Array && verts.Length > 0)
            {
                var bo = bv.AsInt32Array();
                var w = wv.AsFloat32Array();
                int per = bo.Length / verts.Length;
                for (int v = 0; v < verts.Length; v++)
                {
                    int best = 0;
                    for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
                    int bind = bo[v * per + best];
                    keepV[v] = bind >= 0 && bind < keepBind.Length && keepBind[bind];
                }
            }
            var idxV = arr[(int)Mesh.ArrayType.Index];
            int[] idx = idxV.VariantType == Variant.Type.PackedInt32Array ? idxV.AsInt32Array() : null;
            if (idx == null || idx.Length == 0)
            {
                idx = new int[verts.Length];
                for (int i = 0; i < idx.Length; i++) idx[i] = i;
            }
            var kept = new List<int>(idx.Length);
            if (orig.SurfaceGetPrimitiveType(s) == Mesh.PrimitiveType.Triangles)
            {
                for (int t = 0; t + 2 < idx.Length; t += 3)
                    if ((keepV[idx[t]] || keepV[idx[t + 1]] || keepV[idx[t + 2]]) != cut)
                    {
                        kept.Add(idx[t]); kept.Add(idx[t + 1]); kept.Add(idx[t + 2]);
                    }
            }
            else kept.AddRange(idx);
            if (kept.Count == 0) { kept.Add(0); kept.Add(0); kept.Add(0); }   // yüzey sırası (malzemeler) bozulmasın
            arr[(int)Mesh.ArrayType.Index] = kept.ToArray();
            var shapes = new Godot.Collections.Array<Godot.Collections.Array>();
            if (orig.GetBlendShapeCount() > 0) foreach (var sh in MeshVeri.AnaIs(() => orig.SurfaceGetBlendShapeArrays(s))) shapes.Add(sh);
            var flags = (Mesh.ArrayFormat)((long)orig.SurfaceGetFormat(s) & (long)Mesh.ArrayFormat.FlagUse8BoneWeights);
            MeshVeri.Ekle(mesh, orig.SurfaceGetPrimitiveType(s), arr, shapes, null, flags);
            mesh.SurfaceSetMaterial(s, orig.SurfaceGetMaterial(s));
        }
        TrimCache[key] = mesh;
        return mesh;
    }

    /// Yuvanın soket adı (eldiven ve çizme iki soketli: sol ve sağ).
    static string SocketName(EquipSlot slot) => slot switch
    {
        EquipSlot.EquipHelmet => "bas",
        EquipSlot.EquipEarring1 => "kulak_sag",
        EquipSlot.EquipEarring2 => "kulak_sol",
        EquipSlot.EquipNecklace => "boyun",
        EquipSlot.EquipArmor => "gogus",
        EquipSlot.EquipGloves => "eller",
        EquipSlot.EquipRing1 => "parmak_sag",
        EquipSlot.EquipRing2 => "parmak_sol",
        EquipSlot.EquipBelt => "bel",
        EquipSlot.EquipBoots => "ayaklar",
        _ => "",
    };

    void AttachGear(EquipSlot slot, string model, PackedScene scene, GearPiece piece)
    {
        var inst = MeshVeri.Kopya(scene);
        // Deriye bağlı model (tam zırh, giyilen kask/eldiven/çizme): mesh'ler karakterin iskeletine bağlanır.
        var skinned = new List<MeshInstance3D>();
        CollectSkinned(inst, skinned);
        if (skinned.Count > 0)
        {
            foreach (var mi in skinned)
            {
                var xf = mi.Transform;
                mi.GetParent().RemoveChild(mi);
                mi.Owner = null;
                mi.Name = "Giyim_" + slot;
                _gearSkel.AddChild(mi);
                mi.Transform = xf;
                mi.Skeleton = mi.GetPathTo(_gearSkel);
                CusseUygula(mi, true);
                IncEldiven.Uygula(mi);   // eldiveni modellenmemiş tam zırhta çıplak ele ince siyah eldiven
                Stil.Uygula(mi, Stil.Tur.Karakter);
                piece.Nodes.Add(mi);
            }
            inst.QueueFree();
            return;
        }
        if (!_sockets.TryGetValue(SocketName(slot), out var socks) || socks.Count == 0)
        {
            inst.QueueFree();
            return;
        }
        var fit = GearFit.TryGetValue(model + "|" + Class + "|" + Race, out var f) || GearFit.TryGetValue(model + "|" + Class, out f) ||
                  GearFit.TryGetValue(model, out f) ? f : (Vector3.Zero, 1f);
        // Eldiven ve çizme: sokete sabit takılınca bilek/ayak bileği bükülünce kopar (uzun çizme baldırda kalmaz). Bunun
        // yerine model soket yerine konup köşeleri o anda en yakın kemiklere (önkol/el, baldır/ayak/parmak) bağlanır.
        // Gövde zırhı da (iskeletsiz, ayrı parçalardan kurulmuş göğüslük ve etek) aynı yolla gövde kemiklerine bağlanır ve
        // karakterin üstüne giyilir (gövde gizlenmez).
        bool allChained = _gearBody != null && socks.TrueForAll(s => s.Chain != null);
        if (allChained && (socks.Count == 2 || slot == EquipSlot.EquipArmor))
        {
            for (int i = 0; i < socks.Count; i++)
            {
                var local = new Transform3D(Basis.Identity.Scaled(Vector3.One * fit.Item2), fit.Item1);
                if (socks.Count == 2 && i == 0) local = new Transform3D(Basis.Identity.Scaled(new Vector3(-1, 1, 1)), Vector3.Zero) * local;
                var xf = socks[i].Mesh * local;
                var chain = socks[i].Chain;
                bool kapali = KapaliUzuv.Contains(model) && chain.Count >= 2;
                var anahtar = (scene.GetInstanceId(), AsilGovde.GetInstanceId(), slot, i);
                if (!ZincirCache.TryGetValue(anahtar, out var bagli))
                {
                    System.Func<Vector3, Vector3> kaydir = null;
                    float yer = 1f;
                    if (kapali)
                    {
                        var yon = (xf.Basis * (slot == EquipSlot.EquipGloves ? Vector3.Left : Vector3.Up)).Normalized();
                        (kaydir, yer) = OturtUzva(inst, xf, yon, socks[i].Mesh.Basis.X.Length(), chain);
                    }
                    var (orgu, deri) = SkinToChain(inst, xf, chain, kaydir);
                    ZincirCache[anahtar] = bagli = (orgu, deri, yer, kaydir != null);
                }
                if (kapali) piece.Ortuler.Add(new Ortu(Norm(chain[0].bone), Norm(chain[1].bone), chain.Count > 2 ? Norm(chain[2].bone) : "", bagli.t));
                // Deri kopyadır: iri gövdeye göre yerinde genişletilir (CusseUygula).
                var mi = bagli.orgu == null ? null : new MeshInstance3D { Mesh = bagli.orgu, Skin = (Skin)bagli.deri.Duplicate() };
                if (mi == null) continue;
                mi.Name = "Giyim_" + slot + (i > 0 ? "_" + i : "");
                _gearSkel.AddChild(mi);
                mi.Transform = RelativeTo(_gearBody, _gearSkel);
                mi.Skeleton = mi.GetPathTo(_gearSkel);
                CusseUygula(mi, false);
                Stil.Uygula(mi, Stil.Tur.Karakter);
                mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                mi.SetMeta(UstuneMeta, true);
                piece.Nodes.Add(mi);
                if (bagli.oturdu && slot == EquipSlot.EquipBoots) piece.Konc.Add((chain[0].a, chain[1].a));
            }
            inst.QueueFree();
            return;
        }
        for (int i = 0; i < socks.Count; i++)
        {
            var s = socks[i];
            var node = i == 0 ? inst : MeshVeri.Kopya(scene);
            var att = new BoneAttachment3D { Name = "Giyim_" + slot + (i > 0 ? "_" + i : ""), BoneName = s.Bone };
            _gearSkel.AddChild(att);
            // Çiftlerde ilk soket sol taraftır: model aynalanır (sağ el/ayak için yapılmış model sola da uysun).
            var local = new Transform3D(Basis.Identity.Scaled(Vector3.One * fit.Item2), fit.Item1);
            if (socks.Count == 2 && i == 0) local = new Transform3D(Basis.Identity.Scaled(new Vector3(-1, 1, 1)), Vector3.Zero) * local;
            if (slot == EquipSlot.EquipHelmet && (KaskDon.TryGetValue(model + "|" + Class + "|" + Race, out var don) || KaskDon.TryGetValue(model + "|" + Class, out don) || KaskDon.TryGetValue(model, out don)))
                local *= new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(don.X), Mathf.DegToRad(don.Y), 0)), Vector3.Zero);
            node.Transform = CusseOf(s.Bone) * s.Bind * s.Mesh * local;
            if (slot == EquipSlot.EquipHelmet && _gearBody != null && !AyriTac.Contains((model, Class, Race))) piece.Bas = DolguKur(model, node, (s.Mesh * local).AffineInverse());
            att.AddChild(node);
            Stil.Uygula(node, Stil.Tur.Karakter);
            foreach (var mi in MeshesUnder(node)) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            piece.Nodes.Add(att);
        }
    }

    /// Zincire bağlanmış örgü ve derisi (SkinToChain): (model, gövde, yuva, taraf) başına bir kez hesaplanır.
    /// t: kapalı eldiven/çizmenin üst kemikte başladığı yer; oturdu: koncu uzva kaydırıldı mı (OturtUzva).
    static readonly ConcurrentDictionary<(ulong, ulong, EquipSlot, int), (ArrayMesh orgu, Skin deri, float t, bool oturdu)> ZincirCache = new();

    static void CollectSkinned(Node n, List<MeshInstance3D> list)
    {
        if (n is MeshInstance3D mi && mi.Skin != null) list.Add(mi);
        foreach (var c in n.GetChildren()) CollectSkinned(c, list);
    }

    /// Statik giyim modelini gövde mesh'inin uzayına (xf) koyar ve her köşeyi zincirdeki en yakın iki kemiğe bağlar
    /// (kemik parçasına uzaklığın 4. kuvvetiyle ters orantılı ağırlık). Aynalı (sol) yerleşimde üçgenler ters çevrilir.
    static (ArrayMesh orgu, Skin deri) SkinToChain(Node3D root, Transform3D xf, List<(string bone, Transform3D bind, Vector3 a, Vector3 b)> chain,
        System.Func<Vector3, Vector3> kaydir = null)
    {
        var seg = new List<(Vector3 a, Vector3 b)>();
        foreach (var c in chain) seg.Add((c.a, c.b));
        bool flip = xf.Basis.Determinant() < 0;
        var outMesh = new ArrayMesh();
        foreach (var src in MeshesUnder(root))
        {
            if (src.Mesh == null) continue;
            var nodeXf = xf * RelativeTo(src, root);
            for (int si = 0; si < src.Mesh.GetSurfaceCount(); si++)
            {
                var arr = MeshVeri.Al(src.Mesh, si);
                var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var nVar = arr[(int)Mesh.ArrayType.Normal];
                var nrm = nVar.VariantType == Variant.Type.PackedVector3Array ? nVar.AsVector3Array() : null;
                // Teğet de taşınır (kabartma haritası onsuz bozuk çizilir); aynalı yerleşimde bitanjant yönü döner.
                var tVar = arr[(int)Mesh.ArrayType.Tangent];
                var tan = tVar.VariantType == Variant.Type.PackedFloat32Array ? tVar.AsFloat32Array() : null;
                if (tan != null && tan.Length != v.Length * 4) tan = null;
                var bones = new int[v.Length * 4];
                var weights = new float[v.Length * 4];
                var nb = nodeXf.Basis.Inverse().Transposed();
                for (int j = 0; j < v.Length; j++)
                {
                    var p = nodeXf * v[j];
                    if (kaydir != null) p = kaydir(p);
                    v[j] = p;
                    if (nrm != null) nrm[j] = (nb * nrm[j]).Normalized();
                    if (tan != null)
                    {
                        var t3 = (nodeXf.Basis * new Vector3(tan[j * 4], tan[j * 4 + 1], tan[j * 4 + 2])).Normalized();
                        (tan[j * 4], tan[j * 4 + 1], tan[j * 4 + 2]) = (t3.X, t3.Y, t3.Z);
                        if (flip) tan[j * 4 + 3] = -tan[j * 4 + 3];
                    }
                    int b0 = 0, b1 = -1; float w0 = 0, w1 = 0;
                    for (int k = 0; k < seg.Count; k++)
                    {
                        var (a, b) = seg[k];
                        var ab = b - a;
                        float t = ab.LengthSquared() > 1e-10f ? Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0, 1) : 0;
                        float d = (p - (a + ab * t)).Length();
                        float w = 1f / (d * d * d * d + 1e-8f);
                        if (w > w0) { b1 = b0; w1 = w0; b0 = k; w0 = w; }
                        else if (w > w1) { b1 = k; w1 = w; }
                    }
                    float sum = w0 + (b1 >= 0 ? w1 : 0);
                    bones[j * 4] = b0; weights[j * 4] = w0 / sum;
                    bones[j * 4 + 1] = Mathf.Max(b1, 0); weights[j * 4 + 1] = b1 >= 0 ? w1 / sum : 0;
                }
                arr[(int)Mesh.ArrayType.Vertex] = v;
                if (nrm != null) arr[(int)Mesh.ArrayType.Normal] = nrm;
                arr[(int)Mesh.ArrayType.Tangent] = tan != null ? tan : default(Variant);
                arr[(int)Mesh.ArrayType.Bones] = bones;
                arr[(int)Mesh.ArrayType.Weights] = weights;
                if (flip)
                {
                    var idxVar = arr[(int)Mesh.ArrayType.Index];
                    if (idxVar.VariantType == Variant.Type.PackedInt32Array)
                    {
                        var idx = idxVar.AsInt32Array();
                        for (int q = 0; q + 2 < idx.Length; q += 3) (idx[q + 1], idx[q + 2]) = (idx[q + 2], idx[q + 1]);
                        arr[(int)Mesh.ArrayType.Index] = idx;
                    }
                }
                MeshVeri.Ekle(outMesh, Mesh.PrimitiveType.Triangles, arr);
                var mat = src.GetActiveMaterial(si);
                if (mat != null) outMesh.SurfaceSetMaterial(outMesh.GetSurfaceCount() - 1, mat);
            }
        }
        if (outMesh.GetSurfaceCount() == 0) return (null, null);
        var skin = new Skin();
        foreach (var c in chain) skin.AddNamedBind(c.bone, c.bind);
        return (outMesh, skin);
    }

    /// n'nin root'a göre dönüşümü (root dahil değil).
    static Transform3D RelativeTo(Node3D n, Node3D root)
    {
        var t = Transform3D.Identity;
        for (Node c = n; c != null && c != root; c = c.GetParent())
            if (c is Node3D c3) t = c3.Transform * t;
        return t;
    }

    static IEnumerable<MeshInstance3D> MeshesUnder(Node n)
    {
        if (n is MeshInstance3D mi) yield return mi;
        foreach (var c in n.GetChildren())
            foreach (var m in MeshesUnder(c)) yield return m;
    }

    // ------------------------------------------------------------ soket ölçümü

    /// Kemik adı adayları (Meshy: Hips, Spine02, neck, Head, LeftHand...; Quaternius ve Mixamo benzeri adlar da).
    static readonly Dictionary<string, string[]> BoneAliases = new Dictionary<string, string[]>
    {
        { "head", new[] { "head" } },
        { "neck", new[] { "neck", "neck01", "neck_01" } },
        { "chest", new[] { "spine02", "spine2", "chest", "upperchest", "spine_02", "spine1", "spine01" } },
        { "hips", new[] { "hips", "pelvis", "root_hips" } },
        { "lhand", new[] { "lefthand", "hand.l", "hand_l", "l_hand", "handl", "lowerarm.l" } },
        { "rhand", new[] { "righthand", "hand.r", "hand_r", "r_hand", "handr", "lowerarm.r" } },
        { "lfoot", new[] { "leftfoot", "foot.l", "foot_l", "l_foot", "footl" } },
        { "rfoot", new[] { "rightfoot", "foot.r", "foot_r", "r_foot", "footr" } },
        { "larm", new[] { "leftarm", "upperarm.l", "upperarm_l", "l_upperarm", "leftshoulder" } },
        { "lforearm", new[] { "leftforearm", "lowerarm.l", "forearm.l", "lowerarm_l", "l_forearm" } },
        { "rforearm", new[] { "rightforearm", "lowerarm.r", "forearm.r", "lowerarm_r", "r_forearm" } },
        { "lleg", new[] { "leftleg", "lowerleg.l", "shin.l", "calf_l", "lowerleg_l", "l_calf" } },
        { "rleg", new[] { "rightleg", "lowerleg.r", "shin.r", "calf_r", "lowerleg_r", "r_calf" } },
        { "ltoe", new[] { "lefttoebase", "toes.l", "toe.l", "ball_l", "lefttoe" } },
        { "rtoe", new[] { "righttoebase", "toes.r", "toe.r", "ball_r", "righttoe" } },
        { "rarm", new[] { "rightarm", "upperarm.r", "upperarm_r", "r_upperarm", "rightshoulder" } },
    };

    /// Gövde zırhının bağlandığı kemik parçaları (kemik → çocuğu, Norm adlarıyla).
    static readonly (string, string)[] ArmorSegments =
    {
        ("hips", "spine02"), ("spine02", "spine01"), ("spine01", "spine"), ("spine", "neck"), ("neck", "head"),
        ("leftshoulder", "leftarm"), ("leftarm", "leftforearm"), ("rightshoulder", "rightarm"), ("rightarm", "rightforearm"),
        ("leftupleg", "leftleg"), ("rightupleg", "rightleg"),
        // İç giysinin kolu bileğe, paçası ayak bileğine iner: önkol ve baldır da bükülsün.
        ("leftforearm", "lefthand"), ("rightforearm", "righthand"), ("leftleg", "leftfoot"), ("rightleg", "rightfoot"),
    };

    static string Norm(string s) => s.ToLowerInvariant().Replace("mixamorig:", "").Replace(" ", "");

    /// Aynı gövdeli her karakterin soketleri aynıdır: gövde bir kez ölçülür.
    static readonly ConcurrentDictionary<ulong, Dictionary<string, List<GearSocket>>> SoketCache = new();

    /// Gövde mesh'lerinden kemik kutularını çıkarıp soketleri hesaplar. Ölçülemezse boş sözlük.
    Dictionary<string, List<GearSocket>> MeasureSockets()
    {
        var result = new Dictionary<string, List<GearSocket>>();
        // Kemik adı → (bind pozu, mesh uzayındaki köşeleri). En çok köşesi olan gövde mesh'i esas alınır.
        MeshInstance3D body = null;
        int bodyVerts = 0;
        foreach (var m in _bodyMeshes)
        {
            if (m.Mesh is not ArrayMesh am) continue;
            int n = 0;
            for (int s = 0; s < am.GetSurfaceCount(); s++) n += am.SurfaceGetArrayLen(s);
            if (n > bodyVerts) { bodyVerts = n; body = m; }
        }
        if (body == null || body.Skin == null) return result;
        _gearBody = body;
        ulong govde = body.Mesh.GetInstanceId();
        return SoketCache.TryGetValue(govde, out var hazir) ? hazir : SoketCache[govde] = SoketleriOlc(body);
    }

    Dictionary<string, List<GearSocket>> SoketleriOlc(MeshInstance3D body)
    {
        var result = new Dictionary<string, List<GearSocket>>();
        var skin = body.Skin;
        var bindOf = new Dictionary<string, (int bind, Transform3D pose)>();
        for (int i = 0; i < skin.GetBindCount(); i++)
        {
            string name = skin.GetBindName(i);
            int bi = skin.GetBindBone(i);
            if (string.IsNullOrEmpty(name) && bi >= 0) name = _gearSkel.GetBoneName(bi);
            if (!string.IsNullOrEmpty(name)) bindOf[Norm(name)] = (i, skin.GetBindPose(i));
        }
        string Find(string key)
        {
            foreach (var a in BoneAliases[key]) if (bindOf.ContainsKey(a)) return a;
            return null;
        }
        var bones = new Dictionary<string, string>();
        foreach (var k in BoneAliases.Keys) bones[k] = Find(k);
        if (bones["head"] == null || bones["hips"] == null || bones["lhand"] == null || bones["rhand"] == null) return result;

        // Karakterin yönleri (mesh uzayında): yukarı kalçadan başa, sağ sol koldan sağ kola; arka = sağ × yukarı.
        Vector3 Origin(string b) => bindOf[b].pose.AffineInverse().Origin;
        var up = (Origin(bones["head"]) - Origin(bones["hips"])).Normalized();
        var la = bones["larm"] ?? bones["lhand"];
        var ra = bones["rarm"] ?? bones["rhand"];
        var right = Origin(ra) - Origin(la);
        right = (right - up * right.Dot(up)).Normalized();
        var back = right.Cross(up).Normalized();

        // Her kemiğe ağırlıkla bağlı köşelerin kutusu (karakterin eksenlerinde).
        var boxes = new Dictionary<int, (Vector3 min, Vector3 max, Vector3 far, float farD)>();
        var wanted = new Dictionary<int, string>();
        foreach (var kv in bones)
            if (kv.Value != null) wanted[bindOf[kv.Value].bind] = kv.Value;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int s = 0; s < body.Mesh.GetSurfaceCount(); s++)
        {
            var arr = MeshVeri.Al(body.Mesh, s);
            var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var bv = arr[(int)Mesh.ArrayType.Bones];
            var wv = arr[(int)Mesh.ArrayType.Weights];
            if (bv.VariantType != Variant.Type.PackedInt32Array || wv.VariantType != Variant.Type.PackedFloat32Array) continue;
            var b = bv.AsInt32Array();
            var w = wv.AsFloat32Array();
            int per = verts.Length > 0 ? b.Length / verts.Length : 0;
            if (per == 0) continue;
            for (int v = 0; v < verts.Length; v++)
            {
                var p = verts[v];
                var q = new Vector3(p.Dot(right), p.Dot(up), p.Dot(back));
                minY = Mathf.Min(minY, q.Y);
                maxY = Mathf.Max(maxY, q.Y);
                int best = 0;
                for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
                int bind = b[v * per + best];
                if (!wanted.ContainsKey(bind)) continue;
                var o = Origin(wanted[bind]);
                var oq = new Vector3(o.Dot(right), o.Dot(up), o.Dot(back));
                float d = (q - oq).LengthSquared();
                if (boxes.TryGetValue(bind, out var bx))
                    boxes[bind] = (bx.min.Min(q), bx.max.Max(q), d > bx.farD ? q : bx.far, Mathf.Max(d, bx.farD));
                else
                    boxes[bind] = (q, q, q, d);
            }
        }
        float height = maxY - minY;
        if (height <= 1e-4f) return result;
        float unit = height / GearRefHeight; // soket uzayı (m) → mesh birimi

        bool Box(string key, out Vector3 min, out Vector3 max, out Vector3 far)
        {
            min = max = far = Vector3.Zero;
            var bn = bones[key];
            if (bn == null || !boxes.TryGetValue(bindOf[bn].bind, out var bx)) return false;
            (min, max, far) = (bx.min, bx.max, bx.far);
            return true;
        }
        void Add(string name, string key, Vector3 q, Vector3 xAxis = default)
        {
            var bn = bones[key];
            if (bn == null) return;
            // Karakter eksenlerinden mesh uzayına; eksenler unit ile ölçeklenir (soket uzayı metre, 1,8 m boy).
            // xAxis verilirse (karakter eksenlerinde) soketin +X'i ona döner, yukarı ona dik kalır (eldiven: kolun yönü).
            var (bx, by, bz) = (right, up, back);
            if (xAxis != default)
            {
                bx = (right * xAxis.X + up * xAxis.Y + back * xAxis.Z).Normalized();
                by = (up - bx * up.Dot(bx)).Normalized();
                bz = bx.Cross(by).Normalized();
            }
            var xf = new Transform3D(new Basis(bx * unit, by * unit, bz * unit), right * q.X + up * q.Y + back * q.Z);
            if (!result.TryGetValue(name, out var list)) result[name] = list = new List<GearSocket>();
            list.Add(new GearSocket { Bone = OriginalName(bn), Bind = bindOf[bn].pose, Mesh = xf });
        }

        // Son eklenen soketin deri bağlama zinciri; zincirin bir kemiği bile yoksa zincir kurulmaz (sokete sabit takılır).
        void SetChain(string name, params string[] keys)
        {
            var found = new List<string>();
            foreach (var k in keys)
            {
                var bn = bones[k];
                if (bn == null) { if (k.EndsWith("toe")) continue; return; }
                found.Add(bn);
            }
            var chain = new List<(string, Transform3D, Vector3, Vector3)>();
            for (int k = 0; k < found.Count; k++)
            {
                var a = Origin(found[k]);
                var b = k + 1 < found.Count ? Origin(found[k + 1]) : a + (k > 0 ? (a - Origin(found[k - 1])) * 0.35f : Vector3.Zero);
                chain.Add((OriginalName(found[k]), bindOf[found[k]].pose, a, b));
            }
            SetSegments(name, chain);
        }
        void SetSegments(string name, List<(string, Transform3D, Vector3, Vector3)> chain)
        {
            if (!result.TryGetValue(name, out var list) || list.Count == 0) return;
            var s = list[list.Count - 1];
            s.Chain = chain;
            list[list.Count - 1] = s;
        }

        if (Box("head", out var hMin, out var hMax, out _))
        {
            var c = (hMin + hMax) * 0.5f;
            // Kask yüzün baktığı yöne (modelin +Z'si) döner, omuzların yönüne değil: elf Çevik'in kolları 27° dönük
            // modellenmiş, kask da yana dönük duruyordu.
            var sag = Vector3.Left;
            Add("bas", "head", c, new Vector3(sag.Dot(right), sag.Dot(up), sag.Dot(back)));
            // Kulaklar: başın yanları, kutunun ortasının biraz altında (kulak memesi), derinlikte ortada.
            float ey = Mathf.Lerp(hMin.Y, hMax.Y, 0.38f);
            Add("kulak_sol", "head", new Vector3(hMin.X, ey, c.Z));
            Add("kulak_sag", "head", new Vector3(hMax.X, ey, c.Z));
        }
        // Kolye: boynun dibi (boyun kemiğinin başladığı yer), önde. Derinlik için boyun kutusu güvenilmez (uzun saç,
        // sakal, kukuleta da boyna bağlı): boyun kemiği ile göğsün ön yüzü arasının ortasından biraz önü.
        bool hasChest = Box("chest", out var cMin, out var cMax, out _);
        if (bones["neck"] != null || bones["head"] != null)
        {
            var nk = bones["neck"] ?? bones["head"];
            var no = Origin(nk);
            var nq = new Vector3(no.Dot(right), no.Dot(up), no.Dot(back));
            float z = hasChest ? Mathf.Lerp(nq.Z, cMin.Z, 0.55f) : nq.Z;
            Add("boyun", nk, new Vector3(nq.X, nq.Y, z));
        }
        if (hasChest)
        {
            Add("gogus", "chest", (cMin + cMax) * 0.5f);
            // Zırhın kemik parçaları (Meshy/Mixamo adları); dördünden azı bulunursa zırh göğse sabit takılır.
            var tree = new List<(string, Transform3D, Vector3, Vector3)>();
            foreach (var (x, y) in ArmorSegments)
            {
                string bx = bindOf.ContainsKey(x) ? x : null, by = bindOf.ContainsKey(y) ? y : null;
                if (bx != null && by != null) tree.Add((OriginalName(bx), bindOf[bx].pose, Origin(bx), Origin(by)));
            }
            if (tree.Count >= 4) SetSegments("gogus", tree);
        }
        if (Box("hips", out var pMin, out var pMax, out _))
        {
            var o = Origin(bones["hips"]);
            Add("bel", "hips", new Vector3((pMin.X + pMax.X) * 0.5f, o.Dot(up), (pMin.Z + pMax.Z) * 0.5f));
        }
        foreach (var (key, side) in new[] { ("lhand", "sol"), ("rhand", "sag") })
        {
            if (!Box(key, out var mn, out var mx, out var far)) continue;
            var o = Origin(bones[key]);
            var oq = new Vector3(o.Dot(right), o.Dot(up), o.Dot(back));
            // Eldivenin +X'i (parmak yönü) elin dinlenme pozundaki yönüne: A-pozunda kol aşağı iner, eldiven de iner.
            // Sol el aynalanır: soketin +X'i el yönünün tersi olur ki aynalı model parmağa doğru uzansın.
            var handDir = (far - oq).Normalized();
            Add("eller", key, (mn + mx) * 0.5f, key == "lhand" ? -handDir : handDir);
            SetChain("eller", key == "lhand" ? "lforearm" : "rforearm", key);
            // Yüzük: bilekten parmak ucuna doğru yolun ~%65'i (parmak kemiği yok; elin en uzak köşesine göre).
            Add("parmak_" + side, key, oq.Lerp(far, 0.65f));
        }
        foreach (var key in new[] { "lfoot", "rfoot" })
        {
            if (!Box(key, out var mn, out var mx, out _)) continue;
            Add("ayaklar", key, new Vector3((mn.X + mx.X) * 0.5f, mn.Y, (mn.Z + mx.Z) * 0.5f));
            if (key == "lfoot") SetChain("ayaklar", "lleg", key, "ltoe");
            else SetChain("ayaklar", "rleg", key, "rtoe");
        }
        return result;
    }

    /// Norm() ile küçültülmüş kemik adının iskeletteki asıl adı.
    string OriginalName(string norm)
    {
        for (int i = 0; i < _gearSkel.GetBoneCount(); i++)
            if (Norm(_gearSkel.GetBoneName(i)) == norm) return _gearSkel.GetBoneName(i);
        return norm;
    }

    /// Geliştirici aracı (soket testi): bir yuvaya eşya kodu olmadan doğrudan bir sahne takar.
    public void DevAttachGear(EquipSlot slot, PackedScene scene, string model = "dev")
    {
        if (_sockets == null) return;
        var piece = new GearPiece { ItemId = "dev_" + slot, Model = model };
        _gear[slot] = piece;
        _gearWant[slot] = (piece.ItemId, 0);
        if (scene != null) AttachGear(slot, model, scene, piece);
        else OduncTak(slot, model, piece); // modelsiz parça tam zırhın bölgesidir
        ApplyGearVisibility();
    }

    /// Geliştirici aracı: bütün parçaları oyundaki gibi (SetGear) tek seferde takar.
    public void DevGiydir(params (EquipSlot slot, string model)[] parcalar)
    {
        if (_sockets == null) return;
        MeshVeri.Basla();
        try
        {
            foreach (var (slot, model) in parcalar)
            {
                var piece = new GearPiece { ItemId = "dev_" + slot, Model = model };
                _gear[slot] = piece;
                _gearWant[slot] = (piece.ItemId, 0);
                var scene = LoadGear(model);
                if (scene != null) AttachGear(slot, model, scene, piece);
                else OduncTak(slot, model, piece);
            }
            ApplyGearVisibility();
        }
        finally { MeshVeri.Bitir(); }
    }

    /// Geliştirici aracı: yuvadaki parçanın çizdiği üçgen sayısı (0: karakterde görünmüyor).
    public int DevParcaUcgen(EquipSlot slot)
    {
        int n = 0;
        if (_gear.TryGetValue(slot, out var p))
            foreach (var kok in p.Nodes)
                foreach (var mi in MeshesUnder(kok))
                    if (mi.Visible && mi.Mesh != null) n += mi.Mesh.GetFaces().Length / 3;
        return n;
    }

    /// Geliştirici aracı: ölçülen soketlerin adları ve mesh uzayındaki yerleri (soket testi işaretleri için).
    public IEnumerable<(string name, string bone, Transform3D bindXf)> DebugSockets()
    {
        if (_sockets == null) yield break;
        foreach (var kv in _sockets)
            foreach (var s in kv.Value)
                yield return (kv.Key, s.Bone, s.Bind * s.Mesh);
    }
}
