// Yeni oyuncuya adım adım ipuçları: yürüme, kamera, "Git", saldırı, skill, sandık, iksir. Her ipucu yalnız işe yarayacağı
// anda çıkar, gösterdiği düğmenin çevresinde bir halka atar ve oyuncu o işi yapınca kaybolur. Oyunu durdurmaz, dokunmayı
// engellemez (yalnız × düğmesi dokunuş alır). Bitenler cihazda saklanır; 6. seviyeden sonra hiç çıkmaz.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class IlkAdimlar : Control
{
    const int SonSeviye = 6;

    class Adim
    {
        public string Ad, Yazi;
        /// Gösterilme zamanı geldi mi.
        public Func<bool> Uygun;
        /// Oyuncu yaptı mı (her karede sorulur, gösterilmese de).
        public Func<bool> Yapildi;
        /// Halkanın yeri (ekran dikdörtgeni); boşsa halka yok, yazı ortada.
        public Func<Rect2?> Yer;
    }

    readonly HudScreen _hud;
    readonly List<Adim> _adimlar = new();
    readonly HashSet<string> _bitti = new();
    Adim _acik;
    PanelContainer _kutu;
    Label _yazi;
    Rect2? _yer;
    double _ara = 2;           // iki ipucu arasında nefes
    float _t, _yol, _kamera;
    Vector3 _sonYer;
    bool _skill, _iksir, _sandik;

    static GameClient Client => NetworkManager.Instance.Client;

    /// Denemeler için: gösterilen ipucunun kodu (yoksa boş).
    public string Gorunen => _acik?.Ad ?? "";

    public IlkAdimlar(HudScreen hud) => _hud = hud;
    public IlkAdimlar() { }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _kutu = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        var sb = UiTheme.Box(new Color(0.05f, 0.07f, 0.12f, 0.92f), 16);
        sb.BorderColor = HudArt.Gold;
        sb.SetBorderWidthAll(3);
        _kutu.AddThemeStyleboxOverride("panel", sb);
        AddChild(_kutu);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 14);
        _kutu.AddChild(h);
        _yazi = UiKit.Label(h, "", UiTheme.FontNormal - 2);
        _yazi.CustomMinimumSize = new Vector2(470, 0);
        _yazi.VerticalAlignment = VerticalAlignment.Center;
        var x = UiKit.Button(h, "×", () => Bitir(_acik), UiTheme.Button, UiTheme.FontNormal, 64);
        x.CustomMinimumSize = new Vector2(64, 64);
        x.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        static bool Hedefte() => PlayerCombat.Instance?.Target is { Kind: EntityKind.Monster, Dead: false };
        static bool Yakinda(float m) => PlayerCombat.Instance?.DusmanVar(m) ?? false;

        // Bekleyemeyen ikisi: açık ipucunun yerine geçer (Acele).
        Ekle("iksir", "Canın azalıyor. İksir iç!",
            () => Client.Me is { Dead: false } m && m.Hp < m.MaxHp * 0.55f && _hud.CanIksiri != null, () => _iksir, () => Alan(_hud.CanIksiri));
        Ekle("sandik", "Canavardan sandık düştü. \"Topla\"ya bas, içindekiler senin olsun.",
            () => _hud.ToplaDugmesi.Visible, () => _sandik, () => Alan(_hud.ToplaDugmesi));
        Ekle("yuru", "Yürümek için parmağını buraya koy ve gitmek istediğin yöne kaydır.",
            () => true, () => _yol > 4f, () => _hud.Joystick.DurusAlani);
        Ekle("kamera", "Etrafına bakmak için ekranın boş bir yerinde parmağını kaydır.",
            () => true, () => _kamera > 35f, () => null);
        Ekle("git", "Yolu arama: \"Git\"e bas, karakterin görevin yerine kendisi yürür.",
            () => _hud.GorevGit != null, () => OtoYuruyus.Instance is { Aktif: true }, () => Alan(_hud.GorevGit));
        Ekle("saldir", "Bir canavar seç, sonra Saldır'a bas. Karakterin üstüne yürüyüp vurmaya başlar.",
            () => Hedefte() || Yakinda(25f), () => PlayerCombat.Instance is { Attacking: true }, () => Alan(_hud.SaldirDugmesi));
        Ekle("skill", "Skill'ine de bas: normal vuruştan çok daha sert vurur.",
            () => _bitti.Contains("saldir") && !_hud.ToplaDugmesi.Visible && (Hedefte() || Yakinda(25f)) && _hud.IlkSkill != null, () => _skill, () => Alan(_hud.IlkSkill));

        Client.OnSkillUsed += SkillOldu;
        Client.OnChest += SandikOldu;
        Client.OnGameData += Basla;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationPredelete || NetworkManager.Instance == null) return;
        Client.OnSkillUsed -= SkillOldu;
        Client.OnChest -= SandikOldu;
        Client.OnGameData -= Basla;
    }

    void SkillOldu(SkillUsed _) => _skill = true;
    void SandikOldu(ChestContents c) => _sandik = true;

    void Basla(GameData _)
    {
        _yol = _kamera = 0;
        _skill = _iksir = _sandik = false;
        _sonYer = default;
        _ara = 2;
        Gizle();
    }

    void Ekle(string ad, string yazi, Func<bool> uygun, Func<bool> yapildi, Func<Rect2?> yer)
    {
        if (Settings.IpucuBitti(ad)) _bitti.Add(ad);
        _adimlar.Add(new Adim { Ad = ad, Yazi = yazi, Uygun = uygun, Yapildi = yapildi, Yer = yer });
    }

    static bool Acele(Adim a) => a.Ad is "iksir" or "sandik";

    static Rect2? Alan(Control c) => c != null && IsInstanceValid(c) && c.IsVisibleInTree() ? c.GetGlobalRect() : null;

    void Bitir(Adim a)
    {
        if (a == null) return;
        if (_bitti.Add(a.Ad)) Settings.IpucuBitir(a.Ad);
        if (a == _acik) { Gizle(); _ara = 1.2; }
    }

    void Gizle()
    {
        _acik = null;
        if (_kutu != null) _kutu.Visible = false;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_bitti.Count == _adimlar.Count) return;
        var lp = LocalPlayer.Instance;
        var me = Client.Me;
        if (lp == null || !lp.Active || me == null || me.Level >= SonSeviye || Client.InDuel) { if (_acik != null) Gizle(); return; }
        Izle(lp, me);
        foreach (var a in _adimlar)
            if (!_bitti.Contains(a.Ad) && a.Yapildi()) Bitir(a);
        // Pencere, menü ya da yükleme ekranı açıkken ve biri konuşurken bekle.
        if (WorldBuilder.YuklemeEkraniAcik || me.Dead || _hud.PencereAcik || GameUI.IsTyping || (GameUI.Instance?.ModalOpen ?? false) ||
            _hud.Konusma.Visible)
        {
            _kutu.Visible = false;
            _yer = null;
            QueueRedraw();
            return;
        }
        if (_acik != null && !_acik.Uygun()) Gizle();
        // Can azaldı ya da sandık düştü: açık ipucu bekler (bitmiş sayılmaz), sırası gelince yeniden çıkar.
        if (_acik != null && !Acele(_acik))
            foreach (var a in _adimlar)
                if (Acele(a) && !_bitti.Contains(a.Ad) && a.Uygun()) { Gizle(); _ara = 0; break; }
        if (_acik == null)
        {
            _ara -= delta;
            if (_ara > 0) return;
            foreach (var a in _adimlar)
                if (!_bitti.Contains(a.Ad) && a.Uygun()) { _acik = a; break; }
            if (_acik == null) return;
            _yazi.Text = _acik.Yazi;
            _t = 0;
            _isinde = 0;
            Ses.Cal("bildirim", -8);
        }
        _t += (float)delta;
        // "Git"le yürüyüp dövüşen oyuncu joystick'e hiç dokunmayabilir: ipucu orada takılıp sıradakileri bekletmesin.
        if (_acik.Ad is "yuru" or "kamera")
        {
            if (OtoYuruyus.Instance is { Aktif: true } || PlayerCombat.Instance is { Attacking: true }) _isinde += delta;
            if (_isinde > 10) { _isinde = 0; Bitir(_acik); return; }
        }
        _yer = _acik.Yer();
        _kutu.Visible = true;
        Yerlestir();
        QueueRedraw();
    }

    void Izle(LocalPlayer lp, PlayerState me)
    {
        var p = lp.GlobalPosition;
        // Yalnız joystick'le yürünen yol sayılır; otomatik yürüyüş ve ışınlanma sayılmaz.
        float d = new Vector2(p.X - _sonYer.X, p.Z - _sonYer.Z).Length();
        if (_sonYer != default && d < 3f && lp.MoveInput.LengthSquared() > 0.01f) _yol += d;
        _sonYer = p;
        var cam = CameraRig.Instance;
        if (cam != null) _kamera = cam.ElleCevrilen;
        // İksir içilince sunucu ayrıca haber vermez: can iksiri sayısı azaldıysa içilmiştir.
        int n = PlayerCombat.Instance?.PotionCount(true) ?? 0;
        if (_sonIksir > n && n >= 0) _iksir = true;
        _sonIksir = n;
    }

    int _sonIksir;
    double _isinde;   // açık ipucu dururken otomatik yürüyüşte ve dövüşte geçen süre

    /// Kutu, gösterdiği yerin üstünde (sığmıyorsa altında), ekranın içinde.
    void Yerlestir()
    {
        // Satır kaydıran yazı, eni verilmeden önce boyunu harf harf alt alta hesaplar: kutu ekran boyunda açılıyordu.
        if (_yazi.Size.X < 470) _yazi.Size = new Vector2(470, 0);
        _kutu.ResetSize();
        var s = _kutu.Size;
        _kutu.Modulate = new Color(1, 1, 1, s.Y > 400 ? 0 : 1);   // yerleşene kadar görünmesin
        var ekran = Size;
        Vector2 pos;
        if (_yer is Rect2 r)
        {
            r.Position -= GlobalPosition;
            pos = new Vector2(r.GetCenter().X - s.X / 2, r.Position.Y - s.Y - 46);
            if (pos.Y < 10) pos.Y = r.End.Y + 46;
            // Joystick dairesi: üstünde görev kutusu var, yazı sağında dursun.
            if (r.Size.Y > 200 && r.GetCenter().X < ekran.X * 0.4f) pos = new Vector2(r.End.X + 60, r.GetCenter().Y - s.Y / 2);
            // Sağ alttaki savaş düğmeleri: yazı komşu düğmeleri örtmesin, hepsinin solunda dursun.
            else if (r.GetCenter().X > ekran.X * 0.6f && r.GetCenter().Y > ekran.Y * 0.5f)
                pos = new Vector2(Mathf.Min(r.Position.X - 50, ekran.X * 0.755f) - s.X, r.GetCenter().Y - s.Y / 2);
        }
        else pos = new Vector2((ekran.X - s.X) / 2, ekran.Y * 0.66f - s.Y / 2);
        // Yazı ilk karede henüz yerleşmemiş olabilir (kutu ekrandan büyük görünür).
        pos.X = Mathf.Clamp(pos.X, 12, Mathf.Max(12, ekran.X - s.X - 12));
        pos.Y = Mathf.Clamp(pos.Y, 12, Mathf.Max(12, ekran.Y - s.Y - 60));
        _kutu.Position = pos;
    }

    public override void _Draw()
    {
        if (_acik == null || !_kutu.Visible) return;
        if (_yer is Rect2 r)
        {
            // Düğmenin çevresinde genişleyip sönen iki halka.
            var c = r.GetCenter() - GlobalPosition;
            float yari = Mathf.Max(r.Size.X, r.Size.Y) / 2 + 8;
            for (int i = 0; i < 2; i++)
            {
                float f = Mathf.PosMod(_t * 0.8f + i * 0.5f, 1f);
                DrawArc(c, yari + f * 34f, 0, Mathf.Tau, 48, new Color(HudArt.Gold, 0.95f * (1 - f)), 6, true);
            }
        }
        else if (_acik.Ad == "kamera")
        {
            // Sağa sola kayan parmak izi.
            var c = new Vector2(Size.X / 2 + Mathf.Sin(_t * 2.4f) * 150, Size.Y * 0.47f);
            DrawLine(new Vector2(Size.X / 2 - 150, c.Y), new Vector2(Size.X / 2 + 150, c.Y), new Color(1, 1, 1, 0.25f), 6, true);
            DrawCircle(c, 40, new Color(1, 1, 1, 0.45f));
            DrawArc(c, 40, 0, Mathf.Tau, 40, new Color(HudArt.Gold, 0.9f), 5, true);
        }
    }
}
