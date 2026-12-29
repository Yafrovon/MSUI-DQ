using Fps.Client.Cinema;
using Fps.Client.Enemies;
using Fps.Client.World;
using Godot;

namespace Fps.Client;

/// <summary>DEC-109: the campaign's films. Every model, line and sound in them is the client's own.</summary>
public partial class FpsGame
{
    private Film? _film;
    public Film? Film => _film;

    private uint Kit(string name)
    {
        _filmKits ??= System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data", "build", "audio.json")))!["kits"]!.AsObject();
        return _filmKits[name]!.GetValue<uint>();
    }
    private System.Text.Json.Nodes.JsonObject? _filmKits;
    private void FilmSound(string name, Vector3? at = null) => _audio?.SourceCue(Kit(name), at ?? _film?.Camera.GlobalPosition ?? Vector3.Zero, 7000 + name.Length);

    private void PlayFilm(string name, Action then)
    {
        if (_creatures is null || _ui?.Font("friz") is not { } font || _body is null) { then(); return; }
        var film = new Film(_creatures, font) { Ground = p => (_zone?.Ground(p, 2.5f) is { } y && Math.Abs(y - p.Y) < 6) ? y : null };
        _film = film;
        // The play layer steps aside: no HUD, no gun, nothing that can hurt anybody.
        CanvasItem?[] hud = [_statusBar, _messages, _crosshair, _bossBar, _secondBar, _objective, _viewModel];
        bool[] shown = hud.Select(h => h?.Visible ?? false).ToArray();
        foreach (var h in hud) h?.Hide();
        var held = _enemies.Where(e => GodotObject.IsInstanceValid(e) && e.ProcessMode != ProcessModeEnum.Disabled).ToArray();
        foreach (var e in held) { e.ProcessMode = ProcessModeEnum.Disabled; e.Visible = false; }
        _body.InputEnabled = false; _filming = true;
        Kit("bell_alliance"); // reads the list
        _audio?.PrepareCues(_filmKits!.Select(k => k.Value!.GetValue<int>()));
        film.Finished = () =>
        {
            _filming = false; _film = null;
            for (int i = 0; i < hud.Length; i++) if (shown[i]) hud[i]?.Show();
            foreach (var e in held) if (GodotObject.IsInstanceValid(e)) { e.ProcessMode = ProcessModeEnum.Inherit; e.Visible = true; }
            if (!_chapterOver) { _body!.InputEnabled = true; _body.Camera.MakeCurrent(); }
            GD.Print($"[film] {name} over at {film.Clock:F1} s");
            then();
        };
        switch (name) { case "vancleef-falls": VanCleefFalls(film); break; case "the-scourge-comes": TheScourgeComes(film); break; default: throw new ArgumentException($"no film '{name}'"); }
        AddChild(film);
        GD.Print($"[film] {name}: {film.Length:F1} s");
    }
    private bool _filming;

    private Vector3 At(float x, float y, float z) => _coords!.FromWorld(x, y, z);

    /// <summary>On the deck of the Juggernaut. He dies on his feet, a bell carries down into the cove, and a guard comes running with the reason.</summary>
    private void VanCleefFalls(Film f)
    {
        Vector3 deck = At(-68.5f, -820.5f, 40.8f), north = At(-58, -820.5f, 40.8f), west = At(-68.5f, -810, 40.8f);
        Vector3 fore = (north - deck).Normalized(), port = (west - deck).Normalized(), up = Vector3.Up; // the cabin is behind him, the guns to port, open water to starboard
        var edwin = f.Cast(2029, deck, Mathf.Atan2(-fore.X, -fore.Z), "Stand", entry: 639, equipment: 639);
        f.On(.1, () => _audio?.SetContext(false, "The Deadmines", true));
        // Still up, in front of his own door.
        f.Cut(0, 5.6, deck + fore * 5.4f + port * 1.3f + up * .75f, deck + up * 1.75f, deck + fore * 4.2f + port * .6f + up * 1.1f, deck + up * 1.95f, 44, 38);
        f.Act(.9, edwin, "CombatWound"); f.Act(2.0, edwin, "Stun", loop: true, speed: .7f);
        f.On(1.7, () => FilmSound("vancleef_35")); f.Say(1.7, 4.9, "Edwin VanCleef", "Fools! Our cause is righteous!");
        // He turns to the water his ship was to sail on.
        f.On(5.6, () => { edwin.Root.Rotation = new Vector3(0, Mathf.Atan2(port.X, port.Z), 0); CreatureVisual.Play(edwin.Model, "Stand", true); });
        f.Cut(5.6, 11.0, deck + port * 5.2f + fore * 1.2f + up * 2.3f, deck - port * 12 + up * 2.6f, deck + port * 4.0f + fore * .5f + up * 1.9f, deck - port * 12 + up * 1.3f, 58, 52);
        f.On(6.2, () => FilmSound("vancleef_10")); f.Say(6.2, 9.0, "Edwin VanCleef", "The Brotherhood shall prevail!");
        f.Fall(9.0, edwin);
        // The guns he will never fire, and a bell.
        f.Cut(11.0, 15.4, deck - port * 3.6f + fore * .8f + up * .7f, deck + port * 3 + up * .5f, deck - port * 4.8f + fore * 1.6f + up * 1.3f, deck + port * 5 + up * .6f, 50);
        foreach (double toll in new[] { 11.6, 14.6, 19.6, 22.9 }) f.On(toll, () => FilmSound("bell_alliance"));
        Vector3 aboard = At(-57, -806, 41), stop = deck + port * 2.6f + fore * 1.5f;
        var guard = f.Cast(3167, aboard, 0, "Stand", entry: 68, equipment: 68);
        f.Walk(guard, 12.6, 15.7, stop);
        f.Cut(15.4, 21.2, stop - port * 3.2f + fore * 1.1f + up * 1.45f, stop + up * 1.75f, stop - port * 2.4f + fore * .5f + up * 1.65f, stop + up * 1.95f, 42, 36);
        f.Face(15.75, guard, stop - port * 3); f.Act(16.1, guard, "EmoteTalkExclamation"); f.Act(18.4, guard, "EmotePoint");
        f.Say(16.0, 20.9, "Stormwind City Guard", "This has gone too far. How dare the Scourge attack Stormwind! Destroy it before more come!");
        // Off the ship, and away.
        f.Cut(21.2, 28.4, At(-58, -838, 47), deck + up * 1.5f, At(-34, -872, 60), At(-66, -826, 42), 50, 56);
        f.Shake(23.4, 1.8, .22f); f.On(23.4, () => FilmSound("earthquake"));
    }

    /// <summary>The storm breaks over the city: the necropolis comes down through the cloud, the bridge falls, and the last shot is the player's own eye.</summary>
    private void TheScourgeComes(Film f)
    {
        Vector3 up = Vector3.Up, gate = At(-9010, 470, 96), bridge = At(-8965, 505, 96.5f), inner = At(-8915, 545, 95), throne = At(-8442, 333, 122);
        Vector3 over = _necropolis?.GlobalPosition ?? At(-8635, 728, 232), along = (inner - gate).Normalized(), across = along.Cross(up);
        f.On(.05, () => _audio?.SetContext(false, "Eastern Plaguelands", false));
        // 1. Rooftops, and what comes down through the cloud above them.
        if (_necropolis is { } hulk)
        {
            Vector3 rest = hulk.GlobalPosition; hulk.GlobalPosition = rest + up * 70;
            hulk.CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out).TweenProperty(hulk, "global_position", rest, 8.4);
        }
        Vector3 roofs = At(-8850, 560, 141);
        f.On(.5, () => FilmSound("necropolis_spawn")); f.On(1.6, () => FilmSound("thunder_clap"));
        f.Cut(0, 8.6, roofs, over - up * 4, roofs + ((over - roofs) with { Y = 0 }).Normalized() * 26 + up * 2, over - up * 24, 60, 52);
        f.On(2.6, () => FilmSound("kelthuzad_summon"));
        f.Say(2.6, 8.4, "Kel'Thuzad", "Minions, servants, soldiers of the cold dark! Obey the call of Kel'Thuzad!");
        // 2. The Valley of Heroes: five guards, and a street full of the dead.
        var guards = new List<Film.Actor>(); var dead = new List<Film.Actor>();
        for (int i = 0; i < 5; i++) guards.Add(f.Cast(3167, bridge + across * (i - 2) * 2.2f + along * (i % 2) * .9f, Mathf.Atan2(-along.X, -along.Z), "Ready1H", entry: 68, equipment: 68));
        int[] bodies = [10627, 12074, 10627, 10627, 12074, 10627, 16169, 10627, 12074, 10627, 10627, 16169, 10627, 12074, 10627, 10627];
        for (int i = 0; i < bodies.Length; i++)
        {
            float lane = (i % 5 - 2) * 2.2f + (i % 3 - 1) * .5f; int rank = i / 5;
            var d = f.Cast(bodies[i], bridge + along * (30 + i * 2.4f) + across * lane, Mathf.Atan2(along.X, along.Z), "Stand"); dead.Add(d);
            f.Walk(d, 7.8 + i * .06, 11.2 + rank * .9 + i % 5 * .18, bridge + along * (2.2f + rank * 2.6f) + across * lane, "Run", 1.05f);
            if (rank == 0) for (double s = 11.6 + i * .2; s < 17; s += 1.3) f.Act(s, d, "AttackUnarmed");
        }
        f.On(9.2, () => FilmSound("bell_alliance"));
        f.Say(9.2, 12.4, "Stormwind City Guard", "Destroy the Scourge invader now, before it's too late!");
        f.Cut(8.6, 13.0, bridge - along * 6.2f - across * 1.1f + up * 1.9f, bridge + along * 14 + up * 1.4f, bridge - along * 4.6f - across * .3f + up * 2.1f, bridge + along * 9 + up * 1.1f, 54, 50);
        for (int i = 0; i < 5; i++) { f.Act(11.2 + i * .22, guards[i], "Attack1H"); f.Act(12.5 + i * .18, guards[i], "Attack1H"); f.Fall(13.9 + (i * 7 % 5) * .5, guards[i]); }
        // The line breaks, seen from above the balustrade.
        f.Cut(13.0, 17.4, bridge - along * 5.4f + across * 7.4f + up * 4.4f, bridge + along * 1.5f + up * .7f, bridge - along * 4.2f + across * 7.0f + up * 3.7f, bridge + along * .8f + up * .4f, 48, 42);
        f.On(14.2, () => FilmSound("peasant_death", bridge));
        // 3. A street in the Trade District: something the size of a house walks into frame.
        Vector3 street = At(-8835, 628, 94.2f), from = At(-8812, 652, 94.8f); Vector3 march = ((street - from) with { Y = 0 }).Normalized();
        var terror = f.Cast(14701, from, Mathf.Atan2(-march.X, -march.Z), "Stand");
        f.Walk(terror, 17.2, 21.4, street - march * 6, "Walk", .9f); f.Act(21.5, terror, "AttackUnarmed");
        foreach (double step in new[] { 18.0, 19.1, 20.2, 21.2 }) f.Shake(step, .3, .1f + (float)(step - 17.4) * .04f);
        f.Cut(17.4, 22.6, street + march * 2.6f + up * .5f, street - march * 14 + up * 3.4f, street + march * 5.4f + up * .7f, street - march * 6 + up * 4.2f, 62, 56);
        f.On(21.5, () => _audio?.CreatureVoice(14701, "aggro", street, 7100)); f.Shake(21.9, .7, .3f);
        f.Say(17.8, 21.6, "Citizen of Stormwind", "Will these unrelenting Scourge attacks never end?");
        // 4. The throne room: the Regent stands in front of the boy.
        Vector3 hall = At(-8450, 341, 121.8f), inHall = ((hall - throne) with { Y = 0 }).Normalized(), side = inHall.Cross(up);
        var bolvar = f.Cast(5566, throne, 0, "Ready1H", entry: 1748, equipment: 1748); var anduin = f.Cast(11655, throne - inHall * 1.9f + side * 1.3f, 0, "Stand");
        f.Face(.1, bolvar, hall); f.Face(.1, anduin, hall);
        f.Cut(22.6, 27.0, throne + inHall * 5.4f - side * 1.6f + up * 1.2f, throne + up * 1.65f, throne + inHall * 4.3f - side * .9f + up * 1.45f, throne + up * 1.85f, 46, 40);
        f.On(23.2, () => FilmSound("kelthuzad_doom")); f.Say(23.2, 26.4, "Kel'Thuzad", "The end is upon you!"); f.Act(24.4, bolvar, "BattleRoar");
        // 5. Back over the walls, down the road, into your own eyes.
        f.On(27.0, () => { foreach (var a in dead) a.Root.Visible = false; });
        f.HandTo = _body!.Camera;
        f.Cut(27.0, 31.6, At(-8930, 530, 134), At(-9000, 480, 100), At(-9060, 435, 96), At(-9000, 480, 98), 62);
        f.On(28.0, () => FilmSound("bell_alliance"));
    }
}
