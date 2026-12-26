// Mağaza (Menü → Mağaza): Elmas'la alınan ürünler ve Google Play'de satılan Elmas paketleri. Solda ürün kartları, sağda
// seçilen ürün kendi karakterinin üstünde ya da yanında (3B, parmakla çevrilir), altında fiyatı ve "Satın Al".
// Ürünler, fiyatlar ve bakiye sunucudan gelir (server/data/magaza.yaml, internal/game/magaza.go). Mağaza kapalıyken yalnız
// GM karakterler ürünleri görür; öbür oyuncularda menüdeki kutucuk "YAKINDA" durur.
// Elmas paketi satışı Play sürümünün ödeme eklentisini bekler; o gelene kadar paketler fiyatsız ve kapalı görünür.

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class MagazaWindow : GameWindow
{
    readonly ElmasSayisi _bakiye;
    readonly Button _urunSekme, _elmasSekme;
    readonly HBoxContainer _urunSayfa;
    readonly VBoxContainer _elmasSayfa;
    readonly VBoxContainer _liste;
    readonly GridContainer _paketler;
    readonly Label _elmasNot;
    readonly Control _sahne;
    readonly Label _ad, _bilgi, _uyari;
    readonly Button _al;

    readonly Dictionary<string, UrunKarti> _kartlar = new();
    StoreState _st;
    string _secili = "", _vitrindeki = "", _tur;
    bool _elmas, _mesgul;
    KarakterVitrin _vitrin;
    CompanionView _peri;

    public MagazaWindow() : base("Mağaza", new Vector2(1780, 960))
    {
        var ust = UiKit.Add(Body, new HBoxContainer());
        ust.AddThemeConstantOverride("separation", 12);
        _urunSekme = Sekme(ust, "Ürünler", () => Sayfa(false));
        _elmasSekme = Sekme(ust, "Elmas", () => Sayfa(true));
        UiKit.Add(ust, new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _bakiye = UiKit.Add(ust, new ElmasSayisi(38) { SizeFlagsVertical = SizeFlags.ShrinkCenter });

        _urunSayfa = UiKit.Add(Body, new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill });
        _urunSayfa.AddThemeConstantOverride("separation", 20);
        _liste = Scroll(UiKit.Add(_urunSayfa, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }));

        var sag = UiKit.Add(_urunSayfa, new PanelContainer { CustomMinimumSize = new Vector2(620, 0) });
        var kutu = UiTheme.Box(new Color(0, 0, 0, 0.28f), 16);
        kutu.SetCornerRadiusAll(14);
        sag.AddThemeStyleboxOverride("panel", kutu);
        var sv = UiKit.Add(sag, new VBoxContainer());
        sv.AddThemeConstantOverride("separation", 6);
        _sahne = UiKit.Add(sv, new Control { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore });
        _ad = UiKit.Baslik(UiKit.Label(sv, "", UiTheme.FontLarge, HudArt.Gold, HorizontalAlignment.Center));
        _bilgi = UiKit.Label(sv, "", UiTheme.FontSmall, UiTheme.Text, HorizontalAlignment.Center);
        _bilgi.CustomMinimumSize = new Vector2(0, 104);   // iki ve üç satırlık açıklamada düğme yerinden oynamasın
        _uyari = UiKit.Label(sv, "", UiTheme.FontSmall - 2, new Color(1f, 0.82f, 0.48f), HorizontalAlignment.Center);
        _al = UiKit.Button(sv, "", Sor, UiTheme.AccentDark, UiTheme.FontNormal, 96);

        _elmasSayfa = UiKit.Add(Body, new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false });
        _elmasSayfa.AddThemeConstantOverride("separation", 24);
        _elmasNot = UiKit.Label(_elmasSayfa, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _paketler = UiKit.Add(_elmasSayfa, new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ShrinkCenter });
        _paketler.AddThemeConstantOverride("h_separation", 18);

        VisibilityChanged += () => { if (!Visible) VitriniKaldir(); };
        Action<InventoryState> h = _ => Yenile();
        Listen(c => c.OnInventory += h, c => c.OnInventory -= h);
        Action<MountState> m = _ => Yenile();   // süreli ürün alınınca kalan süresi yazılır
        Listen(c => c.OnMountState += m, c => c.OnMountState -= m);
    }

    static Button Sekme(Node parent, string yazi, Action a)
    {
        var b = UiKit.Button(parent, yazi, a, UiTheme.Button, UiTheme.FontSmall + 2, 70);
        b.CustomMinimumSize = new Vector2(230, 70);
        return b;
    }

    // ---- Pencere kapalıyken bilinenler: menü kutucuğu ve "mağazadan alabilirsin" yazıları için ----

    static StoreState _durum;
    static ulong _sonSoru;

    /// Bu oyuncu mağazadan ürün alabiliyor mu.
    public static bool Acik => _durum is { Enabled: true };

    /// Bu binek ("binek") ya da yardımcı ("yardimci") şu an mağazada satılıyor mu.
    public static bool Satiliyor(string tur, string id) => Acik && _durum.Products.Any(u => u.Timed?.Kind == tur && u.Timed.Id == id);

    public static void DurumSil() => (_durum, _sonSoru) = (null, 0);

    /// Mağazanın açık olup olmadığını arka planda sorar; en sık beş dakikada bir. sonra: yeni bilgi gelince çağrılır.
    public static async void DurumSor(Action sonra)
    {
        if (_sonSoru != 0 && Time.GetTicksMsec() - _sonSoru < 300_000) return;
        _sonSoru = Time.GetTicksMsec();
        try
        {
            if (await NetworkManager.Instance.Client.StoreInfoAsync() is not { } st) return;
            _durum = st;
            sonra();
        }
        catch (Exception) { }   // kutucuk "YAKINDA" kalır, sonra yeniden sorulur
    }

    // ---- Açılış ----

    /// Menüden ya da "Mağazaya git" düğmesinden açılış. urun: seçili gelecek ürünün süreli içeriği ("yardimci:peri").
    public async void Request(string urun = "")
    {
        _secili = "";
        Open();
        try
        {
            var st = await Client.StoreInfoAsync();
            if (!IsInstanceValid(this)) return;
            SetState(st);
            if (urun != "" && st.Products.FirstOrDefault(u => u.Timed != null && u.Timed.Kind + ":" + u.Timed.Id == urun) is { } u) Sec(u.Id);
        }
        catch (Exception e)
        {
            GameUI.Instance?.Toast(GameTexts.Describe(e), 3);
        }
    }

    /// Sunucudan gelen mağaza (oto-test sahte veriyle de çağırır).
    public void SetState(StoreState st)
    {
        _durum = _st = st;
        _kartlar.Clear();
        ClearChildren(_liste);
        ClearChildren(_paketler);
        string bolum = null;
        GridContainer izgara = null;
        foreach (var u in st.Products)
        {
            if (u.Section != bolum)
            {
                bolum = u.Section;
                UiKit.Label(_liste, bolum, UiTheme.FontNormal, UiTheme.Accent);
                izgara = UiKit.Add(_liste, new GridContainer { Columns = 3 });
                izgara.AddThemeConstantOverride("h_separation", 12);
                izgara.AddThemeConstantOverride("v_separation", 12);
            }
            string id = u.Id;
            var k = UiKit.Add(izgara, new UrunKarti(u));
            k.Pressed += () => Sec(id);
            _kartlar[id] = k;
        }
        foreach (var p in st.Packs) _paketler.AddChild(new PaketKarti(p.Amount, st.Currency));
        _elmasSekme.Text = st.Currency;
        if (!_kartlar.ContainsKey(_secili)) _secili = st.Products.FirstOrDefault()?.Id ?? "";
        Refresh();
    }

    void Sayfa(bool elmas)
    {
        _elmas = elmas;
        Refresh();
    }

    public void Sec(string id)
    {
        if (!_kartlar.ContainsKey(id)) return;
        _secili = id;
        _elmas = false;
        Refresh();
    }

    StoreProduct Secili => _st?.Products.FirstOrDefault(u => u.Id == _secili);

    public override void Refresh()
    {
        if (!Visible) return;
        bool acik = _st is { Enabled: true };
        _urunSekme.Visible = _elmasSekme.Visible = _bakiye.Visible = acik;
        _urunSayfa.Visible = acik && !_elmas;
        _elmasSayfa.Visible = !acik || _elmas;
        _paketler.Visible = acik;
        if (!acik)
        {
            _elmasNot.Text = _st == null ? "Yükleniyor..." : _st.Message;
            return;
        }
        UiKit.SetButtonColor(_urunSekme, _elmas ? UiTheme.Button : UiTheme.AccentDark);
        UiKit.SetButtonColor(_elmasSekme, _elmas ? UiTheme.AccentDark : UiTheme.Button);
        _bakiye.Sayi = _st.Balance;
        _elmasNot.Text = $"{_st.Currency} paketleri oyunun Google Play sürümüyle satışa açılacak. {_st.Currency} hesabına yüklenir, bütün karakterlerin kullanır.";
        foreach (var (id, k) in _kartlar) k.Secili = id == _secili;
        var u = Secili;
        if (u == null) { _al.Visible = false; return; }
        _al.Visible = true;
        _ad.Text = u.Name + (u.Timed != null ? $" · {u.Timed.Days} gün" : u.Items.Count == 1 && u.Items[0].Count > 1 ? $" × {u.Items[0].Count}" : "");
        _bilgi.Text = u.Description;
        var bitis = u.Timed == null ? null : GameDB.TimedUntil(Client.Mounts, u.Timed.Kind, u.Timed.Id);
        _uyari.Text = u.Owned ? "Zaten kalıcı olarak sende"
            : bitis != null ? $"Sende var: {GameDB.UntilText(bitis.Value)}. Alırsan süreye eklenir."
            : " ";
        bool yeter = _st.Balance >= u.Price;
        _al.Text = _mesgul ? "Alınıyor..." : u.Owned ? "Sende var" : yeter ? $"Satın Al · {UiKit.Sayi(u.Price)} {_st.Currency}"
            : $"{UiKit.Sayi(u.Price - _st.Balance)} {_st.Currency} daha gerekli";
        _al.Disabled = _mesgul || u.Owned || !yeter;
        VitrinYenile(u);
    }

    // ---- Vitrin ----

    void VitriniKaldir()
    {
        foreach (var n in _sahne.GetChildren()) n.QueueFree();
        _vitrin = null;
        _peri = null;
        _vitrindeki = "";
    }

    void VitrinYenile(StoreProduct u)
    {
        if (_vitrindeki == u.Id || Client.World?.Character is not { } c) return;
        _vitrindeki = u.Id;
        var esya = u.Items.Count > 0 ? GameDB.Item(u.Items[0].ItemId) : null;
        bool resim = u.Timed == null && esya?.Costume == null;
        string tur = resim ? "resim" : "karakter";
        if (tur != _tur || _sahne.GetChildCount() == 0)
        {
            VitriniKaldir();
            _vitrindeki = u.Id;
            _tur = tur;
            if (!resim) _sahne.AddChild(UiKit.Fill(_vitrin = new KarakterVitrin()));
        }
        if (resim)
        {
            foreach (var n in _sahne.GetChildren()) n.QueueFree();
            _sahne.AddChild(UiKit.Fill(new UrunResmi { Esya = esya }));
            return;
        }
        // Ürün kendi eşyalarının üstünde denenir.
        var giyim = GameDB.VisibleGear(Client.Inventory).Where(e => esya?.Costume == null || e.Slot != esya.Costume.Slot).ToList();
        if (esya?.Costume != null) giyim.Add(new EquippedItem { Slot = esya.Costume.Slot, ItemId = esya.Id });
        _vitrin.Goster(c.Class, c.Faction, giyim);
        var m = u.Timed?.Kind == "binek" ? GameDB.Mount(u.Timed.Id) : null;
        _vitrin.Karakter.SetMount(m?.Model);
        _vitrin.Duzelt(m != null ? -55 : 0);
        bool kask = esya?.Costume?.Slot == EquipSlot.EquipCostumeHelmet;
        _vitrin.Kadraj(m != null ? 6.8f : kask ? 2.3f : 4.3f, m != null ? 1.45f : kask ? 1.55f : 1.02f);
        var onceki = _peri;
        _peri = CompanionView.Sync(_vitrin.Karakter, _peri, u.Timed?.Kind == "yardimci" ? u.Timed.Id : null, _vitrin.Karakter, () => 0f);
        if (_peri != null && _peri != onceki) _peri.Vitrinde();
    }

    // ---- Satın alma ----

    void Sor()
    {
        if (_mesgul || Secili is not { } u) return;
        GameUI.Instance?.ShowConfirm("Satın al", $"{_ad.Text}\n{UiKit.Sayi(u.Price)} {_st.Currency} harcanacak, geriye {UiKit.Sayi(_st.Balance - u.Price)} {_st.Currency} kalacak.",
            "Satın Al", () => Al(u));
    }

    async void Al(StoreProduct u)
    {
        if (_mesgul) return;
        _mesgul = true;
        Refresh();
        try
        {
            var r = await Client.StoreBuyAsync(u.Id, u.Price);
            if (!IsInstanceValid(this)) return;
            if (r.BalanceKnown) _st.Balance = r.Balance;
            if (r.Result == ResultCode.Ok)
            {
                Ses.Cal("basari", -4);
                GameUI.Instance?.Toast(r.Message, 4);
            }
            else Fail(r.Result, r.Message);
        }
        catch (Exception e)
        {
            // Cevap gelmedi: alınmış da olabilir. Bakiye yeniden sorulur, oyuncu bilmeden ikinci kez almasın.
            GameUI.Instance?.Toast(GameTexts.Describe(e), 3);
            if (IsInstanceValid(this) && Visible) Request();
        }
        finally
        {
            _mesgul = false;
        }
        if (IsInstanceValid(this)) Refresh();
    }
}

/// Elmas simgesi ve sayı ("◆ 1.250"); eksi bakiye kırmızı.
public partial class ElmasSayisi : Control
{
    readonly int _boy;
    long _sayi;
    public long Sayi
    {
        get => _sayi;
        set
        {
            _sayi = value;
            CustomMinimumSize = new Vector2(_boy * 1.5f + UiYazi.Kalin.GetStringSize(UiKit.Sayi(value), HorizontalAlignment.Left, -1, _boy).X + 6, _boy * 1.35f);
            QueueRedraw();
        }
    }

    public ElmasSayisi(int boy)
    {
        _boy = boy;
        MouseFilter = MouseFilterEnum.Ignore;
        Sayi = 0;
    }

    public ElmasSayisi() : this(34) { }

    public override void _Draw() => Ciz(this, new Vector2(0, Size.Y / 2), _sayi, _boy, _sayi < 0 ? UiTheme.Error : UiTheme.Text);

    /// sol: soldaki orta nokta.
    public static void Ciz(CanvasItem ci, Vector2 sol, long sayi, int boy, Color renk)
    {
        HudArt.Icon(ci, "elmas", sol + new Vector2(boy * 0.62f, 0), boy * 1.15f, Colors.White, shadow: true);
        ci.DrawString(UiYazi.Kalin, sol + new Vector2(boy * 1.4f, boy * 0.35f), UiKit.Sayi(sayi), HorizontalAlignment.Left, -1, boy, renk);
    }

    public static float Eni(long sayi, int boy) => boy * 1.4f + UiYazi.Kalin.GetStringSize(UiKit.Sayi(sayi), HorizontalAlignment.Left, -1, boy).X;
}

/// Ürün kartı: resim, ad, süre ya da adet, fiyat.
public partial class UrunKarti : Button
{
    readonly StoreProduct _u;
    bool _secili;
    public bool Secili { set { if (_secili == value) return; _secili = value; QueueRedraw(); } }

    public UrunKarti(StoreProduct u)
    {
        _u = u;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Pass;   // liste kartın üstünden de kaysın
        CustomMinimumSize = new Vector2(346, 270);
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += UiKit.Tik;
    }

    public UrunKarti() : this(new StoreProduct()) { }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        var bg = _secili ? new Color(0.2f, 0.22f, 0.3f, 0.95f) : new Color(0.1f, 0.12f, 0.17f, 0.85f);
        HudArt.RoundRect(this, r, GetDrawMode() == DrawMode.Pressed ? bg.Lightened(0.08f) : bg, 12, _secili ? HudArt.Gold : new Color(1, 1, 1, 0.08f), _secili ? 3 : 2);
        float cx = Size.X / 2;
        UrunResmi.Ciz(this, _u, new Vector2(cx, 76), 122);
        int fs = 30;
        while (fs > 24 && UiYazi.Kalin.GetStringSize(_u.Name, HorizontalAlignment.Left, -1, fs).X > Size.X - 24) fs--;
        HudArt.Text(this, _u.Name, new Vector2(cx, 162), fs, UiTheme.Text, 4);
        int gun = _u.Timed?.Days ?? (_u.Items.Count > 0 ? GameDB.Item(_u.Items[0].ItemId)?.Costume?.Days ?? 0 : 0);
        string alt = gun > 0 ? $"{gun} gün" : _u.Items.Count > 0 ? $"{_u.Items[0].Count} adet" : "";
        HudArt.Text(this, alt, new Vector2(cx, 195), 24, UiTheme.TextDim, 3);
        if (_u.Owned) HudArt.Text(this, "Sende var", new Vector2(cx, 237), 28, new Color(0.56f, 0.89f, 0.53f), 4);
        else ElmasSayisi.Ciz(this, new Vector2(cx - ElmasSayisi.Eni(_u.Price, 32) / 2, 237), _u.Price, 32, UiTheme.Text);
    }
}

/// Google Play'de satılacak Elmas paketi: satış açılana kadar yalnız miktarı görünür.
public partial class PaketKarti : Control
{
    readonly long _miktar;
    readonly string _para;

    public PaketKarti(long miktar, string para)
    {
        (_miktar, _para) = (miktar, para);
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(316, 420);
    }

    public PaketKarti() : this(0, "") { }

    public override void _Draw()
    {
        HudArt.RoundRect(this, new Rect2(Vector2.Zero, Size), new Color(0.1f, 0.12f, 0.17f, 0.85f), 14, new Color(HudArt.Gold, 0.35f), 2);
        var c = new Vector2(Size.X / 2, 140);
        // Paket büyüdükçe taş yığını büyür.
        int n = _miktar < 300 ? 1 : _miktar < 1000 ? 3 : _miktar < 2000 ? 4 : _miktar < 5000 ? 5 : 7;
        Vector2[] yer = { new(0, 8), new(-62, 34), new(62, 34), new(0, -42), new(0, 62), new(-54, -18), new(54, -18) };
        foreach (int i in Enumerable.Range(0, n).OrderBy(i => yer[i].Y)) HudArt.Icon(this, "elmas", c + yer[i], n == 1 ? 130 : 88, Colors.White, shadow: true);
        HudArt.Text(this, UiKit.Sayi(_miktar), new Vector2(Size.X / 2, 285), 50, UiTheme.Text, 6);
        HudArt.Text(this, _para, new Vector2(Size.X / 2, 328), 28, UiTheme.TextDim, 3);
        HudArt.Text(this, "Yakında", new Vector2(Size.X / 2, 380), 28, HudArt.Gold, 3);
    }
}

/// Ürünün resmi: eşyanın ikonu ya da bineğin/perinin renkli simgesi. Vitrinde (Esya) büyük ve arkası ışıklı.
public partial class UrunResmi : Control
{
    public ItemDef Esya;

    public UrunResmi() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        if (Esya == null) return;
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) * 0.48f;
        Isik(this, c, r, GameDB.ItemColor(Esya), 0.4f);
        if (GameDB.ItemIcon(Esya.Id) is { } t) DrawTextureRect(t, new Rect2(c - Vector2.One * r * 0.75f, Vector2.One * r * 1.5f), false);
    }

    static void Isik(CanvasItem ci, Vector2 c, float r, Color renk, float guc)
    {
        const int n = 40;
        Color ic = new(renk, guc), dis = new(renk, 0);
        for (int i = 0; i < n; i++)
            ci.DrawPolygon(new[] { c, c + Vector2.FromAngle(Mathf.Tau * i / n) * r, c + Vector2.FromAngle(Mathf.Tau * (i + 1) / n) * r }, new[] { ic, dis, dis });
    }

    public static void Ciz(CanvasItem ci, StoreProduct u, Vector2 c, float boy)
    {
        if (u.Items.Count > 0)
        {
            var d = GameDB.Item(u.Items[0].ItemId);
            Isik(ci, c, boy * 0.62f, GameDB.ItemColor(d), 0.35f);
            if (GameDB.ItemIcon(u.Items[0].ItemId) is { } t) ci.DrawTextureRect(t, new Rect2(c - Vector2.One * boy / 2, Vector2.One * boy), false);
            return;
        }
        if (u.Timed == null) return;
        var m = u.Timed.Kind == "binek" ? GameDB.Mount(u.Timed.Id) : null;
        var renk = GameDB.ParseColor(m?.Color ?? GameDB.Companion(u.Timed.Id)?.Color ?? "", HudArt.Gold).Lightened(0.25f);
        Isik(ci, c, boy * 0.62f, renk, 0.35f);
        HudArt.Icon(ci, m != null ? HudArt.BinekIkonu(m) : "peri", c, boy * 0.8f, renk, shadow: true, mono: m != null);
    }
}
