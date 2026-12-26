// Bir oyuncu karakterinin görünüşü: sınıfa ve ırka göre model + animasyon.
// Hem kendi karakterimizde hem diğer oyuncularda kullanılır. Kök düğüm ayak hizasındadır.
//
// Hazır modeller (CC0, Quaternius "RPG Characters"; kaynak: Karakterler/KAYNAKLAR.md):
//   Sınıf      İnsan              Elf
//   Savaşçı    Warrior            Warrior (gümüş-yeşil zırh)
//   Çevik      Rogue (kızıl)      Ranger gövdesi + Rogue hançeri (yeşil pelerin)
//   Büyücü     Wizard (mavi)      Wizard (zümrüt cübbe)
//   Sağlıkçı   Cleric             Cleric (fildişi)
// Elfler: ince ve uzun yapı, sivri kulak, açık ten, Karakterler/Doku/*_Elf.png dokuları (tools/karakter-modelleri).
//
// Meshy modelleri (0.18.0): Karakterler/<sınıf>_<ırk>.glb dosyaları Meshy.ai'de üretilen 8 karakterdir; iskelet ve
// animasyonlar Quaternius iskeletinden aktarıldı (tools/meshy/rig.py). Bu dosyalar silinirse yukarıdaki hazır modeller döner.
//
// KENDİ MODELİNİ KOYMAK (kod gerekmez): Karakterler/<sınıf>_<ırk>.glb (ör. savasci_elf.glb, cevik_insan.fbx)
// veya ırktan bağımsız Karakterler/<sınıf>.glb. Bu dosyalar varsa hazır modelin yerine onlar kullanılır.
// Animasyon adında idle / walk / run / attack / death geçmesi yeterli.

using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView : Node3D
{
    public const string ModelDir = "res://Karakterler/";
    public const string BaseDir = "res://Karakterler/Kaynak/";
    public const string TexDir = "res://Karakterler/Doku/";
    static readonly string[] Extensions = { ".tscn", ".glb", ".gltf", ".fbx" };

    /// Hazır modellerde baş tepesinin yerden yüksekliği (m). Quaternius modelleri 2,76 birim geliyor.
    const float TargetHeadHeight = 1.95f;
    const float QuaterniusHeadHeight = 2.756f;

    /// Yürüme animasyonunun doğal hızı (m/sn): animasyon 1x oynarken ayağın yerde geriye kaydığı hız.
    public float AnimWalkSpeed = 2.2f;
    /// Koşu animasyonunun doğal hızı (m/sn). Hız yürüme ile koşunun ortasını geçince koşu oynar.
    public float AnimRunSpeed = 4.84f;

    /// Meshy animasyonlu modellerin ölçülmüş adım hızları (tools/meshy/animasyon.py ADIM_HIZI çıktısı).
    static readonly Dictionary<string, (float walk, float run)> MeshyStride = new Dictionary<string, (float, float)>
    {
        { "savasci_insan", (1.64f, 5.80f) }, { "savasci_elf", (1.61f, 5.61f) },
        { "cevik_insan", (1.61f, 5.45f) }  ,   { "cevik_elf", (1.67f, 5.62f) },
        { "buyucu_insan", (1.60f, 5.51f) },  { "buyucu_elf", (1.62f, 5.55f) },
        { "saglikci_insan", (1.60f, 5.40f) }, { "saglikci_elf", (1.59f, 5.49f) },
    };
    /// İsim etiketinin yerden yüksekliği.
    public float NameTagHeight = 2.3f;

    public Node3D Model { get; private set; }
    public CharacterClass Class { get; private set; } = CharacterClass.ClassNone;
    public Faction Race { get; private set; } = Faction.None;
    public bool IsElf => Race == Faction.Second;

    AnimationPlayer _anim;
    string _idle, _walk, _run, _death, _hit, _current;
    readonly List<string> _attacks = new List<string>();
    readonly List<string> _spells = new List<string>();
    int _attackIndex;
    bool _builtIn;
    double _actionUntil;
    double _skillUntil; // skill animasyonu bu ana kadar sürer: normal saldırı onu kesmez
    const float MaxClipSpeed = 3f;
    bool _dead;
    Vector3 _lastPos;
    float _speed;

    static readonly ConcurrentDictionary<string, PackedScene> SceneCache = new();
    static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

    /// Geliştirici denemesi (VurusTest): saat kare sayısıyla ilerlesin, yavaş çizimde de her kare 1/60 sn olsun.
    public static double? DevSaat;
    static double Now => DevSaat ?? Time.GetTicksUsec() / 1e6;

    // ------------------------------------------------------------ kurulum

    public void Setup(CharacterClass cls) => Setup(cls, Race);

    public void Setup(CharacterClass cls, Faction race)
    {
        if (Model != null && cls == Class && race == Race) return;
        string mount = _mountModel;
        SetMount(null);
        if (Model != null)
        {
            RemoveChild(Model);
            Model.QueueFree();
        }
        Model = null;
        _anim = null;
        _idle = _walk = _run = _death = _hit = _current = null;
        _durus0 = default;
        _attacks.Clear();
        _spells.Clear();
        Class = cls;
        Race = race;
        _builtIn = false;
        NameTagHeight = 2.3f;
        AnimWalkSpeed = 2.2f;
        AnimRunSpeed = AnimWalkSpeed * 2.2f;

        var custom = LoadFirst(ModelDir + ClassFile(cls) + "_" + RaceFile(race)) ?? LoadFirst(ModelDir + ClassFile(cls));
        if (custom != null)
        {
            Model = custom.Instantiate<Node3D>();
            Model.Name = "Model";
            AddChild(Model);
            // Gerçek oranlı (1,85 m) modellerde bacak daha uzun: aynı hızda adım daha yavaş oynamalı.
            AnimWalkSpeed = 2.5f;
            AnimRunSpeed = AnimWalkSpeed * 2.2f;
            if (MeshyStride.TryGetValue(ClassFile(cls) + "_" + RaceFile(race), out var st))
            {
                AnimWalkSpeed = st.walk;
                AnimRunSpeed = st.run;
            }
            if (Cusseli)
            {
                Model.Scale *= CusseBoy;
                NameTagHeight *= CusseBoy;
                AnimWalkSpeed *= CusseBoy;
                AnimRunSpeed *= CusseBoy;
            }
        }
        else if (LoadFirst(BaseDir + BaseModel(cls, IsElf)) is PackedScene built)
        {
            Model = built.Instantiate<Node3D>();
            Model.Name = "Model";
            AddChild(Model);
            _builtIn = true;
            DressBuiltIn();
        }
        else
        {
            Model = MakePlaceholder(cls);
            AddChild(Model);
        }
        MeshVeri.Basla();
        try
        {
            IncEldiven.Uygula(Model);                 // çıplak ele ince siyah eldiven
            Stil.Uygula(Model, Stil.Tur.Karakter);   // ortak toon stili (silah kendi gölgelendiricisiyle sonra takılır)
            SetupAnimations();
            VurusKur();
            InitWeapon();
            InitGear();
        }
        finally { MeshVeri.Bitir(); }
        _lastPos = GercekYer;
        _kuruldu = Now;
        if (_dead) PlayDeath(true);
        if (mount != null) SetMount(mount);
    }

    // ------------------------------------------------------------ binek

    MountView _mount;
    string _mountModel;
    double _kuruldu;   // görünüş kurulduğu an: ekrana binekli giren oyuncuda biniş efekti çıkmaz

    /// Bindiği bineğin modeli (Binekler/<model>.glb); boşsa yaya.
    public string MountModel => _mountModel;
    /// Binekteyken binicinin yükseldiği miktar (isim etiketi bu kadar yukarı çıkar).
    public float MountLift => _mount?.RiderLift ?? 0f;

    /// Bineğe bin (model adı) ya da in (null/boş).
    public void SetMount(string model)
    {
        if (string.IsNullOrEmpty(model)) model = null;
        if (model == _mountModel) return;
        JestBitir();
        _mountModel = model;
        if (_mount != null)
        {
            _mount.Unseat();
            RemoveChild(_mount);
            _mount.QueueFree();
            _mount = null;
        }
        if (model == null || Model == null) return;
        _mount = MountView.Create(model);
        if (_mount == null) return;
        AddChild(_mount);
        _mount.Seat(Model);
        BinekSilahi();
        if (IsInsideTree() && Now - _kuruldu > 1.0 && ElementFx.Cizilsin(Yuruyus == YuruyusTuru.Kendi, GlobalPosition)) ElementFx.Binis(this);
        _actionUntil = 0;
        _current = null;
        Play(_idle, 0.1);
    }

    static string ClassFile(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.ClassWarrior: return "savasci";
            case CharacterClass.ClassRogue: return "cevik";
            case CharacterClass.ClassMage: return "buyucu";
            case CharacterClass.ClassPriest: return "saglikci";
            default: return "varsayilan";
        }
    }

    static string RaceFile(Faction f) => f == Faction.Second ? "elf" : "insan";

    /// Sınıf + ırk → hazır Quaternius modeli (Karakterler/Kaynak/<ad>.fbx).
    static string BaseModel(CharacterClass c, bool elf)
    {
        switch (c)
        {
            case CharacterClass.ClassRogue: return elf ? "Ranger" : "Rogue";
            case CharacterClass.ClassMage: return "Wizard";
            case CharacterClass.ClassPriest: return "Cleric";
            default: return "Warrior";
        }
    }

    static PackedScene LoadFirst(string basePath)
    {
        foreach (var ext in Extensions)
        {
            string path = basePath + ext;
            if (SceneCache.TryGetValue(path, out var cached)) return cached;
            if (!ResourceLoader.Exists(path)) continue;
            var s = MeshVeri.AnaIs(() => ResourceLoader.Load<PackedScene>(path));
            SceneCache[path] = s;
            return s;
        }
        return null;
    }

    // ------------------------------------------------------------ hazır modeli giydirme

    void DressBuiltIn()
    {
        float k = TargetHeadHeight / QuaterniusHeadHeight;
        // Elf: daha ince ve biraz daha uzun.
        Model.Scale = IsElf ? new Vector3(k * 0.86f, k * 1.05f, k * 0.86f) : new Vector3(k, k, k);
        NameTagHeight = TargetHeadHeight * (IsElf ? 1.05f : 1f) + 0.35f;

        ApplyTextures(Model, IsElf);

        var skel = FindNode<Skeleton3D>(Model);
        if (skel == null) return;

        if (Class == CharacterClass.ClassRogue && IsElf)
        {
            // Ranger'ın yayını gizle, Rogue'un hançerini aynı kemiğe tak.
            foreach (var c in skel.GetChildren())
                if (c is BoneAttachment3D ba && ba.Name.ToString().Contains("Bow")) ba.Visible = false;
            Borrow(skel, "Rogue", "Rogue_Dagger");
        }

        if (IsElf)
        {
            // Elfte sakal olmaz: büyücünün sakallı yüzü yerine Ranger'ın kukuletası.
            if (Class == CharacterClass.ClassMage && FindNamed(skel, "Face") is Node3D face)
            {
                face.Visible = false;
                // Büyücünün kafası biraz daha iri: kukuleta %10 büyük.
                if (Borrow(skel, "Ranger", "Cloak") is BoneAttachment3D hood)
                    foreach (var c in hood.GetChildren())
                        if (c is Node3D n3) n3.Scale *= 1.1f;
            }
            AddElfEars(skel);
        }
    }

    /// Başka bir hazır modelin kemiğe takılı parçasını (silah, kukuleta) bu iskelete takar. Hepsi aynı iskeleti kullanır.
    BoneAttachment3D Borrow(Skeleton3D skel, string model, string part)
    {
        var scene = LoadFirst(BaseDir + model);
        if (scene == null) return null;
        var tmp = scene.Instantiate<Node3D>();
        var ba = FindNamed(tmp, part) as BoneAttachment3D;
        if (ba != null)
        {
            ba.GetParent().RemoveChild(ba);
            ba.Owner = null;
            skel.AddChild(ba);
            ApplyTextures(ba, IsElf);
        }
        tmp.Free();
        return ba;
    }

    /// FBX'teki malzeme adına (ör. "Warrior_Texture") göre Karakterler/Doku/<ad>.png dokusunu takar.
    /// Elfte önce <ad>_Elf.png aranır.
    internal static void ApplyTextures(Node n, bool elf)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
        {
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var src = mi.Mesh.SurfaceGetMaterial(i);
                string name = src?.ResourceName;
                if (string.IsNullOrEmpty(name)) continue;
                var m = TextureMaterial(name, elf);
                if (m != null) mi.SetSurfaceOverrideMaterial(i, m);
            }
        }
        foreach (var c in n.GetChildren()) ApplyTextures(c, elf);
    }

    static Material TextureMaterial(string name, bool elf)
    {
        string path = null;
        if (elf && ResourceLoader.Exists(TexDir + name + "_Elf.png")) path = TexDir + name + "_Elf.png";
        else if (ResourceLoader.Exists(TexDir + name + ".png")) path = TexDir + name + ".png";
        if (path == null) return null;
        if (MatCache.TryGetValue(path, out var cached)) return cached;
        var m = new StandardMaterial3D
        {
            AlbedoTexture = ResourceLoader.Load<Texture2D>(path),
            Roughness = 0.85f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        };
        MatCache[path] = m;
        return m;
    }

    static readonly Color ElfSkin = new Color(0.93f, 0.76f, 0.62f);

    /// Başa (Head kemiği) iki sivri kulak. Ölçüler iskelet uzayında (Quaternius: Z yukarı, 1 birim = 1 m / 100).
    static void AddElfEars(Skeleton3D skel)
    {
        int head = skel.FindBone("Head");
        if (head < 0) return;
        var rest = skel.GetBoneGlobalRest(head);
        var att = new BoneAttachment3D { Name = "ElfKulak", BoneName = "Head" };
        skel.AddChild(att);
        var mat = new StandardMaterial3D { AlbedoColor = ElfSkin, Roughness = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var mesh = EarMesh();
        foreach (int side in new[] { -1, 1 })
        {
            // Kök: başın yanı, göz hizasının biraz üstü. Uç: dışa, yukarı ve biraz geriye.
            var root = new Vector3(side * 0.0033f, 0.0003f, 0.0236f);
            var dir = new Vector3(side * 0.85f, 0.45f, 0.95f).Normalized();
            var up = new Vector3(0, -1f, 0); // kulağın yassı yüzü öne baksın
            var x = dir.Cross(up).Normalized();
            var z = x.Cross(dir).Normalized();
            var basis = new Basis(x, dir, z);
            var skelXf = new Transform3D(basis, root);
            att.AddChild(new MeshInstance3D
            {
                Name = side < 0 ? "Sol" : "Sag",
                Mesh = mesh,
                MaterialOverride = mat,
                Transform = rest.AffineInverse() * skelXf,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    static Mesh _earMesh;

    /// Yaprak biçimli, uzun ve sivri kulak (Y ekseni boyunca, kökü 0'da).
    static Mesh EarMesh()
    {
        if (_earMesh != null) return _earMesh;
        const float L = 0.0037f, W = 0.0014f, T = 0.0003f;
        var pts = new[]
        {
            new Vector3(0, 0, 0),
            new Vector3(-W * 0.5f, L * 0.30f, 0),
            new Vector3(-W * 0.35f, L * 0.65f, 0),
            new Vector3(0, L, 0),
            new Vector3(W * 0.55f, L * 0.55f, 0),
            new Vector3(W * 0.45f, L * 0.18f, 0),
        };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var front = new Vector3(0, 0, T);
        var back = new Vector3(0, 0, -T * 0.3f);
        var center = new Vector3(0, L * 0.45f, 0);
        for (int i = 0; i < pts.Length; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % pts.Length];
            // Ön yüz (hafif kabarık), arka yüz.
            st.AddVertex(center + front); st.AddVertex(a); st.AddVertex(b);
            st.AddVertex(center + back); st.AddVertex(b); st.AddVertex(a);
        }
        st.GenerateNormals();
        _earMesh = st.Commit();
        return _earMesh;
    }

    // ------------------------------------------------------------ yer tutucu

    Node3D MakePlaceholder(CharacterClass cls)
    {
        var root = new Node3D { Name = "Model" };
        var mat = new StandardMaterial3D { AlbedoColor = GameTexts.ClassColor(cls), Roughness = 0.6f };
        root.AddChild(new MeshInstance3D
        {
            Name = "Govde",
            Mesh = new CapsuleMesh { Radius = 0.45f, Height = 2f, Material = mat },
            Position = new Vector3(0, 1f, 0),
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "Yon",
            Mesh = new BoxMesh { Size = new Vector3(0.25f, 0.15f, 0.3f), Material = new StandardMaterial3D { AlbedoColor = Colors.White } },
            Position = new Vector3(0, 1.5f, 0.45f),
        });
        return root;
    }

    // ------------------------------------------------------------ animasyon

    void SetupAnimations()
    {
        _anim = FindNode<AnimationPlayer>(Model);
        if (_anim == null) return;
        SeyrekKlip.Ekle(_anim, this);

        // Elf çevik (Ranger gövdesi) hançer animasyonlarını Rogue'dan alır: aynı iskelet.
        if (_builtIn && Class == CharacterClass.ClassRogue && IsElf && !_anim.HasAnimationLibrary("ek"))
        {
            var rogue = LoadFirst(BaseDir + "Rogue");
            if (rogue != null)
            {
                var tmp = rogue.Instantiate();
                var ap = FindNode<AnimationPlayer>(tmp);
                if (ap != null)
                {
                    var lib = new AnimationLibrary();
                    foreach (var n in ap.GetAnimationList())
                    {
                        string s = Short(n);
                        if (s.Contains("dagger") || s.Contains("attacking_idle"))
                            lib.AddAnimation(n.ToString().Replace("|", "_"), (Animation)ap.GetAnimation(n).Duplicate());
                    }
                    _anim.AddAnimationLibrary("ek", lib);
                }
                tmp.Free();
            }
        }

        if (!_builtIn) LoadSkillClips();

        var all = new List<string>();
        foreach (var n in _anim.GetAnimationList())
            if (!n.StartsWith(SkillLib + "/")) all.Add(n); // skill klipleri olağan saldırı/büyü listesine karışmasın

        _idle = Pick(all, "idle_weapon") ?? Pick(all, "idle");
        _walk = Pick(all, "walk");
        _run = Pick(all, "run_weapon") ?? Pick(all, "run");
        _savasDur = Pick(all, "idle_combat");
        _death = Pick(all, "death") ?? Pick(all, "defeat");
        _hit = Pick(all, "recievehit") ?? Pick(all, "receivehit") ?? Pick(all, "hit");

        foreach (var key in AttackNames(Class))
        {
            var a = Pick(all, key);
            if (a != null && !_attacks.Contains(a)) _attacks.Add(a);
        }
        foreach (var n in all)
        {
            string s = Short(n);
            if (_attacks.Count == 0 && (s.Contains("attack") || s.Contains("punch")) && !s.Contains("idle")) _attacks.Add(n);
            if (s.Contains("spell")) _spells.Add(n);
        }
        if (_spells.Count == 0) _spells.AddRange(_attacks);

        foreach (var n in new[] { _idle, _walk, _run, _savasDur })
            if (n != null) _anim.GetAnimation(n).LoopMode = Animation.LoopModeEnum.Linear;
        foreach (var n in new[] { _death, _hit })
            if (n != null) _anim.GetAnimation(n).LoopMode = Animation.LoopModeEnum.None;
        foreach (var n in _attacks) _anim.GetAnimation(n).LoopMode = Animation.LoopModeEnum.None;
        foreach (var n in _spells) _anim.GetAnimation(n).LoopMode = Animation.LoopModeEnum.None;
        _durus0 = (_idle, _walk, _run, _death, _hit, AnimWalkSpeed, AnimRunSpeed);
        YayDurusu();
        Play(_idle);
    }

    // ------------------------------------------------------------ yay duruşu (0.119.0)
    //
    // Yay tutan Çevik (Okçu yolu) Longbow paketinin klipleriyle durur, yürür, koşar, darbe alır ve ölür (skill/yay_dur,
    // yay_yuru, yay_kos, yay_darbe, yay_olum; mixamo/cevik/). Yürüme ve koşma karakterin kendi adımıdır, yalnız sol kol yayı
    // yanda tutar (tools/meshy/mixamo_klip.py → YAY_KENDI). Hançere geçince karakterin kendi klipleri döner.

    (string idle, string walk, string run, string death, string hit, float walkHiz, float runHiz) _durus0;

    void YayDurusu()
    {
        if (_anim == null || _durus0.idle == null && _durus0.walk == null) return;
        bool yay = Class == CharacterClass.ClassRogue && YayTutuyor && HasSkillClip("yay_dur");
        string K(string klip, string eski) => yay && HasSkillClip(klip) ? SkillLib + "/" + klip : eski;
        _idle = K("yay_dur", _durus0.idle);
        _walk = K("yay_yuru", _durus0.walk);
        _run = K("yay_kos", _durus0.run);
        _death = K("yay_olum", _durus0.death);
        _hit = K("yay_darbe", _durus0.hit);
        AnimWalkSpeed = yay && ClipStride(_skillKey, "yay_yuru") is float w ? w : _durus0.walkHiz;
        AnimRunSpeed = yay && ClipStride(_skillKey, "yay_kos") is float r ? r : _durus0.runHiz;
        foreach (var n in new[] { _idle, _walk, _run })
            if (n != null) _anim.GetAnimation(n).LoopMode = Animation.LoopModeEnum.Linear;
        if (_dead || Now < _actionUntil) return;
        _current = null; // sonraki karede yeni bekleme/yürüme klibi başlar
    }

    // ------------------------------------------------------------ skill klipleri (Mixamo, 0.82.0)
    //
    // Animasyonlar/<sınıf>_<ırk>.glb: tools/meshy/mixamo_klip.py'nin bu karakterin iskeletine aktardığı Mixamo klipleri
    // (yalnız iskelet + klipler). "skill" adında ek kütüphane olarak yüklenir; yetenekler.yaml → anim: klip adı.
    // Klip izleri karakterin Skeleton3D'sine kemik adıyla yeniden bağlanır. Animasyonlar/vurus.json: klip başına süre ve
    // vuruş anı (PlaySkill klibi bu ana göre başlatır ve hızlandırır).

    public const string SkillLib = "skill";
    const string AnimDir = "res://Animasyonlar/";
    static Dictionary<string, Dictionary<string, (float sure, float vurus)>> _vurus;
    static readonly Dictionary<string, float> _adim = new Dictionary<string, float>(); // "sinif/klip/irk" → m/sn
    static readonly Dictionary<string, AnimationLibrary> _skillLibs = new Dictionary<string, AnimationLibrary>();
    string _skillKey;
    string _lastClip;
    double _lastClipAt = -10;

    void LoadSkillClips()
    {
        if (_anim.HasAnimationLibrary(SkillLib)) return;
        string key = ClassFile(Class) + "_" + RaceFile(Race);
        var skel = FindNode<Skeleton3D>(Model);
        var root = _anim.GetNodeOrNull(_anim.RootNode);
        if (skel == null || root == null) return;
        string sp = root.GetPathTo(skel).ToString();
        // Aynı sınıf/ırkın bütün karakterleri aynı kütüphaneyi paylaşır (iskelet yolu aynı modelde aynıdır).
        string cacheKey = key + "|" + sp;
        if (!_skillLibs.TryGetValue(cacheKey, out var lib))
        {
            lib = null;
            string path = AnimDir + key + ".glb";
            if (ResourceLoader.Exists(path) && ResourceLoader.Load<PackedScene>(path) is PackedScene ps)
            {
                var tmp = ps.Instantiate();
                var ap = FindNode<AnimationPlayer>(tmp);
                if (ap != null)
                {
                    lib = new AnimationLibrary();
                    foreach (var n in ap.GetAnimationList())
                    {
                        var a = (Animation)ap.GetAnimation(n).Duplicate();
                        for (int t = a.GetTrackCount() - 1; t >= 0; t--)
                        {
                            var tp = a.TrackGetPath(t);
                            string bone = tp.GetSubNameCount() > 0 ? tp.GetSubName(0) : tp.GetName(tp.GetNameCount() - 1);
                            if (skel.FindBone(bone) < 0) { a.RemoveTrack(t); continue; }
                            a.TrackSetPath(t, new NodePath(sp + ":" + bone));
                        }
                        a.LoopMode = Animation.LoopModeEnum.None;
                        lib.AddAnimation(Short(n), a);
                    }
                }
                tmp.Free();
            }
            _skillLibs[cacheKey] = lib;
        }
        if (lib != null)
        {
            _anim.AddAnimationLibrary(SkillLib, lib);
            _skillKey = key;
        }
    }

    static (float sure, float vurus)? ClipTiming(string key, string clip)
    {
        if (_vurus == null)
        {
            _vurus = new Dictionary<string, Dictionary<string, (float, float)>>();
            using var f = FileAccess.Open(AnimDir + "vurus.json", FileAccess.ModeFlags.Read);
            if (f != null && Json.ParseString(f.GetAsText()).AsGodotDictionary() is var root)
                foreach (var (sinif, v) in root)
                {
                    var d = new Dictionary<string, (float, float)>();
                    foreach (var (ad, t) in v.AsGodotDictionary())
                    {
                        var td = t.AsGodotDictionary();
                        d[ad.AsString()] = ((float)td["sure"].AsDouble(), (float)td["vurus"].AsDouble());
                        if (td.TryGetValue("adim", out var adim))
                            foreach (var (irk, hiz) in adim.AsGodotDictionary())
                                _adim[sinif.AsString() + "/" + ad.AsString() + "/" + irk.AsString()] = (float)hiz.AsDouble();
                        if (td.TryGetValue("kalan", out var kalan))
                            foreach (var (irk, yol) in kalan.AsGodotDictionary())
                                _kalan[sinif.AsString() + "/" + ad.AsString() + "/" + irk.AsString()] = yol.AsFloat32Array();
                    }
                    _vurus[sinif.AsString()] = d;
                }
        }
        string sinifKey = key?.Split('_')[0];
        return sinifKey != null && _vurus.TryGetValue(sinifKey, out var dd) && dd.TryGetValue(clip, out var tt) ? tt : null;
    }

    /// İleri giden klibin (yürüme, koşma) doğal hızı, m/sn (vurus.json → adim; key: sinif_irk). Yoksa null.
    static float? ClipStride(string key, string clip)
    {
        if (key == null) return null;
        ClipTiming(key, clip); // vurus.json'u yükler
        return _adim.TryGetValue(AdimAnahtari(key, clip), out var h) ? h : null;
    }

    /// "savasci_insan", "kos" → "savasci/kos/insan" (_adim ve _kalan anahtarı).
    static string AdimAnahtari(string key, string clip) => key?.Split('_') is { Length: 2 } p ? p[0] + "/" + clip + "/" + p[1] : "";

    /// Bu karakterde oynatılabilen skill klibi mi (Animasyonlar/<sınıf>_<ırk>.glb'de var mı).
    public bool HasSkillClip(string clip) =>
        _anim != null && !string.IsNullOrEmpty(clip) && _anim.HasAnimation(SkillLib + "/" + clip);

    /// Skill kullanıldığında: skill'in klibi varsa (yetenekler.yaml → anim) o, yayla normal saldırıda yay_atis,
    /// yoksa bugünkü saldırı/büyü animasyonu. Kendi karakterimizde tuşa basınca (PlayerCombat), diğer oyuncularda
    /// sunucunun "skill başladı" haberiyle (WorldUpdate.casts) başlar; vuruş olayı da çağırır (eski sunucu, normal saldırı).
    /// yeniKullanim: tuşa basış ya da "skill başladı" haberi (her kullanımda bir kez); combo'da önceki klip bitmeden gelir.
    public void PlaySkill(string skillId, bool yeniKullanim = false)
    {
        if (_dead) return;
        HareketSkill(skillId);
        string clip = null;
        // Normal saldırı oynayan skill animasyonunu kesmez (animasyon kilidi; yalnız hasar yazısı çıkar).
        if (string.IsNullOrEmpty(skillId) && Now < _skillUntil) return;
        var sk = string.IsNullOrEmpty(skillId) ? null : GameDB.Skill(skillId);
        if (sk != null) clip = DuelloKlibi(sk.Id, Class, GameDB.IsBow(GameDB.Item(_weaponId))) ?? sk.Anim;
        else if (Class == CharacterClass.ClassRogue && GameDB.IsBow(GameDB.Item(_weaponId))) clip = "yay_atis";
        if (!string.IsNullOrEmpty(skillId)) _skillUntil = Now + GameDB.GlobalCooldown;
        if (!HasSkillClip(clip))
        {
            // Klibi olmayan skill aynı kullanımda birden çok kez istenir (tuşa basış, sunucunun "skill başladı" haberi,
            // vuruş): olağan animasyon yeniden başlamasın.
            if ((skillId ?? "") == _lastSkill && Now < _actionUntil - 0.05) return;
            // Klipsiz güçlendirme (Kalkan Duruşu) saldırı savuruşu oynatmasın: efekti yeter.
            if (sk != null && sk.Kind == "guclendirme") return;
            _lastSkill = skillId ?? "";
            PlayAttack(!string.IsNullOrEmpty(skillId));
            return;
        }
        // Aynı skill bir kullanımda birden çok kez istenir (tuşa basış, "skill başladı" haberi, her vuruş: alan büyüsü,
        // çoklu ok): klip bitmeden baştan başlatma. Yeni kullanım (en az 0,5 sn sonra gelir) baştan başlatır.
        if (clip == _lastClip && Now < _actionUntil - 0.05 && !(yeniKullanim && Now - _lastClipAt > 0.5)) return;
        _lastSkill = skillId ?? "";
        PlayClip(clip);
    }

    /// Combo: vuruştan sonra atılan adım skill klibinin kalanını keser.
    public void KomboKes()
    {
        if (_dead) return;
        _skillUntil = 0;
        _lastClip = _lastSkill = null;
        _actionUntil = System.Math.Min(_actionUntil, Now);
    }

    string _lastSkill;
    double _vurusAni;

    /// Bu skill'in (boş: normal saldırı) oynayan klibinde vuruşun geleceği an (Now saati); vuruş geçtiyse ya da
    /// oynayan klip bu skill'in değilse 0. Hasar yazısı ve isabet efekti bu ana ertelenir (WorldView.ShowCombat).
    public double VurusAni(string skillId) =>
        (skillId ?? "") == _lastSkill && _vurusAni > Now ? _vurusAni : 0;

    /// Şu anki saat (VurusAni ile aynı saat).
    public static double Saat => Now;

    /// Hazırlığı görülmesi gereken klipler: vuruştan önce gösterilen süre (sn) ve en düşük hız. Yer Sarsıntısı'nda
    /// sıçrayış, Kahraman Vuruşu'nda silahın kalkışı. 0,6 sn'yi (WorldView.VurusBekle) geçmesin.
    static readonly Dictionary<string, (float once, float hiz)> Hazirlanis = new()
    {
        ["yer_sarsintisi"] = (0.5f, 1.7f), ["kahraman_vurusu"] = (0.45f, 1.6f), ["olum"] = (0.42f, 1.8f),
        ["yarma"] = (0.34f, 1.3f), ["meteor"] = (0.36f, 1.5f), ["alan"] = (0.36f, 1.5f), ["toplu"] = (0.36f, 1.5f),
    };

    /// Skill klibini vuruş anı olayın geldiği ana denk gelecek şekilde oynatır: klip animasyon kilidinden (ortak
    /// bekleme, 1 sn) uzunsa vuruştan biraz önceden başlar ve kalanı kilide sığacak kadar (en çok 3 kat) hızlanır;
    /// böylece sonraki skill basıldığında önceki klip bitmiş olur. Yalnız görsel.
    public void PlayClip(string clip)
    {
        string name = SkillLib + "/" + clip;
        if (_anim == null || !_anim.HasAnimation(name)) return;
        float len = (float)_anim.GetAnimation(name).Length;
        float impact = DegmeAni(clip, _anim.GetAnimation(name), ClipTiming(_skillKey, clip)?.vurus ?? 0f);
        float gcd = GameDB.GlobalCooldown;
        float start = 0f, speed = 1f;
        if (len > gcd)
        {
            // Vuruştan once sn (gerçek zaman) önce başlar; vuruştan sonrası kilidin kalanına sığacak kadar hızlanır.
            var (once, enAz) = Hazirlanis.TryGetValue(clip, out var h) ? h : (0.24f, 1f);
            speed = Mathf.Clamp((len - impact) / (gcd - once), enAz, MaxClipSpeed);
            start = Mathf.Max(0f, impact - once * speed);
        }
        Eylem(name, start, speed, 0.08);
        _vurusAni = impact > start ? Now + (impact - start) / speed : 0;
        _lastClip = clip;
        _lastClipAt = Now;
    }

    /// Geliştirici aracı (--skill-animasyon): klibi baştan, hızlandırmadan oynatır; süresini döndürür.
    public float DevPlayClipRaw(string clip, float at = 0f)
    {
        string name = SkillLib + "/" + clip;
        if (_anim == null || !_anim.HasAnimation(name)) return 0f;
        _current = name;
        _anim.Play(name, 0);
        _anim.Seek(at, true);
        _anim.SpeedScale = 0f; // donmuş kare
        _actionUntil = Now + 3600;
        return (float)_anim.GetAnimation(name).Length;
    }

    /// Geliştirme: koşu klibinin donmuş bir karesi.
    public void DevKos(float at)
    {
        if (_anim == null || _run == null) return;
        _current = _run;
        _anim.Play(_run, 0);
        _anim.Seek(at, true);
        _anim.SpeedScale = 0f;
        _actionUntil = Now + 3600;
    }

    public static (float sure, float vurus)? DevClipTiming(string sinifIrk, string clip) => ClipTiming(sinifIrk, clip);

    public IEnumerable<string> SkillClips()
    {
        if (_anim == null || !_anim.HasAnimationLibrary(SkillLib)) yield break;
        foreach (var n in _anim.GetAnimationLibrary(SkillLib).GetAnimationList()) yield return n;
    }

    static string[] AttackNames(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.ClassWarrior: return new[] { "sword_attack", "sword_attackfast", "sword_attack3" };
            case CharacterClass.ClassRogue: return new[] { "dagger_attack", "dagger_attack2", "dagger_attack3" };
            case CharacterClass.ClassMage:
            case CharacterClass.ClassPriest: return new[] { "staff_attack" };
            default: return new[] { "attack", "punch" };
        }
    }

    /// "CharacterArmature|Sword_Attack" → "sword_attack"
    static string Short(string n)
    {
        string s = n.ToLowerInvariant();
        int i = Mathf.Max(s.LastIndexOf('|'), s.LastIndexOf('/'));
        if (i >= 0) s = s.Substring(i + 1);
        if (s.StartsWith("characterarmature_")) s = s.Substring("characterarmature_".Length);
        return s;
    }

    /// Önce tam ad eşleşmesi (kısa adla), yoksa adında key geçen ilk animasyon.
    static string Pick(List<string> all, string key)
    {
        foreach (var n in all)
            if (Short(n) == key) return n;
        foreach (var n in all)
            if (Short(n).Contains(key)) return n;
        return null;
    }

    /// Baş kemiğinin dünyadaki yeri (yoksa null).
    public Vector3? BasKemigi()
    {
        if (Model == null || FindNode<Skeleton3D>(Model) is not { } sk) return null;
        int b = sk.FindBone("Head");
        return b < 0 ? null : (sk.GlobalTransform * sk.GetBoneGlobalPose(b)).Origin;
    }

    static T FindNode<T>(Node n) where T : Node
    {
        if (n is T t) return t;
        foreach (var c in n.GetChildren())
        {
            var r = FindNode<T>(c);
            if (r != null) return r;
        }
        return null;
    }

    static Node FindNamed(Node n, string name)
    {
        if (n.Name == name && n is BoneAttachment3D) return n;
        foreach (var c in n.GetChildren())
        {
            var r = FindNamed(c, name);
            if (r != null) return r;
        }
        return null;
    }

    void Play(string name, double blend = 0.2)
    {
        if (_anim == null || name == null || name == _current) return;
        _current = name;
        _anim.Play(name, blend);
    }

    void PlayOnce(string name, double blend = 0.1)
    {
        if (_anim == null || name == null) return;
        JestBitir();
        _current = name;
        _eylem = null;
        _anim.Play(name, blend);
        _anim.Seek(0, true);
        _anim.SpeedScale = 1f;
        _actionUntil = Now + _anim.GetAnimation(name).Length;
    }

    // ------------------------------------------------------------ dövüş olayları

    /// Normal saldırı (skill = false) ya da skill/büyü (skill = true) animasyonu.
    public void PlayAttack(bool skill)
    {
        if (_dead) return;
        var list = skill ? _spells : OlaganSaldirilar();
        if (list.Count == 0) return;
        SaldiriOynat(list[_attackIndex++ % list.Count]);
    }

    readonly List<string> _olagan = new();

    /// Olağan saldırıda sırayla oynanan klipler. Büyücü ve Sağlıkçı'nın modelinde tek saldırı var, hep aynı hareketi
    /// yapıyorlardı: yanına eldeki silaha uyan skill klipleri katılır (Güç topuzuyla Sağlıkçı topuz savurur).
    List<string> OlaganSaldirilar()
    {
        string[] ek = Class switch
        {
            CharacterClass.ClassMage => new[] { "tek_el" },
            CharacterClass.ClassPriest when GameDB.Item(_weaponId)?.ReqStat == "guc" => new[] { "savurma", "darbe" },
            CharacterClass.ClassPriest => new[] { "saldiri_buyu" },
            _ => null,
        };
        if (ek == null) return _attacks;
        _olagan.Clear();
        _olagan.AddRange(_attacks);
        foreach (var k in ek) if (HasSkillClip(k)) _olagan.Add(SkillLib + "/" + k);
        return _olagan;
    }

    /// Hasar alınca kısa sarsılma (saldırı oynarken kesmez).
    public void PlayHit()
    {
        if (_dead || _hit == null || Now < _actionUntil) return;
        if (_mount != null) return;   // klip kalçayı 40 cm yana kaydırır, binici eyerden çıkar; binekte yalnız gövde savrulur (Sars)
        if (_speed > 0.2f) return;
        PlayOnce(_hit);
    }

    public void SetDead(bool dead)
    {
        if (dead == _dead) return;
        _dead = dead;
        if (dead) PlayDeath(false);
        else
        {
            _actionUntil = 0;
            _current = null;
            if (_anim == null && Model != null) Model.RotationDegrees = Vector3.Zero;
            Play(_idle);
        }
    }

    void PlayDeath(bool instant)
    {
        JestBitir();
        _eylem = null;
        _ustte = false;
        _ust?.Bitir();
        if (_anim == null || _death == null)
        {
            // Animasyonsuz modelde yere yatır.
            if (Model != null) Model.RotationDegrees = new Vector3(-90, 0, 0);
            return;
        }
        _current = _death;
        var a = _anim.GetAnimation(_death);
        // Klibin başındaki kıpırtısız bölüm atlanır, yıkılma hızlandırılır: ölüm vuruşa anında karşılık verir.
        _anim.SpeedScale = _death.EndsWith("yay_olum") ? OlumHizi * 1.6f : OlumHizi;   // yaylı ölüm 3 sn: bir saniye ayakta sendelerdi
        _anim.Play(_death, instant ? 0 : 0.12);
        _anim.Seek(instant ? a.Length : Kipirdama(a), true);
    }

    const float OlumHizi = 1.45f;
    static readonly Dictionary<ulong, float> _kipirdama = new();

    /// Klipte gövdenin ilk belirgin hareketinden (kalça ya da bel 5° döner) hemen önceki an (sn).
    static float Kipirdama(Animation a)
    {
        ulong id = a.GetInstanceId();
        if (_kipirdama.TryGetValue(id, out float v)) return v;
        float en = (float)a.Length * 0.4f;
        for (int t = 0; t < a.GetTrackCount(); t++)
        {
            if (a.TrackGetType(t) != Animation.TrackType.Rotation3D || a.TrackGetPath(t) is not { } y || y.GetSubNameCount() == 0
                || y.GetSubName(0).ToString() is not ("Hips" or "Spine" or "Spine01" or "Spine02")) continue;
            var ilk = a.RotationTrackInterpolate(t, 0).Normalized();
            for (float s = 0f; s < en; s += 1f / 30f)
                if (ilk.AngleTo(a.RotationTrackInterpolate(t, s).Normalized()) > 0.09f) { en = s; break; }
        }
        return _kipirdama[id] = Mathf.Max(0f, en - 0.05f);
    }

    public override void _Process(double delta)
    {
        BekleyenGiyim();
        float dt = (float)delta;
        if (dt <= 0) return;
        var p = GercekYer;
        var d = p - _lastPos;
        d.Y = 0;
        _lastPos = p;
        float instant = d.Length() / dt;
        var sicrama = d;
        if (instant > 30f) { instant = 0; d = Vector3.Zero; _yuruyus?.Sifirla(); KosuSifirla(); AtilmaBasla(sicrama); } // ışınlanma/düzeltme/atılma
        AtilmaGuncelle(dt);
        _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-dt / GeriSuresi));   // görünen gövdenin hızı (Kosu.cs)
        if (_anim != null) KosuGuncelle(d, instant, dt);

        YuruyusGuncelle(dt);
        if (_mount != null)
        {
            _mount.Drive(_speed, Now < _actionUntil, dt);
            if (_anim != null && !_dead && Now >= _actionUntil)
            {
                Play(_idle, 0.25); // binekteyken üst gövde bekleme oynar, bacaklar eyerde (RidePose)
                _anim.SpeedScale = 1f;
            }
            return;
        }
        if (_anim == null || _dead) return;
        if (JestSuruyor(_speed >= 0.2f)) return;
        bool moving = _speed >= 0.2f && (!Durdu || _current == _walk);
        if (EylemSuruyor(_speed >= 0.2f && !Durdu)) return; // saldırı/vurulma bitene kadar dokunma

        // Yürüme/koşu geçişi: iki doğal hızın ortası, titremesin diye küçük bir boşlukla.
        float runAt = (AnimWalkSpeed + AnimRunSpeed) * 0.5f;
        float hiz = DevEskiKosu ? _speed : Mathf.Max(_speed, _anlik);   // kalkışta yürümeye uğramadan koşar
        bool run = _run != null && (_current == _run ? hiz > runAt * 0.85f : hiz > runAt);
        if (!moving)
        {
            if (DurusOynat()) return;
            Play(BeklemeKlibi, 0.3);
        }
        else AdimKlibi(run ? _run : _walk ?? _run);
        // Animasyon hızını gerçek hıza uydur: ayak yerde kaymasın.
        if (_current == _walk) _anim.SpeedScale = Mathf.Clamp(_speed / AnimWalkSpeed, 0.5f, 2.2f);
        else if (_current == _run) _anim.SpeedScale = Mathf.Clamp(_speed / AnimRunSpeed, 0.45f, 1.5f);
        else _anim.SpeedScale = 1f;
    }

    // ------------------------------------------------------------ yürüyüş (AyakZemin)

    const float YuruyusMesafe = 30f;     // bundan uzaktaki karakterde ayak ve gövde katmanı çalışmaz (m)
    double _yuruyusBak;

    /// Ayak ve dönüş katmanı (AyakZemin) kimde çalışır. Varsayılan kapalı: envanter vitrini, tezgâhtaki satıcı.
    public enum YuruyusTuru { Yok, Kendi, Baskasi }
    public YuruyusTuru Yuruyus = YuruyusTuru.Yok;
    static int _yuruyen;                 // katmanı açık olan başka oyuncular
    bool _yuruyenSayildi;

    public override void _ExitTree()
    {
        _tasiyan = null;
        if (_yuruyenSayildi) _yuruyen--;
        _yuruyenSayildi = false;
    }

    void YuruyusAc(bool ac)
    {
        if (ac && !_yuruyus.Active) _yuruyus.Sifirla();
        _yuruyus.Active = ac;
        if (!ac) _golge?.AyakYok();
        bool say = ac && Yuruyus == YuruyusTuru.Baskasi;
        if (say != _yuruyenSayildi) _yuruyen += say ? 1 : -1;
        _yuruyenSayildi = say;
    }

    void YuruyusGuncelle(float dt)
    {
        _golge?.Yaricap(_mount != null ? 1.25f : _dead ? 0.95f : GolgeYaricap);
        if (_yuruyus == null) return;
        _yuruyusBak -= dt;
        if (_yuruyusBak <= 0)
        {
            _yuruyusBak = 0.3;
            bool ac = _mount == null && Yuruyus != YuruyusTuru.Yok;
            if (ac && Yuruyus == YuruyusTuru.Baskasi)
            {
                // Kalabalıkta yalnız sınırlı sayıda oyuncu (grafik kademesine göre); kendi karakterimiz hep.
                var cam = GetViewport()?.GetCamera3D();
                ac = (cam == null || cam.GlobalPosition.DistanceSquaredTo(GlobalPosition) < YuruyusMesafe * YuruyusMesafe)
                    && _yuruyen - (_yuruyenSayildi ? 1 : 0) < GraphicsQuality.P.YuruyusKatmani;
            }
            YuruyusAc(ac);
        }
        else if (_mount != null && _yuruyus.Active) YuruyusAc(false);
        _yuruyus.Hiz = _speed;
        _yuruyus.Olu = _dead;
        _yuruyus.Eylemde = Now < _actionUntil || _jest != null;
    }

    /// Yürüme ↔ koşu geçişinde adım evresi korunur: aynı ayak önde kalır, ayaklar birbirine karışmaz.
    void AdimKlibi(string ad)
    {
        if (_anim == null || ad == null || ad == _current) return;
        double evre = 0;
        bool adimda = false;
        if ((_current == _walk || _current == _run) && _current != null && _anim.CurrentAnimation == _current)
        {
            var eski = _anim.GetAnimation(_current);
            evre = _anim.CurrentAnimationPosition / eski.Length - SolAdim(eski);
            adimda = true;
        }
        if (!adimda && ad == _run) KalkisBasla();
        Play(ad, adimda ? 0.25 : 0.18);
        var yeni = _anim.GetAnimation(ad);
        // Duruştan kalkışta da sol adımın başından: ilk adım hep tam atılır.
        _anim.Seek(Mathf.PosMod(SolAdim(yeni) + (adimda ? evre : -0.25), 1.0) * yeni.Length, true);
    }

    static readonly Dictionary<ulong, float> _solAdim = new();

    /// Klipte sol uyluğun en önde olduğu an (0..1).
    float SolAdim(Animation a)
    {
        ulong id = a.GetInstanceId();
        if (_solAdim.TryGetValue(id, out float v)) return v;
        var sk = FindNode<Skeleton3D>(Model);
        int ust = sk?.FindBone("LeftUpLeg") ?? -1, iz = -1, kalca = sk?.FindBone("Hips") ?? -1, kIz = -1;
        for (int t = 0; t < a.GetTrackCount(); t++)
        {
            if (a.TrackGetType(t) != Animation.TrackType.Rotation3D || a.TrackGetPath(t) is not { } y || y.GetSubNameCount() == 0) continue;
            int b = sk?.FindBone(y.GetSubName(0)) ?? -1;
            if (b >= 0 && b == ust) iz = t;
            if (b >= 0 && b == kalca) kIz = t;
        }
        float en = float.MinValue, an = 0f;
        if (iz >= 0)
            for (int i = 0; i < 32; i++)
            {
                double t = a.Length * i / 32.0;
                var q = a.RotationTrackInterpolate(iz, t);
                if (kIz >= 0) q = a.RotationTrackInterpolate(kIz, t) * q;
                float z = (q.Normalized() * Vector3.Up).Z;   // kemik +Y boyunca uzanır; karakter +Z'ye bakar
                if (z > en) { en = z; an = i / 32f; }
            }
        return _solAdim[id] = an;
    }
}
