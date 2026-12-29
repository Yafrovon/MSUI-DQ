using System.Text.Json.Nodes;
using Fps.Client.Weapons;
using Fps.Core.Campaign;
using Fps.Core.Weapons;
using Godot;
namespace Fps.Client;

/// <summary>
/// --flow-qa (DEC-106, DEC-108, DEC-109). The campaign as a player goes through it: Begin on the title, play, leave, Continue,
/// finish a chapter, on to the next, VanCleef's end with its film, Stormwind's opening, Chapters. Clicks and keys go through the
/// window's input queue. Kills and finished objectives are injected; the ways between chapters are the player's own. The run
/// outlives the scenes it passes through, so it hangs on the tree and not on a node. Its save is the fixtures' own.
/// </summary>
public partial class FpsGame
{
    private bool _flowQa;
    private static bool _flowRunning;

    private async void RunFlowQa()
    {
        if (_flowRunning) return;
        _flowRunning = true;
        SceneTree tree = GetTree(); string root = QaRoot("flow-qa"), save = SavePath;
        var checks = new JsonObject(); var seen = new JsonObject();
        _titleRun = new TitleRun { Root = root };
        FpsGame Now() => (FpsGame)tree.CurrentScene;
        async Task Tick(int n = 1) { for (int i = 0; i < n; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame); }
        async Task<bool> Until(Func<bool> done, double seconds)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < seconds) { await Tick(); if (tree.CurrentScene is FpsGame && done()) return true; }
            GD.Print($"[flow-qa] waited {seconds} s in vain"); return false;
        }
        async Task Click(string text)
        {
            GD.Print($"[flow-qa] click {text}");
            FpsGame g = Now(); BaseButton button = g.TitleButton(text) ?? throw new InvalidDataException($"no button \"{text}\" on page {g._shell?.Page}");
            Vector2 at = g.GetViewport().GetFinalTransform() * button.GetGlobalRect().GetCenter();
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Tick(2);
            seen["clicks"] = (seen["clicks"]?.GetValue<int>() ?? 0) + 1;
            for (int again = 0; again < 5 && !button.IsHovered(); again++) { Input.ParseInputEvent(new InputEventMouseMotion { Position = at + Vector2.One * again, GlobalPosition = at + Vector2.One * again }); await Tick(3); }
            if (!button.IsHovered()) GD.Print($"[flow-qa] {text}: not under the pointer; {g.GetViewport().GuiGetHoveredControl()?.GetPath()} is, mouse {Input.MouseMode}, focus {g.GetWindow().HasFocus()}");
            foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at, ButtonMask = down ? MouseButtonMask.Left : 0 }); await Tick(2); }
        }
        async Task Press(Key key) { foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down }); await Tick(2); } }
        async Task Shot(string name) { await Tick(3); await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); tree.Root.GetTexture().GetImage().SavePng(Path.Combine(root, name + ".png")); }
        // In a chapter, the player's hands on the controls.
        Task<bool> Playing(string chapter) => Until(() => Now() is { HasStarted: true, _entering: true, _curtain: null } g && g._chapter?.Id == chapter && g._film is null && !g.GetTree().Paused && g._body is { InputEnabled: true }, 60);
        bool Titled() => Now() is { HasStarted: false, _shell.Page: "main" } g && g._region is null;
        bool EdgeStopsPlayer()
        {
            FpsGame g = Now();
            var next = g._campaign!.After(g._chapter!.Id)!;
            Vector3 start = g._body!.GlobalPosition;
            Vector3 end = g._coords!.FromWorld(next.Start[0], next.Start[1], next.Start[2]);
            uint mask = g._body.CollisionMask & Player.PlayerBody.ZoneEdgeLayer;
            using var ray = PhysicsRayQueryParameters3D.Create(start, end, mask);
            return g.EdgesHold() && g.GetWorld3D().DirectSpaceState.IntersectRay(ray).Count != 0;
        }
        void Win(FpsGame g, Func<Objective, bool> which)
        {
            foreach (Objective o in g._board!.All.Where(which))
                if (o.Kind == ObjectiveKind.Boss) { if (g._board.Beaten(o.Encounter!) is { } won) g.ObjectiveDone(won); }
                else for (int i = 0; i < o.Count; i++) foreach (var won in g._board.Killed(o.Entries[0], $"flow:{o.Id}:{i}", o.At[0], o.At[1])) g.ObjectiveDone(won);
        }
        try
        {
            foreach (string old in new[] { save, Path.ChangeExtension(save, ".previous.json") }) if (File.Exists(old)) File.Delete(old);
            Now()._shell!.Show("main"); await Shot("01-title-new");
            checks["offersBeginOnly"] = Now().TitleButton("Begin: Alliance") is not null && Now().TitleButton("Continue") is null && Now().TitleButton("Chapters") is null;
            await Click("Begin: Alliance");
            checks["northshireOpens"] = await Playing("northshire"); await Shot("02-northshire");
            seen["northshireMs"] = Math.Round(Now().EnterMs);

            // Kill who stands about, take a step, wait for the calm save, leave.
            { FpsGame g = Now(); foreach (var e in g._enemies.Where(e => !e.Dead).OrderBy(e => e.GlobalPosition.DistanceTo(g._body!.GlobalPosition)).Take(4).ToArray()) e.Hit(new HitInfo(10000, e.GlobalPosition, Vector3.Up, Vector3.Forward, ShotArchetype.Burst, null)); }
            await Tick(20); Now().RequestCheckpoint();
            checks["savedWhenCalm"] = await Until(() => Now().ReadSave() is { Place.Run.Kills: >= 4 }, 25);
            Vector3 stood = Now()._body!.GlobalPosition; int kills = Now()._run!.Kills; ulong seed = Now()._save!.Seed; var dead = Now().ReadSave()!.Place!.Run;
            await Press(Key.Escape); checks["escapePauses"] = Now()._shell!.Page == "pause";
            await Click("Return to title"); checks["backAtTitle"] = await Until(Titled, 30);
            await Tick(20); await Shot("03-title-continue");
            await Click("Continue: Northshire"); checks["continues"] = await Playing("northshire");
            checks["samePlace"] = Now()._body!.GlobalPosition.DistanceTo(stood) < 4; checks["sameKills"] = Now()._run!.Kills == kills; checks["sameRun"] = Now()._save!.Seed == seed;
            checks["deadStayDead"] = Now()._stage!.SourceEnemies.Keys.All(guid => !Now()._run!.WasKilled($"spawn:{guid}"));

            // DEC-110. Neither touching the exit nor crediting a locked boss opens another chapter.
            checks["abbeyBow"] = Now()._rig!.Arsenal.Held.Contains("bow");
            checks["northshireEdge"] = EdgeStopsPlayer();
            checks["oneAbbeyGoal"] = await Until(() => Now()._board!.Current is { Id: "echo-ridge", ParSeconds: > 0 }
                && Now()._objective?.Text.Contains("Pace") == true && !Now()._objective!.Text.Contains("Vineyard"), 3);
            Win(Now(), o => o.Id is "echo-ridge" or "garrick");
            await Tick(5);
            checks["garrickHeld"] = Now().BossFor("garrick-padfoot") is null && !Now()._zoneSky!.Dusk
                && !Now()._board!.Done("garrick") && !Now()._save!.Unlocked("elwynn");
            Win(Now(), o => o.Id == "vineyards");
            checks["garrickAppears"] = await Until(() => Now().BossFor("garrick-padfoot") is { Row.CapsuleHeight: > 3 } && Now()._zoneSky!.Dusk, 5);
            await Press(Key.F9);
            checks["rewindHidesGarrick"] = await Until(() => Now().BossFor("garrick-padfoot") is null && !Now()._zoneSky!.Dusk, 5);

            // Win it and walk on.
            Win(Now(), _ => true); checks["endPage"] = await Until(() => Now()._shell?.Page == "chapter-end", 40); await Shot("04-chapter-end");
            checks["savedAhead"] = Now().ReadSave() is { Chapter: "elwynn", Place: null } s1 && s1.Unlocked("northshire");
            await Click("On to Elwynn Forest"); checks["elwynnOpens"] = await Playing("elwynn"); await Shot("05-elwynn"); seen["elwynnMs"] = Math.Round(Now().EnterMs);

            checks["elwynnEdge"] = EdgeStopsPlayer();
            checks["oneForestGoal"] = await Until(() => Now()._board!.Current?.Id == "jasperlode" &&
                !Now()._board!.Ready("narg-the-taskmaster") && Now()._objective?.Text.Contains("Mother Fang") == true && !Now()._objective!.Text.Contains("Crystal Lake"), 3);
            checks["hoggerHeld"] = Now().BossFor("hogger") is null && !Now()._save!.Unlocked("westfall");

            // To the last fight of the Deadmines, by a save as the game writes them.
            {
                FpsGame g = Now(); var kit = g.StartingKit(); var at = g._campaign!;
                g.Store(new CampaignSave { Campaign = at.Id, Seed = seed, Chapter = "deadmines", Entries = at.Chapters.Take(4).ToDictionary(c => c.Id, _ => kit) });
            }
            await Press(Key.Escape); await Click("Return to title"); await Until(Titled, 30); await Tick(20);
            await Click("Continue: The Deadmines"); checks["deadminesOpens"] = await Playing("deadmines");
            Win(Now(), _ => true);
            checks["filmPlays"] = await Until(() => Now()._film is not null, 40); await Tick(200); await Shot("06-vancleef-film");
            checks["filmHidesHud"] = Now()._objective is null || !Now()._objective!.IsVisibleInTree();
            await Press(Key.Space); checks["filmSkips"] = await Until(() => Now()._film is null && Now()._shell?.Page == "chapter-end", 10); await Shot("07-deadmines-end");
            await Click("On to Stormwind"); checks["scourgeFilm"] = await Until(() => Now() is { HasStarted: true, _film: not null } g && g._chapter?.Id == "stormwind", 60);
            await Tick(150); await Shot("08-scourge-film"); await Press(Key.Space);
            checks["stormwindOpens"] = await Playing("stormwind"); await Tick(30); await Shot("09-stormwind"); seen["stormwindMs"] = Math.Round(Now().EnterMs);
            checks["ownEyes"] = tree.Root.GetCamera3D() == Now()._body!.Camera;

            // Back to an old chapter; the later ones stay open.
            await Press(Key.Escape); await Click("Return to title"); await Until(Titled, 30); await Tick(20);
            await Click("Chapters"); await Shot("10-chapters");
            checks["chaptersListed"] = new[] { "Northshire", "Elwynn Forest", "Westfall", "The Deadmines", "Stormwind" }.All(n => Now().TitleButton(n) is not null);
            await Click("Northshire"); checks["replays"] = await Playing("northshire") && Now()._run!.Kills == 0;
            checks["laterStaysOpen"] = Now()._save!.Unlocked("stormwind");
        }
        catch (Exception ex) { GD.PrintErr(ex); checks["exception"] = false; await Shot("failure"); }
        string[] failed = checks.Where(c => c.Value!.GetValue<bool>() == false).Select(c => c.Key).ToArray();
        File.WriteAllText(Path.Combine(root, "results.json"), new JsonObject { ["pass"] = failed.Length == 0, ["build"] = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId.ToString(), ["seed"] = Now()._save?.Seed, ["checks"] = checks, ["seen"] = seen, ["input"] = "real clicks and keys through the window; kills and objectives injected", ["profile"] = "isolated QA" }.ToJsonString(new() { WriteIndented = true }));
        GD.Print($"[flow-qa] {(failed.Length == 0 ? "PASS" : "FAIL " + string.Join(", ", failed))} {checks.Count} checks; {root}");
        tree.Quit(failed.Length == 0 ? 0 : 1);
    }
}
