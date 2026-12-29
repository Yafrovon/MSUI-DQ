using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Client.Hud;
using Fps.Client.World;
using Fps.Core.Encounters;
using Fps.Core.Episode;
using Godot;

namespace Fps.Client;

/// <summary>
/// DEC-093. The unlock chain BRD itself has: the prison is shut by the three doors of lock 680, the Ring lets the
/// player up to the Monument of Franclorn, its Shadowforge Key opens the doors by the entrance, and the Summoners'
/// Tomb closes on the first of the Seven and opens for the last.
/// </summary>
public partial class FpsGame
{
    private const float TombRestSeconds = 4f;
    private DoorNavigation? _doorways;
    private string[] _tomb = Array.Empty<string>();
    private Door? _tombDoor;
    private Vector3 _tombInside;
    private float _tombRest;
    private Node3D? _chest;
    private Vector3 _chestFront;
    private string _chestOwner = "";
    public IReadOnlyList<string> Tomb => _tomb;

    private void PrepareDistrict()
    {
        // A headless run outpaces the clock, so a background rebuild would cost it seconds of game time without a map.
        if (DisplayServer.GetName() == "headless") NavigationServer3D.MapSetUseAsyncIterations(GetWorld3D().NavigationMap, false);
        if (_navmesh is not null) _doorways = DoorNavigation.Split(_navmesh, _stage!.Doors.Values.ToArray(), this);
        _doorways?.Refresh(_run!.HasKey);
        _audio?.PrepareCues(_encounters.Values.SelectMany(e => e.Patterns).Select(p => p.Attack.CueSoundKitId));
        foreach (Room room in _episode!.Rooms)
        {
            foreach (int guid in room.Scenery) PlaceScenery(guid);
            if (room.Chest != 0 && PlaceScenery(room.Chest) is { } chest)
            {
                chest.Visible = false;
                _chest = chest;
                _chestOwner = room.Encounter!;
                _chestFront = chest.GlobalPosition + chest.GlobalBasis.X.Normalized() * 1.6f;
            }
            if (room.Doors.FirstOrDefault(d => d.Until is not null) is not { } entry) continue;
            string[] keys = _episode.Rooms.Select(r => r.Encounter).OfType<string>().ToArray();
            int first = Array.IndexOf(keys, entry.Encounter), last = Array.IndexOf(keys, entry.Until);
            _tomb = keys[first..(last + 1)];
            _tombDoor = _stage!.Doors.GetValueOrDefault(entry.Guid);
            _tombInside = BossFor(entry.Encounter)?.SpawnPoint ?? _stage.WorldToRegion(room.Waypoint);
        }
    }

    // LEVEL-01. Source gameobjects at their source pose. Display 2931 and 2932 have no walkable collision to respect.
    private Node3D? PlaceScenery(int guid)
    {
        if (_stage!.Object(guid) is not JsonObject source || _gameObjects is null) return null;
        int display = source["display_id"]!.GetValue<int>();
        if (!_gameObjects.Has(display)) { GD.PrintErr($"[fps] scenery display {display} is not in the gameobject pack"); return null; }
        var node = new Node3D { Name = $"Scenery_{guid}" };
        AddChild(node);
        node.GlobalPosition = _stage.Position(source);
        node.Rotation = new Vector3(0, _stage.Yaw(source), 0);
        Node3D model = _gameObjects.Instantiate(display);
        node.AddChild(model);
        model.RotateY(Mathf.Pi / 2f); // DEC-052: baked M2 front is +X.
        model.Scale = Vector3.One * Math.Max(.01f, source["size"]?.GetValue<float>() ?? 1f);
        Arpg.Client.World.VanillaWorldMaterials.Apply(model);
        return node;
    }

    private Vector3 OnFloor(Vector3 at)
    {
        using var query = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 2, at + Vector3.Down * 6, Arpg.Client.World.RegionScene.WorldLayer | Arpg.Client.World.RegionScene.TerrainLayer);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count > 0 ? (Vector3)hit["position"] : at;
    }

    /// <summary>The Seven stand as spirits until the player is inside, then step forward one at a time.</summary>
    private bool TombReady(string key)
    {
        if (!_tomb.Contains(key)) return true;
        return _tombRest <= 0 && (_run!.Defeated(_tomb[0]) ||
            _tombDoor is null || _body is null || GateSide(_tombDoor, _tombInside, _body.GlobalPosition) > 2f && _body.GlobalPosition.DistanceTo(_tombInside) < 45f);
    }

    private void TickTomb(float dt)
    {
        if (_tomb.Length == 0 || _tombRest <= 0) return;
        _tombRest -= dt;
        if (_tombRest > 0 || !_run!.Defeated(_tomb[0])) return;
        string? next = _tomb.FirstOrDefault(k => !_run.Defeated(k));
        if (next is not null && BossFor(next) is { } boss && GodotObject.IsInstanceValid(boss) && !boss.ActivationHeld) boss.AlertFromGroup();
    }

    private void AfterVictory(Encounter encounter, Room room)
    {
        if (_tomb.Contains(encounter.Key))
        {
            _tombRest = TombRestSeconds;
            GD.Print($"[tomb] {encounter.Name} fell; {_tomb.Count(k => !_run!.Defeated(k))} remain");
        }
        if (room.Chest == 0 || _chest is null) return;
        // The Chest of The Seven stands open where the source spawns it. Its supplies carry the run into the Lyceum.
        _chest.Visible = true;
        Vector3 side = (_chestFront - _chest.GlobalPosition).Normalized().Cross(Vector3.Up);
        int i = 0;
        foreach (string id in new[] { "health-mega", "armor-heavy", "mana-large" })
            if (_pickups!.Find(id) is { } supply) SpawnPickup(supply, OnFloor(_chestFront + side * ((i++ - 1) * 1.1f)), ceremony: false);
    }
}
