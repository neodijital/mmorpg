// Ayarlar (Menü → Ayarlar): grafik kalitesi (seçim hemen uygulanır ve cihazda saklanır), ses ve müzik düzeyi, boşta pil ekranı süresi ve Teşekkürler: oyunda
// kullanılan hazır varlıkların yazarları. CC BY lisanslı her şeyin yazarı burada anılmak zorunda (lisans şartı);
// CC0 olanlar zorunlu değil ama yine de anılıyor. Kaynak listeleri: */KAYNAKLAR.md.

using Godot;

public partial class SettingsPanel : Control
{
    readonly MenuTile[] _tiles = new MenuTile[3];
    Control _ayarlar, _tesekkur, _destek;
    Label _baslik, _oto;
    Button[] _pil;
    Button[] _isi, _kamera;

    /// Teşekkürler ekranının metni. Yeni CC BY varlık eklenince yazarını buraya da yaz.
    public const string TesekkurMetni =
        "İkonlar: game-icons.net\n" +
        "SİMGELER — game-icons.net, lisans CC BY 3.0 (creativecommons.org/licenses/by/3.0)\n" +
        "Lorc, Delapouite, Skoll, Lucas, DarkZaitzev, Caro Asercion, Sbed, Willdabeast, Sparker, Kier Heyl, Felbrigg, Zeromancer\n" +
        "(eşya ikonları; arayüz, sınıf, kontrol ve durum simgeleri: Lorc, Delapouite ve Sbed; skill ikonları: Lorc, Delapouite, " +
        "Felbrigg, Zeromancer — her ikonun yazarı ve bağlantısı CREDITS.md'de)\n\n" +
        "3B MODELLER — lisans CC0 (kamu malı)\n" +
        "Quaternius: RPG Characters (oyuncu karakterleri, haydutlar), Animated Monsters (yarasa, ejder), Animal Pack Vol.2 (tilki)\n" +
        "Kay Lousberg (KayKit): Character Pack Skeletons (hortlaklar, iskeletler)\n" +
        "Kenney: Castle Kit (kale ve surlar)\n\n" +
        "DOKULAR — lisans CC0\n" +
        "ambientCG; Poly Haven: Rob Tuytel, Rico Cilliers, Dario Barresi, James Ray Cock, Jenelle van Heerden, " +
        "Amal Kumar, Rohit Seervi, Greg Zaal ve Jarod Guest (gökyüzü); eye-candy.xyz\n\n" +
        "Canavar, binek ve özel silah ve çevre modellerinin bir kısmı Meshy.ai ve Tripo3D ile üretildi.";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var dim = UiKit.Fill(new Perde { Color = new Color(0, 0, 0, 0.55f) });
        AddChild(dim);
        dim.GuiInput += e =>
        {
            if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) Close();
        };

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(1660, 0) };
        panel.AddThemeStyleboxOverride("panel", HudArt.PanelBox(20, 0.95f));
        AddChild(panel);
        UiKit.CenterAt(panel, 0.5f, 0.5f);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        panel.AddChild(v);

        var head = new HBoxContainer();
        v.AddChild(head);
        var title = UiKit.Baslik(UiKit.Label(head, "AYARLAR", UiTheme.FontLarge, HudArt.Gold));
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        _baslik = title;
        var close = new IconButton("kapat", "", 86);
        close.Pressed += Close;
        head.AddChild(close);

        var ana = v;
        var ayar = new VBoxContainer();
        ayar.AddThemeConstantOverride("separation", 14);
        // İki sütun: solda grafik, sağda ses, kamera ve pil. Tek sütun telefonda ekrandan taşıyordu.
        var sutunlar = new HBoxContainer();
        sutunlar.AddThemeConstantOverride("separation", 40);
        ana.AddChild(sutunlar);
        _ayarlar = sutunlar;
        var sag = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sag.AddThemeConstantOverride("separation", 14);
        ayar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ayar.SizeFlagsStretchRatio = sag.SizeFlagsStretchRatio = 1;
        ayar.CustomMinimumSize = sag.CustomMinimumSize = new Vector2(780, 0);
        sutunlar.AddChild(ayar);
        sutunlar.AddChild(sag);
        v = ayar;
        UiKit.Label(v, "Grafik kalitesi", UiTheme.FontNormal, UiTheme.Text);
        UiKit.Label(v, "Telefon ısınıyorsa Orta ya da Düşük seç." + (ZeminSade.Acik ? " Bu telefonda sade zemin açık." : ""),
            UiTheme.FontSmall, UiTheme.TextDim);
        _oto = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.TextDim);

        for (int i = 2; i >= 0; i--)
        {
            int level = i;
            var t = new MenuTile($"kalite{i + 1}", GraphicsQuality.Names[i], new Vector2(0, 90), true) { Note = GraphicsQuality.Notes[i] };
            t.Pressed += () =>
            {
                GraphicsQuality.Set((GraphicsQuality.Level)level);
                GrafikIzleyici.Instance?.OyuncuSecti();
                Refresh();
                GameUI.Instance?.Toast($"Grafik: {GraphicsQuality.Names[level]}");
            };
            v.AddChild(t);
            _tiles[i] = t;
        }
        // Isınınca otomatik düşür (GrafikIzleyici.cs): kayıtlı kademe değişmez, telefon soğuyunca geri döner.
        // Tek satır: panel ekrana sığsın.
        var isiSira = new HBoxContainer();
        isiSira.AddThemeConstantOverride("separation", 12);
        v.AddChild(isiSira);
        var isiAd = UiKit.Label(isiSira, "Isınınca, kasınca hafiflet", UiTheme.FontNormal, UiTheme.Text);
        isiAd.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        isiAd.VerticalAlignment = VerticalAlignment.Center;
        _isi = new Button[2];
        for (int i = 0; i < 2; i++)
        {
            bool acik = i == 0;
            var b = UiKit.Button(isiSira, acik ? "Açık" : "Kapalı", () =>
            {
                Settings.IsinmaOto = acik;
                Refresh();
                GameUI.Instance?.Toast("Isınınca, kasınca hafiflet: " + (acik ? "açık" : "kapalı"));
            }, UiTheme.Button, UiTheme.FontNormal, 80);
            b.CustomMinimumSize = new Vector2(160, 80);
            _isi[i] = b;
        }
        var acSira = new HBoxContainer();
        acSira.AddThemeConstantOverride("separation", 12);
        v.AddChild(acSira);
        _ayrintiAc = UiKit.Button(acSira, "Ayrıntılı ayarlar", () => Goster(Sayfa.Ayrinti), UiTheme.Button, UiTheme.FontNormal, 80);
        // Joystick, skill, sohbet ve haritanın yeri, boyu (EkranDuzeni.cs).
        var duzen = UiKit.Button(acSira, "Ekran düzeni", () => OnDuzen?.Invoke(), UiTheme.Button, UiTheme.FontNormal, 80);
        _ayrintiAc.SizeFlagsHorizontal = duzen.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _hiz = Ikili(v, "Hız göstergesi", "Açık", "Kapalı", ilk => { Settings.HizGoster = ilk; HizGostergesi.Instance?.Uygula(); });
        _yolIsareti = Ikili(v, "Yol işareti", "Açık", "Kapalı", ilk => Settings.YolIsareti = ilk);
        v = sag;
        UiKit.Label(v, "Ses", UiTheme.FontNormal, UiTheme.Text);
        _ses = Duzey(v, "Efektler", d => { Settings.SesDuzeyi = d; Ses.Instance?.Duzeyler(); Ses.Cal("vurus"); });
        _muzik = Duzey(v, "Müzik", d => { Settings.MuzikDuzeyi = d; Ses.Instance?.Duzeyler(); });
        var titSira = new HBoxContainer();
        titSira.AddThemeConstantOverride("separation", 12);
        v.AddChild(titSira);
        var titAd = UiKit.Label(titSira, "Titreşim", UiTheme.FontNormal, UiTheme.Text);
        titAd.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titAd.VerticalAlignment = VerticalAlignment.Center;
        _titresim = new Button[2];
        for (int i = 0; i < 2; i++)
        {
            bool acik = i == 0;
            _titresim[i] = UiKit.Button(titSira, acik ? "Açık" : "Kapalı", () => { Settings.Titresim = acik; Refresh(); }, UiTheme.Button, UiTheme.FontNormal, 80);
            _titresim[i].CustomMinimumSize = new Vector2(160, 80);
        }
        // Kamera duruşu (CameraRig.cs).
        var kamSira = new HBoxContainer();
        kamSira.AddThemeConstantOverride("separation", 12);
        v.AddChild(kamSira);
        var kamAd = UiKit.Label(kamSira, "Kamera", UiTheme.FontNormal, UiTheme.Text);
        kamAd.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        kamAd.VerticalAlignment = VerticalAlignment.Center;
        _kamera = new Button[2];
        for (int i = 0; i < 2; i++)
        {
            bool yuksek = i == 1;
            var b = UiKit.Button(kamSira, yuksek ? "Yukarıdan" : "Arkadan", () =>
            {
                Settings.KameraYuksek = yuksek;
                CameraRig.Instance?.Durus(yuksek);
                Refresh();
            }, UiTheme.Button, UiTheme.FontNormal, 80);
            b.CustomMinimumSize = new Vector2(220, 80);
            _kamera[i] = b;
        }
        // Boşta pil ekranı (PilEkrani.cs): bu kadar dakika dokunulmazsa 3B durur, siyah bilgi ekranı açılır.
        UiKit.Label(v, "Boşta pil ekranı", UiTheme.FontNormal, UiTheme.Text);
        UiKit.Label(v, "Bu süre dokunmazsan ekran kararır; yukarı kaydırınca döner.",
            UiTheme.FontSmall, UiTheme.TextDim).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var pilSira = new HBoxContainer();
        pilSira.AddThemeConstantOverride("separation", 12);
        v.AddChild(pilSira);
        _pil = new Button[PilEkrani.Secenekler.Length];
        for (int i = 0; i < _pil.Length; i++)
        {
            int dk = PilEkrani.Secenekler[i];
            var b = UiKit.Button(pilSira, dk == 0 ? "Kapalı" : $"{dk} dk", () =>
            {
                Settings.BostaPilDakika = dk;
                Refresh();
                GameUI.Instance?.Toast(dk == 0 ? "Boşta pil ekranı kapalı" : $"Boşta pil ekranı: {dk} dk");
            }, UiTheme.Button, UiTheme.FontNormal, 80);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _pil[i] = b;
        }
        var altSira = new HBoxContainer();
        altSira.AddThemeConstantOverride("separation", 12);
        v.AddChild(altSira);
        UiKit.Button(altSira, "Destek ve kurallar", () => Goster(Sayfa.Destek), UiTheme.AccentDark, UiTheme.FontNormal, 80).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        UiKit.Button(altSira, "Teşekkürler", () => Goster(Sayfa.Tesekkur), UiTheme.Button, UiTheme.FontNormal, 80).SizeFlagsHorizontal = SizeFlags.ExpandFill;

        // Teşekkürler: kaydırılabilir yazar listesi.
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 560), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        ana.AddChild(scroll);
        var tv = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tv.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(tv);
        UiKit.Label(tv, "Elvoras Online'da kullanılan hazır varlıkların yazarlarına teşekkürler.", UiTheme.FontNormal, UiTheme.Text);
        UiKit.Label(tv, TesekkurMetni, UiTheme.FontSmall, UiTheme.TextDim);
        _tesekkur = scroll;
        _destek = DestekKur(ana);
        _ayrinti = AyrintiKur(ana);
        _geri = UiKit.Button(ana, "Geri", () => Goster(Sayfa.Ayarlar), UiTheme.Button, UiTheme.FontNormal, 80);
        Goster(Sayfa.Ayarlar);

        Visible = false;
    }

    public System.Action OnDuzen;
    Button[] _hiz, _yolIsareti;

    /// "Ad   [ilk] [ikinci]" satırı; sec(true) ilk düğme.
    Button[] Ikili(Control v, string ad, string ilk, string ikinci, System.Action<bool> sec)
    {
        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 12);
        v.AddChild(sira);
        var l = UiKit.Label(sira, ad, UiTheme.FontNormal, UiTheme.Text);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.VerticalAlignment = VerticalAlignment.Center;
        var b = new Button[2];
        for (int i = 0; i < 2; i++)
        {
            bool birinci = i == 0;
            b[i] = UiKit.Button(sira, birinci ? ilk : ikinci, () => { sec(birinci); Refresh(); }, UiTheme.Button, UiTheme.FontNormal, 80);
            b[i].CustomMinimumSize = new Vector2(160, 80);
        }
        return b;
    }

    static readonly string[] DuzeyAdlari = { "Kapalı", "Az", "Orta", "Yüksek" };
    Button[] _ses, _muzik, _titresim;

    /// "Ad   Kapalı Az Orta Yüksek" satırı.
    Button[] Duzey(Control v, string ad, System.Action<int> sec)
    {
        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 10);
        v.AddChild(sira);
        var l = UiKit.Label(sira, ad, UiTheme.FontNormal - 4, UiTheme.TextDim);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.AutowrapMode = TextServer.AutowrapMode.Off;
        var b = new Button[DuzeyAdlari.Length];
        for (int i = 0; i < b.Length; i++)
        {
            int d = i;
            b[i] = UiKit.Button(sira, DuzeyAdlari[i], () => { sec(d); Refresh(); }, UiTheme.Button, UiTheme.FontNormal - 4, 80);
            b[i].CustomMinimumSize = new Vector2(144, 80);
        }
        return b;
    }

    Button _geri;

    public enum Sayfa { Ayarlar, Ayrinti, Tesekkur, Destek }

    /// Sayfalar arasında geçiş.
    public void Goster(Sayfa s)
    {
        _ayarlar.Visible = s == Sayfa.Ayarlar;
        _ayrinti.Visible = s == Sayfa.Ayrinti;
        _tesekkur.Visible = s == Sayfa.Tesekkur;
        _destek.Visible = s == Sayfa.Destek;
        _geri.Visible = s != Sayfa.Ayarlar;
        _baslik.Text = s switch { Sayfa.Tesekkur => "TEŞEKKÜRLER", Sayfa.Ayrinti => "AYRINTILI GRAFİK AYARLARI", Sayfa.Destek => "DESTEK VE KURALLAR", _ => "AYARLAR" };
        Refresh();
    }

    void Refresh()
    {
        int cur = (int)GraphicsQuality.Current;
        // İlk girişteki ölçümün seçtiği kademe (GrafikIzleyici.cs); oyuncu kendisi seçince bu satır gizlenir.
        float fps = Settings.GraphicsAutoFps;
        _oto.Visible = fps >= 0;
        if (fps >= 0)
            _oto.Text = fps > 0 ? $"Cihazına göre otomatik seçildi (ölçülen {fps:0} FPS)." : "Cihazına göre otomatik seçildi.";
        int ozel = GraphicsQuality.OzelSayisi;
        if (ozel > 0)
        {
            _oto.Visible = true;
            _oto.Text = $"Ayrıntılı ayarlarda {ozel} seçimin var. Hazır bir seviye seçersen sıfırlanır.";
        }
        AyrintiYenile();
        DestekYenile();
        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i].Highlight = i == cur;
            _tiles[i].QueueRedraw();
        }
        for (int i = 0; i < _isi.Length; i++) Sec(_isi[i], (i == 0) == Settings.IsinmaOto);
        for (int i = 0; i < 2; i++)
        {
            Sec(_hiz[i], (i == 0) == Settings.HizGoster);
            Sec(_yolIsareti[i], (i == 0) == Settings.YolIsareti);
        }
        for (int i = 0; i < _kamera.Length; i++) Sec(_kamera[i], (i == 1) == Settings.KameraYuksek);
        for (int i = 0; i < DuzeyAdlari.Length; i++)
        {
            Sec(_ses[i], i == Settings.SesDuzeyi);
            Sec(_muzik[i], i == Settings.MuzikDuzeyi);
        }
        for (int i = 0; i < 2; i++) Sec(_titresim[i], (i == 0) == Settings.Titresim);
        int dk = Settings.BostaPilDakika;
        for (int i = 0; i < _pil.Length; i++)
        {
            bool sec = PilEkrani.Secenekler[i] == dk;
            _pil[i].Modulate = sec ? Colors.White : new Color(1, 1, 1, 0.5f);
            if (sec) _pil[i].AddThemeColorOverride("font_color", HudArt.Gold);
            else _pil[i].RemoveThemeColorOverride("font_color");
            _pil[i].Text = (PilEkrani.Secenekler[i] == 0 ? "Kapalı" : $"{PilEkrani.Secenekler[i]} dk");
        }
    }

    static void Sec(Button b, bool sec)
    {
        b.Modulate = sec ? Colors.White : new Color(1, 1, 1, 0.5f);
        if (sec) b.AddThemeColorOverride("font_color", HudArt.Gold);
        else b.RemoveThemeColorOverride("font_color");
    }

    public void Open()
    {
        Goster(Sayfa.Ayarlar);
        Visible = true;
        MoveToFront();
    }

    public void Close() => Visible = false;
}
