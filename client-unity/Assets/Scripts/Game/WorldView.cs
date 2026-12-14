// Sunucudan gelen WorldUpdate paketlerine göre diğer oyuncuları sahnede oluşturur,
// hareket ettirir ve siler. Görünüş CharacterModelLibrary'den gelir (yoksa kapsül).

using System.Collections.Generic;
using Mmo.Net.Proto;
using UnityEngine;

public class WorldView : MonoBehaviour
{
    public static WorldView Instance { get; private set; }

    [Tooltip("İsteğe bağlı: diğer oyuncular için hazır prefab. Boşsa kod oluşturur (önerilen).")]
    public RemoteEntity remotePlayerPrefab;

    readonly Dictionary<uint, RemoteEntity> _entities = new Dictionary<uint, RemoteEntity>();

    public int Count => _entities.Count;

    public bool TryGet(uint entityId, out RemoteEntity e) => _entities.TryGetValue(entityId, out e);

    void Awake() => Instance = this;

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

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void HandleState(Mmo.Net.ClientState s)
    {
        // Yeniden bağlanınca veya çıkınca sunucu herkesi baştan gönderir; eskileri temizle.
        if (s != Mmo.Net.ClientState.InWorld) Clear();
    }

    Faction MyFaction
    {
        get
        {
            var w = NetworkManager.Instance.Client.World;
            return w?.Character?.Faction ?? Faction.None;
        }
    }

    void HandleUpdate(WorldUpdate u)
    {
        foreach (var id in u.Despawns)
        {
            if (_entities.TryGetValue(id, out var e))
            {
                if (e != null) Destroy(e.gameObject);
                _entities.Remove(id);
            }
        }
        var myFaction = MyFaction;
        foreach (var info in u.Spawns)
        {
            if (_entities.TryGetValue(info.EntityId, out var existing) && existing != null)
            {
                existing.Init(info, myFaction);
                continue;
            }
            _entities[info.EntityId] = Create(info, myFaction);
        }
        foreach (var m in u.Moves)
        {
            if (_entities.TryGetValue(m.EntityId, out var e) && e != null)
                e.SetTarget(m.Position.X, m.Position.Z, m.Yaw, m.Moving);
        }
    }

    RemoteEntity Create(EntityInfo info, Faction myFaction)
    {
        RemoteEntity e;
        if (remotePlayerPrefab != null)
        {
            e = Instantiate(remotePlayerPrefab, transform);
        }
        else
        {
            // RequireComponent sayesinde CharacterView ve NameTag de eklenir.
            var go = new GameObject("Oyuncu");
            go.transform.SetParent(transform, false);
            e = go.AddComponent<RemoteEntity>();
        }
        e.Init(info, myFaction);
        return e;
    }

    public void Clear()
    {
        foreach (var e in _entities.Values)
            if (e != null) Destroy(e.gameObject);
        _entities.Clear();
    }
}
