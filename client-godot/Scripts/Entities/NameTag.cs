// Karakterin başının üstündeki isim etiketi ve konuşma balonu (her zaman kameraya döner).
// Oyuncularda adın solunda küçük sınıf simgesi; adın üstünde kontrol etkileri (sersem, don, kafes, kör, susturma,
// yavaş) simge ve kalan süreyle (Okunurluk.cs), diğer etkiler yazıyla.
// Öbür ırktan oyuncuda en üstte küçük kırmızı üçgen (Yavuz 17.12.2026): adlar görünmeyecek kadar uzaktan da
// tıklamadan düşman olduğu anlaşılsın.

using Godot;

public partial class NameTag : Node3D
{
    Label3D _name;
    Label3D _bubble;
    Label3D _title;
    Label3D _clan;
    Label3D _fx;
    Sprite3D _classIcon;
    Sprite3D _enemy;
    static ImageTexture _enemyTex;
    Node3D _ccRow;
    readonly System.Collections.Generic.List<(string code, Sprite3D icon, Label3D time)> _cc = new();
    EtkiSureleri _sure;
    double _ccTick;
    double _bubbleUntil;

    const float LabelPx = 0.0007f;   // etiketlerin piksel boyu (FixedSize: ekranda hep aynı)
    const float IconPx = 128f;       // Simgeler/*.svg içe aktarılınca 128 px

    public override void _Ready()
    {
        // Her varlıkta bir etiket var: kare güncellemesi yalnız konuşma balonu ya da süreli etki varken açık
        // (ShowChat / SetEffects açar, _Process işi bitince kapatır).
        SetProcess(false);
        _name = new Label3D
        {
            Font = UiYazi.Kalin,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 48,
            OutlineSize = 14,
            FixedSize = true,      // uzaklıktan bağımsız, ekranda hep aynı boyda
            PixelSize = 0.0007f,
            OutlineModulate = new Color(0, 0, 0, 0.85f),
            NoDepthTest = false,
            VisibilityRangeEnd = 45f,
        };
        AddChild(_name);

        // NPC unvanı ("‹Dükkân›"): adın hemen altında, küçük ve soluk.
        _title = new Label3D
        {
            Font = UiYazi.Kalin,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 34,
            OutlineSize = 10,
            FixedSize = true,
            PixelSize = 0.0007f,
            Modulate = new Color(0.95f, 0.9f, 0.75f, 0.9f),
            OutlineModulate = new Color(0, 0, 0, 0.85f),
            VerticalAlignment = VerticalAlignment.Top,
            VisibilityRangeEnd = 45f,
            Visible = false,
        };
        AddChild(_title);

        // Oyuncunun klanı ("<Kurt Ordusu>", 0.87.0): adın altında (unvan varsa onun da altında), yeşil ve küçük.
        _clan = new Label3D
        {
            Font = UiYazi.Kalin,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 32,
            OutlineSize = 10,
            FixedSize = true,
            PixelSize = 0.0007f,
            Modulate = new Color(0.6f, 1f, 0.6f, 0.95f),
            OutlineModulate = new Color(0, 0, 0, 0.85f),
            VerticalAlignment = VerticalAlignment.Top,
            VisibilityRangeEnd = 45f,
            Visible = false,
        };
        AddChild(_clan);

        // Süreli etkiler ("Sersem · Yavaş"): adın üstünde, küçük ve sarımsı (kurgu 4.1).
        _fx = new Label3D
        {
            Font = UiYazi.Kalin,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 32,
            OutlineSize = 10,
            FixedSize = true,
            PixelSize = 0.0007f,
            Modulate = new Color(1f, 0.85f, 0.45f),
            OutlineModulate = new Color(0, 0, 0, 0.85f),
            VerticalAlignment = VerticalAlignment.Bottom,
            Position = new Vector3(0, 0.22f, 0),
            VisibilityRangeEnd = 45f,
            Visible = false,
        };
        AddChild(_fx);

        _classIcon = new Sprite3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FixedSize = true,
            PixelSize = LabelPx * 42f / IconPx,
            NoDepthTest = false,
            VisibilityRangeEnd = 45f,
            Visible = false,
            Shaded = false,
            AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,   // yazı gibi: yere gölge düşürmez (Label3D'de zaten kapalı)
        };
        AddChild(_classIcon);
        _enemy = new Sprite3D
        {
            Name = "DusmanIsareti",
            Texture = DusmanUcgeni(),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FixedSize = true,
            PixelSize = LabelPx * EnemyPx / EnemyTexPx,
            Shaded = false,
            NoDepthTest = true,
            RenderPriority = 11,
            AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = 90f,   // adlardan (45 m) uzağa da görünür
            Visible = false,
        };
        AddChild(_enemy);
        _ccRow = new Node3D { Name = "Kontrol", Visible = false };
        AddChild(_ccRow);

        _bubble = new Label3D
        {
            Font = UiYazi.Kalin,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 40,
            OutlineSize = 12,
            FixedSize = true,
            PixelSize = 0.0007f,
            Modulate = new Color(1f, 1f, 0.85f),
            OutlineModulate = new Color(0, 0, 0, 0.9f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Width = 420,
            VerticalAlignment = VerticalAlignment.Bottom,
            Position = new Vector3(0, 0.6f, 0),
            VisibilityRangeEnd = 30f,
            Visible = false,
        };
        AddChild(_bubble);
    }

    /// Adın yazı boyu: oyuncu/NPC 48 (varsayılan), canavar daha küçük (Yavuz, 20.12.2026).
    public const int KucukAd = 36;
    public void SetFontSize(int size)
    {
        _name.FontSize = size;
        _name.OutlineSize = Mathf.RoundToInt(size * 14f / 48f);
        PlaceClassIcon();
    }

    public void Set(string displayName, Color color)
    {
        _name.Text = displayName ?? "";
        _name.Modulate = color;
        PlaceClassIcon();
    }

    const float EnemyPx = 40f;      // üçgenin ekrandaki boyu (etiket pikseli)
    const int EnemyTexPx = 64;

    /// Öbür ırktan oyuncu: başın en üstünde küçük kırmızı üçgen.
    public void SetEnemy(bool on)
    {
        _enemy.Visible = on;
        PlaceEnemy();
    }

    /// Üçgen adın üstünde; kontrol simgeleri ya da yazılı etkiler varsa onların da üstünde.
    void PlaceEnemy()
    {
        if (_enemy == null || !_enemy.Visible) return;
        float y = _ccRow.Visible ? 124f : 62f;
        _enemy.Position = _ccRow.Position;
        _enemy.Offset = new Vector2(0, y * EnemyTexPx / EnemyPx);
    }

    /// Aşağı bakan kırmızı üçgen, koyu kenarlı (kodla çizilir, bir kez; 4x4 örnekle yumuşak kenar).
    static ImageTexture DusmanUcgeni()
    {
        if (_enemyTex != null) return _enemyTex;
        int n = EnemyTexPx;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var a = new Vector2(4, 8); var b = new Vector2(n - 4, 8); var c = new Vector2(n * 0.5f, n - 6);
        float Kenar(Vector2 p) // üçgenin içinde kenara uzaklık (dışarıda negatif)
        {
            float d = float.MaxValue;
            foreach (var (u, v) in new[] { (a, b), (b, c), (c, a) })
            {
                var e = v - u; var nn = new Vector2(e.Y, -e.X).Normalized();
                d = Mathf.Min(d, (p - u).Dot(nn));
            }
            return d;
        }
        if (Kenar((a + b + c) / 3f) < 0) { (a, b) = (b, a); }   // kenar yönü içeriyi pozitif yapsın
        var dolgu = Irk.DusmanAdi; var ust = new Color(1f, 0.62f, 0.55f); var cizgi = new Color(0.08f, 0.02f, 0.02f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float ic = 0, kn = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                    {
                        float d = Kenar(new Vector2(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f));
                        if (d >= 5f) ic += 1f / 16f; else if (d >= 0f) kn += 1f / 16f;
                    }
                float al = ic + kn;
                if (al <= 0) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                var renk = dolgu.Lerp(ust, Mathf.Clamp(1f - (y - 8f) / (n * 0.6f), 0f, 1f) * 0.45f);
                var px = cizgi.Lerp(renk, ic / al);
                px.A = al;
                img.SetPixel(x, y, px);
            }
        return _enemyTex = ImageTexture.CreateFromImage(img);
    }

    /// Adın dış çizgisinin rengi (öbür ırkta altın / gümüş; Irk.AdCizgi).
    public void SetOutline(Color c) => _name.OutlineModulate = c;

    /// Adın solundaki küçük sınıf simgesi (game-icons.net). null: gizli.
    public void SetClassIcon(Texture2D tex, Color color)
    {
        _classIcon.Texture = tex;
        _classIcon.Modulate = color;
        _classIcon.Visible = tex != null;
        PlaceClassIcon();
    }

    /// Simge adın sol kenarına: yazının genişliği font ölçüsünden (ekran pikseli, etiketle aynı ölçek).
    void PlaceClassIcon()
    {
        if (_classIcon == null || !_classIcon.Visible) return;
        var font = _name.Font ?? ThemeDB.FallbackFont;
        float w = font.GetStringSize(_name.Text, HorizontalAlignment.Left, -1, _name.FontSize).X;
        float k = IconPx / 42f;   // etiket pikselinden simge dokusu pikseline
        _classIcon.Offset = new Vector2(-(w * 0.5f + 28f) * k, 0);
    }

    /// Adın altındaki küçük unvan (NPC'ler için). Boşsa gizlenir; ad o zaman biraz yukarı kalkar.
    public void SetTitle(string title)
    {
        bool on = !string.IsNullOrEmpty(title);
        _title.Text = on ? "‹" + title + "›" : "";
        _title.Visible = on;
        LayoutUnder();
    }

    /// Adın altındaki klan adı ("<Klan>"). Boşsa gizlenir.
    public void SetClan(string clan)
    {
        if (_clan == null) return;
        bool on = !string.IsNullOrEmpty(clan);
        _clan.Text = on ? "<" + clan + ">" : "";
        _clan.Visible = on;
        LayoutUnder();
    }

    // Ad satırı bağlantı noktasının üstünde; unvan ve klan altında (ikisi de varsa klan unvanın altında).
    void LayoutUnder()
    {
        bool title = _title.Visible, clan = _clan != null && _clan.Visible;
        _name.VerticalAlignment = title || clan ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        if (_clan != null) _clan.Offset = new Vector2(0, title ? -44 : 0);
    }

    /// Üstündeki etkiler (sunucudaki kodlar: sersem, yavas...). Kontrol etkileri simge + kalan süre (sure: bitiş
    /// zamanları; null ya da eski sunucuda süresiz), buff'lar hiç (buff çubuğunda), diğerleri yazıyla. Boşsa gizlenir.
    public void SetEffects(System.Collections.Generic.IEnumerable<string> codes, EtkiSureleri sure = null)
    {
        if (_fx == null) return;
        _sure = sure;
        var names = new System.Collections.Generic.List<string>();
        var cc = new System.Collections.Generic.List<string>();
        if (codes != null)
            foreach (var c in codes)
                if (Simge.KontrolMu(c) && Simge.Kontrol(c) != null) cc.Add(c);
                else if (HudArt.BuffIcon(c) == "") names.Add(GameTexts.EffectName(c));
                // Buff'lar (SC, Şifacı buff'ları, skill güçlendirmeleri) adın üstünde yazılmaz: buff çubuğunda
                // simgeleriyle görünüyor (Yavuz isteği 17.12.2026).
        cc.Sort((a, b) => System.Array.IndexOf(Simge.Kontroller, a).CompareTo(System.Array.IndexOf(Simge.Kontroller, b)));
        _fx.Text = string.Join(" · ", names);
        _fx.Visible = names.Count > 0;
        // Simge satırı adın üstünde (ekran pikseliyle: uzaklıktan bağımsız); yazılı etkiler varsa onların da üstünde.
        _ccRow.Position = new Vector3(0, names.Count > 0 ? 0.22f : 0f, 0);
        const float iconY = 64f, timeY = 34f;
        foreach (var x in _cc) { x.icon.QueueFree(); x.time.QueueFree(); }
        _cc.Clear();
        float step = 62f, x0 = -(cc.Count - 1) * step * 0.5f;
        for (int i = 0; i < cc.Count; i++)
        {
            float k = IconPx / 40f;
            var icon = new Sprite3D
            {
                Texture = Simge.Kontrol(cc[i]), Modulate = Simge.KontrolRengi(cc[i]),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = LabelPx * 40f / IconPx,
                Offset = new Vector2((x0 + i * step) * k, iconY * k), Shaded = false, NoDepthTest = true, RenderPriority = 12,
                AlphaCut = SpriteBase3D.AlphaCutMode.Discard, VisibilityRangeEnd = 45f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            var time = new Label3D
            {
                Font = UiYazi.Kalin,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = LabelPx,
                FontSize = 28, OutlineSize = 9, OutlineModulate = new Color(0, 0, 0, 0.9f), Modulate = Colors.White,
                Offset = new Vector2(x0 + i * step, timeY), NoDepthTest = true, RenderPriority = 13, VisibilityRangeEnd = 45f,
            };
            _ccRow.AddChild(icon);
            _ccRow.AddChild(time);
            _cc.Add((cc[i], icon, time));
        }
        _ccRow.Visible = cc.Count > 0;
        _ccTick = 0;
        if (cc.Count > 0) SetProcess(true);
        PlaceEnemy();
    }

    public void SetHeight(float h) => Position = new Vector3(0, h, 0);

    /// Konuşma balonu birkaç saniye görünür.
    public void ShowChat(string text, double seconds = 6)
    {
        _bubble.Text = text;
        _bubble.Visible = true;
        SetProcess(true);
        _bubbleUntil = Time.GetTicksMsec() / 1000.0 + seconds;
    }

    public override void _Process(double delta)
    {
        if (_bubble.Visible && Time.GetTicksMsec() / 1000.0 > _bubbleUntil) _bubble.Visible = false;
        if (!_bubble.Visible && _cc.Count == 0)
        {
            SetProcess(false);
            return;
        }
        if (_cc.Count > 0 && (_ccTick -= delta) <= 0)
        {
            _ccTick = 0.1;
            foreach (var (code, _, time) in _cc) time.Text = EtkiSureleri.Yazi(_sure?.Kalan(code) ?? -1);
        }
    }
}
