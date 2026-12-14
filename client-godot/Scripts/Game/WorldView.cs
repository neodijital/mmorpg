// Sunucudan gelen WorldUpdate paketlerine göre diğer oyuncuları sahnede oluşturur,
// hareket ettirir ve siler.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class WorldView : Node3D
{
    public static WorldView Instance { get; private set; }

    readonly Dictionary<uint, RemoteEntity> _entities = new Dictionary<uint, RemoteEntity>();

    public int Count => _entities.Count;

    public bool TryGet(uint id, out RemoteEntity e) => _entities.TryGetValue(id, out e) && IsInstanceValid(e);

    GameClient Client => NetworkManager.Instance.Client;

    public override void _EnterTree()
    {
        Instance = this;
        Client.OnWorldUpdate += HandleUpdate;
        Client.OnStateChanged += HandleState;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (NetworkManager.Instance == null) return;
        Client.OnWorldUpdate -= HandleUpdate;
        Client.OnStateChanged -= HandleState;
    }

    void HandleState(ClientState s)
    {
        // Yeniden bağlanınca veya çıkınca sunucu herkesi baştan gönderir; eskileri temizle.
        if (s != ClientState.InWorld) Clear();
    }

    Faction MyFaction => Client.World?.Character?.Faction ?? Faction.None;

    void HandleUpdate(WorldUpdate u)
    {
        foreach (var id in u.Despawns)
        {
            if (_entities.TryGetValue(id, out var e))
            {
                if (IsInstanceValid(e)) e.QueueFree();
                _entities.Remove(id);
            }
        }
        var myFaction = MyFaction;
        foreach (var info in u.Spawns)
        {
            if (_entities.TryGetValue(info.EntityId, out var existing) && IsInstanceValid(existing))
            {
                existing.Init(info, myFaction);
                continue;
            }
            var e = new RemoteEntity();
            AddChild(e);
            e.Init(info, myFaction);
            _entities[info.EntityId] = e;
        }
        foreach (var m in u.Moves)
        {
            if (_entities.TryGetValue(m.EntityId, out var e) && IsInstanceValid(e))
                e.SetTarget(m.Position.X, m.Position.Z, m.Yaw, m.Moving);
        }
    }

    public void Clear()
    {
        foreach (var e in _entities.Values)
            if (IsInstanceValid(e)) e.QueueFree();
        _entities.Clear();
    }
}
