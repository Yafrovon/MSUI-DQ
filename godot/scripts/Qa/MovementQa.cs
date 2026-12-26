using System.Text.Json.Nodes;
using Fps.Client.Player;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// M1 movement fixture (FPS-LAW MOVE-01..03 through the application path, ENG-03). Drives the body
/// with injected input on a fixed schedule inside the real level, samples every physics tick, and
/// writes <c>_work/m1-qa/&lt;run&gt;/movement.json</c> plus a mid-run screenshot, then quits.
/// Schedule: 0–2 s forward; 2–3.5 s release (friction stop); 3.5–5 s forward with a jump at 3.6 s;
/// 5–7 s strafe right; 7–8 s idle. Evidence is labelled "injected application input".
/// </summary>
public partial class MovementQa : Node
{
    private readonly PlayerBody _body;
    private readonly string _root;
    private readonly List<JsonObject> _samples = new();
    private readonly List<double> _frameTimes = new();
    private double _t;
    private bool _jumped, _shot;
    private float _groundY;

    public MovementQa(PlayerBody body, string root)
    {
        _body = body;
        _root = root;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _groundY = _body.GlobalPosition.Y;
    }

    public override void _Process(double delta)
    {
        if (_t > 0.2) _frameTimes.Add(delta * 1000.0);
        if (_t >= 1.0 && !_shot)
        {
            _shot = true;
            var image = GetViewport().GetTexture().GetImage();
            image.SavePng(Path.Combine(_root, "running.png"));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        float forward = 0f, strafe = 0f;
        bool jump = false;
        if (_t < 2.0) forward = 1f;
        else if (_t < 3.5) { }
        else if (_t < 5.0) { forward = 1f; if (_t >= 3.6 && !_jumped) { jump = true; _jumped = true; } }
        else if (_t < 7.0) strafe = 1f;
        _body.ScriptedInput = new PlayerBody.ScriptedMove(forward, strafe, jump);

        Vector3 p = _body.GlobalPosition;
        _samples.Add(new JsonObject
        {
            ["t"] = Math.Round(_t, 4), ["x"] = Math.Round(p.X, 3), ["y"] = Math.Round(p.Y, 3), ["z"] = Math.Round(p.Z, 3),
            ["speed"] = Math.Round(_body.State.HorizontalSpeed, 3), ["ground"] = _body.State.OnGround, ["steps"] = _body.StepUpCount,
        });
        if (_t >= 8.0) Finish();
    }

    private void Finish()
    {
        SetPhysicsProcess(false);
        double Speed(JsonObject s) => s["speed"]!.GetValue<double>();
        double T(JsonObject s) => s["t"]!.GetValue<double>();
        var run = _samples.Where(s => T(s) < 2.0).ToList();
        double maxForward = run.Count > 0 ? run.Max(Speed) : 0;
        double target = _body.Tuning.GroundSpeed;
        double reach = run.FirstOrDefault(s => Speed(s) >= target * 0.99) is { } r ? T(r) : -1;
        var stop = _samples.Where(s => T(s) >= 2.0 && T(s) < 3.5).ToList();
        double stopAt = stop.FirstOrDefault(s => Speed(s) <= 0.001) is { } st ? T(st) - 2.0 : -1;
        var jumpWindow = _samples.Where(s => T(s) >= 3.6 && T(s) < 5.0).ToList();
        double groundBefore = _samples.Where(s => T(s) >= 3.4 && T(s) < 3.6).Select(s => s["y"]!.GetValue<double>()).DefaultIfEmpty(_groundY).Average();
        double apex = jumpWindow.Count > 0 ? jumpWindow.Max(s => s["y"]!.GetValue<double>()) - groundBefore : 0;
        double airTime = jumpWindow.Count(s => !s["ground"]!.GetValue<bool>()) / 60.0;
        var strafe = _samples.Where(s => T(s) >= 5.5 && T(s) < 7.0).ToList();
        double maxStrafe = strafe.Count > 0 ? strafe.Max(Speed) : 0;
        var sorted = _frameTimes.OrderBy(x => x).ToList();
        double P(double q) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];

        var report = new JsonObject
        {
            ["inputSource"] = "injected application input (PlayerBody.ScriptedInput)",
            ["tuning"] = new JsonObject { ["groundSpeed"] = target, ["gravity"] = _body.Tuning.Gravity, ["jumpVelocity"] = _body.Tuning.JumpVelocity, ["stepHeight"] = _body.Tuning.StepHeight },
            ["MOVE-01"] = new JsonObject { ["maxForwardSpeed"] = Math.Round(maxForward, 3), ["reached99PercentAtSeconds"] = Math.Round(reach, 3), ["maxStrafeSpeed"] = Math.Round(maxStrafe, 3), ["pass"] = maxForward >= target * 0.99 && maxForward <= target * 1.01 && maxStrafe >= target * 0.98 },
            ["friction"] = new JsonObject { ["stopSeconds"] = Math.Round(stopAt, 3), ["pass"] = stopAt > 0 && stopAt <= 1.2 },
            ["MOVE-03"] = new JsonObject { ["apexYards"] = Math.Round(apex, 3), ["airSeconds"] = Math.Round(airTime, 3), ["pass"] = apex >= 1.25 * 0.85 && apex <= 1.25 * 1.15 },
            ["stepUps"] = _body.StepUpCount,
            ["frames"] = new JsonObject { ["samples"] = sorted.Count, ["p50Ms"] = Math.Round(P(0.5), 2), ["p95Ms"] = Math.Round(P(0.95), 2), ["p99Ms"] = Math.Round(P(0.99), 2) },
            ["end"] = _samples.Count > 0 ? _samples[^1].DeepClone() : null,
            ["samples"] = new JsonArray(_samples.Select(s => (JsonNode)s.DeepClone()).ToArray()),
        };
        File.WriteAllText(Path.Combine(_root, "movement.json"), report.ToJsonString());
        GD.Print($"[m1-qa] forward {maxForward:F2} yd/s (99 % at {reach:F2} s), stop {stopAt:F2} s, apex {apex:F2} yd, strafe {maxStrafe:F2} yd/s, steps {_body.StepUpCount}; p50 {P(0.5):F2} ms p99 {P(0.99):F2} ms");
        GetTree().Quit(0);
    }
}
