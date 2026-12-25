// Boşta pil ekranı (Ayarlar → "Boşta pil ekranı: Kapalı / 1 / 2 / 5 dk", varsayılan 2 dk; Settings.BostaPilDakika).
// Telefon elde dururken oyun ısınmasın, pil bitmesin diye: bu süre boyunca dokunma, fare, tuş ya da kol girdisi yoksa
//   - kök viewport'un 3B çizimi durur (Disable3D), Engine.MaxFps 10'a iner, oyun arayüzü gizlenir,
//   - siyah bir ekran açılır: karakter adı, harita adı, can/mana çubuğu, buff'lar ve kalan süreleri, ekran açıldığından
//     beri toplanan Gold ve eşyalar, saat. Ekran yanmasın diye yazılar dakikada bir hafifçe yer değiştirir.
// Oyun sürer: bağlantı, peri sandık toplaması, buff süreleri. Otomatik av yok (Yavuz kararı 19.12.2026).
// Basılı tutulan tuş/dokunma (yürürken joystick) da girdi sayılır: süre işlemez.
// Kapanma: yukarı kaydırma (bilgisayarda Esc, yukarı ok, boşluk ya da fareyle yukarı sürükleme); hasar alınca, ölünce,
// özel mesaj, parti ya da takas daveti gelince, düello ya da etkinlik başlayınca kendiliğinden. Kapanınca kayıtlı grafik
// kademesi (FPS dahil) geri gelir; GrafikIzleyici ekran açıkken ve kapandıktan sonraki birkaç saniye FPS ölçmez.
// Devreye girmez: PvP haritası, düello maçı, katıldığın etkinlik, açık takas, açık NPC penceresi, mesaj kutusu/bekleme,
// fotoğraf modu, ilk girişteki grafik ölçümü, ölüyken, son 10 sn'de dövüş.
// Sunucuya bir şey gitmez. Deneme: --oto-test --pil-ekrani (DevAutomation → PilEkraniTest). Diğer oto-testlerde kapalı.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class PilEkrani : CanvasLayer
{
    public static PilEkrani Instance { get; private set; }
    public static bool Acik => Instance != null && Instance._acik;

    /// Seçilebilen süreler (dakika; 0 = kapalı). Ayarlar penceresi bu sırayla gösterir.
    public static readonly int[] Secenekler = { 0, 1, 2, 5 };
    public const int VarsayilanDakika = 2;
    public const int PilFps = 10;
    const double DovusBekle = 10.0;
    /// Kapandıktan sonra GrafikIzleyici'nin ölçüme başlamadan beklediği süre (3B yeniden kurulurken takılır).
    const double KapanisSonrasi = 5.0;
    const double KaymaAraligi = 60.0;
    const float KaymaPx = 40f;
    const float IpucuGenislik = 1200f;

    /// Deneme: bekleme süresini saniye olarak ezer (null = ayardaki dakika).
    public static double? TestSureSn;

    bool _acik, _kapali;
    double _bosta;
    double _sonDovus = -1000, _kapanis = -1000;
    readonly Dictionary<int, bool> _parmak = new();   // ekranda basılı parmaklar (basılı tutmak da girdi sayılır)

    // Açıkken toplananlar
    long _acilisGold;
    readonly Dictionary<string, int> _sonSayim = new();
    readonly Dictionary<string, int> _toplanan = new();
    readonly List<string> _toplananSira = new();
    int _sonHp = -1, _sonMaxHp = -1;

    // Kaydırma
    Vector2? _kaydirBas;

    // Arayüz
    Control _kok, _kutu;
    Label _saat, _ad, _harita, _buff, _gold, _esya, _ipucu, _canYazi, _manaYazi;
    ColorRect _canDolu, _manaDolu;
    double _kaymaT, _yaziT;
    readonly RandomNumberGenerator _rng = new();

    /// Son kapanışın nedeni (test ve günlük için).
    public string SonKapanmaNedeni { get; private set; } = "";
    /// Ekran açılmadan önce kalan saniye (kapalıysa -1). Test için.
    public double KalanSn => _kapali || BeklemeSn <= 0 ? -1 : Math.Max(0, BeklemeSn - _bosta);
    /// Kapandıktan sonraki birkaç saniye: GrafikIzleyici FPS ölçmesin.
    public static bool YeniKapandi => Instance != null && Simdi() - Instance._kapanis < KapanisSonrasi;

    static double Simdi() => Time.GetTicksMsec() / 1000.0;
    static GameClient Client => NetworkManager.Instance?.Client;

    double BeklemeSn => TestSureSn ?? Settings.BostaPilDakika * 60.0;

    public override void _EnterTree()
    {
        Instance = this;
        Layer = 40;   // GameUI (10) ve fotoğraf modunun (30) üstünde
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (WorldView.Instance != null) WorldView.Instance.OnCombat -= Dovus;
        var c = Client;
        if (c == null) return;
        c.OnPlayerState -= OyuncuDurumu;
        c.OnInventory -= Canta;
        c.OnChat -= Sohbet;
        c.OnPartyInvite -= PartiDaveti;
        c.OnTradeInvite -= TakasDaveti;
        c.OnDuelState -= DuelloDurumu;
        c.OnEventStatus -= EtkinlikDurumu;
    }

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        _kapali = Array.IndexOf(args, "--oto-test") >= 0 && Array.IndexOf(args, "--pil-ekrani") < 0;
        ProcessMode = ProcessModeEnum.Always;
        Build();
        Visible = false;
        if (WorldView.Instance != null) WorldView.Instance.OnCombat += Dovus;
        var c = Client;
        if (c == null) return;
        c.OnPlayerState += OyuncuDurumu;
        c.OnInventory += Canta;
        c.OnChat += Sohbet;
        c.OnPartyInvite += PartiDaveti;
        c.OnTradeInvite += TakasDaveti;
        c.OnDuelState += DuelloDurumu;
        c.OnEventStatus += EtkinlikDurumu;
    }

    public override void _Notification(int what)
    {
        // Uygulama arka plana gidip dönünce sayaç baştan başlasın.
        // Arka plana geçerken basılı parmağın kalktığı bildirilmeyebilir: basılı kalırsa ekran bir daha hiç açılmaz.
        if (what == NotificationApplicationResumed || what == NotificationApplicationFocusIn) { _bosta = 0; _parmak.Clear(); }
    }

    // ------------------------------------------------------------ arayüz

    void Build()
    {
        _kok = new Control { Name = "Kok", Theme = UiTheme.Build(), MouseFilter = Control.MouseFilterEnum.Stop };
        AddChild(_kok);
        UiKit.Fill(_kok);
        _kok.AddChild(UiKit.Fill(new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore }));

        var soluk = new Color(0.78f, 0.74f, 0.66f);
        var dim = new Color(0.5f, 0.48f, 0.44f);
        var kutu = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        kutu.AddThemeConstantOverride("separation", 14);
        _kok.AddChild(kutu);
        UiKit.CenterAt(kutu, 0.5f, 0.45f);
        kutu.CustomMinimumSize = new Vector2(900, 0);
        _kutu = kutu;

        _saat = Yazi(kutu, UiTheme.FontLarge * 2, soluk);
        _ad = Yazi(kutu, UiTheme.FontLarge, HudArt.Gold * new Color(0.85f, 0.85f, 0.85f));
        _harita = Yazi(kutu, UiTheme.FontNormal, dim);
        kutu.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10), MouseFilter = Control.MouseFilterEnum.Ignore });
        _canDolu = Cubuk(kutu, new Color(0.62f, 0.16f, 0.14f), out _canYazi);
        _manaDolu = Cubuk(kutu, new Color(0.16f, 0.3f, 0.62f), out _manaYazi);
        kutu.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10), MouseFilter = Control.MouseFilterEnum.Ignore });
        _buff = Yazi(kutu, UiTheme.FontSmall, soluk);
        _gold = Yazi(kutu, UiTheme.FontNormal, HudArt.Gold * new Color(0.8f, 0.8f, 0.8f));
        _esya = Yazi(kutu, UiTheme.FontSmall, soluk);

        _ipucu = UiKit.Label(_kok, "▲  Açmak için yukarı kaydır", UiTheme.FontNormal, dim, HorizontalAlignment.Center);
        _ipucu.MouseFilter = Control.MouseFilterEnum.Ignore;
        UiKit.Corner(_ipucu, 0.5f, 1f, new Vector2(0, 90), new Vector2(IpucuGenislik, 70));
    }

    static Label Yazi(Control p, int boy, Color renk)
    {
        var l = UiKit.Label(p, "", boy, renk, HorizontalAlignment.Center);
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    /// Sade çubuk: koyu zemin + dolu kısım + ortada yazı.
    static ColorRect Cubuk(Control p, Color renk, out Label yazi)
    {
        var zemin = new ColorRect { Color = new Color(0.1f, 0.1f, 0.1f), CustomMinimumSize = new Vector2(640, 40), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddChild(zemin);
        var dolu = new ColorRect { Color = renk, MouseFilter = Control.MouseFilterEnum.Ignore };
        zemin.AddChild(dolu);
        dolu.SetAnchorsPreset(Control.LayoutPreset.LeftWide);
        yazi = UiKit.Label(zemin, "", UiTheme.FontSmall - 4, new Color(0.85f, 0.85f, 0.85f), HorizontalAlignment.Center);
        yazi.MouseFilter = Control.MouseFilterEnum.Ignore;
        UiKit.Fill(yazi);
        yazi.VerticalAlignment = VerticalAlignment.Center;
        return dolu;
    }

    // ------------------------------------------------------------ boşta sayacı

    public override void _Input(InputEvent e)
    {
        if (_acik) { AcikGirdi(e); return; }
        switch (e)
        {
            case InputEventScreenTouch t:
                if (t.Pressed) _parmak[t.Index] = true; else _parmak.Remove(t.Index);
                _bosta = 0;
                break;
            case InputEventKey or InputEventMouseButton or InputEventMouseMotion or InputEventScreenDrag
                or InputEventJoypadButton or InputEventMagnifyGesture or InputEventPanGesture:
                _bosta = 0;
                break;
            case InputEventJoypadMotion jm when Mathf.Abs(jm.AxisValue) > 0.2f:
                _bosta = 0;
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_acik) { AcikAdim(delta); return; }
        if (_kapali) return;
        double sure = BeklemeSn;
        if (sure <= 0) { _bosta = 0; return; }
        // Basılı tutulan tuş, fare düğmesi ya da parmak girdi sayılır (yürürken joystick).
        if (_parmak.Count > 0 || Input.IsAnythingPressed()) { _bosta = 0; return; }
        if (EngelNedeni() != null) { _bosta = 0; return; }
        _bosta += delta;
        if (_bosta >= sure) Ac();
    }

    /// Ekranın açılmasını engelleyen durum (yoksa null). konum verilirse PvP haritası o noktaya göre denetlenir (test).
    public string EngelNedeni(Vector3? konum = null)
    {
        var ui = GameUI.Instance;
        var c = Client;
        var me = LocalPlayer.Instance;
        if (ui == null || !ui.InGame || c == null || c.State != ClientState.InWorld || me == null || !me.Active) return "oyunda değil";
        if (FotoModu.Acik) return "fotoğraf modu";
        if (GrafikIzleyici.Instance?.OlcumSuruyor == true) return "grafik ölçümü";
        if (ui.ModalOpen || ui.IsBusy) return "mesaj kutusu";
        if (GameUI.IsTyping) return "yazı yazılıyor";
        if (c.Me == null || c.Me.Dead) return "ölü";
        if (Irk.PvpHaritasi(konum ?? me.GlobalPosition)) return "PvP haritası";
        if (c.InDuel) return "düello";
        if (ui.Hud.EventBanner.Visible) return "etkinlik";
        if (c.InTrade || ui.Hud.Trade.Visible) return "takas";
        if (ui.Hud.NpcPenceresiAcik) return "NPC penceresi";
        if (Simdi() - _sonDovus < DovusBekle) return "dövüş";
        return null;
    }

    // ------------------------------------------------------------ aç / kapat

    /// Ekranı açar (süre dolunca kendisi çağırır; test elle de çağırabilir). Engel varsa false.
    public bool Ac()
    {
        if (_acik) return true;
        string engel = EngelNedeni();
        if (engel != null)
        {
            GD.Print($"[Pil] açılmadı: {engel}");
            return false;
        }
        var c = Client;
        _acik = true;
        _bosta = 0;
        _kaydirBas = null;
        _parmak.Clear();
        _acilisGold = c.Me?.Gold ?? 0;
        _sonHp = c.Me?.Hp ?? -1;
        _sonMaxHp = c.Me?.MaxHp ?? -1;
        _toplanan.Clear();
        _toplananSira.Clear();
        Say(c.Inventory, _sonSayim);
        _kaymaT = 0;
        _yaziT = 0;
        Kaydir(0, 0);

        // 3B çizimi durdur, FPS'i düşür, oyun arayüzünü gizle.
        GetTree().Root.Disable3D = true;
        Engine.MaxFps = PilFps;
        GameUI.Instance.Visible = false;
        Visible = true;
        Guncelle();
        GD.Print($"[Pil] açıldı (fps {PilFps})");
        return true;
    }

    /// Ekranı kapatır; kayıtlı grafik kademesi (FPS dahil) geri gelir.
    public void Kapat(string neden)
    {
        if (!_acik) return;
        _acik = false;
        _bosta = 0;
        _kapanis = Simdi();
        _kaydirBas = null;
        _parmak.Clear();
        SonKapanmaNedeni = neden;
        Visible = false;
        GetTree().Root.Disable3D = false;
        // Fotoğraf modu ve ilk ölçüm açıkken ekran açılmaz; kayıtlı kademe geri gelir.
        GraphicsQuality.Apply();
        if (GameUI.Instance != null) GameUI.Instance.Visible = true;

        string ozet = Ozet();
        if (ozet != "") GameUI.Instance?.Hud?.CombatLog?.AddInfo("Boştayken: " + ozet, HudArt.Gold);
        GD.Print($"[Pil] kapandı: {neden} (fps {Engine.MaxFps}) {ozet}");
    }

    // ------------------------------------------------------------ açıkken

    void AcikGirdi(InputEvent e)
    {
        float esik = GetViewport().GetVisibleRect().Size.Y * 0.15f;
        switch (e)
        {
            case InputEventKey k when k.Pressed && !k.Echo && k.Keycode is Key.Escape or Key.Up or Key.Space or Key.W:
                Kapat("tuş");
                break;
            case InputEventScreenTouch t:
                _kaydirBas = t.Pressed ? t.Position : null;
                break;
            case InputEventScreenDrag d:
                if (_kaydirBas is Vector2 b && b.Y - d.Position.Y > esik) Kapat("kaydırma");
                break;
            case InputEventMouseButton mb when mb.ButtonIndex == MouseButton.Left:
                _kaydirBas = mb.Pressed ? mb.Position : null;
                break;
            case InputEventMouseMotion mm when (mm.ButtonMask & MouseButtonMask.Left) != 0:
                if (_kaydirBas is Vector2 b2 && b2.Y - mm.Position.Y > esik) Kapat("kaydırma");
                break;
        }
        // Açıkken hiçbir girdi oyuna geçmesin.
        GetViewport().SetInputAsHandled();
    }

    void AcikAdim(double delta)
    {
        var ui = GameUI.Instance;
        var c = Client;
        var me = LocalPlayer.Instance;
        if (ui == null || !ui.InGame || c == null || c.State != ClientState.InWorld || me == null || !me.Active)
        {
            Kapat("oyundan çıkıldı");
            return;
        }
        if (Irk.PvpHaritasi(me.GlobalPosition)) { Kapat("PvP haritası"); return; }
        if (ui.ModalOpen) { Kapat("mesaj kutusu"); return; }

        _kaymaT += delta;
        if (_kaymaT >= KaymaAraligi)
        {
            _kaymaT = 0;
            Kaydir(_rng.RandfRange(-KaymaPx, KaymaPx), _rng.RandfRange(-KaymaPx, KaymaPx));
        }
        // Yazılar saniyede bir yenilenir (10 FPS'te bile her karede yazmaya gerek yok).
        _yaziT -= delta;
        if (_yaziT <= 0)
        {
            _yaziT = 1.0;
            Guncelle();
        }
    }

    /// Ekran yanmasın: bilgi kutusu merkezin etrafında birkaç on piksel, alttaki yazı yana kayar.
    void Kaydir(float dx, float dy)
    {
        _kutu.OffsetLeft = _kutu.OffsetRight = dx;
        _kutu.OffsetTop = _kutu.OffsetBottom = dy;
        _ipucu.OffsetLeft = -IpucuGenislik / 2 + dx;
        _ipucu.OffsetRight = IpucuGenislik / 2 + dx;
    }

    void Guncelle()
    {
        var c = Client;
        var w = c?.World?.Character;
        var me = c?.Me;
        _saat.Text = DateTime.Now.ToString("HH:mm");
        _ad.Text = w != null ? $"{w.Name}  ·  Sv {me?.Level ?? w.Level}" : "";
        var lp = LocalPlayer.Instance;
        _harita.Text = lp != null && GameDB.Ready ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z)?.Name ?? "" : "";
        if (me != null)
        {
            Doldur(_canDolu, _canYazi, me.Hp, me.MaxHp, "Can");
            Doldur(_manaDolu, _manaYazi, me.Mp, me.MaxMp, "Mana");
        }
        _buff.Text = BuffYazisi();
        long g = (me?.Gold ?? _acilisGold) - _acilisGold;
        _gold.Text = g > 0 ? $"+{UiKit.Sayi(g)} Gold toplandı" : "Henüz Gold toplanmadı";
        _esya.Text = EsyaYazisi(8);
    }

    static void Doldur(ColorRect dolu, Label yazi, int v, int max, string ad)
    {
        float oran = max > 0 ? Mathf.Clamp((float)v / max, 0, 1) : 0;
        var zemin = (Control)dolu.GetParent();
        dolu.Size = new Vector2(zemin.Size.X * oran, zemin.Size.Y);
        yazi.Text = $"{ad} {UiKit.Sayi(v)} / {UiKit.Sayi(max)}";
    }

    string BuffYazisi()
    {
        var me = Client?.Me;
        var lp = LocalPlayer.Instance;
        if (me == null || me.Effects.Count == 0) return "";
        var parca = new List<string>();
        foreach (var kod in me.Effects)
        {
            string ad = GameTexts.EffectName(kod);
            double kalan = lp?.Sureler.Kalan(kod) ?? -1;
            double durgun = lp?.Sureler.Durgun(kod) ?? -1;
            if (durgun > 0) parca.Add($"{ad} (durdu)");
            else if (kalan >= 0) parca.Add($"{ad} {SureYazisi(kalan)}");
            else parca.Add(ad);
        }
        return string.Join("   ·   ", parca);
    }

    static string SureYazisi(double sn)
    {
        int s = (int)Math.Ceiling(sn);
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    string EsyaYazisi(int enFazla)
    {
        if (_toplananSira.Count == 0) return "";
        var parca = new List<string>();
        for (int i = _toplananSira.Count - 1; i >= 0 && parca.Count < enFazla; i--)
        {
            string id = _toplananSira[i];
            parca.Add($"{GameDB.ItemName(id)} ×{_toplanan[id]}");
        }
        if (_toplananSira.Count > enFazla) parca.Add($"+{_toplananSira.Count - enFazla} çeşit daha");
        return "Toplanan eşyalar: " + string.Join(", ", parca);
    }

    /// Kapanışta sohbete düşen kısa özet ("+1.240 Gold, 3 eşya"); hiçbir şey toplanmadıysa "".
    public string Ozet()
    {
        var parca = new List<string>();
        long g = (Client?.Me?.Gold ?? _acilisGold) - _acilisGold;
        if (g > 0) parca.Add($"+{UiKit.Sayi(g)} Gold");
        int adet = 0;
        foreach (var v in _toplanan.Values) adet += v;
        if (adet > 0) parca.Add($"{adet} eşya");
        return string.Join(", ", parca);
    }

    /// Açıkken toplanan Gold (test).
    public long ToplananGold => (Client?.Me?.Gold ?? _acilisGold) - _acilisGold;
    /// Açıkken toplanan eşya adedi (test).
    public int ToplananEsya { get { int n = 0; foreach (var v in _toplanan.Values) n += v; return n; } }

    // ------------------------------------------------------------ sunucudan gelenler

    static void Say(InventoryState inv, Dictionary<string, int> hedef)
    {
        hedef.Clear();
        if (inv == null) return;
        foreach (var it in inv.Items)
        {
            if (string.IsNullOrEmpty(it.ItemId)) continue;
            hedef.TryGetValue(it.ItemId, out int n);
            hedef[it.ItemId] = n + Math.Max(1, it.Count);
        }
    }

    readonly Dictionary<string, int> _yeniSayim = new();

    void Canta(InventoryState inv)
    {
        if (!_acik) return;
        Say(inv, _yeniSayim);
        foreach (var kv in _yeniSayim)
        {
            _sonSayim.TryGetValue(kv.Key, out int eski);
            int fark = kv.Value - eski;
            if (fark <= 0) continue;
            if (!_toplanan.ContainsKey(kv.Key)) { _toplanan[kv.Key] = 0; _toplananSira.Add(kv.Key); }
            _toplanan[kv.Key] += fark;
        }
        _sonSayim.Clear();
        foreach (var kv in _yeniSayim) _sonSayim[kv.Key] = kv.Value;
        _yaziT = 0;
    }

    void OyuncuDurumu(PlayerState p)
    {
        if (!_acik) return;
        if (p.Dead) { Kapat("öldün"); return; }
        // Can düştü (zehir gibi süreli hasar da). Can buff'ı bitince en yüksek can da düşer: o sayılmaz.
        if (_sonHp >= 0 && p.Hp < _sonHp && p.MaxHp >= _sonMaxHp) { Kapat("hasar"); return; }
        _sonHp = p.Hp;
        _sonMaxHp = p.MaxHp;
    }

    void Dovus(CombatEvent c)
    {
        uint me = Client?.MyEntityId ?? 0;
        if (me == 0 || (c.TargetId != me && c.AttackerId != me)) return;
        if (c.Kind == CombatKind.Heal || c.AttackerId == c.TargetId) return;
        _sonDovus = Simdi();
        if (_acik && c.TargetId == me) Kapat("hasar");
    }

    /// Sohbet: başkasından gelen özel mesaj ekranı kapatır. Test de çağırır.
    public void Sohbet(ChatMessage m)
    {
        if (!_acik || m.Channel != ChatChannel.ChatWhisper) return;
        string ben = Client?.World?.Character?.Name ?? "";
        if (m.FromName == ben) return;
        Kapat("özel mesaj");
    }

    void PartiDaveti(PartyInvite _) { if (_acik) Kapat("parti daveti"); }
    void TakasDaveti(TradeInvite _) { if (_acik) Kapat("takas daveti"); }
    void DuelloDurumu(DuelState d) { if (_acik && d != null && d.Active) Kapat("düello"); }
    void EtkinlikDurumu(EventStatus s) { if (_acik && s != null && s.Active) Kapat("etkinlik"); }

    /// Deneme: sahte olaylarla kapanma yollarını dener.
    public void TestHasar()
    {
        uint me = Client?.MyEntityId ?? 0;
        Dovus(new CombatEvent { AttackerId = me + 999999, TargetId = me, Kind = CombatKind.Hit });
        _sonDovus = -1000; // sahte dövüş sonraki açılışı geciktirmesin
    }
    public void TestDavet(bool parti)
    {
        if (parti) PartiDaveti(new PartyInvite());
        else TakasDaveti(new TradeInvite());
    }
}
