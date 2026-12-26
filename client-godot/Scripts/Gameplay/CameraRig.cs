// Üçüncü şahıs kamera: hedefin etrafında döner (yaw), eğimi ve uzaklığı değişir.
// Telefonda: ekranın boş yerinde sürükle = döndür, iki parmakla sıkıştır = yakınlaş (bkz. HudTouch).
// Bilgisayarda: fareyle boş yerde sürükle = döndür, tekerlek = yakınlaş.

using Godot;

public partial class CameraRig : Camera3D
{
    public static CameraRig Instance { get; private set; }

    public Node3D Target;
    public float LookHeight = 1.5f;
    /// Varsayılan duruş (Yavuz 22.12.2026): karakterin arkasında, alçakta. Ayarlar → Kamera'dan eski yüksek bakışa dönülür.
    public const float ArkaUzaklik = 5.5f, ArkaEgim = 12f, YuksekUzaklik = 12f, YuksekEgim = 45f;
    /// En uzak 13 m (Yavuz 26.12.2026: 28 m'nin en az yarısına insin; karakter küçülüyor, haritanın öbür ucu görünüyordu).
    public float Distance = ArkaUzaklik, MinDistance = 3.5f, MaxDistance = 13f;
    /// Yukarıdan bakış açısı (derece).
    public float Pitch = ArkaEgim, MinPitch = 4f, MaxPitch = 70f;
    /// Kameranın hedefe göre konumu (derece). 0 = hedefin +Z tarafında.
    public float Yaw;
    public float Smooth = 10f;

    public override void _EnterTree()
    {
        Instance = this;
        Far = 1200f;   // haritanın öbür ucundaki dağ da görünür (uzak zemin sade: Terrain.cs, zemin_uzak.gdshader); süslerin kendi mesafesi çok daha kısa
        Fov = 60f;
        Current = true;
        Durus(Settings.KameraYuksek);
    }

    /// Ayarlardaki kamera seçimi: uzaklık ve eğimi o duruşa getirir (oyuncu sonra yine sürükleyip yakınlaştırabilir).
    public void Durus(bool yuksek)
    {
        Distance = yuksek ? YuksekUzaklik : ArkaUzaklik;
        Pitch = yuksek ? YuksekEgim : ArkaEgim;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        RenderingServer.GlobalShaderParameterSet("stil_oyuncu", Vector4.Zero);
    }

    public override void _Ready()
    {
        Position = new Vector3(500, 12, 512);
        LookAt(new Vector3(500, 1.5f, 500));
    }

    public void Orbit(float deltaYaw, float deltaPitch = 0f)
    {
        InisAtla();
        _elle = Time.GetTicksMsec();
        ElleCevrilen += Mathf.Abs(deltaYaw);
        Yaw = Mathf.PosMod(Yaw + deltaYaw, 360f);
        Pitch = Mathf.Clamp(Pitch + deltaPitch, MinPitch, MaxPitch);
    }

    /// Oyuncunun kamerayı toplam kaç derece çevirdiği (ilk adım ipuçları).
    public float ElleCevrilen { get; private set; }

    ulong _elle;   // oyuncunun kamerayı en son çevirdiği an

    /// Otomatik yürüyüşte kamera yavaşça karakterin arkasına geçer (oyuncu son 3 saniyede çevirmediyse).
    public void ArkayaDon(float targetYawRad, float dt)
    {
        if (_elle != 0 && Time.GetTicksMsec() - _elle < 3000) return;
        float hedef = targetYawRad + Mathf.Pi, simdi = Mathf.DegToRad(Yaw);
        Yaw = Mathf.PosMod(Mathf.RadToDeg(Mathf.LerpAngle(simdi, hedef, 1f - Mathf.Exp(-1.6f * dt))), 360f);
    }

    public void Zoom(float delta) => Distance = Mathf.Clamp(Distance + delta, MinDistance, MaxDistance);

    /// Karakterin arkasına geç ve yumuşatmadan yerleş (oyuna ilk giriş).
    public void SnapBehind(float targetYawRad)
    {
        Yaw = Mathf.PosMod(Mathf.RadToDeg(targetYawRad) + 180f, 360f);
        if (Target == null) return;
        Position = _yer = Goal(out var look);
        LookAt(look);
    }

    // ------------------------------------------------------------ giriş inişi

    // Oyuna girince ve başka haritaya geçince kamera gökten süzülüp karakterin arkasına iner. Oyun beklemez: oyuncu yürür,
    // kamerayı çevirir ya da dövüşürse iniş çabucak biter. Yalnız yükleme ekranı açılıp kapandıysa oynar.
    enum InisHali { Yok, Bekler, Yuklenir, Iner }
    InisHali _inis;
    bool _inisSehir;
    float _inisT, _inisSure, _inisBekle;
    /// Denemelerde kapalı (kamera hemen yerinde olsun); --inis ile açılır.
    static readonly bool InisAcik = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--oto-test") < 0 || System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--inis") >= 0;

    /// Yükleme ekranı kapanınca kamera bu kadar saniyede gökten insin.
    public void Inis(float saniye)
    {
        if (!InisAcik) return;
        _inis = InisHali.Bekler;
        _inisT = 0;
        _inisBekle = 1f;
        _inisSure = saniye;
    }

    public bool Iniyor => _inis is InisHali.Yuklenir or InisHali.Iner;

    /// Oyuncu bir şey yaptı: kalan yol üçte bir saniyede biter.
    public void InisAtla()
    {
        if (_inis != InisHali.Iner || _inisSure <= 0.35f) return;
        _inisSure = Mathf.Max(0.35f, _inisSure * 0.2f);
    }

    /// Üstü açık, dağların arasına sıkışmamış haritalar (zindan, kule, Jungle ve kalede oynamaz; Savaş Ovası'nda da: PvP'de görüş gecikmesin).
    static bool InisHaritasi(Vector3 p) => GameDB.MapAt(p.X, p.Z)?.Id is 1 or 2 or 3 or 4 or 6;

    /// 1: gökte, 0: yerinde. Yolu ve bitişi ilerletir.
    float InisPayi(float dt)
    {
        switch (_inis)
        {
            case InisHali.Yok: return 0f;
            case InisHali.Bekler:
                if (WorldBuilder.YuklemeEkraniAcik) _inis = InisHali.Yuklenir;
                else if ((_inisBekle -= dt) <= 0) _inis = InisHali.Yok;
                return 0f;
            case InisHali.Yuklenir:
                if (!InisHaritasi(Target.GlobalPosition)) { _inis = InisHali.Yok; return 0f; }
                var h = GameDB.MapAt(Target.GlobalPosition.X, Target.GlobalPosition.Z)?.Id ?? 0;
                _inisSehir = SehirSusleri.Icinde(h, Target.GlobalPosition.X, Target.GlobalPosition.Z);
                if (!WorldBuilder.YuklemeEkraniAcik)
                {
                    _inis = InisHali.Iner;
                    if (!_inisSehir) _inisSure = Mathf.Min(_inisSure, 1.4f);
                }
                return 1f;   // ekranın arkasında gökte bekler: ilk karede görünecek her şey hazır olur
        }
        if (Target is LocalPlayer ben && (ben.MoveInput.LengthSquared() > 0.01f || ben.ElleYuruyor)) InisAtla();
        _inisT += Mathf.Min(dt, 0.05f) / _inisSure;   // takılan karede yol atlamaz
        if (_inisT >= 1f) { _inis = InisHali.Yok; return 0f; }
        float u = 1f - _inisT;
        return u * u * u * (u * (6f * u - 15f) + 10f);
    }

    Vector3 _yer;            // yumuşatılmış yer, vuruş tepkisi eklenmeden
    Vector3 _tepki, _tepkiHiz;
    const float EngelPayi = 0.35f, EnYakin = 1.4f;
    float _yakin = 1f;       // engel yüzünden yaklaşma: 1 = tam uzaklık

    /// Vuruş tepkisi: kamera darbenin yönünde çok hafif itilir ve yay gibi döner. guc 0..1.
    public void Tepki(Vector3 yon, float guc)
    {
        yon.Y = 0;
        if (yon.LengthSquared() < 1e-6f) return;
        var h = yon.Normalized() * (1.6f * guc) + Vector3.Down * (0.6f * guc);
        if (h.LengthSquared() > _tepkiHiz.LengthSquared()) _tepkiHiz = h;   // üst üste vuruşlar birikmesin
    }

    float _sars, _sarsT;

    /// Ağır darbe (Yer Sarsıntısı, Meteor): kamera dikeyde kısa süre titrer, 0,35 sn'de durulur. guc 0..1,2.
    public void Sars(float guc)
    {
        if (guc * 0.12f <= _sars) return;
        _sars = guc * 0.12f;
        _sarsT = 0f;
    }

    Vector3 Goal(out Vector3 look)
    {
        look = Target.GlobalPosition + Vector3.Up * LookHeight;
        if (Target is LocalPlayer ben && ben.View != null) look += ben.View.AtilmaKaymasi;   // atılmada görünen gövdeyle kayar
        var rot = Basis.FromEuler(new Vector3(Mathf.DegToRad(-Pitch), Mathf.DegToRad(Yaw), 0));
        var p = look + rot * new Vector3(0, 0, Distance);
        // Tepeye/yamaca gömülmesin.
        float gy = WorldBuilder.GroundHeight(p.X, p.Z) + 1.2f;
        if (p.Y < gy) p.Y = gy;
        return p;
    }

    public override void _Process(double delta)
    {
        if (Target == null || !Target.Visible) return;
        var goal = Goal(out var look);
        float dt = (float)delta;
        if (_yer.DistanceSquaredTo(goal) > 50f * 50f) _yer = goal;
        else _yer = _yer.Lerp(goal, 1f - Mathf.Exp(-Smooth * dt));
        // Araya kütük, kaya girerse karaktere yaklaş (çabuk), yol açılınca yavaşça geri çekil.
        float boy = look.DistanceTo(_yer), acik = KameraEngel.Uzaklik(look, _yer);
        float oran = acik >= boy ? 1f : Mathf.Max(acik - EngelPayi, EnYakin) / Mathf.Max(boy, 0.01f);
        _yakin = Mathf.Lerp(_yakin, Mathf.Min(oran, 1f), 1f - Mathf.Exp(-(oran < _yakin ? 18f : 3f) * dt));
        // Kritik sönümlü yay (kesin çözüm: düşük FPS'te de kararlı).
        const float W = 16f;
        var b = _tepkiHiz + _tepki * W;
        float e = Mathf.Exp(-W * dt);
        _tepkiHiz = (_tepkiHiz - b * (W * dt)) * e;
        _tepki = (_tepki + b * dt) * e;
        var titre = Vector3.Zero;
        if (_sars > 0.002f)
        {
            _sarsT += dt;
            _sars *= Mathf.Exp(-9f * dt);
            titre = new Vector3(Mathf.Sin(_sarsT * 47f) * 0.4f, Mathf.Cos(_sarsT * 61f), 0) * _sars;
        }
        else _sars = 0f;
        var yer = look.Lerp(_yer, _yakin) + _tepki + titre;
        float inis = InisPayi(dt);
        if (inis > 0f)
        {
            // Yandan ve yukarıdan döne döne: uzaklık, eğim ve dönüş aynı payla sıfırlanır.
            // Şehrin dışında ağaçların tacına girmesin: kısa ve alçak bir yaklaşma.
            var (uzak, egim, don, pay) = _inisSehir ? (52f, 34f, 75f, 9f) : (15f, 20f, 18f, 2f);
            var rot = Basis.FromEuler(new Vector3(-Mathf.DegToRad(Mathf.Lerp(Pitch, Mathf.Max(egim, Pitch), inis)), Mathf.DegToRad(Yaw + don * inis), 0));
            var gok = look + rot * new Vector3(0, 0, Mathf.Lerp(Distance, Mathf.Max(uzak, Distance), inis));
            gok.Y = Mathf.Max(gok.Y, WorldBuilder.GroundHeight(gok.X, gok.Z) + Mathf.Lerp(1.2f, pay, inis));
            yer = yer.Lerp(gok, Mathf.Min(1f, inis * 12f));
        }
        Position = yer;
        LookAt(look + _tepki * 0.6f + titre * 0.4f);
        // Aradaki kart ağaçlar seyrelir (Stil/toon_kart.gdshader).
        RenderingServer.GlobalShaderParameterSet("stil_oyuncu", new Vector4(look.X, look.Y, look.Z, 1f));
    }
}
