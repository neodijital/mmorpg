// Oyun ekranı parçaları: dolum çubuğu (HP/MP), XP şeridi, portre, yuvarlak aksiyon butonu
// (saldırı, skill yuvası, iksir), ikonlu yuvarlak buton ve menü kutucuğu.

using System;
using Godot;
using Mmo.Net.Proto;

/// Yatay, yuvarlak köşeli dolum çubuğu ve üstünde yazı. Değer düşünce arkasında açık renkli
/// bir "kayıp" izi kısa süre kalır.
public partial class UiBar : Control
{
    public Color Fill = new Color(0.8f, 0.2f, 0.2f);
    public Color Back = new Color(0, 0, 0, 0.6f);
    float _value = 1f, _trail = 1f;
    double _trailWait;
    Label _label;

    public UiBar(Color fill, float height = 34)
    {
        Fill = fill;
        CustomMinimumSize = new Vector2(0, height);
        MouseFilter = MouseFilterEnum.Ignore;
        _label = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _label.AddThemeFontSizeOverride("font_size", (int)(height * 0.72f));
        _label.AddThemeConstantOverride("outline_size", 6);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        AddChild(_label);
        UiKit.Fill(_label);
    }

    public UiBar() : this(new Color(0.8f, 0.2f, 0.2f)) { }

    public void Set(float value, string text)
    {
        value = Mathf.Clamp(value, 0, 1);
        if (value < _value) _trailWait = 0.35;
        if (value > _trail) _trail = value;
        if (_value != value) QueueRedraw();
        _value = value;
        _label.Text = text;
    }

    /// Yeni hedef seçilince eski hedefin izi görünmesin.
    public void Snap() => _trail = _value;

    public override void _Process(double delta)
    {
        if (_trail <= _value) return;
        if (_trailWait > 0) _trailWait -= delta;
        else _trail = Mathf.Max(_value, _trail - (float)delta * 0.8f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float h = Size.Y;
        int rad = (int)(h / 2);
        var full = new Rect2(Vector2.Zero, Size);
        HudArt.RoundRect(this, full, Back, rad);
        float inset = Mathf.Max(2, h * 0.1f);
        float w = Size.X - inset * 2, ih = h - inset * 2;
        void Seg(float frac, Color col)
        {
            float fw = w * frac;
            if (fw < 1) return;
            HudArt.RoundRect(this, new Rect2(inset, inset, fw, ih), col, (int)Mathf.Min(ih / 2, fw / 2));
        }
        Seg(_trail, new Color(1f, 0.92f, 0.75f, 0.75f));
        Seg(_value, Fill);
        // Üst parlaklık ve alt gölge: çubuk düz renk yerine hafif kabarık görünsün.
        float fwv = w * _value;
        if (fwv > ih)
        {
            HudArt.RoundRect(this, new Rect2(inset + ih * 0.25f, inset + ih * 0.1f, fwv - ih * 0.5f, ih * 0.3f), new Color(1, 1, 1, 0.22f), (int)(ih * 0.15f));
            HudArt.RoundRect(this, new Rect2(inset, inset + ih * 0.65f, fwv, ih * 0.35f), new Color(0, 0, 0, 0.18f), (int)(ih * 0.17f));
        }
        HudArt.RoundRect(this, full, new Color(0, 0, 0, 0), rad, new Color(HudArt.Gold, 0.35f), 2);
    }
}

/// Ekranın en altında boydan boya ince XP şeridi; üstünde seviye ve yüzde.
public partial class XpStrip : Control
{
    float _value;
    string _text = "";

    public XpStrip() => MouseFilter = MouseFilterEnum.Ignore;

    public void Set(float value, string text)
    {
        value = Mathf.Clamp(value, 0, 1);
        if (Mathf.IsEqualApprox(value, _value) && text == _text) return;
        _value = value;
        _text = text;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float h = 14, y = Size.Y - h;
        DrawRect(new Rect2(0, y, Size.X, h), new Color(0, 0, 0, 0.65f));
        float fw = Size.X * _value;
        DrawRect(new Rect2(0, y, fw, h), new Color(0.86f, 0.62f, 0.16f));
        DrawRect(new Rect2(0, y + 2, fw, h * 0.35f), new Color(1f, 0.92f, 0.55f, 0.55f));
        for (int i = 1; i < 10; i++)
        {
            float x = Size.X * i / 10f;
            DrawLine(new Vector2(x, y), new Vector2(x, y + h), new Color(0, 0, 0, 0.55f), 2);
        }
        DrawLine(new Vector2(0, y), new Vector2(Size.X, y), new Color(HudArt.Gold, 0.5f), 2);
        if (_text != "") HudArt.Text(this, _text, new Vector2(Size.X / 2, y - 16), 22, new Color(1f, 0.93f, 0.7f), 5);
    }
}

/// Yuvarlak sınıf portresi ve seviye rozeti.
public partial class PortraitView : Control
{
    public CharacterClass Class;
    public int Level;

    public PortraitView(float size)
    {
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public PortraitView() : this(140) { }

    public void Set(CharacterClass cls, int level)
    {
        if (cls == Class && level == Level) return;
        Class = cls;
        Level = level;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float r = Mathf.Min(Size.X, Size.Y) / 2 * 0.88f;
        HudArt.Portrait(this, new Vector2(r * 1.02f, Size.Y / 2), r, Class, Level);
    }
}

/// Yuvarlak aksiyon butonu: saldırı küresi, skill yuvası (boş da olabilir) veya iksir.
public partial class ActionButton : Control
{
    public enum Kind { Attack, Skill, Item }

    public Action OnPress;
    public Kind Style = Kind.Skill;
    public string Icon = "";
    public string Text = "";       // ikon yoksa yazılır
    public string Slot = "";       // sol üstteki küçük numara / tuş
    public string Badge = "";      // alttaki küçük yazı (MP, adet, "Sv 5")
    public float Cooldown;         // 0..1 kalan bekleme oranı
    public string CooldownText = "";
    public bool Locked;
    public bool NoMana;
    public bool Active;            // saldırı küresi: saldırı sürüyor (basınca durur)
    public bool Highlight;         // yuva düzenlerken: üstüne bırakılabilir
    public bool Empty => Style != Kind.Attack && Icon == "" && Text == "";
    float _pressedAnim, _flash, _lastCooldown, _pulse;

    public ActionButton(Kind style, float size)
    {
        Style = style;
        CustomMinimumSize = new Vector2(size, size);
        Size = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public ActionButton() : this(Kind.Skill, 120) { }

    /// Uzun basma: bu kadar basılı tutulunca skill'in bilgi kutusu açılır (skill kullanılmaz).
    public const float HoldSeconds = 0.4f;
    /// Bilgi kutusu (HudScreen kurar).
    public static SkillTip Tip;
    int _holdIndex = -1;
    double _holdLeft;
    bool _tipShown;

    /// HudTouch çağırır: dokunma butonun üstündeyse basar (çoklu dokunmada da çalışsın diye
    /// butonlar kendi girdisini değil, ham dokunmayı kullanır). Skill yuvası basınca değil, bırakınca çalışır:
    /// uzun basılırsa (HoldSeconds) çalışmaz, bilgi kutusu açılır.
    public bool TryPress(Vector2 globalPos, int index = 0)
    {
        if (!IsVisibleInTree()) return false;
        var r = GetGlobalRect();
        float rad = Mathf.Min(r.Size.X, r.Size.Y) / 2;
        if (globalPos.DistanceTo(r.GetCenter()) > rad) return false;
        _pressedAnim = 1;
        if (HudArt.SkillOfKey(Icon) != null)
        {
            _holdIndex = index;
            _holdLeft = HoldSeconds;
            _tipShown = false;
            return true;
        }
        if (!Locked && !Empty) OnPress?.Invoke();
        return true;
    }

    /// HudTouch çağırır: parmak kalktı. Bu butona basan parmaksa true.
    public bool Release(int index)
    {
        if (_holdIndex < 0 || index != _holdIndex) return false;
        _holdIndex = -1;
        if (_tipShown) Tip?.HideFor(this);
        else if (!Locked && !Empty) OnPress?.Invoke();
        _tipShown = false;
        return true;
    }

    /// Dokunma iptal (pencere açıldı, HUD gizlendi): basılı tutma unutulur, skill çalışmaz.
    public void CancelHold()
    {
        if (_tipShown) Tip?.HideFor(this);
        _holdIndex = -1;
        _tipShown = false;
    }

    public override void _Process(double delta)
    {
        if (_holdIndex >= 0 && !_tipShown)
        {
            _holdLeft -= delta;
            _pressedAnim = 1;
            if (_holdLeft <= 0 && HudArt.SkillOfKey(Icon) is SkillDef hs)
            {
                _tipShown = true;
                Tip?.ShowFor(this, hs, Locked);
            }
        }
                if (_lastCooldown > 0 && Cooldown <= 0) _flash = 1; // bekleme bitti: parla
        _lastCooldown = Cooldown;
        if (_pressedAnim > 0) _pressedAnim = Mathf.Max(0, _pressedAnim - (float)delta * 6);
        if (_flash > 0) _flash = Mathf.Max(0, _flash - (float)delta * 2.2f);
        _pulse = (_pulse + (float)delta) % 1000f;
        // Telefon için: yalnız görünüş değişince ya da bir animasyon sürerken yeniden çiz (önceden 11 yuvanın
        // hepsi her karede baştan çiziliyordu). Alanlar dışarıdan doğrudan yazıldığı için durum burada karşılaştırılır;
        // gözden kaçan bir değişiklik olursa diye en geç yarım saniyede bir yine çizilir.
        _sinceDraw += delta;
        bool animating = _pressedAnim > 0 || _flash > 0 || Highlight || (Style == Kind.Attack && Active);
        if (animating || _sinceDraw >= 0.5 || StateChanged())
        {
            _sinceDraw = 0;
            QueueRedraw();
        }
    }

    double _sinceDraw;
    Kind _dStyle;
    string _dIcon, _dText, _dSlot, _dBadge, _dCooldownText;
    float _dCooldown = -1;
    bool _dLocked, _dNoMana, _dActive, _dHighlight;

    /// Çizimi etkileyen alanlardan biri son çizimden beri değişti mi? (Değiştiyse yeni değerleri saklar.)
    bool StateChanged()
    {
        if (_dStyle == Style && _dIcon == Icon && _dText == Text && _dSlot == Slot && _dBadge == Badge &&
            _dCooldownText == CooldownText && _dCooldown == Cooldown && _dLocked == Locked && _dNoMana == NoMana &&
            _dActive == Active && _dHighlight == Highlight)
            return false;
        _dStyle = Style; _dIcon = Icon; _dText = Text; _dSlot = Slot; _dBadge = Badge;
        _dCooldownText = CooldownText; _dCooldown = Cooldown; _dLocked = Locked; _dNoMana = NoMana;
        _dActive = Active; _dHighlight = Highlight;
        return true;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = (Mathf.Min(Size.X, Size.Y) / 2 - 3) * (1 - 0.06f * _pressedAnim);
        if (Style == Kind.Attack) DrawAttack(c, r);
        else DrawSlot(c, r);
        if (Highlight)
        {
            float a = 0.55f + 0.35f * Mathf.Sin(_pulse * 6f);
            DrawArc(c, r + 6, 0, Mathf.Tau, 56, new Color(1f, 0.85f, 0.35f, a), 5, true);
        }
    }

    void DrawAttack(Vector2 c, float r)
    {
        DrawCircle(c + new Vector2(0, r * 0.05f), r * 1.02f, new Color(0, 0, 0, 0.5f));
        HudArt.Orb(this, c, r, HudArt.GoldDark.Darkened(0.3f), HudArt.Gold, 6);
        float inner = r * 0.84f;
        // Saldırırken: koyu kırmızı küre, nabız gibi atan halka, ortada "dur" karesi.
        if (Active) HudArt.Orb(this, c, inner, new Color(0.3f, 0.03f, 0.03f), new Color(0.85f, 0.16f, 0.12f), 14);
        else HudArt.Orb(this, c, inner, new Color(0.45f, 0.07f, 0.03f), new Color(1f, 0.62f, 0.2f), 14);
        // Sol üstte parlak yansıma.
        DrawCircle(c + new Vector2(-inner * 0.3f, -inner * 0.42f), inner * 0.22f, new Color(1, 1, 1, 0.16f));
        DrawCircle(c + new Vector2(-inner * 0.34f, -inner * 0.46f), inner * 0.1f, new Color(1, 1, 1, 0.22f));
        DrawArc(c, inner, 0, Mathf.Tau, 64, new Color(0.3f, 0.08f, 0.02f, 0.8f), 3, true);
        var ic = c + new Vector2(0, -inner * 0.14f);
        if (Active)
        {
            float s = inner * 0.5f;
            HudArt.RoundRect(this, new Rect2(ic.X - s / 2 + 3, ic.Y - s / 2 + 4, s, s), new Color(0, 0, 0, 0.45f), (int)(s * 0.16f));
            HudArt.RoundRect(this, new Rect2(ic.X - s / 2, ic.Y - s / 2, s, s), new Color(1f, 0.95f, 0.9f), (int)(s * 0.16f));
            float a = 0.5f + 0.4f * Mathf.Sin(_pulse * 5f);
            DrawArc(c, r + 4, 0, Mathf.Tau, 64, new Color(1f, 0.3f, 0.2f, a), 6, true);
        }
        else HudArt.Icon(this, "kilic", ic, inner * 0.95f, Colors.White, shadow: true);
        HudArt.Text(this, Active ? "DURDUR" : "SALDIR", c + new Vector2(0, inner * 0.56f), (int)(inner * 0.24f), Colors.White, 6);
        if (_pressedAnim > 0) DrawCircle(c, inner, new Color(1, 1, 1, 0.18f * _pressedAnim));
    }

    void DrawSlot(Vector2 c, float r)
    {
        bool empty = Empty;
        DrawCircle(c + new Vector2(0, r * 0.06f), r * 1.02f, new Color(0, 0, 0, empty ? 0.25f : 0.45f));
        if (empty)
        {
            DrawCircle(c, r, new Color(0.02f, 0.03f, 0.06f, 0.4f));
            DrawArc(c, r, 0, Mathf.Tau, 48, new Color(HudArt.Gold, 0.35f), 3, true);
        }
        else if (HudArt.SkillOfKey(Icon) is SkillDef sk)
            DrawSkillSlot(c, r, sk);
        else
        {
            HudArt.Orb(this, c, r, HudArt.Navy, Style == Kind.Item ? new Color(0.22f, 0.2f, 0.26f) : HudArt.NavyLight, 8);
            var ic = Locked ? new Color(0.6f, 0.6f, 0.65f, 0.45f) : Colors.White;
            if (Icon != "") HudArt.Icon(this, Icon, c + new Vector2(0, Badge != "" ? -r * 0.06f : 0), r * 1.05f, ic, shadow: true, mono: Locked);
            else HudArt.Text(this, Text, c, (int)(r * 0.3f), ic, 4);

            if (Cooldown > 0)
            {
                // Saat yönünde azalan karanlık dilim ve ortada büyük sayı.
                int n = 40;
                var pts = new Vector2[n + 2];
                pts[0] = c;
                for (int i = 0; i <= n; i++)
                {
                    float a = -Mathf.Pi / 2 + Mathf.Tau * Cooldown * i / n;
                    pts[i + 1] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.97f;
                }
                DrawColoredPolygon(pts, new Color(0, 0, 0, 0.62f));
                DrawCircle(c, r * 0.97f, new Color(0, 0, 0, 0.18f));
            }
            if (Locked)
            {
                DrawCircle(c, r * 0.97f, new Color(0, 0, 0, 0.35f));
                HudArt.Icon(this, "kilit", c + new Vector2(0, -r * 0.12f), r * 0.75f, new Color(0.95f, 0.88f, 0.7f, 0.9f), shadow: true, mono: true);
            }

            var ring = NoMana && !Locked ? new Color(0.95f, 0.25f, 0.2f) : HudArt.Gold;
            DrawArc(c, r, 0, Mathf.Tau, 56, new Color(HudArt.GoldDark, 0.9f), Mathf.Max(4, r * 0.08f), true);
            DrawArc(c, r - 1, 0, Mathf.Tau, 56, new Color(ring, NoMana && !Locked ? 0.95f : 0.8f), Mathf.Max(2, r * 0.035f), true);

            if (Cooldown > 0 && CooldownText != "")
                HudArt.Text(this, CooldownText, c, (int)(r * 0.62f), Colors.White, 8);
            if (Badge != "")
                DrawPill(c + new Vector2(0, r * 0.78f), Badge, (int)Mathf.Max(18, r * 0.3f),
                    Locked ? new Color(1f, 0.85f, 0.55f) : NoMana ? new Color(1f, 0.55f, 0.5f) : new Color(0.75f, 0.88f, 1f));

            if (_flash > 0)
            {
                DrawCircle(c, r, new Color(1f, 0.95f, 0.75f, 0.35f * _flash));
                DrawArc(c, r * (1.05f + 0.25f * (1 - _flash)), 0, Mathf.Tau, 56, new Color(1f, 0.9f, 0.55f, _flash), 5, true);
            }
        }

        if (Slot != "")
        {
            var sc = c + new Vector2(-r * 0.78f, -r * 0.78f);
            float sr = Mathf.Max(15, r * 0.24f);
            DrawCircle(sc, sr, new Color(0.02f, 0.03f, 0.06f, 0.85f));
            DrawArc(sc, sr, 0, Mathf.Tau, 24, new Color(HudArt.Gold, 0.7f), 2, true);
            HudArt.Text(this, Slot, sc, (int)(sr * 1.05f), new Color(1f, 0.93f, 0.7f), 0);
        }
    }

    /// Skill yuvası: SkillArt şablonu (tipin çerçevesi, sembol, güç çentikleri); bekleme çerçevenin içinde saat
    /// yönünde azalan karanlık dilim ve saniye. MP rozeti yalnız kilitliyken (seviye) ya da MP yetmezken görünür:
    /// MP ve bekleme uzun basınca açılan kutuda yazar.
    void DrawSkillSlot(Vector2 c, float r, SkillDef sk)
    {
        float tr = r * 0.95f;
        SkillArt.Tile(this, c, tr, sk, Locked);
        if (Cooldown > 0) SkillArt.Cooldown(this, c, tr, sk.IconType, Cooldown);
        if (Locked)
            HudArt.Icon(this, "kilit", c + new Vector2(0, -r * 0.12f), r * 0.75f, new Color(0.95f, 0.88f, 0.7f, 0.9f), shadow: true, mono: true);
        else if (NoMana)
            SkillArt.Outline(this, c, tr, sk.IconType, new Color(0.95f, 0.25f, 0.2f, 0.95f), Mathf.Max(3, r * 0.08f));
        if (Cooldown > 0 && CooldownText != "")
            HudArt.Text(this, CooldownText, c, (int)(r * 0.62f), Colors.White, 8);
        if (Badge != "" && (Locked || NoMana))
            DrawPill(c + new Vector2(0, r * 0.82f), Badge, (int)Mathf.Max(18, r * 0.3f),
                Locked ? new Color(1f, 0.85f, 0.55f) : new Color(1f, 0.55f, 0.5f));
        if (_flash > 0)
        {
            SkillArt.Outline(this, c, tr * (1.04f + 0.2f * (1 - _flash)), sk.IconType, new Color(1f, 0.9f, 0.55f, _flash), 5);
        }
    }

    void DrawPill(Vector2 c, string text, int fs, Color col)
    {
        var font = ThemeDB.FallbackFont;
        float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, fs).X + fs * 0.8f;
        float h = fs * 1.2f;
        HudArt.RoundRect(this, new Rect2(c.X - w / 2, c.Y - h / 2, w, h), new Color(0.02f, 0.03f, 0.06f, 0.85f), (int)(h / 2), new Color(HudArt.Gold, 0.45f), 1);
        HudArt.Text(this, text, c, fs, col, 0);
    }
}

/// İkonlu yuvarlak buton (sağ üst: Çanta, Karakter, Menü); altında küçük yazı, köşesinde kırmızı nokta.
public partial class IconButton : Button
{
    public string IconKey;
    public string Caption;
    public string Dot = ""; // boş değilse köşede kırmızı nokta (içinde sayı olabilir)

    public IconButton(string icon, string caption, float size)
    {
        IconKey = icon;
        Caption = caption;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(size, size + (caption != "" ? 34 : 0));
        AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
    }

    public IconButton() : this("menu", "", 100) { }

    public void SetDot(string dot)
    {
        if (dot == Dot) return;
        Dot = dot;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float d = Size.X;
        float r = d / 2 - 4;
        var c = new Vector2(Size.X / 2, r + 4);
        bool down = ButtonPressed || GetDrawMode() == DrawMode.Pressed;
        bool hover = GetDrawMode() == DrawMode.Hover;
        DrawCircle(c + new Vector2(0, 3), r + 2, new Color(0, 0, 0, 0.4f));
        HudArt.Orb(this, c, r, new Color(HudArt.Navy, 0.92f), down ? HudArt.NavyLight.Lightened(0.15f) : hover ? HudArt.NavyLight.Lightened(0.08f) : HudArt.NavyLight, 6);
        HudArt.GoldRing(this, c, r, Mathf.Max(3, r * 0.08f));
        HudArt.Icon(this, IconKey, c, r * 1.05f, new Color(1f, 0.93f, 0.78f), shadow: true, mono: true);
        if (Caption != "") HudArt.Text(this, Caption, new Vector2(Size.X / 2, Size.Y - 14), 22, new Color(1f, 0.93f, 0.78f), 5);
        if (Dot != "")
        {
            var dc = c + new Vector2(r * 0.72f, -r * 0.72f);
            float dr = Dot.Length > 0 && Dot != "!" ? 16 : 11;
            DrawCircle(dc, dr + 2, new Color(0.3f, 0, 0));
            DrawCircle(dc, dr, new Color(0.9f, 0.15f, 0.12f));
            if (Dot != "!") HudArt.Text(this, Dot, dc, 20, Colors.White, 0);
        }
    }
}

/// Menü kutucuğu: dikey (ikon üstte, yazı altta; sağdaki ızgara) veya yatay (ikon solda; soldaki kartlar).
public partial class MenuTile : Button
{
    public string IconKey, Caption, Note = "";
    public bool Horizontal, Soon, Highlight, Danger;
    /// Sağ üstte küçük rozet (örnek: Görevler "1/3"); BadgeHot ise altın renkte (teslime hazır görev var).
    public string Badge = "";
    public bool BadgeHot;

    public void SetBadge(string badge, bool hot)
    {
        if (badge == Badge && hot == BadgeHot) return;
        Badge = badge;
        BadgeHot = hot;
        QueueRedraw();
    }

    public MenuTile(string icon, string caption, Vector2 size, bool horizontal = false)
    {
        IconKey = icon;
        Caption = caption;
        Horizontal = horizontal;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = size;
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" })
            AddThemeStyleboxOverride(s, new StyleBoxEmpty());
    }

    public MenuTile() : this("menu", "", new Vector2(180, 160)) { }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        bool down = GetDrawMode() == DrawMode.Pressed;
        var bg = Highlight ? new Color(0.36f, 0.24f, 0.06f, 0.95f) : new Color(0.06f, 0.07f, 0.11f, 0.92f);
        if (down) bg = bg.Lightened(0.12f);
        var border = Highlight ? HudArt.Gold : Danger ? new Color(0.85f, 0.3f, 0.25f, 0.7f) : new Color(HudArt.Gold, 0.28f);
        HudArt.RoundRect(this, r, bg, 14, border, Highlight ? 3 : 2);
        // Üstte hafif parlaklık.
        HudArt.RoundRect(this, new Rect2(3, 3, Size.X - 6, Size.Y * 0.4f), new Color(1, 1, 1, 0.035f), 12);

        var ic = Soon ? new Color(0.75f, 0.75f, 0.8f, 0.35f)
            : Danger ? new Color(1f, 0.45f, 0.4f)
            : Highlight ? new Color(1f, 0.86f, 0.45f) : new Color(0.96f, 0.92f, 0.85f);
        var tc = Soon ? new Color(0.8f, 0.8f, 0.85f, 0.45f) : ic;
        if (Horizontal)
        {
            float s = Mathf.Min(Size.Y * 0.62f, 80);
            HudArt.Icon(this, IconKey, new Vector2(24 + s / 2, Size.Y / 2), s, ic, shadow: true, mono: true);
            var font = ThemeDB.FallbackFont;
            int fs = 34;
            float x = 24 + s + 28;
            float y = Size.Y / 2 + fs * 0.35f - (Note != "" ? 14 : 0);
            DrawStringOutline(font, new Vector2(x, y), Caption, HorizontalAlignment.Left, -1, fs, 5, new Color(0, 0, 0, 0.8f));
            DrawString(font, new Vector2(x, y), Caption, HorizontalAlignment.Left, -1, fs, tc);
            if (Note != "") DrawString(font, new Vector2(x, y + 34), Note, HorizontalAlignment.Left, -1, 22, new Color(0.8f, 0.8f, 0.85f, 0.6f));
        }
        else
        {
            float s = Mathf.Min(Size.X, Size.Y) * 0.42f;
            HudArt.Icon(this, IconKey, new Vector2(Size.X / 2, Size.Y * 0.4f), s, ic, shadow: true, mono: true);
            HudArt.Text(this, Caption, new Vector2(Size.X / 2, Size.Y * 0.8f), 26, tc, 5);
        }
        if (Soon)
        {
            var font = ThemeDB.FallbackFont;
            const int fs = 18;
            float w = font.GetStringSize("YAKINDA", HorizontalAlignment.Left, -1, fs).X + 16;
            var pr = new Rect2(Size.X - w - 8, 8, w, 26);
            HudArt.RoundRect(this, pr, new Color(0.25f, 0.27f, 0.33f, 0.9f), 13);
            HudArt.Text(this, "YAKINDA", pr.GetCenter(), fs, new Color(0.85f, 0.85f, 0.9f), 0);
        }
        else if (Badge != "")
        {
            var font = ThemeDB.FallbackFont;
            const int fs = 22;
            float w = font.GetStringSize(Badge, HorizontalAlignment.Left, -1, fs).X + 20;
            var pr = new Rect2(Size.X - w - 8, 8, w, 32);
            HudArt.RoundRect(this, pr, BadgeHot ? new Color(0.85f, 0.55f, 0.1f, 0.95f) : new Color(0.25f, 0.27f, 0.33f, 0.9f), 16,
                BadgeHot ? new Color(1f, 0.9f, 0.5f) : new Color(HudArt.Gold, 0.4f), 1);
            HudArt.Text(this, Badge, pr.GetCenter(), fs, Colors.White, 0);
        }
    }
}

/// Skill barının sol altındaki Normal / PvP seçimi: iki yarılı hap. Seçili yarı dolu renkte (Normal yeşil, PvP kırmızı).
/// Herhangi bir yerine dokununca öbür moda geçer; her modun yuva dizilişi ayrı saklanır.
public partial class ModeSwitch : Button
{
    public bool Pvp;
    public Action<bool> OnChange;
    static readonly Color NormalCol = new Color(0.22f, 0.5f, 0.26f), PvpCol = new Color(0.7f, 0.16f, 0.13f);

    public ModeSwitch(Vector2 size)
    {
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = size;
        Size = size;
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += () => { Set(!Pvp); OnChange?.Invoke(Pvp); };
    }

    public ModeSwitch() : this(new Vector2(240, 72)) { }

    public void Set(bool pvp)
    {
        if (pvp == Pvp) return;
        Pvp = pvp;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var sz = Size;
        int rad = (int)(sz.Y / 2);
        bool down = GetDrawMode() == DrawMode.Pressed;
        HudArt.RoundRect(this, new Rect2(new Vector2(0, 4), sz), new Color(0, 0, 0, 0.4f), rad);
        HudArt.RoundRect(this, new Rect2(Vector2.Zero, sz), new Color(HudArt.Navy, 0.9f), rad, new Color(HudArt.Gold, 0.85f), 3);
        float half = sz.X / 2;
        var sel = new Rect2(Pvp ? half : 0, 0, half, sz.Y).Grow(-6);
        var col = Pvp ? PvpCol : NormalCol;
        HudArt.RoundRect(this, sel, down ? col.Lightened(0.15f) : col, (int)(sel.Size.Y / 2), new Color(1f, 0.93f, 0.78f, 0.55f), 2);
        int fs = (int)Mathf.Min(sz.Y * 0.34f, half * 0.2f);
        var on = new Color(1f, 0.96f, 0.85f);
        var off = new Color(0.62f, 0.66f, 0.76f);
        HudArt.Text(this, "NORMAL", new Vector2(half / 2, sz.Y / 2), fs, Pvp ? off : on, Pvp ? 0 : 4);
        HudArt.Text(this, "PvP", new Vector2(half * 1.5f, sz.Y / 2), fs, Pvp ? on : off, Pvp ? 4 : 0);
    }
}

/// Kontrol etkileri satırı (sersem, don, kafes, kör, susturma, yavaş): simge ve altında kalan süre.
/// HUD'da iki tane: kendi karakterinin (ekranın ortasında, karakterin altında) ve hedefin (hedef çerçevesinde).
public partial class KontrolSatiri : HBoxContainer
{
    readonly int _size;
    readonly System.Collections.Generic.List<(string code, Label time)> _items = new();
    EtkiSureleri _sure;
    string _key = "";
    double _tick;

    public KontrolSatiri(int size = 52)
    {
        _size = size;
        MouseFilter = MouseFilterEnum.Ignore;
        Alignment = AlignmentMode.Center;
        AddThemeConstantOverride("separation", 8);
    }

    public KontrolSatiri() : this(52) { }

    /// codes: üstündeki bütün etkiler (yalnız kontrol etkileri gösterilir). Aynı liste gelirse yeniden kurulmaz.
    public void Set(System.Collections.Generic.IEnumerable<string> codes, EtkiSureleri sure)
    {
        _sure = sure;
        var cc = new System.Collections.Generic.List<string>();
        if (codes != null) foreach (var c in codes) if (Simge.KontrolMu(c) && Simge.Kontrol(c) != null) cc.Add(c);
        cc.Sort((a, b) => Array.IndexOf(Simge.Kontroller, a).CompareTo(Array.IndexOf(Simge.Kontroller, b)));
        string key = string.Join(",", cc);
        Visible = cc.Count > 0;
        if (key == _key) return;
        _key = key;
        foreach (var ch in GetChildren()) ch.QueueFree();
        _items.Clear();
        foreach (var c in cc)
        {
            var box = new Control { CustomMinimumSize = new Vector2(_size, _size + 22), MouseFilter = MouseFilterEnum.Ignore };
            var back = new Panel { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(_size, _size) };
            var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.6f), BorderColor = Simge.KontrolRengi(c) };
            sb.SetBorderWidthAll(2);
            sb.SetCornerRadiusAll(_size / 4);
            back.AddThemeStyleboxOverride("panel", sb);
            box.AddChild(back);
            var icon = new TextureRect
            {
                Texture = Simge.Kontrol(c), Modulate = Simge.KontrolRengi(c), MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2(5, 5), Size = new Vector2(_size - 10, _size - 10),
            };
            box.AddChild(icon);
            var time = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore,
                Position = new Vector2(-6, _size - 4), Size = new Vector2(_size + 12, 26),
            };
            time.AddThemeFontSizeOverride("font_size", 20);
            time.AddThemeConstantOverride("outline_size", 5);
            time.AddThemeColorOverride("font_outline_color", Colors.Black);
            box.AddChild(time);
            AddChild(box);
            _items.Add((c, time));
        }
        _tick = 0;
    }

    public override void _Process(double delta)
    {
        if (!Visible || (_tick -= delta) > 0) return;
        _tick = 0.1;
        foreach (var (code, time) in _items) time.Text = EtkiSureleri.Yazi(_sure?.Kalan(code) ?? -1);
    }
}

/// Buff çubuğu (Yavuz isteği 17.12.2026): kendi karakterinin buff'ları (SC'ler, Şifacı buff'ları, diğer güçlendirmeler).
/// Her simgenin üstünde kalan süre ("9:42", "45"). Simgeler HudArt.BuffIcon: SC'lerin eşya ikonuyla aynı çizim.
public partial class BuffSatiri : HBoxContainer
{
    readonly int _size;
    readonly System.Collections.Generic.List<BuffSimge> _items = new();
    EtkiSureleri _sure;
    string _key = "";
    double _tick;

    public BuffSatiri(int size = 60)
    {
        _size = size;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
    }

    public BuffSatiri() : this(60) { }

    public void Set(System.Collections.Generic.IEnumerable<string> codes, EtkiSureleri sure)
    {
        _sure = sure;
        var list = new System.Collections.Generic.List<string>();
        if (codes != null) foreach (var c in codes) if (HudArt.BuffIcon(c) != "" && !list.Contains(c)) list.Add(c);
        list.Sort((a, b) => Array.IndexOf(HudArt.BuffOrder, a).CompareTo(Array.IndexOf(HudArt.BuffOrder, b)));
        string key = string.Join(",", list);
        Visible = list.Count > 0;
        if (key == _key) return;
        _key = key;
        foreach (var ch in GetChildren()) ch.QueueFree();
        _items.Clear();
        foreach (var c in list)
        {
            var s = new BuffSimge(c, _size);
            AddChild(s);
            _items.Add(s);
        }
        _tick = 0;
    }

    public override void _Process(double delta)
    {
        if (!Visible || (_tick -= delta) > 0) return;
        _tick = 0.25;
        foreach (var s in _items) s.SetTime(_sure?.Kalan(s.Code) ?? -1, _sure?.Durgun(s.Code) ?? -1);
    }

    /// Kalan süre: bir dakikadan uzunsa "9:42", kısaysa saniye.
    public static string Yazi(double s)
    {
        if (s < 0) return "";
        int t = (int)System.Math.Ceiling(s);
        return t >= 60 ? $"{t / 60}:{t % 60:00}" : t.ToString();
    }
}

/// Buff çubuğunda tek simge: koyu yuvarlak zemin, buff simgesi, altında (simgenin üstüne binen) kalan süre.
public partial class BuffSimge : Control
{
    public readonly string Code;
    readonly int _size;
    string _time = "";
    double _left = -1;
    double _paused = -1; // Büyü Bozma: etkisizliğin bitmesine kalan saniye (-1 işliyor)

    public BuffSimge(string code, int size)
    {
        Code = code;
        _size = size;
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public BuffSimge() : this("", 60) { }

    /// paused >= 0: Büyü Bozma ile etkisiz; simge gri çizilir ve etkisizliğin kalanı yazar.
    public void SetTime(double left, double paused = -1)
    {
        string t = paused >= 0 ? BuffSatiri.Yazi(paused) : BuffSatiri.Yazi(left);
        if (t == _time && (paused >= 0) == (_paused >= 0) && (paused >= 0 || left < 0 || left > 30)) return;
        _time = t;
        _left = left;
        _paused = paused;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = new Vector2(_size / 2f, _size / 2f);
        float r = _size / 2f - 2;
        // Son 30 sn: halka yanıp söner (buff bitmek üzere).
        bool paused = _paused >= 0;
        bool ending = !paused && _left >= 0 && _left < 30;
        float a = ending ? 0.55f + 0.45f * Mathf.Sin((float)Time.GetTicksMsec() / 160f) : 1f;
        DrawCircle(c + new Vector2(0, 2), r, new Color(0, 0, 0, 0.5f));
        if (paused)
        {
            // Büyü Bozma: gri simge ve gri halka; üstünde etkisizliğin geri sayımı.
            HudArt.Orb(this, c, r, new Color(0.2f, 0.2f, 0.22f), new Color(0.35f, 0.35f, 0.38f), 6);
            HudArt.Icon(this, HudArt.BuffIcon(Code), c + new Vector2(0, -r * 0.08f), r * 1.5f, new Color(0.6f, 0.6f, 0.62f, 0.8f), shadow: true, mono: true);
            DrawArc(c, r, 0, Mathf.Tau, 40, new Color(0.55f, 0.55f, 0.58f, 0.9f), 2.5f, true);
        }
        else
        {
            HudArt.Orb(this, c, r, HudArt.Navy, HudArt.NavyLight, 6);
            HudArt.Icon(this, HudArt.BuffIcon(Code), c + new Vector2(0, -r * 0.08f), r * 1.5f, new Color(1, 1, 1, a), shadow: true);
            DrawArc(c, r, 0, Mathf.Tau, 40, new Color(HudArt.Gold, 0.85f * a), 2.5f, true);
        }
        if (_time != "") HudArt.Text(this, _time, c + new Vector2(0, r * 0.62f), (int)(_size * 0.3f), paused ? new Color(1f, 0.6f, 0.55f) : Colors.White, 5);
        if (ending) QueueRedraw();
    }
}
