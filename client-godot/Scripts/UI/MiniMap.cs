// Harita: sağ üstte küçük harita (oyuncunun çevresi), dokununca tam ekran büyük harita.
//   - Renkli daireler: canavarların sürekli doğduğu bölgeler (bosslar hariç; sunucu GameData'da gönderir).
//     Renk oyuncunun seviyesine göre: yeşil = seviyene uygun, turuncu/kırmızı = zor, gri = kolay.
//   - Mor elmas: geçit taşı (nereye gittiği yazar). Altın daire: şehir.
//   - Altın "!": harita görevinin gidilecek yeri ya da kesilecek canavarının bölgeleri.
//   - Noktalar: görünürdeki canavarlar (kırmızı), NPC'ler (sarı), oyuncular (mavi). Ok: sen ve kameranın baktığı yön.
//   - Şehirdeki kişiler işlerinin simgesiyle (Demirci: kılıç, Banka: kilit...), parti üyeleri yeşil noktayla görünür.
//   - Küçük haritada görev yeri çerçevenin dışındaysa "!" o yöndeki kenarda durur.
// Büyük harita penceresi: WorldMapWindow.cs. Harita kuzey yukarı çizilir (dünyada -Z yönü yukarı).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

/// Bir haritanın (MapDef) belirli bir dikdörtgen kısmını çizer.
/// Telefon için iki katman: haritanın değişmeyen kısmı (zemin, bölgeler, geçitler, yazılar) bir kez çizilip
/// "_static" katmanında saklanır; oyuncu yürüdükçe katman sadece kaydırılır. Her karede yeniden çizilen
/// "_dynamic" katmanında yalnızca noktalar, oyuncu oku ve yanıp sönen işaretler kalır.
public partial class MapView : Control
{
    public MapDef Map;
    public Rect2 View;          // gösterilen dünya alanı: Position = (x, z) sol üst, Size = (genişlik, yükseklik) metre
    public bool Big;            // büyük harita: yazılar ve geçit adları
    public string Highlight;    // bu canavarın bölgeleri yanıp söner
    public Vector2? Isaret;     // bu yer (dünya x, z) yanıp söner
    /// Yakınlaştırılmış büyük harita: daha çok ad yazılır, yazılar kenara çekilmez (harita kayınca yerinde kalsınlar).
    public bool Yakin;
    double _time, _sinceDraw;

    /// Kendi _Draw'ı olmayan çizim katmanı: çizimi MapView yapar.
    sealed partial class Layer : Control
    {
        public Action<Layer> Paint;
        public Layer() => MouseFilter = MouseFilterEnum.Ignore;
        public CizimOnbellek Onbellek;   // küçük haritanın sabit katmanı: tek dokuda durur
        public override void _Draw() { if (Onbellek?.Hazir != true) Paint?.Invoke(this); }
    }

    readonly Layer _static = new(), _dynamic = new();
    // Sabit katmanın en son hangi durumla çizildiği; biri değişince yeniden çizilir.
    MapDef _sMap;
    float _sX, _sY;
    int _sLevel = -1;
    bool _sBig, _sYakin;
    string _sHighlight;
    Texture2D _sRelief;
    object _sCity;

    public MapView() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Ready()
    {
        _static.Paint = PaintStatic;
        _dynamic.Paint = PaintDynamic;
        AddChild(_static);
        AddChild(_dynamic);
        _dynamic.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _dynamic.TextureFilter = TextureFilterEnum.LinearWithMipmaps; // küçültülmüş nokta dokusu (Dot) pürüzsüz olsun
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _time += delta;
        _sinceDraw += delta;
        // Telefon için: küçük harita saniyede 15, büyük harita 30 kez çizilir (her karede değil).
        if (_sinceDraw < (Big ? 1.0 / 30 : 1.0 / 15)) return;
        _sinceDraw = 0;
        Refresh();
    }

    void Refresh()
    {
        bool has = Map != null && View.Size.X > 0 && View.Size.Y > 0;
        if (has != _static.Visible) QueueRedraw(); // arka plan rengi
        _static.Visible = _dynamic.Visible = has;
        if (!has) return;
        float sx = Size.X / View.Size.X, sy = Size.Y / View.Size.Y;
        int level = NetworkManager.Instance?.Client?.Me?.Level ?? 1;
        var relief = Terrain.ForMap(Map.Id)?.Relief(Ground.Darkened(0.35f));
        object city = NetworkManager.Instance?.Client?.Data?.City;
        if (Map != _sMap || !Mathf.IsEqualApprox(sx, _sX) || !Mathf.IsEqualApprox(sy, _sY) || level != _sLevel || Big != _sBig || Yakin != _sYakin ||
            Highlight != _sHighlight || relief != _sRelief || city != _sCity)
        {
            _sMap = Map; _sX = sx; _sY = sy; _sLevel = level; _sBig = Big; _sYakin = Yakin; _sHighlight = Highlight; _sRelief = relief; _sCity = city;
            // Boyut önemli: Control kendi dikdörtgeni ekran dışındaysa hiç çizilmez (görünürlük kırpması).
            _static.Size = new Vector2((Map.Max.X - Map.Min.X) * sx, (Map.Max.Z - Map.Min.Z) * sy);
            _static.QueueRedraw();
            // Küçük harita 180 dolayında daire, halka ve simge; değişmediği sürece tek doku olarak kayar.
            if (!Big)
            {
                _static.Onbellek ??= new CizimOnbellek(_static, PaintStatic, 0f, 2048, kayar: true);
                _static.Onbellek.Birak();
                _static.Onbellek.Tazele();
            }
        }
        // Sabit katman haritanın sol üst köşesine oturur; görünüm kayınca yalnızca konumu değişir.
        _static.Position = ToScreen(Map.Min.X, Map.Min.Z);
        if (_static.Onbellek is { } o)
        {
            o.Adim();
            if (o.Hazir) o.Hizala();
        }
        _dynamic.QueueRedraw();
    }

    MapDef _gMap;
    Color _ground;
    Color Ground
    {
        get
        {
            if (_gMap != Map) { _gMap = Map; _ground = GameDB.ParseColor(Map.GroundColor, new Color(0.25f, 0.4f, 0.22f)); }
            return _ground;
        }
    }
    Vector2 ToScreen(float x, float z) => new Vector2((x - View.Position.X) / View.Size.X * Size.X, (z - View.Position.Y) / View.Size.Y * Size.Y);
    /// Sabit katmanın kendi koordinatı: haritanın sol üst köşesinden uzaklık (görünümün nerede olduğundan bağımsız).
    Vector2 Local(float x, float z) => new Vector2((x - _sMap.Min.X) * _sX, (z - _sMap.Min.Z) * _sY);
    float Scale => Size.X / View.Size.X;

    public static Color SpawnColor(MapSpawn s, int level)
    {
        if (level < s.MinLevel - 2) return new Color(0.92f, 0.22f, 0.18f);   // çok zor
        if (level < s.MinLevel) return new Color(0.98f, 0.6f, 0.15f);        // biraz zor
        if (level > s.MaxLevel + 2) return new Color(0.62f, 0.66f, 0.72f);   // kolay (az XP)
        return new Color(0.35f, 0.9f, 0.35f);                                // tam seviyene göre
    }

    // Görev işaretlerinin dünyadaki yerleri: her çizimde görev listesini taramak yerine saniyede bir hesaplanır.
    readonly List<Vector2> _questSpots = new();
    double _questAt = -1;
    MapDef _questMap;

    /// Harita görevleri: açık görevin gidilecek yeri ve kesilecek canavarının bölgeleri altın "!" ile.
    void DrawQuestMarks(CanvasItem ci, int level, float pulse)
    {
        if (_questMap != Map || _time - _questAt >= 1.0 || _questAt < 0)
        {
            _questMap = Map;
            _questAt = _time;
            _questSpots.Clear();
            var st = NetworkManager.Instance?.Client?.Rewards;
            if (st != null)
                foreach (var q in st.MapQuests)
                {
                    if (!QuestLogWindow.IsOpen(q, level)) continue;
                    if (q.HasTarget && q.Target != null)
                    {
                        if (q.Target.X >= Map.Min.X && q.Target.X <= Map.Max.X && q.Target.Z >= Map.Min.Z && q.Target.Z <= Map.Max.Z)
                            _questSpots.Add(new Vector2(q.Target.X, q.Target.Z));
                    }
                    else if (q.MonsterId != "" && q.MapId == Map.Id)
                        foreach (var s in Map.Spawns)
                            if (s.MonsterId == q.MonsterId) _questSpots.Add(new Vector2(s.Center.X, s.Center.Z));
                }
        }
        var alan = new Rect2(Vector2.Zero, Size);
        bool gorunen = false;
        Vector2? yakin = null;
        var orta = Size / 2;
        foreach (var p in _questSpots)
        {
            var c = ToScreen(p.X, p.Y);
            if (alan.HasPoint(c)) gorunen = true;
            else if (yakin == null || c.DistanceTo(orta) < yakin.Value.DistanceTo(orta)) yakin = c;
            QuestMark(ci, c, pulse);
        }
        // Küçük haritada görev yeri görünmüyorsa en yakını kenarda, o yönü gösteren uçla.
        if (Big || gorunen || yakin is not { } y) return;
        var d = y - orta;
        const float pay = 20;
        float k = Mathf.Min((orta.X - pay) / Mathf.Max(0.01f, Mathf.Abs(d.X)), (orta.Y - pay) / Mathf.Max(0.01f, Mathf.Abs(d.Y)));
        var kenar = orta + d * k;
        var yon = d.Normalized();
        var yan = new Vector2(-yon.Y, yon.X);
        ci.DrawColoredPolygon(new[] { kenar + yon * 18, kenar + yon * 8 + yan * 8, kenar + yon * 8 - yan * 8 }, HudArt.Gold);
        QuestMark(ci, kenar, pulse);
    }

    // Noktalar için hazır, kenarı yumuşak beyaz daire: DrawCircle her seferinde çokgen kurar (400 botta küçük
    // haritanın en pahalı işiydi); doku tek dörtgen olarak çizilir ve rengi modulate ile verilir.
    static Texture2D _dotTex;
    static Texture2D DotTex
    {
        get
        {
            if (_dotTex != null) return _dotTex;
            const int n = 64;
            var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
            float c = (n - 1) / 2f, rr = n / 2f - 1;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    img.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp(rr - d + 0.5f, 0, 1)));
                }
            img.GenerateMipmaps();
            return _dotTex = ImageTexture.CreateFromImage(img);
        }
    }

    /// Dolu daire (DrawCircle'ın ucuzu).
    static void Dot(CanvasItem ci, Vector2 c, float r, Color col) =>
        ci.DrawTextureRect(DotTex, new Rect2(c.X - r, c.Y - r, 2 * r, 2 * r), false, col);

    void QuestMark(CanvasItem ci, Vector2 c, float pulse)
    {
        float r = Big ? 19 : 10;
        Dot(ci, c, r + 4 * pulse, new Color(HudArt.Gold, 0.25f));
        Dot(ci, c, r, new Color(0.12f, 0.09f, 0.03f, 0.92f));
        ci.DrawArc(c, r, 0, Mathf.Tau, 24, HudArt.Gold, 2, true);
        HudArt.Text(ci, "!", c, Big ? 30 : 17, HudArt.Gold, 0);
    }

    /// Kale Savaşı: taht ve kuleler (tutan klanın renginde, alınırken dolan halka), kapılar ve kamplar.
    void DrawKale(CanvasItem ci, float pulse)
    {
        if (Kale.Yer is not { } l || l.MapId != Map.Id) return;
        var d = Kale.Durum;
        void Nokta(Vec2 p, CastlePoint pt, string simge, float r)
        {
            var c = ToScreen(p.X, p.Z);
            int sahip = pt?.Owner ?? 0;
            Dot(ci, c, r + 2, new Color(0, 0, 0, 0.75f));
            Dot(ci, c, r, Kale.BezRengi(sahip));
            ci.DrawArc(c, r + 1, 0, Mathf.Tau, 28, new Color(HudArt.Gold, 0.9f), 2, true);
            if (pt != null && pt.CapBy != 0)
                ci.DrawArc(c, r + 5, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * pt.CapPct / 100f, 32, new Color(Kale.Renk(pt.CapBy), 0.6f + 0.4f * pulse), 4, true);
            HudArt.Icon(ci, simge, c, r * 1.3f, Colors.White, shadow: true, mono: true);
        }
        float k = Big ? 1.7f : 1f;
        if (d != null)
            foreach (var t in d.Teams)
            {
                if (t.Base < 1 || t.Base > l.Camps.Count) continue;
                var c = ToScreen(l.Camps[t.Base - 1].X, l.Camps[t.Base - 1].Z);
                float r = l.CampRadius * Scale;
                ci.DrawCircle(c, r, new Color(Kale.Renk(t.Id), 0.22f));
                ci.DrawArc(c, r, 0, Mathf.Tau, 32, new Color(Kale.Renk(t.Id), 0.9f), 2, true);
                if (Big) HudArt.Text(ci, t.Name, c, 22, Kale.Renk(t.Id), 5);
            }
        for (int i = 0; i < l.GateAngles.Count; i++)
        {
            float a = Mathf.DegToRad(l.GateAngles[i]);
            var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var c = ToScreen(l.Center.X + n.X * l.Apothem, l.Center.Z + n.Y * l.Apothem);
            var yan = new Vector2(-n.Y, n.X) * (Big ? 12 : 7);
            bool acik = d != null && i < d.Gates.Count && d.Gates[i].Open;
            ci.DrawLine(c - yan, c + yan, new Color(0, 0, 0, 0.7f), Big ? 9 : 6);
            ci.DrawLine(c - yan, c + yan, acik ? new Color(0.45f, 0.9f, 0.4f) : new Color(0.75f, 0.5f, 0.25f), Big ? 5 : 3.5f);
        }
        for (int i = 0; i < l.Towers.Count; i++) Nokta(l.Towers[i], d != null && i < d.Towers.Count ? d.Towers[i] : null, "sehir", 8 * k);
        Nokta(l.Center, d?.Throne, "yildiz", 11 * k);
    }

    /// Arka planlı yazı; dolu yerlere denk gelmesin diye birkaç konum dener.
    static void Label(CanvasItem ci, string text, Vector2 c, float r, int fs, Color col, List<Rect2> used, bool strong, bool below = false)
    {
        var font = UiYazi.Kalin;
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
        // Kenardaki bölgenin yazısı haritanın dışına taşıp kesilmesin.
        if (ci is Control { } katman && !((katman.GetParent() as MapView)?.Yakin ?? false) && katman.GetParent() is MapView gorunum)
        {
            var sol = -katman.Position;
            rect.Position = rect.Position.Clamp(sol + new Vector2(4, 4), sol + gorunum.Size - sz - new Vector2(4, 4));
        }
        used.Add(rect);
        HudArt.RoundRect(ci, rect, new Color(0.02f, 0.03f, 0.05f, strong ? 0.9f : 0.68f), (int)(sz.Y / 2), strong ? new Color(1, 1, 1, 0.8f) : null, 2);
        HudArt.Text(ci, text, rect.GetCenter(), fs, strong ? Colors.White : col, 0);
    }

    // Harita yokken ya da görünümün dışında kalan boşluk.
    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), Map == null ? new Color(0.05f, 0.06f, 0.09f) : new Color(0.04f, 0.05f, 0.07f));

    /// Değişmeyen kısım: zemin, ızgara, şehir, bölgeler, geçitler, tüccarlar ve büyük haritadaki yazılar.
    void PaintStatic(CanvasItem ci)
    {
        // Çizildiği andaki durum (alanlar bu arada değişmiş olabilir; sonraki Refresh yakalar).
        var Map = _sMap;
        if (Map == null) return;
        bool Big = _sBig;
        string Highlight = _sHighlight;
        int level = _sLevel;
        var ground = GameDB.ParseColor(Map.GroundColor, new Color(0.25f, 0.4f, 0.22f));
        // Harita zemini ve 128 m'lik ızgara
        var a = Vector2.Zero;
        var b = Local(Map.Max.X, Map.Max.Z);
        ci.DrawRect(new Rect2(a, b - a), ground.Darkened(0.45f));
        // Arazi kabartması (dağlar, tepeler, uçurumlar).
        if (_sRelief != null) ci.DrawTextureRect(_sRelief, new Rect2(a, b - a), false);
        for (float g = 128; g < Map.Max.Z - Map.Min.Z; g += 128)
        {
            var gx = Local(Map.Min.X + g, 0).X;
            var gz = Local(0, Map.Min.Z + g).Y;
            ci.DrawLine(new Vector2(gx, a.Y), new Vector2(gx, b.Y), new Color(1, 1, 1, 0.05f), 1);
            ci.DrawLine(new Vector2(a.X, gz), new Vector2(b.X, gz), new Color(1, 1, 1, 0.05f), 1);
        }
        ci.DrawRect(new Rect2(a, b - a), new Color(HudArt.Gold, 0.35f), false, 2);

        float sc = _sX;
        var used = new List<Rect2>();
        // Geçit işaretleri en üste çizilir; yazılar onların altında kalmasın.
        foreach (var g in Map.Gates) used.Add(new Rect2(Local(g.Pos.X, g.Pos.Z) - new Vector2(13, 13), new Vector2(26, 26)));
        // Şehir
        if (Map.City != null && Map.CityRadius > 0)
        {
            var c = Local(Map.City.X, Map.City.Z);
            float r = Mathf.Max(Map.CityRadius * sc, 8);
            ci.DrawCircle(c, r, new Color(HudArt.Gold, 0.18f));
            ci.DrawArc(c, r, 0, Mathf.Tau, 40, new Color(HudArt.Gold, 0.8f), 2, true);
            HudArt.Icon(ci, "sehir", c, Mathf.Clamp(r * 0.9f, 16, Big ? 40 : 26), HudArt.Gold, shadow: true, mono: true);
            var city = NetworkManager.Instance?.Client?.Data?.City;
            if (Big) Label(ci, string.IsNullOrEmpty(city?.Name) ? "Şehir" : city.Name, c, r, 22, HudArt.Gold, used, false, below: true);
            // Pazar meydanı: şehrin içinde turkuaz dikdörtgen.
            if (city?.BazaarCenter != null && city.BazaarWidth > 0)
            {
                var ba = Local(city.BazaarCenter.X - city.BazaarWidth / 2, city.BazaarCenter.Z - city.BazaarDepth / 2);
                var bb = Local(city.BazaarCenter.X + city.BazaarWidth / 2, city.BazaarCenter.Z + city.BazaarDepth / 2);
                var rect = new Rect2(new Vector2(Mathf.Min(ba.X, bb.X), Mathf.Min(ba.Y, bb.Y)), (bb - ba).Abs());
                if (rect.Size.X >= 4)
                {
                    ci.DrawRect(rect, new Color(ChatPanel.TradeColor, 0.3f));
                    ci.DrawRect(rect, new Color(ChatPanel.TradeColor, 0.9f), false, 2);
                    if (Big && _sYakin) Label(ci, city.BazaarName, rect.GetCenter(), rect.Size.Y / 2, 21, ChatPanel.TradeColor, used, false, below: true);
                }
            }
        }

        // Şehirdeki kişiler: işlerinin simgesi, yakınlaşınca adı.
        if (SehirKisileri(Map) is { } kisiler)
            foreach (var n in kisiler)
            {
                var c = Local(n.Pos.X, n.Pos.Z);
                float kr = Big ? 17 : 12;
                Dot(ci, c, kr + 2, new Color(HudArt.Gold, 0.95f));
                Dot(ci, c, kr, new Color(0.1f, 0.08f, 0.04f, 0.95f));
                HudArt.Icon(ci, GameTexts.KisiSimgesi(n.Type), c, kr * 1.45f, new Color(1f, 0.93f, 0.75f), shadow: false, mono: true);
                used.Add(new Rect2(c - new Vector2(kr, kr), new Vector2(kr, kr) * 2));
            }

        // Canavar bölgeleri (seçili bölgenin yanıp sönmesi hareketli katmanda)
        foreach (var s in Map.Spawns)
        {
            var c = Local(s.Center.X, s.Center.Z);
            float r = Mathf.Max(s.Radius * sc, Big ? 9 : 6);
            var col = SpawnColor(s, level);
            bool hl = Highlight != null && Highlight == s.MonsterId;
            ci.DrawCircle(c, r, new Color(col, hl ? 0.35f : 0.26f));
            ci.DrawArc(c, r, 0, Mathf.Tau, 32, new Color(col, 0.9f), hl ? 4 : 2, true);
            bool elite = s.Count <= 2;
            if (elite) HudArt.Icon(ci, "yildiz", Big ? c - new Vector2(0, r) : c, Mathf.Clamp(r * 0.9f, 12, 24), new Color(1f, 0.85f, 0.3f), shadow: true, mono: true);
        }

        // Geçitler
        foreach (var g in Map.Gates)
        {
            var c = Local(g.Pos.X, g.Pos.Z);
            float d = Big ? 13 : 9;
            ci.DrawColoredPolygon(new[] { c + new Vector2(0, -d), c + new Vector2(d, 0), c + new Vector2(0, d), c + new Vector2(-d, 0) }, new Color(0.7f, 0.45f, 1f));
            ci.DrawPolyline(new[] { c + new Vector2(0, -d), c + new Vector2(d, 0), c + new Vector2(0, d), c + new Vector2(-d, 0), c + new Vector2(0, -d) }, Colors.White, 2, true);
        }
        // Bölge tüccarları (iksir alınır). Şehirdeki Tüccar şehir simgesinin içinde kalır, ayrıca çizilmez.
        foreach (var sh in Map.Shops)
        {
            if (Map.City != null && new Vector2(sh.Pos.X - Map.City.X, sh.Pos.Z - Map.City.Z).Length() < Map.CityRadius) continue;
            var c = Local(sh.Pos.X, sh.Pos.Z);
            float d = Big ? 40 : 24;
            ci.DrawCircle(c, d * 0.62f, new Color(0.1f, 0.08f, 0.04f, 0.75f));
            ci.DrawArc(c, d * 0.62f, 0, Mathf.Tau, 24, HudArt.Gold, 2, true);
            HudArt.Icon(ci, "iksir_can", c, d, HudArt.Gold, shadow: false);
            used.Add(new Rect2(c - new Vector2(d, d) * 0.62f, new Vector2(d, d) * 1.24f)); // yazılar simgenin üstüne binmesin
            if (Big) Label(ci, string.IsNullOrEmpty(sh.Name) ? "Tüccar" : sh.Name + " (Tüccar)", c, d * 0.62f, 21, HudArt.Gold, used, false, below: false);
        }
        if (!Big) return;

        if (_sYakin && SehirKisileri(Map) is { } adlilar)
            foreach (var n in adlilar) Label(ci, GameTexts.KisiIsi(n.Type), Local(n.Pos.X, n.Pos.Z), 19, 21, new Color(1f, 0.93f, 0.75f), used, false, below: true);

        // Uzaktan görünen büyük yapılar: yön bulmaya yarar.
        if (Map.Terrain != null)
            foreach (var y in Map.Terrain.Landmarks)
            {
                if (GameTexts.YapiAdi(y.Kind) is not { } yapi) continue;
                var c = Local(Map.Min.X + y.X, Map.Min.Z + y.Z);
                ci.DrawColoredPolygon(new[] { c + new Vector2(0, -12), c + new Vector2(11, 8), c + new Vector2(-11, 8) }, new Color(0.08f, 0.09f, 0.1f, 0.9f));
                ci.DrawColoredPolygon(new[] { c + new Vector2(0, -8), c + new Vector2(8, 6), c + new Vector2(-8, 6) }, new Color(0.86f, 0.9f, 0.86f));
                Label(ci, yapi, c, 12, 21, new Color(0.86f, 0.9f, 0.86f), used, false, below: true);
            }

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
            var c = Local(sum.X / n, sum.Y / n);
            string yazi = n == 1 && names[0] == "Geçit" ? "Geçit" : (n > 1 ? "Geçitler → " : "Geçit → ") + string.Join(" / ", names);
            Label(ci, yazi, c, 14, 21, new Color(0.88f, 0.78f, 1f), used, false, below: true);
        }

        // Büyük haritada bölge yazıları: seviye her dairenin içinde, canavarın adı yalnız bir yerde (şehre en yakın
        // bölgesinde; seçiliyse hepsinde). Her daireye ad yazınca harita yazıdan görünmüyordu.
        var adli = new Dictionary<string, MapSpawn>();
        float Uzak(MapSpawn s) => Map.City == null ? 0 : new Vector2(s.Center.X - Map.City.X, s.Center.Z - Map.City.Z).LengthSquared();
        foreach (var s in Map.Spawns)
            if (!adli.TryGetValue(s.MonsterId, out var o) || Uzak(s) < Uzak(o)) adli[s.MonsterId] = s;
        foreach (var s in Map.Spawns)
        {
            var c = Local(s.Center.X, s.Center.Z);
            var renk = SpawnColor(s, level).Lightened(0.55f);
            if (s.Count > 2)
                HudArt.Text(ci, s.MinLevel == s.MaxLevel ? $"{s.MinLevel}" : $"{s.MinLevel}-{s.MaxLevel}", c, 21, renk, 6);
        }
        foreach (var s in Map.Spawns)
        {
            bool hl = Highlight != null && Highlight == s.MonsterId;
            if (!hl && adli[s.MonsterId] != s) continue;
            var c = Local(s.Center.X, s.Center.Z);
            float r = Mathf.Max(s.Radius * sc, 9);
            string ad = GameDB.Monster(s.MonsterId)?.Name ?? s.MonsterId;
            if (s.Count <= 2) ad += s.MinLevel == s.MaxLevel ? $"  Sv {s.MinLevel}" : $"  Sv {s.MinLevel}-{s.MaxLevel}";
            Label(ci, ad, c, r, hl ? 23 : 21, SpawnColor(s, level).Lightened(0.55f), used, hl);
        }
    }

    /// Haritadaki şehrin NPC'leri (şehir başka haritadaysa ya da eski sunucu yollamadıysa null).
    public static IReadOnlyList<CityNpc> SehirKisileri(MapDef m) =>
        m?.City != null && m.CityRadius > 0 && NetworkManager.Instance?.Client?.Data?.City is { Npcs.Count: > 0 } c ? c.Npcs : null;

    /// Hazine Haritası'nın arama çemberi; yeri bulununca çarpı.
    void DrawHazine(Layer ci, float pulse)
    {
        if (NetworkManager.Instance?.Client?.Treasure is not { Center: not null } h || h.MapId != Map.Id) return;
        var renk = h.Ancient ? HazineGostergesi.Kadim : new Color(1f, 0.82f, 0.4f);
        var c = ToScreen(h.Center.X, h.Center.Z);
        float r = Mathf.Max(h.Radius * Scale, Big ? 16 : 10);
        ci.DrawCircle(c, r, new Color(renk, 0.13f + 0.08f * pulse));
        for (int i = 0; i < 16; i++)   // kesik çizgi
            ci.DrawArc(c, r, Mathf.Tau * i / 16, Mathf.Tau * (i + 0.6f) / 16, 5, renk, Big ? 4 : 3, true);
        var x = h.Spot != null ? ToScreen(h.Spot.X, h.Spot.Z) : c;
        float k = Big ? 12 : 7;
        if (h.Spot == null) { if (Big) HudArt.Text(ci, "Hazine burada bir yerde", c - new Vector2(0, r + 18), 24, renk, 6); return; }
        foreach (float y in new[] { 1f, -1f })
        {
            ci.DrawLine(x + new Vector2(-k, -k * y), x + new Vector2(k, k * y), new Color(0, 0, 0, 0.7f), Big ? 9 : 6, true);
            ci.DrawLine(x + new Vector2(-k, -k * y), x + new Vector2(k, k * y), new Color(1f, 0.25f, 0.15f), Big ? 5 : 3, true);
        }
    }

    /// Hareketli kısım: seçili bölgenin yanıp sönmesi, görev işaretleri, görünürdeki varlıklar ve oyuncu oku.
    void PaintDynamic(Layer ci)
    {
        if (Map == null) return;
        var full = new Rect2(Vector2.Zero, Size);
        int level = _sLevel;
        float sc = Scale;
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)_time * 6);
        if (Highlight != null)
            foreach (var s in Map.Spawns)
            {
                if (Highlight != s.MonsterId) continue;
                var c = ToScreen(s.Center.X, s.Center.Z);
                float r = Mathf.Max(s.Radius * sc, Big ? 9 : 6);
                ci.DrawCircle(c, r, new Color(SpawnColor(s, level), 0.35f * pulse));
                ci.DrawArc(c, r + 6 + 6 * pulse, 0, Mathf.Tau, 32, new Color(1, 1, 1, 0.8f - 0.5f * pulse), 3, true);
            }
        if (Isaret is { } im)
        {
            var c = ToScreen(im.X, im.Y);
            ci.DrawArc(c, 24 + 10 * pulse, 0, Mathf.Tau, 32, new Color(1, 1, 1, 0.95f - 0.4f * pulse), 4, true);
        }
        DrawHazine(ci, pulse);
        DrawQuestMarks(ci, level, pulse);
        DrawKale(ci, pulse);

        // Görünürdeki varlıklar (sadece oyuncunun bulunduğu haritada)
        var lp = LocalPlayer.Instance;
        bool here = lp != null && GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z)?.Id == Map.Id;
        var kisiler = SehirKisileri(Map);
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
                    case EntityKind.Npc when e.TypeId == Kale.KapiTuru: continue;   // DrawKale çizer
                    case EntityKind.Npc when kisiler != null && GameTexts.KisiIsi(e.TypeId) != "": continue;   // simgesi sabit katmanda
                    case EntityKind.Npc: col = new Color(1f, 0.85f, 0.2f); r = 5f; break;
                    case EntityKind.Player: col = e.Team != 0 && !Kale.Dostum(e) ? Kale.Renk(e.Team) : new Color(0.45f, 0.7f, 1f); r = 4.5f; break;
                    default: continue;
                }
                var c = ToScreen(e.GlobalPosition.X, e.GlobalPosition.Z);
                if (!full.HasPoint(c)) continue;
                Dot(ci, c, r + 1.5f, new Color(0, 0, 0, 0.6f));
                Dot(ci, c, r, col);
            }
        }

        // Parti üyeleri: uzakta olsalar da yeşil nokta, büyük haritada adları.
        var client = NetworkManager.Instance?.Client;
        if (client?.Party is { } parti)
            foreach (var u in parti.Members)
            {
                if (u.EntityId == client.MyEntityId || !u.Online || u.MapId != Map.Id || u.Position == null) continue;
                var c = ToScreen(u.Position.X, u.Position.Z);
                if (!full.HasPoint(c)) continue;
                float r = Big ? 9 : 6;
                Dot(ci, c, r + 2.5f, new Color(0, 0, 0, 0.8f));
                Dot(ci, c, r, u.Dead ? new Color(0.6f, 0.6f, 0.6f) : new Color(0.35f, 1f, 0.45f));
                if (Big) HudArt.Text(ci, u.Name, c - new Vector2(0, 24), 22, new Color(0.75f, 1f, 0.78f), 6);
            }

        // Otomatik yürüyüşün kalan yolu.
        if (here && OtoYuruyus.Instance is { Aktif: true } y && y.Yol.Count > 0)
        {
            var once = ToScreen(lp.GlobalPosition.X, lp.GlobalPosition.Z);
            var yolRengi = new Color(0.4f, 0.95f, 1f, 0.9f);
            foreach (var n in y.Yol)
            {
                var p = ToScreen(n.X, n.Y);
                ci.DrawLine(once, p, yolRengi, Big ? 4 : 3);
                once = p;
            }
            Dot(ci, once, Big ? 9 : 6, yolRengi);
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
            ci.DrawColoredPolygon(new[] { c, c + l, c + rr }, new Color(1, 1, 1, 0.12f));
            float s = Big ? 16 : 12;
            var side = new Vector2(-fwd.Y, fwd.X);
            var tip = c + fwd * s;
            var pts = new[] { tip, c - fwd * s * 0.6f + side * s * 0.7f, c - fwd * s * 0.25f, c - fwd * s * 0.6f - side * s * 0.7f };
            ci.DrawColoredPolygon(pts, Colors.White);
            ci.DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, HudArt.GoldDark, 2, true);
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
        _title.AddThemeFontSizeOverride("font_size", 24);
        _title.AddThemeConstantOverride("outline_size", 5);
        _title.AddThemeColorOverride("font_outline_color", Colors.Black);
        _title.AddThemeColorOverride("font_color", new Color(1f, 0.93f, 0.78f));
        AddChild(new SaatRozeti { Name = "Saat", Position = new Vector2(7, 7) });
        // Karda okunsun: yer adının arkası koyu.
        var alt = new StyleBoxFlat { BgColor = new Color(0.02f, 0.025f, 0.04f, 0.6f) };
        alt.SetCornerRadiusAll(10);
        _title.AddThemeStyleboxOverride("normal", alt);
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
