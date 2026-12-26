// Dövüş ve etkileşim denetleyicisi: hedef seçme (dokunarak), hedefe yürüme, otomatik saldırı,
// skill ve iksir kullanma, sandık açma, NPC (tüccar/hazinedar/demirci) ve pazar tezgâhlarıyla etkileşim.
// Bütün hesaplar sunucudadır; burası sadece "şuna vur / şunu kullan" der ve sonucu gösterir.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class PlayerCombat : Node
{
    public static PlayerCombat Instance { get; private set; }

    /// Seçili hedef (canavar veya oyuncu). 0 = yok.
    public uint TargetId { get; private set; }

    /// Seçili canavara saldırıyor muyuz (otomatik saldırı + peşinden gitme açık mı).
    /// Saldır butonu buna göre "Saldır" / "Durdur" görünür.
    public bool Attacking { get; private set; }

    /// Ekranda bir varlığa dokunma yarıçapı (piksel, 1080p ölçüsünde).
    public float PickRadius = 110f;

    readonly Dictionary<string, double> _cooldownUntil = new Dictionary<string, double>();
    readonly Dictionary<string, double> _cooldownTotal = new Dictionary<string, double>();
    double _potionUntil;

    RemoteEntity _interact;  // yürüyüp etkileşeceğimiz sandık/NPC
    bool _elleBasladi;       // sandık/NPC, oyuncu joystick'le yürürken seçildi: o yürüyüş seçimi bozmaz
    RemoteEntity _marked;    // ayağının altında seçim halkası olan (hedef ya da dokunulan NPC/tezgâh/sandık)
    string _pendingSkill;    // menzile girince kullanılacak skill
    // Animasyon kilidi (genel.yaml → dovus.ortak_bekleme): son skill'den sonra bu ana kadar başka skill basılamaz.
    double _gcdUntil;
    // Kilit ya da bekleme bitmek üzereyken basılan skill: hazır olunca kendiliğinden kullanılır (basış erken
    // düşse de kaybolmasın). Combo'da adımın hemen ardından basılır, sunucunun "kilit kesildi" haberi daha yoldadır:
    // pencere bu yüzden kilidin çoğunu kapsar.
    string _queuedSkill;
    double _queuedAt;
    const double QueueWindow = 0.85;
    double _nextChase;

    /// Yere atılan alan büyüsü için nişan alınıyor mu (Meteor, Alev Yağmuru...): seçili büyü, yoksa null.
    /// Oyun alanına dokunup sürükleyince daire oraya gider; skill'e tekrar basınca atılır.
    public SkillDef Aiming { get; private set; }
    /// Dairenin merkezi (dünya koordinatı) ve menzilde mi.
    public Vector3 AimPoint { get; private set; }
    public bool AimInRange { get; private set; }
    GroundAim _aim;
    /// Atışa basıldı ama animasyon kilidi sürüyor: kilit bitince daire neredeyse oraya atılır.
    bool _atisBekliyor;
    SkillDef _castSkill;     // sunucuya gönderilen son yer büyüsü (onaylanınca daire parlar)
    Vector3 _castPoint;

    GameClient Client => NetworkManager.Instance.Client;
    static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Ready()
    {
        _aim = new GroundAim { Name = "YerNisan" };
        AddChild(_aim);
    }

    public override void _EnterTree()
    {
        Instance = this;
        Client.OnSkillUsed += HandleSkillUsed;
        Client.OnStateChanged += HandleState;
        Client.OnPlayerState += HandlePlayerState;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (NetworkManager.Instance == null) return;
        Client.OnSkillUsed -= HandleSkillUsed;
        Client.OnStateChanged -= HandleState;
        Client.OnPlayerState -= HandlePlayerState;
    }

    void HandleState(ClientState s)
    {
        if (s != ClientState.InWorld)
        {
            // Bağlantı kısa kopunca sunucu saldırıyı sürdürür: dönünce aynı hedefle devam edilir (yoksa karakter
            // vururken düğmede "Saldır" yazıyordu).
            if (s == ClientState.Reconnecting && Attacking) _kopanHedef = TargetId;
            else if (s != ClientState.Reconnecting) _kopanHedef = 0;
            ClearTarget(false);
            CancelAim();
        }
        else if (Client.YeniOturum) _kopanHedef = 0;
        else _kopanSon = Now + 3;
    }

    uint _kopanHedef;
    double _kopanSon;

    /// Bağlantı geri geldi: kopmadan önce vurduğumuz hedef görününce saldırıya devam; gelmezse sunucuya "dur" de.
    void KopandanDevam()
    {
        uint id = _kopanHedef;
        if (TargetId != 0 || Attacking || Dead) { _kopanHedef = 0; return; }   // oyuncu bu arada başka bir şey yaptı
        if (WorldView.Instance != null && WorldView.Instance.TryGet(id, out var e) && Hostile(e))
        {
            _kopanHedef = 0;
            SetTarget(e);
            StartAttack(e);
        }
        else if (Now > _kopanSon)
        {
            _kopanHedef = 0;
            Client.Attack(0);
        }
    }

    void HandlePlayerState(PlayerState ps)
    {
        if (ps.Dead)
        {
            ClearTarget(false);
            CancelAim();
        }
    }

    void HandleSkillUsed(SkillUsed s)
    {
        if (s.Combo)
        {
            // Vuruştan sonra bir adım atıldı: animasyonun kalanı kesilir, sıradaki skill kilit bitmeden basılır.
            _gcdUntil = Now + s.CooldownMs / 1000.0;
            if (LocalPlayer.Instance is { } ben)
            {
                ben.View?.KomboKes();
                if (ben.View != null)
                    FloatingText.Spawn(ben.GetParent(), ben.GlobalPosition + new Vector3(0, ben.View.NameTagHeight, 0), "Combo", new Color(1f, 0.82f, 0.35f), 0.7f);
            }
            return;
        }
        if (_castSkill != null && s.SkillId == _castSkill.Id)
        {
            _aim?.Flash(_castPoint, _castSkill.Radius, GroundAim.ElementColor(_castSkill.Element));
            _castSkill = null;
        }
        _cooldownUntil[s.SkillId] = Now + s.CooldownMs / 1000.0;
        _cooldownTotal[s.SkillId] = s.CooldownMs / 1000.0;
        // Her skill animasyon kilidi kadar (1 sn) kilitler; tuşa seri basmak bunu kısaltmaz, combo kısaltır.
        _gcdUntil = Now + GameDB.GlobalCooldown;
    }

    /// Skill'in kullanılabilmesine kalan süre: kendi beklemesi ya da animasyon kilidi, hangisi uzunsa.
    double ReadyIn(string skillId) => System.Math.Max(CooldownLeft(skillId), _gcdUntil - Now);

    /// Skill'in kalan bekleme oranı (0 = hazır, 1 = yeni kullanıldı).
    public float CooldownFraction(string skillId)
    {
        if (!_cooldownUntil.TryGetValue(skillId, out var until)) return 0;
        double left = until - Now;
        if (left <= 0) return 0;
        return (float)(left / System.Math.Max(_cooldownTotal[skillId], 0.01));
    }

    public double CooldownLeft(string skillId) =>
        _cooldownUntil.TryGetValue(skillId, out var u) ? System.Math.Max(0, u - Now) : 0;

    public RemoteEntity Target => TargetId != 0 && WorldView.Instance != null && WorldView.Instance.TryGet(TargetId, out var e) ? e : null;

    bool Dead => Client.Me?.Dead ?? false;

    // ---------------- Dokunma ----------------

    /// Oyun alanına dokunuldu (ekran koordinatı). Bir varlığa denk geldiyse seçer (düşmana saldırmaz).
    public bool TapAt(Vector2 screenPos)
    {
        var cam = GetViewport().GetCamera3D();
        if (cam == null || WorldView.Instance == null || Dead) return false;
        // Tezgâh vitrinindeki bir ikona dokunduysa: pazarı açmadan o malın özellikleri.
        foreach (var sc in StallShowcase.Shown)
            if (sc.HitWare(cam, screenPos) is StallWare w)
            {
                ShowStallWare(sc, w);
                return true;
            }
        RemoteEntity best = null;
        float bestD = PickRadius * DisplayServer.WindowGetSize().Y / 1080f;
        foreach (var e in WorldView.Instance.Entities)
        {
            if (!IsInstanceValid(e) || (e.Dead && e.Kind == EntityKind.Monster)) continue;
            if (e.Kind == EntityKind.Chest && e.OwnerId != Client.MyEntityId) continue;
            var mid = e.GlobalPosition + new Vector3(0, e.TopHeight * 0.5f, 0);
            if (cam.IsPositionBehind(mid)) continue;
            float d = cam.UnprojectPosition(mid).DistanceTo(screenPos);
            if (d < bestD)
            {
                best = e;
                bestD = d;
            }
        }
        if (best == null) return false;
        Select(best);
        return true;
    }

    /// Vitrindeki malın kartı: özellikleri, takılıyla karşılaştırma, fiyat; "Tezgâhı Aç" ile o satıcının pazarı.
    static void ShowStallWare(StallShowcase sc, StallWare w)
    {
        var hud = GameUI.Instance?.Hud;
        if (hud?.Popup == null) return;
        string seller = sc.Seller, title = sc.Title;
        var tr = new System.Globalization.CultureInfo("tr-TR");
        string price = w.Price > 0
            ? $"[color=#e0a838]Fiyat: {w.Price.ToString("N0", tr)} Gold[/color]" +
              (w.Count > 1 ? $"[color=#a0a4ad]  (tanesi {(w.Price / w.Count).ToString("N0", tr)})[/color]" : "") +
              $"\n[color=#a0a4ad]Satıcı: {seller}[/color]"
            : $"[color=#a0a4ad]Satıcı: {seller}[/color]";
        hud.Popup.Show(w.ItemId, w.Count, new System.Collections.Generic.List<(string, System.Action)>
            { ("Tezgâhı Aç", () => hud.OpenStall(seller, title)) }, w.Plus, price);
    }

    public void Select(RemoteEntity e)
    {
        switch (e.Kind)
        {
            // Canavara ya da PvP haritasında öbür ırktan oyuncuya dokunmak yalnız hedef seçer (ne olduğu görülsün);
            // saldırı Saldır butonuyla ya da bir hasar skill'iyle başlar (Yavuz, 19.12.2026).
            case EntityKind.Monster:
            case EntityKind.Player when Hostile(e):
                if (e.EntityId != TargetId && Attacking) StopAttack(); // başka hedefe geçti: eskisine vurmayı bırak
                SetTarget(e);
                break;
            case EntityKind.Player:
                SetTarget(e); // dost oyuncuyu iyileştirmek için
                Attacking = false;
                Client.Attack(0);
                break;
            case EntityKind.Chest:
            case EntityKind.Npc:
            case EntityKind.Stall:
                YuruyusuBirak();
                _interact = e;
                _elleBasladi = LocalPlayer.Instance?.ElleYuruyor ?? false;
                Mark(e);
                break;
        }
    }

    void SetTarget(RemoteEntity e)
    {
        TargetId = e?.EntityId ?? 0;
        Mark(e);
    }

    /// Seçim halkasını bu varlığa taşır (null: halkayı kaldırır).
    void Mark(RemoteEntity e)
    {
        if (_marked != null && _marked != e && IsInstanceValid(_marked)) _marked.SetSelected(false);
        _marked = e;
        e?.SetSelected(true, RingColor(e));
    }

    /// Halka rengi: kırmızı düşman ırktan oyuncu, yeşil dost oyuncu ve parti arkadaşı, sarı canavar (boss turuncu),
    /// açık mavi NPC/tezgâh/sandık. 14 m'den uzaktaki hedefin halkası sönük (SelectionRing).
    Color RingColor(RemoteEntity e)
    {
        switch (e.Kind)
        {
            case EntityKind.Monster:
                return GameDB.Monster(e.TypeId)?.Boss == true ? SelectionRing.Boss : SelectionRing.Monster;
            case EntityKind.Player:
            {
                if (!Kale.Dostum(e)) return SelectionRing.Enemy;
                if (Client.Party != null)
                    foreach (var m in Client.Party.Members)
                        if (m.EntityId == e.EntityId) return SelectionRing.Party;
                return SelectionRing.Friend;
            }
            default:
                return SelectionRing.Npc;
        }
    }

    public void ClearTarget(bool tellServer = true)
    {
        Mark(null);
        TargetId = 0;
        Attacking = false;
        _pendingSkill = null;
        _interact = null;
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.AutoTarget = null;
        if (tellServer) Client.Attack(0);
    }

    // ---------------- Saldırı ve skill ----------------

    /// Saldırılabilir mi: canavar ya da (PvP haritasında, ikimiz de yeterli seviyedeyken) öbür ırktan oyuncu.
    /// Sunucu aynı kuralı uygular (server/internal/game/pvp.go); bu yalnız hedef seçimi için.
    public bool Hostile(RemoteEntity e)
    {
        if (e == null || !IsInstanceValid(e) || e.Dead) return false;
        // Düello maçında yalnız rakip (ırkı ve haritanın PvP ayarı fark etmez); arenada canavar yok.
        if (Client.InDuel) return e.Kind == EntityKind.Player && e.EntityId == Client.Duel.OpponentId;
        if (e.Kind == EntityKind.Monster) return true;
        // Kale Savaşı: başka klandan herkes ve (tahtı biz tutmuyorsak) kapalı kapılar; hazırlıkta kimse.
        if (Client.InCastle)
        {
            if (Client.Castle.Phase != 1) return false;
            if (e.Kind == EntityKind.Npc) return Kale.KapiVurulur(e);
            return e.Kind == EntityKind.Player && e.Team != 0 && !Kale.Dostum(e);
        }
        if (e.Kind != EntityKind.Player) return false;
        var my = Client.World?.Character?.Faction ?? Faction.None;
        if (my == Faction.None || e.Faction == Faction.None || e.Faction == my) return false;
        var me = LocalPlayer.Instance;
        if (me == null) return false;
        var map = GameDB.MapAt(me.Position.X, me.Position.Z);
        return map != null && map.Pvp && (Client.Me?.Level ?? 0) >= map.PvpMinLevel;
    }

    /// maxDist içindeki en yakın, bu türden canlı canavar (otomatik yürüyüş varınca seçsin diye). Canı tam olan (kimsenin
    /// dövüşmediği) önce gelir; yalnizBos: canı eksik olanlar hiç sayılmaz.
    public RemoteEntity EnYakinTur(string typeId, float maxDist, bool yalnizBos = false)
    {
        var liste = EnemiesByDistance(maxDist).FindAll(e => e.Kind == EntityKind.Monster && e.TypeId == typeId);
        var ben = LocalPlayer.Instance?.GlobalPosition ?? Vector3.Zero;
        // Dibimizdeki yaralı canavar büyük olasılıkla bizimle dövüşüyor (alan büyüsü): o da boşta sayılır.
        return liste.Find(e => e.Hp >= e.MaxHp || e.GlobalPosition.DistanceTo(ben) < 12) ?? (yalnizBos || liste.Count == 0 ? null : liste[0]);
    }

    /// Otomatik yürüyüş başlıyor: saldırıyı ve yürünen hedefi bırak (seçili hedef kalır).
    public void YuruyusBasliyor()
    {
        if (Attacking) StopAttack();
        _pendingSkill = null;
        _interact = null;
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.AutoTarget = null;
    }

    static void YuruyusuBirak()
    {
        if (OtoYuruyus.Instance is { Aktif: true } y) y.Birak();
    }

    float MyRange => GameDB.AttackRange(Client.World?.Character?.Class ?? CharacterClass.ClassNone);

    /// Saldır butonu: saldırıyorsa durdurur; değilse seçili canavara (yoksa en yakınına) saldırır.
    public void AttackButton()
    {
        if (Dead) return;
        if (Attacking)
        {
            StopAttack();
            return;
        }
        var t = Target;
        if (!Hostile(t))
        {
            t = NearestEnemy(25f);
            if (t == null)
            {
                GameUI.Instance?.Toast("Yakında saldırılacak düşman yok");
                return;
            }
            SetTarget(t);
        }
        StartAttack(t);
    }

    void StartAttack(RemoteEntity t)
    {
        YuruyusuBirak();
        Attacking = true;
        Client.Attack(t.EntityId);
        Chase();
    }

    /// Saldırıyı ve hedefe yürümeyi bırak; hedef seçili kalır (tekrar Saldır'a basınca devam eder).
    public void StopAttack()
    {
        Attacking = false;
        _pendingSkill = null;
        var me = LocalPlayer.Instance;
        if (me != null && me.AutoTarget != null && me.AutoTarget == Target) me.AutoTarget = null;
        Client.Attack(0);
    }

    /// En yakın saldırılabilir düşman (canavar; PvP haritasında öbür ırktan oyuncu; düelloda rakip), yoksa null.
    RemoteEntity NearestEnemy(float maxDist) => EnemiesByDistance(maxDist).Find(_ => true);

    /// maxDist içindeki saldırılabilir düşmanlar, en yakından uzağa.
    List<RemoteEntity> EnemiesByDistance(float maxDist)
    {
        var list = new List<RemoteEntity>();
        var me = LocalPlayer.Instance;
        if (me == null || WorldView.Instance == null) return list;
        var p = me.GlobalPosition;
        foreach (var e in WorldView.Instance.Entities)
            if (Hostile(e) && e.GlobalPosition.DistanceSquaredTo(p) <= maxDist * maxDist) list.Add(e);
        // Kale kapısı en sona: yakında rakip varken Saldır kapıya gitmesin.
        if (Client.InCastle)
        {
            list.Sort((a, b) => a.Kind != b.Kind ? (a.Kind == EntityKind.Npc ? 1 : -1)
                : a.GlobalPosition.DistanceSquaredTo(p).CompareTo(b.GlobalPosition.DistanceSquaredTo(p)));
            return list;
        }
        list.Sort((a, b) => a.GlobalPosition.DistanceSquaredTo(p).CompareTo(b.GlobalPosition.DistanceSquaredTo(p)));
        return list;
    }

    /// maxDist içinde saldırılabilir düşman var mı.
    public bool DusmanVar(float maxDist) => EnemiesByDistance(maxDist).Count > 0;

    /// Hedef butonu (Yavuz isteği 20.12.2026; klavyede Z/Tab): en yakın saldırılabilir düşmanı seçer, saldırmaz.
    /// Seçili hedef zaten en yakınsa (tekrar basınca) bir sonraki en yakına geçer. Uzaktaysa Saldır'a ya da skill'e
    /// basınca üstüne yürünür.
    public void SelectNearestEnemy()
    {
        if (Dead) return;
        var list = EnemiesByDistance(TargetSearchRange);
        if (list.Count == 0)
        {
            GameUI.Instance?.Toast("Yakında saldırılacak düşman yok");
            return;
        }
        int i = list.FindIndex(e => e.EntityId == TargetId);
        var t = list[(i + 1) % list.Count]; // seçili değilse (i = -1) en yakını
        if (t.EntityId == TargetId) return;
        if (Attacking) StopAttack();
        SetTarget(t);
    }

    const float TargetSearchRange = 30f;

    public void UseSkill(SkillDef sk)
    {
        if (Dead || sk == null) return;
        if (sk.Target == "yer" || sk.Area == "yer")
        {
            // Yere atılan büyü: ilk basış nişan alır, ikinci basış atar.
            if (Aiming != null && Aiming.Id == sk.Id) ConfirmAim();
            else BeginAim(sk);
            return;
        }
        if (Aiming != null) CancelAim();
        double wait = ReadyIn(sk.Id);
        if (wait > 0)
        {
            if (wait <= QueueWindow)
            {
                _queuedSkill = sk.Id;
                _queuedAt = Now;
            }
            return;
        }
        _queuedSkill = null;
        var t = Target;
        // Dost skill'leri (güçlendirme, iyileştirme) seçili dost oyuncuya, yoksa kendine; Diriltme ölmüş dosta.
        if (sk.Target == "kendi")
        {
            Client.UseSkill(sk.Id, 0);
            KlibiBaslat(sk);
            return;
        }
        if (sk.Target == "dost" || sk.Target == "olu_dost")
        {
            bool ally = t != null && t.Kind == EntityKind.Player && Kale.Dostum(t);
            if (sk.Target == "olu_dost" && (!ally || !t.Dead))
            {
                GameUI.Instance?.Toast("Ölmüş bir dost oyuncu seç");
                return;
            }
            Client.UseSkill(sk.Id, ally ? t.EntityId : 0);
            KlibiBaslat(sk);
            return;
        }
        bool needsTarget = sk.Area != "kendi_cevresi"; // hasar ve zayıflatma: seçili düşman
        if (needsTarget && (!Hostile(t) || t.Kind == EntityKind.Npc))
        {
            t = NearestEnemy(sk.Range + 10);
            if (t != null && t.Kind == EntityKind.Npc)
            {
                GameUI.Instance?.Toast("Kapı skill ile kırılmaz, Saldır'a bas");
                return;
            }
            if (t == null)
            {
                GameUI.Instance?.Toast("Önce bir hedef seç");
                return;
            }
            SetTarget(t);
        }
        // Seçili düşmana skill basıldı: skill'den sonra normal vuruşlar da ona devam etsin.
        if (needsTarget) YuruyusuBirak();
        if (needsTarget && !Attacking)
        {
            Attacking = true;
            Client.Attack(t.EntityId);
        }
        if (needsTarget && !InRange(t, sk.Range))
        {
            _pendingSkill = sk.Id; // yürü, varınca kullan
            Chase(sk.Range);
            return;
        }
        Client.UseSkill(sk.Id, t?.EntityId ?? 0);
        KlibiBaslat(sk);
    }

    /// Skill isteği gönderilince kendi karakterimizde klip hemen başlar (yalnız görsel; sunucunun "skill başladı"
    /// haberi ve vuruşu gelince aynı klip baştan başlamaz). Sunucunun reddedeceği bilinen durumda başlatılmaz:
    /// MP yetmiyor, sersem, donmuş ya da susturulmuş (bunlardan kurtaran Demir İrade sunucu haberiyle oynar).
    void KlibiBaslat(SkillDef sk)
    {
        var me = Client.Me;
        if (me == null || me.Dead || me.Mp < GameDB.SkillMp(sk)) return;
        foreach (var e in me.Effects)
            if (e == "sersem" || e == "don" || e == "susturma") return;
        // Yürürken basılan oku ve büyüyü sunucu durunca atar (okBeklet); klip de o zaman başlasın.
        bool durmali = sk.WeaponKind == "yay" ? sk.Id != "kacis_atisi"
            : sk.Class == CharacterClass.ClassMage && !sk.Duel && sk.Kind is "hasar" or "zayiflatma";
        if (durmali && LocalPlayer.Instance is { Yuruyor: true }) return;
        LocalPlayer.Instance?.View?.PlaySkill(sk.Id, true);
    }

    // ---------------- Yere atılan büyüler ----------------

    /// Nişan almaya başla: daire önce seçili düşmanın (yoksa menzildeki en yakın canavarın) üstüne,
    /// o da yoksa kameranın baktığı yöne konur.
    public void BeginAim(SkillDef sk)
    {
        var me = LocalPlayer.Instance;
        if (me == null || Dead) return;
        double left = CooldownLeft(sk.Id);
        if (left > 0)
        {
            GameUI.Instance?.Toast($"{sk.Name} {left:0.#} sn sonra hazır");
            return;
        }
        _pendingSkill = null;
        _atisBekliyor = false;
        Aiming = sk;
        var p = me.GlobalPosition;
        var t = Target;
        if (!Hostile(t) || !InRange(t, sk.Range)) t = NearestEnemy(sk.Range);
        if (t != null && InRange(t, sk.Range)) AimPoint = t.SunucuYeri;
        else
        {
            var fwd = Vector3.Forward;
            var cam = GetViewport().GetCamera3D();
            if (cam != null) fwd = -cam.GlobalBasis.Z;
            fwd.Y = 0;
            fwd = fwd.LengthSquared() > 0.001f ? fwd.Normalized() : Vector3.Forward;
            var q = p + fwd * Mathf.Min(sk.Range * 0.6f, 8f);
            AimPoint = new Vector3(q.X, WorldBuilder.GroundHeight(q.X, q.Z), q.Z);
        }
        UpdateAim();
    }

    public void CancelAim()
    {
        Aiming = null;
        _atisBekliyor = false;
        _aim?.HideAim();
    }

    /// Ekrandaki noktanın altındaki yere daireyi taşı. Yere denk gelmezse false.
    public bool AimAt(Vector2 screenPos)
    {
        if (Aiming == null) return false;
        var cam = GetViewport().GetCamera3D();
        if (cam == null) return false;
        if (!GroundUnder(cam, screenPos, out var hit)) return false;
        AimPoint = hit;
        UpdateAim();
        return true;
    }

    /// Daire menzildeyse büyüyü at; değilse uyar ve nişanda kal.
    public void ConfirmAim()
    {
        var sk = Aiming;
        if (sk == null) return;
        UpdateAim();
        if (!AimInRange)
        {
            _atisBekliyor = false;
            GameUI.Instance?.Toast($"Çok uzak: {sk.Name} en fazla {sk.Range:0} m uzağa atılır");
            return;
        }
        // Kilit bitmeden giden isteği sunucu geri çevirir ve atış boşa giderdi: nişan açık kalır, hazır olunca atılır.
        if (ReadyIn(sk.Id) > 0) { _atisBekliyor = true; return; }
        Client.UseSkillAt(sk.Id, AimPoint.X, AimPoint.Z);
        LocalPlayer.Instance?.FaceTowards(AimPoint);
        KlibiBaslat(sk);
        _castSkill = sk;
        _castPoint = AimPoint;
        CancelAim();
    }

    /// Yatay uzaklık (yükseklik sayılmaz; sunucu da öyle ölçer).
    float AimDistance()
    {
        var me = LocalPlayer.Instance;
        if (me == null) return float.MaxValue;
        var a = me.GlobalPosition; var b = AimPoint;
        return new Vector2(a.X - b.X, a.Z - b.Z).Length();
    }

    void UpdateAim()
    {
        var me = LocalPlayer.Instance;
        if (Aiming == null || me == null || _aim == null) return;
        AimInRange = AimDistance() <= Aiming.Range;
        _aim.ShowAim(me.GlobalPosition, Aiming.Range, AimPoint, Aiming.Radius, GroundAim.ElementColor(Aiming.Element), AimInRange);
    }

    /// Kameradan ekran noktasına giden ışının araziye değdiği yer.
    static bool GroundUnder(Camera3D cam, Vector2 screenPos, out Vector3 hit)
    {
        var from = cam.ProjectRayOrigin(screenPos);
        var dir = cam.ProjectRayNormal(screenPos);
        hit = Vector3.Zero;
        float step = 0.5f, prev = 0f;
        for (float d = 0; d < 300f; d += step)
        {
            var q = from + dir * d;
            if (q.Y <= WorldBuilder.GroundHeight(q.X, q.Z))
            {
                float lo = prev, hi = d;
                for (int i = 0; i < 12; i++)
                {
                    float mid = (lo + hi) / 2;
                    var m = from + dir * mid;
                    if (m.Y <= WorldBuilder.GroundHeight(m.X, m.Z)) hi = mid; else lo = mid;
                }
                hit = from + dir * hi;
                return true;
            }
            prev = d;
            if (d > 40f) step = 1f;
        }
        return false;
    }

    /// Otomatik test için: dünyadaki bir noktayı ekranda göster.
    public Vector2 ScreenOf(Vector3 world) => GetViewport().GetCamera3D()?.UnprojectPosition(world) ?? Vector2.Zero;

    bool InRange(RemoteEntity t, float range)
    {
        var me = LocalPlayer.Instance;
        if (me == null || t == null) return false;
        var a = me.GlobalPosition; var b = t.GlobalPosition;
        a.Y = b.Y = 0;
        return a.DistanceTo(b) <= range + t.Radius + 0.3f;
    }

    void Chase(float range = -1)
    {
        var t = Target;
        var me = LocalPlayer.Instance;
        if (t == null || me == null) return;
        if (range < 0) range = MyRange;
        if (InRange(t, range)) return;
        me.AutoTarget = t;
        me.AutoStop = System.Math.Max(range + t.Radius - 0.6f, 1.0f);
    }

    /// İksir: tür "hp" veya "mp"; çantadan eksiği kapatmaya yeten en küçük iksiri, yetecek olan yoksa en büyüğünü içer.
    public void DrinkPotion(bool hp)
    {
        if (Dead || Now < _potionUntil) return;
        if (Client.InDuel)
        {
            // Düello maçı: turnuvanın verdiği iksirler (sunucu sayar, çanta kullanılmaz).
            if (PotionCount(hp) <= 0) { GameUI.Instance?.Toast(hp ? "Maç can iksirin kalmadı" : "Maç mana iksirin kalmadı"); return; }
            Client.DuelPotion(!hp);
            _potionUntil = Now + 0.5;
            return;
        }
        var ben = Client.Me;
        int slot = IksirYuvasi(Client.Inventory, hp, ben == null ? 0 : hp ? ben.MaxHp - ben.Hp : ben.MaxMp - ben.Mp);
        if (slot < 0)
        {
            GameUI.Instance?.Toast(hp ? "Can iksirin yok" : "Mana iksirin yok");
            return;
        }
        Client.UseItem(slot);
        _potionUntil = Now + 0.5;
    }

    public int PotionCount(bool hp)
    {
        if (Client.InDuel) return hp ? Client.Duel.HpPotions : Client.Duel.MpPotions;
        int n = 0;
        var inv = Client.Inventory;
        if (inv == null) return 0;
        foreach (var s in inv.Items)
        {
            var it = GameDB.Item(s.ItemId);
            if (it != null && it.Type == "iksir" && (hp ? it.HealHp > 0 : it.HealMp > 0)) n += s.Count;
        }
        return n;
    }

    /// Çantadaki iksirlerin toplam dolduracağı can (ya da mana).
    public static long IksirGucu(InventoryState inv, bool hp)
    {
        long n = 0;
        if (inv == null) return 0;
        foreach (var s in inv.Items)
            if (GameDB.Item(s.ItemId) is { Type: "iksir" } it) n += (long)(hp ? it.HealHp : it.HealMp) * s.Count;
        return n;
    }

    /// İçilecek iksirin çanta yuvası (yoksa -1): eksiği kapatan en küçüğü, kapatan yoksa en büyüğü.
    /// Hep en küçüğü içmek, çantada 700'lük iksir dururken bekleme süresini 60'lıkla harcatıp öldürüyordu.
    public static int IksirYuvasi(InventoryState inv, bool hp, int eksik)
    {
        if (inv == null) return -1;
        int best = -1, bestHeal = 0;
        foreach (var s in inv.Items)
        {
            var it = GameDB.Item(s.ItemId);
            if (it == null || it.Type != "iksir") continue;
            int heal = hp ? it.HealHp : it.HealMp;
            if (heal <= 0) continue;
            bool iyi = best < 0 || (heal >= eksik ? bestHeal < eksik || heal < bestHeal : heal > bestHeal);
            if (iyi) (best, bestHeal) = (s.Slot, heal);
        }
        return best;
    }

    // ---------------- Her kare ----------------

    public override void _Process(double delta)
    {
        if (Client.State != ClientState.InWorld) return;
        var me = LocalPlayer.Instance;
        if (me == null) return;
        if (_kopanHedef != 0) KopandanDevam();
        if (Aiming != null) UpdateAim(); // oyuncu yürürken menzil halkası da gelsin
        if (_atisBekliyor && ReadyIn(Aiming.Id) <= 0) ConfirmAim();

        // Hedef kayboldu/öldü.
        if (TargetId != 0)
        {
            var t = Target;
            if (t == null || (t.Dead && (t.Kind == EntityKind.Monster || (Attacking && t.Kind == EntityKind.Player))))
            {
                if (t != null && t == _marked) Mark(null);
                TargetId = 0;
                Attacking = false;
                _pendingSkill = null;
                if (me.AutoTarget != null && me.AutoTarget == t) me.AutoTarget = null;
            }
        }

        // NPC/tezgâh/sandık halkası: kaybolunca ya da uzaklaşınca kalksın.
        if (_marked != null && TargetId == 0)
        {
            if (!IsInstanceValid(_marked)) _marked = null;
            else if (_interact == null)
            {
                var a = me.GlobalPosition; var b = _marked.GlobalPosition;
                a.Y = b.Y = 0;
                if (a.DistanceSquaredTo(b) > 18f * 18f) Mark(null);
            }
        }

        // Oyuncu yolda joystick'le başka yere yürürse vazgeçmiştir; yoksa parmağını kaldırınca karakter geri dönüyordu.
        if (!me.ElleYuruyor) _elleBasladi = false;
        else if (!_elleBasladi) _interact = null;

        // Sandık/NPC'ye yürü ve varınca etkileş.
        if (_interact != null)
        {
            if (!IsInstanceValid(_interact)) _interact = null;
            else
            {
                // Geçit taşının üstüne kadar yürü: sunucu üstüne basınca ışınlar.
                float need = _interact.Kind == EntityKind.Chest ? 2.5f
                    : _interact.Kind == EntityKind.Stall ? 4.0f
                    : _interact.TypeId == "hazine" ? 1.0f
                    : _interact.TypeId == GateView.TypeId ? 3.0f : GameDB.ShopRange - 1.5f;
                var a = me.GlobalPosition; var b = _interact.GlobalPosition;
                a.Y = b.Y = 0;
                if (a.DistanceTo(b) <= need + 0.3f)
                {
                    me.AutoTarget = null;
                    Interact(_interact);
                    _interact = null;
                }
                else
                {
                    me.AutoTarget = _interact;
                    me.AutoStop = need - 0.3f;
                }
            }
        }

        // Kilit bitmek üzereyken basılan skill: hazır olunca kullan.
        if (_queuedSkill != null)
        {
            if (Dead || Now - _queuedAt > QueueWindow + 0.35) _queuedSkill = null;
            else if (ReadyIn(_queuedSkill) <= 0)
            {
                var q = GameDB.Skill(_queuedSkill);
                _queuedSkill = null;
                UseSkill(q);
            }
        }

        // Bekleyen skill: menzile girince kullan.
        if (_pendingSkill != null && Target != null)
        {
            var sk = GameDB.Skill(_pendingSkill);
            // Yolda başka skill kullanıldıysa kilit bitsin; yoksa sunucu geri çevirir ve skill kaybolur.
            if (sk != null && ReadyIn(sk.Id) <= 0 && InRange(Target, sk.Range))
            {
                Client.UseSkill(sk.Id, TargetId);
                KlibiBaslat(sk);
                _pendingSkill = null;
            }
        }

        // Hedef kaçarsa peşinden git (saldırıyorsak ve joystick kullanılmıyorsa).
        if (Attacking && TargetId != 0 && _interact == null && Now > _nextChase && me.MoveInput.LengthSquared() < 0.01f)
        {
            _nextChase = Now + 0.3;
            var t = Target;
            if (Hostile(t) && !InRange(t, MyRange)) Chase();
        }
        // Hedefe dön.
        var tt = Target;
        if (Attacking && Hostile(tt) && me.AutoTarget == null && me.MoveInput.LengthSquared() < 0.01f)
            me.FaceTowards(tt.GlobalPosition);
    }

    /// Bir NPC'ye ya da pazar tezgâhına varıldı (dükkân, banka, geçit...). Hangi pencerenin açılacağına
    /// arayüz karar verir (HudScreen.OnNpcInteracted); savaş kodu arayüzü tanımaz.
    public static event System.Action<RemoteEntity> NpcInteracted;

    void Interact(RemoteEntity e)
    {
        if (e.Kind == EntityKind.Chest) Client.OpenChest(e.EntityId);
        else NpcInteracted?.Invoke(e);
    }

    /// NPC'nin yakınında mıyız (dükkân/pazar penceresi açıkken uzaklaşınca kapansın diye).
    /// Menzildeki en yakın typeId türünde NPC (yoksa null).
    public RemoteEntity NearestNpc(string typeId)
    {
        var me = LocalPlayer.Instance;
        if (me == null || WorldView.Instance == null) return null;
        RemoteEntity best = null;
        float bd = GameDB.ShopRange + 1f;
        foreach (var e in WorldView.Instance.Entities)
        {
            if (e.Kind != EntityKind.Npc || e.TypeId != typeId) continue;
            var a = me.GlobalPosition; var b = e.GlobalPosition;
            a.Y = b.Y = 0;
            float d = a.DistanceTo(b);
            if (d <= bd) { bd = d; best = e; }
        }
        return best;
    }

    public bool NearNpc(string typeId)
    {
        var me = LocalPlayer.Instance;
        if (me == null || WorldView.Instance == null) return false;
        foreach (var e in WorldView.Instance.Entities)
        {
            if (e.Kind != EntityKind.Npc || e.TypeId != typeId) continue;
            var a = me.GlobalPosition; var b = e.GlobalPosition;
            a.Y = b.Y = 0;
            if (a.DistanceTo(b) <= GameDB.ShopRange + 1f) return true;
        }
        return false;
    }
}
