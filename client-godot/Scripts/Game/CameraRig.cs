// Üçüncü şahıs kamera: hedefin etrafında döner (yaw), eğimi ve uzaklığı değişir.
// Telefonda: ekranın boş yerinde sürükle = döndür, iki parmakla sıkıştır = yakınlaş (bkz. HudTouch).
// Bilgisayarda: fareyle boş yerde sürükle = döndür, tekerlek = yakınlaş.

using Godot;

public partial class CameraRig : Camera3D
{
    public static CameraRig Instance { get; private set; }

    public Node3D Target;
    public float LookHeight = 1.5f;
    public float Distance = 15f, MinDistance = 6f, MaxDistance = 28f;
    /// Yukarıdan bakış açısı (derece).
    public float Pitch = 45f, MinPitch = 20f, MaxPitch = 70f;
    /// Kameranın hedefe göre konumu (derece). 0 = hedefin +Z tarafında.
    public float Yaw;
    public float Smooth = 10f;

    public override void _EnterTree()
    {
        Instance = this;
        Far = 400f;
        Fov = 60f;
        Current = true;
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
