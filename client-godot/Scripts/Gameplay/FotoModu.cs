// Oyun içi fotoğraf modu (Menü → Fotoğraf, bilgisayarda F10). Tanıtım ve mağaza görselleri için:
//   - Arayüz gizlenir; isim etiketleri ve hasar yazıları da gizlenir ("Adlar" düğmesiyle geri açılır).
//   - Kamera serbest: oyun kamerasının o anki yerinden başlar, yerin 0,3 m üstüne kadar iner (alçak açı),
//     karakterden en çok 40 m uzaklaşır. Oyun kamerası (CameraRig) değişmez, ayrı bir Camera3D kullanılır.
//     Bilgisayarda: WASD hareket, Q/E alçal/yüksel, Shift hızlı, fareyle sürükle bak, tekerlek görüş açısı (FOV).
//     Telefonda: tek parmak bak, iki parmak kaydır (sağa/sola, yukarı/aşağı), sıkıştır ileri/geri.
//   - Kayıtlı ayara dokunmadan en yüksek kaliteye geçer (GraphicsQuality.Apply(Yüksek) + 4x MSAA); çıkınca eski kademe.
//   - Deklanşör (ya da F12) ekranın 2 katı çözünürlükte PNG kaydeder (Android'de uzun kenar en çok 4096):
//     bilgisayarda Resimler/Diyarlar, Android'de Pictures/Diyarlar; yazılamazsa uygulamanın kendi klasörü.
// Oyun kuralı değişmez, sunucuya bir şey gitmez: karakter yerinde durur ama oyundadır. PvP haritasında ve son 10 sn'de
// dövüşteyse açılmaz; fotoğraf modundayken hasar alınca kapanır.
// Deneme: --oto-test --foto (DevAutomation → FotoTest).

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class FotoModu : CanvasLayer
{
    public static FotoModu Instance { get; private set; }
    public static bool Acik => Instance != null && Instance._acik;

    const float EnFazlaUzaklik = 40f;
    const float YerPayi = 0.3f;
    const float Hiz = 6f, HizliCarpan = 3f;
    const float DovusBekle = 10f;
    const float EnAzFov = 20f, EnFazlaFov = 90f;

    Camera3D _cam;
    bool _acik, _adlarGizli = true, _cekiyor;
    float _yaw, _pitch;
    double _sonDovus = -1000;
    double _adTara;
    readonly List<Node3D> _gizlenen = new();

    Control _kok;
    Label _bilgi, _not;
    Button _adlarBtn, _cekBtn, _cikBtn;
    ColorRect _flas;
    double _notBitis;

    readonly Dictionary<int, Vector2> _dokunus = new();
    float _sonAralik;
    Vector2 _sonOrta;

    /// Son kaydedilen fotoğrafın yolu (test).
    public string SonDosya { get; private set; }

    public Camera3D Kamera => _cam;

    /// Kameranın şu anki yönünü serbest kameranın açılarına al (test kamerayı elle çevirince).
    public void BakisiAl()
    {
        var e = _cam.GlobalBasis.GetEuler();
        _pitch = e.X;
        _yaw = e.Y;
    }

    public override void _EnterTree()
    {
        Instance = this;
        Layer = 30;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (WorldView.Instance != null) WorldView.Instance.OnCombat -= Dovus;
    }

    public override void _Ready()
    {
        _cam = new Camera3D { Name = "FotoKamera", Current = false, Near = 0.05f, Far = 600f };
        // CanvasLayer 2D'dir; kamera dünyada (3D) durmalı: köke değil bu düğümün altına, ama Node3D olarak eklenir.
        AddChild(_cam);
        Build();
        Visible = false;
        if (WorldView.Instance != null) WorldView.Instance.OnCombat += Dovus;
    }

    // ------------------------------------------------------------ arayüz

    void Build()
    {
        _kok = new Control { Name = "Kok", Theme = UiTheme.Build(), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_kok);
        UiKit.Fill(_kok);

        var bar = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        bar.AddThemeConstantOverride("separation", 16);
        _kok.AddChild(bar);
        UiKit.Corner(bar, 1f, 1f, new Vector2(30, 30), new Vector2(900, 110));
        _adlarBtn = UiKit.Button(bar, "", () => { _adlarGizli = !_adlarGizli; AdlariUygula(); }, UiTheme.Dark, UiTheme.FontNormal, 100);
        _adlarBtn.CustomMinimumSize = new Vector2(260, 100);
        _cekBtn = UiKit.Button(bar, "Çek", () => _ = Cek(), UiTheme.AccentDark, UiTheme.FontLarge, 100);
        _cekBtn.CustomMinimumSize = new Vector2(240, 100);
        _cikBtn = UiKit.Button(bar, "Çık", Kapat, UiTheme.Danger, UiTheme.FontNormal, 100);
        _cikBtn.CustomMinimumSize = new Vector2(180, 100);

        _bilgi = UiKit.Label(_kok, "", UiTheme.FontSmall, new Color(1, 1, 1, 0.85f));
        _bilgi.AddThemeConstantOverride("outline_size", 8);
        _bilgi.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        UiKit.Corner(_bilgi, 0f, 0f, new Vector2(40, 30), new Vector2(1400, 60));

        _not = UiKit.Label(_kok, "", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        _not.AddThemeConstantOverride("outline_size", 10);
        _not.AddThemeColorOverride("font_outline_color", Colors.Black);
        UiKit.Corner(_not, 0.5f, 0f, new Vector2(0, 110), new Vector2(1600, 80));
        _not.Visible = false;

        _flas = UiKit.Fill(new ColorRect { Color = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
        _kok.AddChild(_flas);
    }

    void Not(string text, double sn = 3)
    {
        _not.Text = text;
        _not.Visible = true;
        _notBitis = Time.GetTicksMsec() / 1000.0 + sn;
    }

    // ------------------------------------------------------------ aç / kapat

    /// Fotoğraf modunu açar. Açılamazsa nedenini oyuncuya söyler ve false döner.
    public bool Ac()
    {
        if (_acik) return true;
        var ui = GameUI.Instance;
        var me = LocalPlayer.Instance;
        var rig = CameraRig.Instance;
        if (ui == null || !ui.InGame || me == null || !me.Active || rig == null) return false;
        if (Irk.PvpHaritasi(me.GlobalPosition))
        {
            ui.Toast("Fotoğraf modu PvP haritasında açılmaz");
            return false;
        }
        double gecen = Simdi() - _sonDovus;
        if (gecen < DovusBekle)
        {
            ui.Toast($"Dövüşten sonra {Mathf.CeilToInt(DovusBekle - gecen)} sn bekle");
            return false;
        }
        if (GrafikIzleyici.Instance?.OlcumAktif == true)
        {
            ui.Toast("Grafik ölçümü bitince açılabilir");
            return false;
        }

        _cam.GlobalTransform = rig.GlobalTransform;
        _cam.Fov = rig.Fov;
        var e = _cam.GlobalBasis.GetEuler();
        _pitch = e.X;
        _yaw = e.Y;
        _cam.MakeCurrent();
        _acik = true;
        Visible = true;
        ui.Visible = false;
        _dokunus.Clear();

        // En yüksek kalite, ayar dosyasına yazmadan.
        GraphicsQuality.Apply(GraphicsQuality.Level.Yuksek, termal: false);   // ısınma sınırı fotoğrafta yok
        GetTree().Root.Msaa3D = Viewport.Msaa.Msaa4X;

        _adlarGizli = true;
        AdlariUygula();
        _bilgi.Text = OS.HasFeature("mobile")
            ? "Tek parmak: bak · İki parmak: kaydır · Sıkıştır: ileri/geri"
            : "WASD: hareket · Q/E: alçal/yüksel · Shift: hızlı · Sürükle: bak · Tekerlek: görüş açısı · F12: çek · Esc: çık";
        GD.Print("[Foto] açıldı");
        return true;
    }

    public void Kapat()
    {
        if (!_acik) return;
        _acik = false;
        Visible = false;
        _dokunus.Clear();
        _cam.Current = false;
        CameraRig.Instance?.MakeCurrent();
        if (GameUI.Instance != null) GameUI.Instance.Visible = true;
        GraphicsQuality.Apply();   // kayıtlı kademe (MSAA dahil)
        AdlariGoster();
        GD.Print("[Foto] kapandı");
    }

    public override void _Notification(int what)
    {
        // Parmak basılıyken arka plana geçildi: kalktığı bildirilmeyebilir, tek parmak iki parmak sayılmasın.
        if (what == NotificationApplicationPaused || what == NotificationApplicationFocusOut) _dokunus.Clear();
    }

    static double Simdi() => Time.GetTicksMsec() / 1000.0;

    /// Dövüş: kendimiz vurduk ya da vurulduk.
    void Dovus(CombatEvent c)
    {
        uint me = NetworkManager.Instance?.Client?.MyEntityId ?? 0;
        if (me == 0 || (c.TargetId != me && c.AttackerId != me)) return;
        if (c.Kind == CombatKind.Heal || c.AttackerId == c.TargetId) return;
        _sonDovus = Simdi();
        if (_acik && c.TargetId == me)
        {
            Kapat();
            GameUI.Instance?.Toast("Saldırıya uğradın: fotoğraf modu kapandı");
        }
    }

    // ------------------------------------------------------------ isim etiketleri

    void AdlariUygula()
    {
        _adlarBtn.Text = _adlarGizli ? "Adlar: Gizli" : "Adlar: Açık";
        if (_adlarGizli) AdlariGizle();
        else AdlariGoster();
    }

    void AdlariGizle()
    {
        if (WorldView.Instance != null) Gizle(WorldView.Instance, 0);
        if (LocalPlayer.Instance != null) Gizle(LocalPlayer.Instance, 0);
    }

    void Gizle(Node n, int derinlik)
    {
        foreach (var c in n.GetChildren())
        {
            if (c is NameTag or FloatingText)
            {
                var g = (Node3D)c;
                if (g.Visible)
                {
                    g.Visible = false;
                    _gizlenen.Add(g);
                }
            }
            else if (derinlik < 2) Gizle(c, derinlik + 1);
        }
    }

    void AdlariGoster()
    {
        foreach (var g in _gizlenen)
            if (IsInstanceValid(g) && g is not FloatingText { Idle: true }) g.Visible = true; // havuzdaki yazı gizli kalsın
        _gizlenen.Clear();
    }

    // ------------------------------------------------------------ kamera

    public override void _Process(double delta)
    {
        if (_not.Visible && Simdi() > _notBitis) _not.Visible = false;
        if (_flas.Color.A > 0) _flas.Color = new Color(1, 1, 1, Mathf.Max(0, _flas.Color.A - (float)delta * 3f));
        if (!_acik) return;
        var ui = GameUI.Instance;
        var me = LocalPlayer.Instance;
        if (ui == null || !ui.InGame || me == null || !me.Active)
        {
            Kapat();
            return;
        }
        // Görünür olan yeni varlıkların adları da gizlensin.
        _adTara -= delta;
        if (_adlarGizli && _adTara <= 0)
        {
            _adTara = 0.25;
            AdlariGizle();
        }

        if (!_cekiyor && !GameUI.IsTyping)
        {
            var yon = Vector3.Zero;
            if (Tus(Key.W)) yon.Z -= 1;
            if (Tus(Key.S)) yon.Z += 1;
            if (Tus(Key.A)) yon.X -= 1;
            if (Tus(Key.D)) yon.X += 1;
            float dikey = (Tus(Key.E) ? 1 : 0) - (Tus(Key.Q) ? 1 : 0);
            float hiz = Hiz * (Tus(Key.Shift) ? HizliCarpan : 1f) * (float)delta;
            if (yon != Vector3.Zero) Tasi(_cam.GlobalBasis * yon.Normalized() * hiz);
            if (dikey != 0) Tasi(Vector3.Up * dikey * hiz);
        }
        _cam.Rotation = new Vector3(_pitch, _yaw, 0);
        Sinirla();
    }

    static bool Tus(Key k) => Input.IsPhysicalKeyPressed(k);

    void Tasi(Vector3 d) => _cam.GlobalPosition += d;

    /// Karakterden en çok 40 m, yerin en az 0,3 m üstü.
    void Sinirla()
    {
        var me = LocalPlayer.Instance;
        var p = _cam.GlobalPosition;
        if (me != null)
        {
            var merkez = me.GlobalPosition + Vector3.Up * 1.5f;
            var v = p - merkez;
            if (v.Length() > EnFazlaUzaklik) p = merkez + v.Normalized() * EnFazlaUzaklik;
        }
        float yer = WorldBuilder.GroundHeight(p.X, p.Z) + YerPayi;
        if (p.Y < yer) p.Y = yer;
        _cam.GlobalPosition = p;
    }

    void Bak(Vector2 piksel)
    {
        var boy = GetViewport().GetVisibleRect().Size;
        _yaw -= Mathf.DegToRad(piksel.X / boy.X * 180f);
        _pitch = Mathf.Clamp(_pitch - Mathf.DegToRad(piksel.Y / boy.Y * 100f), Mathf.DegToRad(-85f), Mathf.DegToRad(85f));
    }

    bool DugmeUstunde(Vector2 p)
    {
        foreach (var b in new Control[] { _adlarBtn, _cekBtn, _cikBtn })
            if (b.GetGlobalRect().HasPoint(p)) return true;
        return false;
    }

    public override void _Input(InputEvent e)
    {
        if (!_acik) return;
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            switch (k.Keycode)
            {
                case Key.Escape: case Key.F10: Kapat(); break;
                case Key.F12: _ = Cek(); break;
                case Key.H: _adlarGizli = !_adlarGizli; AdlariUygula(); break;
                default: return;   // WASD/QE _Process'te okunur; oyunun kısayolları HudScreen'de kapalı
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_cekiyor) return;
        var vp = GetViewport();
        if (e is InputEventScreenTouch t)
        {
            if (t.Pressed)
            {
                if (DugmeUstunde(t.Position)) return;
                _dokunus[t.Index] = t.Position;
            }
            else _dokunus.Remove(t.Index);
            if (_dokunus.Count == 2) IkiParmak(out _sonAralik, out _sonOrta);
            vp.SetInputAsHandled();
        }
        else if (e is InputEventScreenDrag d)
        {
            if (!_dokunus.ContainsKey(d.Index)) return;
            _dokunus[d.Index] = d.Position;
            if (_dokunus.Count == 1) Bak(d.Relative);
            else if (_dokunus.Count == 2)
            {
                IkiParmak(out float aralik, out var orta);
                float olcek = 20f / vp.GetVisibleRect().Size.Y;
                // Sıkıştır/aç: ileri/geri; iki parmağın birlikte kayması: sağa/sola, yukarı/aşağı.
                Tasi(-_cam.GlobalBasis.Z * (aralik - _sonAralik) * olcek);
                var kay = orta - _sonOrta;
                Tasi((-_cam.GlobalBasis.X * kay.X + _cam.GlobalBasis.Y * kay.Y) * olcek);
                _sonAralik = aralik;
                _sonOrta = orta;
            }
            vp.SetInputAsHandled();
        }
        else if (e is InputEventMouseButton mb && mb.Pressed &&
                 (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
        {
            _cam.Fov = Mathf.Clamp(_cam.Fov + (mb.ButtonIndex == MouseButton.WheelUp ? -3f : 3f), EnAzFov, EnFazlaFov);
            vp.SetInputAsHandled();
        }
    }

    void IkiParmak(out float aralik, out Vector2 orta)
    {
        var e = _dokunus.Values.GetEnumerator();
        e.MoveNext(); var a = e.Current;
        e.MoveNext(); var b = e.Current;
        aralik = a.DistanceTo(b);
        orta = (a + b) / 2f;
    }

    // ------------------------------------------------------------ çekim

    /// Ekranın 2 katı çözünürlükte çizip PNG kaydeder. yol verilirse oraya (test). Kaydedilen yolu döner.
    public async Task<string> Cek(string yol = null)
    {
        if (!_acik || _cekiyor) return null;
        _cekiyor = true;
        try
        {
            var pencere = DisplayServer.WindowGetSize();
            var boy = new Vector2I(pencere.X * 2, pencere.Y * 2);
            int enFazla = OS.GetName() == "Android" ? 4096 : 7680;
            if (Mathf.Max(boy.X, boy.Y) > enFazla)
            {
                float k = (float)enFazla / Mathf.Max(boy.X, boy.Y);
                boy = new Vector2I((int)(boy.X * k), (int)(boy.Y * k));
            }
            var sv = new SubViewport
            {
                Name = "FotoCizim",
                Size = boy,
                Msaa3D = Viewport.Msaa.Msaa4X,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                World3D = GetViewport().FindWorld3D(),
            };
            GraphicsQuality.OlcekUygula(sv, 1f);   // tam çözünürlük; ölçek/mod kuralı oyunla aynı
            var c = new Camera3D { Fov = _cam.Fov, Near = _cam.Near, Far = _cam.Far };
            sv.AddChild(c);
            AddChild(sv);
            c.GlobalTransform = _cam.GlobalTransform;
            c.MakeCurrent();
            EkranYazilari.Kopyala(sv);   // adlar ekranda 2B çizilir (EkranYazisi.cs)
            // Birkaç kare bekle: gölge ve MSAA otursun.
            for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var img = sv.GetTexture().GetImage();
            sv.QueueFree();
            if (img == null || img.IsEmpty())
            {
                Not("Fotoğraf çekilemedi");
                return null;
            }
            yol ??= YeniDosya();
            var err = img.SavePng(yol);
            if (err != Error.Ok)
            {
                // Paylaşılan klasöre yazılamadı (izin): uygulamanın kendi klasörü.
                var yedek = KendiKlasoru() + "/" + System.IO.Path.GetFileName(yol);
                err = img.SavePng(yedek);
                yol = yedek;
            }
            if (err != Error.Ok)
            {
                Not("Fotoğraf kaydedilemedi: " + err);
                return null;
            }
            SonDosya = yol;
            _flas.Color = new Color(1, 1, 1, 0.8f);
            Not($"Kaydedildi ({boy.X}×{boy.Y}): {yol}", 5);
            GD.Print($"[Foto] {boy.X}x{boy.Y} → {yol}");
            return yol;
        }
        finally
        {
            _cekiyor = false;
        }
    }

    static string YeniDosya()
    {
        string ad = "Diyarlar_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
        string kok = OS.GetSystemDir(OS.SystemDir.Pictures);
        if (!string.IsNullOrEmpty(kok))
        {
            string klasor = kok + "/Diyarlar";
            if (DirAccess.MakeDirRecursiveAbsolute(klasor) is Error.Ok or Error.AlreadyExists) return klasor + "/" + ad;
        }
        return KendiKlasoru() + "/" + ad;
    }

    static string KendiKlasoru()
    {
        string k = ProjectSettings.GlobalizePath("user://fotograflar");
        DirAccess.MakeDirRecursiveAbsolute(k);
        return k;
    }
}
