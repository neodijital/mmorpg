// Ekran düzeni (Ayarlar → Ekran düzeni): oyuncu joystick'in, skill düğmelerinin, sohbetin, küçük haritanın... yerini
// parmağıyla sürükler, boyunu büyütüp küçültür. Seçimler cihazda saklanır (Settings.Duzen*), her karakterde aynıdır.
//
// Her bölüm bir DuzenGrubu'nun içindedir: ekranı kaplayan, dokunuşu geçiren boş bir kutu. Yer ve boy bu kutunun
// Position ve Scale'i ile değişir; içindekiler eskisi gibi ekranın köşesine bağlı kalır, kendi kodları değişmez. Boy
// bölümün köşesine göre değişir (skill'ler sağ alta, sohbet sol alta doğru), o yüzden büyüyen bölüm ekrandan taşmaz.
// Joystick ayrıdır: kutusu değil, duruş yeri ve yarıçapı değişir (parmak nereye değerse orada belirir).

using System;
using System.Collections.Generic;
using Godot;

/// Yeri ve boyu oyuncunun seçtiği HUD bölümü.
public partial class DuzenGrubu : Control
{
    public const float EnAz = 0.7f, EnCok = 1.4f;

    public readonly string Kod, Ad;
    /// Bölümün kapladığı yer, grubun kendi (kaydırılmamış, ölçeksiz) koordinatında.
    public Func<Rect2> Alan;
    /// Oyuncunun kaydırması (köşeden uzaklık) ve boyu.
    public Vector2 Kayma;
    public float Boy = 1;
    readonly Vector2 _kose;

    public DuzenGrubu(string kod, string ad, Vector2 kose)
    {
        (Kod, Ad, _kose) = (kod, ad, kose);
        Name = "Duzen_" + kod;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        PivotOffsetRatio = kose;
        (Kayma, Boy) = Settings.Duzen(kod);
    }

    public DuzenGrubu() : this("bos", "", Vector2.Zero) { }

    public bool Ozel => Kayma != Vector2.Zero || !Mathf.IsEqualApprox(Boy, 1);

    /// Bölümün ekrandaki yeri (üst kutunun koordinatında).
    public Rect2 Yer(Vector2 kayma, float boy)
    {
        var a = Alan?.Invoke() ?? new Rect2();
        var kose = _kose * Size;
        return new Rect2(kose + (a.Position - kose) * boy + kayma, a.Size * boy);
    }

    public Rect2 Yer() => Yer(Kayma, Boy);

    /// Bölüm ekranın dışına çıkmasın: kayma, sığacağı kadar geri çekilir. (Kayıtlı değer başka ekran boyunda da işe yarar.)
    public Vector2 Sigdir(Vector2 kayma, float boy)
    {
        var y = Yer(kayma, boy);
        kayma.X += Mathf.Max(0, -y.Position.X) - Mathf.Max(0, y.End.X - Size.X);
        kayma.Y += Mathf.Max(0, -y.Position.Y) - Mathf.Max(0, y.End.Y - Size.Y);
        return kayma;
    }

    /// Yeni kutunun boyu değişince (ekran döndü, çentik) ya da oyuncu değiştirince.
    public void Uygula()
    {
        if (Size.X <= 0) return;
        var k = Ozel ? Sigdir(Kayma, Boy) : Vector2.Zero;
        // Kenarlar birlikte kayar: boyu hep üst kutununki kalır.
        (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (k.X, k.X, k.Y, k.Y);
        Scale = Vector2.One * Boy;
    }

    public void Kaydet() => Settings.SetDuzen(Kod, Kayma, Boy);

    public override void _Notification(int what)
    {
        if (what == NotificationResized) Callable.From(Uygula).CallDeferred();
    }
}

/// Düzenleme ekranı: bölümler çerçeveli görünür, sürüklenir; seçilenin boyu üstteki çubuktan değişir.
public partial class EkranDuzeni : Control
{
    /// Sırası önemli: üst üste binen yerde ilk bulunan tutulur.
    readonly List<Bolum> _bolumler = new();
    VirtualJoystick _joy;
    Label _ad, _boy, _uyari;
    Button _sabit, _kucult, _buyut;
    Control _cubuk;
    Bolum _secili;
    Vector2 _tutma;      // sürüklerken parmağın bölümün köşesine uzaklığı
    bool _surukluyor;

    public Action OnClose;

    /// Düzenlenen bölüm: bir DuzenGrubu ya da joystick.
    sealed class Bolum
    {
        public string Ad;
        public DuzenGrubu Grup;      // null: joystick
        public Rect2 Yer;
    }

    public EkranDuzeni() => Name = "EkranDuzeni";

    public void Kur(VirtualJoystick joy, IEnumerable<DuzenGrubu> gruplar)
    {
        _joy = joy;
        _bolumler.Add(new Bolum { Ad = "Joystick" });
        foreach (var g in gruplar) _bolumler.Add(new Bolum { Ad = g.Ad, Grup = g });
        _secili = _bolumler[0];
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", UiDoku.Kart(20));
        AddChild(p);
        UiKit.CenterAt(p, 0.5f, 0.4f);
        p.CustomMinimumSize = new Vector2(860, 0);
        _cubuk = p;
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 12);
        p.AddChild(v);
        UiKit.Title(v, "Ekran Düzeni", UiTheme.FontLarge);
        _uyari = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);

        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 12);
        v.AddChild(sira);
        _ad = UiKit.Label(sira, "", UiTheme.FontNormal, HudArt.Gold);
        _ad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ad.VerticalAlignment = VerticalAlignment.Center;
        _ad.AutowrapMode = TextServer.AutowrapMode.Off;
        _kucult = UiKit.Button(sira, "–", () => BoyDegistir(-0.1f), UiTheme.Button, UiTheme.FontLarge, 84);
        _kucult.CustomMinimumSize = new Vector2(100, 84);
        _boy = UiKit.Label(sira, "", UiTheme.FontNormal, UiTheme.Text, HorizontalAlignment.Center);
        _boy.CustomMinimumSize = new Vector2(120, 0);
        _boy.VerticalAlignment = VerticalAlignment.Center;
        _boy.AutowrapMode = TextServer.AutowrapMode.Off;
        _buyut = UiKit.Button(sira, "+", () => BoyDegistir(0.1f), UiTheme.Button, UiTheme.FontLarge, 84);
        _buyut.CustomMinimumSize = new Vector2(100, 84);

        _sabit = UiKit.Button(v, "", () => { Settings.JoystickSabit = !Settings.JoystickSabit; _joy.Uygula(); Yenile(); }, UiTheme.Button, UiTheme.FontSmall, 80);

        var alt = new HBoxContainer();
        alt.AddThemeConstantOverride("separation", 12);
        v.AddChild(alt);
        foreach (var (yazi, is_, renk) in new (string, Action, Color)[]
                 {
                     ("Varsayılan", Sifirla, UiTheme.Button), ("Solak düzeni", Solak, UiTheme.Button), ("Tamam", Close, UiTheme.AccentDark),
                 })
            UiKit.Button(alt, yazi, is_, renk, UiTheme.FontNormal, 90).SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public void Open()
    {
        Visible = true;
        MoveToFront();
        _secili = _bolumler[0];
        Yenile();
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        _surukluyor = false;
        OnClose?.Invoke();
    }

    Rect2 YerBul(Bolum b) => b.Grup != null ? b.Grup.Yer() : _joy.DurusYeri;

    void Yenile()
    {
        foreach (var b in _bolumler) b.Yer = YerBul(b);
        bool joy = _secili.Grup == null;
        float boy = joy ? _joy.Boy : _secili.Grup.Boy;
        _ad.Text = _secili.Ad;
        _boy.Text = $"%{Mathf.RoundToInt(boy * 100)}";
        _kucult.Disabled = boy <= DuzenGrubu.EnAz + 0.01f;
        _buyut.Disabled = boy >= DuzenGrubu.EnCok - 0.01f;
        _sabit.Text = Settings.JoystickSabit ? "Joystick: sabit (yalnız dairesinden yürütür)" : "Joystick: parmağının değdiği yerde";
        bool cakisma = _bolumler.Exists(Cakisiyor);
        _uyari.Text = cakisma ? "Kırmızı bölümler üst üste biniyor." : "Bir bölüme dokun, istediğin yere sürükle.";
        _uyari.AddThemeColorOverride("font_color", cakisma ? UiTheme.Error : UiTheme.TextDim);
        QueueRedraw();
    }

    bool Cakisiyor(Bolum b)
    {
        foreach (var o in _bolumler)
            if (o != b && b.Yer.Intersection(o.Yer).Area > 0.04f * Mathf.Min(b.Yer.Area, o.Yer.Area)) return true;
        return false;
    }

    void BoyDegistir(float d)
    {
        if (_secili.Grup is not { } g)
        {
            _joy.Boy = Mathf.Clamp(Mathf.Snapped(_joy.Boy + d, 0.1f), DuzenGrubu.EnAz, DuzenGrubu.EnCok);
            _joy.Kaydet();
        }
        else
        {
            g.Boy = Mathf.Clamp(Mathf.Snapped(g.Boy + d, 0.1f), DuzenGrubu.EnAz, DuzenGrubu.EnCok);
            g.Kayma = g.Sigdir(g.Kayma, g.Boy);
            g.Uygula();
            g.Kaydet();
        }
        Yenile();
    }

    void Tasi(Bolum b, Vector2 solUst)
    {
        if (b.Grup is { } g)
        {
            g.Kayma = g.Sigdir(g.Kayma + solUst - g.Yer().Position, g.Boy);
            g.Uygula();
        }
        else _joy.Tasi(solUst + _joy.DurusYeri.Size / 2);
    }

    static void Kaydet(Bolum b, VirtualJoystick joy)
    {
        if (b.Grup is { } g) g.Kaydet();
        else joy.Kaydet();
    }

    public void Sifirla()
    {
        foreach (var b in _bolumler)
            if (b.Grup is { } g)
            {
                (g.Kayma, g.Boy) = (Vector2.Zero, 1);
                g.Uygula();
                g.Kaydet();
            }
        _joy.Sifirla();
        Settings.JoystickSabit = false;
        _joy.Uygula();
        Yenile();
    }

    /// Joystick sağa, skill'ler sola: sohbet ve dövüş kaydı da onlarla yer değiştirir. Boylar değişmez.
    public void Solak()
    {
        foreach (var b in _bolumler) b.Yer = YerBul(b);
        foreach (var b in _bolumler)
        {
            if (b.Grup is { Kod: not ("beceri" or "sohbet" or "kayit") }) continue;
            Tasi(b, new Vector2(Size.X - b.Yer.End.X, b.Yer.Position.Y));
        }
        // Sağda küçük harita var: joystick onun soluna ve altına.
        var harita = _bolumler.Find(b => b.Grup?.Kod == "harita");
        var joy = _bolumler[0];
        var (jy, hy) = (YerBul(joy), YerBul(harita));
        if (jy.Intersects(hy)) Tasi(joy, new Vector2(hy.Position.X - jy.Size.X - 20, jy.Position.Y));
        foreach (var b in _bolumler) Kaydet(b, _joy);
        Yenile();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            if (mb.Pressed)
            {
                // Önce seçili olan (üst üste binmişse elinden kaçmasın), sonra en küçüğü.
                Bolum en = _secili != null && _secili.Yer.HasPoint(mb.Position) ? _secili : null;
                if (en == null)
                    foreach (var b in _bolumler)
                        if (b.Yer.HasPoint(mb.Position) && (en == null || b.Yer.Area < en.Yer.Area)) en = b;
                if (en != null)
                {
                    _secili = en;
                    _surukluyor = true;
                    _tutma = mb.Position - en.Yer.Position;
                    Yenile();
                }
            }
            else if (_surukluyor)
            {
                _surukluyor = false;
                Kaydet(_secili, _joy);
                Yenile();
            }
            AcceptEvent();
        }
        else if (e is InputEventMouseMotion mm && _surukluyor)
        {
            Tasi(_secili, mm.Position - _tutma);
            Yenile();
            AcceptEvent();
        }
        // Çubuk sürüklenen bölümü örtmesin.
        _cubuk.Modulate = new Color(1, 1, 1, _surukluyor ? 0.25f : 1);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(-400, -400, Size.X + 800, Size.Y + 800), new Color(0, 0, 0, 0.45f));
        foreach (var b in _bolumler)
        {
            bool sec = b == _secili, kotu = Cakisiyor(b);
            var renk = kotu ? UiTheme.Error : sec ? HudArt.Gold : new Color(0.75f, 0.85f, 1f);
            HudArt.RoundRect(this, b.Yer, new Color(renk, sec ? 0.22f : 0.1f), 14, new Color(renk, sec ? 1f : 0.7f), sec ? 5 : 3);
            HudArt.Text(this, b.Ad, b.Yer.GetCenter(), sec ? 34 : 30, sec ? HudArt.Gold : Colors.White, 8);
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && Visible && _secili != null) Callable.From(Yenile).CallDeferred();
    }
}
