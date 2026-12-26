// Sunucudaki bir varlığın (başka oyuncu, NPC, canavar, sandık) sahnedeki temsili. Sunucu saniyede
// 10 konum gönderir (yalnız kıpırdayan varlık için). Son birkaç konum, sunucu tick'i ve yerel varış zamanıyla
// tamponda durur; çizim şimdiki zamandan AgSaati.AraGecikmeMs (varsayılan 200 ms = 2 tick) geriden, iki konum
// arasında doğrusal ara değerle yapılır. Tampon biterse en çok 1 tick ileri tahmin edilir, sonra durulur.
// Işınlanma ya da 5 m üstü fark: doğrudan atlar (0.102.0).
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
    /// Kale Savaşı'ndaki takımı (1..4; savaşta değilse 0).
    public int Team { get; private set; }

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
    ZindanKapiView _zkapi;
    NpcView _npc;
    StallView _stall;
    HpBar _hp;
    SelectionRing _ring;
    CompanionView _companion;
    string _companionId = "";

    Vector3 _target;
    float _targetYaw;

    /// Tampondaki bir konum: sunucu tick'i, yerel varış zamanı (sn), konum (x, z), yaw (radyan).
    struct Ornek
    {
        public double Tick, Varis;
        public float X, Z, Yaw;
        public bool Moving;
    }

    const int TamponBoyu = 16;   // 10 Hz'de 1,6 sn: gecikme 1 sn'ye çıksa da yeter
    const float AtlamaKaresi = 25f;   // 5 m: bundan uzak fark ara değerlenmez, atlanır
    readonly Ornek[] _tampon = new Ornek[TamponBoyu];
    int _sayi;                        // tampondaki örnek sayısı (eskiden yeniye 0.._sayi-1)
    /// Tahmin (tampon bittiğinde ileri gidiş) sonrası gelen örnekte görüntü geri sekmesin diye kalan fark;
    /// birkaç karede sıfıra iner.
    Vector3 _duzeltme;
    bool _tahminde;

    // Kalabalıkta canavarların iç içe girmemesi için görünen yerin kayması (YaratikYeri hesaplar; sunucudaki yer değişmez).
    Vector2 _kaymaHedef;
    float _kaymaAci, _kaymaAciHedef;
    /// Şu an çizilen kayma (x, z).
    public Vector2 Kayma { get; private set; }
    public Vector2 KaymaIstenen => _kaymaHedef;
    /// Kayarken adım atsın (MonsterView yürüme klibi).
    public bool Kayiyor { get; private set; }
    /// Sunucunun bildiği yer: alan büyüsü nişanı ve kayma hesabı bununla.
    public Vector3 SunucuYeri => Position - new Vector3(Kayma.X, 0, Kayma.Y);

    public void KaymaHedefi(Vector2 kayma, float aci)
    {
        if (kayma.LengthSquared() < 0.0025f) { kayma = Vector2.Zero; aci = 0f; }
        if (kayma.DistanceSquaredTo(_kaymaHedef) < 1e-6f && Mathf.Abs(aci - _kaymaAciHedef) < 1e-3f) return;
        _kaymaHedef = kayma;
        _kaymaAciHedef = aci;
        SetProcess(true);
    }

    /// Kaymayı hedefine yaklaştırır; oturduysa true.
    bool KaymaIsle(float dt)
    {
        if (Kayma == _kaymaHedef && _kaymaAci == _kaymaAciHedef) { Kayiyor = false; return true; }
        var once = Kayma;
        float k = 1f - Mathf.Exp(-5f * dt);
        Kayma = Kayma.MoveToward(Kayma.Lerp(_kaymaHedef, k), 3f * dt);   // yan adım, ışınlanma değil
        _kaymaAci = Mathf.LerpAngle(_kaymaAci, _kaymaAciHedef, k);
        Kayiyor = dt > 0 && Kayma.DistanceTo(once) > 0.5f * dt;
        if (Kayma.DistanceSquaredTo(_kaymaHedef) < 1e-5f && Mathf.Abs(Mathf.AngleDifference(_kaymaAci, _kaymaAciHedef)) < 2e-3f)
            (Kayma, _kaymaAci) = (_kaymaHedef, _kaymaAciHedef);
        return false;
    }

    public override void _EnterTree()
    {
        if (Tag != null) return;
        Tag = new NameTag { Name = "Tag" };
        AddChild(Tag);
        // Ekran dışındaki varlığın animasyonu (iskelet, yürüme sallantısı, bayrak/sandık hareketi) durur;
        // ekrana girince kaldığı yerden sürer. Konum güncellemesi (bu düğüm) ve ad etiketi çalışmaya devam eder.
        _ekran = new VisibleOnScreenNotifier3D { Name = "Ekran" };
        // Oyuncu ekran dışına atılmış olabilir (Geri Sıçrama): gövdesi hâlâ ekranda kayıyordur, bitince dursun.
        _ekran.ScreenExited += () =>
        {
            _ekranDisi = true;
            if (View == null || !IsInsideTree()) { GorunusIsle(false); return; }
            GetTree().CreateTimer(0.4).Timeout += () => { if (IsInstanceValid(this) && _ekranDisi) GorunusIsle(false); };
        };
        _ekran.ScreenEntered += () => GorunusIsle(true);
        AddChild(_ekran);
    }

    VisibleOnScreenNotifier3D _ekran;
    bool _ekranDisi;
    public bool Ekranda => !_ekranDisi;

    /// Görünüş düğümlerinin (model, animasyon) kare işlemesini aç/kapat.
    void GorunusIsle(bool acik)
    {
        _ekranDisi = !acik;
        var mod = acik ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        foreach (Node n in new Node[] { View, _monster, _npc, _chest, _gate, _flag, _jgate, _zkapi, _stall, _companion })
            if (n != null && IsInstanceValid(n)) n.ProcessMode = mod;
    }

    /// Ekran algılama kutusu: gövdeyi ve başın üstünü kapsar (büyük canavarda geniş).
    void EkranKutusu()
    {
        if (_ekran == null) return;
        float r = Mathf.Max(_zkapi != null ? _zkapi.En / 2 : 1f, Radius * 2f);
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
    public void Init(EntityInfo info, Faction myFaction, uint myId, uint tick = 0)
    {
        EntityId = info.EntityId;
        Kind = (EntityKind)info.Kind;
        DisplayName = info.Name;
        TypeId = info.TypeId;
        Class = info.Class;
        Faction = info.Faction;
        // Yakındaki oyuncu seviye atladı (düello seviyesi 2'den çok birden değişir, kutlanmaz).
        bool atladi = Kind == EntityKind.Player && Level > 0 && info.Level > Level && info.Level <= Level + 2 && IsInsideTree();
        Level = info.Level;
        if (atladi && ElementFx.Cizilsin(false, GlobalPosition)) ElementFx.SeviyeAtladi(this, TopHeight - 0.35f);
        OwnerId = info.OwnerId;
        Title = info.Title;
        Clan = info.Clan ?? "";
        Team = info.Team;
        Name = $"{Kind}_{info.EntityId}";
        _target = Ground(info.Position.X, info.Position.Z);
        _targetYaw = Mathf.DegToRad(info.Yaw);
        Moving = info.Moving;
        // Görünüşü değişen varlık (lookDirty) da spawn olarak yeniden gelir: yakınsa tampona eklenir, kaymaz;
        // ilk doğuşta ya da uzaksa yerine konur.
        if (_sayi == 0 || AgSaati.EskiYumusatma || Position.DistanceSquaredTo(_target) > AtlamaKaresi)
        {
            _sayi = 0;
            _duzeltme = Vector3.Zero;
            Position = _target; Kayma = Vector2.Zero;
            Rotation = new Vector3(0, _targetYaw, 0);
        }
        TampanaEkle(tick == 0 ? AgSaati.SonTick : tick, info.Position.X, info.Position.Z, _targetYaw, info.Moving);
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
            case EntityKind.Npc when info.TypeId == ZindanKapiView.TypeId: // zindan: odaların arasındaki kapı
                if (_zkapi == null)
                {
                    _zkapi = new ZindanKapiView { Name = "ZindanKapi" };
                    _zkapi.Setup(info.Hp);
                    AddChild(_zkapi);
                }
                TopHeight = ZindanKapiView.Boy - 1.2f;
                Tag.Set(info.Name, new Color(0.65f, 0.85f, 1f));
                Tag.SetTitle("Odanın yaratıklarını kes, kapı açılsın");
                break;
            case EntityKind.Npc when info.TypeId == Kale.KapiTuru: // Kale Savaşı kapısı: kanatları KaleSahnesi çizer (uzaktan da)
                TopHeight = 6.4f;
                Radius = 2.6f;
                Tag.Set("", Colors.White);
                break;
            case EntityKind.Npc when info.TypeId == "hazine": // etkinlik: üstüne yürüyünce toplanan hazine sandığı
                _chest ??= Add(new ChestView { Name = "Hazine" });
                _chest.Setup(true, true);
                TopHeight = 1.0f;
                Tag.Set(info.Name, new Color(1f, 0.85f, 0.3f));
                break;
            case EntityKind.Npc:
                _npc ??= Add(new NpcView { Name = "Npc" });
                _npc.Setup(info.TypeId, info.Name);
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
                View ??= Add(new CharacterView { Name = "View", Yuruyus = CharacterView.YuruyusTuru.Baskasi, Kayar = true, Etiket = Tag });
                View.Setup(info.Class, info.Faction);
                View.SetWeapon(info.Weapon, info.WeaponPlus);
                View.SetGearSirayla(info.Gear);
                View.SetMount(GameDB.Mount(info.Mount)?.Model);
                if (!info.Dead && !info.Moving) View.JestBasla(info.Pose, true, hemen: true);   // sonradan gördüğümüz oturan, dans eden
                TopHeight = View.NameTagHeight + View.MountLift;
                _companionId = info.Companion ?? "";
                _companion = CompanionView.Sync(this, _companion, info.Dead ? null : _companionId, View, () => View?.MountLift ?? 0f);
                // Öbür ırkın adı kırmızı, kendi ırkın mavi, parti üyesi sarı; solunda sınıf simgesi.
                // Kale Savaşı'nda ırk değil klan: rakip kendi adıyla değil klanının adı ve rengiyle görünür.
                bool enemy = !Kale.Dostum(this);
                _adRengi = Irk.AdRengi(info.Faction, myFaction);
                if (Team != 0)
                {
                    _adRengi = enemy ? Kale.Renk(Team) : new Color(0.96f, 0.96f, 0.92f);   // kendi klanın beyaz: klan renklerinden biri mavi
                    if (enemy && Kale.TakimAdi(Team) is { Length: > 0 } klan) DisplayName = klan;
                }
                _oyuncu = true;
                Tag.Set(DisplayName, Irk.PartideMi(info.EntityId) ? Irk.PartiAdi : _adRengi);
                Tag.SetOutline(Irk.AdCizgi(info.Faction, myFaction));
                Tag.SetClassIcon(Simge.Sinif(info.Class), enemy ? (Team != 0 ? Kale.Renk(Team) : Irk.Ikinci(info.Faction)) : new Color(0.9f, 0.9f, 0.9f));
                Tag.SetEnemy(enemy);   // öbür ırk: başın üstünde kırmızı üçgen (uzaktan da)
                if (_pvp == null) { _pvp = new PvpIsaret { Name = "PvpIsaret" }; AddChild(_pvp); }
                _pvp.Setup(View, info.Faction, Team);
                Tag.SetTitle(Team != 0 && enemy ? "" : info.Title); // haftanın PvP unvanı (yoksa boş)
                Tag.SetClan(Team != 0 && enemy ? "" : info.Clan);   // klanının adı (yoksa boş; 0.87.0)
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
        DurumIsaretleri.Uygula(this, info.Effects, TopHeight - 0.35f, info.Dead);   // buff/debuff işaretleri (0.121.0)
        if (_hp != null) _hp.Position = new Vector3(0, TopHeight - 0.25f, 0);
        SetHp(info.Hp, info.MaxHp, info.Dead);
    }

    T Add<T>(T n) where T : Node
    {
        AddChild(n);
        return n;
    }

    /// Sunucudan yeni konum (EntityMove). tick: geldiği WorldUpdate'in tick'i.
    public void SetTarget(float x, float z, float yawDeg, bool moving, uint tick)
    {
        _target = Ground(x, z);
        _targetYaw = Mathf.DegToRad(yawDeg);
        if (AgSaati.EskiYumusatma)
        {
            Moving = moving;
            SetProcess(true);
            return;
        }
        // Işınlanma / büyük düzeltme: tampon baştan, doğrudan oraya.
        if (_sayi > 0)
        {
            var son = _tampon[_sayi - 1];
            float dx = x - son.X, dz = z - son.Z;
            if (dx * dx + dz * dz > AtlamaKaresi)
            {
                _sayi = 0;
                _duzeltme = Vector3.Zero;
                _tahminde = false;
                Position = _target; Kayma = Vector2.Zero;
                Rotation = new Vector3(0, _targetYaw, 0);
                Moving = moving;
            }
        }
        TampanaEkle(tick, x, z, _targetYaw, moving);
        SetProcess(true);
    }

    void TampanaEkle(double tick, float x, float z, float yaw, bool moving)
    {
        double simdi = Time.GetTicksUsec() / 1e6;
        if (_sayi > 0)
        {
            var son = _tampon[_sayi - 1];
            if (tick < son.Tick)
            {
                // Eski tick (sunucu yeniden başladıysa tick geri sarar): tampon baştan.
                if (son.Tick - tick > 50) _sayi = 0;
                else return;
            }
            else if (tick == son.Tick)
            {
                _sayi--;   // aynı tick'te ikinci bilgi (spawn + move): sonuncusu geçerli
            }
            else if (tick - son.Tick > 1 && _sayi > 0 && (!son.Moving || tick - son.Tick > 3))
            {
                // Sunucu yalnız kıpırdayanı gönderir: aradaki tick'lerde yerinde duruyordu. Bir önceki tick'e
                // "hâlâ eski yerinde" örneği konur; yoksa yürüyüş bütün durma süresine yayılıp ağır çekim olurdu.
                // Yürürken 1-2 tick'lik boşluk (oyuncunun istemcisi tick'ten biraz seyrek yollar) düz ara değerlenir.
                Ekle(new Ornek { Tick = tick - 1, Varis = simdi, X = son.X, Z = son.Z, Yaw = son.Yaw, Moving = false });
            }
        }
        Ekle(new Ornek { Tick = tick, Varis = simdi, X = x, Z = z, Yaw = yaw, Moving = moving });
        if (_tahminde)
        {
            // İleri tahmin ederken yeni bilgi geldi: çizilen yer ile yeni yol arasındaki fark birkaç karede kapansın
            // (görüntü geri sekmesin).
            _tahminde = false;
            var ham = Ornekle(AgSaati.CizimTick, out _, out _, out _);
            _duzeltme = new Vector3(Position.X - Kayma.X - ham.X, 0, Position.Z - Kayma.Y - ham.Z);
            if (_duzeltme.LengthSquared() > AtlamaKaresi) _duzeltme = Vector3.Zero;
        }
    }

    void Ekle(Ornek o)
    {
        if (_sayi == TamponBoyu)
        {
            System.Array.Copy(_tampon, 1, _tampon, 0, TamponBoyu - 1);
            _sayi--;
        }
        _tampon[_sayi++] = o;
    }

    /// Tampondan rt tick'indeki konum (y = 0). Tampon bittiyse son hıza göre en çok 1 tick ileri gider.
    /// bitti: rt son örneğin 1 tick ötesinde (ya da varlık durmuş) — daha fazla değişmeyecek.
    Vector3 Ornekle(double rt, out float yaw, out bool bitti, out bool tahmin)
    {
        bitti = false;
        tahmin = false;
        var ilk = _tampon[0];
        if (_sayi == 1 || rt <= ilk.Tick)
        {
            var o = rt <= ilk.Tick ? ilk : _tampon[_sayi - 1];
            yaw = o.Yaw;
            Moving = _sayi > 1 && ilk.Moving;
            bitti = _sayi == 1;
            return new Vector3(o.X, 0, o.Z);
        }
        for (int i = 1; i < _sayi; i++)
        {
            var b = _tampon[i];
            if (rt > b.Tick) continue;
            var a = _tampon[i - 1];
            float t = (float)((rt - a.Tick) / (b.Tick - a.Tick));
            yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t);
            Moving = b.Moving || (a.Moving && t < 1f);
            return new Vector3(Mathf.Lerp(a.X, b.X, t), 0, Mathf.Lerp(a.Z, b.Z, t));
        }
        // Tampon bitti: hâlâ yürüyorsa son iki örneğin hızıyla en çok 1 tick ileri, sonra dur.
        var son = _tampon[_sayi - 1];
        var once = _tampon[_sayi - 2];
        yaw = son.Yaw;
        double ileri = System.Math.Min(rt - son.Tick, 1.0);
        bitti = rt - son.Tick >= 1.0 || !son.Moving;
        Moving = son.Moving && !bitti;
        if (!son.Moving) return new Vector3(son.X, 0, son.Z);
        tahmin = true;
        float k = (float)(ileri / (son.Tick - once.Tick));
        return new Vector3(son.X + (son.X - once.X) * k, 0, son.Z + (son.Z - once.Z) * k);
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

    bool _olumBekliyor;   // öldü ama öldüren vuruş daha değmedi: görünüş ayakta

    /// vurusSn: öldüren vuruşun değmesine kalan süre (sn); can ve Dead hemen işlenir, yere yıkılma o ana bekler.
    public void SetHp(int hp, int max, bool dead, double vurusSn = 0)
    {
        bool yeniOldu = dead && !Dead;
        Hp = hp;
        MaxHp = max;
        Dead = dead;
        // Ölen oyuncunun perisi görünmez, dirilince geri gelir.
        if (Kind == EntityKind.Player && View != null && (_companion == null) != (dead || _companionId == ""))
        {
            _companion = CompanionView.Sync(this, _companion, dead ? null : _companionId, View, () => View?.MountLift ?? 0f);
            if (_ekranDisi) GorunusIsle(false); // yeni peri de ekran dışındayken durgun kalsın
        }
        if (_hp != null)
        {
            // Oyuncuların canı (ırkı ne olursa olsun) sadece dokunup seçince görünür; sayı yok, çubuğun doluluğu.
            // Canavarlarda başın üstünde çubuk yok (canı üstteki hedef çerçevesinde).
            _hp.Visible = !dead && Selected;
            _hp.Set(hp, max, new Color(0.3f, 0.85f, 0.35f));
        }
        if (yeniOldu && vurusSn > 0.01 && IsInsideTree())
        {
            _olumBekliyor = true;
            GetTree().CreateTimer(vurusSn).Timeout += () =>
            {
                if (!IsInstanceValid(this) || !_olumBekliyor) return;
                _olumBekliyor = false;
                OlumGoster(true);
            };
        }
        if (dead && _olumBekliyor) return;
        _olumBekliyor = false;
        OlumGoster(dead);
    }

    void OlumGoster(bool dead)
    {
        _monster?.SetDead(dead);
        if (View != null && Kind == EntityKind.Player) View.SetDead(dead);
        Tag.Visible = !dead || Kind == EntityKind.Player;
    }

    const float BatmaSuresi = 1.1f;     // cesedin toprağa gömülmesi (sn)
    const float BelirmeUzak = 22f;      // bundan yakında beliren yaratık topraktan yükselir; uzaktakiler görüş sınırına girmiştir

    /// Görüşten çıktı ya da ölüp kalktı: yakındaki yaratık cesedi bir anda yok olmaz, yavaşça toprağa gömülür.
    public void Git()
    {
        if (_zkapi != null && Yakin(60f)) { _zkapi.Ac(GetParent()); _zkapi = null; }
        if (!Dead || _monster == null || _ekranDisi || !Yakin(40f)) { QueueFree(); return; }
        SetSelected(false);
        Tag.Visible = false;
        var t = CreateTween();
        t.TweenProperty(_monster, "position:y", _monster.Position.Y - Mathf.Clamp(_monster.Height * 0.55f, 0.5f, 2.5f), BatmaSuresi)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(QueueFree));
    }

    /// Yeni doğan yaratık yakındaysa kısa sürede büyüyerek belirir.
    public void Belir()
    {
        if (_monster == null || Dead || !Yakin(BelirmeUzak)) return;
        _monster.Scale = Vector3.One * 0.35f;
        CreateTween().TweenProperty(_monster, "scale", Vector3.One, 0.45f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        if (ElementFx.Cizilsin(false, GlobalPosition)) ElementFx.Toz(GetParent(), GlobalPosition + Vector3.Up * 0.06f, 0.55f);
    }

    bool Yakin(float m) => FxOmur.DevSinirsiz || LocalPlayer.Instance is { Active: true } ben && ben.GlobalPosition.DistanceSquaredTo(GlobalPosition) < m * m;

    /// Ayak altı seçim halkası. color: hedefin türüne göre (SelectionRing renkleri).
    public void SetSelected(bool on, Color color = default)
    {
        if (Tag != null) Tag.Oncelikli = on;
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
        if (AgSaati.EskiYumusatma || _sayi == 0) { EskiIslem(delta); return; }
        var p = Ornekle(AgSaati.CizimTick, out float yaw, out bool bitti, out _tahminde);
        float sondur = Mathf.Exp(-10f * (float)delta);
        _duzeltme *= sondur;
        if (_duzeltme.LengthSquared() < 1e-6f) _duzeltme = Vector3.Zero;
        p += _duzeltme;
        bool oturdu = KaymaIsle((float)delta);
        p += new Vector3(Kayma.X, 0, Kayma.Y);
        p.Y = WorldBuilder.GroundHeight(p.X, p.Z);   // arazi sonradan hazır olabilir
        Position = p;
        Rotation = new Vector3(0, yaw + _kaymaAci, 0);
        // Hedefe vardı: duran varlık her karede arazi yüksekliği hesaplamasın. Yeni konum (SetTarget) ya da yeni
        // arazi (WorldView.Uyandir) gelince yeniden açılır.
        // İleri tahminde durduysa _tahminde açık kalır: sonraki örnek gelince geri sekme yumuşatılır.
        if (bitti && oturdu && _duzeltme == Vector3.Zero) SetProcess(false);
    }

    /// 0.101.0'a kadarki yol: son konuma üstel yumuşatma (ölçümde karşılaştırma için --eski-yumusatma).
    void EskiIslem(double delta)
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
