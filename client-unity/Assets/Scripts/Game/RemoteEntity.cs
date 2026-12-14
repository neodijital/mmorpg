// Başka bir oyuncunun sahnedeki temsili. Sunucu saniyede 10 konum gönderir; aradaki
// karelerde akıcı görünmesi için hedef konuma yumuşakça kayar (interpolasyon).

using Mmo.Net.Proto;
using UnityEngine;

public class RemoteEntity : MonoBehaviour
{
    public uint EntityId { get; private set; }
    public string DisplayName { get; private set; }
    public bool Moving { get; private set; }

    [Tooltip("Zemin yüksekliği bulunamazsa kullanılacak Y")]
    public float defaultY = 1f;

    Vector3 _target;
    float _targetYaw;

    void Awake()
    {
        // "Ignore Raycast" katmanı: zemin aramasında oyuncular birbirinin üstüne basmasın.
        SetLayerRecursive(transform, 2);
    }

    static void SetLayerRecursive(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t) SetLayerRecursive(child, layer);
    }

    public void Init(EntityInfo info)
    {
        EntityId = info.EntityId;
        DisplayName = info.Name;
        name = $"Oyuncu {info.Name} ({info.EntityId})";
        _target = new Vector3(info.Position.X, defaultY, info.Position.Z);
        _targetYaw = info.Yaw;
        Moving = info.Moving;
        transform.position = Ground(_target);
        transform.rotation = Quaternion.Euler(0, _targetYaw, 0);
    }

    public void SetTarget(float x, float z, float yaw, bool moving)
    {
        _target = new Vector3(x, defaultY, z);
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

    // Sunucu sadece X/Z bilir; Y'yi zeminden buluruz.
    Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(new Vector3(p.x, 500f, p.z), Vector3.down, out var hit, 1000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return new Vector3(p.x, hit.point.y + 1f, p.z);
        return p;
    }
}
