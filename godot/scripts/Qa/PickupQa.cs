using System.Text.Json.Nodes;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Client.World;
using Fps.Core.Loot;
using Fps.Core.Run;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// M2 pickup fixture (FPS-LAW ENC-07, ENC-09, WEAP-01/03/08, HUD-01/02/07): the four boss-pool
/// weapons in the run's drop order lie ahead with the loot ceremony, followed by health, armor, ammo
/// and a key; the body runs the line with injected input. Records what was consumed and refused, the
/// arsenal and vitals afterwards, and screenshots the approach (beams, models) and the end (status
/// bar with all five weapons). Writes <c>_work/m2-qa/&lt;run&gt;/pickups.json</c>, then quits.
/// </summary>
public partial class PickupQa : Node
{
    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly PickupTable _table;
    private readonly RunState _run;
    private readonly string _root;
    private readonly List<Pickup> _placed = new();
    private readonly List<JsonObject> _events = new();
    private double _t;
    private int _shots;
    private int _placedCount;

    public PickupQa(FpsGame game, PlayerBody body, WeaponRig rig, PickupTable table, RunState run, string root)
    {
        _game = game;
        _body = body;
        _rig = rig;
        _table = table;
        _run = run;
        _root = root;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _rig.Scripted = true;
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        Vector3 feet = _body.GlobalPosition;
        var line = new List<(PickupDefinition def, bool ceremony)>();
        foreach (string weaponId in _run.DropOrder) line.Add((_table.Weapon(weaponId), true));
        foreach (string id in new[] { "health-small", "armor-light", "shot-large", "mana-large", "key-prison-cell", "health-mega" })
            if (_table.Find(id) is { } p) line.Add((p, false));
        for (int i = 0; i < line.Count; i++)
        {
            Vector3 right = forward.Cross(Vector3.Up);
            Vector3 at = feet + forward * (2.5f + i * 1.6f) + right * (i % 2 == 0 ? -0.55f : 0.55f);
            _placed.Add(_game.SpawnPickup(line[i].def, at, line[i].ceremony));
        }
        _placedCount = _placed.Count;
        _body.AimAt(feet + forward * 6f + Vector3.Up * 0.6f);
    }

    public override void _Process(double delta)
    {
        if (_t >= 0.5 && _shots == 0) { _shots++; Shot("approach.png"); }
        if (_t >= 4.6 && _shots == 1) { _shots++; Shot("statusbar.png"); }
    }

    private void Shot(string name) => GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, name));

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        bool walk = _t >= 0.8 && _t < 3.6;
        _body.ScriptedInput = new PlayerBody.ScriptedMove(walk ? 1f : 0f, 0f, false);
        if (_t >= 5.0) Finish();
    }

    private void Finish()
    {
        SetPhysicsProcess(false);
        var arsenal = _rig.Arsenal;
        var remaining = _placed.Where(p => GodotObject.IsInstanceValid(p) && !p.Collected).Select(p => p.Definition.Id).ToList();
        var report = new JsonObject
        {
            ["inputSource"] = "injected application input (PlayerBody.ScriptedInput)",
            ["seed"] = _run.Seed, ["dropOrder"] = new JsonArray(_run.DropOrder.Select(x => (JsonNode)x).ToArray()),
            ["placed"] = _placedCount, ["collected"] = _placedCount - remaining.Count, ["leftLying"] = new JsonArray(remaining.Select(x => (JsonNode)x).ToArray()),
            ["held"] = new JsonArray(arsenal.Held.OrderBy(x => x).Select(x => (JsonNode)x).ToArray()), ["active"] = arsenal.ActiveId,
            ["ammo"] = new JsonObject { ["Shot"] = arsenal.Ammo(Fps.Core.Weapons.AmmoKind.Shot), ["Arrows"] = arsenal.Ammo(Fps.Core.Weapons.AmmoKind.Arrows), ["Mana"] = arsenal.Ammo(Fps.Core.Weapons.AmmoKind.Mana) },
            ["health"] = _game.Vitals.Health, ["armor"] = _game.Vitals.Armor, ["tier"] = _game.Vitals.Tier.ToString(),
            ["keys"] = new JsonArray(_run.Keys.Select(x => (JsonNode)x).ToArray()),
            ["WEAP-01"] = new JsonObject { ["allFiveHeld"] = arsenal.Held.Count == 5, ["pass"] = arsenal.Held.Count == 5 },
            ["ENC-07"] = new JsonObject { ["healthSmallRefusedAtFull"] = remaining.Contains("health-small"), ["megaTaken"] = _game.Vitals.Health > 100, ["armorLight"] = _game.Vitals.Armor == 100, ["keyTaken"] = _run.HasKey("prison-cell-key"), ["pass"] = remaining.Contains("health-small") && _game.Vitals.Health > 100 && _game.Vitals.Armor == 100 && _run.HasKey("prison-cell-key") },
        };
        File.WriteAllText(Path.Combine(_root, "pickups.json"), report.ToJsonString());
        GD.Print($"[m2-qa] placed {_placedCount}, collected {_placedCount - remaining.Count}, held {arsenal.Held.Count}, active {arsenal.ActiveId}, shot {arsenal.Ammo(Fps.Core.Weapons.AmmoKind.Shot)} arrows {arsenal.Ammo(Fps.Core.Weapons.AmmoKind.Arrows)} mana {arsenal.Ammo(Fps.Core.Weapons.AmmoKind.Mana)}, health {_game.Vitals.Health} armor {_game.Vitals.Armor}, keys {string.Join(',', _run.Keys)}, left {string.Join(',', remaining)}");
        GetTree().Quit(0);
    }
}
