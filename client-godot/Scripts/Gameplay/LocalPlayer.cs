// Kendi karakterimiz. Hareketi istemcide anında uygular (gecikmesiz his), konumu
// saniyede 10 kez sunucuya bildirir. Sunucu reddederse (PositionCorrection) geri çekilir.
//
// Telefonda: ekran joystick'i (VirtualJoystick) MoveInput'u doldurur. Bilgisayarda: WASD / ok tuşları.

using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class LocalPlayer : Node3D
{
    public static LocalPlayer Instance { get; private set; }

    /// Ekran joystick'i buraya yazar (-1..1). Y = ileri.
    public Vector2 MoveInput;
    Google.Protobuf.Collections.RepeatedField<string> _shownFx;
    PlayerState _shownState;
    PvpIsaret _pvp;
    /// Kendi etkilerimizin bitiş zamanları (başın üstünde ve HUD'da kalan süre).
    public readonly EtkiSureleri Sureler = new();

    public float SendInterval = 0.1f;

    /// Joystick kullanılmıyorken buna doğru yürünür (hedef, sandık, NPC). AutoStop metre kala durur.
    public Node3D AutoTarget;
    public readonly Dolasma Dolasma = new();
    public float AutoStop = 2f;

    public CharacterView View { get; private set; }
    public NameTag Tag { get; private set; }
    public bool Active { get; private set; }
    /// Çağrılmış yardımcı (peri); yoksa null.
    public CompanionView Companion { get; private set; }

    float _speed = 5f;
    float _sendTimer;
    bool _wasMoving;
    /// Son karede yer değiştirdi mi (sunucuya da böyle bildirildi).
    public bool Yuruyor => _wasMoving;
    /// Oyuncu şu an joystick ya da klavyeyle kendisi mi yürüyor (otomatik yürüyüş sayılmaz).
    public bool ElleYuruyor { get; private set; }
    Vector2 _min, _max;

    GameClient Client => NetworkManager.Instance.Client;

    public override void _EnterTree()
    {
        Instance = this;
        if (View == null)
        {
            View = new CharacterView { Name = "View", Yuruyus = CharacterView.YuruyusTuru.Kendi };
            AddChild(View);
            Tag = new NameTag { Name = "Tag", Oncelikli = true };
            AddChild(Tag);
            View.Kayar = true;
            View.Etiket = Tag;
        }
        Client.OnCorrection += HandleCorrection;
        Client.OnStateChanged += HandleState;
        Client.OnInventory += HandleInventory;
        Client.OnCompanionPickup += HandlePickup;
        Client.OnClanInfo += HandleClan;
    }

    /// Peri sandığı topladı: sandığa uçup ışık saçar.
    void HandlePickup(CompanionPickup p)
    {
        if (Companion == null || p.Position == null) return;
        Companion.FlyTo(new Vector3(p.Position.X, Terrain.Height(p.Position.X, p.Position.Z), p.Position.Z));
    }

    /// Seviye atlayınca karakterin çevresinde altın ışık.
    void SeviyeIsigi(int seviye, System.Collections.Generic.List<SkillDef> acilan)
    {
        if (Visible && View != null) ElementFx.SeviyeAtladi(this, View.NameTagHeight - 0.35f);
    }

    public override void _Ready()
    {
        // Olaylar sahneye bundan sonra eklenir (Main.cs).
        Callable.From(() => { if (IsInstanceValid(this) && Olaylar.Instance != null) Olaylar.Instance.SeviyeAtladi += SeviyeIsigi; }).CallDeferred();
        Visible = false;
        if (Client.State == ClientState.InWorld) Spawn();
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (Olaylar.Instance != null) Olaylar.Instance.SeviyeAtladi -= SeviyeIsigi;
        if (NetworkManager.Instance == null) return;
        Client.OnCorrection -= HandleCorrection;
        Client.OnStateChanged -= HandleState;
        Client.OnInventory -= HandleInventory;
        Client.OnCompanionPickup -= HandlePickup;
        Client.OnClanInfo -= HandleClan;
    }

    /// Kuşanılan silah ya da giyilen eşya değişince karakterin üstündeki modeller de değişir.
    void HandleInventory(InventoryState inv)
    {
        var (id, plus) = EquippedWeapon(inv);
        View?.SetWeapon(id, plus);
        View?.SetGear(GameDB.VisibleGear(inv));
    }

    /// Kuşanılan silahın kodu ve artısı (ışıltı için).
    static (string id, int plus) EquippedWeapon(InventoryState inv)
    {
        if (inv == null) return ("", 0);
        foreach (var e in inv.Equipped)
            if (e.Slot == EquipSlot.EquipWeapon) return (e.ItemId, e.Plus);
        return ("", 0);
    }

    void HandleState(ClientState s)
    {
        if (s == ClientState.InWorld && (!Active || Client.YeniOturum)) Spawn();   // sunucu yeniden başladıysa karakter de yeni
        if (s == ClientState.Disconnected)
        {
            Active = false;
            Visible = false;
        }
    }

    void Spawn()
    {
        var w = Client.World;
        // Sunucunun izin verdiği hızın biraz altında kal ki düzeltme yemeyelim.
        _speed = w.MoveSpeed * 0.95f;
        _min = new Vector2(w.MapMin.X, w.MapMin.Z);
        _max = new Vector2(w.MapMax.X, w.MapMax.Z);
        Position = RemoteEntity.Ground(w.Position.X, w.Position.Z);
        Rotation = new Vector3(0, Mathf.DegToRad(w.Yaw), 0);
        View.Setup(w.Character.Class, w.Character.Faction);
        var (wpn, wplus) = EquippedWeapon(Client.Inventory);
        View.SetWeapon(wpn, wplus);
        View.SetGear(GameDB.VisibleGear(Client.Inventory));
        Tag.SetHeight(View.NameTagHeight);
        Tag.Set(w.Character.Name, Irk.DostAdi);   // kendi ırkımız mavi
        Tag.SetClassIcon(Simge.Sinif(w.Character.Class), new Color(0.85f, 1f, 0.85f));
        HandleClan(Client.Clan);
        if (_pvp == null) { _pvp = new PvpIsaret { Name = "PvpIsaret" }; AddChild(_pvp); }
        _pvp.Setup(View, w.Character.Faction);
        MoveInput = Vector2.Zero;
        AutoTarget = null;
        _wasMoving = false;
        Active = true;
        Visible = true;
        CameraRig.Instance?.SnapBehind(Rotation.Y);
        CameraRig.Instance?.Inis(2.8f);
    }

    void HandleCorrection(PositionCorrection c)
    {
        var far = new Vector2(Position.X - c.Position.X, Position.Z - c.Position.Z).Length() > 50f;
        Position = RemoteEntity.Ground(c.Position.X, c.Position.Z);
        Rotation = new Vector3(0, Mathf.DegToRad(c.Yaw), 0);
        if (far) // geçitle başka haritaya ya da şehre ışınlandık
        {
            AutoTarget = null;
            CameraRig.Instance?.SnapBehind(Rotation.Y);
            CameraRig.Instance?.Inis(1.8f);   // yalnız harita değiştiyse oynar (yükleme ekranı açılır)
        }
    }

    public override void _Process(double delta)
    {
        if (!Active || Client.State != ClientState.InWorld) return;
        float dt = (float)delta;

        Vector2 input = MoveInput;
        if (input.LengthSquared() < 0.01f && !GameUI.IsTyping) input = KeyboardInput();
        input = input.LimitLength(1f);
        if (WorldBuilder.YuklemeEkraniAcik) input = Vector2.Zero;   // harita kuruluyor
        if (FotoModu.Acik) input = Vector2.Zero;   // fotoğraf modunda WASD serbest kamerayı yürütür
        // Sersem, donmuş ya da kafesteyken yürünmez (sunucu da kabul etmez); etkiler adın üstünde görünür.
        var fx = Client.Me?.Effects;
        if (GameTexts.Immobile(fx)) input = Vector2.Zero;
        if (Client.Me != null && Client.Me != _shownState)
        {
            _shownState = Client.Me;
            Sureler.Guncelle(Client.Me, Client.Me.Effects, Client.Me.EffectMs, Client.Me.EffectPausedMs);
            Tag.SetTitle(Client.Me.Title);
        }
        if (fx != null && !fx.Equals(_shownFx))
        {
            _shownFx = fx;
            Tag.SetEffects(fx, Sureler);
            ElementFx.DonKabugu(this, fx.Contains("don"), View.NameTagHeight - 0.35f);   // donmuşken buz kabuğu
            DurumIsaretleri.Uygula(this, fx, View.NameTagHeight - 0.35f, Client.Me?.Dead ?? false);   // buff/debuff işaretleri
        }
        bool dead = Client.Me?.Dead ?? false;
        View.SetDead(dead);
        // Binek: sunucunun bildirdiği bineğe bin/in; binekteyken hız bineğin katı.
        var mount = dead ? null : GameDB.Mount(Client.Mounts?.Active);
        View.SetMount(mount?.Model);
        // Yardımcı (peri): çağrılıysa omzunun yanında uçar; ölünce görünmez.
        Companion = CompanionView.Sync(this, Companion, dead ? null : Client.Mounts?.Companion, View, () => View.MountLift);
        if (View.MountModel != _shownMount)
        {
            _shownMount = View.MountModel;
            Tag.SetHeight(View.NameTagHeight + View.MountLift);
        }
        float speed = _speed * (mount != null && mount.Speed > 1f ? mount.Speed : 1f);
        // Yavaşlatma (Atılım, Yer Sarsıntısı, Halsizlik): oranı sunucu bildirir. Eksi: hızlanma (kuledeki Rüzgâr Çizmesi).
        speed *= 1f - Mathf.Clamp((Client.Me?.SlowPct ?? 0) / 100f, -1f, 1f);
        if (dead) input = Vector2.Zero;
        bool moving = input.LengthSquared() > 0.01f;
        var oto = OtoYuruyus.Instance;
        ElleYuruyor = moving;
        if (moving)   // oyuncu kendisi yürüyor
        {
            AutoTarget = null;
            if (oto != null && oto.Aktif) oto.Birak();
        }
        // Otomatik yürüyüş: bir hedefe (canavar, NPC) yürünüyorsa o önce gelir.
        Vector2? nokta = !moving && AutoTarget == null && !dead && !GameTexts.Immobile(fx) && !WorldBuilder.YuklemeEkraniAcik
            ? oto?.SiradakiNokta(new Vector2(Position.X, Position.Z)) : null;

        if (!moving && AutoTarget != null && !dead)
        {
            if (!IsInstanceValid(AutoTarget)) AutoTarget = null;
            else
            {
                var to = AutoTarget.GlobalPosition - Position;
                to.Y = 0;
                float dist = to.Length();
                if (dist <= AutoStop) AutoTarget = null;
                else if (Dolasma.Nokta(new Vector2(Position.X, Position.Z), AutoTarget, AutoStop, dt) is Vector2 ara)
                {
                    // Önü açıksa hedefin kendisi, değilse engelin çevresinden dolaşan yolun sıradaki noktası.
                    var yon = new Vector3(ara.X - Position.X, 0, ara.Y - Position.Z);
                    float araUzak = yon.Length();
                    if (araUzak > 0.01f) Adim(yon / araUzak, Mathf.Min(speed * dt, Mathf.Min(araUzak, dist - AutoStop)), dt);
                    moving = true;
                }
            }
        }
        else if (nokta is Vector2 n)
        {
            var to = new Vector3(n.X - Position.X, 0, n.Y - Position.Z);
            float dist = to.Length();
            if (dist > 0.01f)
            {
                Adim(to / dist, Mathf.Min(speed * dt, dist), dt);
                moving = true;
                // Kamera yavaşça arkaya geçsin; oyuncu parmağıyla çeviriyorsa ona bırakır.
                CameraRig.Instance?.ArkayaDon(Rotation.Y, dt);
            }
        }
        else if (moving)
        {
            // Kameraya göre yön: joystick yukarı = kameranın baktığı yön.
            var cam = GetViewport().GetCamera3D();
            Vector3 fwd = Vector3.Forward, right = Vector3.Right;
            if (cam != null)
            {
                var b = cam.GlobalTransform.Basis;
                fwd = new Vector3(-b.Z.X, 0, -b.Z.Z).Normalized();
                right = new Vector3(b.X.X, 0, b.X.Z).Normalized();
            }
            Vector3 dir = fwd * input.Y + right * input.X;
            var p = Blocked(ClampToMap(Position + dir * (speed * dt))); // joystick az itilirse yavaş yürür
            Position = RemoteEntity.Ground(p.X, p.Z);
            if (dir.LengthSquared() > 0.0001f)
            {
                float yaw = Mathf.Atan2(dir.X, dir.Z); // +Z ileri kuralı
                Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, 1f - Mathf.Exp(-20f * dt)), 0);
            }
        }

        else
        {
            // Duruyor: arazi sonradan hesaplanınca da ayağı yere bassın.
            float gy = WorldBuilder.GroundHeight(Position.X, Position.Z);
            if (Mathf.Abs(Position.Y - gy) > 0.01f) Position = new Vector3(Position.X, gy, Position.Z);
        }

        _sendTimer += dt;
        // Hareket ederken 10 Hz, durunca bir kez "durdum" gönder.
        if ((moving && _sendTimer >= SendInterval) || moving != _wasMoving || (_yawDirty && _sendTimer >= 0.3f))
        {
            _yawDirty = false;
            _sendTimer = 0;
            float yawDeg = Mathf.PosMod(Mathf.RadToDeg(Rotation.Y), 360f);
            Client.SendMove(Position.X, Position.Z, yawDeg, moving);
        }
        _wasMoving = moving;
    }

    /// Verilen yönde bir adım at ve o yöne dön (hedefe ya da otomatik yürüyüşte noktaya giderken).
    void Adim(Vector3 dir, float step, float dt)
    {
        var p = Blocked(ClampToMap(Position + dir * step));
        Position = RemoteEntity.Ground(p.X, p.Z);
        float yaw = Mathf.Atan2(dir.X, dir.Z);
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, 1f - Mathf.Exp(-20f * dt)), 0);
    }

    /// Dağın dik yamacına, uçuruma ya da sura yürünmez (sunucu da aynı hesapla denetler, Terrain.cs).
    /// Önü kapalıysa duvar boyunca kayar: önce iki eksende, sonra istenen yönden 25°, 50°, 75° sapan yönlerde
    /// (o yöndeki payı kadar kısa adımla) dener. Yürünemezlik 2 m'lik karelerden geldiği için eğri duvarlar,
    /// bina köşeleri ve çapraz yamaçlar basamak basamaktır; yalnız eksenlerde kaymak orada karakteri durduruyordu.
    static readonly float[] SlideAngles = { 25f, -25f, 50f, -50f, 75f, -75f };

    /// Yol açık mı: arazi ve (Kale Savaşı'nda) kapalı kapılar, başkasının kampı.
    static bool Acik(Vector3 a, Vector3 b) => Terrain.PathWalkable(a.X, a.Z, b.X, b.Z) && Kale.Gecilir(a, b);

    Vector3 Blocked(Vector3 p)
    {
        var o = Position;
        if (!Terrain.Walkable(o.X, o.Z)) return p;                 // yürünemeyen yerde kaldıysa çıkabilsin
        if (Acik(o, p)) return p;
        var d = new Vector2(p.X - o.X, p.Z - o.Z);
        if (d.LengthSquared() < 1e-8f) return o;
        // Eksenler: hangisi isteğe daha yakınsa önce o.
        bool xFirst = Mathf.Abs(d.X) >= Mathf.Abs(d.Y);
        for (int k = 0; k < 2; k++)
        {
            bool useX = (k == 0) == xFirst;
            var q = useX ? new Vector3(p.X, p.Y, o.Z) : new Vector3(o.X, p.Y, p.Z);
            if ((useX ? Mathf.Abs(d.X) : Mathf.Abs(d.Y)) > 0.3f * d.Length() && Acik(o, q)) return q;
        }
        foreach (float deg in SlideAngles)
        {
            float a = Mathf.DegToRad(deg);
            var r = d.Rotated(a) * Mathf.Cos(a);
            var q = new Vector3(o.X + r.X, p.Y, o.Z + r.Y);
            if (Acik(o, q)) return q;
        }
        return o;
    }

    /// Bulunduğumuz haritanın sınırları içinde tut (geçitle başka haritaya geçince sınırlar değişir).
    Vector3 ClampToMap(Vector3 p)
    {
        Vector2 min = _min, max = _max;
        var m = GameDB.MapAt(Position.X, Position.Z);
        if (m != null)
        {
            min = new Vector2(m.Min.X, m.Min.Z);
            max = new Vector2(m.Max.X, m.Max.Z);
        }
        p.X = Mathf.Clamp(p.X, min.X, max.X);
        p.Z = Mathf.Clamp(p.Z, min.Y, max.Y);
        return p;
    }

    /// Durduğu yerde bir noktaya dön (hedefe bakmak için).
    public void FaceTowards(Vector3 target)
    {
        var d = target - Position;
        d.Y = 0;
        if (d.LengthSquared() < 0.01f) return;
        float yaw = Mathf.Atan2(d.X, d.Z);
        float k = 1f - Mathf.Exp(-12f * (float)GetProcessDeltaTime());
        float before = Rotation.Y;
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, k), 0);
        if (Mathf.Abs(Mathf.AngleDifference(before, yaw)) > 0.2f) _yawDirty = true;
    }

    bool _yawDirty;
    string _shownMount;

    static Vector2 KeyboardInput()
    {
        float x = (Key(Godot.Key.D) || Key(Godot.Key.Right) ? 1 : 0) - (Key(Godot.Key.A) || Key(Godot.Key.Left) ? 1 : 0);
        float y = (Key(Godot.Key.W) || Key(Godot.Key.Up) ? 1 : 0) - (Key(Godot.Key.S) || Key(Godot.Key.Down) ? 1 : 0);
        return new Vector2(x, y);
    }

    static bool Key(Key k) => Input.IsPhysicalKeyPressed(k);

    /// Kendi adımızın altında klan adı (ClanInfo gelince; klansızsa boş).
    void HandleClan(ClanInfo ci) => Tag?.SetClan(ci != null && ci.InClan ? ci.Name : "");
}
