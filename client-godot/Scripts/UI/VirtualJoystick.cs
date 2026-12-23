// Ekran joystick'i (sol alt). "Yüzen" tipte: parmağın değdiği yerde belirir, sürükleyince karakter yürür.
// Dokunmaları HudTouch yönlendirir (çoklu dokunma: bir parmak joystick'te, diğeri kamerada olabilir).
// Değeri her karede LocalPlayer.MoveInput'a yazar.

using Godot;

public partial class VirtualJoystick : Control
{
    /// Tutamağın merkezden en fazla uzaklaşacağı mesafe (arayüz birimi).
    public float Radius = 120f;
    /// Bu orandan az itmeler yok sayılır.
    public float DeadZone = 0.12f;

    public Vector2 Value { get; private set; }
    public int TouchIndex { get; private set; } = -1;
    public bool Engaged => TouchIndex >= 0;

    Vector2 _base, _handle;

    /// Duruş yerinin ekranın altından uzaklığı (altında sohbet varsa onun üstü).
    public float RestBottom = 130f;

    Vector2 RestPos => new Vector2(Radius + 150, Size.Y - Radius - RestBottom);

    /// Joystick'in duruş yeri, ekran koordinatında (ilk adım ipuçları gösterir).
    public Rect2 DurusAlani => new(GlobalPosition + RestPos - Vector2.One * (Radius + 30), Vector2.One * (Radius + 30) * 2);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Reset();
    }

    /// Nokta, ekranda çizili joystick dairesinin üstünde mi?
    public bool Ustunde(Vector2 local) => local.DistanceTo(_base) <= Radius + 30;

    public void Begin(int index, Vector2 local)
    {
        if (Engaged) return; // ikinci parmak joystick'i ele geçirmesin
        TouchIndex = index;
        _base = local;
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
        DrawCircle(_base, Radius + 30, new Color(1, 1, 1, 0.10f * a));
        DrawArc(_base, Radius + 30, 0, Mathf.Tau, 64, new Color(1, 1, 1, 0.25f * a), 4, true);
        DrawCircle(_base + _handle, 62, new Color(1, 1, 1, 0.55f * a));
    }
}
