using System.Text.Json.Nodes;
using Arpg.Client.World;
using Fps.Client.Player;
using Fps.Client.World;
using Fps.Core.Campaign;
using Godot;

namespace Fps.Client;

/// <summary>DEC-106: a chapter of the campaign is an open 1.12 zone or a tiled dungeon, loaded whole behind the curtain (ENG-04).</summary>
public partial class FpsGame
{
    private CampaignDefinition? _campaign;
    private Chapter? _chapter;
    private ZoneWorld? _zone;
    private ZoneSky? _zoneSky;
    /// <summary>Set before the scene reloads: the chapter to open next.</summary>
    private static string? _nextChapter;

    public Chapter? Chapter => _chapter;
    public ZoneWorld? Zone => _zone;
    /// <summary>The client's own loading screen for where the player is going.</summary>
    public string LoadingArt => _chapter?.Id switch { null => "loading-brd", "deadmines" => "loading-deadmines", "stormwind" => "loading-scourge", _ => "loading-azeroth" };

    /// <summary>Beside Blackrock Depths' own world: a build put elsewhere (FPS_WORLD) carries the campaign's worlds with it.</summary>
    private static string ZonePath(string repo, Chapter chapter)
    {
        string worlds = System.Environment.GetEnvironmentVariable(WorldEnvVar) is { Length: > 0 } set && Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(set))) is { } beside ? beside : Path.Combine(repo, "_work", "world");
        return Path.Combine(worlds, chapter.World, "world.json");
    }

    private void ChooseChapter(string repo, string[] args)
    {
        string file = Path.Combine(repo, "data", "campaign", "alliance.json");
        if (!File.Exists(file)) return;
        _campaign = CampaignDefinition.Load(File.ReadAllText(file));
        // Explicit chapter selection is a fixture tool. Normal play follows the saved road.
        string? id = _nextChapter ?? (_fixture ? args.FirstOrDefault(a => a.StartsWith("--chapter="))?["--chapter=".Length..] : null);
        _nextChapter = null;
        if (id is null) return;
        _chapter = _campaign.Find(id) ?? throw new ArgumentException($"no chapter '{id}' in {file}");
    }

    private void LoadZone(Chapter chapter)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string worldRoot = Path.GetDirectoryName(_worldPath)!;
        _zone = new ZoneWorld { Name = "Zone" };
        AddChild(_zone);
        _zone.Load(_worldPath!, CampaignDefinition.TileSet(chapter.Tiles), chapter.Without, at => LoadStep(.02 + at * .24));
        _coords = _zone.Coords;
        _region = _zone.Base;
        _liquids = new FpsLiquidWorld(); AddChild(_liquids);
        _liquids.Load(_zone.LiquidRoot, _zone.TileSet, _coords.OriginX, _coords.OriginZ);
        _zoneSky = ZoneSky.Open(worldRoot, chapter.Map, chapter.Hour, chapter.Sky, _coords, GetChildren().OfType<WorldEnvironment>().First().Environment!);
        _zoneSky.Water = _liquids;
        AddChild(_zoneSky);
        Vector3 start = _coords.FromWorld(chapter.Start[0], chapter.Start[1], chapter.Start[2]);
        _zoneSky.Apply(start);
        if (!_bakeNavmesh && ZoneNav.Load(_worldPath!, chapter.Id, GetWorld3D().NavigationMap) is { } nav)
        {
            var laid = System.Diagnostics.Stopwatch.StartNew();
            NavQuery.Use(nav);
            GD.Print($"[zone] floor: {NavQuery.Graph!.Polygons} polygons, {NavQuery.Graph.Joins} seams, {NavQuery.Graph.Islands} islands in {laid.ElapsedMilliseconds} ms");
            // The engine's own map is only built to be compared with.
            if (OS.GetCmdlineUserArgs().Contains("--compare-nav")) AddChild(nav); else nav.Free();
        }
        else if (!_bakeNavmesh) GD.PrintErr($"[zone] {chapter.Id} has no navigation; run --bake-navmesh --chapter={chapter.Id}");
        BuildEdges(chapter);
        double ms = clock.Elapsed.TotalMilliseconds;
        LoadStep(.3);
        BuildPlay(worldRoot, _zone.Base, chapter.Name, start, RegionCoords.YawFromFacing(chapter.Facing), ms, new JsonObject { ["map"] = chapter.Name });
        _zoneSky.Eye = () => GetViewport().GetCamera3D()?.GlobalPosition ?? start;
        _body!.Water = _liquids.WaterOver; Fps.Client.Enemies.Enemy.Water = _liquids.WaterOver;
        _body.Camera.Far = Math.Max(600, _zoneSky.FogEnd + 60);
    }

    /// <summary>The play box in region space.</summary>
    private Rect2 PlayArea(Chapter c)
    {
        Vector3 a = _coords!.FromWorld(c.Play[0], c.Play[2], 0), b = _coords.FromWorld(c.Play[1], c.Play[3], 0);
        return new Rect2(Math.Min(a.X, b.X), Math.Min(a.Z, b.Z), Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));
    }

    /// <summary>Four walls only the player feels, where the mountains, the river and the sea do not already stop them.</summary>
    private void BuildEdges(Chapter c)
    {
        Rect2 area = PlayArea(c);
        var body = new StaticBody3D { Name = "ZoneEdge", CollisionLayer = PlayerBody.ZoneEdgeLayer, CollisionMask = 0 };
        // DEC-110. Explicit local slabs span the entire play box, including its corners.
        // An origin-centred WorldBoundaryShape3D could miss the road on remote terrain tiles.
        const float depth = 8;
        Vector2 centre = area.GetCenter();
        void Wall(float x, float z, float width, float length) => body.AddChild(new CollisionShape3D
        {
            Position = new Vector3(x, 0, z),
            Shape = new BoxShape3D { Size = new Vector3(width, 2048, length) },
        });
        Wall(area.Position.X - depth / 2, centre.Y, depth, area.Size.Y + depth * 2);
        Wall(area.End.X + depth / 2, centre.Y, depth, area.Size.Y + depth * 2);
        Wall(centre.X, area.Position.Y - depth / 2, area.Size.X, depth);
        Wall(centre.X, area.End.Y + depth / 2, area.Size.X, depth);
        AddChild(body);
    }

    // Test the player's own movement mask above the terrain, without moving the player or touching a save.
    private bool EdgesHold()
    {
        Rect2 area = PlayArea(_chapter!);
        Vector2 centre = area.GetCenter();
        bool Stops(float x, float z, Vector3 outward)
        {
            var start = new Transform3D(Basis.Identity, new Vector3(x, 500, z) - outward * 4);
            using var hit = new KinematicCollision3D();
            return _body!.TestMove(start, outward * 8, hit) && hit.GetCollider() == GetNode<StaticBody3D>("ZoneEdge")
                && hit.GetNormal().Dot(-outward) > .99f;
        }
        bool left = Stops(area.Position.X, centre.Y, Vector3.Left), right = Stops(area.End.X, centre.Y, Vector3.Right);
        bool front = Stops(centre.X, area.Position.Y, Vector3.Forward), back = Stops(centre.X, area.End.Y, Vector3.Back);
        GD.Print($"[edges] {_chapter!.Id} left {left}, right {right}, front {front}, back {back}");
        return left && right && front && back;
    }

    private Node3D? _kinds;
    /// <summary>ENG-04, DEC-107. Outdoors the enemies come forward as the player walks, so the first of each kind used to read its
    /// model and its weapon in the middle of play (up to 80 ms). One of each is made behind the loading screen, and stands far
    /// below the ground for half a second, which is when the renderer compiles its materials.</summary>
    private void PrepareKinds()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew(); int kinds = 0;
        _kinds = new Node3D { Name = "Kinds" }; AddChild(_kinds);
        foreach (Fps.Core.Enemies.EnemyRow row in _stage!.Kinds())
        {
            if (!_creatures!.Has(row.DisplayIds[0])) continue;
            Node3D model = _creatures.Instantiate(row.DisplayIds[0]); _creatures.Equip(model, row);
            _kinds.AddChild(model); model.Position = new Vector3(kinds % 8 * 3, 0, kinds / 8 * 3); kinds++;
        }
        // DEC-110: the finale has no actor yet. Warm its source model before the player can trigger it.
        if (_finale is { } finale && _stage.Spawn(finale.Room.EncounterGuid) is { } source)
        {
            Node3D model = _creatures!.Instantiate(source["model"]!.GetValue<int>());
            _kinds.AddChild(model);
            model.Position = new Vector3(kinds % 8 * 3, 0, kinds / 8 * 3);
            kinds++;
        }
        // The weapons a player can be holding by the end of this chapter, and what their shots look like.
        int shown = 0;
        foreach (var w in _table!.Weapons)
        {
            foreach (int entry in w.Upgrades.Select(u => u.ItemEntry).Prepend(_run!.DisplayFor(w.Id)))
            {
                string asset = $"models/vanilla/item/{w.Family}-{entry}";
                if (_items?.Has(asset) != true) continue;
                Node3D model = PackGltf.LoadScene(_items.PathOf(asset), _items.Root); VanillaWorldMaterials.Apply(model);
                _kinds.AddChild(model); model.Position = new Vector3(shown % 8 * 3, 0, -3 - shown / 8 * 3); shown++;
            }
            foreach (Node3D fx in _rig!.Samples(w.Modes.Concat(w.Upgrades.SelectMany(u => u.Modes)).Concat(w.ItemProfiles.SelectMany(p => p.Modes)))) { _kinds.AddChild(fx); shown++; }
        }
        _kinds.GlobalPosition = _body!.GlobalPosition + new Vector3(-10, -60, -10);
        GetTree().CreateTimer(.5, processAlways: true).Timeout += () => { _kinds?.QueueFree(); _kinds = null; };
        GD.Print($"[zone] {kinds} kinds of enemy and {shown} weapons and effects made ready in {clock.ElapsedMilliseconds} ms");
    }

    private void BakeZoneNav()
    {
        string save = ZoneNav.PathFor(_worldPath!, _chapter!.Id);
        JsonObject receipt = ZoneNav.Bake(_zone!, save, PlayArea(_chapter));
        receipt["chapter"] = _chapter.Id; receipt["bakedAtUtc"] = DateTime.UtcNow.ToString("O");
        File.WriteAllText(Path.ChangeExtension(save, ".json"), receipt.ToJsonString(new() { WriteIndented = true }));
        GD.Print("[navmesh] " + receipt.ToJsonString());
        GetTree().Quit(receipt["saveResult"]!.GetValue<string>() == "Ok" ? 0 : 1);
    }

    private void StartChapterQa()
    {
        StageEpisode();
        AddChild(new Fps.Client.Qa.ChapterQa(this, _body!, _rig!, QaRoot("chapter-qa")));
    }

    /// <summary>--film-qa=… --film=&lt;name&gt;: plays one film and keeps a picture every second and a half.</summary>
    private async void StartFilmQa()
    {
        StageEpisode();
        string root = QaRoot("film-qa"), name = OS.GetCmdlineUserArgs().First(a => a.StartsWith("--film="))["--film=".Length..];
        bool over = false;
        try { PlayFilm(name, () => over = true); } catch (Exception ex) { GD.PrintErr($"[film-qa] {name} would not start: {ex.Message}"); GetTree().Quit(1); return; }
        var rows = new JsonArray(); double next = .9; var worst = 0.0;
        while (!over)
        {
            double before = Time.GetTicksUsec();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            worst = Math.Max(worst, (Time.GetTicksUsec() - before) / 1000);
            if (_film is null || _film.Clock < next) continue;
            next += 1.5; string file = $"{name}-{_film.Clock:00.0}.png"; SaveScreenshot(Path.Combine(root, file)); rows.Add(new JsonObject { ["t"] = Math.Round(_film.Clock, 2), ["file"] = file });
        }
        for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        SaveScreenshot(Path.Combine(root, name + "-after.png"));
        File.WriteAllText(Path.Combine(root, "film.json"), new JsonObject { ["film"] = name, ["shots"] = rows, ["cameraBack"] = GetViewport().GetCamera3D() == _body!.Camera }.ToJsonString());
        GD.Print($"[film-qa] {name} done, {rows.Count} pictures, camera back with the player: {GetViewport().GetCamera3D() == _body.Camera}; {root}");
        GetTree().Quit(0);
    }

    /// <summary>--swim-qa --chapter=&lt;id&gt; --swim=x,y,z,toX,toY,toZ: starts on the bed, swims up and at the bank, and must end up standing on it.</summary>
    private async void StartSwimQa()
    {
        string root = QaRoot("swim-qa");
        float[] v = OS.GetCmdlineUserArgs().First(a => a.StartsWith("--swim="))["--swim=".Length..].Split(',').Select(n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Vector3 bed = _coords!.FromWorld(v[0], v[1], v[2]), start = _coords.FromWorld(_chapter!.Start[0], _chapter.Start[1], _chapter.Start[2]);
        // Without a bank, the one the guide would choose.
        Vector3 bank = v.Length > 5 ? _coords.FromWorld(v[3], v[4], v[5]) : _liquids!.WaterOver(bed) is { } top && NavQuery.Shore(bed, top, start) is { } shore ? shore : bed;
        GD.Print($"[swim-qa] from {_coords.ToWorld(bed)} to the bank at {_coords.ToWorld(bank)}");
        for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        _body!.Scripted = _rig!.Scripted = true; _body.Place(bed, 0);
        float? surface = _liquids!.WaterOver(bed); var log = new JsonArray(); float deepest = 0; bool swam = false, wet = false; double t = 0, dry = 0;
        Camera3D? overlook = null;
        var hud = _viewModel?.GetParent() as CanvasLayer;
        bool showHud = hud?.Visible ?? false;
        while (t < 14 && dry < .5)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); t += 1 / 60.0;
            swam |= _body.Swimming; wet |= _body.Submerged; deepest = Math.Max(deepest, (surface ?? 0) - _body.GlobalPosition.Y);
            _body.AimAt(bank with { Y = _body.Camera.GlobalPosition.Y });
            bool up = _body.GlobalPosition.Y < (surface ?? 0) - 1.6f && (t < .5 || _body.State.Velocity.Y > .5f); // not when something is overhead
            _body.ScriptedInput = new(up ? 0 : 1, 0, _body.Swimming);
            dry = _body.IsOnFloor() && !_body.Swimming ? dry + 1 / 60.0 : 0;
            if ((int)(t * 60) % 30 == 0) { Vector3 w = _coords.ToWorld(_body.GlobalPosition); log.Add($"{t:F1}: {w.X:F1},{w.Y:F1},{w.Z:F1} {(_body.Swimming ? "swim" : "dry")} {_body.State.Velocity.Length():F1}"); }
            if (DisplayServer.GetName() != "headless")
            {
                int frame = (int)Math.Round(t * 60);
                if (frame == 12) SaveScreenshot(Path.Combine(root, "under.png"));
                if (frame == 45) SaveScreenshot(Path.Combine(root, "surface.png"));
                if (t > .8 && t < 1.5)
                {
                    // A fixture camera above the swimmer, looking back along the wake.
                    if (overlook == null)
                    {
                        overlook = new Camera3D();
                        AddChild(overlook);
                        overlook.MakeCurrent();
                        if (hud != null) hud.Visible = false;
                    }
                    overlook.GlobalPosition = _body.GlobalPosition + Vector3.Up * 5 + Vector3.Right;
                    overlook.LookAt(_body.GlobalPosition + (_body.GlobalPosition - bank).Normalized() * 1.5f);
                    if (frame == 78) SaveScreenshot(Path.Combine(root, "wake.png"));
                }
                else if (overlook != null)
                {
                    _body.Camera.MakeCurrent();
                    overlook.QueueFree();
                    overlook = null;
                    if (hud != null) hud.Visible = showHud;
                }
            }
        }
        GD.Print($"[swim-qa] {_liquids.Rings} rings and {_liquids.Wakes} wakes, {root}");
        if (dry < .5) GD.Print("[swim-qa] stuck: " + _body.Around());
        Vector3 end = _coords.ToWorld(_body.GlobalPosition); bool pass = swam && dry >= .5 && end.Z > _coords.ToWorld(new Vector3(0, surface ?? 0, 0)).Z - 1.4f;
        File.WriteAllText(Path.Combine(root, "swim.json"), new JsonObject { ["pass"] = pass, ["build"] = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId.ToString(), ["seed"] = _run?.Seed, ["profile"] = "QA", ["input"] = "scripted swim to bank", ["rings"] = _liquids.Rings, ["wakes"] = _liquids.Wakes, ["surface"] = surface, ["deepest"] = deepest, ["submerged"] = wet, ["seconds"] = Math.Round(t, 1), ["end"] = $"{end.X:F1},{end.Y:F1},{end.Z:F1}", ["trace"] = log }.ToJsonString(new() { WriteIndented = true }));
        GD.Print($"[swim-qa] {(pass ? "PASS" : "FAIL")} surface {surface:F1}, bed {deepest:F1} yd down, out after {t:F1} s at {end.X:F1},{end.Y:F1},{end.Z:F1}; {string.Join(" | ", log.Select(l => l!.ToString()).TakeLast(9))}");
        GetTree().Quit(pass ? 0 : 1);
    }

    // ── fixture ──────────────────────────────────────────────────────────────

    /// <summary>--paths=x,y[,z];… with --zone-qa: can the player walk from the start to each place, and how far is it?</summary>
    private JsonArray CheckPaths(string list)
    {
        var rows = new JsonArray();
        // What the game asks of the map all the time: the nearest floor, and a short way to somebody close.
        {
            Rid map = GetWorld3D().NavigationMap; Vector3 at = _coords!.FromWorld(_chapter!.Start[0], _chapter.Start[1], _chapter.Start[2]);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) NavQuery.Floor(map, at + new Vector3(i * .3f, 0, i * .2f));
            double nearest = clock.Elapsed.TotalMilliseconds / 100; clock.Restart();
            for (int i = 0; i < 40; i++) NavQuery.Path(map, at, at + new Vector3(20 + i * .2f, 0, 12));
            double hop = clock.Elapsed.TotalMilliseconds / 40; clock.Restart();
            for (int i = 0; i < 10; i++) Route(at, at + new Vector3(20 + i * .2f, 0, 12));
            double route = clock.Elapsed.TotalMilliseconds / 10; clock.Restart();
            for (int i = 0; i < 10; i++) NavQuery.Path(map, at, at + new Vector3(70 + i * .2f, 0, 40));
            if (OS.GetCmdlineUserArgs().Contains("--compare-nav"))
            {
                // The same questions to both, all over the chapter: floors must agree, and no way may be missing or much longer.
                var random = new Random(7); var stands = _stage!.SpawnPlaces().Where(s => NavQuery.Floor(map, s).DistanceTo(s) < 2).OrderBy(_ => random.Next()).Take(60).ToArray();
                float off = 0, worst = 0, mean = 0; int both = 0, only = 0, missing = 0; double mine = 0, theirs = 0, slowest = 0;
                float Long(Vector3[] w) { float l = 0; for (int k = 1; k < w.Length; k++) l += w[k - 1].DistanceTo(w[k]); return l; }
                for (int i = 0; i + 1 < stands.Length; i++)
                {
                    Vector3 a = NavigationServer3D.MapGetClosestPoint(map, stands[i]), b = NavigationServer3D.MapGetClosestPoint(map, stands[i + 1]);
                    off = Math.Max(off, Math.Max(a.DistanceTo(NavQuery.Floor(map, stands[i])), b.DistanceTo(NavQuery.Floor(map, stands[i + 1]))));
                    if (NavQuery.Floor(map, stands[i]) is var f && f.DistanceTo(a) > .5f) GD.Print($"[zone-path] floors differ at {_coords.ToWorld(stands[i])}: engine {_coords.ToWorld(a)} at {a.DistanceTo(stands[i]):F3} yd, here {_coords.ToWorld(f)} at {f.DistanceTo(stands[i]):F3} yd");
                    clock.Restart(); var p = NavQuery.Path(map, a, b, tireless: true); double ms = clock.Elapsed.TotalMilliseconds; mine += ms; slowest = Math.Max(slowest, ms);
                    using var query = new NavigationPathQueryParameters3D { Map = map, StartPosition = a, TargetPosition = b, PathSearchMaxPolygons = 0, PathSearchMaxDistance = 0 };
                    using var result = new NavigationPathQueryResult3D();
                    clock.Restart(); NavigationServer3D.QueryPath(query, result); theirs += clock.Elapsed.TotalMilliseconds;
                    bool here = p.Length > 0 && p[^1].DistanceTo(b) < 1, there = result.Path.Length > 0 && result.Path[^1].DistanceTo(b) < 1;
                    if (here && there) { float ratio = Long(p) / Math.Max(1, Long(result.Path)); both++; mean += ratio; worst = Math.Max(worst, ratio); } else if (there) { missing++; GD.Print($"[zone-path] MISSING {_coords.ToWorld(a)} to {_coords.ToWorld(b)}"); } else if (here) only++;
                }
                GD.Print($"[zone-path] compared over {stands.Length - 1} ways: floors agree to {off:F2} yd; both {both}, missing {missing}, only here {only}; length against the engine's mean {mean / Math.Max(1, both):F3} worst {worst:F3}; ms each {mine / (stands.Length - 1):F2} (slowest {slowest:F1}) against {theirs / (stands.Length - 1):F2}");
            }
            GD.Print($"[zone-path] nearest floor {nearest:F3} ms, 23 yd path {hop:F2} ms, the same through Route {route:F2} ms, 80 yd path {clock.Elapsed.TotalMilliseconds / 10:F2} ms");
        }
        float[] first = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--from="))?["--from=".Length..].Split(',').Select(n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray() ?? _chapter!.Start;
        Vector3 from = _coords!.FromWorld(first[0], first[1], first[2]);
        foreach (string place in list.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            float[] p = place.Split(',').Select(n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Vector3 to = _coords.FromWorld(p[0], p[1], p.Length > 2 ? p[2] : 300);
            if (p.Length < 3) to.Y = _zone!.Ground(to) ?? 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Vector3[] path = Route(from, to);
            double ms = clock.Elapsed.TotalMilliseconds;
            float yards = 0; for (int i = 1; i < path.Length; i++) yards += path[i - 1].DistanceTo(path[i]);
            float shy = path.Length == 0 ? -1 : path[^1].DistanceTo(to);
            Vector3 end = path.Length == 0 ? default : _coords.ToWorld(path[^1]);
            var row = new JsonObject { ["to"] = place, ["reached"] = shy is >= 0 and < 4, ["shortBy"] = Math.Round(shy, 1), ["yards"] = Math.Round(yards), ["straight"] = Math.Round(from.DistanceTo(to)), ["ms"] = Math.Round(ms, 1), ["endsAt"] = $"{end.X:F0},{end.Y:F0},{end.Z:F0}" };
            rows.Add(row); GD.Print("[zone-path] " + row.ToJsonString());
        }
        return rows;
    }

    /// <summary>--zone-qa --chapter=&lt;id&gt; [--look=x,y,z,facing[,pitch][;…]]: stand at each place, let it draw, keep a picture and the frame times.</summary>
    private async void StartZoneQa()
    {
        string root = QaRoot("zone-qa");
        if (OS.GetCmdlineUserArgs().Contains("--edges"))
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            bool pass = EdgesHold();
            var receipt = new JsonObject { ["chapter"] = _chapter!.Id, ["edgesHold"] = pass, ["input"] = "player capsule sweeps",
                ["profile"] = "_work/qa-profiles", ["seed"] = _run!.Seed, ["build"] = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId.ToString() };
            File.WriteAllText(Path.Combine(root, "edges.json"), receipt.ToJsonString());
            GetTree().Quit(pass ? 0 : 1);
            return;
        }
        var views = new List<float[]> { new[] { _chapter!.Start[0], _chapter.Start[1], _chapter.Start[2], _chapter.Facing } };
        string? look = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--look="))?["--look=".Length..];
        if (look is not null) views.AddRange(look.Split(';').Select(v => v.Split(',').Select(n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray()));
        var report = new JsonArray();
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--paths="))?["--paths=".Length..] is { } paths)
        {
            var map = GetWorld3D().NavigationMap;
            Vector3 here = _coords!.FromWorld(_chapter!.Start[0], _chapter.Start[1], _chapter.Start[2]);
            var wait = System.Diagnostics.Stopwatch.StartNew();
            while (wait.Elapsed.TotalSeconds < 25 && NavQuery.Floor(map, here).DistanceTo(here) > 3) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            GD.Print($"[zone-path] navigation ready after {wait.Elapsed.TotalSeconds:F1} s; nearest floor to the start is {NavQuery.Floor(map, here).DistanceTo(here):F1} yd away");
            if (OS.GetCmdlineUserArgs().Contains("--compare-nav")) { StageEpisode(); _filming = true; }
            if (OS.GetCmdlineUserArgs().Contains("--compare-nav"))
                for (int i = 0; i < 1800 && NavigationServer3D.MapGetClosestPoint(map, here).DistanceTo(here) > 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            File.WriteAllText(Path.Combine(root, "paths.json"), CheckPaths(paths).ToJsonString(new() { WriteIndented = true }));
            if (DisplayServer.GetName() == "headless") { GetTree().Quit(0); return; }
        }
        // --probe=x,y,z,r: what is drawn there, and by which node.
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--probe="))?["--probe=".Length..].Split(',').Select(n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray() is { } probe)
        {
            var box = new Aabb(_coords!.FromWorld(probe[0], probe[1], probe[2]) - Vector3.One * probe[3], Vector3.One * probe[3] * 2);
            foreach (var g in Arpg.Client.World.PackGltf.FindNodes<GeometryInstance3D>(this))
                if (g is not CpuParticles3D && g.IsInsideTree() && (g.GlobalTransform * g.GetAabb()) is var b && b.Intersects(box) && b.Size.Length() < 900)
                    GD.Print($"[probe] {g.GetPath()} at {_coords.ToWorld(b.GetCenter())} size {b.Size}");
        }
        // --staged: with its enemies and, in Stormwind, what the Scourge brought.
        if (OS.GetCmdlineUserArgs().Contains("--staged")) { StageEpisode(); _filming = true; }
        _crosshair?.Hide(); _statusBar?.Hide();
        if (_viewModel is not null) { _viewModel.QueueFree(); _viewModel = null; }
        for (int i = 0; i < views.Count; i++)
        {
            float[] v = views[i];
            Vector3 at = _coords!.FromWorld(v[0], v[1], v[2]);
            if (i > 0 && v[2] == 0) at.Y = _zone!.Ground(at with { Y = 300 }) ?? at.Y;
            _body!.InputEnabled = false; _body.ProcessMode = ProcessModeEnum.Disabled;
            _body.Place(at + Vector3.Up * .1f, RegionCoords.YawFromFacing(v[3]), v.Length > 4 ? Mathf.DegToRad(v[4]) : 0);
            _zoneSky!.Apply(at);
            for (int f = 0; f < 12; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int f = 0; f < 60; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double ms = clock.Elapsed.TotalMilliseconds / 60;
            string file = Path.Combine(root, $"{_chapter.Id}-{i:00}.png");
            SaveScreenshot(file);
            var row = new JsonObject { ["view"] = string.Join(',', v), ["file"] = Path.GetFileName(file), ["frameMs"] = Math.Round(ms, 2),
                ["draws"] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), ["primitives"] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
                ["ground"] = _zone!.Ground(at)?.ToString("F1") };
            report.Add(row); GD.Print("[zone-qa] " + row.ToJsonString());
        }
        File.WriteAllText(Path.Combine(root, "zone-qa.json"), report.ToJsonString(new() { WriteIndented = true }));
        GetTree().Quit(0);
    }
}
