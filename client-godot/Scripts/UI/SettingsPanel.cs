// Ayarlar (Menü → Ayarlar): grafik kalitesi (seçim hemen uygulanır ve cihazda saklanır), boşta pil ekranı süresi ve Teşekkürler: oyunda
// kullanılan hazır varlıkların yazarları. CC BY lisanslı her şeyin yazarı burada anılmak zorunda (lisans şartı);
// CC0 olanlar zorunlu değil ama yine de anılıyor. Kaynak listeleri: */KAYNAKLAR.md.

using Godot;

public partial class SettingsPanel : Control
{
    readonly MenuTile[] _tiles = new MenuTile[3];
    Control _ayarlar, _tesekkur;
    Label _baslik, _oto;
    Button[] _pil;
    Button[] _isi, _kamera;

    /// Teşekkürler ekranının metni. Yeni CC BY varlık eklenince yazarını buraya da yaz.
    public const string TesekkurMetni =
        "İkonlar: game-icons.net\n" +
        "SİMGELER — game-icons.net, lisans CC BY 3.0 (creativecommons.org/licenses/by/3.0)\n" +
        "Lorc, Delapouite, Skoll, Lucas, DarkZaitzev, Caro Asercion, Sbed, Willdabeast, Sparker, Kier Heyl, Felbrigg, Zeromancer\n" +
        "(eşya ikonları; sınıf, kontrol ve durum simgeleri: Lorc, Delapouite ve Sbed; skill ikonları: Lorc, Delapouite, " +
        "Felbrigg, Zeromancer — her ikonun yazarı ve bağlantısı CREDITS.md'de)\n\n" +
        "3B MODELLER — lisans CC0 (kamu malı)\n" +
        "Quaternius: RPG Characters (oyuncu karakterleri, haydutlar), Animated Monsters (yarasa, ejder), Animal Pack Vol.2 (tilki)\n" +
        "Kay Lousberg (KayKit): Character Pack Skeletons (hortlaklar, iskeletler)\n" +
        "Kenney: Castle Kit (kale ve surlar)\n\n" +
        "DOKULAR — lisans CC0\n" +
        "ambientCG; Poly Haven: Rob Tuytel, Rico Cilliers, Dario Barresi, James Ray Cock, Jenelle van Heerden, " +
        "Amal Kumar, Rohit Seervi; eye-candy.xyz\n\n" +
        "Canavar, binek ve özel silah modellerinin bir kısmı Meshy.ai ile üretildi.";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var dim = UiKit.Fill(new ColorRect { Color = new Color(0, 0, 0, 0.55f) });
        AddChild(dim);
        dim.GuiInput += e =>
        {
            if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) Close();
        };

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(900, 0) };
        panel.AddThemeStyleboxOverride("panel", HudArt.PanelBox(20, 0.95f));
        AddChild(panel);
        UiKit.CenterAt(panel, 0.5f, 0.5f);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        panel.AddChild(v);

        var head = new HBoxContainer();
        v.AddChild(head);
        var title = UiKit.Label(head, "AYARLAR", UiTheme.FontLarge, HudArt.Gold);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        _baslik = title;
        var close = new IconButton("kapat", "", 86);
        close.Pressed += Close;
        head.AddChild(close);

        var ana = v;
        var ayar = new VBoxContainer();
        ayar.AddThemeConstantOverride("separation", 14);
        ana.AddChild(ayar);
        _ayarlar = ayar;
        v = ayar;
        UiKit.Label(v, "Grafik kalitesi", UiTheme.FontNormal, UiTheme.Text);
        UiKit.Label(v, "Telefon ısınıyorsa veya pil çabuk bitiyorsa Orta ya da Düşük seç.",
            UiTheme.FontSmall, UiTheme.TextDim);
        _oto = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.TextDim);

        for (int i = 2; i >= 0; i--)
        {
            int level = i;
            var t = new MenuTile("ayarlar", GraphicsQuality.Names[i], new Vector2(0, 110), true) { Note = GraphicsQuality.Notes[i] };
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
        var isiAd = UiKit.Label(isiSira, "Isınınca otomatik düşür", UiTheme.FontNormal, UiTheme.Text);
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
                GameUI.Instance?.Toast(acik ? "Isınınca otomatik düşür: açık" : "Isınınca otomatik düşür: kapalı");
            }, UiTheme.Button, UiTheme.FontNormal, 80);
            b.CustomMinimumSize = new Vector2(160, 80);
            _isi[i] = b;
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
        UiKit.Label(v, "Telefona bu süre dokunmazsan oyun siyah bir bilgi ekranına geçer, ısınmaz. Yukarı kaydırınca döner.",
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
        UiKit.Button(v, "Teşekkürler", () => Goster(true), UiTheme.Button, UiTheme.FontNormal, 80);

        // Teşekkürler: kaydırılabilir yazar listesi.
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 560), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        ana.AddChild(scroll);
        var tv = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tv.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(tv);
        UiKit.Label(tv, "Diyarlar'da kullanılan hazır varlıkların yazarlarına teşekkürler.", UiTheme.FontNormal, UiTheme.Text);
        UiKit.Label(tv, TesekkurMetni, UiTheme.FontSmall, UiTheme.TextDim);
        UiKit.Button(ana, "Geri", () => Goster(false), UiTheme.Button, UiTheme.FontNormal, 80);
        _tesekkur = scroll;
        _geri = (Button)ana.GetChild(ana.GetChildCount() - 1);
        Goster(false);

        Visible = false;
    }

    Button _geri;

    /// Ayarlar ile Teşekkürler arasında geçiş.
    public void Goster(bool tesekkur)
    {
        _ayarlar.Visible = !tesekkur;
        _tesekkur.Visible = tesekkur;
        _geri.Visible = tesekkur;
        _baslik.Text = tesekkur ? "TEŞEKKÜRLER" : "AYARLAR";
    }

    void Refresh()
    {
        int cur = (int)GraphicsQuality.Current;
        // İlk girişteki ölçümün seçtiği kademe (GrafikIzleyici.cs); oyuncu kendisi seçince bu satır gizlenir.
        float fps = Settings.GraphicsAutoFps;
        _oto.Visible = fps >= 0;
        if (fps >= 0)
            _oto.Text = fps > 0 ? $"Cihazına göre otomatik seçildi (ölçülen {fps:0} FPS)." : "Cihazına göre otomatik seçildi.";
        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i].Highlight = i == cur;
            _tiles[i].QueueRedraw();
        }
        for (int i = 0; i < _isi.Length; i++) Sec(_isi[i], (i == 0) == Settings.IsinmaOto);
        for (int i = 0; i < _kamera.Length; i++) Sec(_kamera[i], (i == 1) == Settings.KameraYuksek);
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
        Refresh();
        Goster(false);
        Visible = true;
        MoveToFront();
    }

    public void Close() => Visible = false;
}
