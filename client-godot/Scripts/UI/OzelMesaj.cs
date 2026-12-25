// Özel mesaj (PM): bir oyuncuyla sohbet alanının dışında, kendi penceresinde yazışma. Eski fısıltının yerini aldı (0.262.0).
//  - OzelMesaj       : küçük, taşınabilir pencere. Ekranı karartmaz, öbür pencereler gibi oyunu kapatmaz; dövüşürken de
//                      açık durabilir. Üstte konuşulan kişiler, altında yazışma ve yazı satırı.
//                      Tire düğmesi küçültür (konuşma ve yarım yazı durur), çarpı kapatır.
//  - OzelMesajHaberi : küçültülen pencere burada satır olarak bekler, dokununca geri açılır.
//                      Pencere kapalıyken gelen mesaj ekranın ortasında pencere açmaz; dövüş kaydının üstünde tek satır
//                      çıkar (kimden, ilk sözleri, kaç tane). Dokununca konuşma açılır.
// Açan yerler: hedef kutusundaki oyuncu menüsü, sohbette bir ada dokunmak, "/w isim mesaj", Arkadaşlar → Mesaj, pazar tezgâhı → Satıcıya Yaz, Menü → Mesajlar.
// Yazışma yalnız oyun açıkken tutulur, sunucu geçmişi göndermez.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class OzelMesaj : PanelContainer
{
    public static readonly Color Renk = new Color(1f, 0.62f, 0.95f);
    static readonly Color BenimRenk = new Color(0.93f, 0.92f, 0.88f);
    const int EnCokKisi = 20, EnCokSatir = 100;
    const string YerKodu = "ozel_mesaj";
    static readonly Vector2 Olcu = new Vector2(720, 420), IlkYer = new Vector2(560, 140);

    sealed class Konusma
    {
        public string Ad;
        public readonly List<string> Satirlar = new();
        public int Okunmamis;
        public string SonSoz = "";
        public string Taslak = "";
    }

    readonly List<Konusma> _kisiler = new();   // en son yazışılan başta
    Konusma _secili;                           // null: yeni kişi yazılıyor
    string _sonGonderilen = "", _sonKime = "", _karakter = "";
    bool _surukle;

    Label _baslik;
    Button _sikayet;
    HBoxContainer _sekmeler;
    ScrollContainer _sekmeKaydir;
    LineEdit _kime, _yazi;
    RichTextLabel _kayit;

    /// Okunmamış mesaj ya da son mesaj değişti (HudScreen: haber satırı ve menü).
    public Action Degisti;
    /// Bana en son yazan ("/r mesaj").
    public string SonYazan { get; private set; } = "";
    /// Pencere tireyle küçültüldü: haber satırında bekliyor.
    public bool Kucuk { get; private set; }
    /// Pencerede açık olan konuşmanın adı ("": yeni kişi).
    public string Kiminle => _secili?.Ad ?? "";

    GameClient Client => NetworkManager.Instance.Client;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", UiDoku.Kart(16));
        Size = CustomMinimumSize = Olcu;
        var v = UiKit.Add(this, new VBoxContainer());
        v.AddThemeConstantOverride("separation", 8);

        // Başlık: buradan tutup sürüklenir.
        var ust = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Stop });
        ust.AddThemeConstantOverride("separation", 10);
        ust.GuiInput += Surukle;
        var res = UiKit.Add(ust, new Control { CustomMinimumSize = new Vector2(44, 44), MouseFilter = MouseFilterEnum.Ignore });
        res.Draw += () => HudArt.Icon(res, "mesaj", res.Size / 2, 40, Renk, shadow: true, mono: true);
        _baslik = UiKit.Label(ust, "", UiTheme.FontSmall + 2, Renk);
        _baslik.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _baslik.VerticalAlignment = VerticalAlignment.Center;
        _baslik.AutowrapMode = TextServer.AutowrapMode.Off;
        _baslik.ClipText = true;
        _sikayet = UiKit.Button(ust, "Şikâyet", () => { if (_secili != null) HudScreen.SikayetEt(_secili.Ad); }, UiTheme.Dark, UiTheme.FontSmall - 6, 60);
        _sikayet.CustomMinimumSize = new Vector2(130, 60);
        ust.AddChild(new KucultDugmesi(Kucult) { Name = "Kucult" });
        ust.AddChild(new KapatDugmesi(Kapat));

        // Kişiler: yana kayan düğmeler, en başta "+ Yeni".
        _sekmeKaydir = UiKit.Add(v, new ScrollContainer { VerticalScrollMode = ScrollContainer.ScrollMode.Disabled, HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever, CustomMinimumSize = new Vector2(0, 62), ScrollDeadzone = 12 });
        _sekmeler = UiKit.Add(_sekmeKaydir, new HBoxContainer());
        _sekmeler.AddThemeConstantOverride("separation", 8);

        _kime = UiKit.Input(v, "Kime? Oyuncunun adını yaz", 16, false, UiTheme.FontSmall - 2, 64);
        _kime.TextSubmitted += _ => _yazi.GrabFocus();

        _kayit = UiKit.Add(v, new RichTextLabel
        {
            BbcodeEnabled = true, ScrollFollowing = true, SelectionEnabled = false, FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        });
        _kayit.AddThemeStyleboxOverride("normal", UiTheme.Box(new Color(0, 0, 0, 0.35f), 10));
        _kayit.AddThemeFontSizeOverride("normal_font_size", 26);
        _kayit.AddThemeFontSizeOverride("bold_font_size", 26);

        var alt = UiKit.Add(v, new HBoxContainer());
        alt.AddThemeConstantOverride("separation", 8);
        _yazi = UiKit.Input(alt, "mesaj yaz...", 200, false, 26, 66);
        _yazi.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _yazi.KeepEditingOnTextSubmit = true;   // yazışma sürerken klavye her mesajda kapanmasın
        _yazi.TextSubmitted += _ => Yolla();
        UiKit.Button(alt, "Gönder", Yolla, UiTheme.AccentDark, 26, 66).CustomMinimumSize = new Vector2(130, 66);

        Client.OnChat += Geldi;
    }

    public override void _ExitTree()
    {
        if (NetworkManager.Instance != null) Client.OnChat -= Geldi;
    }

    // ---------------- Açma / kapama ----------------

    /// Bu kişiyle konuşmayı açar. yaz: yazı kutusu hazır gelsin (telefonda klavye açılır).
    public void Ac(string ad, bool yaz = true)
    {
        ad = (ad ?? "").Trim();
        if (ad.Length == 0) { AcListe(); return; }
        if (Anahtar(ad) == Anahtar(Client.World?.Character?.Name))
        {
            GameUI.Instance?.Toast("Kendine mesaj yazamazsın");
            return;
        }
        Sec(Bul(ad));
        Goster();
        if (yaz) _yazi.GrabFocus();
    }

    /// Menüden: varsa okunmamış ya da en son konuşma, yoksa yeni kişi.
    public void AcListe()
    {
        Sec(_kisiler.Find(k => k.Okunmamis > 0) ?? _secili ?? (_kisiler.Count > 0 ? _kisiler[0] : null));
        Goster();
    }

    void Goster()
    {
        if (!Visible)
        {
            Visible = true;
            Ses.Cal("ac", -6);
            Position = Sigdir(IlkYer + Settings.Duzen(YerKodu).kayma);
        }
        MoveToFront();
        if (!Kucuk) return;
        Kucuk = false;
        Degisti?.Invoke();
    }

    public void Kucult()
    {
        if (!Visible) return;
        Kapat();
        Kucuk = true;
        Degisti?.Invoke();
    }

    public void Kapat()
    {
        if (!Visible) return;
        if (_secili != null) _secili.Taslak = _yazi.Text;
        _yazi.ReleaseFocus();
        _kime.ReleaseFocus();
        _surukle = false;
        Visible = false;
        Ses.Cal("kapat", -6);
    }

    /// Yeni oturum: başka karaktere geçildiyse yazışmalar silinir, aynı karakter geri geldiyse kalır.
    public void YeniOturum(string karakter)
    {
        if (karakter == _karakter) return;
        _karakter = karakter;
        Kapat();
        Kucuk = false;
        _kisiler.Clear();
        SonYazan = _sonKime = _sonGonderilen = "";
        Sec(null);
        _kime.Text = "";
    }

    public int Okunmamis
    {
        get
        {
            int n = 0;
            foreach (var k in _kisiler) n += k.Okunmamis;
            return n;
        }
    }

    /// Haber satırı için: okunmamışların en yenisi (yoksa ad boş).
    public (string ad, string soz) SonOkunmamis => _kisiler.Find(k => k.Okunmamis > 0) is { } k ? (k.Ad, k.SonSoz) : ("", "");

    // ---------------- Yazışma ----------------

    static string Anahtar(string ad) => (ad ?? "").ToLowerInvariant();

    Konusma Bul(string ad)
    {
        var k = _kisiler.Find(x => Anahtar(x.Ad) == Anahtar(ad));
        if (k != null) return k;
        k = new Konusma { Ad = ad };
        _kisiler.Insert(0, k);
        for (int i = _kisiler.Count - 1; i > 0 && _kisiler.Count > EnCokKisi; i--)
            if (_kisiler[i] != _secili) _kisiler.RemoveAt(i);
        return k;
    }

    void Geldi(ChatMessage m)
    {
        if (m.Channel != ChatChannel.ChatWhisper) return;
        bool benim = m.FromEntityId == Client.MyEntityId;
        // Eski sunucu kime gittiğini yazmaz: en son yazdığım kişi.
        string kim = !benim ? m.FromName : m.TargetName != "" ? m.TargetName : _sonKime;
        if (string.IsNullOrEmpty(kim)) return;
        var k = Bul(kim);
        k.Ad = kim;   // elle "ayla" yazıldıysa gerçek yazılışı gelsin
        _kisiler.Remove(k);
        _kisiler.Insert(0, k);
        string ad = UiKit.EscapeBb(benim ? "Sen" : m.FromName);
        // Yetkili işareti sunucudan gelir; adına "GM" yazan biri bunu taşıyamaz.
        if (m.Official && !benim) ad = $"[color=#{UiKit.Hex(HudArt.Gold)}][lb]YETKİLİ][/color] {ad}";
        Satir(k, $"[color=#808590]{Time.GetTimeStringFromSystem()[..5]}[/color] [color=#{UiKit.Hex(benim ? HudArt.Gold : Renk)}][b]{ad}:[/b][/color] " +
                 $"[color=#{UiKit.Hex(BenimRenk)}]{UiKit.EscapeBb(m.Text)}[/color]");
        if (!benim)
        {
            SonYazan = m.FromName;
            k.SonSoz = m.Text;
            if (!m.Official && SifreSoruyor(m.Text))
                Uyari(k, "Şifreni ve kurtarma kodunu kimseye verme. Gerçek yetkili bunları sormaz, adının önünde altın renkli YETKİLİ yazar.");
            if (!Visible || k != _secili)
            {
                k.Okunmamis++;
                Ses.Cal("bildirim", -6);
            }
        }
        Sekmeler();
        Degisti?.Invoke();
    }

    static bool SifreSoruyor(string yazi)
    {
        string k = yazi.ToLower(UiKit.Tr);
        return k.Contains("şifre") || k.Contains("sifre") || k.Contains("kurtarma kod");
    }

    /// Sunucu mesajı iletemedi (çevrimdışı, engelli, sohbet cezası...). true: burada gösterildi.
    public bool Hata(string kime, string neden)
    {
        if (string.IsNullOrEmpty(kime)) return false;
        var k = Bul(kime);
        Uyari(k, neden);
        // Yazdığı kaybolmasın: kutu boşsa geri konur.
        if (Anahtar(kime) == Anahtar(_sonKime) && k == _secili && _yazi.Text == "")
        {
            _yazi.Text = _sonGonderilen;
            _yazi.CaretColumn = _yazi.Text.Length;
        }
        Sekmeler();
        return true;
    }

    void Uyari(Konusma k, string yazi) => Satir(k, $"[color=#{UiKit.Hex(UiTheme.Error)}]• {UiKit.EscapeBb(yazi)}[/color]");

    void Satir(Konusma k, string bb)
    {
        k.Satirlar.Add(bb);
        if (k.Satirlar.Count > EnCokSatir) k.Satirlar.RemoveAt(0);
        if (k == _secili) Yaz();
    }

    void Yolla()
    {
        string kime = _secili?.Ad ?? (_kime.Text ?? "").Trim();
        string t = (_yazi.Text ?? "").Trim();
        if (kime.Length == 0) { _kime.GrabFocus(); return; }
        if (t.Length == 0) return;
        _yazi.Text = "";
        Gonder(kime, t);
    }

    /// Mesajı yollar ve konuşmayı açar ("/w isim mesaj" de buraya gelir). Yazı, sunucudan dönünce satır olur.
    public void Gonder(string kime, string yazi)
    {
        Ac(kime, yaz: false);
        if (Anahtar(Kiminle) != Anahtar(kime)) return;   // kendi adı
        (_sonKime, _sonGonderilen) = (Kiminle, yazi);
        Client.SendChat(ChatChannel.ChatWhisper, yazi, Kiminle);
    }

    // ---------------- Görünüm ----------------

    void Sec(Konusma k)
    {
        if (k != _secili)
        {
            if (_secili != null) _secili.Taslak = _yazi.Text;
            _yazi.Text = k?.Taslak ?? "";
            _secili = k;
        }
        if (k != null) k.Okunmamis = 0;
        _kime.Visible = k == null;
        _sikayet.Visible = k != null;
        Yaz();
        Sekmeler();
        Degisti?.Invoke();
    }

    void Yaz()
    {
        _kayit.Clear();
        if (_secili == null) _kayit.AppendText($"[color=#{UiKit.Hex(UiTheme.TextDim)}]Sohbette bir oyuncunun adına dokununca da buradan yazışırsın.[/color]");
        else _kayit.AppendText(string.Join("\n", _secili.Satirlar));
    }

    void Sekmeler()
    {
        _baslik.Text = _secili?.Ad ?? "Yeni mesaj";
        // Sıra konuşma geldikçe değişir; düğmeler silinmez, yazıları değişir (basılan düğme parmağın altında yok olmasın).
        int n = _kisiler.Count + 1;
        while (_sekmeler.GetChildCount() < n)
        {
            int sira = _sekmeler.GetChildCount() - 1;
            var b = UiKit.Button(_sekmeler, "", () =>
            {
                Sec(sira < 0 || sira >= _kisiler.Count ? null : _kisiler[sira]);
                if (_secili == null) _kime.GrabFocus();
            }, UiTheme.Button, 24, 58);
            b.MouseFilter = MouseFilterEnum.Pass;
        }
        for (int i = 0; i < _sekmeler.GetChildCount(); i++)
        {
            var b = (Button)_sekmeler.GetChild(i);
            b.Visible = i < n;
            if (i >= n) continue;
            var k = i == 0 ? null : _kisiler[i - 1];
            b.Text = k == null ? "+ Yeni" : k.Okunmamis > 0 ? $"{k.Ad} ({k.Okunmamis})" : k.Ad;
            UiKit.SetButtonColor(b, k == _secili ? UiTheme.AccentDark : k?.Okunmamis > 0 ? new Color(0.5f, 0.2f, 0.45f) : UiTheme.Button);
        }
    }

    void Surukle(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            if (_surukle && !mb.Pressed) Settings.SetDuzen(YerKodu, Position - IlkYer, 1);
            _surukle = mb.Pressed;
        }
        else if (_surukle && e is InputEventMouseMotion mm) Position = Sigdir(Position + mm.Relative);
    }

    Vector2 Sigdir(Vector2 yer)
    {
        var alan = GetParentControl()?.Size ?? new Vector2(1920, 1080);
        return new Vector2(Mathf.Clamp(yer.X, 0, Mathf.Max(0, alan.X - Size.X)), Mathf.Clamp(yer.Y, 0, Mathf.Max(0, alan.Y - Size.Y)));
    }
}

/// Pencere kapalıyken gelen özel mesajın haberi (kimden, ilk sözleri, kaç tane) ya da küçültülmüş pencere (kiminle).
public partial class OzelMesajHaberi : Button
{
    public const float Boy = 66;
    string _ad = "", _soz = "";
    int _sayi;

    public OzelMesajHaberi()
    {
        FocusMode = FocusModeEnum.None;
        Visible = false;
        ClipContents = true;
        foreach (var s in new[] { "normal", "hover", "focus" }) AddThemeStyleboxOverride(s, UiTheme.Box(new Color(0.17f, 0.06f, 0.15f, 0.82f), 0));
        AddThemeStyleboxOverride("pressed", UiTheme.Box(new Color(0.32f, 0.12f, 0.29f, 0.95f), 0));
        Pressed += UiKit.Tik;
    }

    public void Goster(string ad, string soz, int sayi)
    {
        (_ad, _soz, _sayi) = (ad, soz, sayi);
        Visible = ad.Length > 0;
        QueueRedraw();
    }

    public override void _Draw()
    {
        HudArt.Icon(this, "mesaj", new Vector2(36, Size.Y / 2), 40, OzelMesaj.Renk, mono: true);
        float sag = Size.X - 12;
        if (_sayi > 1)
        {
            var c = new Vector2(Size.X - 32, Size.Y / 2);
            DrawCircle(c, 19, UiTheme.Danger);
            HudArt.Text(this, _sayi > 9 ? "9+" : _sayi.ToString(), c, 24, Colors.White, 0);
            sag = c.X - 26;
        }
        const int boy = 24;
        float x = 66, en = sag - x;
        DrawString(UiYazi.Kalin, new Vector2(x, 28), _ad, HorizontalAlignment.Left, en, boy, OzelMesaj.Renk);
        var satir = new TextLine { Width = en, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        satir.AddString(_soz, UiYazi.Metin, boy);
        satir.Draw(GetCanvasItem(), new Vector2(x, 32), UiTheme.Text);
    }
}
