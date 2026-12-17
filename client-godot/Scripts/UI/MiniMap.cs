// Harita: sağ üstte küçük harita (oyuncunun çevresi), dokununca tam ekran büyük harita.
//   - Renkli daireler: canavarların sürekli doğduğu bölgeler (bosslar hariç; sunucu GameData'da gönderir).
//     Renk oyuncunun seviyesine göre: yeşil = seviyene uygun, turuncu/kırmızı = zor, gri = kolay.
//   - Mor elmas: geçit taşı (nereye gittiği yazar). Altın daire: şehir.
//   - Altın "!": harita görevinin gidilecek yeri ya da kesilecek canavarının bölgeleri.
//   - Noktalar: görünürdeki canavarlar (kırmızı), NPC'ler (sarı), oyuncular (mavi). Ok: sen ve kameranın baktığı yön.
// Büyük haritada sağdaki listeden bir canavara dokununca bölgesi haritada yanıp söner; üstteki sekmelerle
// diğer haritalara bakılabilir. Harita kuzey yukarı çizilir (dünyada -Z yönü yukarı).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

/// Bir haritanın (MapDef) belirli bir dikdörtgen kısmını çizer.
public partial class MapView : Control
{
    public MapDef Map;
    public Rect2 View;          // gösterilen dünya alanı: Position = (x, z) sol üst, Size = (genişlik, yükseklik) metre
    public bool Big;            // büyük harita: yazılar ve geçit adları
    public string Highlight;    // bu canavarın bölgeleri yanıp söner
    double _time, _sinceDraw;

    public MapView() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _time += delta;
        _sinceDraw += delta;
        // Telefon için: küçük harita saniyede 15, büyük harita 30 kez çizilir (her karede değil).
        if (_sinceDraw < (Big ? 1.0 / 30 : 1.0 / 15)) return;
        _sinceDraw = 0;
        QueueRedraw();
    }

    Vector2 ToScreen(float x, float z) => new Vector2((x - View.Position.X) / View.Size.X * Size.X, (z - View.Position.Y) / View.Size.Y * Size.Y);
    float Scale => Size.X / View.Size.X;

    public static Color SpawnColor(MapSpawn s, int level)
    {
        if (level < s.MinLevel - 2) return new Color(0.92f, 0.22f, 0.18f);   // çok zor
        if (level < s.MinLevel) return new Color(0.98f, 0.6f, 0.15f);        // biraz zor
        if (level > s.MaxLevel + 2) return new Color(0.62f, 0.66f, 0.72f);   // kolay (az XP)
        return new Color(0.35f, 0.9f, 0.35f);                                // tam seviyene göre
    }

    /// Harita görevleri: açık görevin gidilecek yeri ve kesilecek canavarının bölgeleri altın "!" ile.
    void DrawQuestMarks(int level, float pulse)
    {
        var st = NetworkManager.Instance?.Client?.Rewards;
        if (st == null) return;
        foreach (var q in st.MapQuests)
        {
            if (!QuestLogWindow.IsOpen(q, level)) continue;
            if (q.HasTarget && q.Target != null)
            {
                if (q.Target.X >= Map.Min.X && q.Target.X <= Map.Max.X && q.Target.Z >= Map.Min.Z && q.Target.Z <= Map.Max.Z)
                    QuestMark(ToScreen(q.Target.X, q.Target.Z), pulse);
            }
            else if (q.MonsterId != "" && q.MapId == Map.Id)
                foreach (var s in Map.Spawns)
                    if (s.MonsterId == q.MonsterId) QuestMark(ToScreen(s.Center.X, s.Center.Z), pulse);
        }
    }

    void QuestMark(Vector2 c, float pulse)
    {
        float r = Big ? 19 : 10;
        DrawCircle(c, r + 4 * pulse, new Color(HudArt.Gold, 0.25f));
        DrawCircle(c, r, new Color(0.12f, 0.09f, 0.03f, 0.92f));
        DrawArc(c, r, 0, Mathf.Tau, 24, HudArt.Gold, 2, true);
        HudArt.Text(this, "!", c, Big ? 30 : 17, HudArt.Gold, 0);
    }

    /// Arka planlı yazı; dolu yerlere denk gelmesin diye birkaç konum dener.
    void Label(string text, Vector2 c, float r, int fs, Color col, List<Rect2> used, bool strong, bool below = false)
    {
        var font = ThemeDB.FallbackFont;
        var sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, fs) + new Vector2(14, 6);
        var tries = new List<Vector2>();
        Vector2 up = c + new Vector2(0, -r - sz.Y / 2 - 3), down = c + new Vector2(0, r + sz.Y / 2 + 3);
        if (below) { tries.Add(down); tries.Add(up); } else { tries.Add(up); tries.Add(down); }
        tries.Add(c + new Vector2(r + sz.X / 2 + 4, 0));
        tries.Add(c + new Vector2(-r - sz.X / 2 - 4, 0));
        tries.Add(down + new Vector2(0, sz.Y + 2));
        Rect2 rect = default;
        bool ok = false;
        foreach (var p in tries)
        {
            rect = new Rect2(p - sz / 2, sz);
            ok = true;
            foreach (var u in used) if (u.Intersects(rect)) { ok = false; break; }
            if (ok) break;
        }
        if (!ok) rect = new Rect2(tries[0] - sz / 2, sz);
        used.Add(rect);
        HudArt.RoundRect(this, rect, new Color(0.02f, 0.03f, 0.05f, strong ? 0.9f : 0.68f), (int)(sz.Y / 2), strong ? new Color(1, 1, 1, 0.8f) : null, 2);
        HudArt.Text(this, text, rect.GetCenter(), fs, strong ? Colors.White : col, 0);
    }

    public override void _Draw()
    {
        var full = new Rect2(Vector2.Zero, Size);
        if (Map == null)
        {
            DrawRect(full, new Color(0.05f, 0.06f, 0.09f));
            return;
        }
        int level = NetworkManager.Instance?.Client?.Me?.Level ?? 1;
        var ground = GameDB.ParseColor(Map.GroundColor, new Color(0.25f, 0.4f, 0.22f));
        DrawRect(full, new Color(0.04f, 0.05f, 0.07f));
        // Harita zemini ve 128 m'lik ızgara
        var a = ToScreen(Map.Min.X, Map.Min.Z);
        var b = ToScreen(Map.Max.X, Map.Max.Z);
        DrawRect(new Rect2(a, b - a), ground.Darkened(0.45f));
        // Arazi kabartması (dağlar, tepeler, uçurumlar).
        var relief = Terrain.ForMap(Map.Id)?.Relief(ground.Darkened(0.35f));
        if (relief != null) DrawTextureRect(relief, new Rect2(a, b - a), false);
        for (float g = 128; g < Map.Max.Z - Map.Min.Z; g += 128)
        {
            var gx = ToScreen(Map.Min.X + g, 0).X;
            var gz = ToScreen(0, Map.Min.Z + g).Y;
            DrawLine(new Vector2(gx, a.Y), new Vector2(gx, b.Y), new Color(1, 1, 1, 0.05f), 1);
            DrawLine(new Vector2(a.X, gz), new Vector2(b.X, gz), new Color(1, 1, 1, 0.05f), 1);
        }
        DrawRect(new Rect2(a, b - a), new Color(HudArt.Gold, 0.35f), false, 2);

        float sc = Scale;
        var used = new List<Rect2>();
        // Şehir
        if (Map.City != null && Map.CityRadius > 0)
        {
            var c = ToScreen(Map.City.X, Map.City.Z);
            float r = Mathf.Max(Map.CityRadius * sc, 8);
            DrawCircle(c, r, new Color(HudArt.Gold, 0.18f));
            DrawArc(c, r, 0, Mathf.Tau, 40, new Color(HudArt.Gold, 0.8f), 2, true);
            HudArt.Icon(this, "sehir", c, Mathf.Clamp(r * 0.9f, 16, Big ? 40 : 26), HudArt.Gold, shadow: true, mono: true);
            var city = NetworkManager.Instance?.Client?.Data?.City;
            if (Big) Label(string.IsNullOrEmpty(city?.Name) ? "Şehir" : city.Name, c, r, 19, HudArt.Gold, used, false, below: true);
            // Pazar meydanı: şehrin içinde turkuaz dikdörtgen.
            if (city?.BazaarCenter != null && city.BazaarWidth > 0)
            {
                var ba = ToScreen(city.BazaarCenter.X - city.BazaarWidth / 2, city.BazaarCenter.Z - city.BazaarDepth / 2);
                var bb = ToScreen(city.BazaarCenter.X + city.BazaarWidth / 2, city.BazaarCenter.Z + city.BazaarDepth / 2);
                var rect = new Rect2(new Vector2(Mathf.Min(ba.X, bb.X), Mathf.Min(ba.Y, bb.Y)), (bb - ba).Abs());
                if (rect.Size.X >= 4)
                {
                    DrawRect(rect, new Color(ChatPanel.TradeColor, 0.3f));
                    DrawRect(rect, new Color(ChatPanel.TradeColor, 0.9f), false, 2);
                    if (Big) Label(city.BazaarName, rect.GetCenter(), rect.Size.Y / 2, 16, ChatPanel.TradeColor, used, false, below: true);
                }
            }
        }

        // Canavar bölgeleri
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)_time * 6);
        foreach (var s in Map.Spawns)
        {
            var c = ToScreen(s.Center.X, s.Center.Z);
            float r = Mathf.Max(s.Radius * sc, Big ? 9 : 6);
            var col = SpawnColor(s, level);
            bool hl = Highlight != null && Highlight == s.MonsterId;
            DrawCircle(c, r, new Color(col, hl ? 0.35f + 0.35f * pulse : 0.26f));
            DrawArc(c, r, 0, Mathf.Tau, 32, new Color(col, 0.9f), hl ? 4 : 2, true);
            if (hl) DrawArc(c, r + 6 + 6 * pulse, 0, Mathf.Tau, 32, new Color(1, 1, 1, 0.8f - 0.5f * pulse), 3, true);
            bool elite = s.Count <= 2;
            if (elite) HudArt.Icon(this, "yildiz", c, Mathf.Clamp(r * 0.9f, 12, 24), new Color(1f, 0.85f, 0.3f), shadow: true, mono: true);
        }

        // Geçitler
        foreach (var g in Map.Gates)
        {
            var c = ToScreen(g.Pos.X, g.Pos.Z);
            float d = Big ? 13 : 9;
            DrawColoredPolygon(new[] { c + new Vector2(0, -d), c + new Vector2(d, 0), c + new Vector2(0, d), c + new Vector2(-d, 0) }, new Color(0.7f, 0.45f, 1f));
            DrawPolyline(new[] { c + new Vector2(0, -d), c + new Vector2(d, 0), c + new Vector2(0, d), c + new Vector2(-d, 0), c + new Vector2(0, -d) }, Colors.White, 2, true);
        }
        // Bölge tüccarları (iksir alınır). Şehirdeki Tüccar şehir simgesinin içinde kalır, ayrıca çizilmez.
        foreach (var sh in Map.Shops)
        {
            if (Map.City != null && new Vector2(sh.Pos.X - Map.City.X, sh.Pos.Z - Map.City.Z).Length() < Map.CityRadius) continue;
            var c = ToScreen(sh.Pos.X, sh.Pos.Z);
            float d = Big ? 40 : 24;
            DrawCircle(c, d * 0.62f, new Color(0.1f, 0.08f, 0.04f, 0.75f));
            DrawArc(c, d * 0.62f, 0, Mathf.Tau, 24, HudArt.Gold, 2, true);
            HudArt.Icon(this, "iksir_can", c, d, HudArt.Gold, shadow: false);
            used.Add(new Rect2(c - new Vector2(d, d) * 0.62f, new Vector2(d, d) * 1.24f)); // yazılar simgenin üstüne binmesin
            if (Big) Label(string.IsNullOrEmpty(sh.Name) ? "Tüccar" : sh.Name + " (Tüccar)", c, d * 0.62f, 17, HudArt.Gold, used, false, below: false);
        }
        DrawQuestMarks(level, pulse);

        if (Big)
        {
            // Yan yana duran geçitler (şehirdeki gibi) tek yazıda: "Geçit → Orman / Bataklık / Kanyon".
            var done = new HashSet<int>();
            for (int i = 0; i < Map.Gates.Count; i++)
            {
                if (done.Contains(i)) continue;
                var g = Map.Gates[i];
                var names = new List<string> { g.TargetName != "" ? g.TargetName : "?" };
                var sum = new Vector2(g.Pos.X, g.Pos.Z);
                int n = 1;
                for (int j = i + 1; j < Map.Gates.Count; j++)
                {
                    var h = Map.Gates[j];
                    if (new Vector2(h.Pos.X - g.Pos.X, h.Pos.Z - g.Pos.Z).Length() > 40) continue;
                    done.Add(j);
                    names.Add(h.TargetName != "" ? h.TargetName : "?");
                    sum += new Vector2(h.Pos.X, h.Pos.Z);
                    n++;
                }
                var c = ToScreen(sum.X / n, sum.Y / n);
                Label((n > 1 ? "Geçitler → " : "Geçit → ") + string.Join(" / ", names), c, 14, 17, new Color(0.88f, 0.78f, 1f), used, false, below: true);
            }
        }

        // Büyük haritada bölge adları: üst üste binmesin diye önce üstüne, olmazsa altına, olmazsa yanına.
        if (Big)
        {
            foreach (var s in Map.Spawns)
            {
                var c = ToScreen(s.Center.X, s.Center.Z);
                float r = Mathf.Max(s.Radius * sc, 9);
                bool hl = Highlight != null && Highlight == s.MonsterId;
                string text = (GameDB.Monster(s.MonsterId)?.Name ?? s.MonsterId) + "  " +
                              (s.MinLevel == s.MaxLevel ? $"Sv {s.MinLevel}" : $"Sv {s.MinLevel}-{s.MaxLevel}");
                Label(text, c, r, hl ? 20 : 17, SpawnColor(s, level).Lightened(0.55f), used, hl);
            }
        }

        // Görünürdeki varlıklar (sadece oyuncunun bulunduğu haritada)
        var lp = LocalPlayer.Instance;
        bool here = lp != null && GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z)?.Id == Map.Id;
        if (here && WorldView.Instance != null)
        {
            foreach (var e in WorldView.Instance.Entities)
            {
                if (!IsInstanceValid(e) || e.Dead) continue;
                Color col;
                float r;
                switch (e.Kind)
                {
                    case EntityKind.Monster: col = new Color(1f, 0.3f, 0.25f); r = 3.5f; break;
                    case EntityKind.Npc: col = new Color(1f, 0.85f, 0.2f); r = 5f; break;
                    case EntityKind.Player: col = new Color(0.45f, 0.7f, 1f); r = 4.5f; break;
                    default: continue;
                }
                var c = ToScreen(e.GlobalPosition.X, e.GlobalPosition.Z);
                if (!full.HasPoint(c)) continue;
                DrawCircle(c, r + 1.5f, new Color(0, 0, 0, 0.6f));
                DrawCircle(c, r, col);
            }
        }

        // Oyuncu: kameranın baktığı yöne görüş konisi ve ok
        if (here)
        {
            var c = ToScreen(lp.GlobalPosition.X, lp.GlobalPosition.Z);
            float yaw = Mathf.DegToRad(CameraRig.Instance?.Yaw ?? 0);
            var fwd = new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw)); // kameranın yatay ileri yönü (x, z)
            float cone = Big ? 70 : 46;
            var l = fwd.Rotated(-0.55f) * cone;
            var rr = fwd.Rotated(0.55f) * cone;
            DrawColoredPolygon(new[] { c, c + l, c + rr }, new Color(1, 1, 1, 0.12f));
            float s = Big ? 16 : 12;
            var side = new Vector2(-fwd.Y, fwd.X);
            var tip = c + fwd * s;
            var pts = new[] { tip, c - fwd * s * 0.6f + side * s * 0.7f, c - fwd * s * 0.25f, c - fwd * s * 0.6f - side * s * 0.7f };
            DrawColoredPolygon(pts, Colors.White);
            DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, HudArt.GoldDark, 2, true);
        }
    }
}

/// Sağ üstteki küçük harita: oyuncunun çevresindeki MiniRange metre. Dokununca büyük harita açılır.
public partial class MiniMap : Control
{
    public Action OnOpen;
    public float MiniRange = 220f;
    MapView _view;
    Label _title;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var frame = new Panel { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.5f), BorderColor = new Color(HudArt.Gold, 0.7f), AntiAliasing = true };
        sb.SetBorderWidthAll(3);
        sb.SetCornerRadiusAll(14);
        frame.AddThemeStyleboxOverride("panel", sb);
        AddChild(frame);
        frame.AnchorRight = 1; frame.AnchorBottom = 1;
        frame.OffsetBottom = -34;
        _view = new MapView();
        frame.AddChild(_view);
        _view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _view.OffsetLeft = _view.OffsetTop = 3;
        _view.OffsetRight = _view.OffsetBottom = -3;

        var border = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        var bsb = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color(HudArt.Gold, 0.8f), AntiAliasing = true };
        bsb.SetBorderWidthAll(3);
        bsb.SetCornerRadiusAll(14);
        border.AddThemeStyleboxOverride("panel", bsb);
        AddChild(border);
        border.AnchorRight = 1; border.AnchorBottom = 1;
        border.OffsetBottom = -34;

        _title = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, ClipText = true };
        _title.AddThemeFontSizeOverride("font_size", 20);
        _title.AddThemeConstantOverride("outline_size", 5);
        _title.AddThemeColorOverride("font_outline_color", Colors.Black);
        _title.AddThemeColorOverride("font_color", new Color(1f, 0.93f, 0.78f));
        AddChild(_title);
        _title.AnchorTop = 1; _title.AnchorBottom = 1; _title.AnchorRight = 1;
        _title.OffsetTop = -32;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            OnOpen?.Invoke();
            AcceptEvent();
        }
    }

    public override void _Process(double delta)
    {
        var lp = LocalPlayer.Instance;
        if (lp == null || !IsVisibleInTree()) return;
        var p = lp.GlobalPosition;
        var map = GameDB.MapAt(p.X, p.Z);
        _view.Map = map;
        float w = MiniRange, h = MiniRange * (_view.Size.Y / Mathf.Max(1, _view.Size.X));
        _view.View = new Rect2(p.X - w / 2, p.Z - h / 2, w, h);
        string t = map != null ? map.Name : "";
        if (map != null) t += $"  {p.X - map.Min.X:0}, {p.Z - map.Min.Z:0}";
        _title.Text = t;
    }
}

/// Tam ekran büyük harita: solda haritanın tamamı, sağda harita sekmeleri, renk açıklaması ve canavar listesi.
public partial class WorldMapWindow : Control
{
    MapView _view;
    Label _title, _sub;
    VBoxContainer _tabs, _list;
    MapDef _shown;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(UiKit.Fill(new ColorRect { Color = new Color(0, 0, 0, 0.78f), MouseFilter = MouseFilterEnum.Ignore }));

        // Sol: harita karesi (ekran yüksekliğine sığar)
        var mapFrame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        mapFrame.AddThemeStyleboxOverride("panel", HudArt.PanelBox(6, 0.95f, 14));
        AddChild(mapFrame);
        mapFrame.AnchorTop = 0; mapFrame.AnchorBottom = 1;
        mapFrame.OffsetLeft = 30; mapFrame.OffsetTop = 24; mapFrame.OffsetBottom = -24;
        mapFrame.OffsetRight = 30 + 1032;
        _view = new MapView { Big = true, ClipContents = true };
        mapFrame.AddChild(_view);

        // Sağ panel
        var right = new PanelContainer();
        right.AddThemeStyleboxOverride("panel", HudArt.PanelBox(18, 0.95f));
        AddChild(right);
        right.AnchorLeft = 0; right.AnchorRight = 1; right.AnchorTop = 0; right.AnchorBottom = 1;
        right.OffsetLeft = 30 + 1032 + 20; right.OffsetRight = -30; right.OffsetTop = 24; right.OffsetBottom = -24;
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        right.AddChild(v);

        var head = new HBoxContainer();
        v.AddChild(head);
        var hv = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        head.AddChild(hv);
        _title = UiKit.Label(hv, "", UiTheme.FontLarge, HudArt.Gold);
        _sub = UiKit.Label(hv, "", UiTheme.FontSmall - 4, UiTheme.TextDim);
        var close = new IconButton("kapat", "", 86);
        close.Pressed += Close;
        head.AddChild(close);

        _tabs = new VBoxContainer();
        _tabs.AddThemeConstantOverride("separation", 6);
        v.AddChild(_tabs);

        // Renk açıklaması
        var legend = new HFlowContainer();
        legend.AddThemeConstantOverride("h_separation", 16);
        v.AddChild(legend);
        Legend(legend, new Color(0.35f, 0.9f, 0.35f), "Seviyene uygun");
        Legend(legend, new Color(0.98f, 0.6f, 0.15f), "Zor");
        Legend(legend, new Color(0.92f, 0.22f, 0.18f), "Çok zor");
        Legend(legend, new Color(0.62f, 0.66f, 0.72f), "Kolay");
        Legend(legend, new Color(0.7f, 0.45f, 1f), "Geçit");
        Legend(legend, new Color(1f, 0.85f, 0.3f), "★ Güçlü tek canavar");

        v.AddChild(new ColorRect { Color = new Color(HudArt.Gold, 0.3f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
        UiKit.Label(v, "Canavarlar (dokun: haritada göster)", UiTheme.FontSmall - 6, UiTheme.TextDim);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        v.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_list);

        Visible = false;
    }

    public override void _Notification(int what)
    {
        // Harita karesi: yükseklik kadar genişlik (ekran oranına göre).
        if (what == NotificationResized && _view != null)
        {
            var frame = _view.GetParent<Control>();
            float h = Size.Y - 48;
            frame.OffsetRight = 30 + h;
            var right = GetChild<Control>(GetChildCount() - 1);
            right.OffsetLeft = 30 + h + 20;
        }
    }

    static void Legend(Control parent, Color c, string text)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 6);
        parent.AddChild(h);
        var dot = new ColorRect { Color = c, CustomMinimumSize = new Vector2(18, 18), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        h.AddChild(dot);
        var l = UiKit.Label(h, text, 20, UiTheme.Text);
        l.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    public void Open()
    {
        var lp = LocalPlayer.Instance;
        var map = lp != null ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z) : null;
        Show(map ?? (GameDB.Ready ? new List<MapDef>(GameDB.Maps).Find(_ => true) : null));
        Visible = true;
    }

    public void Close() => Visible = false;

    public void Toggle()
    {
        if (Visible) Close();
        else Open();
    }

    void Show(MapDef map)
    {
        _shown = map;
        _view.Map = map;
        _view.Highlight = null;
        if (map != null)
        {
            _view.View = ContentRect(map);
            _title.Text = map.Name;
            _sub.Text = map.MinLevel > 0 ? $"Seviye {map.MinLevel}-{map.MaxLevel} bölgesi" : "";
        }
        BuildTabs();
        BuildList();
    }

    /// Haritanın dolu kısmı (bölgeler, geçitler, şehir) kare olarak; boş kenarlar gösterilmesin.
    static Rect2 ContentRect(MapDef map)
    {
        float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
        void Add(float x, float z, float r)
        {
            x0 = Mathf.Min(x0, x - r); z0 = Mathf.Min(z0, z - r);
            x1 = Mathf.Max(x1, x + r); z1 = Mathf.Max(z1, z + r);
        }
        foreach (var s in map.Spawns) Add(s.Center.X, s.Center.Z, s.Radius);
        foreach (var g in map.Gates) Add(g.Pos.X, g.Pos.Z, 0);
        if (map.City != null) Add(map.City.X, map.City.Z, map.CityRadius);
        float mw = map.Max.X - map.Min.X, mh = map.Max.Z - map.Min.Z;
        if (x0 > x1) return new Rect2(map.Min.X, map.Min.Z, mw, mh);
        float size = Mathf.Max(x1 - x0, z1 - z0) + 120; // kenarda yazılara yer
        size = Mathf.Clamp(size, 300, Mathf.Max(mw, mh));
        float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
        float left = Mathf.Clamp(cx - size / 2, map.Min.X, map.Max.X - size);
        float top = Mathf.Clamp(cz - size / 2, map.Min.Z, map.Max.Z - size);
        return new Rect2(left, top, size, size);
    }

    void BuildTabs()
    {
        foreach (Node n in _tabs.GetChildren()) n.QueueFree();
        var lp = LocalPlayer.Instance;
        var here = lp != null ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z) : null;
        HBoxContainer row = null;
        int i = 0;
        foreach (var m in GameDB.Maps)
        {
            if (i++ % 2 == 0)
            {
                row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 6);
                _tabs.AddChild(row);
            }
            var map = m;
            string text = m.Name + (here?.Id == m.Id ? "  (buradasın)" : "");
            var b = UiKit.Button(row, text, () => Show(map), m == _shown || m.Id == _shown?.Id ? UiTheme.AccentDark : UiTheme.Button, 22, 60);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
    }

    void BuildList()
    {
        foreach (Node n in _list.GetChildren()) n.QueueFree();
        if (_shown == null) return;
        int level = NetworkManager.Instance?.Client?.Me?.Level ?? 1;
        // Aynı canavarın bölgeleri tek satır: toplam adet.
        var rows = new Dictionary<string, (MapSpawn s, int count, int areas)>();
        var order = new List<string>();
        foreach (var s in _shown.Spawns)
        {
            if (rows.TryGetValue(s.MonsterId, out var r)) rows[s.MonsterId] = (r.s, r.count + s.Count, r.areas + 1);
            else
            {
                rows[s.MonsterId] = (s, s.Count, 1);
                order.Add(s.MonsterId);
            }
        }
        order.Sort((a, b) => rows[a].s.MinLevel != rows[b].s.MinLevel ? rows[a].s.MinLevel.CompareTo(rows[b].s.MinLevel) : string.CompareOrdinal(a, b));
        foreach (var id in order)
        {
            var (s, count, areas) = rows[id];
            string name = GameDB.Monster(id)?.Name ?? id;
            string lv = s.MinLevel == s.MaxLevel ? $"Sv {s.MinLevel}" : $"Sv {s.MinLevel}-{s.MaxLevel}";
            var b = new Button { Text = $"{name}   {lv}   ×{count}" + (areas > 1 ? $"  ({areas} yer)" : ""), Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 56), FocusMode = FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", 24);
            var col = MapView.SpawnColor(s, level);
            var sb = UiTheme.Box(new Color(0.08f, 0.09f, 0.13f, 0.95f), 10);
            sb.BorderColor = new Color(col, 0.9f);
            sb.BorderWidthLeft = 8;
            b.AddThemeStyleboxOverride("normal", sb);
            var sbh = (StyleBoxFlat)sb.Duplicate();
            sbh.BgColor = new Color(0.16f, 0.18f, 0.26f, 0.95f);
            b.AddThemeStyleboxOverride("hover", sbh);
            b.AddThemeStyleboxOverride("pressed", sbh);
            b.Pressed += () => _view.Highlight = _view.Highlight == id ? null : id;
            _list.AddChild(b);
        }
        if (order.Count == 0) UiKit.Label(_list, "Bu haritada canavar bölgesi yok.", UiTheme.FontSmall - 4, UiTheme.TextDim);
    }
}
