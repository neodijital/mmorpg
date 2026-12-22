// Kutu açma (Hazinedar) ve eşya yükseltme (Demirci) efekti.
// Sonuç hemen gösterilmez: önce ~1,6 sn'lik bir efekt oynar (kutu titrer, ışık toplar; demirci çekici eşyaya
// üç kez iner), sonra parlamayla sonuç kartı açılır. Sunucunun cevabı efekt bitmeden gelirse beklenir;
// efekt bittiğinde cevap hâlâ gelmemişse efekt cevap gelene kadar sürer.
// Sunucu da sonucu ele veren sohbet satırını ve duyuruyu aynı süre kadar geciktirir (server/internal/game/delayed.go).
//
// Kutunun kendisi Meshy'de üretilmiş ganimet sandığı modelidir (Canavarlar/sandik.glb), kutunun rengine boyanır.
// Işınlar, kıvılcımlar, alevler ve çekiç kodla çizilir (ek doku yok, telefonda hafif).

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class RevealFx : Control
{
    public static RevealFx Instance { get; private set; }

    /// Efekt süresi: sonuç en erken bu kadar sonra gösterilir.
    public const double Duration = 1.6;
    const double Timeout = 10;
    /// Demirci çekicinin indiği anlar.
    static readonly double[] Hits = { 0.42, 0.92, 1.42 };

    enum Mode { None, Box, Upgrade }

    Mode _mode;
    double _t, _revealAt = -1;
    int _nextHit;
    bool _revealed;
    string _itemId;
    int _plus;
    BoxOpened _box;
    UpgradeResponse _up;
    TaskCompletionSource<bool> _shown;

    ColorRect _dim, _flash;
    FxCanvas _fx;
    ToolCanvas _tools;
    Control _stage;
    SubViewportContainer _chestView;
    Node3D _chest;
    OmniLight3D _chestLight;
    TextureRect _icon;
    Label _caption, _big;
    PanelContainer _card;
    VBoxContainer _cardBody;
    Label _cardTitle;
    Button _ok;

    public bool Busy => _mode != Mode.None;

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        _dim = UiKit.Fill(new ColorRect { Color = new Color(0.02f, 0.02f, 0.04f, 0.78f), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_dim);

        _fx = UiKit.Fill(new FxCanvas { MouseFilter = MouseFilterEnum.Ignore });
        _fx.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        AddChild(_fx);
        _tools = UiKit.Fill(new ToolCanvas { Fx = _fx, MouseFilter = MouseFilterEnum.Ignore });

        // Kutu/eşyanın durduğu sahne (ekranın üst-ortası).
        _stage = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(560, 560) };
        AddChild(_stage);

        _chestView = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore };
        _stage.AddChild(_chestView);
        UiKit.Fill(_chestView);
        BuildChestScene();

        _icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(220, 220),
        };
        _stage.AddChild(_icon);
        AddChild(_tools); // çekiç eşyanın üstünde

        _caption = UiKit.Label(this, "", UiTheme.FontLarge, UiTheme.Text, HorizontalAlignment.Center);
        Outline(_caption, 10);
        _big = UiKit.Label(this, "", UiTheme.FontLarge + 40, UiTheme.Accent, HorizontalAlignment.Center);
        Outline(_big, 16);

        _flash = UiKit.Fill(new ColorRect { Color = new Color(1, 0.97f, 0.85f, 0), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_flash);

        _card = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(980, 0) };
        var cs = UiTheme.Box(UiTheme.PanelLight, 36);
        cs.BorderColor = UiTheme.Accent;
        cs.SetBorderWidthAll(4);
        _card.AddThemeStyleboxOverride("panel", cs);
        AddChild(_card);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        _card.AddChild(v);
        _cardTitle = UiKit.Label(v, "", UiTheme.FontLarge, UiTheme.Accent, HorizontalAlignment.Center);
        _cardBody = new VBoxContainer();
        _cardBody.AddThemeConstantOverride("separation", 10);
        v.AddChild(_cardBody);
        _ok = UiKit.Button(v, "Tamam", Close, UiTheme.AccentDark, UiTheme.FontNormal, 96);
        _card.Visible = false;
    }

    static void Outline(Label l, int size)
    {
        l.AddThemeConstantOverride("outline_size", size);
        l.AddThemeColorOverride("font_outline_color", Colors.Black);
    }

    void BuildChestScene()
    {
        var vp = new SubViewport
        {
            TransparentBg = true,
            OwnWorld3D = true,
            Size = new Vector2I(560, 560),
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenParentVisible,
        };
        _chestView.AddChild(vp);
        var cam = new Camera3D { Fov = 34 };
        vp.AddChild(cam);
        cam.Position = new Vector3(0, 0.95f, 1.85f);
        cam.LookAtFromPosition(cam.Position, new Vector3(0, 0.3f, 0), Vector3.Up);
        var sun = new DirectionalLight3D { LightEnergy = 1.1f };
        vp.AddChild(sun);
        sun.RotationDegrees = new Vector3(-50, 30, 0);
        _chestLight = new OmniLight3D { LightColor = new Color(1f, 0.8f, 0.4f), OmniRange = 3f, LightEnergy = 0 };
        vp.AddChild(_chestLight);
        _chestLight.Position = new Vector3(0, 0.9f, 0.7f);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.55f, 0.5f, 0.45f),
            AmbientLightEnergy = 1f,
        };
        vp.AddChild(new WorldEnvironment { Environment = env });
        _chest = new Node3D();
        vp.AddChild(_chest);
    }

    void SetChestModel(string boxId)
    {
        foreach (var c in _chest.GetChildren()) c.QueueFree();
        if (MonsterView.LoadModel("sandik") is not PackedScene ps)
        {
            _chestView.Visible = false;
            return;
        }
        var m = ps.Instantiate<Node3D>();
        _chest.AddChild(m);
        // Kutunun rengine boya: bronz olduğu gibi, gümüş soğuk, altın sarı.
        if (boxId != null && boxId.Contains("altin")) MonsterView.Tint(m, new Color(1.45f, 1.15f, 0.5f));
        else if (boxId != null && boxId.Contains("gumus")) MonsterView.Tint(m, new Color(1.05f, 1.15f, 1.35f));
        _chestView.Visible = true;
    }

    // ------------------------------------------------------------ Başlatma ve sonuç

    /// Hazinedar'da "Aç": kutu titremeye başlar; sonuç ResolveBox ile gelir.
    public void PlayBox(string boxId)
    {
        Start(Mode.Box, boxId, 0);
        SetChestModel(boxId);
        _icon.Visible = !_chestView.Visible;
        _icon.Texture = GameDB.ItemIcon(boxId);
        _caption.Text = $"{GameDB.ItemName(boxId)} açılıyor...";
        var c = BoxColor(boxId);
        _fx.Glow = c;
        _chestLight.LightColor = c;
    }

    /// Sunucudan kutunun içeriği geldi (efekt sürüyorsa bitince gösterilir). Bizim beklediğimiz kutu değilse false.
    public bool ResolveBox(BoxOpened b)
    {
        if (_mode != Mode.Box || _box != null || _revealed) return false;
        _box = b;
        return true;
    }

    /// Demirci'de "Yükselt": çekiç üç kez iner, sunucunun cevabı efekt bitince gösterilir.
    /// Cevap hata ise efekt hemen kapanır ve cevap aynen döner.
    public async Task<UpgradeResponse> PlayUpgrade(string itemId, int plus, Func<Task<UpgradeResponse>> send)
    {
        Start(Mode.Upgrade, itemId, plus);
        _chestView.Visible = false;
        _icon.Visible = true;
        _icon.Texture = GameDB.ItemIcon(itemId);
        _icon.SelfModulate = _icon.Texture == null ? GameDB.ItemColor(GameDB.Item(itemId)) : Colors.White;
        if (_icon.Texture == null) _icon.Texture = GameDB.ItemIcon("hafif_parsomen");
        _caption.Text = $"{GameDB.ItemName(itemId, plus)}  →  +{plus + 1}";
        _fx.Glow = new Color(1f, 0.55f, 0.15f);
        _fx.Anvil = true;
        UpgradeResponse r;
        try
        {
            r = await send();
        }
        catch
        {
            Cancel();
            throw;
        }
        if (r == null || r.Result != ResultCode.Ok)
        {
            Cancel();
            return r;
        }
        _up = r;
        _shown = new TaskCompletionSource<bool>();
        await _shown.Task;
        return r;
    }

    /// Kutu açılırken sunucu hata verdiyse (ör. çanta dolu) kutu efektini kapat.
    public void CancelBox()
    {
        if (_mode == Mode.Box && !_revealed) Cancel();
    }

    /// Sunucu hata verdi (ör. çanta dolu): efekti sessizce kapat; hata mesajını oyunun kendisi gösterir.
    public void Cancel()
    {
        if (_mode == Mode.None) return;
        _mode = Mode.None;
        Visible = false;
        _shown?.TrySetResult(false);
        _shown = null;
    }

    void Start(Mode m, string itemId, int plus)
    {
        _mode = m;
        _itemId = itemId;
        _plus = plus;
        _t = 0;
        _revealAt = -1;
        _revealed = false;
        _nextHit = 0;
        _box = null;
        _up = null;
        _fx.Reset();
        _fx.Anvil = false;
        _card.Visible = false;
        _big.Text = "";
        _flash.Color = new Color(_flash.Color, 0);
        _icon.Modulate = Colors.White;
        _icon.Scale = Vector2.One;
        _chest.Rotation = Vector3.Zero;
        _chest.Scale = Vector3.One;
        _chestLight.LightEnergy = 0;
        _stage.Modulate = Colors.White;
        Visible = true;
    }

    void Close()
    {
        if (!_revealed) return;
        _mode = Mode.None;
        Visible = false;
    }

    public override void _GuiInput(InputEvent e)
    {
        // Sonuç açıldıktan biraz sonra boş yere dokunmak da kapatır.
        if (_revealed && _t > _revealAt + 0.6 && e is InputEventMouseButton mb && mb.Pressed) Close();
        AcceptEvent();
    }

    static Color BoxColor(string id)
    {
        if (id != null && id.Contains("altin")) return new Color(1f, 0.78f, 0.25f);
        if (id != null && id.Contains("gumus")) return new Color(0.7f, 0.85f, 1f);
        return new Color(1f, 0.6f, 0.3f);
    }

    // ------------------------------------------------------------ Kare kare

    public override void _Process(double delta)
    {
        if (_mode == Mode.None) return;
        _t += delta;
        var size = Size;
        var center = new Vector2(size.X / 2, size.Y * 0.38f);
        _stage.Position = center - _stage.Size / 2;
        _icon.Position = (_stage.Size - _icon.Size) / 2 + new Vector2(0, _mode == Mode.Upgrade ? -10 : 0);
        _icon.PivotOffset = _icon.Size / 2;
        _fx.Center = center;
        _caption.Position = new Vector2(0, center.Y - 360);
        _caption.Size = new Vector2(size.X, 80);
        _big.Position = new Vector2(0, center.Y - (_mode == Mode.Upgrade ? 290 : 110));
        _big.Size = new Vector2(size.X, 200);
        _big.PivotOffset = _big.Size / 2;

        bool ready = (_mode == Mode.Box && _box != null) || (_mode == Mode.Upgrade && _up != null);
        if (!_revealed && ready && _t >= Duration) Reveal();
        if (!_revealed && _t > Timeout)
        {
            Cancel();
            GameUI.Instance?.Toast("Sunucudan cevap gelmedi, tekrar dene.");
            return;
        }

        float charge = Mathf.Clamp((float)(_t / Duration), 0, 1);
        if (!_revealed)
        {
            if (_mode == Mode.Box) AnimateBox(charge, (float)delta);
            else AnimateUpgrade((float)delta);
        }
        else AnimateAfter((float)delta);

        // Parlama sönsün.
        if (_flash.Color.A > 0) _flash.Color = new Color(_flash.Color, Mathf.Max(0, _flash.Color.A - (float)delta * 2.6f));
        _fx.Step((float)delta);
    }

    void AnimateBox(float charge, float dt)
    {
        float t = (float)_t;
        // Gittikçe hızlanan, büyüyen titreme ve zıplama.
        float amp = 0.04f + 0.22f * charge * charge;
        _chest.Rotation = new Vector3(Mathf.Sin(t * 31) * amp * 0.35f, Mathf.Sin(t * 1.7f) * 0.35f, Mathf.Sin(t * 43) * amp);
        float hop = Mathf.Abs(Mathf.Sin(t * 14)) * 0.05f * charge;
        _chest.Position = new Vector3(0, hop, 0);
        float s = 1f + 0.08f * charge;
        _chest.Scale = new Vector3(s, s, s);
        _chestLight.LightEnergy = 0.5f + 4f * charge;
        if (_icon.Visible)
        {
            _icon.Rotation = Mathf.Sin(t * 43) * amp;
            _icon.Scale = Vector2.One * s;
        }
        _fx.Rays = 0.25f + 0.75f * charge;
        _fx.RaySpin = 0.4f + 2.2f * charge;
        _fx.GlowRadius = 150 + 140 * charge;
        // Kutunun etrafından içine doğru akan ışık zerreleri.
        _fx.Suck(dt, 30 + 90 * charge, charge);
    }

    void AnimateUpgrade(float dt)
    {
        float t = (float)_t;
        // Çekiç: kalkık (-75°) → vuruş (0°). Her vuruşta kıvılcım ve eşya ezilir.
        double last = -1;
        foreach (var h in Hits) if (t >= h) last = h;
        double next = Duration + 99;
        foreach (var h in Hits) if (t < h) { next = h; break; }
        float swing; // 0 = vuruş, 1 = kalkık
        if (next < Duration + 1)
        {
            float into = (float)(next - t); // vuruşa kalan süre
            swing = into > 0.22f ? 1f : Mathf.Pow(into / 0.22f, 1.6f);
            if (last >= 0 && t - last < 0.25) swing = Mathf.Min(swing, (float)((t - last) / 0.25));
        }
        else swing = Mathf.Clamp((float)((t - (last < 0 ? 0 : last)) / 0.3), 0, 1); // son vuruştan sonra kalkar ve bekler
        _fx.Hammer = swing;
        if (_nextHit < Hits.Length && t >= Hits[_nextHit])
        {
            _nextHit++;
            _fx.Burst(_fx.Center + new Vector2(0, -20), 28, new Color(1f, 0.6f, 0.15f), 380, 0.55f, 900);
            _fx.GlowPulse = 1f;
            Ses.Cal("ors", -4);
            _icon.Scale = new Vector2(1.18f, 0.8f);
        }
        _icon.Scale = _icon.Scale.Lerp(Vector2.One, Mathf.Clamp(dt * 9, 0, 1));
        _icon.Rotation = 0;
        float charge = Mathf.Clamp(t / (float)Duration, 0, 1);
        _fx.Rays = 0.15f + 0.4f * charge;
        _fx.RaySpin = 0.5f;
        _fx.GlowRadius = 120 + 80 * charge;
    }

    void Reveal()
    {
        _revealed = true;
        _revealAt = _t;
        _fx.Hammer = -1;
        ClearCard();
        if (_mode == Mode.Box) RevealBox();
        else RevealUpgrade();
        _card.Visible = true;
        _card.Scale = new Vector2(0.6f, 0.6f);
        _big.Scale = new Vector2(0.3f, 0.3f);
        _shown?.TrySetResult(true);
        _shown = null;
    }

    void RevealBox()
    {
        var b = _box;
        bool special = false;
        foreach (var it in b.Items)
        {
            var def = GameDB.Item(it.ItemId);
            if (def != null && (def.Rare || def.Unique)) special = true;
        }
        var c = special ? GameDB.UniqueColor : BoxColor(_itemId);
        Ses.Cal(special ? "nadir" : "sandik");
        _flash.Color = new Color(1, 0.97f, 0.85f, 0.95f);
        _chestView.Visible = false;
        _icon.Visible = false;
        _fx.Glow = c;
        _fx.Burst(_fx.Center, special ? 140 : 90, c, 900, 1.2f, 260);
        _fx.Burst(_fx.Center, 40, Colors.White, 500, 0.8f, 0);
        _fx.Rays = special ? 1.3f : 0.9f;
        _fx.GlowRadius = 320;
        _caption.Text = "";
        _big.Text = special ? "NADİR!" : "";
        _big.AddThemeColorOverride("font_color", GameDB.UniqueColor);
        _cardTitle.Text = $"{GameDB.ItemName(b.BoxId)} {(b.BoxId.StartsWith("jungle_tasi") ? "kırıldı" : "açıldı")}";
        if (b.Gold > 0) ResultRow(null, $"{b.Gold} Gold", UiTheme.Accent);
        foreach (var it in b.Items)
            ResultRow(it.ItemId, GameDB.ItemName(it.ItemId) + (it.Count > 1 ? $"  x{it.Count}" : ""), GameDB.NameColor(GameDB.Item(it.ItemId)));
        if (b.Gold <= 0 && b.Items.Count == 0) ResultRow(null, "Kutu boş çıktı.", UiTheme.TextDim);
    }

    void RevealUpgrade()
    {
        var r = _up;
        Ses.Cal(r.Success ? "basari" : r.CharmSaved ? "zayiflat" : "kirildi");
        if (r.Success)
        {
            var gold = new Color(1f, 0.82f, 0.3f);
            _flash.Color = new Color(1, 0.95f, 0.7f, 0.85f);
            _fx.Glow = gold;
            _fx.Burst(_fx.Center, 110, gold, 850, 1.1f, 300);
            _fx.Burst(_fx.Center, 30, Colors.White, 450, 0.7f, 0);
            _fx.Rays = 1.1f;
            _fx.GlowRadius = 300;
            _big.Text = $"+{r.Plus}";
            _big.AddThemeColorOverride("font_color", gold);
            _cardTitle.Text = "Başarılı!";
            _cardTitle.AddThemeColorOverride("font_color", new Color(0.56f, 0.82f, 0.56f));
            ResultRow(_itemId, GameDB.ItemName(_itemId, r.Plus), GameDB.NameColor(GameDB.Item(_itemId)));
            var it = GameDB.Item(_itemId);
            if (it != null)
            {
                bool weapon = it.Type == "silah";
                int now = weapon ? GameDB.WithPlus(it.Attack, _plus) : GameDB.WithPlus(it.Armor, _plus);
                int nxt = weapon ? GameDB.WithPlus(it.Attack, r.Plus) : GameDB.WithPlus(it.Armor, r.Plus);
                ResultRow(null, $"{(weapon ? "Saldırı" : "Zırh")}: {now}  →  {nxt}", UiTheme.Text);
            }
        }
        else if (r.CharmSaved)
        {
            // Koruma Tılsımı eşyayı kurtardı: yanmadı, bir artı düştü.
            var teal = new Color(0.5f, 0.88f, 0.82f);
            _flash.Color = new Color(0.6f, 0.95f, 0.9f, 0.6f);
            _fx.Glow = teal;
            _fx.Burst(_fx.Center, 60, teal, 550, 0.8f, 200);
            _fx.Rays = 0.4f;
            _fx.GlowRadius = 240;
            _big.Text = $"+{r.Plus}";
            _big.AddThemeColorOverride("font_color", teal);
            _cardTitle.Text = "Başarısız · Tılsım korudu";
            _cardTitle.AddThemeColorOverride("font_color", teal);
            ResultRow(_itemId, GameDB.ItemName(_itemId, r.Plus), GameDB.NameColor(GameDB.Item(_itemId)));
            ResultRow(null, $"Eşya yanmadı: +{_plus} → +{r.Plus}", UiTheme.TextDim);
        }
        else
        {
            var fire = new Color(1f, 0.35f, 0.1f);
            _flash.Color = new Color(1, 0.4f, 0.2f, 0.7f);
            _fx.Glow = fire;
            _fx.Burst(_fx.Center, 70, fire, 600, 0.9f, 200);
            _fx.Flames = 1f;
            _fx.Rays = 0.2f;
            _fx.GlowRadius = 240;
            _big.Text = "YANDI";
            _big.AddThemeColorOverride("font_color", UiTheme.Error);
            _cardTitle.Text = "Başarısız";
            _cardTitle.AddThemeColorOverride("font_color", UiTheme.Error);
            ResultRow(_itemId, $"{GameDB.ItemName(_itemId, _plus)} yandı", UiTheme.Error);
            ResultRow(null, "Eşya kalıcı olarak silindi.", UiTheme.TextDim);
        }
        _caption.Text = "";
    }

    void AnimateAfter(float dt)
    {
        float k = Mathf.Clamp(dt * 10, 0, 1);
        _card.PivotOffset = _card.Size / 2;
        _card.Scale = _card.Scale.Lerp(Vector2.One, k);
        var size = Size;
        _card.Position = new Vector2((size.X - _card.Size.X) / 2, size.Y * 0.62f - 40);
        _big.Scale = _big.Scale.Lerp(Vector2.One, Mathf.Clamp(dt * 12, 0, 1));
        _fx.Rays = Mathf.Max(0.35f, _fx.Rays - dt * 0.6f);
        _fx.RaySpin = 0.35f;
        if (_mode == Mode.Upgrade && _up != null && !_up.Success && !_up.CharmSaved)
        {
            // Yanan eşya kararır, küçülür ve kaybolur.
            float a = Mathf.Clamp(1f - (float)(_t - _revealAt) / 1.1f, 0, 1);
            _icon.Modulate = new Color(0.6f + 0.4f * a, 0.25f * a + 0.1f, 0.1f, a);
            _icon.Scale = Vector2.One * (0.6f + 0.4f * a);
            _fx.Flames = Mathf.Max(0.25f, _fx.Flames - dt * 0.3f);
        }
        else if (_mode == Mode.Upgrade)
        {
            _icon.Scale = Vector2.One * (1f + 0.04f * Mathf.Sin((float)_t * 4));
        }
    }

    void ClearCard()
    {
        foreach (var c in _cardBody.GetChildren()) c.QueueFree();
        _cardTitle.RemoveThemeColorOverride("font_color");
        _cardTitle.AddThemeColorOverride("font_color", UiTheme.Accent);
    }

    void ResultRow(string itemId, string text, Color color)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 18);
        _cardBody.AddChild(row);
        if (itemId != null && GameDB.ItemIcon(itemId) is Texture2D tex)
            row.AddChild(new TextureRect
            {
                Texture = tex, CustomMinimumSize = new Vector2(84, 84),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            });
        var l = UiKit.Label(row, text, UiTheme.FontNormal + 4, color);
        l.VerticalAlignment = VerticalAlignment.Center;
        l.AutowrapMode = TextServer.AutowrapMode.Off;
    }
}

/// Efektin çizimi: dönen ışınlar, parıltı, kıvılcımlar, alev ve demirci çekici. Toplamalı karışımla çizilir.
public partial class FxCanvas : Control
{
    class P
    {
        public Vector2 Pos, Vel;
        public float Life, Max, Size, Gravity, Drag;
        public Color Color;
    }

    readonly List<P> _ps = new List<P>();
    readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
    float _spin, _suckAcc, _flameAcc, _t;

    public Vector2 Center;
    public Color Glow = new Color(1, 0.8f, 0.3f);
    public float Rays, RaySpin, GlowRadius = 150, GlowPulse, Flames;
    /// Çekicin açısı: 1 kalkık, 0 vuruş; eksi ise çizilmez.
    public float Hammer = -1;
    public bool Anvil;

    public void Reset()
    {
        _ps.Clear();
        Rays = 0; RaySpin = 0; GlowPulse = 0; Flames = 0; Hammer = -1; _spin = 0;
    }

    public void Burst(Vector2 at, int n, Color c, float speed, float life, float gravity)
    {
        for (int i = 0; i < n; i++)
        {
            float a = _rng.RandfRange(0, Mathf.Tau);
            float v = speed * _rng.RandfRange(0.25f, 1f);
            _ps.Add(new P
            {
                Pos = at, Vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v - new Vector2(0, gravity * 0.25f),
                Life = life * _rng.RandfRange(0.6f, 1f), Size = _rng.RandfRange(3, 9), Gravity = gravity, Drag = 1.6f,
                Color = c.Lerp(Colors.White, _rng.RandfRange(0, 0.45f)),
            });
            _ps[^1].Max = _ps[^1].Life;
        }
    }

    /// Dışarıdan merkeze doğru çekilen ışık zerreleri (kutu güç topluyor).
    public void Suck(float dt, float perSecond, float charge)
    {
        _suckAcc += dt * perSecond;
        while (_suckAcc >= 1)
        {
            _suckAcc -= 1;
            float a = _rng.RandfRange(0, Mathf.Tau);
            float r = _rng.RandfRange(260, 420);
            var pos = Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            float life = _rng.RandfRange(0.45f, 0.7f);
            _ps.Add(new P
            {
                Pos = pos, Vel = (Center - pos) / life, Life = life, Max = life, Size = _rng.RandfRange(3, 6) + 3 * charge,
                Color = Glow.Lerp(Colors.White, 0.3f),
            });
        }
    }

    public void Step(float dt)
    {
        _t += dt;
        _spin += RaySpin * dt;
        GlowPulse = Mathf.Max(0, GlowPulse - dt * 3.5f);
        if (Flames > 0)
        {
            _flameAcc += dt * 70 * Flames;
            while (_flameAcc >= 1)
            {
                _flameAcc -= 1;
                float life = _rng.RandfRange(0.5f, 1f);
                bool smoke = _rng.Randf() < 0.25f;
                _ps.Add(new P
                {
                    Pos = Center + new Vector2(_rng.RandfRange(-90, 90), _rng.RandfRange(20, 80)),
                    Vel = new Vector2(_rng.RandfRange(-30, 30), -_rng.RandfRange(140, 300)),
                    Life = life, Max = life, Size = _rng.RandfRange(8, 18), Gravity = -60, Drag = 0.3f,
                    Color = smoke ? new Color(0.35f, 0.3f, 0.3f) : new Color(1f, _rng.RandfRange(0.25f, 0.6f), 0.08f),
                });
            }
        }
        for (int i = _ps.Count - 1; i >= 0; i--)
        {
            var p = _ps[i];
            p.Life -= dt;
            if (p.Life <= 0) { _ps.RemoveAt(i); continue; }
            p.Vel += new Vector2(0, p.Gravity * dt);
            p.Vel *= 1f / (1f + p.Drag * dt);
            p.Pos += p.Vel * dt;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Parıltı: iç içe yumuşak daireler.
        float gr = GlowRadius * (1f + 0.25f * GlowPulse) * (1f + 0.03f * Mathf.Sin(_t * 6));
        for (int i = 6; i >= 1; i--)
            DrawCircle(Center, gr * i / 6f, new Color(Glow, 0.05f + 0.02f * GlowPulse));

        // Dönen ışınlar.
        if (Rays > 0.01f)
        {
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a = _spin + i * Mathf.Tau / n;
                float len = (300 + 140 * Mathf.Sin(_t * 3 + i * 1.7f)) * Rays;
                float w = 0.07f;
                var tip = Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len;
                var l = Center + new Vector2(Mathf.Cos(a - w), Mathf.Sin(a - w)) * 40;
                var r = Center + new Vector2(Mathf.Cos(a + w), Mathf.Sin(a + w)) * 40;
                DrawPolygon(new[] { l, tip, r }, new[] { new Color(Glow, 0.3f * Mathf.Min(Rays, 1)), new Color(Glow, 0), new Color(Glow, 0.3f * Mathf.Min(Rays, 1)) });
            }
        }

        foreach (var p in _ps)
        {
            float k = p.Life / p.Max;
            DrawCircle(p.Pos, p.Size * (0.4f + 0.6f * k), new Color(p.Color, k));
            DrawCircle(p.Pos, p.Size * 2.2f * k, new Color(p.Color, 0.15f * k));
        }
    }
}

/// Örs ve çekiç: normal karışımla (koyu renkler görünsün diye) FxCanvas'ın değerleriyle çizilir.
public partial class ToolCanvas : Control
{
    public FxCanvas Fx;
    /// Yalnız örsü ya da yalnız çekici çizmek için (Demirci penceresinde örs eşyanın arkasında, çekiç önünde).
    public bool ShowAnvil = true, ShowHammer = true;

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (Fx == null) return;
        if (Fx.Anvil && ShowAnvil) DrawAnvil();
        if (Fx.Hammer >= 0 && ShowHammer) DrawHammer();
    }

    Vector2 Center => Fx.Center;

    void DrawAnvil()
    {
        // Örs: eşyanın altında koyu demir gövde, üst yüzü vuruşta kızarır.
        var c = Center + new Vector2(0, 150);
        var body = new Color(0.2f, 0.21f, 0.25f);
        var edge = new Color(0.45f, 0.47f, 0.55f);
        var top = new[] { c + new Vector2(-190, -30), c + new Vector2(170, -30), c + new Vector2(240, -50), c + new Vector2(150, 0), c + new Vector2(-150, 0) };
        var foot = new[] { c + new Vector2(-70, 0), c + new Vector2(70, 0), c + new Vector2(55, 70), c + new Vector2(120, 100), c + new Vector2(-120, 100), c + new Vector2(-55, 70) };
        DrawColoredPolygon(foot, body);
        DrawColoredPolygon(top, body);
        DrawPolyline(new[] { top[0], top[1], top[2], top[3], top[4], top[0] }, edge, 4, true);
        DrawLine(c + new Vector2(-188, -30), c + new Vector2(168, -30), new Color(1f, 0.55f, 0.2f).Lerp(new Color(1f, 0.9f, 0.6f), Fx.GlowPulse), 6 + 6 * Fx.GlowPulse);
    }

    void DrawHammer()
    {
        // Sağdan sallanan çekiç: sap ucu pivot, baş vuruşta eşyanın tepesine iner.
        var pivot = Center + new Vector2(330, 40);
        float ang = Mathf.DegToRad(-8 - 70 * Fx.Hammer);
        var dir = new Vector2(-Mathf.Cos(ang), Mathf.Sin(ang)); // pivottan başa
        var nrm = new Vector2(-dir.Y, dir.X);
        var head = pivot + dir * 300;
        var handle = new Color(0.85f, 0.6f, 0.35f, 0.9f);
        var metal = new Color(0.85f, 0.85f, 0.95f, 0.95f);
        DrawLine(pivot, head, handle, 14);
        var h1 = head + nrm * 70 + dir * 30;
        var h2 = head + nrm * 70 - dir * 30;
        var h3 = head - nrm * 70 - dir * 30;
        var h4 = head - nrm * 70 + dir * 30;
        DrawColoredPolygon(new[] { h1, h2, h3, h4 }, new Color(0.45f, 0.45f, 0.5f, 0.9f));
        DrawPolyline(new[] { h1, h2, h3, h4, h1 }, metal, 5, true);
    }
}
