// Sunucudan gelen WorldUpdate paketlerine göre diğer oyuncuları sahnede oluşturur,
// hareket ettirir ve siler. Model yokken kapsül kullanır; prefab atanınca onu kullanır.

using System.Collections.Generic;
using Mmo.Net.Proto;
using UnityEngine;

public class WorldView : MonoBehaviour
{
    [Tooltip("Diğer oyuncular için prefab (boşsa kapsül oluşturulur)")]
    public RemoteEntity remotePlayerPrefab;

    readonly Dictionary<uint, RemoteEntity> _entities = new Dictionary<uint, RemoteEntity>();

    void OnEnable()
    {
        var c = NetworkManager.Instance.Client;
        c.OnWorldUpdate += HandleUpdate;
        c.OnStateChanged += HandleState;
    }

    void OnDisable()
    {
        if (NetworkManager.Instance == null) return;
        var c = NetworkManager.Instance.Client;
        c.OnWorldUpdate -= HandleUpdate;
        c.OnStateChanged -= HandleState;
    }

    void HandleState(Mmo.Net.ClientState s)
    {
        // Yeniden bağlanınca veya çıkınca sunucu herkesi baştan gönderir; eskileri temizle.
        if (s != Mmo.Net.ClientState.InWorld) Clear();
    }

    void HandleUpdate(WorldUpdate u)
    {
        foreach (var id in u.Despawns)
        {
            if (_entities.TryGetValue(id, out var e))
            {
                Destroy(e.gameObject);
                _entities.Remove(id);
            }
        }
        foreach (var info in u.Spawns)
        {
            if (_entities.TryGetValue(info.EntityId, out var existing))
            {
                existing.Init(info);
                continue;
            }
            _entities[info.EntityId] = Create(info);
        }
        foreach (var m in u.Moves)
        {
            if (_entities.TryGetValue(m.EntityId, out var e))
                e.SetTarget(m.Position.X, m.Position.Z, m.Yaw, m.Moving);
        }
    }

    RemoteEntity Create(EntityInfo info)
    {
        RemoteEntity e;
        if (remotePlayerPrefab != null)
        {
            e = Instantiate(remotePlayerPrefab, transform);
        }
        else
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.transform.SetParent(transform);
            e = go.AddComponent<RemoteEntity>();
        }
        e.Init(info);
        return e;
    }

    public void Clear()
    {
        foreach (var e in _entities.Values)
            if (e != null) Destroy(e.gameObject);
        _entities.Clear();
    }
}
