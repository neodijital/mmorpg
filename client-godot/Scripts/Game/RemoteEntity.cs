// Başka bir oyuncunun sahnedeki temsili. Sunucu saniyede 10 konum gönderir; aradaki
// karelerde akıcı görünmesi için hedef konuma yumuşakça kayar (interpolasyon).
//
// Yön (yaw) kuralı: derece, 0 = +Z, 90 = +X (yön = (sin yaw, cos yaw)). Modeller +Z'ye bakar.

using Godot;
using Mmo.Net.Proto;

public partial class RemoteEntity : Node3D
{
    public uint EntityId { get; private set; }
    public string DisplayName { get; private set; }
    public CharacterClass Class { get; private set; }
    public Faction Faction { get; private set; }
    public int Level { get; private set; }
    public bool Moving { get; private set; }

    public CharacterView View { get; private set; }
    public NameTag Tag { get; private set; }

    Vector3 _target;
    float _targetYaw;

    public override void _EnterTree()
    {
        if (View != null) return;
        View = new CharacterView { Name = "View" };
        AddChild(View);
        Tag = new NameTag { Name = "Tag" };
        AddChild(Tag);
    }

    /// myFaction: kendi ulusumuz. Düşman ulusun isimleri kırmızı görünür.
    public void Init(EntityInfo info, Faction myFaction)
    {
        EntityId = info.EntityId;
        DisplayName = info.Name;
        Class = info.Class;
        Faction = info.Faction;
        Level = info.Level;
        Name = $"Oyuncu_{info.EntityId}";
        _target = Ground(info.Position.X, info.Position.Z);
        _targetYaw = Mathf.DegToRad(info.Yaw);
        Moving = info.Moving;
        Position = _target;
        Rotation = new Vector3(0, _targetYaw, 0);

        View.Setup(info.Class);
        Tag.SetHeight(View.NameTagHeight);
        bool enemy = myFaction != Faction.None && info.Faction != Faction.None && info.Faction != myFaction;
        Tag.Set(info.Name, enemy ? new Color(1f, 0.4f, 0.35f) : Colors.White);
    }

    public void SetTarget(float x, float z, float yawDeg, bool moving)
    {
        _target = Ground(x, z);
        _targetYaw = Mathf.DegToRad(yawDeg);
        Moving = moving;
    }

    public override void _Process(double delta)
    {
        float k = 1f - Mathf.Exp(-12f * (float)delta);
        // Çok uzaktaysa (ışınlanma, düzeltme) direkt atla; yoksa yumuşakça yaklaş.
        if (Position.DistanceSquaredTo(_target) > 25f) Position = _target;
        else Position = Position.Lerp(_target, k);
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _targetYaw, k), 0);
    }

    public static Vector3 Ground(float x, float z) => new Vector3(x, WorldBuilder.GroundHeight(x, z), z);
}
