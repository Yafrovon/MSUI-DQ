using System.Text.Json;
using Arpg.Client.World;
using Arpg.Core;
using Godot;

namespace Fps.Client.World;

/// <summary>PRES-01, DEC-106: the zone's own daylight. Sun, ambient, fog and sky bands come from the client's Light tables at the
/// player's place and the chapter's hour. A named sky (the Scourge storm) lays its own values over them.</summary>
public partial class ZoneSky : Node
{
    private ExteriorLightCatalog _lights = null!;
    private int _map;
    private float _hour, _clock, _flashIn = 3, _flash;
    private ShaderMaterial _sky = null!;
    private Godot.Environment _environment = null!;
    private RegionCoords _coords = null!;
    private readonly RandomNumberGenerator _random = new() { Seed = 7 };
    public Func<Vector3>? Eye { get; set; }
    public bool Storm { get; private set; }
    /// <summary>DEC-110: crossfade the local light tables to late evening when the chapter boss appears.</summary>
    public bool Dusk { get; set; }
    public FpsLiquidWorld? Water { get; set; }
    private float _dusk;
    /// <summary>Where the storm turns and glows from, region space (the necropolis).</summary>
    public Vector3? StormCentre { get; set; }
    public float FogEnd { get; private set; } = 500;
    public Action? Thunder { get; set; }
    /// <summary>MOVE-08: the eye is under water. The world closes in, in the colour of that water by this light.</summary>
    public bool Submerged { get; set; }
    private bool _wasSubmerged;

    public static ZoneSky Open(string worldRoot, int map, float hour, string? named, RegionCoords coords, Godot.Environment environment)
    {
        var sky = new ZoneSky
        {
            Name = "ZoneSky", _map = map, _hour = hour, _coords = coords, _environment = environment, Storm = named == "scourge-storm",
            _lights = JsonSerializer.Deserialize<ExteriorLightCatalog>(File.ReadAllText(Path.Combine(worldRoot, "exterior-lighting.json")))!,
            _sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/zone_sky.gdshader") },
        };
        var noise = new FastNoiseLite { Seed = 11, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = .009f, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 6, FractalGain = .52f };
        using (Image image = noise.GetSeamlessImage(512, 512)) { image.GenerateMipmaps(); sky._sky.SetShaderParameter("clouds", ImageTexture.CreateFromImage(image)); }
        environment.BackgroundMode = Godot.Environment.BGMode.Sky;
        environment.Sky = new Sky { SkyMaterial = sky._sky, ProcessMode = Sky.ProcessModeEnum.Realtime, RadianceSize = Sky.RadianceSizeEnum.Size256 };
        environment.FogEnabled = false;
        return sky;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Storm) Lightning(dt);
        float before = _dusk;
        _dusk = Mathf.MoveToward(_dusk, Dusk ? 1 : 0, dt / 2.5f);
        if ((_clock -= dt) > 0 && Submerged == _wasSubmerged && before == _dusk) return;
        _clock = .5f; _wasSubmerged = Submerged;
        Apply(Eye?.Invoke() ?? Vector3.Zero);
    }

    private void Lightning(float dt)
    {
        _flash = Math.Max(0, _flash - dt * 2.6f);
        if ((_flashIn -= dt) < 0)
        {
            _flashIn = _random.RandfRange(4, 11); _flash = _random.RandfRange(.7f, 1.2f);
            float a = _random.Randf() * Mathf.Tau, r = _random.RandfRange(.4f, 2.6f);
            _sky.SetShaderParameter("flash_at", new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            Thunder?.Invoke();
        }
        // A flash flickers: it lights the clouds, not the street.
        _sky.SetShaderParameter("flash", _flash * (.6f + .4f * Mathf.Sin(Time.GetTicksMsec() * .05f)));
    }

    public void Apply(Vector3 region)
    {
        var at = new System.Numerics.Vector3(region.X + _coords.OriginX, region.Y, region.Z + _coords.OriginZ);
        var s = _lights.Resolve(_map, at, _hour);
        const float night = 22f;
        var evening = _dusk > 0 ? _lights.Resolve(_map, at, night) : s;
        Vector3 C(int i)
        {
            var a = s.Colors[i]; var b = evening.Colors[i];
            return new Vector3(a[0], a[1], a[2]).Lerp(new Vector3(b[0], b[1], b[2]), _dusk);
        }
        Water?.SetColors(C(14), C(15), C(16), C(17));
        var sun = VanillaDayNight.Direction(_hour);
        Vector3 ambient = C(1), diffuse = C(0) * (_lights.DirectionalIntensity?.Sample(_hour)[0] ?? 1f), fog = C(7), toSun = new(sun.X, sun.Y, sun.Z);
        float start = Mathf.Lerp(s.FogStart, evening.FogStart, _dusk), end = Mathf.Lerp(s.FogEnd, evening.FogEnd, _dusk);
        if (_dusk > 0)
        {
            var moon = VanillaDayNight.Direction(night);
            toSun = toSun.Slerp(new Vector3(moon.X, moon.Y, moon.Z), _dusk);
            diffuse = C(0) * Mathf.Lerp(_lights.DirectionalIntensity?.Sample(_hour)[0] ?? 1f, _lights.DirectionalIntensity?.Sample(night)[0] ?? 1f, _dusk);
        }
        if (Storm)
        {
            // Stormwind under the necropolis: little light, all of it cold, from the thing overhead; smoke and plague close the streets.
            ambient = new(.250f, .285f, .300f); diffuse = new(.300f, .345f, .235f); fog = new(.052f, .066f, .058f);
            start = 18; end = 235;
            if (StormCentre is { } c) { toSun = (c - region).Normalized(); toSun = (toSun + Vector3.Up * .55f).Normalized(); _sky.SetShaderParameter("storm_from", toSun with { Y = Math.Max(.12f, toSun.Y) }); }
        }
        if (Submerged) { fog = new(ambient.X * .18f, ambient.Y * .46f, ambient.Z * .52f); start = 0; end = 42; }
        FogEnd = Math.Max(start + 1, end);
        RenderingServer.GlobalShaderParameterSet("wow_baked", Storm ? .34f : 1f);
        RenderingServer.GlobalShaderParameterSet("wow_sun", toSun);
        RenderingServer.GlobalShaderParameterSet("wow_ambient", ambient);
        RenderingServer.GlobalShaderParameterSet("wow_diffuse", diffuse);
        RenderingServer.GlobalShaderParameterSet("wow_fog", fog);
        RenderingServer.GlobalShaderParameterSet("wow_fog_start", start);
        RenderingServer.GlobalShaderParameterSet("wow_fog_end", FogEnd);
        _environment.AmbientLightColor = new Color(ambient.X, ambient.Y, ambient.Z);
        _sky.SetShaderParameter("storm", Storm ? 1f : 0f);
        _sky.SetShaderParameter("fog", fog); _sky.SetShaderParameter("sun_dir", toSun);
        if (Storm) { foreach (string band in new[] { "top", "middle", "band1", "band2", "smog" }) _sky.SetShaderParameter(band, fog); return; }
        _sky.SetShaderParameter("top", C(2)); _sky.SetShaderParameter("middle", C(3)); _sky.SetShaderParameter("band1", C(4));
        _sky.SetShaderParameter("band2", C(5)); _sky.SetShaderParameter("smog", C(6)); _sky.SetShaderParameter("sun_color", C(9));
        _sky.SetShaderParameter("cloud_light", C(9)); _sky.SetShaderParameter("cloud_dark", C(11)); _sky.SetShaderParameter("cloud_density", Mathf.Lerp(s.Scalars[3], evening.Scalars[3], _dusk));
    }
}
