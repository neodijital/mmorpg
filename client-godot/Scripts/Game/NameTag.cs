// Karakterin başının üstündeki isim etiketi ve konuşma balonu (her zaman kameraya döner).
// Oyuncularda adın solunda küçük sınıf simgesi; adın üstünde kontrol etkileri (sersem, don, kafes, kör, susturma,
// yavaş) simge ve kalan süreyle (Okunurluk.cs), diğer etkiler yazıyla.

using Godot;

public partial class NameTag : Node3D
{
    Label3D _name;
    Label3D _bubble;
    Label3D _title;
    Label3D _fx;
    Sprite3D _classIcon;
    Node3D _ccRow;
    readonly System.Collections.Generic.List<(string code, Sprite3D icon, Label3D time)> _cc = new();
    EtkiSureleri _sure;
    double _ccTick;
    double _bubbleUntil;

    const float LabelPx = 0.0007f;   // etiketlerin piksel boyu (FixedSize: ekranda hep aynı)
    const float IconPx = 128f;       // Simgeler/*.svg içe aktarılınca 128 px

    public override void _Ready()
    {
        _name = new Label3D
        {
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

        // Süreli etkiler ("Sersem · Yavaş"): adın üstünde, küçük ve sarımsı (kurgu 4.1).
        _fx = new Label3D
        {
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
        };
        AddChild(_classIcon);
        _ccRow = new Node3D { Name = "Kontrol", Visible = false };
        AddChild(_ccRow);

        _bubble = new Label3D
        {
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

    public void Set(string displayName, Color color)
    {
        _name.Text = displayName ?? "";
        _name.Modulate = color;
        PlaceClassIcon();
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
        // Ad satırı bağlantı noktasının üstünde, unvan altında durur.
        _name.VerticalAlignment = on ? VerticalAlignment.Bottom : VerticalAlignment.Center;
    }

    /// Üstündeki etkiler (sunucudaki kodlar: sersem, yavas...). Kontrol etkileri simge + kalan süre (sure: bitiş
    /// zamanları; null ya da eski sunucuda süresiz), diğerleri yazıyla. Boşsa gizlenir.
    public void SetEffects(System.Collections.Generic.IEnumerable<string> codes, EtkiSureleri sure = null)
    {
        if (_fx == null) return;
        _sure = sure;
        var names = new System.Collections.Generic.List<string>();
        var cc = new System.Collections.Generic.List<string>();
        if (codes != null)
            foreach (var c in codes)
                if (Simge.KontrolMu(c) && Simge.Kontrol(c) != null) cc.Add(c);
                else names.Add(GameTexts.EffectName(c));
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
            };
            var time = new Label3D
            {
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
    }

    public void SetHeight(float h) => Position = new Vector3(0, h, 0);

    /// Konuşma balonu birkaç saniye görünür.
    public void ShowChat(string text, double seconds = 6)
    {
        _bubble.Text = text;
        _bubble.Visible = true;
        _bubbleUntil = Time.GetTicksMsec() / 1000.0 + seconds;
    }

    public override void _Process(double delta)
    {
        if (_bubble.Visible && Time.GetTicksMsec() / 1000.0 > _bubbleUntil) _bubble.Visible = false;
        if (_cc.Count > 0 && (_ccTick -= delta) <= 0)
        {
            _ccTick = 0.1;
            foreach (var (code, _, time) in _cc) time.Text = EtkiSureleri.Yazi(_sure?.Kalan(code) ?? -1);
        }
    }
}
