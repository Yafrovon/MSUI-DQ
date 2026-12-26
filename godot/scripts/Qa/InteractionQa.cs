using System.Text.Json.Nodes;
using Fps.Client.Player;
using Fps.Client.World;
using Godot;

namespace Fps.Client.Qa;

/// <summary>ENC-04/05: isolated interaction fixture, actual E action, real button/door models and collision.</summary>
public partial class InteractionQa : Node
{
    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly string _root;
    private readonly JsonArray _cases = new();
    private double _t;
    private int _step;
    private string? _capture;
    public InteractionQa(FpsGame game, PlayerBody body, string root) { _game = game; _body = body; _root = root; }
    public override void _Ready() => _body.Scripted = true;
    public override void _Process(double delta)
    {
        if (_capture is null || DisplayServer.GetName() == "headless") return;
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, _capture));
        _capture = null;
    }
    public override void _PhysicsProcess(double delta)
    {
        // Isolate use and secret detection from both initial and streamed guards.
        if (_game.Enemies.Count > 0)
            foreach (var enemy in _game.Enemies.ToArray()) _game.RemoveEnemy(enemy);
        _t += delta;
        if (_t < 2 + _step * 1.5) return;
        var stage = _game.Stage!;
        var buttons = stage.Switches.Where(p=>p.Key!="ring-exit").ToArray(); // Ring completion is exercised by the episode route.
        if (_step < buttons.Length * 2)
        {
            var (id, button) = buttons[_step / 2];
            if (_step % 2 == 0)
            {
                Vector3 feet = button.GlobalPosition + button.GlobalBasis.X * 2.5f;
                _body.Place(feet + Vector3.Up * 0.1f, 0);
                _body.AimAt(button.GlobalPosition + Vector3.Up);
            }
            else
            {
                var key = stage.Episode.Rooms.SelectMany(r => r.Switches).Single(s => s.Id == id).Key;
                if (key != null && !_game.Run!.HasKey(key))
                {
                    bool denied = !_game.TryUseSwitch() && !stage.ActivatedSwitches.Contains(id);
                    _cases.Add(new JsonObject { ["missingKey"] = key, ["pass"] = denied });
                    _game.Run.GiveKey(key);
                }
                bool activated = _game.TryUseSwitch();
                var rules = stage.Episode.Rooms.SelectMany(r => r.Doors)
                    .Where(d => d.Switch == id || d.SecondSwitch == id).ToArray();
                bool correct = rules.Length > 0 && rules.All(r =>
                {
                    bool ready = r.Switch != null && stage.ActivatedSwitches.Contains(r.Switch)
                        && (r.SecondSwitch == null || stage.ActivatedSwitches.Contains(r.SecondSwitch));
                    return stage.Doors.TryGetValue(r.Guid, out var door) && door.Open == ready && door.Locked != ready;
                });
                _cases.Add(new JsonObject { ["switch"] = id, ["activatedThroughUse"] = activated,
                    ["linkedDoorsCorrect"] = correct, ["pass"] = activated && correct });
                _capture = id + ".png";
            }
        }
        else
        {
            int i = _step - buttons.Length * 2;
            var secrets = stage.Episode.Rooms.Where(r => r.Secret).ToArray();
            if (i < secrets.Length * 2)
            {
                var room = secrets[i / 2];
                Vector3 at = stage.WorldToRegion(room.Waypoint);
                if (i % 2 == 0) { _body.Place(at + Vector3.Up * 0.1f, 0); _body.AimAt(at + Vector3.Forward * 5 + Vector3.Up * 2); }
                else
                {
                    Vector3 nearest = NavigationServer3D.MapGetClosestPoint(GetViewport().GetWorld3D().NavigationMap, at);
                    var wow = _game.Coords!.ToWorld(nearest);
                    _cases.Add(new JsonObject { ["secret"] = room.Id, ["navmeshDistance"] = nearest.DistanceTo(at), ["nearestWow"] = new JsonArray(wow.X, wow.Y, wow.Z), ["feetAtCheck"] = _body.GlobalPosition.ToString(), ["secretsFound"] = _game.Run!.SecretsFound, ["pass"] = nearest.DistanceTo(at) < 1 && _body.GlobalPosition.DistanceTo(at) < 2 && _game.Run.SecretsFound == i / 2 + 1 });
                    _capture = room.Id + ".png";
                }
            }
            else
            {
                var report = new JsonObject { ["profile"] = "isolated QA", ["inputSource"] = "placed at switches and secrets, enemies removed, torch granted after denial, actual use action", ["seed"] = _game.Run!.Seed, ["build"] = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId.ToString(), ["cases"] = _cases };
                File.WriteAllText(Path.Combine(_root, "interactions.json"), report.ToJsonString(new() { WriteIndented = true }));
                GetTree().Quit(_cases.All(c => c!["pass"]!.GetValue<bool>()) ? 0 : 1);
            }
        }
        _step++;
    }
}
