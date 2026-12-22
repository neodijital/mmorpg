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
    public const float ArkaUzaklik = 5.5f, ArkaEgim = 12f, YuksekUzaklik = 15f, YuksekEgim = 45f;
    public float Distance = ArkaUzaklik, MinDistance = 3.5f, MaxDistance = 28f;
    /// Yukarıdan bakış açısı (derece).
    public float Pitch = ArkaEgim, MinPitch = 4f, MaxPitch = 70f;
    /// Kameranın hedefe göre konumu (derece). 0 = hedefin +Z tarafında.
    public float Yaw;
    public float Smooth = 10f;

    public override void _EnterTree()
    {
        Instance = this;
        Far = 400f;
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
    }

    public override void _Ready()
    {
        Position = new Vector3(500, 12, 512);
        LookAt(new Vector3(500, 1.5f, 500));
    }

    public void Orbit(float deltaYaw, float deltaPitch = 0f)
    {
        Yaw = Mathf.PosMod(Yaw + deltaYaw, 360f);
        Pitch = Mathf.Clamp(Pitch + deltaPitch, MinPitch, MaxPitch);
    }

    public void Zoom(float delta) => Distance = Mathf.Clamp(Distance + delta, MinDistance, MaxDistance);

    /// Karakterin arkasına geç ve yumuşatmadan yerleş (oyuna ilk giriş).
    public void SnapBehind(float targetYawRad)
    {
        Yaw = Mathf.PosMod(Mathf.RadToDeg(targetYawRad) + 180f, 360f);
        if (Target == null) return;
        Position = Goal(out var look);
        LookAt(look);
    }

    Vector3 Goal(out Vector3 look)
    {
        look = Target.GlobalPosition + Vector3.Up * LookHeight;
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
        if (Position.DistanceSquaredTo(goal) > 50f * 50f) Position = goal;
        else Position = Position.Lerp(goal, 1f - Mathf.Exp(-Smooth * (float)delta));
        LookAt(look);
    }
}
