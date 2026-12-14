// Başka bir oyuncunun sahnedeki temsili. Sunucu saniyede 10 konum gönderir; aradaki
// karelerde akıcı görünmesi için hedef konuma yumuşakça kayar (interpolasyon).
// Görünüş CharacterView'de, isim etiketi NameTag'de.

using Mmo.Net.Proto;
using UnityEngine;

[RequireComponent(typeof(CharacterView), typeof(NameTag))]
public class RemoteEntity : MonoBehaviour
{
    public uint EntityId { get; private set; }
    public string DisplayName { get; private set; }
    public CharacterClass Class { get; private set; }
    public Faction Faction { get; private set; }
    public int Level { get; private set; }
    public bool Moving { get; private set; }

    Vector3 _target;
    float _targetYaw;

    public NameTag Tag { get; private set; }

    void Awake()
    {
        // "Ignore Raycast" katmanı: zemin aramasında oyuncular birbirinin üstüne basmasın.
        gameObject.layer = 2;
        Tag = GetComponent<NameTag>();
    }

    /// myFaction: kendi ulusumuz. Düşman ulusun isimleri kırmızı görünür.
    public void Init(EntityInfo info, Faction myFaction)
    {
        EntityId = info.EntityId;
        DisplayName = info.Name;
        Class = info.Class;
        Faction = info.Faction;
        Level = info.Level;
        name = $"Oyuncu {info.Name} ({info.EntityId})";
        _target = new Vector3(info.Position.X, 0, info.Position.Z);
        _targetYaw = info.Yaw;
        Moving = info.Moving;
        transform.position = Ground(_target);
        transform.rotation = Quaternion.Euler(0, _targetYaw, 0);

        GetComponent<CharacterView>().Setup(info.Class);
        bool enemy = myFaction != Faction.None && info.Faction != Faction.None && info.Faction != myFaction;
        Tag.Set(info.Name, enemy ? new Color(1f, 0.4f, 0.35f) : Color.white);
    }

    public void SetTarget(float x, float z, float yaw, bool moving)
    {
        _target = new Vector3(x, 0, z);
        _targetYaw = yaw;
        Moving = moving;
    }

    void Update()
    {
        var goal = Ground(_target);
        // Çok uzaktaysa (ışınlanma, düzeltme) direkt atla; yoksa yumuşakça yaklaş.
        if ((goal - transform.position).sqrMagnitude > 25f)
            transform.position = goal;
        else
            transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-12f * Time.deltaTime));
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, _targetYaw, 0),
            1f - Mathf.Exp(-12f * Time.deltaTime));
    }

    // Sunucu sadece X/Z bilir; Y'yi zeminden buluruz. Kök ayak hizasındadır.
    public static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(new Vector3(p.x, 500f, p.z), Vector3.down, out var hit, 1000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return new Vector3(p.x, hit.point.y, p.z);
        return new Vector3(p.x, 0f, p.z);
    }
}
