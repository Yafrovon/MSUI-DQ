using System.Text.Json.Nodes;
using Arpg.Client.World;
using Fps.Client.Enemies;
using Fps.Client.Hud;
using Fps.Client.Player;
using Fps.Client.Qa;
using Fps.Client.Weapons;
using Fps.Client.World;
using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Fps.Core.Episode;
using Fps.Core.Loot;
using Fps.Core.Player;
using Fps.Core.Run;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client;

/// <summary>
/// The client's root and conductor: opens the baked world and the presentation packs, owns the
/// engine-free state (vitals, arsenal, run), stands the body at the entrance, builds the HUD, spawns
/// enemies and pickups, restores checkpoints on death, and hosts the QA fixtures. Rules live in
/// Fps.Core and FPS-LAW; this class wires them to Godot.
///
/// Flags (DEC-027): --m0-qa (load + screenshot), --m1-qa (movement fixture), --m1-shoot-qa (wand vs a
/// hound), --m2-qa (pickups, arsenal, status bar), --creature-qa=&lt;displayId&gt;, --seed=&lt;n&gt;, --debug.
/// </summary>
public partial class FpsGame : Node3D
{
    private const string WorldEnvVar = "FPS_WORLD";
    private const string DefaultWorld = "../_work/world/brd/world.json";

    private RegionScene? _region;
    private FpsLiquidWorld? _liquids;
    private bool _submerged;
    private readonly LavaContact _lavaContact = new();
    private string? _worldPath;
    private NavigationRegion3D? _navmesh;
    private PlayerBody? _body;
    private FlyCamera? _camera;
    private bool _flying;
    private WeaponRig? _rig;
    private PackSpellVisuals? _spellVisuals;
    private CreatureVisual? _creatures;
    private UiArt? _ui;
    private RegionPack? _items;
    private RegionCoords? _coords;
    private WeaponTable? _table;
    private PickupTable? _pickups;
    private EnemyRoster? _roster;
    private Episode? _episode;
    private EpisodeStage? _stage;
    private GameObjectVisual? _gameObjects;
    private BossBar? _bossBar, _secondBar;
    private Enemy? _boss;
    private readonly Dictionary<string, Encounter> _encounters = new();
    private readonly HashSet<string> _checkpointsTaken = new();
    private RunState? _run;
    private readonly Vitals _vitals = new();
    private readonly List<Enemy> _enemies = new();
    private readonly Dictionary<int, (string name, int quality)> _itemInfo = new();
    private Node3D? _fxRoot;
    private Node3D? _pickupRoot;
    private StatusBar? _statusBar;
    private HudMessages? _messages;
    private Crosshair? _crosshair;
    private ViewModel? _viewModel;
    private Label? _debug;
    private bool _debugVisible;
    private Checkpoint? _checkpoint;
    private bool _dead;
    private double _deadSince;

    private bool _qaM0, _qaM1, _qaShoot, _qaM2, _qaViewModel, _qaDeath, _qaM3, _qaNav, _qaInfight, _bakeNavmesh, _routeProbe, _qaM4;
    private int _creatureQa;
    private bool _qaInteractions;
    private bool _fixture;
    /// <summary>True when injected input drives the game; the title fixture keeps the player's own keys.</summary>
    public bool IsFixture=>_fixture&&!_titleQa;
    private string? _itemQa;
    private string? _doodadQa;
    private string? _qaRoot;
    private int _frames;
    private readonly List<double> _frameTimes = new();

    public Vitals Vitals => _vitals;
    /// <summary>Health lost to enemy attacks through the one funnel (fixtures read deltas; overheal rot is not damage).</summary>
    public int PlayerDamageTaken { get; private set; }
    public bool PlayerDead => _dead;
    public RunState? Run => _run;
    public EnemyRoster Roster => _roster!;
    public Episode? Episode => _episode;
    public EpisodeStage? Stage => _stage;
    public Enemy? Boss => _boss;
    /// <summary>The living boss of an encounter first: the Ring sends two under one key (DEC-093).</summary>
    public Enemy? BossFor(string? key)
    {
        Enemy? last = null;
        foreach (var arena in _arenas)
        {
            if (arena.encounter.Key != key) continue;
            last = arena.boss;
            if (GodotObject.IsInstanceValid(last) && !last.Dead) return last;
        }
        return last;
    }
    public IEnumerable<Door> DoorsFor(string? key) => _arenas.Where(a => a.encounter.Key == key).SelectMany(a => ArenaDoors(a.room));
    private string _routeEnd = "gerstahn";
    public RegionCoords? Coords => _coords;
    public PackSpellVisuals? SpellVisuals => _spellVisuals;
    public IReadOnlyList<Enemy> Enemies => _enemies;
    public ViewModel? ViewModel => _viewModel;
    public NavigationMesh? NavmeshResource => _navmesh?.NavigationMesh;
    public IEnumerable<Pickup> Pickups => _pickupRoot?.GetChildren().OfType<Pickup>() ?? Enumerable.Empty<Pickup>();
    private readonly Dictionary<Pickup, string> _secretPickups = new();

    private sealed record Checkpoint(Vector3 Feet, float Yaw, Arsenal.Snapshot Arsenal, int Health, int Armor, ArmorTier Tier);

    public override void _Ready()
    {
        string[] userArgs = OS.GetCmdlineUserArgs();
        _qaM0 = userArgs.Contains("--m0-qa");
        _qaM1 = userArgs.Contains("--m1-qa");
        _qaShoot = userArgs.Contains("--m1-shoot-qa");
        _qaM2 = userArgs.Contains("--m2-qa");
        _qaViewModel = userArgs.Contains("--viewmodel-qa");
        _qaDeath = userArgs.Contains("--death-qa");
        _qaM3 = userArgs.Contains("--m3-qa");
        _qaNav = userArgs.Contains("--nav-qa");
        _qaInfight = userArgs.Contains("--infight-qa");
        _bakeNavmesh = userArgs.Contains("--bake-navmesh");
        _routeProbe = userArgs.Contains("--route-probe");
        _qaM4 = userArgs.Contains("--m4-qa");
        if (userArgs.Contains("--m5-qa")) { _qaM4 = true; _routeEnd = "roccor"; }
        if (userArgs.Contains("--m6-qa")) { _qaM4 = true; _routeEnd = "grebmar"; }
        if (userArgs.Contains("--episode-qa")) { _qaM4 = true; _routeEnd = "dagran"; }
        if (userArgs.Contains("--m7-qa")) { _qaM4 = true; _routeEnd = "ring-of-law"; }
        if (_qaM4 && userArgs.FirstOrDefault(a => a.StartsWith("--until=")) is { } until) _routeEnd = until["--until=".Length..]; // stop a leg at one boss
        _qaInteractions = userArgs.Contains("--interactions-qa");
        _debugVisible = userArgs.Contains("--debug");
        _creatureQa = userArgs.Select(a => a.StartsWith("--creature-qa=") && int.TryParse(a["--creature-qa=".Length..], out int id) ? id : 0).FirstOrDefault(id => id > 0);
        ulong seed = userArgs.Select(a => a.StartsWith("--seed=") && ulong.TryParse(a["--seed=".Length..], out ulong s) ? s : 0UL).FirstOrDefault(s => s > 0);
        _itemQa = userArgs.FirstOrDefault(a => a.StartsWith("--item-qa="))?["--item-qa=".Length..];
        _doodadQa = userArgs.FirstOrDefault(a => a.StartsWith("--doodad-qa="))?["--doodad-qa=".Length..];
        bool fixture = userArgs.Contains("--encounter-qa") || userArgs.Contains("--campaign-qa") || userArgs.Contains("--hound-head-qa") || userArgs.Contains("--boss-upgrade-qa") || userArgs.Contains("--staff-qa") || userArgs.Contains("--shot-damage-qa") || userArgs.Contains("--loadout-qa") || userArgs.Contains("--pursuit-qa") || userArgs.Contains("--combat-feel-qa") || userArgs.Contains("--intensity-qa") || userArgs.Contains("--spell-art-qa") || userArgs.Contains("--boss-art-qa") || _qaM0 || _qaM1 || _qaShoot || _qaM2 || _qaViewModel || _qaDeath || _qaM3 || _qaNav || _qaInfight || _bakeNavmesh || _routeProbe || _qaM4 || _creatureQa > 0 || _itemQa is not null || _doodadQa is not null;
        fixture |= _qaInteractions || userArgs.Contains("--signature-qa") || userArgs.Contains("--weapon-audio-qa") || userArgs.Contains("--unlock-qa") || userArgs.Contains("--upgrade-qa") || userArgs.Contains("--arsenal-qa") || userArgs.Contains("--relief-qa");
        fixture |= userArgs.Contains("--presentation-qa");
        fixture |= userArgs.Contains("--chamber-qa");
        fixture |= userArgs.Contains("--performance-qa");
        fixture |= userArgs.Contains("--movement-qa");
        fixture |= userArgs.Contains("--profile-qa");
        fixture |= userArgs.Contains("--music-qa") || userArgs.Contains("--zone-qa") || userArgs.Contains("--chapter-qa") || userArgs.Contains("--film-qa") || userArgs.Contains("--swim-qa");
        _flowQa = userArgs.Contains("--flow-qa"); _titleQa = userArgs.Contains("--title-qa") || _flowQa;
        fixture |= _titleQa || userArgs.Contains("--crowd-qa");
        Enemy.GiveRoom = !(fixture && userArgs.Contains("--no-room")); // DEC-104: the control for comparing bot runs.
        _fixture=fixture;
        if (seed == 0) seed = fixture ? 1UL : (ulong)DateTime.UtcNow.Ticks;
        // DEC-027: fixtures measure, so they never cap; play never tears (Nico saw tearing, 2026-09-08; DEC-045), so the swap
        // chain waits for the refresh. --vsync=off|on|adaptive|mailbox overrides either.
        DisplayServer.WindowSetVsyncMode(fixture ? DisplayServer.VSyncMode.Disabled : DisplayServer.VSyncMode.Enabled);
        if (userArgs.FirstOrDefault(a => a.StartsWith("--vsync="))?["--vsync=".Length..] is { } vsync)
            DisplayServer.WindowSetVsyncMode(vsync switch { "off" => DisplayServer.VSyncMode.Disabled, "adaptive" => DisplayServer.VSyncMode.Adaptive, "mailbox" => DisplayServer.VSyncMode.Mailbox, _ => DisplayServer.VSyncMode.Enabled });
        GD.Print($"[fps] vsync {DisplayServer.WindowGetVsyncMode()} ({(fixture ? "fixture" : "play")})");

        VanillaWorldMaterials.Initialize();
        Conjuration.Prepare();MagicBullet.Prepare();
        RenderingServer.GlobalShaderParameterSet("wow_baked", 1f);
        RenderingServer.GlobalShaderParameterSet("wow_ambient", new Vector3(0.55f, 0.55f, 0.55f));
        RenderingServer.GlobalShaderParameterSet("wow_diffuse", new Vector3(0.45f, 0.45f, 0.45f));
        RenderingServer.GlobalShaderParameterSet("wow_sun", new Vector3(0f, 1f, 0f));
        RenderingServer.GlobalShaderParameterSet("wow_fog", new Vector3(0.02f, 0.01f, 0.01f));
        RenderingServer.GlobalShaderParameterSet("wow_fog_start", 400f);
        RenderingServer.GlobalShaderParameterSet("wow_fog_end", 900f);
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.01f, 0.005f, 0.005f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.3f, 0.28f, 0.26f),
                // PRES-06 / DEC-047: glow only where the frame is already brighter than white — the boosted unlit lamp crystals and
                // flames, additive spell effects — so a lamp reads as a light at distance and nothing else changes at rest.
                GlowEnabled = true, GlowHdrThreshold = 1.0f, GlowHdrScale = 2.0f, GlowIntensity = 0.8f, GlowStrength = 1.0f, GlowBloom = 0.0f,
                GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive, GlowNormalized = false,
            },
        });
        // Lamps are a few pixels tall at corridor range: the fine glow levels carry them, the coarse ones only the big emitters.
        Godot.Environment env = GetChild<WorldEnvironment>(GetChildCount() - 1).Environment!;
        env.SetGlowLevel(0, 1.0f); env.SetGlowLevel(1, 1.0f); env.SetGlowLevel(2, 0.8f); env.SetGlowLevel(4, 0.6f);

        string repo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));
        _table = WeaponTable.Load(File.ReadAllText(Path.Combine(repo, "data", "game", "weapons.json")));
        _pickups = PickupTable.Load(File.ReadAllText(Path.Combine(repo, "data", "game", "pickups.json")), _table);
        ChooseChapter(repo, userArgs);
        _roster = EnemyRoster.Load(File.ReadAllText(Path.Combine(repo, "data", "game", _chapter is null ? "roster.json" : "roster-alliance.json")));
        string episodePath = Path.Combine(repo, "data", "episodes", (_chapter?.Level ?? "ep1") + ".json");
        if (File.Exists(episodePath)) _episode = Episode.Load(File.ReadAllText(episodePath));
        string encounters = _chapter is null ? Path.Combine(repo, "data", "encounters") : Path.Combine(repo, "data", "encounters", "campaign");
        foreach (string file in Directory.Exists(encounters) ? Directory.GetFiles(encounters, "*.json") : Array.Empty<string>())
        {
            Encounter e = Encounter.Load(File.ReadAllText(file));
            if (_chapter is null || _episode?.Rooms.Any(r => r.Encounter == e.Key) == true) _encounters[e.Key] = e;
        }
        _run = new RunState(seed, _table);
        _table = _table.ForItems(_run.DisplayFor);
        LoadItemInfo(Path.Combine(repo, "data", "vmangos", "brd", "items.json"));
        if (_chapter is not null) LoadItemInfo(Path.Combine(repo, "data", "vmangos", _chapter.Snapshot, "items.json"));
        _pickups.ItemName = id => _itemInfo.TryGetValue(ItemOf(id), out var item) ? item.name : _table.Find(id)?.Name ?? id;

        string worldPath = _chapter is null ? ResolveWorldPath() : ZonePath(repo, _chapter);
        if (!fixture || _titleQa) { OpenTitle(worldPath); return; }
        if (!File.Exists(worldPath))
        {
            Fail($"World index not found: {worldPath}\nBake it: dotnet run --project src/Fps.PackBuilder -c Release -- global-wmo --client-data <Data> --output _work/world/brd --map BlackrockDepths");
            return;
        }
        try { LoadWorld(worldPath); }
        catch (Exception ex) { Fail($"World load failed: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}"); }
    }

    private static string ResolveWorldPath()
    {
        string? env = OS.GetEnvironment(WorldEnvVar);
        if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), DefaultWorld));
    }

    private void LoadItemInfo(string path)
    {
        if (!File.Exists(path)) return;
        foreach (JsonNode? node in JsonNode.Parse(File.ReadAllText(path))!.AsArray())
        {
            JsonObject o = node!.AsObject();
            _itemInfo[o["entry"]!.GetValue<int>()] = (o["name"]?.GetValue<string>() ?? "", o["quality"]?.GetValue<int>() ?? 1);
        }
    }

    // ── world ────────────────────────────────────────────────────────────────

    private void LoadWorld(string worldPath)
    {
        _worldPath = worldPath;
        NavQuery.Use(null); Fps.Client.Enemies.Enemy.ForgetNavigation();
        string worldRoot = Path.GetDirectoryName(worldPath)!;
        if (_chapter is not null) { LoadZone(_chapter); return; }
        JsonObject world = JsonNode.Parse(File.ReadAllText(worldPath))!.AsObject();
        JsonObject tile = world["tiles"]!.AsArray()[0]!.AsObject();
        string tileId = tile["id"]!.GetValue<string>();
        string packDirectory = tile["packDirectory"]?.GetValue<string>() ?? tileId;
        string objectRoot = Path.Combine(worldRoot, world["objectRoot"]?.GetValue<string>() ?? ".");
        _coords = new RegionCoords((float)tile["originPackX"]!.GetValue<double>(), (float)tile["originPackZ"]!.GetValue<double>());
        if (OS.GetCmdlineUserArgs().Contains("--music-qa")) { StartMusicQa(); return; }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        RegionPack pack = RegionPack.Open(Path.Combine(worldRoot, packDirectory), out string? error, objectRoot: objectRoot, verifyHashes: false)
            ?? throw new InvalidDataException(error ?? "pack open failed");
        var region = new RegionScene { Name = "Region" };
        AddChild(region);
        region.Load(pack, tileId);
        BuildSourceOccluder(region);
        VanillaWorldMaterials.Apply(region);
        _region = region;
        _liquids = new FpsLiquidWorld(); AddChild(_liquids); _liquids.Load(pack);
        if (!_bakeNavmesh && NavmeshBake.Load(worldPath, GetWorld3D().NavigationMap) is { } nav) { _navmesh = nav; AddChild(nav); }
        double loadMs = clock.Elapsed.TotalMilliseconds;
        LoadStep(.3);
        BuildPlay(worldRoot, region, world["map"]!.GetValue<string>(), region.SpawnPosition ?? region.Bounds.GetCenter(), region.SpawnFacing, loadMs, world);
    }

    /// <summary>Everything that stands in a loaded world whatever its shape: packs, the player, weapons, HUD, then play or a fixture.</summary>
    private void BuildPlay(string worldRoot, RegionScene region, string mapName, Vector3 spawn, float facing, double loadMs, JsonObject world)
    {
        _fxRoot = new Node3D { Name = "Effects" };
        _pickupRoot = new Node3D { Name = "Pickups" };
        AddChild(_fxRoot);
        AddChild(_pickupRoot);
        OpenPresentationPacks(worldRoot);
        LoadStep(.39);
        _spellVisuals?.PrepareAll(); // ENG-04: source assets resident before gameplay can fire a new kit.
        LoadStep(.44);

        _body = new PlayerBody { Name = "Player" };
        AddChild(_body);
        _body.Place(spawn + new Vector3(0f, 0.2f, 0f), facing);
        _camera = new FlyCamera { Name = "FlyCamera", Fov = 74f, Near = 0.05f, Far = 3000f, Current = false };
        AddChild(_camera);
        _camera.SetProcess(false);
        _camera.SetProcessUnhandledInput(false);

        _rig = new WeaponRig(_body, _table!, _spellVisuals, _fxRoot) { Name = "WeaponRig", DamagePlayer = DamagePlayer, HealPlayer = life => _vitals.Heal(life, overheal: false) };
        _body.AddChild(_rig);
        _run!.EquipStartingLoadout(_rig.Arsenal);
        _rig.Fired += OnShotFired;
        // DEC-110. Leave headroom for the impact, the layer and the preceding shot's tail.
        float GunTrim() => _rig.Arsenal.Active?.Family == "gun" ? -3f : 0f;
        _rig.FireSound = id => _audio?.WeaponFire((uint)id, GunTrim());
        _rig.ChannelSound = id => _audio?.WeaponChannel((uint)id);
        _rig.LayerSound = id => _audio?.WeaponLayer((uint)id, GunTrim());
        _rig.ImpactSound = (id, at) => _audio?.SourceCue((uint)id, at, -1);
        _rig.HitLanded += () => _crosshair?.HitConfirm();

        BuildHud();
        LoadStep(.46);
        CallDeferred(nameof(SettleOnFloor));
        GD.Print($"[fps] {mapName} loaded in {loadMs:F0} ms: {region.PlacementCount} placement(s), {region.CollisionBodyCount} collision bodies, {region.BoundTextureCount} textures; navmesh {(_navmesh is null ? "none" : $"{_navmesh.NavigationMesh?.GetPolygonCount()} polygons")}; spawn {spawn} facing {facing:F2}; seed {_run.Seed}; drop order {string.Join(" > ", _run.DropOrder)}");

        if (OS.GetCmdlineUserArgs().Contains("--zone-qa")) CallDeferred(nameof(StartZoneQa));
        else if (OS.GetCmdlineUserArgs().Contains("--chapter-qa")) CallDeferred(nameof(StartChapterQa));
        else if (OS.GetCmdlineUserArgs().Contains("--film-qa")) CallDeferred(nameof(StartFilmQa));
        else if (OS.GetCmdlineUserArgs().Contains("--swim-qa")) CallDeferred(nameof(StartSwimQa));
        if (_qaM0) StartM0Qa(world, region, loadMs, spawn, facing);
        if (_qaM1) CallDeferred(nameof(StartMovementQa));
        if (OS.GetCmdlineUserArgs().Contains("--signature-qa")) CallDeferred(nameof(StartSignatureQa));
        else if (OS.GetCmdlineUserArgs().Contains("--encounter-qa")) CallDeferred(nameof(StartEncounterQa));
        else if (OS.GetCmdlineUserArgs().Contains("--campaign-qa")) CallDeferred(nameof(StartCampaignQa));
        else if (_qaShoot) CallDeferred(nameof(StartShootQa));
        else if (_qaM2) CallDeferred(nameof(StartPickupQa));
        else if (_qaViewModel) CallDeferred(nameof(StartViewModelQa));
        else if (_qaDeath) CallDeferred(nameof(StartDeathQa));
        else if (_qaM3) CallDeferred(nameof(StartBestiaryQa));
        else if (_qaNav) CallDeferred(nameof(StartNavQa));
        else if (_qaInfight) CallDeferred(nameof(StartInfightQa));
        else if (_bakeNavmesh) CallDeferred(nameof(RunNavmeshBake));
        else if (_routeProbe) CallDeferred(nameof(StartRouteProbe));
        else if (_creatureQa > 0) CallDeferred(nameof(StartCreatureQa));
        else if (_itemQa is not null) CallDeferred(nameof(StartItemQa));
        else if (_doodadQa is not null) CallDeferred(nameof(StartDoodadQa));
        else if(OS.GetCmdlineUserArgs().Contains("--hound-head-qa"))CallDeferred(nameof(StartHoundHeadQa));
        else if(OS.GetCmdlineUserArgs().Contains("--crowd-qa")){CallDeferred(nameof(StageEpisode));CallDeferred(nameof(StartCrowdQa));}
        else if(OS.GetCmdlineUserArgs().Contains("--boss-upgrade-qa"))CallDeferred(nameof(StartBossUpgradeQa));
        else if(OS.GetCmdlineUserArgs().Contains("--upgrade-qa"))CallDeferred(nameof(StartUpgradeQa));
        else if(OS.GetCmdlineUserArgs().Contains("--arsenal-qa"))CallDeferred(nameof(StartArsenalQa));
        else if(OS.GetCmdlineUserArgs().Contains("--relief-qa"))CallDeferred(nameof(StartReliefQa));
        else if(OS.GetCmdlineUserArgs().Contains("--unlock-qa"))CallDeferred(nameof(StartUnlockQa));
        else if(OS.GetCmdlineUserArgs().Contains("--weapon-audio-qa"))CallDeferred(nameof(StartWeaponAudioQa));
        else if(OS.GetCmdlineUserArgs().Contains("--staff-qa"))CallDeferred(nameof(StartStaffQa));
        else if(OS.GetCmdlineUserArgs().Contains("--shot-damage-qa"))CallDeferred(nameof(StartShotDamageQa));
        else if(OS.GetCmdlineUserArgs().Contains("--loadout-qa"))CallDeferred(nameof(StartLoadoutQa));
        else if(OS.GetCmdlineUserArgs().Contains("--pursuit-qa"))CallDeferred(nameof(StartPursuitQa));
        else if(OS.GetCmdlineUserArgs().Contains("--combat-feel-qa"))CallDeferred(nameof(StartCombatFeelQa));
        else if(OS.GetCmdlineUserArgs().Contains("--intensity-qa"))CallDeferred(nameof(StartIntensityQa));
        else if(OS.GetCmdlineUserArgs().Contains("--spell-art-qa"))CallDeferred(nameof(StartSpellArtQa));
        else if(OS.GetCmdlineUserArgs().Contains("--boss-art-qa"))CallDeferred(nameof(StartBossArtQa));
        else if (_qaM4) CallDeferred(nameof(StartRouteQa));
        else if (_qaInteractions) CallDeferred(nameof(StartInteractionQa));
        else if (_creatures is not null && !_qaM1 && !OS.GetCmdlineUserArgs().Any(a => a is "--zone-qa" or "--chapter-qa" or "--film-qa" or "--swim-qa")) CallDeferred(nameof(StageEpisode));
        InitializeShell();
        if(OS.GetCmdlineUserArgs().Contains("--presentation-qa"))CallDeferred(nameof(StartPresentationQa));
        else if(OS.GetCmdlineUserArgs().Contains("--chamber-qa"))CallDeferred(nameof(StartChamberQa));
        else if(OS.GetCmdlineUserArgs().Contains("--performance-qa"))CallDeferred(nameof(StartPerformanceQa));
        else if(OS.GetCmdlineUserArgs().Contains("--movement-qa"))CallDeferred(nameof(StartSourceMovementQa));
        else if(OS.GetCmdlineUserArgs().Contains("--profile-qa"))CallDeferred(nameof(StartFrameProfileQa));
    }

    /// <summary>Preview one baked item model (models/vanilla/item/&lt;gearId&gt;) 2.5 yd ahead at eye height, screenshot, quit.</summary>
    private void StartItemQa()
    {
        string assetId = $"models/vanilla/item/{_itemQa}";
        if (_body is null || _items is null || !_items.Has(assetId)) { GD.PrintErr($"[fps] item {_itemQa} not in the pack"); GetTree().Quit(1); return; }
        string root = Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "_work", "item-qa");
        Directory.CreateDirectory(root);
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        Node3D model = PackGltf.LoadScene(_items.PathOf(assetId), _items.Root);
        VanillaWorldMaterials.Apply(model);
        AddChild(model);
        model.GlobalPosition = _body.Camera.GlobalPosition + forward * 2.5f - Vector3.Up * 0.3f;
        model.RotationDegrees = new Vector3(0f, 90f, 0f);
        var box = new Aabb();
        foreach (MeshInstance3D mesh in PackGltf.FindNodes<MeshInstance3D>(model)) box = box.Size == Vector3.Zero ? mesh.GetAabb() : box.Merge(mesh.GetAabb());
        GD.Print($"[fps] item qa {_itemQa}: aabb {box.Position} size {box.Size}, meshes {PackGltf.FindNodes<MeshInstance3D>(model).Count()}");
        var timer = GetTree().CreateTimer(0.8);
        timer.Timeout += () => { SaveScreenshot(Path.Combine(root, $"item-{_itemQa}.png")); GetTree().Quit(0); };
    }

    /// <summary>--doodad-qa=&lt;substring of the asset id&gt;: duplicate the first placed doodad whose source asset matches 3.5 yd
    /// ahead of the eye, print every surface's material (shader parameters, texture size, blend), screenshot, quit. Written for
    /// the lamp report of 2026-09-08 ("square yellow instead of light").</summary>
    private void StartDoodadQa()
    {
        if (_body is null || _region is null) { GetTree().Quit(1); return; }
        string root = Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "_work", "doodad-qa");
        Directory.CreateDirectory(root);
        Node3D? source = PackGltf.FindNodes<Node3D>(_region).FirstOrDefault(n => n.HasMeta("source_asset") && n.GetMeta("source_asset").AsString().Contains(_doodadQa!, StringComparison.OrdinalIgnoreCase));
        if (source is null) { GD.PrintErr($"[fps] no placed doodad matches '{_doodadQa}'"); GetTree().Quit(1); return; }
        string asset = source.GetMeta("source_asset").AsString();
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        var copy = (Node3D)source.Duplicate();
        AddChild(copy);
        copy.GlobalTransform = new Transform3D(Basis.Identity.Rotated(Vector3.Up, _body.Yaw + Mathf.Pi), _body.Camera.GlobalPosition + forward * 3.5f - Vector3.Up * 1.6f);
        int placedCount = PackGltf.FindNodes<Node3D>(_region).Count(n => n.HasMeta("source_asset") && n.GetMeta("source_asset").AsString() == asset);
        Godot.Environment? environment = GetChildren().OfType<WorldEnvironment>().FirstOrDefault()?.Environment;
        GD.Print($"[doodad-qa] {asset} (placed {placedCount} times); glow {(environment?.GlowEnabled == true ? $"on threshold {environment.GlowHdrThreshold} intensity {environment.GlowIntensity}" : "off")}; boost {VanillaWorldMaterials.EmissiveBoost}");
        foreach (MeshInstance3D mesh in PackGltf.FindNodes<MeshInstance3D>(copy))
        {
            if (mesh.Mesh is null) continue;
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                Material? m = mesh.GetActiveMaterial(i);
                string detail;
                if (m is ShaderMaterial sm)
                {
                    Texture2D? t = sm.GetShaderParameter("albedo_texture").As<Texture2D>();
                    string[] code = sm.Shader?.Code.Split('\n') ?? Array.Empty<string>();
                    detail = $"shader tex={(t is null ? "none" : $"{t.GetWidth()}x{t.GetHeight()}")} tint={sm.GetShaderParameter("tint").AsColor()} unlit={sm.GetShaderParameter("unlit").AsBool()} boost={sm.GetShaderParameter("emissive_boost").AsSingle()} vcol={sm.GetShaderParameter("use_vertex_color").AsBool()} fog={sm.GetShaderParameter("fog_policy").AsInt32()} mode=[{(code.Length > 1 ? code[1] : "")}]";
                }
                else if (m is StandardMaterial3D std)
                    detail = $"standard tex={(std.AlbedoTexture is { } t2 ? $"{t2.GetWidth()}x{t2.GetHeight()}" : "none")} transparency={std.Transparency} blend={std.BlendMode} shading={std.ShadingMode}";
                else detail = m?.GetType().Name ?? "null";
                GD.Print($"[doodad-qa]   {mesh.Mesh.ResourceName}/{i} '{m?.ResourceName}' aabb={mesh.GetAabb().Size} {detail}");
            }
        }
        _body.AimAt(copy.GlobalPosition + Vector3.Up * 1.8f);
        var timer = GetTree().CreateTimer(1.0);
        timer.Timeout += () => { SaveScreenshot(Path.Combine(root, $"doodad-{Path.GetFileName(asset)}.png")); GetTree().Quit(0); };
    }

    private void OpenPresentationPacks(string worldRoot)
    {
        string packs = Path.GetFullPath(Path.Combine(worldRoot, "..", "..", "packs"));
        string spells = Path.Combine(packs, "fps-spell-visuals");
        if (Directory.Exists(spells) && (_spellVisuals = PackSpellVisuals.Open(spells, out string? e1)) is null) GD.PrintErr($"[fps] spell visuals unavailable: {e1}");
        string creatures = Path.Combine(packs, "brd-creatures");
        if (Directory.Exists(creatures) && (_creatures = CreatureVisual.Open(creatures, out string? e2)) is null) GD.PrintErr($"[fps] creature pack unavailable: {e2}");
        string ui = Path.Combine(packs, "fps-ui");
        if (_ui is null && Directory.Exists(ui) && (_ui = UiArt.Open(ui, out string? e3)) is null) GD.PrintErr($"[fps] ui pack unavailable: {e3}");
        string items = Path.Combine(packs, "fps-items");
        if (Directory.Exists(items) && (_items = RegionPack.Open(items, out string? e4, verifyHashes: false)) is null) GD.PrintErr($"[fps] item pack unavailable: {e4}");
        _creatures?.ConfigureEquipment(_items,Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","data","game",_chapter is null?"equipment.json":"equipment-alliance.json"));
        string gameObjects = Path.Combine(packs, "fps-gameobjects");
        if (Directory.Exists(gameObjects) && (_gameObjects = GameObjectVisual.Open(gameObjects, out string? e5)) is null) GD.PrintErr($"[fps] gameobject pack unavailable: {e5}");
        GD.Print($"[fps] packs: spells {(_spellVisuals is null ? "no" : "yes")}, creatures {(_creatures is null ? "no" : "yes")}, ui {(_ui is null ? "no" : "yes")}, items {(_items is null ? "no" : "yes")}");
    }

    private void SettleOnFloor()
    {
        if (_region is null || _body is null) return;
        var space = GetWorld3D().DirectSpaceState;
        Vector3 from = _body.GlobalPosition + new Vector3(0f, 5f, 0f);
        var query = PhysicsRayQueryParameters3D.Create(from, from + new Vector3(0f, -60f, 0f), RegionScene.WorldLayer | RegionScene.TerrainLayer);
        var hit = space.IntersectRay(query);
        if (hit.Count > 0)
        {
            Vector3 floor = (Vector3)hit["position"];
            _body.Place(floor + new Vector3(0f, 0.05f, 0f), _body.Yaw);
            GD.Print($"[fps] floor under spawn at y={floor.Y:F2}");
        }
        else GD.PrintErr("[fps] no floor under the spawn point (raycast missed the WMO collision)");
        SaveCheckpoint();
    }

    // ── hud ──────────────────────────────────────────────────────────────────

    /// <summary>The episode in the world (LEVEL-01): every room's spawns, doors and pickups staged at once (ENG-04); bosses with their runners.</summary>
    private void StageEpisode()
    {
        if (_episode is null || _roster is null || _coords is null || _creatures is null || _pickups is null) { SpawnEntranceHounds(); return; }
        string repo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));
        _stage = _chapter is null ? new EpisodeStage(_episode, _roster, _coords, repo) : ZoneStage(repo);
        _episode = _stage.Episode;
        _stage.Stage(SpawnEnemyAt, PlaceDoor, (id, at, secret) => { if (_pickups.Find(id) is { } def) { var p = SpawnPickup(def, at, ceremony: def.Kind == PickupKind.Weapon); if (secret) _secretPickups[p] = $"pickup:{id}:{at}"; } });
        LoadStep(.6);
        foreach (Room room in _episode.Rooms)
        {
            if (room.Encounter is null || !_encounters.TryGetValue(room.Encounter, out Encounter? encounter)) continue;
            if (encounter.Champions.Length > 0) { StageRing(encounter, room); continue; }
            if (_run!.Defeated(encounter.Key)) continue;
            if (_board is not null && encounter.RevealScale.HasValue)
            {
                _finale = (room, encounter);
                if (!_board.Ready(encounter.Key)) continue;
            }
            StageBoss(room, encounter);
        }
        LoadStep(.75);
        PrepareDistrict();
        LoadStep(.85);
        if (_chapter is not null) { DressCity(); ResumeSaved(); }
        if (_chapter is not null)
        {
            Vector3 start = _coords.FromWorld(_chapter.Start[0], _chapter.Start[1], _chapter.Start[2]);
            var (left, moved) = _stage.SettleStranded(at => NavQuery.Joined(start, at), at => NavQuery.FloorOf(at, start));
            if (left + moved > 0) GD.Print($"[zone] out of reach: {left} left out, {moved} moved to where the player can come");
            PrepareKinds();
        }
        _stage.Populate(_body!.GlobalPosition, SpawnEnemyAt);
        SaveCheckpoint();
        GD.Print($"[fps] episode {_episode.Id}: {_episode.Rooms.Length} rooms, {_enemies.Count} enemies staged, {_stage.Doors.Count} doors, {Pickups.Count()} authored pickups, {Pickups.Count(p => p.Available)} active; starter {_run?.StartWeaponId}, ammo {_rig?.Arsenal.Active?.Ammo}");
    }

    private Enemy SpawnEnemyAt(EnemyRow row, Vector3 feet, float yaw, int seed)
    {
        var enemy=SpawnEnemy(row,feet,seed);enemy.SetSpawnFacing(yaw);return enemy;
    }

    private Door? PlaceDoor(RoomDoor rule, int display, Vector3 at, float yaw)
    {
        if (_gameObjects is null || !_gameObjects.Has(display)) { GD.PrintErr($"[fps] door display {display} is not in the gameobject pack"); return null; }
        var door = new Door(_gameObjects, display) { Guid = rule.Guid, Name = $"Door_{(rule.Guid > 0 ? rule.Guid.ToString() : rule.Name ?? display.ToString())}", DisplayName = rule.Name ?? "", RequiredKey = rule.Opens == "key" ? rule.Key : null };
        AddChild(door);
        door.GlobalPosition = at;
        door.Rotation = new Vector3(0f, yaw, 0f);
        door.LockedMessage += (_, text) => Message(text, HudMessages.Error);
        return door;
    }

    private void StageBoss(Room room, Encounter encounter)
    {
        JsonObject? spawn = room.EncounterGuid != 0 ? _stage!.Spawn(room.EncounterGuid) : _stage!.SpawnOfEntry(encounter.PrimaryEntry);
        if (spawn is null) throw new InvalidDataException($"{encounter.Key}: missing source spawn for {encounter.PrimaryEntry}");
        SpawnBoss(encounter, room, _stage.Position(spawn) + Vector3.Up * .2f, _stage.Yaw(spawn), spawn);
    }

    private void SpawnBoss(Encounter encounter, Room room, Vector3 feet, float yaw, JsonObject? source=null)
    {
        float scale = encounter.RevealScale ?? 1f;
        var row = new EnemyRow
        {
            Id = encounter.Key, Name = encounter.Name, Entry = encounter.PrimaryEntry, DisplayIds = source is null ? encounter.DisplayIds : new[]{source["model"]!.GetValue<int>()}, Archetype = EnemyArchetype.Boss,
            SourceEquipmentId=source?["equipment_id"]?.GetValue<int>(),
            Health = encounter.Health, SpeedFactor = encounter.SpeedFactor, DetectionRange = _board is null ? encounter.DetectionRange : _campaign!.SightYards, PainChance = 0f,
            CapsuleRadius = encounter.CapsuleRadius * scale, CapsuleHeight = encounter.CapsuleHeight * scale, EyeHeight = encounter.EyeHeight * scale, Attack = encounter.Melee, Drops = Array.Empty<string>(),
        };
        var runner = new EncounterRunner(encounter);
        var boss = new Enemy(row, _creatures!, _body!, DamagePlayer, Combatants, _spellVisuals, _fxRoot!, 777) { SpawnPoint = feet, Encounter = runner, ActivationReady = () => ReadyFor(encounter) };
        AddChild(boss);
        boss.GlobalPosition = feet;
        boss.SetSpawnFacing(yaw);
        BindVoice(boss);
        if(source is not null)_stage!.TrackSource(source["guid"]!.GetValue<int>(),boss);
        _enemies.Add(boss);
        _boss = boss;
        boss.BlockedHit += () => ExplainLock(encounter);
        boss.BossWoke += b =>
        {
            RefreshBossBar();
            Message(encounter.Name, HudMessages.Error);
            GD.Print($"[fps] {encounter.Key} woke at {(_body is null ? 0 : _body.GlobalPosition.DistanceTo(b.GlobalPosition)):F1} yd");
        };
        _arenas.Add((encounter, room, boss));
        boss.BossPhase += (b, phase, say) => { if (say is not null) Message(char.IsLower(say[0]) ? $"{encounter.Name} {say}" : $"{encounter.Name}: {say}", HudMessages.Error); GD.Print($"[fps] {encounter.Key} phase {phase} at {runner.Elapsed:F1} s"); };
        boss.BossCloset += (b, closet) =>
        {
            List<Enemy> released = _stage?.ReleaseCloset(closet, SpawnEnemyAt) ?? new List<Enemy>();
            GD.Print($"[fps] {encounter.Key} released closet {closet}: {released.Count}");
        };
        boss.Died += b => OnBossDied(encounter, room, b);
    }

    private readonly List<(Encounter encounter, Room room, Enemy boss)> _arenas = new();
    private readonly HashSet<string> _arenasLocked = new();
    /// <summary>ENC-03: the arena's gate closes behind the player — once the boss is awake and the player is inside
    /// (nearer the boss than the gate is), never in front of a player still outside.</summary>
    private void LockArenas()
    {
        if (_body is null) return;
        foreach ((Encounter encounter, Room room, Enemy boss) in _arenas)
        {
            if (!GodotObject.IsInstanceValid(boss) || boss.Dead || boss.Encounter is not { Woke: true }) continue;
            var doors = ArenaDoors(room).ToList();
            if (doors.Count == 0) continue;
            if (_arenasLocked.Contains(encounter.Key))
            {
                // ENC-03 safety net: a push or a step never leaves a living player outside a locked gate; it reopens and locks again on re-entry.
                bool outside = doors.All(door => GateSide(door, boss.SpawnPoint, _body.GlobalPosition) < -2f);
                if (outside) { foreach (Door door in doors) { door.Locked = true; door.OpenDoor(); } _arenasLocked.Remove(encounter.Key); GD.Print($"[fps] {encounter.Key}: the player is outside the locked gate; reopened"); }
                continue;
            }
            bool inside = doors.All(door => GateSide(door, boss.SpawnPoint, _body.GlobalPosition) > 1.5f && GateSide(door, boss.SpawnPoint, boss.GlobalPosition) > 1.5f);
            if (!inside) continue;
            foreach (Door door in doors) { door.Locked = true; door.CloseDoor(); }
            _arenasLocked.Add(encounter.Key);
            GD.Print($"[fps] {encounter.Key}: arena locked behind the player");
        }
    }

    private IEnumerable<Door> ArenaDoors(Room room)
    {
        if (_stage is null) yield break;
        var rules = room.Doors.Where(d => d.Opens == "encounter" && d.Encounter == room.Encounter).ToList();
        foreach ((int key, Door door) in _stage.Doors)
            if (rules.Any(r => (r.Guid > 0 && r.Guid == key) || (r.Guid == 0 && door.DisplayName == (r.Name ?? "")))) yield return door;
    }

    /// <summary>ENC-09 and ENC-08: the boss drops the run's next weapon with the loot ceremony plus its key, the arena unlocks, the checkpoint is saved.</summary>
    private void OnBossDied(Encounter encounter, Room room, Enemy boss)
    {
        if (_run is null || _pickups is null) return;
        Vector3 feet = boss.GlobalPosition;
        Vector3 toward = (_body!.GlobalPosition - feet) with { Y = 0f };
        toward = toward.LengthSquared() > 1e-3f ? toward.Normalized() : Vector3.Forward;
        if (room == _ringRoom && _ringChampions.Count(c => !GodotObject.IsInstanceValid(c) || c.Dead) < RingEvent.ChampionCount)
        {
            // DEC-093. The pair is one victory. The first to fall leaves ammunition for the second.
            foreach (string supply in new[] { "health-large", "mana-large" })
                if (_pickups.Find(supply) is { } refill) SpawnPickup(refill, feet + toward * .65f, ceremony: false);
            Message($"{encounter.Name} is dead. One champion remains.", HudMessages.Pickup);
            GD.Print($"[ring] {encounter.Name} fell first at {boss.Encounter?.Elapsed:F1} s");
            return;
        }
        _run.CountKill("boss:"+encounter.Key);
        string? weapon = _run.BossDefeated();
        var upgrade = _table!.UpgradeFrom(encounter.Key);
        if (_board is not null) { weapon = null; upgrade = null; Reward(encounter.Key, feet + toward * 1.5f); }
        // DEC-100. A first weapon still owed to a slot that a later one has taken would be a step back.
        if (weapon is not null && (_rig!.Arsenal.UpgradeOf(weapon) is not null || upgrade?.Weapon.Id == weapon)) weapon = null;
        if (weapon is not null) SpawnPickup(_pickups.Weapon(weapon), feet + toward * 1.5f, ceremony: true);
        if (upgrade is { } better)
            SpawnPickup(PickupTable.Upgrade(better.Weapon, better.Upgrade), room.Chest != 0 && _chest is not null ? _chest.GlobalPosition + Vector3.Up * .5f : feet + toward * 1.2f, ceremony: true);
        // Keep the supply cache on the death site even against a wall or a balcony edge.
        foreach (string drop in encounter.DeathDrops)
            if (_pickups.Find(drop) is { } def)
            {
                Vector3 at = feet + toward * .65f;
                if (def.Kind == PickupKind.Key) at = room.KeyAt.Length == 3 ? OnFloor(_stage!.WorldToRegion(room.KeyAt)) : at + toward.Cross(Vector3.Up) * .85f;
                SpawnPickup(def, at, ceremony: def.Kind == PickupKind.Key);
            }
        foreach (var rule in _episode!.Rooms.SelectMany(r => r.Doors).Where(d => d.Opens == "encounter" && (d.Until ?? d.Encounter) == encounter.Key))
            if (_stage!.Doors.TryGetValue(rule.Guid, out var arena)) { arena.Locked = false; arena.OpenDoor(); }
        AfterVictory(encounter, room);
        foreach (var rule in room.Doors.Where(d => d.Opens == "defeat" && d.Encounter == encounter.Key))
            if (_stage!.Doors.TryGetValue(rule.Guid, out var gate)) { gate.Locked = false; gate.OpenDoor(); }
        HideBossBars();
        Message($"{encounter.Name} is dead.", HudMessages.Pickup);
        RequestCheckpoint();
        if (_board is not null) { if (_board.Beaten(encounter.Key) is { } won) ObjectiveDone(won); }
        else if (encounter.RequiresAll) FinishEpisode();
        GD.Print($"[fps] {encounter.Key} died at {boss.Encounter?.Elapsed:F1} s; drops {weapon} upgrade {upgrade?.Upgrade.Name} + {string.Join(",", encounter.DeathDrops)}; phases {string.Join(" ", boss.Encounter?.PhaseLog.Select(p => $"{p.phase}@{p.at:F1}") ?? Array.Empty<string>())}");
    }

    /// <summary>ENC-08: a room flagged checkpoint asks for one save when the body reaches its door (boss rooms) or its waypoint. DEC-099: it is kept until the fight is over.</summary>
    private void TakeCheckpoints()
    {
        if (_episode is null || _stage is null || _body is null || !SafeCheckpoint()) return;
        foreach (Room room in _episode.Rooms)
        {
            if (!room.Checkpoint || _checkpointsTaken.Contains(room.Id)) continue;
            Vector3 at = room.Waypoint.Length == 3 ? _stage.WorldToRegion(room.Waypoint) : _body.GlobalPosition;
            if(room.CheckpointAt.Length==3)at=_stage.WorldToRegion(room.CheckpointAt);
            foreach (Door door in ArenaDoors(room)) at = door.GlobalPosition;
            if (_body.GlobalPosition.DistanceTo(at) > (room.Encounter is null ? 6f : 3.5f)) continue;
            _checkpointsTaken.Add(room.Id);
            RequestCheckpoint();
        }
        // Out of doors a hill is not a fall: there the place must only lead back to the chapter's start (DEC-108).
        if (_checkpointPending && Calm() && (_chapter is not null ? NavQuery.Joined(_body.GlobalPosition, _coords!.FromWorld(_chapter.Start[0], _chapter.Start[1], _chapter.Start[2]))
                : _checkpointOrigin == null || _body.GlobalPosition.Y >= _checkpointOrigin.Value.Y-8)
            && _body.GlobalPosition.DistanceTo(NavQuery.Floor(GetWorld3D().NavigationMap,_body.GlobalPosition)) < 1.6f)
        {
            SaveCheckpoint();
            _messages?.Show("Checkpoint", HudMessages.Info, quiet: true);
        }
    }

    private void BuildHud()
    {
        var layer = new CanvasLayer { Name = "Hud" };
        AddChild(layer);
        _viewModel = new ViewModel { Name = "ViewModel" };
        layer.AddChild(_viewModel);
        if (_rig is not null)
        {
            _rig.Fired += e => _viewModel.Kick(e.WeaponId == "starter-blunderbuss" && e.Mode == ModeSlot.Primary ? .65f : e.Archetype switch { ShotArchetype.Pellets => 1f, ShotArchetype.Rocket => 0.9f, ShotArchetype.Charge => 0.8f, _ => 0.68f }, e.Mode == ModeSlot.Secondary);
            _rig.CastPresenter = fx => _viewModel.PresentCast(fx); // DEC-044: the cast phase rides the weapon, in its own world
        }
        if (_ui is not null && _table is not null && _rig is not null && _run is not null)
        {
            _statusBar = new StatusBar(_ui, _table, () => _vitals, () => _rig.Arsenal, () => _run, () => _rig.LastInput, () => VoiceKey) { Name = "StatusBar" };
            layer.AddChild(_statusBar);
            _messages = new HudMessages(_ui) { Name = "Messages" };
            layer.AddChild(_messages);
            _bossBar = new BossBar(_ui) { Name = "BossBar" };
            layer.AddChild(_bossBar);
            _secondBar = new BossBar(_ui, 1) { Name = "SecondBossBar" };
            layer.AddChild(_secondBar);
        }
        _crosshair = new Crosshair { Name = "Crosshair" };
        layer.AddChild(_crosshair);
        _debug = new Label { Position = new Vector2(12, 12), Modulate = new Color(1f, 0.9f, 0.6f), Visible = _debugVisible };
        layer.AddChild(_debug);
        InitializeSound();
        MagicBullet.Smoke = _ui?.Texture("gun-smoke");
    }

    private void Message(string text, Color color) => _messages?.Show(text, color);

    /// <summary>The real item a slot shows: its upgrade once a later boss has forced one in (DEC-100), else what the run drew.</summary>
    internal int ItemOf(string weaponId) => _rig?.Arsenal.UpgradeOf(weaponId) ?? _run?.DisplayFor(weaponId) ?? 0;
    private int _viewItem;

    /// <summary>Keep the view model on the active weapon (WEAP-09) and feed it sway, bob and kicks (WEAP-11).</summary>
    private void UpdateViewModel(double delta)
    {
        if (_viewModel is null || _rig is null || _body is null || _run is null || _table is null || _filming) return;
        string? active = _rig.Arsenal.ActiveId;
        if (active is not null && (active != _viewModel.WeaponId || ItemOf(active) != _viewItem) && _table.Find(active) is { } w)
        {
            int entry = _viewItem = ItemOf(active);
            string assetId = $"models/vanilla/item/{w.Family}-{entry}";
            Node3D? model = null;
            if (_items is not null && _items.Has(assetId))
            {
                model = PackGltf.LoadScene(_items.PathOf(assetId), _items.Root);
                foreach (MeshInstance3D mesh in PackGltf.FindNodes<MeshInstance3D>(model)) mesh.Layers = 1; // its own world; layers are moot
            }
            var better = Array.Find(w.Upgrades, u => u.ItemEntry == entry);
            _viewModel.SetWeapon(active, w.Family, model, ViewModel.ScaleFor(w.Family) * (better?.ViewScale ?? 1f), better?.Glow is { } glow ? new Color(glow) : null);
        }
        _viewModel.Update(_flying ? Vector2.Zero : _body.ConsumedLookDelta, _body.State.HorizontalSpeed, _body.State.OnGround, delta);
        _viewModel.Visible = !_flying;
    }

    // ── state: damage, death, checkpoints ────────────────────────────────────

    private void DamagePlayer(float amount, Vector3 fromDirection)
    {
        if (_dead || EpisodeFinished) return;
        int lost = _vitals.TakeDamage((int)MathF.Ceiling(amount));
        if(lost>0 && _body is not null)_audio?.PlayerVoice("pain",_body.GlobalPosition);
        PlayerDamageTaken += lost;
        if (lost > 0 && _body is not null) _crosshair?.Damaged(fromDirection, _body.Camera.GlobalBasis);
        if (_vitals.Dead) Die();
    }

    private void Die()
    {
        _dead = true;
        if(_body is not null)_audio?.PlayerVoice("death",_body.GlobalPosition);
        _deadSince = Time.GetTicksMsec() / 1000.0;
        if (_body is not null) _body.InputEnabled = false;
        Message("You died.", HudMessages.Error);
        GD.Print("[fps] player died; checkpoint restore in 2 s");
    }

    // ── enemies and pickups ──────────────────────────────────────────────────

    private Enemy SpawnEnemy(EnemyRow row, Vector3 feet, int seed)
    {
        var enemy = new Enemy(row, _creatures!, _body!, DamagePlayer, Combatants, _spellVisuals, _fxRoot!, seed) { SpawnPoint = feet };
        AddChild(enemy);
        enemy.GlobalPosition = feet;
        BindVoice(enemy);
        enemy.Died += OnEnemyDied;
        _enemies.Add(enemy);
        return enemy;
    }

    /// <summary>Fixtures place enemies through here (same path as the game).</summary>
    public Enemy SpawnEnemyForFixture(EnemyRow row, Vector3 feet, int seed) => SpawnEnemy(row, feet, seed);

    /// <summary>Fixtures clear the stage between rows.</summary>
    public void RemoveEnemy(Enemy enemy)
    {
        _enemies.Remove(enemy);
        if (GodotObject.IsInstanceValid(enemy)) enemy.QueueFree();
    }

    public void ClearPickups()
    {
        foreach (Pickup p in Pickups.ToList()) if (GodotObject.IsInstanceValid(p)) p.QueueFree();
    }

    /// <summary>ENEMY-05: the kill is counted and the row's drop appears where the body fell, in the same tick.</summary>
    private void OnEnemyDied(Enemy enemy)
    {
        string body = _board is not null && enemy.SourceGuid != 0 ? $"spawn:{enemy.SourceGuid}" : $"enemy:{enemy.Row.Entry}:{enemy.SourceSeed}";
        string? recovery = _run?.CountKill(body, sparseHealing: _chapter?.Id is "northshire" or "elwynn");
        Vector3 fell = _coords?.ToWorld(enemy.SourceGuid != 0 ? enemy.SpawnPoint : enemy.GlobalPosition) ?? default; // where it stood guard, however far it chased
        if (_board is not null) foreach (var won in _board.Killed(enemy.Row.Entry, body, fell.X, fell.Y)) { RewardGoal(won, enemy.GlobalPosition + Vector3.Up * .2f); ObjectiveDone(won); RequestCheckpoint(); }
        if (_pickups is null || _rig is null) return;
        foreach (string dropId in recovery is null ? enemy.Row.Drops : enemy.Row.Drops.Append(recovery))
        {
            string id = dropId == "lowest-small" ? LowestSmallPickup() : dropId;
            if (_pickups.Find(id) is { } def)
            {
                if (def.KeyId is {} key && _run?.HasKey(key) == true) continue;
                if (def.Kind != PickupKind.Ammo || _rig.Arsenal.UsesAmmo(def.Ammo))
                    SpawnPickup(def, enemy.GlobalPosition, ceremony: false);
            }
            else GD.PrintErr($"[fps] {enemy.Row.Name} drop '{id}' is not in pickups.json");
        }
    }

    /// <summary>DEC-033: "whichever kind the player is lowest on" compares health against 100 and, for each
    /// held weapon's ammo kind, ammo against its cap; the lowest fraction wins (health when nothing else is held).</summary>
    private string LowestSmallPickup()
    {
        string best = "health-small";
        float lowest = _vitals.Health / (float)Vitals.HealthNormalMax;
        if (_rig is null || _table is null) return best;
        foreach (var w in _table.Weapons)
        {
            if (w.Ammo == AmmoKind.None || !_rig.Arsenal.Held.Contains(w.Id)) continue;
            int cap = _rig.Arsenal.AmmoCap(w.Ammo);
            float fraction = cap > 0 ? _rig.Arsenal.Ammo(w.Ammo) / (float)cap : 1f;
            if (fraction < lowest) { lowest = fraction; best = $"{w.Ammo.ToString().ToLowerInvariant()}-small"; }
        }
        return best;
    }

    private void OnShotFired(ShotEvent e)
    {
        if (_body is null) return;
        _audio?.PlayerVoice("attack",_body.GlobalPosition);
        if(e.Definition.Gun && _ui?.Texture("gun-smoke") is {} smoke)_viewModel?.EmitGunSmoke(smoke);
        foreach (Enemy enemy in _enemies)
            if (GodotObject.IsInstanceValid(enemy) && !enemy.Dead && enemy.GlobalPosition.DistanceTo(_body.GlobalPosition) <= 13f) enemy.Alert(); // ENEMY-08: sound wakes the room
    }

    /// <summary>M1's first enemies: the Bloodhound pack nearest the entrance, from the map-230 snapshot.</summary>
    private void SpawnEntranceHounds()
    {
        EnemyRow? hound = _roster?.Find("bloodhound");
        if (_creatures is null || _coords is null || hound is null || !_creatures.Has(hound.DisplayIds[0])) return;
        (float x, float y, float z)[] hounds = { (407.2f, -51.0f, -63.9f), (420.6f, -77.5f, -63.6f), (444.1f, -82.8f, -63.7f) };
        int seed = 1;
        foreach (var (x, y, z) in hounds) SpawnEnemy(hound, _coords.FromWorld(x, y, z) + Vector3.Up * 0.3f, seed++);
    }

    public Pickup SpawnPickup(PickupDefinition def, Vector3 feet, bool ceremony)
    {
        Node3D? model = null;
        int entry = def.ItemEntry;
        if (def.Kind == PickupKind.Weapon && def.WeaponId is not null && _run is not null && _table?.Find(def.WeaponId) is { } w)
        {
            entry = def.Upgrade ? def.ItemEntry : _run.DisplayFor(def.WeaponId);
            string assetId = $"models/vanilla/item/{w.Family}-{entry}";
            if (_items is not null && _items.Has(assetId))
            {
                model = PackGltf.LoadScene(_items.PathOf(assetId), _items.Root);
                VanillaWorldMaterials.Apply(model);
            }
        }
        Texture2D? icon = _ui?.ItemIcon(entry);
        Color quality = QualityColor(_itemInfo.TryGetValue(entry, out var info) ? info.quality : 1);
        string label = def.Kind == PickupKind.Weapon && _itemInfo.TryGetValue(entry, out var named) ? named.name : def.Label;
        var pickup = new Pickup(def with { Label = label }, Collect, model, icon, quality, ceremony)
        {
            PlaqueFont = _ui?.Font("friz"),
            Seeks = def.Upgrade ? () => _dead || _body is null ? null : _body.GlobalPosition + Vector3.Up * 1.1f : null,
            CanAppear = def.Kind switch
            {
                PickupKind.Ammo => () => _rig?.Arsenal.UsesAmmo(def.Ammo) == true,
                PickupKind.Key when def.KeyId != null => () => _run?.HasKey(def.KeyId) != true,
                _ => null
            },
        };
        _pickupRoot!.AddChild(pickup);
        pickup.GlobalPosition = feet;
        if (pickup.HasCard && pickup.Available)
        {
            Pickup? neighbour = _pickupRoot.GetChildren().OfType<Pickup>().FirstOrDefault(p =>
                p != pickup && !p.Collected && p.Available && p.HasCard &&
                MathF.Abs(p.CardAnchor.Y - feet.Y) < .3f &&
                new Vector2(p.CardAnchor.X - feet.X, p.CardAnchor.Z - feet.Z).LengthSquared() < .81f);
            pickup.ArrangeCardsWith(neighbour);
        }
        return pickup;
    }

    private PickupResult Collect(Pickup pickup)
    {
        if (_dead || _pickups is null || _rig is null || _run is null) return new PickupResult(false, "");
        PickupDefinition def = pickup.Definition;
        int healthBefore=_vitals.Health;
        PickupResult result = _pickups.Collect(def, _vitals, _rig.Arsenal, _run);
        if (result.Consumed)
        {
            if (def.Kind is PickupKind.Weapon or PickupKind.Key && _stage != null) RequestCheckpoint();
            Message(result.Message, def.Upgrade && _itemInfo.TryGetValue(def.ItemEntry, out var up) ? QualityColor(up.quality).Lerp(Colors.White, .45f) : HudMessages.Pickup);
            _audio?.PickupReaction(def.Kind==PickupKind.Weapon,def.Kind==PickupKind.Health && healthBefore<100);
            if (_secretPickups.TryGetValue(pickup, out string? secret)) DiscoverSecret(secret);
            GD.Print($"[fps] pickup: {result.Message}");
        }
        return result;
    }

    public static Color QualityColor(int quality) => quality switch
    {
        0 => new Color(0.62f, 0.62f, 0.62f), 2 => new Color(0.12f, 1f, 0f), 3 => new Color(0f, 0.44f, 0.87f),
        4 => new Color(0.64f, 0.21f, 0.93f), 5 => new Color(1f, 0.5f, 0f), _ => Colors.White,
    };

    // DEC-075: a distant awake patrol cannot own the HUD, and another boss dying
    // cannot erase the active local encounter's bar. Combat acquisition is unchanged.
    private Enemy? _displayedBoss;
    private void RefreshBossBar()
    {
        if(_body is null||_bossBar is null)return;
        var awake=_arenas.Where(a=>GodotObject.IsInstanceValid(a.boss)&&a.boss.Encounter is {Woke:true,Dead:false}
            && a.boss.GlobalPosition.DistanceTo(_body.GlobalPosition)<=60)
            .OrderBy(a=>a.boss.GlobalPosition.DistanceSquaredTo(_body.GlobalPosition)).ToArray();
        if(awake.Length==0){HideBossBars();return;}
        // DEC-093. Two champions keep the order they entered in, so the bars never swap while they circle.
        if(awake.Length>1 && awake[0].encounter.Key==awake[1].encounter.Key)awake=awake.Take(2).OrderBy(a=>a.boss.Id).ToArray();
        ShowBossBar(_bossBar,ref _displayedBoss,awake[0].encounter,awake[0].boss);
        if(awake.Length>1 && awake[0].encounter.Key==awake[1].encounter.Key)ShowBossBar(_secondBar,ref _secondBoss,awake[1].encounter,awake[1].boss);
        else {_secondBar?.Hide();_secondBoss=null;}
    }
    private Enemy? _secondBoss;
    private static void ShowBossBar(BossBar? bar,ref Enemy? shown,Encounter encounter,Enemy boss)
    {
        if(bar is null||ReferenceEquals(shown,boss)&&bar.Visible)return;
        shown=boss;
        bar.Show(()=>(encounter.Name,boss.Health/encounter.Health,boss.Encounter!.Invulnerable,!boss.Dead));
    }
    private void HideBossBars(){_bossBar?.Hide();_secondBar?.Hide();_displayedBoss=_secondBoss=null;}

    // ── frame ─────────────────────────────────────────────────────────────────

    public override void _Process(double delta)
    {
        _frames++;
        if (_frames > 5) _frameTimes.Add(delta * 1000.0);
        _vitals.Tick((float)delta);
        UpdateViewModel(delta);
        TurnGuide();
        UpdateSoundscape(delta);
        TickDressing((float)delta);
        if (_zoneSky is not null) _zoneSky.Submerged = _body?.Submerged == true && _film is null;
        if(_frames%12==0)RefreshBossBar();
        if (_debug is not null && _debug.Visible && _body is not null && _region is not null && _frames % 10 == 0)
        {
            Vector3 p = _flying && _camera is not null ? _camera.Position : _body.GlobalPosition;
            float yaw = _flying && _camera is not null ? _camera.Yaw : _body.Yaw;
            _debug.Text = $"{Engine.GetFramesPerSecond()} fps  {RenderingServer.GetCurrentRenderingMethod()}  {(_flying ? "FLY" : "BODY")}\n"
                + $"pos {p.X,8:F1} {p.Y,7:F1} {p.Z,8:F1}   yaw {Mathf.RadToDeg(yaw):F0}   speed {_body.State.HorizontalSpeed,5:F2} yd/s  {(_body.State.OnGround ? "ground" : "air")}  steps {_body.StepUpCount}\n"
                + $"{_region.PlacementCount} placements  {_region.CollisionBodyCount} bodies  draw {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}   enemies {_enemies.Count(e => !e.Dead)}/{_enemies.Count}  kills {_run?.Kills}\n"
                + (_rig is not null ? $"shots {_rig.ShotsFired} hits {_rig.HitsLanded}  seed {_run?.Seed}  drops {string.Join(">", _run?.DropOrder ?? Array.Empty<string>())}\n" : "")
                + "WASD run, Space jump, LMB/RMB/MMB fire, 1-9 wheel switch, F1 fly camera, F3 debug, Esc release, F12 screenshot";
        }
        if (_qaM0 && _frames == 120) FinishM0Qa();
    }

    /// <summary>World changes on death happen in the physics step (DEC-032): the body's teleport, the returned
    /// pickups and the enemy resets are then consistent in the same tick, and no area sees a stale transform.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (_filming) return;
        if (_zoneSky != null && _liquids != null && _body != null)
        {
            _liquids.BeginWakes((float)delta);
            _liquids.Wade(0, _body.GlobalPosition, _body.Yaw, 2.4f);
            foreach (var actor in _nearby)
                if (IsInstanceValid(actor) && !actor.Dead && actor.GlobalPosition.DistanceSquaredTo(_body.GlobalPosition) < 30 * 30)
                    _liquids.Wade(actor.Id, actor.GlobalPosition, actor.Rotation.Y, actor.Row.CapsuleHeight);
            _liquids.EndWakes();
        }
        if (_stage is not null && !EpisodeFinished) EpisodeSeconds += (float)delta;
        if (_dead && Time.GetTicksMsec() / 1000.0 - _deadSince >= 2.0) RestoreCheckpoint();
        if (_stage is not null && _body is not null && _run is not null && !_dead)
        {
            foreach (Door door in _stage.Doors.Values) door.Approach(_body, key => _run.HasKey(key), delta);
            TickCampaign((float)delta);
            TickChapter((float)delta);
            TakeCheckpoints();
            LockArenas();
            TickRing((float)delta);
            TickTomb((float)delta);
            // MOVE-07. Recover from a fall below all source floors, even outside an MLIQ quad.
            if (_body.GlobalPosition.Y < -150) { DamagePlayer(1000, Vector3.Up); return; }
            _submerged = _liquids?.InLava(_body.GlobalPosition, _submerged) == true;
            int lava = _lavaContact.Step(_submerged, (float)delta);
            if (lava > 0) DamagePlayer(lava, Vector3.Up);
            foreach (Room room in _episode!.Rooms.Where(r => r.Secret))
                if (_body.GlobalPosition.DistanceTo(_stage.WorldToRegion(room.Waypoint)) < 3f) DiscoverSecret(room.Id);
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key || (_body is null && key.Keycode != Key.F12)) return;
        switch (key.Keycode)
        {
            case Key.E:
                TryUseSwitch();
                break;
            case Key.F9 when !_dead && !EpisodeFinished && _worldState != null:
                _dead = true;
                _deadSince = -3;
                break;
            case Key.F12:
                SaveScreenshot(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "_work", $"screenshot-{DateTime.Now:HHmmss}.png"));
                break;
            case Key.F3:
                if (_debug is not null) _debug.Visible = !_debug.Visible;
                break;
            case Key.F1 when _body is not null && _camera is not null:
                _flying = !_flying;
                if (_flying) _camera.Place(_body.Camera.GlobalPosition, _body.Yaw);
                _camera.Current = _flying;
                _camera.SetProcess(_flying);
                _camera.SetProcessUnhandledInput(_flying);
                _body.Camera.Current = !_flying;
                _body.InputEnabled = !_flying;
                break;
        }
    }

    // DEC-053: gate ownership is a fixed half-plane. A moving boss cannot put a player
    // outside by walking closer to the gate (the old radial comparison did exactly that).
    private static float GateSide(Door door, Vector3 inside, Vector3 player)
    {
        Vector3 normal = (inside - door.GlobalPosition) with { Y = 0 };
        return ((player - door.GlobalPosition) with { Y = 0 }).Dot(normal.Normalized());
    }

    // ENC-04: explicit use within reach and sight; fixtures invoke this same action.
    public bool TryUseSwitch()
    {
        if (_stage is null || _body is null || _dead) return false;
        foreach ((string id, Door button) in _stage.Switches)
        {
            if (id == "ring-exit" && _ring?.State != Fps.Core.Encounters.RingState.Complete) continue;
            Vector3 aim = button.GlobalPosition + Vector3.Up;
            Vector3 to = aim - _body.Camera.GlobalPosition;
            if (to.Length() > 3.5f || to.Normalized().Dot(-_body.Camera.GlobalBasis.Z) < 0.65f) continue;
            using var ray = PhysicsRayQueryParameters3D.Create(_body.Camera.GlobalPosition, aim, RegionScene.WorldLayer | RegionScene.TerrainLayer);
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
            if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(aim) > 1.5f &&
                !(hit["collider"].AsGodotObject() is Node node && button.IsAncestorOf(node))) continue;
            var rule = _episode!.Rooms.SelectMany(r => r.Switches).Single(s => s.Id == id);
            if (rule.Key != null && !_run!.HasKey(rule.Key))
            {
                Message(_board is null ? "Find a Shadowforge Torch on a Flame Keeper" : $"{button.DisplayName} needs {KeyName(rule.Key)}", HudMessages.Error);
                return false;
            }
            if (_stage.ActivateSwitch(id))
            {
                GD.Print($"[fps] activated {id}");
                Message($"{button.DisplayName} activated.", HudMessages.Info);
                if (rule.Key != null) RequestCheckpoint();
                return true;
            }
        }
        return false;
    }

    private void DiscoverSecret(string id)
    {
        if (_run?.DiscoverSecret(id) == true) { Message("A secret is revealed", HudMessages.Pickup); GD.Print($"[fps] secret {id}"); }
    }

    private void SaveScreenshot(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"[fps] screenshot {path}");
    }

    private void Fail(string message)
    {
        GD.PrintErr("[fps] " + message);
        if (_debug is not null) { _debug.Visible = true; _debug.Text = message; }
        if (_qaM0 || _qaM1 || _qaShoot || _qaM2 || _qaViewModel || _qaDeath || _qaM3 || _qaNav || _qaInfight || _bakeNavmesh || _routeProbe || _qaM4 || _creatureQa > 0 || _itemQa is not null || _doodadQa is not null) GetTree().Quit(1);
    }

    // ── fixtures ─────────────────────────────────────────────────────────────

    private string QaRoot(string name)
    {
        string root = Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "_work", name, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        // Two runs that start in the same second would write into one folder, and one of them hangs.
        using var one = new System.Threading.Mutex(false, "fps-qa-root");
        try { one.WaitOne(); } catch (System.Threading.AbandonedMutexException) { }
        try { if (Directory.Exists(root)) root += "-" + System.Environment.ProcessId; Directory.CreateDirectory(root); }
        finally { one.ReleaseMutex(); }
        return root;
    }

    private void StartM0Qa(JsonObject world, RegionScene region, double loadMs, Vector3 spawn, float facing)
    {
        _qaRoot = QaRoot("m0-qa");
        File.WriteAllText(Path.Combine(_qaRoot, "load.json"), new JsonObject
        {
            ["map"] = world["map"]?.GetValue<string>(), ["loadMs"] = Math.Round(loadMs, 1), ["placements"] = region.PlacementCount,
            ["collisionBodies"] = region.CollisionBodyCount, ["boundTextures"] = region.BoundTextureCount, ["spawn"] = $"{spawn}", ["facing"] = facing,
            ["renderer"] = RenderingServer.GetCurrentRenderingMethod(), ["gpu"] = RenderingServer.GetVideoAdapterName(),
        }.ToJsonString());
    }

    private void FinishM0Qa()
    {
        if (_qaRoot is null) { GetTree().Quit(1); return; }
        SaveScreenshot(Path.Combine(_qaRoot, "entrance.png"));
        var sorted = _frameTimes.OrderBy(t => t).ToList();
        double P(double q) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
        File.WriteAllText(Path.Combine(_qaRoot, "frames.json"), new JsonObject
        {
            ["samples"] = sorted.Count, ["p50Ms"] = Math.Round(P(0.5), 2), ["p95Ms"] = Math.Round(P(0.95), 2), ["p99Ms"] = Math.Round(P(0.99), 2),
            ["drawCalls"] = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
            ["primitives"] = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
        }.ToJsonString());
        GD.Print($"[fps] m0 qa written to {_qaRoot}");
        GetTree().Quit(0);
    }

    private void StartMovementQa()
    {
        if (_body is null) return;
        string root = QaRoot("m1-qa");
        AddChild(new MovementQa(_body, root) { Name = "MovementQa" });
        GD.Print($"[fps] m1 movement fixture started, evidence in {root}");
    }

    private void StartShootQa()
    {
        if (_body is null || _rig is null || _creatures is null) { GD.PrintErr("[fps] shoot qa needs the body, rig and creature pack"); GetTree().Quit(1); return; }
        string root = QaRoot("m1-shoot-qa");
        Vector3 ahead = _body.GlobalPosition + (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized() * 10f;
        Enemy enemy = SpawnEnemy(_roster!.Find("bloodhound")!, ahead + Vector3.Up * 0.3f, 7);
        AddChild(new ShootQa(_body, _rig, enemy, () => _vitals.Health, root) { Name = "ShootQa" });
        GD.Print($"[fps] m1 shoot fixture started, evidence in {root}");
    }

    private void StartPickupQa()
    {
        if (_body is null || _rig is null || _pickups is null || _run is null) { GD.PrintErr("[fps] pickup qa needs the body, rig and tables"); GetTree().Quit(1); return; }
        string root = QaRoot("m2-qa");
        AddChild(new PickupQa(this, _body, _rig, _pickups, _run, root) { Name = "PickupQa" });
        GD.Print($"[fps] m2 pickup fixture started, evidence in {root}");
    }

    private void StartViewModelQa()
    {
        if (_body is null || _rig is null || _table is null) { GD.PrintErr("[fps] view-model qa needs the body, rig and table"); GetTree().Quit(1); return; }
        string root = QaRoot("viewmodel-qa");
        AddChild(new ViewModelQa(this, _body, _rig, _table, root) { Name = "ViewModelQa" });
        GD.Print($"[fps] view-model fixture started, evidence in {root}");
    }

    /// <summary>--bake-navmesh (DEC-036): bake the navmesh from the loaded world's colliders, write navmesh.res + navmesh.json beside world.json, quit.</summary>
    private void RunNavmeshBake()
    {
        if (_zone is not null) { BakeZoneNav(); return; }
        if (_region is null || _worldPath is null) { GetTree().Quit(1); return; }
        string savePath = NavmeshBake.PathBeside(_worldPath);
        GD.Print($"[navmesh] baking from {_region.CollisionBodyCount} collision bodies…");
        JsonObject receipt = NavmeshBake.Bake(_region, NavmeshBake.NewMesh(), savePath);
        receipt["world"] = _worldPath;
        receipt["bakedAtUtc"] = DateTime.UtcNow.ToString("O");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(_worldPath)!, "navmesh.json"), receipt.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[navmesh] {receipt["polygons"]} polygons, {receipt["vertices"]} vertices from {receipt["sourceTriangles"]} source triangles in {receipt["bakeMs"]} ms → {savePath} ({receipt["saveResult"]})");
        GetTree().Quit(receipt["saveResult"]?.GetValue<string>() == "Ok" ? 0 : 1);
    }

    private void StartRouteQa()
    {
        if (_body is null || _rig is null || _roster is null || _creatures is null || _episode is null) { GD.PrintErr("[fps] m4 qa needs the body, rig, roster, creature pack and ep1.json"); GetTree().Quit(1); return; }
        StageEpisode();
        string root = QaRoot(_routeEnd switch { "roccor" => "m5-qa", "grebmar" => "m6-qa", "ring-of-law" => "m7-qa", "dagran" => "episode-qa", _ => "m4-qa" });
        AddChild(new RouteQa(this, _body, _rig, root, _routeEnd) { Name = "RouteQa" });
        GD.Print($"[fps] m4 route fixture started, evidence in {root}");
    }

    public override void _ExitTree()
    {
        _spellVisuals?.Dispose();
        PackGltfCache.Clear();
        SpellMotion.ClearCache();
        MagicBullet.ClearCache();
        Conjuration.ClearCache();
        SpectralHound.ClearCache();
        FpsSpellAccent.ClearCache();
        // ENG-04. Finish pending RefCounted finalizers before Godot tears down
        // its C# bindings. A long run can leave thousands of transient effects.
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private void StartInteractionQa()
    {
        StageEpisode();
        AddChild(new InteractionQa(this, _body!, QaRoot("interactions-qa")));
    }

    private void StartRouteProbe()
    {
        if (_coords is null || _region?.SpawnPosition is not { } spawn) { GetTree().Quit(1); return; }
        string repo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));
        string root = QaRoot("route-probe");
        AddChild(new RouteProbe(this, _coords, spawn, repo, root) { Name = "RouteProbe" });
    }

    private void StartNavQa()
    {
        if (_body is null || _rig is null || _roster is null || _creatures is null) { GD.PrintErr("[fps] nav qa needs the body, rig, roster and creature pack"); GetTree().Quit(1); return; }
        string root = QaRoot("nav-qa");
        AddChild(new NavQa(this, _body, _rig, _roster, root) { Name = "NavQa" });
        GD.Print($"[fps] nav fixture started, evidence in {root}");
    }

    private void StartInfightQa()
    {
        if (_body is null || _rig is null || _roster is null || _creatures is null) { GD.PrintErr("[fps] infight qa needs the body, rig, roster and creature pack"); GetTree().Quit(1); return; }
        string root = QaRoot("infight-qa");
        AddChild(new InfightQa(this, _body, _rig, _roster, root) { Name = "InfightQa" });
        GD.Print($"[fps] infight fixture started, evidence in {root}");
    }

    private void StartBestiaryQa()
    {
        if (_body is null || _rig is null || _pickups is null || _run is null || _creatures is null || _roster is null) { GD.PrintErr("[fps] bestiary qa needs the body, rig, tables and creature pack"); GetTree().Quit(1); return; }
        string root = QaRoot("m3-qa");
        AddChild(new BestiaryQa(this, _body, _rig, _roster, root) { Name = "BestiaryQa" });
        GD.Print($"[fps] m3 bestiary fixture started, evidence in {root}");
    }

    private void StartDeathQa()
    {
        if (_body is null || _rig is null || _pickups is null || _run is null || _creatures is null) { GD.PrintErr("[fps] death qa needs the body, rig, tables and creature pack"); GetTree().Quit(1); return; }
        string root = QaRoot("death-qa");
        AddChild(new DeathQa(this, _body, _rig, _pickups, _run, root) { Name = "DeathQa" });
        GD.Print($"[fps] death fixture started, evidence in {root}");
    }

    /// <summary>--creature-qa=&lt;displayId&gt;: four copies of the display 4 yd ahead, each turned 0/90/180/270° about up after
    /// Basis.LookingAt(toward the body), left to right, so the model's own forward axis can be read off one capture
    /// (the variant that faces the camera). Screenshot, quit.</summary>
    /// <summary>DEC-105. Stand, then the death half way and at rest: parts that swap by clip are swapped in the right one.</summary>
    private async void FinishCreatureQa(string root, List<Node3D> models)
    {
        async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        void Report(string at) => GD.Print($"[creature-qa] {_creatureQa} {at}: drawn {string.Join(" ", PackGltf.FindNodes<MeshInstance3D>(models[0]).Select(m => (m.Visible ? "" : "-") + m.Mesh.SurfaceGetMaterial(0)?.ResourceName.Split("__")[1].Split('_')[0]))}");
        await Wait(1); Report("Stand"); SaveScreenshot(Path.Combine(root, $"creature-{_creatureQa}.png"));
        foreach (Node3D model in models) CreatureVisual.Play(model, "Death", loop: false, restart: true);
        await Wait(.6); Report("dying"); SaveScreenshot(Path.Combine(root, $"creature-{_creatureQa}-dying.png"));
        await Wait(CreatureVisual.ClipLength(models[0], "Death") + .3); Report("dead"); SaveScreenshot(Path.Combine(root, $"creature-{_creatureQa}-dead.png"));
        GetTree().Quit(0);
    }

    private void StartCreatureQa()
    {
        if (_body is null || _creatures is null || !_creatures.Has(_creatureQa)) { GD.PrintErr($"[fps] creature {_creatureQa} not in the pack"); GetTree().Quit(1); return; }
        string root = Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "_work", "creature-qa");
        Directory.CreateDirectory(root);
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        Vector3 right = forward.Cross(Vector3.Up);
        float scale = _creatures.Scale(_creatureQa);
        // Four of one creature, far enough apart that nobody's arm lies over a neighbour (DEC-105).
        var first = _creatures.Instantiate(_creatureQa);
        float gap = Mathf.Max(2.2f, PackGltf.FindNodes<MeshInstance3D>(first).Select(m => m.GetAabb().Size.Z * scale * 1.1f).DefaultIfEmpty(2.2f).Max());
        var models = new List<Node3D>();
        for (int k = 0; k < 4; k++)
        {
            Node3D model = k == 0 ? first : _creatures.Instantiate(_creatureQa);
            AddChild(model);
            Vector3 at = _body.GlobalPosition + forward * Mathf.Max(5f, gap * 2.2f) + right * ((k - 1.5f) * gap);
            Vector3 toBody = (_body.GlobalPosition - at) with { Y = 0f };
            Basis look = Basis.LookingAt(toBody.Normalized(), Vector3.Up) * new Basis(Vector3.Up, Mathf.DegToRad(90f * k));
            model.GlobalTransform = new Transform3D(look.Scaled(Vector3.One * scale), at);
            VanillaWorldMaterials.Apply(model);
            CreatureVisual.Play(model, "Stand", loop: true);
            models.Add(model);
        }
        GD.Print($"[fps] creature qa {_creatureQa}: variants left→right turn 0°, 90°, 180°, 270° after LookingAt(body); wowPath {_creatures.WowPath(_creatureQa)}");
        _body.AimAt(_body.GlobalPosition + forward * 5f + Vector3.Up * 0.9f);
        if (_viewModel is not null) _viewModel.Visible = false;
        FinishCreatureQa(root, models);
    }
}
