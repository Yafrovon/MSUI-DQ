using System.Text.Json.Nodes;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// M2 view-model fixture (FPS-LAW WEAP-09, WEAP-11, WEAP-03): every weapon is given, each slot is
/// selected with injected input, and two captures are taken per weapon — idle after the 150 ms raise
/// and 50 ms after a primary shot (kick-back visible). Records the second camera's render size (bug 1
/// of the 2026-09-08 handoff: it was 2×2), the mesh count per weapon and the window aspect, and writes
/// <c>_work/viewmodel-qa/&lt;run&gt;/viewmodel.json</c> plus <c>&lt;weapon&gt;-{idle,fire}-&lt;WxH&gt;.png</c>.
/// Run once at 16:9 and once with <c>--resolution 2560x1080</c> for 21:9 (WEAP-09 evidence).
/// </summary>
public partial class ViewModelQa : Node
{
    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly WeaponTable _table;
    private readonly string _root;
    private readonly List<JsonObject> _weapons = new();
    private double _t;
    private int _index;
    private int _phase; // 0 select, 1 idle shot, 2 fire, 3 fire shot
    private double _phaseAt;
    private string _size = "";

    public ViewModelQa(FpsGame game, PlayerBody body, WeaponRig rig, WeaponTable table, string root)
    {
        _game = game;
        _body = body;
        _rig = rig;
        _table = table;
        _root = root;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _rig.Scripted = true;
        foreach (var w in _table.Weapons.OrderBy(w => w.Slot)) _rig.Arsenal.Give(w.Id);
        Vector2 window = GetViewport().GetVisibleRect().Size;
        _size = $"{(int)window.X}x{(int)window.Y}";
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        _body.AimAt(_body.GlobalPosition + forward * 8f + Vector3.Up * 1.3f);
    }

    // Captures happen in _Process, after the physics tick that caused them and after the following
    // render, because SavePng stalls the frame and Godot then runs several physics ticks in one
    // iteration: a capture taken inside _PhysicsProcess would show the frame before the shot.
    private string? _pendingCapture;
    private int _framesSincePending;
    private bool _fireRecorded;

    public override void _Process(double delta)
    {
        if (_pendingCapture is null) return;
        _framesSincePending++;
        if (_framesSincePending < 2) return; // the previous iteration's render carries the new pose
        Capture(_pendingCapture);
        if (_pendingCapture.Contains("-fire-") && !_fireRecorded)
        {
            var row = _weapons[^1];
            row["shotsAfterFire"] = _rig.ShotsFired;
            row["kickAtCapture"] = Math.Round(_game.ViewModel?.Kick01 ?? 0f, 3);
            _fireRecorded = true;
        }
        _pendingCapture = null;
        if (!_swingAdvance || _game.ViewModel is not { } vm) return;
        _swingAdvance = false;
        if (++_moment >= Moments.Length * 2) return;
        if (_moment == Moments.Length) vm.Kick(0f, true);
        vm.HeldSwing = Moments[_moment % Moments.Length];
        _phaseAt = _t;
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        var weapons = _table.Weapons.OrderBy(w => w.Slot).ToList();
        if (_index >= weapons.Count) { if (_pendingCapture is null && !SwingFrames(weapons)) Finish(); return; }
        var w = weapons[_index];
        switch (_phase)
        {
            case 0:
                _rig.ScriptedInput = new ArsenalInput(false, false, false, SelectSlot: w.Slot);
                _phase = 1; _phaseAt = _t;
                break;
            case 1:
                _rig.ScriptedInput = ArsenalInput.None;
                if (_t - _phaseAt >= 0.45) { Record(w); _pendingCapture = $"{w.Id}-idle-{_size}.png"; _framesSincePending = 0; _phase = 2; _phaseAt = _t; }
                break;
            case 2: // let the idle capture's stall pass before firing, so the fire lands on a live frame
                if (_pendingCapture is null && _t - _phaseAt >= 0.3)
                {
                    _rig.ScriptedInput = new ArsenalInput(true, false, false);
                    _weapons[^1]["shotsBeforeFire"] = _rig.ShotsFired;
                    _phase = 3; _phaseAt = _t;
                }
                break;
            case 3:
                _rig.ScriptedInput = ArsenalInput.None;
                if (_rig.ShotsFired > _weapons[^1]["shotsBeforeFire"]!.GetValue<int>())
                {
                    _pendingCapture = $"{w.Id}-fire-{_size}.png"; _framesSincePending = 0; _fireRecorded = false;
                    _phase = 4; _phaseAt = _t;
                }
                else if (_t - _phaseAt >= 1.0) { _weapons[^1]["shotsAfterFire"] = _rig.ShotsFired; _weapons[^1]["kickAtCapture"] = 0.0; _phase = 4; _phaseAt = _t; }
                break;
            default:
                if (_pendingCapture is null && _t - _phaseAt >= 0.6) { _index++; _phase = 0; }
                break;
        }
    }

    // DEC-097. The cut held at eight moments per mode, so its direction and the leading edge can be read from stills.
    private static readonly float[] Moments = { .06f, .11f, .2f, .28f, .36f, .46f, .56f, .8f };
    private int _moment = -1;
    private bool SwingFrames(List<WeaponDefinition> weapons)
    {
        if (_game.ViewModel is not { } vm || weapons.FirstOrDefault(w => w.Family == "axe") is not { } axe) return false;
        if (_moment >= Moments.Length * 2) { vm.HeldSwing = null; return false; }
        if (_moment < 0) { _rig.ScriptedInput = new ArsenalInput(false, false, false, SelectSlot: axe.Slot); _moment = 0; _phaseAt = _t; return true; }
        _rig.ScriptedInput = ArsenalInput.None;
        if (_t - _phaseAt < .5 && vm.HeldSwing is null) return true;
        if (vm.HeldSwing is null) { vm.Kick(0f, false); vm.HeldSwing = Moments[0]; _phaseAt = _t; return true; }
        if (_t - _phaseAt < .08) return true;
        bool heavy = _moment >= Moments.Length;
        _pendingCapture = $"axe-{(heavy ? "secondary" : "primary")}-{(int)(Moments[_moment % Moments.Length] * 100):D2}-{_size}.png"; _framesSincePending = 0;
        _swingAdvance = true;
        return true;
    }
    private bool _swingAdvance;

    private void Record(WeaponDefinition w)
    {
        ViewModel? vm = _game.ViewModel;
        _weapons.Add(new JsonObject
        {
            ["weapon"] = w.Id, ["family"] = w.Family, ["display"] = _game.Run?.DisplayFor(w.Id),
            ["renderSize"] = vm is null ? null : $"{vm.RenderSize.X}x{vm.RenderSize.Y}", ["meshes"] = vm?.MeshCount ?? 0,
            ["activeMatches"] = vm?.WeaponId == w.Id, ["shotsBeforeFire"] = _rig.ShotsFired, ["shotsAfterFire"] = _rig.ShotsFired, ["kickAtCapture"] = 0.0,
        });
    }

    private void Capture(string name) => GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, name));

    private void Finish()
    {
        SetPhysicsProcess(false);
        Vector2 window = GetViewport().GetVisibleRect().Size;
        bool sized = _weapons.All(x => x["renderSize"]?.GetValue<string>() == _size);
        bool meshed = _weapons.All(x => x["meshes"]!.GetValue<int>() > 0);
        bool kicked = _weapons.All(x => x["shotsAfterFire"]!.GetValue<int>() > x["shotsBeforeFire"]!.GetValue<int>() && x["kickAtCapture"]!.GetValue<double>() > 0.05); // the first kit instantiation hitches ~100 ms (ENG-04 note), so the wand's kick has decayed by the capture
        var report = new JsonObject
        {
            ["inputSource"] = "injected application input (WeaponRig.ScriptedInput)",
            ["window"] = _size, ["aspect"] = Math.Round(window.X / window.Y, 3),
            ["weapons"] = new JsonArray(_weapons.Select(x => (JsonNode)x.DeepClone()).ToArray()),
            ["WEAP-09"] = new JsonObject { ["secondCameraRendersAtWindowSize"] = sized, ["everyWeaponHasAModel"] = meshed, ["pass"] = sized && meshed },
            ["WEAP-11"] = new JsonObject { ["everyPrimaryFiredAndKickedTheModel"] = kicked, ["pass"] = kicked },
        };
        File.WriteAllText(Path.Combine(_root, "viewmodel.json"), report.ToJsonString());
        GD.Print($"[viewmodel-qa] {_size}: sized {sized}, meshed {meshed}, kicked {kicked}; {string.Join(", ", _weapons.Select(x => $"{x["weapon"]}:{x["meshes"]}"))}");
        GetTree().Quit(0);
    }
}
