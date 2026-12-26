// Ekran joystick'i (sol alt). "Yüzen" tipte: parmağın değdiği yerde belirir, sürükleyince karakter yürür.
// Yerini, boyunu ve sabit durup durmayacağını oyuncu seçer (EkranDuzeni.cs).
// Dokunmaları HudTouch yönlendirir (çoklu dokunma: bir parmak joystick'te, diğeri kamerada olabilir).
// Değeri her karede LocalPlayer.MoveInput'a yazar.

using Godot;

public partial class VirtualJoystick : Control
{
    /// Tutamağın merkezden en fazla uzaklaşacağı mesafe (arayüz birimi).
    public float Radius => 120f * Boy;
    /// Oyuncunun seçtiği boy ve duruş yerinin varsayılandan kayması (Ayarlar → Ekran düzeni).
    public float Boy = 1f;
    Vector2 _kayma;
    /// Bu orandan az itmeler yok sayılır.
    public float DeadZone = 0.12f;

    public Vector2 Value { get; private set; }
    public int TouchIndex { get; private set; } = -1;
    public bool Engaged => TouchIndex >= 0;

    Vector2 _base, _handle;

    /// Duruş yerinin ekranın altından uzaklığı (altında sohbet varsa onun üstü).
    public float RestBottom = 130f;

    Vector2 RestPos
    {
        get
        {
            float r = Radius + 30;
            var p = new Vector2(270, Size.Y - 120 - RestBottom) + _kayma;
            return new Vector2(Mathf.Clamp(p.X, r, Mathf.Max(r, Size.X - r)), Mathf.Clamp(p.Y, r, Mathf.Max(r, Size.Y - r)));
        }
    }

    /// Duruş yeri ekranın sağında mı (solak düzeni)?
    public bool Sagda => RestPos.X > Size.X / 2;

    /// Duruş yeri, kendi koordinatında.
    public Rect2 DurusYeri => new(RestPos - Vector2.One * (Radius + 30), Vector2.One * (Radius + 30) * 2);

    /// Duruş yerinin merkezini taşır.
    public void Tasi(Vector2 merkez)
    {
        _kayma += merkez - RestPos;
        _kayma = RestPos - new Vector2(270, Size.Y - 120 - RestBottom);   // ekranın kenarında kalan kısım birikmesin
        Reset();
    }

    public void Kaydet() { Settings.SetDuzen("joystick", _kayma, Boy); Reset(); }
    public void Sifirla() { (_kayma, Boy) = (Vector2.Zero, 1); Kaydet(); }
    /// Boy ya da sabitlik değişince.
    public void Uygula() => Reset();

    /// Joystick'in duruş yeri, ekran koordinatında (ilk adım ipuçları gösterir).
    public Rect2 DurusAlani => new(GlobalPosition + DurusYeri.Position, DurusYeri.Size);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        (_kayma, Boy) = Settings.Duzen("joystick");
        Reset();
    }

    /// Nokta, ekranda çizili joystick dairesinin üstünde mi?
    public bool Ustunde(Vector2 local) => local.DistanceTo(_base) <= Radius + 30;

    public void Begin(int index, Vector2 local)
    {
        if (Engaged) return; // ikinci parmak joystick'i ele geçirmesin
        TouchIndex = index;
        // Sabit joystick yerinden oynamaz: itme, dairenin ortasından ölçülür.
        _base = Settings.JoystickSabit ? RestPos : local;
        Move(local);
    }

    public void Move(Vector2 local)
    {
        var v = ((local - _base) / Radius).LimitLength(1f);
        _handle = v * Radius;
        float m = v.Length();
        // Ölü bölgeden sonrasını 0..1'e yay: küçük titremeler yürütmesin. Ekranda Y aşağı; oyunda ileri = yukarı.
        var dir = m < DeadZone ? Vector2.Zero : v.Normalized() * ((m - DeadZone) / (1f - DeadZone));
        Value = new Vector2(dir.X, -dir.Y);
        QueueRedraw();
    }

    public void Reset()
    {
        TouchIndex = -1;
        Value = Vector2.Zero;
        _base = RestPos;
        _handle = Vector2.Zero;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && !Engaged) Reset();
        if (what == NotificationVisibilityChanged && !IsVisibleInTree()) Release();
        // Uygulama arka plana atılınca parmak "kalkmış" sayılsın; karakter kendi kendine yürümesin.
        if (what == NotificationApplicationPaused || what == NotificationApplicationFocusOut) Release();
    }

    public void Release()
    {
        Reset();
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.MoveInput = Vector2.Zero;
    }

    public override void _Process(double delta)
    {
        if (LocalPlayer.Instance != null && IsVisibleInTree()) LocalPlayer.Instance.MoveInput = Value;
    }

    public override void _Draw()
    {
        float a = Engaged ? 1f : 0.6f;
        // Koyu taban ve altın halka: karda da gecede de seçilir.
        DrawCircle(_base, Radius + 30, new Color(0.03f, 0.04f, 0.07f, 0.30f * a));
        DrawArc(_base, Radius + 30, 0, Mathf.Tau, 64, new Color(0, 0, 0, 0.35f * a), 8, true);
        DrawArc(_base, Radius + 30, 0, Mathf.Tau, 64, new Color(HudArt.Gold, 0.6f * a), 4, true);
        var top = _base + _handle;
        DrawCircle(top + new Vector2(0, 4), 64 * Boy, new Color(0, 0, 0, 0.35f * a));
        DrawCircle(top, 62 * Boy, new Color(0.93f, 0.91f, 0.86f, 0.62f * a));
        DrawArc(top, 61 * Boy, 0, Mathf.Tau, 48, new Color(HudArt.Gold, 0.8f * a), 3, true);
    }
}
