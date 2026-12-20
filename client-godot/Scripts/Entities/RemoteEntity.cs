// Sunucudaki bir varlığın (başka oyuncu, NPC, canavar, sandık) sahnedeki temsili. Sunucu saniyede
// 10 konum gönderir; aradaki karelerde akıcı görünmesi için hedef konuma yumuşakça kayar.
//
// Yön (yaw) kuralı: derece, 0 = +Z, 90 = +X (yön = (sin yaw, cos yaw)). Modeller +Z'ye bakar.

using Godot;
using Mmo.Net.Proto;

public enum EntityKind { Player = 1, Npc = 2, Monster = 3, Chest = 4, Stall = 5 }

public partial class RemoteEntity : Node3D
{
    public uint EntityId { get; private set; }
    public EntityKind Kind { get; private set; }
    public string DisplayName { get; private set; }
    public string TypeId { get; private set; }
    public CharacterClass Class { get; private set; }
    public Faction Faction { get; private set; }
    public int Level { get; private set; }
    public bool Moving { get; private set; }
    public int Hp { get; private set; }
    public int MaxHp { get; private set; }
    public bool Dead { get; private set; }
    public uint OwnerId { get; private set; }
    /// Üstündeki etkiler ve bitiş zamanları (başın üstünde ve hedef çerçevesinde kalan süre).
    public Google.Protobuf.Collections.RepeatedField<string> Effects { get; private set; }
    public readonly EtkiSureleri Sureler = new();
    PvpIsaret _pvp;
    /// Pazar tezgâhının tabelası.
    public string Title { get; private set; } = "";
    /// Oyuncunun klanının adı (klansızsa boş).
    public string Clan { get; private set; } = "";

    public CharacterView View { get; private set; }
    public NameTag Tag { get; private set; }
    /// Kafa üstü yüksekliği (yazılar ve can çubuğu için).
    public float TopHeight { get; private set; } = 2.3f;
    /// Gövde yarıçapı: menzil hesabında eklenir (büyük canavara uzaktan vurulur).
    public float Radius { get; private set; } = 0.5f;

    MonsterView _monster;
    /// Canavarsa görünüşü (saldırı/darbe hareketi için).
    public MonsterView Monster => _monster;
    ChestView _chest;
    GateView _gate;
    FlagView _flag;
    JungleGateView _jgate;
    NpcView _npc;
    StallView _stall;
    HpBar _hp;
    SelectionRing _ring;
    CompanionView _companion;
    string _companionId = "";

    Vector3 _target;
    float _targetYaw;

    public override void _EnterTree()
    {
        if (Tag != null) return;
        Tag = new NameTag { Name = "Tag" };
        AddChild(Tag);
        // Ekran dışındaki varlığın animasyonu (iskelet, yürüme sallantısı, bayrak/sandık hareketi) durur;
        // ekrana girince kaldığı yerden sürer. Konum güncellemesi (bu düğüm) ve ad etiketi çalışmaya devam eder.
        _ekran = new VisibleOnScreenNotifier3D { Name = "Ekran" };
        _ekran.ScreenExited += () => GorunusIsle(false);
        _ekran.ScreenEntered += () => GorunusIsle(true);
        AddChild(_ekran);
    }

    VisibleOnScreenNotifier3D _ekran;
    bool _ekranDisi;

    /// Görünüş düğümlerinin (model, animasyon) kare işlemesini aç/kapat.
    void GorunusIsle(bool acik)
    {
        _ekranDisi = !acik;
        var mod = acik ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        foreach (Node n in new Node[] { View, _monster, _npc, _chest, _gate, _flag, _jgate, _stall, _companion })
            if (n != null && IsInstanceValid(n)) n.ProcessMode = mod;
    }

    /// Ekran algılama kutusu: gövdeyi ve başın üstünü kapsar (büyük canavarda geniş).
    void EkranKutusu()
    {
        if (_ekran == null) return;
        float r = Mathf.Max(1f, Radius * 2f);
        _ekran.Aabb = new Aabb(new Vector3(-r, -0.5f, -r), new Vector3(2 * r, TopHeight + 1f, 2 * r));
        if (_ekranDisi) GorunusIsle(false); // sonradan eklenen görünüş düğümü de dursun
    }

    Color _adRengi = Colors.White;
    bool _oyuncu;

    /// Parti değişince adın rengi: parti üyesi sarı, değilse ırk rengi (WorldView çağırır).
    public void PartiGuncelle()
    {
        if (_oyuncu && Tag != null) Tag.Set(DisplayName, Irk.PartideMi(EntityId) ? Irk.PartiAdi : _adRengi);
    }

    /// myFaction: kendi ırkımız (Faction = ırk: İnsan / Elf). Düşman ırkın isimleri kırmızı görünür.
    public void Init(EntityInfo info, Faction myFaction, uint myId)
    {
        EntityId = info.EntityId;
        Kind = (EntityKind)info.Kind;
        DisplayName = info.Name;
        TypeId = info.TypeId;
        Class = info.Class;
        Faction = info.Faction;
        Level = info.Level;
        OwnerId = info.OwnerId;
        Title = info.Title;
        Clan = info.Clan ?? "";
        Name = $"{Kind}_{info.EntityId}";
        _target = Ground(info.Position.X, info.Position.Z);
        _targetYaw = Mathf.DegToRad(info.Yaw);
        Moving = info.Moving;
        Position = _target;
        Rotation = new Vector3(0, _targetYaw, 0);
        SetProcess(true); // arazi henüz hazır değilse yüksekliği sonra düzelir

        switch (Kind)
        {
            case EntityKind.Monster:
            {
                var def = GameDB.Monster(info.TypeId);
                _monster ??= Add(new MonsterView { Name = "Canavar" });
                _monster.Setup(def);
                TopHeight = _monster.Height + 0.4f;
                Radius = 0.5f * (def?.Scale > 0 ? def.Scale : 1f);
                bool boss = def?.Boss ?? false;
                // Yalnız adı, küçük yazıyla; can çubuğu yok: tıklayınca üstteki hedef çerçevesinde canı ve seviyesi
                // görünür (Yavuz, 20.12.2026).
                Tag.Set(info.Name, boss ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.85f, 0.6f));
                Tag.SetFontSize(NameTag.KucukAd);
                break;
            }
            case EntityKind.Npc when info.TypeId == GateView.TypeId:
                _gate ??= Add(new GateView { Name = "Gecit" });
                TopHeight = _gate.Height + 0.4f;
                Tag.Set(info.Name, new Color(0.55f, 0.8f, 1f));
                break;
            case EntityKind.Npc when info.TypeId == FlagView.TypeId: // Sınır Savaşı bayrağı; faction = tutan ırk
                if (_flag == null)
                {
                    _flag = Add(new FlagView { Name = "Bayrak" });
                }
                _flag.SetOwner(info.Faction);
                TopHeight = FlagView.Height + 0.4f;
                Tag.Set(info.Name, new Color(1f, 0.75f, 0.4f));
                Tag.SetTitle("Sınır Savaşı Bayrağı");
                break;
            case EntityKind.Npc when info.TypeId == JungleGateView.TypeId: // Jungle: aşamalar arasındaki kapı
                if (_jgate == null)
                {
                    _jgate = new JungleGateView { Name = "JungleKapi" };
                    _jgate.Setup(info.Hp);
                    AddChild(_jgate);
                }
                TopHeight = JungleGateView.Height + 0.6f;
                Tag.Set(info.Name, new Color(0.55f, 1f, 0.5f));
                Tag.SetTitle("Aşamanın yaratıklarını kes, kapı açılsın");
                break;
            case EntityKind.Npc when info.TypeId == "hazine": // etkinlik: üstüne yürüyünce toplanan hazine sandığı
                _chest ??= Add(new ChestView { Name = "Hazine" });
                _chest.Setup(true, true);
                TopHeight = 1.0f;
                Tag.Set(info.Name, new Color(1f, 0.85f, 0.3f));
                break;
            case EntityKind.Npc:
                _npc ??= Add(new NpcView { Name = "Npc" });
                _npc.Setup(info.TypeId);
                TopHeight = _npc.Height;
                Tag.Set(info.Name, new Color(1f, 0.85f, 0.3f));
                Tag.SetTitle(NpcView.Title(info.TypeId));
                break;
            case EntityKind.Stall:
                // Pazar tezgâhı: adı satıcının adı, hp ilan sayısı, title tabelası.
                _stall ??= Add(new StallView { Name = "Tezgah" });
                _stall.Setup(info.Name, info.Class, info.Title, info.Hp, info.Faction);
                _stall.SetWares(info.StallWares, info.Name, info.Title);
                TopHeight = _stall.Height;
                // Üstünde yazı yok (Yavuz, 17.12.2026): tabela Pazar sohbetinde koordinatıyla duyurulur.
                Tag.Set("", new Color(0.45f, 0.9f, 0.85f));
                Tag.SetTitle("");
                Radius = 1.4f;
                break;
            case EntityKind.Chest:
                _chest ??= Add(new ChestView { Name = "Sandik" });
                bool mine = info.OwnerId == myId;
                _chest.Setup(mine, info.TypeId == "nadir_sandik");
                TopHeight = 1.0f;
                Tag.Set(mine ? "Sandığın" : "", new Color(0.6f, 1f, 0.6f));
                break;
            default:
            {
                View ??= Add(new CharacterView { Name = "View" });
                View.Setup(info.Class, info.Faction);
                View.SetWeapon(info.Weapon, info.WeaponPlus);
                View.SetGear(info.Gear);
                View.SetMount(GameDB.Mount(info.Mount)?.Model);
                TopHeight = View.NameTagHeight + View.MountLift;
                _companionId = info.Companion ?? "";
                _companion = CompanionView.Sync(this, _companion, info.Dead ? null : _companionId, View, () => View?.MountLift ?? 0f, false);
                // Öbür ırkın adı kırmızı, kendi ırkın mavi, parti üyesi sarı; solunda sınıf simgesi.
                bool enemy = myFaction != Faction.None && info.Faction != Faction.None && info.Faction != myFaction;
                _adRengi = Irk.AdRengi(info.Faction, myFaction);
                _oyuncu = true;
                Tag.Set(info.Name, Irk.PartideMi(info.EntityId) ? Irk.PartiAdi : _adRengi);
                Tag.SetOutline(Irk.AdCizgi(info.Faction, myFaction));
                Tag.SetClassIcon(Simge.Sinif(info.Class), enemy ? Irk.Ikinci(info.Faction) : new Color(0.9f, 0.9f, 0.9f));
                Tag.SetEnemy(enemy);   // öbür ırk: başın üstünde kırmızı üçgen (uzaktan da)
                if (_pvp == null) { _pvp = new PvpIsaret { Name = "PvpIsaret" }; AddChild(_pvp); }
                _pvp.Setup(View, info.Faction);
                Tag.SetTitle(info.Title); // haftanın PvP unvanı (yoksa boş)
                Tag.SetClan(info.Clan);   // klanının adı (yoksa boş; 0.87.0)
                _hp ??= Add(new HpBar { Name = "Can" });
                break;
            }
        }
        Tag.SetHeight(TopHeight);
        EkranKutusu();
        Effects = info.Effects;
        Sureler.Guncelle(info, info.Effects, info.EffectMs, info.EffectPausedMs);
        Tag.SetEffects(info.Effects, Sureler);
        ElementFx.DonKabugu(this, info.Effects.Contains("don") && !info.Dead, TopHeight - 0.35f);   // donmuşken buz kabuğu
        if (_hp != null) _hp.Position = new Vector3(0, TopHeight - 0.25f, 0);
        SetHp(info.Hp, info.MaxHp, info.Dead);
    }

    T Add<T>(T n) where T : Node
    {
        AddChild(n);
        return n;
    }

    public void SetTarget(float x, float z, float yawDeg, bool moving)
    {
        _target = Ground(x, z);
        _targetYaw = Mathf.DegToRad(yawDeg);
        Moving = moving;
        SetProcess(true);
    }

    /// Oyuncu bineğe bindi/indi (EntityMove.mount).
    public void SetMount(string mountId)
    {
        if (View == null || Kind != EntityKind.Player) return;
        string model = GameDB.Mount(mountId)?.Model;
        if (model == View.MountModel || (string.IsNullOrEmpty(model) && View.MountModel == null)) return;
        View.SetMount(model);
        TopHeight = View.NameTagHeight + View.MountLift;
        Tag.SetHeight(TopHeight);
        if (_hp != null) _hp.Position = new Vector3(0, TopHeight - 0.25f, 0);
    }

    public void SetHp(int hp, int max, bool dead)
    {
        Hp = hp;
        MaxHp = max;
        Dead = dead;
        // Ölen oyuncunun perisi görünmez, dirilince geri gelir.
        if (Kind == EntityKind.Player && View != null && (_companion == null) != (dead || _companionId == ""))
        {
            _companion = CompanionView.Sync(this, _companion, dead ? null : _companionId, View, () => View?.MountLift ?? 0f, false);
            if (_ekranDisi) GorunusIsle(false); // yeni peri de ekran dışındayken durgun kalsın
        }
        if (_hp != null)
        {
            // Oyuncuların canı (ırkı ne olursa olsun) sadece dokunup seçince görünür; sayı yok, çubuğun doluluğu.
            // Canavarlarda başın üstünde çubuk yok (canı üstteki hedef çerçevesinde).
            _hp.Visible = !dead && Selected;
            _hp.Set(hp, max, new Color(0.3f, 0.85f, 0.35f));
        }
        _monster?.SetDead(dead);
        if (View != null && Kind == EntityKind.Player) View.SetDead(dead);
        Tag.Visible = !dead || Kind == EntityKind.Player;
    }

    /// Ayak altı seçim halkası. color: hedefin türüne göre (SelectionRing renkleri).
    public void SetSelected(bool on, Color color = default)
    {
        if (on && _ring == null)
        {
            _ring = new SelectionRing { Name = "Halka" };
            AddChild(_ring);
        }
        if (_ring == null) return;
        if (on)
        {
            _ring.Setup(RingRadius, color == default ? SelectionRing.Enemy : color);
            if (!_ring.Visible || !Selected) _ring.Pop();
        }
        _ring.Visible = on;
        Selected = on;
        if (Kind == EntityKind.Player && _hp != null) _hp.Visible = on && !Dead;
    }

    public bool Selected { get; private set; }

    /// Halkanın yarıçapı: gövdeyi biraz aşsın; tezgâh gibi büyük şeylerde de taşmasın.
    float RingRadius => Kind switch
    {
        EntityKind.Monster => Mathf.Clamp(Radius * 1.5f, 0.7f, 3.5f),
        EntityKind.Stall => 1.6f,
        EntityKind.Chest => 0.75f,
        EntityKind.Npc when _gate != null => 1.4f,
        _ => 0.75f,
    };

    public override void _Process(double delta)
    {
        float k = 1f - Mathf.Exp(-12f * (float)delta);
        _target.Y = WorldBuilder.GroundHeight(_target.X, _target.Z);   // arazi sonradan hazır olabilir
        // Çok uzaktaysa (ışınlanma, düzeltme) direkt atla; yoksa yumuşakça yaklaş.
        if (Position.DistanceSquaredTo(_target) > 25f) Position = _target;
        else Position = Position.Lerp(_target, k);
        float yaw = Mathf.LerpAngle(Rotation.Y, _targetYaw, k);
        // Hedefe vardı: duran varlık her karede arazi yüksekliği hesaplamasın. Yeni konum (SetTarget) ya da yeni
        // arazi (WorldView.Uyandir) gelince yeniden açılır.
        if (Position.DistanceSquaredTo(_target) < 1e-6f && Mathf.Abs(Mathf.AngleDifference(yaw, _targetYaw)) < 1e-3f)
        {
            Position = _target;
            yaw = _targetYaw;
            SetProcess(false);
        }
        Rotation = new Vector3(0, yaw, 0);
    }

    /// Konum güncellemesini yeniden başlat (hedef ya da arazi değişti).
    public void Uyandir() => SetProcess(true);

    public static Vector3 Ground(float x, float z) => new Vector3(x, WorldBuilder.GroundHeight(x, z), z);
}
