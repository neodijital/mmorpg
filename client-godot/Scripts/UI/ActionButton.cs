using System;
using Godot;
using Mmo.Net.Proto;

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
        // gözden kaçan bir değişiklik olursa diye arada bir yine çizilir.
        _sinceDraw += delta;
        bool animating = _pressedAnim > 0 || _flash > 0 || Highlight || (Style == Kind.Attack && Active);
        bool degisti = StateChanged();
        _onbellek ??= new CizimOnbellek(this, Boya, 10f);
        if (animating || Cooldown > 0)
        {
            _sinceDraw = 1;   // durulunca hemen dokuya geçilir
            _onbellek.Birak();
            if (animating || degisti) QueueRedraw();
            return;
        }
        _onbellek.Adim();
        if (degisti || _sinceDraw >= (_onbellek.Hazir ? 2.0 : 0.5))
        {
            _sinceDraw = 0;
            if (degisti) _onbellek.Birak();
            if (IsVisibleInTree()) _onbellek.Tazele();
            if (!_onbellek.Hazir) QueueRedraw();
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

    // Duran düğme tek dokudan çizilir (CizimOnbellek); basılma, parlama, bekleme ve saldırı nabzı sürerken doğrudan.
    CizimOnbellek _onbellek;

    public override void _Draw()
    {
        if (_onbellek?.Hazir != true) Boya(this);
    }

    void Boya(CanvasItem ci)
    {
        var c = Size / 2;
        float r = (Mathf.Min(Size.X, Size.Y) / 2 - 3) * (1 - 0.06f * _pressedAnim);
        if (Style == Kind.Attack) DrawAttack(ci, c, r);
        else DrawSlot(ci, c, r);
        if (Highlight)
        {
            float a = 0.55f + 0.35f * Mathf.Sin(_pulse * 6f);
            ci.DrawArc(c, r + 6, 0, Mathf.Tau, 56, new Color(1f, 0.85f, 0.35f, a), 5, true);
        }
    }

    void DrawAttack(CanvasItem ci, Vector2 c, float r)
    {
        ci.DrawCircle(c + new Vector2(0, r * 0.05f), r * 1.02f, new Color(0, 0, 0, 0.5f));
        float inner = r * 0.84f;
        // Saldırırken: koyu kırmızı küre, nabız gibi atan halka, ortada "dur" karesi.
        if (Active) HudArt.Orb(ci, c, inner, new Color(0.3f, 0.03f, 0.03f), new Color(0.92f, 0.2f, 0.15f));
        else HudArt.Orb(ci, c, inner, new Color(0.45f, 0.07f, 0.03f), new Color(1f, 0.62f, 0.2f));
        HudArt.Daire(ci, "daire_cam", c, inner, Colors.White);
        HudArt.GoldRing(ci, c, r, kalin: true);
        var ic = c + new Vector2(0, -inner * 0.14f);
        if (Active)
        {
            float s = inner * 0.5f;
            HudArt.RoundRect(ci, new Rect2(ic.X - s / 2 + 3, ic.Y - s / 2 + 4, s, s), new Color(0, 0, 0, 0.45f), (int)(s * 0.16f));
            HudArt.RoundRect(ci, new Rect2(ic.X - s / 2, ic.Y - s / 2, s, s), new Color(1f, 0.95f, 0.9f), (int)(s * 0.16f));
            float a = 0.5f + 0.4f * Mathf.Sin(_pulse * 5f);
            ci.DrawArc(c, r + 4, 0, Mathf.Tau, 64, new Color(1f, 0.3f, 0.2f, a), 6, true);
        }
        else HudArt.Icon(ci, "kilic", ic, inner * 0.95f, Colors.White, shadow: true);
        HudArt.Text(ci, Active ? "DURDUR" : "SALDIR", c + new Vector2(0, inner * 0.56f), (int)(inner * 0.24f), Colors.White, 6);
        if (_pressedAnim > 0) ci.DrawCircle(c, inner, new Color(1, 1, 1, 0.18f * _pressedAnim));
    }

    void DrawSlot(CanvasItem ci, Vector2 c, float r)
    {
        bool empty = Empty;
        ci.DrawCircle(c + new Vector2(0, r * 0.06f), r * 1.02f, new Color(0, 0, 0, empty ? 0.25f : 0.45f));
        if (empty)
        {
            ci.DrawCircle(c, r, new Color(0.02f, 0.03f, 0.06f, 0.4f));
            ci.DrawArc(c, r, 0, Mathf.Tau, 48, new Color(HudArt.Gold, 0.35f), 3, true);
        }
        else if (HudArt.SkillOfKey(Icon) is SkillDef sk)
            DrawSkillSlot(ci, c, r, sk);
        else
        {
            HudArt.Orb(ci, c, r, HudArt.Navy, Style == Kind.Item ? new Color(0.22f, 0.2f, 0.26f) : HudArt.NavyLight);
            var ic = Locked ? new Color(0.6f, 0.6f, 0.65f, 0.45f) : Colors.White;
            if (Icon != "") HudArt.Icon(ci, Icon, c + new Vector2(0, Badge != "" ? -r * 0.06f : 0), r * 1.05f, ic, shadow: true, mono: Locked);
            else HudArt.Text(ci, Text, c, (int)(r * 0.3f), ic, 4);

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
                ci.DrawColoredPolygon(pts, new Color(0, 0, 0, 0.62f));
                ci.DrawCircle(c, r * 0.97f, new Color(0, 0, 0, 0.18f));
            }
            if (Locked)
            {
                ci.DrawCircle(c, r * 0.97f, new Color(0, 0, 0, 0.35f));
                HudArt.Icon(ci, "kilit", c + new Vector2(0, -r * 0.12f), r * 0.75f, new Color(0.95f, 0.88f, 0.7f, 0.9f), shadow: true, mono: true);
            }

            HudArt.GoldRing(ci, c, r + 2);
            if (NoMana && !Locked) ci.DrawArc(c, r - 1, 0, Mathf.Tau, 56, new Color(0.95f, 0.25f, 0.2f, 0.95f), Mathf.Max(2, r * 0.05f), true);

            if (Cooldown > 0 && CooldownText != "")
                HudArt.Text(ci, CooldownText, c, (int)(r * 0.62f), Colors.White, 8);
            if (Badge != "")
                DrawPill(ci, c + new Vector2(0, r * 0.78f), Badge, (int)Mathf.Max(18, r * 0.3f),
                    Locked ? new Color(1f, 0.85f, 0.55f) : NoMana ? new Color(1f, 0.55f, 0.5f) : new Color(0.75f, 0.88f, 1f));

            if (_flash > 0)
            {
                ci.DrawCircle(c, r, new Color(1f, 0.95f, 0.75f, 0.35f * _flash));
                ci.DrawArc(c, r * (1.05f + 0.25f * (1 - _flash)), 0, Mathf.Tau, 56, new Color(1f, 0.9f, 0.55f, _flash), 5, true);
            }
        }

        if (Slot != "")
        {
            var sc = c + new Vector2(-r * 0.78f, -r * 0.78f);
            float sr = Mathf.Max(15, r * 0.24f);
            ci.DrawCircle(sc, sr, new Color(0.02f, 0.03f, 0.06f, 0.85f));
            ci.DrawArc(sc, sr, 0, Mathf.Tau, 24, new Color(HudArt.Gold, 0.7f), 2, true);
            HudArt.Text(ci, Slot, sc, (int)(sr * 1.05f), new Color(1f, 0.93f, 0.7f), 0);
        }
    }

    /// Skill yuvası: SkillArt şablonu (tipin çerçevesi, sembol, güç çentikleri); bekleme çerçevenin içinde saat
    /// yönünde azalan karanlık dilim ve saniye. MP rozeti yalnız kilitliyken (seviye) ya da MP yetmezken görünür:
    /// MP ve bekleme uzun basınca açılan kutuda yazar.
    void DrawSkillSlot(CanvasItem ci, Vector2 c, float r, SkillDef sk)
    {
        float tr = r * 0.95f;
        SkillArt.Tile(ci, c, tr, sk, Locked);
        if (Cooldown > 0) SkillArt.Cooldown(ci, c, tr, sk.IconType, Cooldown);
        if (!Locked && NoMana)   // kilitli olan sönük çizilir, altındaki rozet nedenini yazar (Sv 25, Yay)
            SkillArt.Outline(ci, c, tr, sk.IconType, new Color(0.95f, 0.25f, 0.2f, 0.95f), Mathf.Max(3, r * 0.08f));
        if (Cooldown > 0 && CooldownText != "")
            HudArt.Text(ci, CooldownText, c, (int)(r * 0.62f), Colors.White, 8);
        if (Badge != "" && (Locked || NoMana))
            DrawPill(ci, c + new Vector2(0, r * 0.82f), Badge, (int)Mathf.Max(18, r * 0.3f),
                Locked ? new Color(1f, 0.85f, 0.55f) : new Color(1f, 0.55f, 0.5f));
        if (_flash > 0)
        {
            SkillArt.Outline(ci, c, tr * (1.04f + 0.2f * (1 - _flash)), sk.IconType, new Color(1f, 0.9f, 0.55f, _flash), 5);
        }
    }

    void DrawPill(CanvasItem ci, Vector2 c, string text, int fs, Color col)
    {
        var font = UiYazi.Kalin;
        float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, fs).X + fs * 0.8f;
        float h = fs * 1.2f;
        HudArt.RoundRect(ci, new Rect2(c.X - w / 2, c.Y - h / 2, w, h), new Color(0.02f, 0.03f, 0.06f, 0.85f), (int)(h / 2), new Color(HudArt.Gold, 0.45f), 1);
        HudArt.Text(ci, text, c, fs, col, 0);
    }
}
