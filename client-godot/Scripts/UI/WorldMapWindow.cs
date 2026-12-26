// Tam ekran büyük harita (küçük haritaya dokununca, H tuşu, Menü → Harita). Solda harita, sağda harita sekmeleri ve liste.
//   - Harita: iki parmakla ya da + / − ile yakınlaşır, parmakla kayar, bir yere dokununca karakter oraya yürür.
//   - "Yerler": bu haritadaki açık görevler, şehirdeki kişiler (Demirci, Bankacı...), pazar, geçit taşı, tüccar ve büyük yapılar.
//   - "Canavarlar": bölgeler, seviyeleri ve kaç tane oldukları.
//   - Satıra dokununca yeri haritada gösterilir, "Git" oraya yürütür. Başka haritaya bakılıyorsa "Git" önce geçit taşına
//     götürür; oyuncu geçitten geçince yürüyüş hedefe kendiliğinden devam eder (OtoYuruyus.HaritayaGit).
// Haritanın çizimi: MiniMap.cs (MapView).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class WorldMapWindow : Control
{
    MapView _view;
    Label _title, _sub, _aciklama;
    VBoxContainer _tabs, _list;
    ScrollContainer _kaydir;
    HFlowContainer _renkler;
    Button _yerlerBtn, _canavarBtn, _yakinBtn, _uzakBtn;
    MapDef _shown;
    bool _canavarlar;             // liste: canavarlar (değilse yerler)
    bool _etkinlikler;            // sekmeler: etkinlik ve PvP haritaları (değilse av bölgeleri)
    const float SagPanel = 580;   // sağ panelin en az genişliği
    float _kare = 1032;           // harita karesinin kenarı

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(UiKit.Fill(new Perde { Color = new Color(0, 0, 0, 0.78f), MouseFilter = MouseFilterEnum.Ignore }));

        // Sol: harita karesi (ekran yüksekliğine sığar)
        var mapFrame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        mapFrame.AddThemeStyleboxOverride("panel", UiDoku.Hud(6, 0.95f));
        AddChild(mapFrame);
        mapFrame.AnchorTop = 0; mapFrame.AnchorBottom = 1;
        mapFrame.OffsetLeft = 30; mapFrame.OffsetTop = 24; mapFrame.OffsetBottom = -24;
        mapFrame.OffsetRight = 30 + 1032;
        _view = new MapView { Big = true, ClipContents = true, MouseFilter = MouseFilterEnum.Stop };
        _view.GuiInput += HaritaGirdisi;
        mapFrame.AddChild(_view);

        var dugmeler = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        dugmeler.AddThemeConstantOverride("separation", 8);
        _view.AddChild(dugmeler);
        UiKit.Corner(dugmeler, 1f, 1f, new Vector2(14, 14), new Vector2(104, 3 * 84 + 2 * 8));
        Button Dugme(string yazi, Action a, int punto)
        {
            var b = UiKit.Button(dugmeler, yazi, a, UiTheme.Button, punto, 84);
            b.CustomMinimumSize = new Vector2(104, 84);
            return b;
        }
        _yakinBtn = Dugme("+", () => Yakinlas(1.6f), UiTheme.FontLarge);
        _uzakBtn = Dugme("−", () => Yakinlas(1 / 1.6f), UiTheme.FontLarge);
        Dugme("Ben", BeniGoster, UiTheme.FontSmall);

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
        _title = UiKit.Baslik(UiKit.Label(hv, "", UiTheme.FontLarge, HudArt.Gold));
        _sub = UiKit.Label(hv, "", UiTheme.FontSmall - 4, UiTheme.TextDim);
        head.AddChild(new KapatDugmesi(Close));

        _tabs = new VBoxContainer();
        _tabs.AddThemeConstantOverride("separation", 6);
        v.AddChild(_tabs);

        v.AddChild(new ColorRect { Color = new Color(HudArt.Gold, 0.3f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
        var secim = new HBoxContainer();
        secim.AddThemeConstantOverride("separation", 8);
        v.AddChild(secim);
        _yerlerBtn = UiKit.Button(secim, "Yerler", () => ListeSec(false), null, UiTheme.FontSmall, 70);
        _canavarBtn = UiKit.Button(secim, "Canavarlar", () => ListeSec(true), null, UiTheme.FontSmall, 70);
        _yerlerBtn.SizeFlagsHorizontal = _canavarBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        // Canavar bölgelerinin renkleri (yalnız canavar listesinde).
        _renkler = new HFlowContainer();
        _renkler.AddThemeConstantOverride("h_separation", 16);
        v.AddChild(_renkler);
        Renk(new Color(0.35f, 0.9f, 0.35f), "Seviyene uygun");
        Renk(new Color(0.98f, 0.6f, 0.15f), "Zor");
        Renk(new Color(0.92f, 0.22f, 0.18f), "Çok zor");
        Renk(new Color(0.62f, 0.66f, 0.72f), "Kolay");
        Renk(new Color(1f, 0.85f, 0.3f), "★ Güçlü tek canavar");
        _aciklama = UiKit.Label(v, "", UiTheme.FontSmall - 5, UiTheme.TextDim);

        _kaydir = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, ScrollDeadzone = 12 };
        v.AddChild(_kaydir);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        _kaydir.AddChild(_list);

        Visible = false;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !IsVisibleInTree()) _parmak.Clear();
        // Harita karesi: yükseklik kadar genişlik (ekran oranına göre).
        if (what == NotificationResized && _view != null)
        {
            var frame = _view.GetParent<Control>();
            // Tablet gibi dar ekranda sağ panele yer kalsın: kare küçülür, dikeyde ortalanır.
            float h = Mathf.Max(200, Mathf.Min(Size.Y - 48, Size.X - 80 - SagPanel));
            _kare = h;
            float pay = Mathf.Max(24, (Size.Y - h) / 2);
            frame.OffsetTop = pay; frame.OffsetBottom = -pay;
            frame.OffsetRight = 30 + h;
            var right = GetChild<Control>(GetChildCount() - 1);
            right.OffsetLeft = 30 + h + 20;
        }
    }

    void Renk(Color c, string text)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 6);
        _renkler.AddChild(h);
        h.AddChild(new ColorRect { Color = c, CustomMinimumSize = new Vector2(18, 18), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        UiKit.Label(h, text, 23, UiTheme.Text).AutowrapMode = TextServer.AutowrapMode.Off;
    }

    // ---------------- Açma, kapama ----------------

    static MapDef Burasi()
    {
        var lp = LocalPlayer.Instance;
        return lp != null ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z) : null;
    }

    bool Burada => _shown != null && Burasi()?.Id == _shown.Id;

    /// Bu haritaya geçit taşından gidilir mi (etkinlik haritalarında geçit yoktur).
    static bool GecitleGidilir(MapDef m) => m.Gates.Count > 0;
    static bool AvBolgesi(MapDef m) => GecitleGidilir(m) && !m.Pvp && m.Spawns.Count > 0;

    public void Open()
    {
        var map = Burasi();
        if (map == null && GameDB.Ready) foreach (var m in GameDB.Maps) { map = m; break; }
        // Şehirdeyken kişiler, avdayken canavarlar aranır.
        var lp = LocalPlayer.Instance;
        _canavarlar = map != null && !(map.City != null && lp != null &&
            new Vector2(lp.GlobalPosition.X - map.City.X, lp.GlobalPosition.Z - map.City.Z).Length() < map.CityRadius) && map.Spawns.Count > 0;
        Show(map);
        Visible = true;
    }

    public void Close() => Visible = false;

    public void Toggle()
    {
        if (Visible) Close();
        else Open();
    }

    /// Bir haritanın "Yerler" listesiyle aç (Rehber).
    public void OpenYerler()
    {
        if (!Visible) Open();
        ListeSec(false);
    }

    /// Bir haritada bir yeri ortalayıp aç (Hazine Haritası).
    public void OpenYer(int harita, Vector2 yer)
    {
        Open();
        foreach (var m in GameDB.Maps) if (m.Id == harita && _shown?.Id != harita) { Show(m); break; }
        Odakla(yer, 2.5f);
    }

    void Show(MapDef map)
    {
        _shown = map;
        _view.Map = map;
        _view.Highlight = null;
        _view.Isaret = null;
        if (map != null)
        {
            _etkinlikler = !AvBolgesi(map);
            _taban = ContentRect(map);
            _yakinlik = _hedefYakinlik = 1;
            _hedefOrta = null;
            GorunumuKoy(_taban.GetCenter());
            _title.Text = map.Name;
            _sub.Text = (map.MinLevel > 0 ? $"Seviye {map.MinLevel}-{map.MaxLevel} bölgesi · " : "") +
                        (Burada ? "Dokun: oraya yürü · İki parmak: yakınlaş" : "İki parmak: yakınlaş");
        }
        BuildTabs();
        BuildList();
    }

    public void ListeSec(bool canavarlar)
    {
        _canavarlar = canavarlar;
        _view.Highlight = null;
        _view.Isaret = null;
        BuildList();
    }

    // ---------------- Yakınlaştırma ve kaydırma ----------------

    const float EnYakin = 5f;
    /// Bu yakınlıktan sonra kişilerin adları da yazılır.
    const float AdYakinlik = 1.5f;
    Rect2 _taban;                 // haritanın dolu kısmı: en uzak görünüm
    float _yakinlik = 1, _hedefYakinlik = 1;
    Vector2? _hedefOrta;          // listeden seçilen yere kayarken
    readonly Dictionary<int, Vector2> _parmak = new();
    Vector2 _basilan;
    bool _kaydi;                  // parmak sürüklendi: dokunuş sayılmaz

    void GorunumuKoy(Vector2 orta)
    {
        var boy = _taban.Size / _yakinlik;
        var enAz = _taban.Position + boy / 2;
        var enCok = _taban.End - boy / 2;
        orta = orta.Clamp(enAz, enCok.Max(enAz));
        _view.View = new Rect2(orta - boy / 2, boy);
        _view.Yakin = _yakinlik > AdYakinlik;
        _yakinBtn.Disabled = _yakinlik >= EnYakin - 0.01f;
        _uzakBtn.Disabled = _yakinlik <= 1.01f;
    }

    Vector2 Orta => _view.View.GetCenter();
    Vector2 Dunya(Vector2 ekran) => _view.View.Position + ekran / _view.Size * _view.View.Size;

    /// Ekrandaki nokta yerinde kalacak biçimde yakınlaş.
    void YakinlikVer(float yeni, Vector2 ekran)
    {
        var sabit = Dunya(ekran);
        _yakinlik = _hedefYakinlik = Mathf.Clamp(yeni, 1, EnYakin);
        _hedefOrta = null;
        GorunumuKoy(sabit - (ekran / _view.Size - Vector2.One / 2) * (_taban.Size / _yakinlik));
    }

    /// Denemeler için.
    public MapView Gorunum => _view;

    /// Denemeler için: oyuncunun yerini iki kademe yakın gösterir.
    public void YakinDene() { BeniGoster(); Yakinlas(1.6f); }

    void Yakinlas(float kat)
    {
        _hedefOrta ??= Orta;
        _hedefYakinlik = Mathf.Clamp(_hedefYakinlik * kat, 1, EnYakin);
    }

    void Odakla(Vector2 yer, float yakinlik)
    {
        _hedefOrta = yer;
        _hedefYakinlik = Mathf.Clamp(yakinlik, 1, EnYakin);
    }

    void BeniGoster()
    {
        if (Burasi() is not { } m) return;
        if (_shown?.Id != m.Id) Show(m);
        var p = LocalPlayer.Instance.GlobalPosition;
        Odakla(new Vector2(p.X, p.Z), Mathf.Max(2.5f, _yakinlik));
    }

    public override void _Process(double delta)
    {
        if (!Visible || _hedefOrta is not { } h) return;
        float k = 1 - Mathf.Exp(-12 * (float)delta);
        _yakinlik = Mathf.Lerp(_yakinlik, _hedefYakinlik, k);
        var orta = Orta.Lerp(h, k);
        if (Mathf.Abs(_yakinlik - _hedefYakinlik) < 0.01f) { _yakinlik = _hedefYakinlik; orta = h; _hedefOrta = null; }
        GorunumuKoy(orta);
    }

    float ParmakArasi()
    {
        Vector2? ilk = null;
        foreach (var p in _parmak.Values)
            if (ilk == null) ilk = p;
            else return ilk.Value.DistanceTo(p);
        return 0;
    }

    Vector2 ParmakOrtasi()
    {
        var t = Vector2.Zero;
        foreach (var p in _parmak.Values) t += p;
        return _parmak.Count > 0 ? t / _parmak.Count : t;
    }

    void HaritaGirdisi(InputEvent e)
    {
        if (_shown == null) return;
        if (e is InputEventScreenTouch t)
        {
            _view.AcceptEvent();
            if (t.Pressed)
            {
                if (_parmak.Count == 0) { _basilan = t.Position; _kaydi = false; }
                else _kaydi = true;
                _parmak[t.Index] = t.Position;
                _hedefOrta = null;
                return;
            }
            bool vardi = _parmak.Remove(t.Index);
            if (vardi && _parmak.Count == 0 && !_kaydi && !t.Canceled) Yuru(Dunya(t.Position));
        }
        else if (e is InputEventScreenDrag d)
        {
            _view.AcceptEvent();
            if (!_parmak.ContainsKey(d.Index)) return;
            float eskiAra = ParmakArasi();
            var eskiOrta = ParmakOrtasi();
            _parmak[d.Index] = d.Position;
            if (!_kaydi && d.Position.DistanceTo(_basilan) < 20) return;
            _kaydi = true;
            var orta = ParmakOrtasi();
            GorunumuKoy(Orta - (orta - eskiOrta) / _view.Size * _view.View.Size);
            if (_parmak.Count == 2 && eskiAra > 1) YakinlikVer(_yakinlik * ParmakArasi() / eskiAra, orta);
        }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } mb)
        {
            _view.AcceptEvent();
            YakinlikVer(_yakinlik * (mb.ButtonIndex == MouseButton.WheelUp ? 1.25f : 0.8f), mb.Position);
        }
    }

    /// Haritada bir yere dokunuldu: bulunduğun haritaysa oraya yürü.
    void Yuru(Vector2 yer)
    {
        if (!Burada)
        {
            GameUI.Instance?.Toast(GecitleGidilir(_shown) ? "Bu haritada değilsin. Listeden \"Git\"e bas, önce geçit taşına yürürsün" : "Buraya yalnız etkinlikle gidilir");
            return;
        }
        OtoYuruyus.Instance?.Git(yer);
        Close();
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

    // ---------------- Harita sekmeleri ----------------

    void BuildTabs()
    {
        foreach (Node n in _tabs.GetChildren()) n.QueueFree();
        int benim = NetworkManager.Instance?.Client?.Me?.Level ?? 0;
        var here = Burasi();
        HBoxContainer row = null;
        int i = 0;
        Button Ekle(string text, Action a, Color renk)
        {
            if (i++ % 3 == 0)
            {
                row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 6);
                _tabs.AddChild(row);
            }
            var b = UiKit.Button(row, text, a, renk, 24, 66);
            b.ClipText = true;
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            // Uzun ad dar panelde kesilmesin: yazı sığana kadar küçülür.
            float en = (Size.X - 80 - _kare - 66) / 3 - b.GetThemeStylebox("normal").GetMinimumSize().X;
            for (int punto = 24; punto > 17 && b.GetThemeFont("font").GetStringSize(text, HorizontalAlignment.Left, -1, punto).X > en; punto--)
                b.AddThemeFontSizeOverride("font_size", punto - 1);
            return b;
        }
        foreach (var m in GameDB.Maps)
        {
            if (AvBolgesi(m) == _etkinlikler) continue;
            var map = m;
            string text = (here?.Id == m.Id ? "◆ " : "") + m.Name + (m.MinLevel > 0 && m.Spawns.Count > 0 ? $"  {m.MinLevel}-{m.MaxLevel}" : "");
            var b = Ekle(text, () => Show(map), m.Id == _shown?.Id ? UiTheme.AccentDark : UiTheme.Button);
            if (!_etkinlikler && benim >= m.MinLevel && benim <= m.MaxLevel) b.AddThemeColorOverride("font_color", new Color(0.6f, 1f, 0.6f));
        }
        Ekle(_etkinlikler ? "‹ Av bölgeleri" : "Etkinlik alanları ›", () => { _etkinlikler = !_etkinlikler; BuildTabs(); }, UiTheme.PanelLight);
        for (; i % 3 != 0; i++) row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
    }

    // ---------------- Liste ----------------

    void BuildList()
    {
        foreach (Node n in _list.GetChildren()) n.QueueFree();
        _kaydir.ScrollVertical = 0;
        if (_shown == null) return;
        UiKit.SetButtonColor(_yerlerBtn, _canavarlar ? UiTheme.Button : UiTheme.AccentDark);
        UiKit.SetButtonColor(_canavarBtn, _canavarlar ? UiTheme.AccentDark : UiTheme.Button);
        _renkler.Visible = _canavarlar && _shown.Spawns.Count > 0;
        _aciklama.Text = !GecitleGidilir(_shown) ? "Buraya geçitten gidilmez. Zamanı gelince Menü → Etkinlikler'den katılırsın."
            : Burada ? "Satıra dokun: haritada göster · Git: oraya yürü"
            : "Git: önce geçit taşına yürürsün, geçince yol kendiliğinden sürer";
        if (_canavarlar) CanavarListesi();
        else YerListesi();
    }

    /// Bir satır: solda simge ve yazı (dokununca haritada gösterir), sağda "Git".
    void Satir(string simge, string ad, string alt, Color kenar, Action goster, Action git)
    {
        var satir = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        satir.AddThemeConstantOverride("separation", 8);
        _list.AddChild(satir);
        var b = new HaritaSatiri(simge, ad, alt, kenar);
        b.Pressed += () => goster?.Invoke();
        satir.AddChild(b);
        if (git == null) return;
        var g = UiKit.Button(satir, "Git", () => { Close(); git(); }, UiTheme.AccentDark, 26, 66);
        g.CustomMinimumSize = new Vector2(110, 66);
        g.MouseFilter = MouseFilterEnum.Pass;
    }

    string Uzaklik(Vector2 p)
    {
        if (!Burada) return "";
        var b = LocalPlayer.Instance.GlobalPosition;
        return $"{p.DistanceTo(new Vector2(b.X, b.Z)):0} m";
    }

    static string Birlestir(string a, string b) => a == "" ? b : b == "" ? a : a + " · " + b;

    void YerListesi()
    {
        var y = OtoYuruyus.Instance;
        var harita = _shown;
        bool gidilir = Burada || GecitleGidilir(harita);
        void Yer(string simge, string ad, string alt, Vector2 p, float dur, Color kenar, Action git = null) =>
            Satir(simge, ad, Birlestir(alt, Uzaklik(p)), kenar, () => { _view.Isaret = p; Odakla(p, Mathf.Max(2.5f, _yakinlik)); },
                !gidilir ? null : git ?? (() => y?.YereGit(harita.Id, p, dur)));

        // Bu haritanın açık görevleri.
        var client = NetworkManager.Instance?.Client;
        int level = client?.Me?.Level ?? 1, gorev = 0;
        if (client?.Rewards is { } st)
            foreach (var q in st.MapQuests)
            {
                if (q.MapId != harita.Id || q.Guardian || !QuestLogWindow.IsOpen(q, level) || gorev == 3) continue;
                if (OtoYuruyus.GorevYeri(q, harita) is not { } p) continue;
                gorev++;
                Yer("gorev", q.Name, q.MonsterId != "" ? QuestLogWindow.GoalText(q) : "Görev", p, 3, HudArt.Gold, () => y?.GoreveGit(q));
            }

        var altin = new Color(HudArt.Gold, 0.55f);
        if (MapView.SehirKisileri(harita) is { } kisiler)
            foreach (var n in kisiler)
            {
                string tur = n.Type, isi = GameTexts.KisiIsi(tur);
                if (isi == "") continue;
                Yer(GameTexts.KisiSimgesi(tur), $"{isi} {n.Name}", GameTexts.KisiNeYapar(tur), new Vector2(n.Pos.X, n.Pos.Z), 3, altin,
                    () => y?.NpcyeGit(tur, $"{isi} şu an yerinde değil"));
            }
        var sehir = client?.Data?.City;
        if (harita.City != null && harita.CityRadius > 0 && sehir?.BazaarCenter != null)
            Yer("pazar", sehir.BazaarName, "Oyuncuların tezgâhları", new Vector2(sehir.BazaarCenter.X, sehir.BazaarCenter.Z), 4, new Color(ChatPanel.TradeColor, 0.7f));
        foreach (var s in harita.Shops)
        {
            var p = new Vector2(s.Pos.X, s.Pos.Z);
            if (harita.City != null && p.DistanceTo(new Vector2(harita.City.X, harita.City.Z)) < harita.CityRadius) continue;
            Yer("canta", Birlestir2("Tüccar", s.Name), s.Types_.Count == 1 && s.Types_[0] == "iksir" ? "İksir satar, eşyanı alır" : "Alışveriş", p, 3, altin);
        }
        int gecit = 0;
        foreach (var g in harita.Gates)
            Yer("harita", harita.Gates.Count > 1 ? $"Geçit taşı {++gecit}" : "Geçit taşı", "Başka haritaya geç", new Vector2(g.Pos.X, g.Pos.Z), 3, new Color(0.7f, 0.45f, 1f));
        if (harita.Terrain != null)
            foreach (var l in harita.Terrain.Landmarks)
                if (GameTexts.YapiAdi(l.Kind) is { } yapi)
                    Yer("sehir", yapi, "Uzaktan görünen yapı", new Vector2(harita.Min.X + l.X, harita.Min.Z + l.Z), l.R + 2, new Color(0.7f, 0.75f, 0.7f, 0.6f));
        if (_list.GetChildCount() == 0) UiKit.Label(_list, "Bu haritada gösterilecek yer yok.", UiTheme.FontSmall - 4, UiTheme.TextDim);
    }

    static string Birlestir2(string a, string b) => string.IsNullOrEmpty(b) ? a : a + " " + b;

    void CanavarListesi()
    {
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
        int harita = _shown.Id;
        bool gidilir = Burada || GecitleGidilir(_shown);
        foreach (var id in order)
        {
            var (s, count, areas) = rows[id];
            string lv = s.MinLevel == s.MaxLevel ? $"Seviye {s.MinLevel}" : $"Seviye {s.MinLevel}-{s.MaxLevel}";
            Satir("yaratik:" + id, GameDB.Monster(id)?.Name ?? id, $"{lv} · {count} tane" + (areas > 1 ? $", {areas} yerde" : ""), new Color(MapView.SpawnColor(s, level), 0.9f),
                () =>
                {
                    _view.Highlight = _view.Highlight == id ? null : id;
                    if (_yakinlik > 1.01f) Odakla(_taban.GetCenter(), 1);   // bölgelerin hepsi görünsün
                },
                gidilir ? () => OtoYuruyus.Instance?.CanavaraGit(id, harita, "harita:" + id) : null);
        }
        if (order.Count == 0) UiKit.Label(_list, "Bu haritada canavar bölgesi yok.", UiTheme.FontSmall - 4, UiTheme.TextDim);
    }
}

/// Haritanın sağındaki listenin satırı: renkli sol kenar, simge, ad ve altında küçük açıklama.
public partial class HaritaSatiri : Button
{
    readonly string _simge, _ad, _alt;
    readonly Texture2D _resim;   // "yaratik:<kod>" simgesinde yaratığın resmi; alanda durmazsa çizilmeden bırakılır

    public HaritaSatiri(string simge, string ad, string alt, Color kenar)
    {
        (_simge, _ad, _alt) = (simge, ad, alt);
        if (simge.StartsWith("yaratik:"))
        {
            string yol = $"res://Arayuz/yaratiklar/{simge[8..]}.jpg";
            _resim = ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
            _simge = "";
        }
        CustomMinimumSize = new Vector2(0, 80);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Pass;   // listeyi parmakla kaydırmayı engellemesin
        Pressed += UiKit.Tik;
        var sb = UiTheme.Box(new Color(0.08f, 0.09f, 0.13f, 0.95f), 10);
        sb.SetCornerRadiusAll(0);
        sb.SetBorderWidthAll(0);
        sb.BorderColor = kenar;
        sb.BorderWidthLeft = 8;
        AddThemeStyleboxOverride("normal", sb);
        var basili = (StyleBoxFlat)sb.Duplicate();
        basili.BgColor = new Color(0.16f, 0.18f, 0.26f, 0.95f);
        AddThemeStyleboxOverride("hover", basili);
        AddThemeStyleboxOverride("pressed", basili);
    }

    public HaritaSatiri() : this("", "", "", Colors.White) { }

    public override void _Draw()
    {
        float x = 24;
        if (_resim != null)
        {
            var c = new Vector2(24 + 28, Size.Y / 2);
            DrawCircle(c, 33, new Color(0.24f, 0.21f, 0.18f));
            HudArt.DaireResim(this, _resim, c, 32);
            DrawArc(c, 32.5f, 0, Mathf.Tau, 40, new Color(HudArt.Gold, 0.85f), 2.5f, true);
            x = 100;
        }
        else if (_simge != "")
        {
            HudArt.Icon(this, _simge, new Vector2(24 + 24, Size.Y / 2), 44, new Color(1f, 0.93f, 0.75f), shadow: true, mono: true);
            x = 88;
        }
        float en = Size.X - x - 10;
        DrawString(UiYazi.Kalin, new Vector2(x, 34), _ad, HorizontalAlignment.Left, en, 27, UiTheme.Text);
        int punto = 23;
        while (punto > 22 && UiYazi.Metin.GetStringSize(_alt, HorizontalAlignment.Left, -1, punto).X > en) punto--;
        DrawString(UiYazi.Metin, new Vector2(x, 65), _alt, HorizontalAlignment.Left, en, punto, UiTheme.TextDim);
    }
}
