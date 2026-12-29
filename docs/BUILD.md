# Build from the player's MPQs

Start with the [single-repository quickstart](../README.md). The [vendored libraries](../vendor/SuperUI-ARPG/README.md) and [world snapshots](../data/vmangos/README.md) are included. The player supplies the 1.12.1 client Data directory and the build tools. No private checkout, database, SSH access or prebuilt asset cache is required.

```powershell
.\tools\compile-data.ps1 -ClientData '<client>\Data' -Godot '<Godot .NET console executable>'
& '<Godot .NET console executable>' --path .\godot
```

The script builds the compiler, runs core tests, builds the client, bakes world/UI/items/gameobjects/spells/creatures, then navigation. It stops at the first failed stage and writes `_work/compile-receipt.json`. Valid compiler stages may be reused; `-Force` asks every compiler to rebuild. Generated files stay under ignored `_work`.

For a cache-isolation check, provide a new empty `-OutputRoot '<repo>\_work\fresh-build'`. Set `FPS_WORLD` to that output's `world\brd\world.json` when running the game; the game resolves all presentation packs from that world root. This exercises a new local output tree. It is not evidence of a different physical PC or a clean SDK installation.

```powershell
$env:FPS_WORLD='<fresh output>\world\brd\world.json'
& '<Godot .NET console executable>' --path .\godot -- --chamber-qa --seed=7
```

Before a commit, run `python tools/check-source.py --staged`. `--all` is a separate tree audit and cannot replace inspecting a git index. MPQs, baked models/textures/audio, packs, builds, profiles and credentials must not enter source control.

The 17 project tracks ship in `data/audio` and work offline. For optional extra CC0 music, run `python tools/fetch-action-music.py`. Files go to ignored `_work/action-music`; source manifest pins hashes and licences. BRD music works without this optional download. See [ACTION-MUSIC.md](ACTION-MUSIC.md).

## The campaign's worlds

`compile-data.ps1` also builds Azeroth's 81 tiles (about 600 MB, the longest stage), the Deadmines and one floor map per chapter. A finished tile is kept, so a stopped build goes on where it was. The list is `data/build/worlds.json`.

| To do | Command after `--path godot --` |
| --- | --- |
| Rebuild one chapter's floor | `--bake-navmesh --chapter=westfall` (headless) |
| Check all four chapter walls with the player capsule | `--zone-qa --edges --chapter=northshire` (headless) |
| Look at places | `--zone-qa --chapter=elwynn --look=x,y,z,facing[,pitch];...`, with `--staged` for enemies |
| Ask for ways | `--zone-qa --chapter=elwynn --paths=x,y,z;... [--from=x,y,z]`, with `--compare-nav` against the engine |
| Let the bot play | `--chapter-qa --chapter=stormwind`, with `--headless --fixed-fps 60` for speed, or in a window with `--pictures=6` |
| Check campaign saves, chapter transitions and film skips | `--flow-qa --seed=7` in a window. This uses scripted clicks and keys, with kills and objectives supplied by the fixture. |
| Water | `--swim-qa --chapter=stormwind --swim=bed x,y,z,bank x,y,z` |
| A film | `--film-qa --film=vancleef-falls` or `the-scourge-comes` with its chapter |

Run `--flow-qa` and `--chapter-qa` separately. They share a campaign save under `_work/qa-profiles`. Coordinates are in WoW space. To change a level, edit `tools/author-campaign.py` and rerun it to regenerate the JSON.

## Full dungeon checks

The campaign uses new item, gameobject, creature, UI and spell recipes. When upgrading a four-boss install, use the compile command above with `-Force` if old local packs were reused. [Campaign controls and route](CAMPAIGN.md).

```powershell
dotnet test tests/Fps.Core.Tests
dotnet build godot/Fps.Client.csproj
& '<Godot .NET console executable>' --path godot -- --campaign-qa --seed=53
& '<Godot .NET console executable>' --path godot -- --encounter-qa --seed=7
& '<Godot .NET console executable>' --path godot -- --interactions-qa --seed=7
& '<Godot .NET console executable>' --path godot -- --death-qa --seed=7
& '<Godot .NET console executable>' --path godot --headless --fixed-fps 60 -- --episode-qa --qa-speed=25 --seed=7
```

`--campaign-qa` checks staged progression with scripted kills and retries. `--interactions-qa` places the player at switches and secret locations, removes guards and grants the torch after testing the lock. `--encounter-qa` captures the first attack of each boss variant in isolation. `--episode-qa` walks and fights through Dagran. Its `--from-room=<id>` option injects previous victories and a loadout for a diagnostic leg. Use the complete run without that option for route evidence. Inspect the timestamped results under `_work`. Fixed-rate headless runs provide no GPU timing or sound evidence. `--unlock-qa` photographs every station of the unlock cycle with injected kills. `--upgrade-qa` tests the safe checkpoint and all ten forced swaps. `--arsenal-qa` fires every item and every upgrade at four standing targets, records what each one lost and saves four stills per attack; run it with `--fixed-fps 60` and split it with `--weapons=bow,wand`. Add `--duel` to `--episode-qa --from-room=<room>` to measure bosses without ordinary enemies; the Lyceum cannot be finished that way because its torches drop from them.

## Reviewing spell motion

Use the .NET edition of Godot with the normal local packs. For a chaptered review, record every frame at the supplied 30 Hz rate. Optional FFmpeg with libx264 is used by the last command only. Keep generated media under `_work`.

```powershell
& '<Godot .NET console executable>' --path godot --resolution 1280x720 --fixed-fps 30 -- --signature-qa --reel --seed=7
python tools/spell-review.py _work/signature-qa/<timestamp>
```

`--relief-qa --fixed-fps 60` puts every solid spell piece on a turntable at 0, 45 and 90 degrees. Omit `--reel` for sampled pictures. Add `--forms=Eclipse,Kiln,Glacier` for a subset. The fixtures stage the attacks at the entrance and report to `results.json`. `--encounter-qa` takes the first attack of every variant, while `--signature-qa` selects a pattern to show each distinct form. For player weapons use `--staff-qa --seed=7` at normal wall-clock speed. `--weapon-audio-qa` needs a real audio device, runs alone and at normal speed, and accepts `--weapons=bow,wand`. Add `--items` to test every item and upgrade instead of this run's own. `--viewmodel-qa` also holds the axe swing at eight moments per attack. These are isolated tests.


## Title, crowds and creature parts

```powershell
& '<Godot .NET console executable>' --path godot --resolution 1920x1080 -- --title-qa --seed=7
& '<Godot .NET console executable>' --headless --path godot --fixed-fps 60 -- --crowd-qa --seed=7
& '<Godot .NET console executable>' --path godot -- --creature-qa=5781
```

`--title-qa` needs a window. `--episode-qa` takes `--until=<encounter>` to stop once that boss is beaten, and `--no-room` to switch DEC-104 off for a comparison on the same seed. The first line of `combat.jsonl` holds the arguments of a run, so one that is cut off can still be read. The `creatures` stage also writes `fps-creature-parts` beside its pack.

### DEC-111 · Music checks

`--music-qa --seed=7` checks the 13 bundled cues, the throne opener, area transitions, pause and personal overrides using real audio streams. It also decodes the battle calls. Add `--with-music` to `--chapter-qa` or `--episode-qa` to exercise the installed playlist in a running level. Keep this off for weapon isolation tests.

### DEC-112 · Campaign water and movement

Run the normal compile command with your own client data to refresh both tiled worlds. Each `liquids` directory should have `wake.png` and `splash.png` alongside the animated water. These come from the player’s MPQs and stay under `_work`. Earlier packs can still draw the water without the two movement masks.

Use `--fixed-fps 60 -- --swim-qa --chapter=deadmines --swim=-48,-747,-8,-17.2,-756.9,-1.3 --seed=7` with the Godot .NET player. Read `swim.json` for the bank exit and ring and wake counts. A windowed run also captures the surface and an overhead view of the swimmer’s trail. Use `--fixed-fps 30 -- --chapter-qa --chapter=elwynn --seed=1 --only=jasperlode,crystal-lake` to check the approach, bow supply and first two objectives. Add `--wait-for-melee` to let the first melee attacker get two swings in view.
