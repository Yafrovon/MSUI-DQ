## DEC-106 to DEC-113 · Start here

The Alliance campaign from Northshire to Stormwind is playable from the title. Rules in FPS-LAW 11 and its amendments, chapters in SPEC 13, measurements in [VERIFICATION](VERIFICATION.md). Player acceptance is still open.

DEC-110 revises the first two chapters. Rebuild the Northshire floor with `--headless --path godot -- --bake-navmesh --chapter=northshire` after taking the new boundary. `--chapter=` is for fixtures. Normal play follows the title and the save. The new casters have their own rows in `data/campaign/northshire-spawns.json`. Regenerate them with the chapter script.

DEC-111 adds recovery drops, client battle calls and area, combat and boss music. See [MUSIC](MUSIC.md), [SOUND-LEDGER](SOUND-LEDGER.md) and [VERIFICATION](VERIFICATION.md). DEC-113 ships the 13 approved Suno recordings in `data/audio`. Personal overrides stay under ignored `_work/music/`. Use `--with-music` for installed tracks during a route fixture.

DEC-112 orders every chapter, adds a pace clock and reduces early potion drops. The chapter script also writes `data/campaign/elwynn-spawns.json`. Rebuild tiled worlds with `tools/compile-data.ps1` for the water masks. Older bakes still load without wakes. The Defias use the appearance data already in the creature pack.

**Where things are**

- `data/campaign/alliance.json` names the chapters and their films. `tools/author-campaign.py` writes levels, bestiary, bosses and the Scourge's places; change it there and run it again.
- `FpsGame.Zone.cs` loads a chapter's world. `FpsGame.Chapters.cs` runs objectives, saves and the road between chapters. `FpsGame.City.cs` dresses Stormwind. `FpsGame.Films.cs` and `Cinema/Film.cs` play the films. `World/ZoneSky.cs` is sky, light, storm and the view under water.
- `Core/Campaign` holds chapters, objectives and the save. `Core/Navigation/NavGraph.cs` finds ways outdoors; `World/NavQuery.cs` picks it or, in Blackrock Depths, the engine.
- Floors are baked per chapter with `--bake-navmesh --chapter=`. Doors are open in them, so the guide looks for a shut door on its way.
- Fixtures: `--chapter-qa`, `--zone-qa`, `--film-qa`, `--swim-qa`, `--flow-qa`. BUILD lists the arguments.
- `--presentation-qa` equips the wand by name and checks its mana cost and recovery (DEC-081, DEC-101).

**Traps met on the way**

- Jolt stops at 10,240 bodies by default and then nothing collides. `project.godot` raises it.
- A tile asked for exactly on its line can come back 33 yards off. The tile compiler now refuses to go on when an origin is off the grid.
- Film names live in data. They were missing once and the films silently did not play; a test and `--flow-qa` hold that now.
- `--fixed-fps 60 --headless` makes a bot run faster than life. Frame times need a window and a quiet PC.
- After changing `ZoneNav.cs`, bake every chapter's floor again; they are not rebuilt by themselves.
- `--chapter-qa` and `--flow-qa` share one save in `_work/qa-profiles`. Do not run them together.

**Open**

1. Play it. Difficulty, crowd sizes and the length of a chapter are set by a bot that aims perfectly.
2. The game needs a name. The title says AZEROTH FPS, the public repository MSUI-DQ.
3. Horde side, and everything after Stormwind: [CAMPAIGN-PROPOSAL](CAMPAIGN-PROPOSAL.md).
4. Three compiler fixes are worth offering to SuperUI-ARPG: far-away building shells, the tile line, and hidden creature parts (DEC-105). Not started. Its README in `vendor/` says which.
5. Frame pacing outdoors: p99 8 to 14 ms against the 8 of ENG-03, single frames up to 63 ms. The crowd and first-seen effects are the likely places to look.
6. Coming back with at least 50 health holds in the campaign only (DEC-108). Whether Blackrock Depths should do the same is Nico's.

## DEC-103 to DEC-105 · The pass before that

Nico's December 28 pass: a real title screen, and Roccor's extra arms. The [campaign proposal](CAMPAIGN-PROPOSAL.md) led to the five Alliance chapters above. Implemented and verified for fixtures. Receipts are in [VERIFICATION](VERIFICATION.md), the reasons in [DECISIONS](../DECISIONS.md).

- `FpsGame.Title.cs` owns the order: title, `EnterWorld`, curtain, `LoadWorld`, play. Fixtures still load the world at once. `Hud/FpsShell.Title.cs` lays the title out; `Borrowed/ClassicGlueScene.cs` draws the scene.
- `LoadStep` moves the loading bar from inside the blocking load. The 3D view is off until the end.
- `Core/Movement/Crowd.cs` turns a patrol's step that would enter a wide body. Fights do not use it; DEC-104 says why. `Enemy.Girth` measures the drawn model.
- `fps-ui` gained the login scene and theme, `fps-creature-parts` is new. The previous UI pack is in `_work/packs-before-dec103`. Rebuild both with the `ui` and `creatures` stages.
- New flags: `--title-qa`, `--crowd-qa` (`--headless --fixed-fps 60` to measure). `--creature-qa=<id>` now also photographs the death. `--until=<encounter>` ends a bot run at one boss, `--no-room` switches DEC-104 off. Bot runs may now start together: they used to share a folder when they began in the same second, and hang.
- A leg started with `--from-room=fineous-court` puts the bot among eight awake enemies and saves there, so it dies in a loop. That is the fixture, not the game.

**Open**

1. The game needs a name. The title says AZEROTH FPS, the public repository MSUI-DQ.
2. SuperUI-ARPG's compiler has the same hidden-parts gap (DEC-105). Upstream PR, not started.
3. The open points of the two passes below still stand.

## DEC-099 to DEC-102 · The pass before that

Nico's second December 27 pass: saves that wait for safety, later bosses that force a better weapon into the hand, a magic bullet for every gun, different looks and sounds for everything else, and spells with real depth. Implemented and verified for fixtures. Receipts are in [VERIFICATION](VERIFICATION.md), the reasons in [DECISIONS](../DECISIONS.md).

- `CheckpointCalm.cs` decides when it is safe. `Arsenal.Upgrade` holds the ladder. `data/game/weapons.json` has the ten upgrades and every look, tint and sound.
- `Weapons/MagicBullet.cs` and `shaders/bullet.gdshader` draw rounds, bursts and blade cuts. It is posed per frame and must stay out of physics interpolation, or each piece is stretched on its first frame.
- `ConjurationMesh.cs` splits every spell piece into a solid and a glow surface. `relief.gdshader` lights the solid one. Both include `conjuration_motion.gdshaderinc`; change motion there.
- A hit can be a headshot when `FireMode.Physical` says so. It no longer depends on the sound.
- New weapon sounds need `fps-ui` rebuilt. The previous packs are in `_work/packs-before-dec100` and `_work/packs-before-dec101`.
- New flags: `--upgrade-qa`, `--arsenal-qa`, `--relief-qa` (both with `--fixed-fps 60`), `--weapon-audio-qa --items`, `--performance-qa --spells`.

**Open**

1. **Should a save also wait for health?** See VERIFICATION. Suggested: do not replace a save while below 50 health. Restoring exact health stays as it is. Ask first.
2. **A win is lost if the player dies before the room is calm.** It follows from the same rule. The alternative is a save beside enemies.
3. **Disk.** On December 28 a Codex clean-up across all projects, approved by Nico, permanently deleted 235 older videos. **The three finished films in `_work/brd-film` and `_work/release/MSUI-DQ-Intro-10s.mp4` were among them.** It also deleted most screenshots older than a day, so 38 runs cited in VERIFICATION keep their results but not their pictures. On the same day this project's own clean-up moved 576 old screenshots to the Recycle Bin. About 6 GB of old packs, test checkouts and run logs are still there; delete none of it without Nico's word.

## DEC-093 to DEC-098 · The pass before

Nico's December 27 pass: the Ring as an event with two champions, Blackrock Depths' own unlock order, the Seven one at a time, Roccor and the Houndmaster, weapon sounds, the bow and the axe. Implemented and verified for fixtures. Receipts are in [VERIFICATION](VERIFICATION.md), the reasons in [DECISIONS](../DECISIONS.md).

- `FpsGame.Unlocks.cs` stages the key, scenery, tomb and chest. `FpsGame.Ring.cs` runs the pair. `World/DoorNavigation.cs` gives each door the polygons beneath it, so a shut door is shut to the navmesh as well.
- `Enemy.cs` holds lead, marks, lanes and the kennel. `SpectralHound.cs` and `EnemyMark.cs` draw them. The numbers live in `data/encounters/roccor.json` and `grebmar.json`.
- `Borrowed/GameAudio.cs` trims each weapon clip to its onset and levels it. New weapon sounds need `fps-ui` rebuilt; new doors and scenery need `fps-gameobjects`. The previous packs are in `_work/packs-before-dec093`.
- New flags: `--unlock-qa` photographs every station. `--weapon-audio-qa` records the live bus and needs a real audio device at normal speed. `--duel` with `--from-room` removes ordinary enemies so one boss can be measured. `--signature-qa` needs `--fixed-fps 30`. `--campaign-qa` needs a window.

**Open**

1. Later bosses gave supplies only. Answered and built: DEC-100.
2. **Bald NPCs have no hair texture.** Gorosh, Ribbly and the Twilight Emissary carry a beard or topknot whose type 6 slot the compiler leaves empty and paints magenta. The client now shows it dark. The fix belongs in `VanillaCreaturePackCompiler` upstream: a bald style names no texture, so take one from a styled row of the same colour.
3. A checkpoint could save beside an awake pack. Answered and built: DEC-099. The health half is open above.
4. **The bot dies in the opening rooms** since DEC-089, with and without these changes: one death in the entrance hall in every run, usually one more in the cell corridor. Two seeds of five now clear everything. Either it learns to fall back, or those rooms are too hard. Nico decides which.

## DEC-092 - Standalone build

Use the [single-checkout quickstart](../README.md) and [compiler provenance](../vendor/SuperUI-ARPG/README.md). Historical commands referring to sibling compilers are obsolete. DEC-091 and DEC-113 bundle all 17 project tracks.

## DEC-088 · Spell Workshop fidelity

Start with [the campaign guide](CAMPAIGN.md). For spell art see [verification](VERIFICATION.md) and [capture commands](BUILD.md). Keep all Godot captures and reference reels local. Neither MSUIClient nor FFmpeg is a game dependency.

- `EnemyAttack.Signature` selects a cosmetic form independently of kit and damage. `ConjurationMesh.cs` builds shared parts at load. `Conjuration.cs` poses those parts in windup, release, flight and contact. `conjuration.gdshader` handles the material and per-piece motion. Retain the original source kit and impact event.
- Reference the December Workshop's Signatures-27 and revised Tomes-FE8 reels, along with StudioSketch and StudioSurfaces. Review the clip from anticipation through fade. Keep the damage footprint legible when placing effects on a giant or around a first-person player.
- Visual review remains open. Check normal speed in a group, turning through a nova, low ceilings and wall impacts. The chaptered reel isolates one attack per form. The full campaign clears below predate this presentation pass.

## DEC-087 · Full Blackrock Depths

Start with [campaign controls and progression](CAMPAIGN.md), [setup and QA commands](BUILD.md) and [evidence](VERIFICATION.md). All earlier four-boss endpoints, full-health death resets and ranged-only controls are historical. The 29 encounters include one seeded champion and all Seven. Every other victory gates Dagran. No session snapshot is written to disk.

- Latest full clear at `_work/episode-qa/20261217-065757/route.json` reached the Imperial Seat and the tally. Seed 7, shared +25%, 21:57 game time, 718 kills, two deaths and all 29 encounters. The route and 34-variant visual test both exited cleanly after addressing a race between .NET finalizers and C# binding shutdown. The separate interaction fixture tested the other brazier order and all three secret triggers with isolated placements. 153 core tests pass.
- The first continuous seed-7 headless application-input clear reached the tally after 43/43 main-route rooms and 29/29 bosses. Its 25:57 run included seven deaths and no side secrets. See `_work/episode-qa/20261217-064320/route.json`. Further tuning after this receipt includes the short vault and tomb fights, optional supplies and approach checkpoints. A subsequent attempt exposed a navmesh corner cut descending toward the Black Anvil. `Room.Approach` now provides measured walking points to the HUD and bot at the bend.
- Checkpoint ownership lives in `FpsGame.Campaign.cs`. Save only outside active boss fights and the Ring waves. Death and F9 restore the same immutable simulation values. Body and actor collisions are re-established on a physics tick. The restored actor node references can change. Room population is keyed by source GUID to preserve cleared areas.
- The first four fights retain their earlier source kits and special mechanics. The extended campaign uses independent encounter rows, threshold changes, radial and swept fans, floor waves, moving melee pulses, dash follow-ups, fields and source reinforcements. SpellMotion and the borrowed accent renderer add layered shader motion to those kits. The current campaign recipe requires locally rebuilding the old packs.
- `--episode-qa` ends at Dagran. `--m7-qa` still stops at the Ring. `--from-room` is an isolated diagnostic only. Never report headless render deltas as GPU performance. The long-run 144 Hz target, audio playback on hardware, reaction windows and visual feel still require player-side assessment. Do not infer acceptance from fixture results.

## DEC-086 normal play boot

Owned PID78756, visible SuperUI-FPS (DEBUG) window confirmed responsive. Plain --path godot, no scripted input. World loaded2297ms, seed639246667840503032, FireStaff>Blunderbuss>FrostStaff>Bow, shared+25%/13.5yd/s,23rooms166enemies. _work/normal-play-dec086.log/.err; stderr empty. Controls left with Nico.

## DEC-086 - visible hound headshots (fixture verified)

The Bloodhound's old fixed head region was about 0.6 yd below its visible animated skull/muzzle; Mastiff had no head region. Previous DEC-079/083 tests aimed at Enemy.HeadCenter, so they did not verify the visible anatomy and their hound headshot claim was insufficient. Baseline --hound-head-qa --hound-head-baseline --seed=7 reproduced 12/12 nonlethal shots with zero critical events, aimed independently at source skull bone22/key6 and muzzle attachment17: _work/hound-head-qa/20260910-194112/results.json, build d3ea9ac9-2d6c-40f3-80bd-084fa93ded59.

Both source DarkHound variants now bind head collision to animated Attachment_17 with local offset [-0.1,0.04,0]; world radius 0.45 yd for Bloodhound8921 and 0.5 yd for 1.15-scale Mastiff8922. EnemyRow.HeadOffset is validated; attached HeadCenter and collision use the same transformed local offset. Existing humanoid default offset remains. Normal HP stays 60/30, centered starter LMB stays 30 body / 60 physical head damage. No target snapping or full-body critical region.

Final --hound-head-qa --seed=7 PASS: _work/hound-head-qa/20260910-194915/results.json, build 6b5775b5-ed9b-48f9-ba65-6f0de4def5ff, 1920x1080, isolated _work/qa-profiles/fps-interface, player 13.5 yd/s and pursuing hounds 14.85 yd/s. All 120 actual starter shots killed in one shot with critical events: both hound entries, skull/muzzle/snout targets independent of configured head, Stand/Run/AttackUnarmed poses, front/side angles, 5/15/25 yd, plus live frontal pursuit at 15/25 yd. Pose fixtures freeze actor physics but retain source animation; pursuit uses live AI. No direct damage calls or modified health. Torso negative control remained 30 HP with zero criticals. Source aim and hit captures visually inspected. Stderr empty. This is anatomical fixture verification, not full-route performance or player acceptance.

Intermediate _work/hound-head-qa/20260910-194501/results.json passed 118/120 with the narrower initial region; two frontal bite-pose snout shots at 15/25 yd failed. Final offset/radii cover that motion. Intermediate speed was 10.8 yd/s; final fixture explicitly applies +25% through PlayerBody without saving preferences. Earlier startup attempt failed roster validation until attachment17 was allowed; its logs remain. 132 core tests pass; client and Release core/isolated PackBuilder builds clean; source gate 238 paths passes. No sibling edits, pack rebuild, server actions or player profile deletion. Existing full-arena performance issue remains open. Only Nico grants player acceptance.

## DEC-085 normal play boot

Owned PID117536, plain --path godot, visible SuperUI-FPS (DEBUG) window confirmed. World loaded2265ms, seed639246658138697115, FireStaff>Bow>Blunderbuss>FrostStaff, shared+25%/13.5yd/s,23rooms166enemies. _work/normal-play-dec085.log/.err; stderr empty. Leave controls with Nico.

## DEC-085 - boss upgrades and headshot flare (fixture verified)

Grebmar now opens with a moving whirlwind and ranged Shout volley. Whirlwind: 1 s tell, six radial 8-damage pulses spaced 0.35 s, 4.5 yd reach, movement factor 0.35 during the existing Fire burst; spinning source model, source Whirlwind 15589 impact and additive sweeping strips. The ranged adaptation uses his own Demoralizing Shout 13730, three 18-damage bolts over 18 degrees, 16 yd/s, 0.9 s tell, 5 s cadence. They replace his old Pummel/charge patterns; phase-2 ground Shout and the source hound releases remain. Sound-only source cast kits now play even when they have no mesh (Pummel and Ground Tremor previously failed the visual-presence guard).

Roccor retains orb/charge/tremor and adds 24 distinct, planar, small boulders: Earth Shock 13728 with source Boulder 9483 travel only (effect 914, Spells/Boulder_Missile.m2), scale 0.38, 12 yd/s, 12 direct damage, 1.2 yd / 8 splash, 1.1 s tell. The 15 s pattern timer ignores phase cadence multipliers; an existing committed attack can defer actual launch. Final observed launches were 16.133 s and 32.516 s after wake. Full-circle fan endpoints no longer duplicate a direction. Tremor and detonation rings use animated flecks in their additive shader; solid fissure debris stays solid. Boss HP is unchanged. Local spell pack rebuilt via the existing sibling compiler binary (no sibling edits): 113 spells, 115 models, 543 assets, content e151c279a0b8db0639b31baaaa37fbb4a71e172ce955a73840c803322aa8e320.

Encounter.ActivateAfterEncounter gates Roccor's idle path, sight and group wake on Gerstahn's awake/dead state. A direct player hit on Roccor still intentionally engages him. Resetting living bosses re-locks the gate if Gerstahn remains unbeaten/asleep; completed Gerstahn keeps it open. Source coordinates and patrol path remain. Final normal-stage fixture: 5 s held with 0 planar drift despite a group alert; actual shotgun hit on frozen source-staged Gerstahn opened the gate, Roccor moved 3.443 yd; resetting both re-locked it. Other actors were frozen during this check.

Headshot is a separate top-center HEADSHOT flare under the boss bar: source Friz font, gold-white additive outlines, source Cooldown/star4 flare/sparks, brief pop/rise and 1.15 s expiry. Pickup/error messages use a separate lower row; existing voice and crosshair remain. An actual starter headshot on a frozen ordinary dwarf killed it, emitted the flare, and expired correctly. Source artwork inspected in screenshots.

Final --boss-upgrade-qa --seed=7 PASS: `_work/boss-upgrade-qa/20260910-193431/results.json`, build 57daf99a-4aaf-4541-87dd-061f649f8f8b, 1920x1080, isolated `_work/qa-profiles/fps-interface`, shared speed 0% / 10.8 yd/s. All gate/headshot checks pass, six whirlwind pulses, nine Shout projectiles, two boulder volleys of 24 unique horizontal directions with source model children. Boss fixtures use source definitions at the entrance with chase speed 0 and player-damage callback suppressed; charge and whirlwind movement remain active. Boss screenshots use a raised inspection camera. Six captures; boulder capture at 0.55 s visibly shows the spread after clearing Roccor's body. This is not a full route, difficulty, listening or performance result. Stderr empty.

Earlier evidence: 192809 failed because the fixture omitted StageEpisode (fixed); 192901 PASS but close-charge body obscured some captures; 193152 PASS with raised camera and final headshot art, but boulder capture at 0.12 s was still inside the boss silhouette. Final changes after that were capture timing only. 131 core tests pass; client, Release core and isolated Release PackBuilder builds have 0 warnings/errors; source gate 237 paths passes. No server actions, sibling edits or player profile deletion. Existing full-arena performance issue remains open; only Nico grants player acceptance. Normal manual play is launched after checks, with no scripted input.

## DEC-084 - clean staff shots and audible elemental firing (fixture verified)

Nico reported icon-like images in front of staff shots and missing/inaudible spell cues. Staff modes now set ShowCastVisual=false, skipping first-person hand-cast geometry while firing sound remains unconditional. The actual source missiles, lightning and impacts remain. Frostbolt source259 emitter2 was visibly drawing large snowflake cards near the camera; HiddenTravelEmitter=2 hides that source layer while preserving its animation bindings. Remaining frost particle quads scale0.5; Arcane408 glitter quads scale0.2. These settings affect player weapon travel only. Frost Nova's source cast-phase area is placed at the player's feet plus0.12yd instead of on the viewmodel. Gameplay damage, ammo and cadence unchanged.

All staff source sound kits are prewarmed across base and item profiles. PlayerSpells is a dedicated mix feeding the existing Combat bus, with compressor threshold-18dB,ratio3,makeup5dB,attack100us,release80ms. Staff cues omit the prior-3dB pad; physical gun/bow routing and player music/volume preferences remain unchanged. Source sound identities: fire1484,arcane1641,frost2559,lightning2561,nova3076. WAV audit found these clips present/non-silent, roughly-15 to-21dB RMS before mixing, versus gun-12dB RMS. Thus the finding is a weak mix, not missing files; fixture verifies runtime playback. No invented sounds or assets.

Final --staff-qa --seed=7 PASS: `_work/staff-qa/20260910-185055/results.json`, buildf5ea0791-e882-4ee1-a8ba-9b9c6927897e,1920x1080, isolated QA profile. All5authored item profiles/15modes fired through scripted application input,100Mana per mode, source item models, empty source world and self-damage callback suppressed. Every row has matching source-kit playback,active voices,zero viewmodel casts and player-spell bus peaks between-14.94 and-9.68dB with music playing; projectile modes launched. Six captures; final Frostbolt and orb captures visually inspected alongside the earlier fire shot. No full-route/balance/performance/listening acceptance claim. Earlier `_work/staff-qa/20260910-184621/` passed playback checks but screenshots exposed oversized snowflake/star particles, subsequently fixed. Both stderr files empty.

128coretests pass; client/Releasecore/isolatedPackBuilder builds0warnings/errors; sourcegate234paths. No source pack rebuild, sibling edits, server writes or profile deletion. Existing full-arena performance issue remains open. Nico accepts listening quality and feel.

## DEC-083 - reliable centered shotgun damage (fixture verified)

Nico reproduced three body shots and nonlethal headshots. The root cause was the exact-threshold pellet budget: six random5damage pellets made30 body/60 head possible only when every pellet landed with the same classification. This was not a hidden health multiplier. Normal episode staging audited161 ordinary actors across entries8889/8890/8891/8892/8912/8921: all60HP. The earlier5yd checks missed the practical-range failure.

Baseline `_work/shot-damage-qa/20260910-044741/results.json`:19/36 range cases failed (0at5yd,7at15yd,12at25yd). A centered Overseer25yd body sequence was60->45->20->0;15yd head was60->5->0;25yd head60->20->0. One hound25yd low-body aim was not centered and is separately identified in the result. No direct damage calls or modified enemy HP.

Starter Primary now uses data-authored CenterPellets. If the camera ray hits a hittable, the full6x5=30 budget resolves once on that target, including a single stable2x head classification for60 damage. It cannot add a second scattered budget. If the center misses, normal glancing pellet spread remains. Same refire, maximum ray range, ammo, source smoke/blood and three cosmetic source streaks; no enlarged hitbox, target snapping or health change. RMB retains DEC-082 instant65damage/3target/6-use behavior. A centered primary hit is now one damage event/headshot event, not six; the existing per-burst blood throttle already produced one full spray. Source rule/spec/decision updated together.

Final --shot-damage-qa --seed=7 PASS: `_work/shot-damage-qa/20260910-045317/results.json`, build6f531717-f0c9-4d77-9241-d89428f95d27,1920x1080, isolated QA profile, shared movement boost0%/base10.8yd/s.36/36 centered cases across all6 entries at5/15/25yd pass: body health30 then0; head0 after one shot. Normal60HP source actors, frozen physics with source animation active. Six additional normal-AI movement cases pass for Overseer/Warden/hound, body30->0 and head0; actors moved2.12-8.32yd before first shot (more between body shots). Head cases fire after0.7s of active movement and re-aim through the normal input path.25yd body/head captures saved; head capture visually inspected. No full-route/performance/player-acceptance claim. Stderr empty.

Intermediate `_work/shot-damage-qa/20260910-045016/` passed35/36 and all6 active cases; the remaining hound case aimed at a terrain-obscured low foot point (centered=false). Final fixture aims at the visible flank of its spherical body above the floor and outside the head region, preserving the same distance, normal HP and required two shots. Baseline evidence remains intact.

128coretests pass; client/Releasecore/isolatedPackBuilder builds0warnings/errors; sourcegate233paths. No source pack change, sibling edit, server action or profile deletion. Existing full-arena performance issue remains open. Normal manual play starts visibly without scripted input; Nico accepts feel.

## DEC-082 - instant RMB with cooldown fill and reactive ready light (fixture verified)

Nico rejected the pre-fire charge. Starter RMB now resolves immediately from the crosshair as a65damage piercing ray through at most3 distinct targets, then recovers for1.6s (the former0.6s charge plus1s recovery). The muzzle tracer remains cosmetic. A fresh click is required; holding or pressing during recovery cannot queue another shot. LMB works during recovery. Six starting uses,2Shot per use, shared shell refills and character headshot speech remain. Explicit PressOnly/InstantHit mode fields keep this data-authored and engine-free cadence remains in Arsenal. World collision stops piercing; body/head RIDs count as one enemy.

HUD reuses the source status-bar fill to climb during cooldown. Completion triggers a0.9s gold additive ButtonHilight-Square pulse, then fades; empty ammo suppresses readiness. Both recovery and ready screenshots visually inspected. This is the requested reactive ability treatment using existing vanilla UI art, with no new assets.

Final --loadout-qa --seed=7 PASS: `_work/loadout-qa/20260910-044028/results.json`, build4af97082-7dd5-4856-9334-bbd61e277032,1920x1080, isolated QA profile. Frozen60HP source dwarves at8/10/12/14yd, aimed at nearest head: first3 dead within the45ms sampling window after click, fourth60HP, ammo10. Separate5yd low body shot killed without a headshot. Controlled world-layer collision box blocked damage to a source enemy behind it. Recovery fill0.427 at sample, ready glow true after completion and false after expiry. Checkpoint ammo restored; speech triggered/throttled; all16voice maps decoded; six paid uses, dry seventh and free LMB pass. Six screenshots. Fixture has scripted input/frozen actors and a temporary invisible obstruction; no full-route, performance or player acceptance claim. Stderr records a WASAPI output-device invalidation during the run; all assertions completed. Normal launch checks audio startup again.

Rejected first fixture `_work/loadout-qa/20260910-043747/` retained: old far-ground aim passed over the nearest dwarf (later3 were hit), and the first piercing headshot consumed the6s voice cooldown before the later headshot check. Corrected fixture aims at nearest target and waits for voice cooldown. Ready glow made brighter after visual review. These are fixture/visibility corrections, not weakened gameplay assertions.

128coretests pass; client, Release core and isolated PackBuilder builds0warnings/errors; sourcegate232paths. No sibling edits, profile deletion, server writes or pack changes. Existing full-arena performance issue remains open; listening and feel acceptance belongs to Nico.

## DEC-081 - six paid shotgun RMB shots and headshot speech (fixture verified)

Nico replaced the proposed DEC-080 second starting weapon with one shotgun: unchanged unlimited LMB (6 pellets x5 damage), finite RMB (0.6s automatic charge after a click,65 damage per target, up to3 distinct enemies,2 Shot per use,1s refire). Start with12 Shot, exactly6 RMB uses. Per-mode ammoType permits finite alt fire on an infinite-primary weapon. HUD displays RMB uses and LMB infinity; ordinary shell pickups refill the shared Shot reserve. All4 boss weapon rewards remain; first reward is a seeded staff. Guttbuster's earned secondary is restored to120damage. Starting ammo is explicit data and checkpoint restoration is exact.

DEC-080 headshot speech remains: source congratulate emotes for all16 race/sex choices (53 decoded variants), selected character voice,6s cooldown shared with pickup speech, no overlapping player speech. Actual headshot event triggers the line; repeat pellet events are throttled. Physical piercing shots support head hits and count each enemy once, excluding both head/body RIDs; pierceCount3 stops at3 rather than4.

Final --loadout-qa --seed=7 PASS: `_work/loadout-qa/20260910-042905/results.json`, build4883c0cd-e9f8-450d-8464-4dd48e0b1c06, isolated `_work/qa-profiles/fps-interface`,1920x1080. One starter/12Shot; scripted RMB into4 frozen60HP source dwarves kills first3, fourth remains60HP, reserve10. Direct checkpoint restoration after giving bow returns one shotgun/12Shot/0Arrows. Normal starter headshot event speaks once and immediate repeat is suppressed; all16source mappings and53decodes verified. Six paid RMB events exhaust reserve, seventh produces no shot, LMB still fires free. Initial and dry HUD captures visually inspected; four captures total. --death-qa PASS: `_work/death-qa/20260910-043008/death.json`; actual hound death2.97s, restoration4.63s, one shotgun/12Shot, collected bow returned to floor, hounds reset. Both stderr files empty. Earlier DEC-080 two-gun fixture evidence is superseded.

128coretests pass, client/Releasecore/isolatedPackBuilder builds0warnings/errors, opening149/149, sourcegate232paths. Episode planning regenerated:75available-weapon columns,32finite-only shortfalls, no starting carry-in or RMB damage credited. No source pack change, sibling edit, server action, profile deletion, or new full-route/performance claim. Existing full-arena performance issue remains open. Nico accepts feel and listening quality; fixture success does not imply player acceptance. Normal play: launch visibly without QA flags.

## DEC-079 - pursuit snarls and headshot clarity (fixture verified)

Hound pursuit has two dedicated positional voices using source attack kit574's five variants,0.1s gaps,source0.7 gain,35yd selection/45yd falloff,stable ID ordering after nearest-two selection. Suppress overlapping ordinary attack cues; pause with game and stop when owner no longer active. Default ActionMusic0.56 matches Nico's saved0.55999994; saved BRD music0.4 and all other profile choices preserved. No profile writes.

Authoritative physical head-area contacts carry HeadContact into engine-free2x damage classification; body hits retain bounded head-region check. No boss/magic/area critical bonus. Headshot counter/event drives0.3s orange crosshair plus throttled source-font Headshot message. This addresses ambiguous feedback and guards against reclassifying a physics head hit against a later animated position. Spread and per-pellet damage are unchanged.

`--pursuit-qa --seed=7` PASS: `_work/pursuit-qa/20260910-040506/results.json`, five captures; build2fef3c86-3357-4c58-b385-a6c303402b33,1920x1080, isolated QA profile.5/10yd stationary dwarf and moving human/hound shots each6critical pellets/60damage;15yd dwarf3critical pellets/45damage (no guaranteed one-blast kill at distance). Actor fixture health600,pain0; human moved little while holding casting range, hound moved from8yd to4.84yd. Source hound pursuit fixture uses three normal-moving hounds with attack damage0:23snarls over12seconds,119/120samples active,all5variants,max2voices,pause and removal-stop pass. Final stderr empty. No route/difficulty/full-performance/listening acceptance claim.126coretests pass, client0warnings/errors, sourcegate230paths. No source pack changes, sibling edits, or server actions. Existing full-arena performance issue remains open; Nico accepts feel.

## DEC-078 — faster metal and Frag Pulse (implemented; decode verified)

Untitled Metal Track rendered with FFmpeg7.1 atempo1.4, preserving pitch; MP3 duration145.24s ->103.76s (ratio1.39977, encoder padding included). Nico's Frag Pulse copied unchanged to ignored local cache,221.21s, SHA256 matches the supplied original. It is selected first on the next session, then normal shuffled crossfades resume. Track provenance is user-provided, not CC0; original download untouched. Manifest pins source/derived hashes, tempo recipe and firstTrack. Setup helper supports tempo renders and optional local tracks without public URLs. Dependency: `python -m pip install --target _work/audio-tools imageio-ffmpeg==0.6.0`, or provide `--ffmpeg` using the recorded7.1 binary. All five cache files verified. Decode/ratio/hash evidence: `_work/music-dec078-verification.json`. Godot build passes0warnings/errors. No gameplay change or new difficulty/performance claim.

## DEC-077 — combat feel and louder metal (fixture verified; player acceptance pending)

Removed action-music12dB pad and8dB prison duck; saved player sliders/mute preserved. Added Kistol's CC0 Untitled Metal Track (145.20s) to pinned optional downloads; four files verified/decoded. `docs/MUSIC-CANDIDATES.md` records creator sources, CC0/CC BY terms and the currently$17.99 D.E.M.O.N option; no purchase.

Opening ordinary entries8889/8890/8891/8892/8912/8921 now60HP,2x physical direct head hits. Query-only0.28yd head spheres follow source helmet socket11 for humanoids, explicit authored hound head region; engine-free Headshot rule and existing damage funnel. Initial fixture exposed Torturer head above the old locomotion capsule; fixed with animated ray-only head coverage, not oversized movement capsules. Ground magic arcs added to five melee Anvilrage rows without existing ranged pressure,0.8s tell,40degrees,22yd,14yd/s,18damage,7s jittered cadence; existing Warden/Guardsman ranged kits retained. Secondary startup2.5–5s after wake, not after idle. Roccor Ground Tremor6524 is available from wake; phase2 now1.1x cadence, phase3 remains1.2x. Updated law/spec/decision and episode planning budgets (75columns,32finite-only deficits; unlimited starter remains the fallback, no new supply claims).

Evidence: `_work/combat-feel-qa/20260910-034636/results.json`, seven head aim captures and roccor-tremor.png. Build b5b13d65-34e4-4522-adf1-43734ea8bb54, seed7, isolated `_work/qa-profiles/fps-interface`,1920x1080, shared speed0%/10.8yd/s. Scripted5yd starter shots into frozen60HP source actors: all seven model cases30HP after first body blast, dead after second; all one head blast dead (both Torturer displays8790/9350). Stationary source melee and boss fixtures verify sword cast and Roccor five orbs/two tremors/one EarthShock detonation while2700HP. Boss player-damage callback suppressed; no route clear/difficulty/performance/listening acceptance claim. Final stderr empty. Earlier rejected fixture `_work/combat-feel-qa/20260910-034209` retained as diagnostic evidence.

125coretests pass; Godot client and isolated Release core/packbuilder builds0warnings/errors; four pinned audio files verified; opening149/149 source spawns; sourcegate229paths. No sibling edits/server writes/profile removal. Existing full-arena performance issue remains open. Run new `--combat-feel-qa --seed=7` for this fixture. Normal play uses Godot `--path godot` without QA flags and a visible window.

## DEC-076 — six QuakeDoom intensity upgrades (implemented, fixture verified)

Base speed +20% to10.8yd/s, default shared+25% now13.5yd/s for player/enemies; vertical physics unchanged. Larger source blood sprays on guns/arrows, source muzzle smoke, staggered nearby source vocals, continuous110s BlackRockJail.wav/kit6597 throughout prison with BRD/action mix adjustment, selected race/sex cheer/thank for weapon/useful-health collection, enemy energy accents4x HDR RGB. Updated FPS-LAW/SPEC/DECISIONS. Source recipes rebuild local UI/items; former local items were stale and lacked starter15323.

Final --intensity-qa --seed=7 evidence: `_work/intensity-qa/20260910-030521/` results.json/review.md/receipt.json and four captures. PASS:6gun hits/one spray/smoke,2arrow hits/two sprays, health+loot speech/full-health silence, ambient vocals, prison boundary fade/return,13.5tuning,1741audio decodes; stderr empty.121coretests pass, client+packbuilder0warnings/errors, opening149/149, source gate224paths. New flag uses isolated `_work/qa-profiles`; fixture600HP actors/frozen physics/direct collect/staged energy are labelled, no full-route/performance/listening claim. No sibling edits, no server writes, no profiles removed. Player acceptance pending Nico. Existing full-workload performance issue remains open. See review for rejected first-fixture/sandbox-startup diagnostics. 
DEC-076 normal boot: owned PID67148, plain --path godot (no QA/bot input). _work/normal-play-dec076.log: Forward+/Quadro RTX4000, vsyncEnabled, source jail6597/110s loaded, shared+25%/13.5yd/s, seed639246064310553970, FrostStaff→Bow→Blunderbuss→FireStaff,23rooms166enemies7doors70authored26activepickups. World startup2223ms; stderr empty. Saved settings/profiles preserved; menu awaits Nico. Do not inject controls.


---

## DEC-075 final audit — two complete full runs, fixture verified

Nico explicitly reauthorized full bot runs to measure intensity, spell looks and boss behavior. This supersedes historical no-bot notes. No agent delegation, sibling edits, MSUI launch, server writes, or profile deletion.

| Full run | Exit game time | Wall elapsed | Deaths | Kills | Result |
|---|---:|---:|---:|---:|---|
| `_work/episode-qa/20260909-051955/` | 540.3s (9:00) | 593.3s including2s tally hold | 5 | 133 | 4bosses,18/18route stages,exit+tally PASS |
| `_work/episode-qa/20260909-053217/` | 532.2s (8:52) | 589.4s (9:49) at exit | 3 | 130 | 4bosses,18/18route stages,exit+tally PASS |

Both use seed7,2560×1440,shared+25%,vsyncEnabled,normal health/damage/source spawns,earned FireStaff→Bow→Blunderbuss→FrostStaff. No from-room/granted weapons/teleports/durability modifications in either full run. Wall includes screenshot/render overhead; both clocks are below1200s. No route timeouts/skipped-stage recovery. Some adjacent approach stages naturally take0s because an open-room boss is already awake; these are logical route records, not18independent arena clears. 0/3secrets and optional source rooms remain, so this is not100%kills. Opening completeness audit149/149passes.

Repeat leg costs including deaths/collection: entrance+Gerstahn163.7s; Roccor149.3s; Grebmar86.4s; Ring132.8s to actualexit (fixture134.9s includes2s tally hold). Winning attempt clocks: Gerstahn12.8s (16.2first run), Roccor50.2s after its reset, Grebmar76.7s, Gorosh59.9s. Roccor's initial distant wake makes awake time differ from actual duel: first run149.1sawake includes opening; activebotduelabout65s. Do not call that149s of shooting.

**Pressure/behavior measured:** opening repeat peak20nearbyawake enemies,9simultaneous tells,2opening deaths. First run guardpost143damage/51.4s. Gerstahn fired fan/orb/wave but dies much faster than historical45–90s target under current starter/supers; not automatically balanced. Roccor rockets median3.017s actualfire interval, postcharge tell minimum/median1.267s; all3source spells fire. Grebmar first run3arena deaths/428damage versus repeat0arena deaths/64damage afterbotsteeringfix. Gorosh0deaths bothruns, repeat0damage: perfect-aim/brain-tell bot is not human difficulty evidence. Mana/Arrows deplete and fallback starter is used; onlyone droporder/one of6champions is full-run verified.

**Fixes:** bot recognizes the moving patrol instead of stopping at stale home; uses FrostStaff and paid secondaries; bow distance hysteresis; local wall/ledge escape steering. Further isolated check revealed old `row.IsMelee || current.IsMelee` misclassified allbossrockets as melee and backed overcavernedges. Final bot uses actual pattern plus detonation, longer speed-based floor lookahead,24ydhome guidance, and stops rather than choosing an entirely unsafe lane. Initial isolated `_work/m5-qa/20260909-054553/` failed ledge safety (3deaths,2falls), despite ultimatelyclearing144.8s; preserved as rejected evidence. Final isolated `_work/m5-qa/20260909-054942/` passes59.3s,0deaths,minimum sampledY-84.20421,allphases. This is not added to the full-run totals, and the final bot-only refinement was not followed by a third full run. HUD nowselectsclosestawake livingboss within60yd and restores its bar after anotherboss ends; aggro unchanged. Diagnostic-only enemy CPU timing wrappers enabled solelyby --profile-qa.

**Spell appearance:** actualfight captures show distinct source nets, blue-violet spiral fans, orange rockets and feathered ground waves. Final isolated `warning-late-roccor.png` shows source adds spaced besideRoccor, visible soft boundary and dodgeable incoming fire at playable distance. At immediatechargecontact his body/weapon canocclude ground; retains player-review concern. Samples are not an exhaustive every-kit/MSUI comparison; no listening acceptance claim. No enemy infighting per coreguards/currentruntime.

**Performance FAIL / unresolved:** repeatbossroom median16.67–18.82ms,p9933.33–38.45ms at1440p/vsyncOn. First runmedians22–27,p99~39–43ms (Detentionp9967). Other ARPG Godot sessions ran concurrently; leave them alone. Repeat GPUmedians2.29–3.51ms,physics8.97–22.43ms dependingroom. `_work/profile-qa/20260909-054355/frames.json`: uncappedentrance median8.316/p9932.051; noAI6.073/22.586; noWorld8.262/22.309. Navigation420.35ms of871.61ms nestedenemycallbacktime over5s; sourceidle453.12ms includesnavigation. DisablingAI materiallyreducesphysics; remainingp99alsoexistswithoutworlddraw. Hostcontention/remainingunisolatedwork prevents cleanattribution. NoENG-03largest-arena+60projectilepass orzero-hitchclaim from these runs. Do not tune gameplay down to hide this.

**Checks/evidence:**121coretests pass, client0warnings/errors, sourcegate222paths passes, opening149/149. Report `_work/episode-review-dec075/review.md`, receipt.json, eachrunroute/combat/room-framepacing/tally captures. docs/currentrequest/law/spec/decisionsupdated. Status: implemented and verified for namedfixtures; player accepted remains Nico-only. Current run timing requirement achieved forseed7; outstanding: cleanfullworkloadperformance, otherchampions/seededloadouts, subjective closecharge/readability/pressure, secrets/interactions and fresh-PCshell evidence where not alreadyindependentlyverified. Normalplay is relaunched after this audit; bootreceipt follows.

---

## DEC-075 live audit — bot reauthorized, first full clear recorded

Owner explicitly requested full bot runs measuring intensity, visuals and boss behavior. Prior no-bot restrictions are superseded for this audit. Run1 `_work/episode-qa/20260909-051955/` is COMPLETE: seed7,1440p,+25%,vsyncOn, normal source spawns/health/ammo, four earned drops, no isolated-leg/teleports/door death injection. Exit540.3s game; fixture542.4s including2s tally capture; wall593.3s including rendering/capture overhead. 18/18route records,4bosses,133unique kills,5deaths,exit switch+tally. Gerstahn161.3cumulative/16.2winning fight; Roccor264.1cumulative (encounter timer149.1includes distant pre-aggro; bot engages around197s); Grebmar409.7cumulative/52.3winning fight,3arena deaths; Ring542.4cumulative/47.6Gorosh,noarena deaths. First2deaths in opening. FireStaff/Bow/Blunderbuss/FrostStaff seeded order. First opening audit149/149stillpasses.

Actual-fire telemetry: Roccor rockets median3.017s; stationary post-charge tell minimum/median1.267s; ground-wave tell1.017s. First boss fan/orb/wave allfire. Performance FAIL/unresolved: boss-room median22–27ms,p99~39–43ms; Detention p9967ms. Other ARPG Godot sessions use GPU/CPU; do not close them. Baseline before run2 GPU35%,4377/8192MiB. Run2 adds GPU/renderCPU/physics telemetry: opening GPU~4ms,physics~26ms; CPUwork is primary measured cost, not clean ENG acceptance.

Run2 ACTIVE: wrapper82128 (verify before stopping), `_work/episode-dec075-run2.log/.err`, evidence `_work/episode-qa/20260909-053217/`, same seed/resolution/speed/vsync. Corrected HUD chooses closest awake living boss within60yd and restores it after another boss ends; aggro unchanged. Bot bow hysteresis and local wall-avoidance added. Run2 exposed unsafe ledge escape nearRoccor: fell tolowerhazard and died, reset then continued. Counts towardrun2. Pending source edits add support-floor ray and24ydhome bound; NOT in running DLL. Also pending diagnostic timing wrappers in Enemy and FrameProfileQa to measure total/nav/idle/sight/stair cost before optimizing physics. Do not claim those tested until built/run. Source data gameplay remains unchanged.

Artifacts: RouteQa.Telemetry.cs records combat.jsonl, actual-fire/tell captures, weapon use, room frame tables, walltime. tools/report-route.py summarizespressure; combat-summary.json,boss-behavior.json inrun1. Captures visually inspected: opening trails legible, source net distinct, boss rings retainfloor; chargecloseup often occludesground, limited visualclaim. Update final VERIFICATION/CURRENT-TASK after run2 andperformance diagnosis. Only Nico grants player acceptance; firstfullclear is fixture proof only, not allseeds/sixchampions/fresh-PC shell/performancecompletion.

---


**DEC-075 (Nico, full bot run reauthorized):** Resume a complete entrance-to-Ring exit bot run, measuring total elapsed time including deaths, per-leg combat pressure, boss behavior, spell readability and frame pacing. This explicitly supersedes the previous no-bot instruction for this audit. Use the current +25% movement profile, normal damage/ammo/spawns and earned weapons; record seed/build/input and external renderer contention. Repair missing bot habits before tuning game difficulty. No skipped room, teleport, granted weapon or artificial durability qualifies as a full clear. Capture real attacks during the run, distinguish objective telemetry from visual judgment, and leave player acceptance to Nico.

Active: instrument and run --episode-qa --seed=7 --qa-speed=25 --vsync=on. Earlier no-bot notes are historical.


DEC-074 normal boot: owned wrapper61692, plain --path godot; [fps] vsync Enabled (play) | [fps] BlackrockDepths loaded in 2597 ms: 2266 placement(s), 1546 collision bodies, 384 textures; navmesh 28153 polygons; spawn (-34.0918, -68.0896, -456.9297) facing 4.71; seed 639245276422163914; drop order frost-staff > bow > blunderbuss > fire-staff | [movement] shared boost 25%; player 11.25 yd/s; enemy combat/patrol/formation scaled together | [fps] episode ep1: 23 rooms, 166 enemies staged, 7 doors, 70 authored pickups, 26 active; starter starter-blunderbuss, ammo None. stderr empty. Source gate220paths passes; receipt `_work/enemy-spells-dec074/receipt.json`. Leave controls with Nico.

## DEC-074 — no enemy infighting, shared soft spell effects, caster trails, faster nets

**Current owner feedback:** Enemies attacking each other is wrong. Apply soft additive glow rings to everyone/all spells; opening wand users need layered arcane-missile-like effects instead of pink triangles; nets should travel 10–15% faster. Standing instruction: boot normal manual play after changes; no route bot or injected gameplay.

**Implemented:** EnemyBrain and Enemy.Hit reject non-player attacker damage before health, wake, pain, status or boss handling. Enemy runtime targets the player. Enemy projectile/hitscan queries exclude allies; splash, moving waves and enemy fields only damage the player. Physical body collisions and source identities/positions remain. This explicitly replaces ENEMY-07's former infighting design; it was authored behavior, not a zone/faction-data error. Historical --infight-qa and its old acceptance evidence are superseded and must not be used as current requirements.

All shared Bolt accents now have a small luminous head, faint halo and two animated spiral ribbons plus a fine core, using the borrowed ARPG additive feathered shaders. Opening Torturer keeps source14032 and its existing fan/timing/damage, with blue-violet presentation. Shared GroundFront and OrbImpact use fine cores and faint broad halos for every owner; boss warning composition retains DEC-073 floor conformity. PackSpellVisuals now resolves source M2 blend metadata before name fallback, carries it into SpellSourceMotion's shader binding, and retains source cutout/additive/multiply semantics. Physical nets/arrows/debris do not acquire arbitrary energy overlays. Warden Hooked Net14030 speed11→12.375yd/s (+12.5%); tell/damage unchanged.

**Verified for fixtures:**121core tests pass, including all roster roles plus Boss rejecting enemy hits across five shot types while player damage still works. Client build0warnings/errors. Runtime query/damage paths audited. New --spell-art-qa freezes actors and stages the caster accent, actual net travel kit, and shared ground ring for artwork inspection only: no combat, route, or player input. Final1920×1080capture `_work/spell-art-qa/20260909-051257/caster-net-ground-wave.png`; `_work/spell-art-dec074-final.log/.err`, stderr empty. The source net's actual ShaderMaterial logs blend_add/depth_draw_never; caster14032 has no travel mesh surface, its layered accent supplies the visible missile. Initial diagnostic incorrectly counted StandardMaterial surfaces after shader conversion (0); final counts ShaderMaterial (1 additive source surface). Screenshot confirms two readable soft trails and floor visible through the shared ring. This is not an exhaustive render audit of every source spell or a gameplay/performance claim.

**Player accepted:** pending Nico. Original full-episode <=1200s clear and larger-population performance remain outstanding; no renewed route-bot authorization. Normal boot details and hash receipt follow after startup. No sibling edits, MSUI launch, server operations or profile deletion.

---


DEC-073 normal boot: owned wrapper48816; [fps] vsync Enabled (play) | [fps] BlackrockDepths loaded in 2381 ms: 2266 placement(s), 1546 collision bodies, 384 textures; navmesh 28153 polygons; spawn (-34.0918, -68.0896, -456.9297) facing 4.71; seed 639245266890240177; drop order fire-staff > blunderbuss > bow > frost-staff | [movement] shared boost 25%; player 11.25 yd/s; enemy combat/patrol/formation scaled together | [fps] episode ep1: 23 rooms, 166 enemies staged, 7 doors, 70 authored pickups, 26 active; starter starter-blunderbuss, ammo None; stderr empty=True. No QA/bot flags.

## DEC-073 — Roccor pressure, readable support, other boss variety, additive rings

Owner requests: Roccor too easy/melee plus one short fireball; separate overlapping adds, support about8–10shots with slow fireballs; boss large fireball every3seconds, charge then delayed escapable explosion, shockwave; use Spell Creator and apply concept to other bosses. Follow-up rejects opaque rings: use proper alpha/additive effects. Standing boot after changes, manual controls, no route bot.

**Implemented:** Roccor2700HP unchanged. P1 large Flame Shock13729 rocket at15yd/s,every3s,0.65s tell,32direct/4yd22splash,large orange orb; plus source Earth Shock13728 charge every12s,0.75s tell,locked destination,2.2xplayer dash/max2s. Stop at destination/collision/time limit; fresh stationary1.25s countdown then7yd45damage burst. No dash contact damage; this explosion affects airborne players. P2 adds actual grounded-only22yd Ground Tremor6524 wave at12yd/s,26damage,1s tell. P3 cadence1.2x. Sequential cast queue defers casts due during a charge; it cannot replace the escape tell. Numeric values are authored targets.

**Support:** snapshot near47899 revealed omitted original guids45909,90707,90812,90862; restored in roccor-arena at unchanged source coordinates/rows. Only90862 is a Fireguard; dwarves/hounds keep their own spell identities, no invented Fireguard pair or fireball hound. Every source Fireguard now uses its Heavy roster role:270HP=9full30damage starter blasts (about3Fire Staff direct hits),slow10yd/s Fireball15242,every4s with0.9s tell,hold12–22yd. Source radius.75; Roccor collider1.6 matches sourcebounding1.59735. Colliding separation applies to awake moving/holding enemies, respects frost speed; it neither relocates source spawns nor moves stationary blast tells. Source patrol/formation rules unchanged. Live spacing still needs Nico's play review.

**Other bosses:** Grebmar opens with Pummel plus committed Pummel charge/delayed6yd36damage slam; P2 adds grounded Shout wave, source hound releases unchanged. Every Ring champion now has two opening dodge responses. Melee champions get committed slams; ranged champions get differentiated projectile/floor wave combinations (Ok'thor rocket,Anub fan,Hedrum poison). Gerstahn already has fan/orb/ground wave and is unchanged. Source kit IDs retained.

**Spell Creator/rejected rings:** read ARPG ComposedSpell.cs, SpellComposition.cs and AttackAccent.cs; local borrowed FpsBossComposition reuses strip/fissure composition geometry with data/game/boss-effects.json. First preview used blend_mix and looked solid; Nico rejected it. Final uses ARPG additive strip shader, sin^1.5 feathering, restrained fine core, broad14%halo, transparent42%countdown, no depth writes; actual solid rock debris keeps normal material blending. Closed rings have no seam fade. Fixed outer boundary=damage radius, contracting inner boundary=time remaining. One25x25 source-floor height map per warning conforms both lines to uneven WMO, sampled in vertex shader; no per-frame physics queries. Existing moving GroundFront waves now also use fine50%core plus12%halo instead of thick saturated band. No sibling edits or creator app/MSUI launch.

**Verified for fixtures:**121core tests pass, client0warnings/errors. Boss opening variety, locked-charge arrival/full tell/no override, reset, baseline Quake turn/reversal escapes blast,3srocket data, support9starter-hit/source-spell assertions. Ranged test now derives wait from its slower authored cadence; outdated forced Caster-count assertion replaced with real projectile-role coverage perDEC-042. Opening audit149/149stillpasses. Source gate219paths passes. Budgets recomputed75cases/26finite-onlydeficits, no supplies added. No full-route/timing or larger-population performance claim.

**Static visual evidence:** --boss-art-qa freezes gameplay and stages source model5781 plus the recipe at the entrance floor with a raised inspection camera. No combat/input/bot. Initial rejected captures `_work/boss-art-qa/20260909-045138/`. Final additive warning/impact `_work/boss-art-qa/20260909-045428/`, log `_work/boss-art-dec073-additive.log/.err`, empty stderr. Warning capture confirms continuous floor-conforming light with floor detail visible. The later moving-wave styling is build-verified, not separately captured. These are art/core fixtures; movement/spacing/danger/subjective effect acceptance remain Nico's. Only Nico grants player accepted. Full<=1200sEpisode1 still outstanding; no route-bot authorization.

Normal play launched owned wrapper48816 (verify process before any later operation), plain --path godot, fresh-build FPS_WORLD, `_work/normal-play-dec073.log/.err`; no previous normal instance remained. Leave controls with Nico. Boot details appended after startup.

---


DEC-072 normal boot receipt:2363ms, seed639245253966567394, Fire Staff > Bow > Blunderbuss > Frost Staff, shared+25%/11.25yd/s,23rooms162enemies7doors70authored26activepickups, vsyncEnabled, empty stderr. Nico is interacting; leave this instance alone.

## DEC-072 — adjustable speed, torch transparency, secondary recovery, first staff

Owner requests: shared20–30% speed boost in adjustable5% steps; fix yellow-square lamps; fix failing secondary attacks; Gerstahn should drop a staff. Standing instruction: boot normal play for Nico, no route bot.

**Implemented:** Options “Everyone's speed” minus/plus,0–50% in5% steps, initially+25%. Baseline9 becomes11.25yd/s. Horizontal player tuning and enemy combat/dash/patrol/formation speed scale together; jump/gravity and authored attack/projectile/tell clocks remain unchanged. Saves movement/boostPercent in existing fps-options.cfg, applies immediately. Static fixtures default0; profiles preserved.

All9 base/named Charge secondary rows now start from one click and release automatically at the authored delay. Lightning stays held. RMB takes priority over simultaneous LMB/pending charge, preserving power for the super. Recovery clicks do not queue. Action icons show LOW/red cost when insufficient; lightning threshold is1Mana rather than a full second's drain. Actual lightning bug fixed: failed empty ticks accumulated unpaid drain, blocking later refills. Only paid ticks now advance consumption. Costs/cadence/recovery unchanged.

Gerstahn gives the first staff in the seeded four-upgrade permutation, moved to first place. Remaining3upgrades retain relative order, no duplicates/missing drops. Item profiles remain seeded. Overrides unrestricted first-drop ENC-09.

**Torch diagnosis verified:** previous fixes inspected DarkIronLight01, but the entrance uses WORLD/GENERIC/PASSIVEDOODADS/LIGHTS/TORCH.m2 (51placements). Source blend2 yellow glow cd2d56b029143af2 has alpha0–153. Godot's import discarded transparency before the external pack texture was bound. Local Borrowed/RegionPack restores wowBlendMode extras, and VanillaWorldMaterials consumes the metadata. Restores cutout/additive modes consistently too. No sibling/source-reader or pack changes. Before rendered as depth_draw_opaque; after alpha with depth_draw_never. Paired1920×1080static preview shows the background entrance torch rectangle removed and its source edges/cage visible. Preview duplicates one prop and aims a diagnostic camera; no gameplay bot. Initial sandbox launch crashed before startup; elevated render succeeded; corrected render stderr empty. Player visual acceptance remains pending.

**Verified for fixtures:**118core tests pass, client0warnings/errors, source gate215paths pass. Every base/named secondary emits after one click with available power;3lightning profiles recover after prolonged empty hold and refill;100seeds preserve staff-first unique drops; all11speed steps meet direction speed targets and preserve jump velocity. Options feel/saving and live secondary presentation await Nico. Original full<=1200sEpisode1 and larger-population performance remain unverified. Only Nico grants player accepted.

Evidence `_work/speed-secondary-lamps/receipt.json`, `torch-before.png`, `torch-after.png`, `_work/torch-before.log`, `_work/torch-after.log`. Normal game launched with owned wrapper81828 (verify live process before later operation), plain --path godot, fresh-build FPS_WORLD, `_work/normal-play-dec072.log/.err`. No prior Godot instance remained. Nico is already interacting; leave controls/game alone. Boot details appended below.

---

## DEC-072 — speed options, source torch transparency, secondary recovery, first staff

**Owner request:** everyone moves20–30% faster, adjustable5% steps; entrance lights still yellow squares; many RMB attacks fail; first boss should drop a staff. Standing instruction: boot for manual play, no route bot.

**Implemented:** Options “Everyone's speed” minus/plus,0–50% in5% steps, default+25%. Player baseline9→11.25yd/s and enemy combat, dash, source patrol and formation speed scale together. Horizontal StopSpeed/AirWishCap scale; jump, gravity, projectiles, attack cadence/tells unchanged. Saves movement/boostPercent in existing fps-options.cfg; updates immediately. Fixtures remain baseline0 unless explicitly exercising boost. No profile deletion.

**Secondary fixes:** all9 base/named Charge secondary rows use click-to-charge automatic release at authored delays (previous short clicks silently cancelled on six named guns/bows plus the family base). Beam remains held. RMB has priority over primary while held/charging, preserving power for the super; no recovery click queue. Action icon shows LOW/red cost when short, with lightning checking1Mana rather than a full second's cost. Fixed actual beam debt bug: failed empty ticks formerly accumulated drain forever, potentially blocking later refills. Failed ticks now leave fractional consumption unchanged. Charge/cooldown/ammo costs retain authored values.

**First boss:** RunState moves the first staff in its seeded permutation to index0; Gerstahn always drops Fire or Frost Staff, chosen by seed. Remaining3upgrades preserve their relative order, no duplicate/lost weapon; item profiles remain seeded. This overrides unrestricted first-drop ENC-09, not source item identity.

**Torch root cause and rendered fix:** earlier diagnoses inspected DarkIronLight01, but the entrance uses WORLD/GENERIC/PASSIVEDOODADS/LIGHTS/TORCH.m2 (51placements). Its blend2 yellow texture cd2d56b029143af2 has alpha0–153. Godot imported this external-texture material as opaque before texture binding, dropping the source transparency. Local Borrowed/RegionPack restores wowBlendMode extras and stores metadata, VanillaWorldMaterials uses it. Also restores cutout/additive source modes consistently. No ARPG/MSUI reader or source pack edits. Before static render log says depth_draw_opaque; after says depth_draw_never with source alpha. Paired1920×1080preview captures show the background entrance torch's hard rectangle gone and cage/edges visible. Isolated render duplicate/camera inspection only, no gameplay bot. First sandbox render launch crashed before startup; elevated diagnostic succeeded, final shader/boot stderr empty. This is fixture visual verification, not player acceptance or a full-world visual audit.

**Verified for fixtures:**118core tests pass, client0warnings/errors, source gate215paths pass. Allbase/named secondaries emit ononeclick withavailableammo (held Beam tick), all3lightning profiles recover after20seconds emptyhold/refill,100seeds preserve staff-first unique drops, all11speedsteps meet direction speed targets and preserve jump velocity. Existing hold/release grammar retained and tested explicitly. Evidence `_work/speed-secondary-lamps/receipt.json`, `torch-before.png`, `torch-after.png`, `_work/torch-before.log`, `_work/torch-after.log`. Options interaction/saving, movement feel and live secondary presentation await Nico. Original full<=1200sEpisode1 and larger-population performance remain unverified. Only Nico grants player accepted.

---

## DEC-071 â€” complete opening packs, room-wide sight, red damage flash, firing audio

**Owner requests:** more/all source spawns in the starting run; enemies seeing the player across a room should approach; whole-screen red flash on damage; make bow/staff firing sounds work well. Standing instruction: boot after changes, no route bot or injected controls.

**Source result:** opening coverage requires149 hostile actors including Gerstahn. All149 now staged exactly once with roster coverage, source coordinates/display/equipment/facing and motion. Restored87 omissions:19 main hall +68 adjoining galleries/cells/patrol/pack members. Coverage takes the Detention opening source-floor footprint and adds crossing patrols plus transitive source formation members. Source export2026-09-09T02:04:41Z unchanged. `tools/audit-opening-spawns.py` validates against snapshot, not just against a hand-picked list; manifest `data/episodes/ep1-opening-coverage.json`. Evidence `_work/spawn-audit/opening-coverage.json`, restored guids in `restored.json`/`restored-opening.json` there. The latter file records initial audit assignment; final room membership is ep1.json. Northern/southern galleries have separate off-route room records, no invented ammo caches. Gerstahn remains her complete original five actors47250..47254; no other mobs were added to her reset membership. Friendly slaves/quest prisoners remain excluded from combat. This certifies the defined opening footprint and crossing packs, not legs3â€“5 or allBRD.

**Sight/pursuit:** authored detectionRange0 means no distance cutoff on unobstructed sight. Ordinary rows and three open-room bosses use0; positive explicit encounter ranges still work. Idle queries stagger over100ms, with stationary idle physics still skipped after a blocked sight result. Acquisition immediately produces chase/attack intent. Melee closes; ranged closes to the existing firing band; no wall bypass and attack tells remain. Ring is still event-spawned. Tests cover visible120yd pursuit, blocked sight and explicit constrained ranges.

**Damage flash:** replace four edge rectangles with red across the entire viewport, centre included; peak alpha0.38, linear fade0.3s; refresh rather than accumulate on repeated hits. Uses the existing actual-player-damage funnel. Reticle draws above tint. Implemented/build verified; visual acceptance is pending.

**Weapon audio:** audited all43 base/item-profile modes and every selected source variant. BowRelease1146 (.355â€“.563s), FireCast1484 (.8s), MagicCast1641 (.829s), IceCast2559 (.8s), NatureCast2561 (.66s), FrostNova3076 (1.791s), GunRelease1148 (1.498â€“1.939s). Immediate player firing playback already applies to all modes. Lightning now uses one dedicated voice while paid beam ticks continue; no new stacked audio on each0.3s visual pulse. Sound ends within100ms after release/out-of-mana/switch/pause. `_work/spawn-audit/weapon-sounds.json`; listening/quality still Nico's review. No claim of a heard test for unearned weapons.

**Verified for fixtures:**113 core tests pass, zero build warnings/errors, source gate213paths pass;149/149 opening completeness (no missing/duplicates/missing roster). Two initial regression failures caught adjoining packs being incorrectly assigned to Gerstahn's metadata; fixed by separate gallery rooms, preserving original chamber/reset semantics. Per-room budget recalculated:75 available-weapon cases,23 finite-only shortfalls; no extra supplies added. Unlimited basic gun remains fallback; no new route-time guarantee.

**Normal play boot:** wrapper37956 (verify live process before later operation), plain --path godot, fresh-build FPS_WORLD, `_work/normal-play-dec071.log/.err`. No prior game was still running at launch. Startup2236ms, seed639245242190847230,23rooms/162ordinary staged enemies/7doors/70pickups/26active,vsync enabled. Logs show Nico entered and fired; no bot/input injection. Leave this game alone for Nico. Detailed receipt `_work/spawn-audit/20260909-041912/receipt.json`. Original <=1200s full episode and performance under this larger population remain unverified; only Nico grants player accepted. Known lamp issue remains open unless independently resolved.

---


## DEC-070 â€” enemy silhouettes, quieter CC0 action layer, normal play

Owner feedback: reduce the common sphere attacks, add several copyright-free fast FPS tracks beneath BRD audio, and launch again. General enthusiasm is recorded, but no milestone/player-acceptance blanket is inferred.

**Implemented:** Wardens retain Shield Bash charge and now display their actual Hooked Net 14030 missile (effect618, `Spells\Web_Missile.m2`) without an orb overlay. Torturers fire three narrow ARPG shadow darts (16 yd/s) and a separate 80-degree, 18 yd shadow ground sweep (11 yd/s, one-second tell, 20 damage; jump/sidestep). Gerstahn Mana Burn fan uses narrow blue bolts while her slow explosive purple orb remains. Guardsman ground arcs, hound rush/bites, fireguard rockets/lobs and other source creatures remain. No ordinary roster row carries an orb accent. Source spells, HP, starter damage and fire rate unchanged. Ground tells now face the actual wave direction. New narrow bolt uses the locally borrowed ARPG tapered trail; actual projectile physics owns its lifetime.

**Music:** three CC0 tracks: Heavy Battle 2 (MintoDog), Megasong (Emma_MA), The Hunt (Sudocolon). Independent Action music volume/off; default18%, base-12dB, nominally8dB below BRD. Three-second fades, shuffled full playlist/no immediate repeats, pause with menus, stop at tally. Original BRD music remains. Manifest hashes and optional downloader keep audio ignored; no game network. Details/licences: [ACTION-MUSIC.md](ACTION-MUSIC.md). All files verified and preloaded/decoded on normal boot:83.03/224.26/173.59seconds. Listening/transition/mix acceptance pending.

**Verified for fixtures:**111 core tests pass, client builds zero warnings/errors. Pack audit confirms source net model. Downloader verifies all three cached hashes. Normal boot logs Quadro RTX4000, vsync Enabled, source music2539, all three decoded tracks, load2237ms, seed639245228719940264,21rooms/75enemies/70pickups/26active. No boot stderr. Evidence: `_work/enemy-music-feedback/20260909-035617/receipt.json`.

**Manual game launched:** wrapper37268 (verify current process before later action), `_work/normal-play-dec070.log/.err`, fresh-build FPS_WORLD, plain --path godot; no QA/bot/injected controls. Audio preference directory initialized for saving volume. Do not interrupt or drive Nico's game. No new route time or player acceptance. Original full <=1200 s run remains unfinished; lamp issue and earlier open items remain unless independently resolved.

---

## DEC-069 manual boot

Normal play launched through owned wrapper PID 76068 (verify current process before any later operation), logs `_work/normal-play-dec069.log/.err`, fresh-build FPS_WORLD, plain --path godot. No bot or injected gameplay. The transient m0 diagnostic observed earlier was not launched or operated in this task and exited before normal boot. Source audit now passes 207 paths. Player audio/weapon feel acceptance remains pending.

---

# Latest changes â€” DEC-069 gun audio/presentation

## DEC-069 â€” immediate trigger audio and physical gun presentation

**Diagnosis:** authored gun primary/secondary used hunter Scatter Shot 19503/Aimed Shot 20904 presentation. The 19503 kit's travel effect365 is the same fireball model as spell133. Pellet damage was instant, but the first three pellet rays each displayed that travel model and delayed impact sound until arrival. The kit has no cast sound. Moreover WeaponRig.PresentCast returned when HasVisual(cast) was false, discarding valid sound-only casts. Spell3018 has physical/no travel effects but binds **BowRelease1146**, so merely changing the spell would still give the wrong firing sound.

**Implemented:** every base/named fire mode has explicit FireSoundKitId, played once per shot (or beam presentation pulse) from a bounded eight-player listener-relative Combat pool. All selected sound variants preload during boot. Guns bind SoundEntries **1148 GunRelease**, bows **1146 BowRelease**, staves their inspected source cast sound. Cast visuals are silent to avoid duplicate firing sounds and no longer gate audio. Hitscan without a travel visual presents the actual hit immediately; no phantom travel timer, no impact on a miss, one impact sound per pellet blast. All gun modes now use physical kit3018; their charged slugs retain their existing gameplay but have no magical missile art. Starter spread 8â†’3 degrees / secondary10â†’5, damage30/60 and cadence unchanged. Its medium-range usability still needs manual assessment.

Named profiles are deliberately authored adaptations. A seed chooses a source item and its fixed profile; it never rolls arbitrary spells. Guns share family primaries and have penetration/heavy-slug/wide-blast alternates. Current mapping: [WEAPON-PROFILES.md](WEAPON-PROFILES.md). This explains design choices, not vanilla item powers.

**Verified for core/source/pack fixtures:** 111 core tests pass. Client/compiler builds zero warnings/errors. Source SoundEntries read from own MPQs into ignored `_work/soundentries-audit.dbc`; GunFire01/02/03 durations1.588/1.498/1.939 s and BowRelease variants0.433/0.355/0.563 s decode. Refreshed UI/audio pack1806assets, zero required missing,674source sound kits. Static pack audit confirms all43base/profile modes bind baked sound kits. `_work/weapon-audio-build.log`; `_work/weapon-audio/20260909-033429/receipt.json`. These are not heard-in-play timing/feel acceptance. No bot or input injection.

**Open:** lamp still rectangular in DEC-068 owner capture; do not call it fixed. Full episode clear, timing and player acceptance remain outstanding.

Normal-play boot follows this update; see the newest log note for its process.

---

# Latest state â€” DEC-068 HUD resize fix, manual play

## DEC-068 â€” responsive HUD, normal play boot

Owner screenshot shows portrait/attacks stranded above the bottom and attacks left of center after maximizing. Code confirms StatusBar laid out its children only in _Ready, while ViewModel already handled viewport SizeChanged. The HUD is a sibling of ViewModel on the canvas; it was not parented to recoil. Added viewport SizeChanged handling: scale the three regions consistently, place portrait at bottom-left and attack root at horizontal center with a fixed scaled bottom margin. Mode cells rebuilt after weapon switching use the original layout height, avoiding double scaling. Top-left arsenal scales with the same factor.

**Implemented/build verified:** client zero warnings/errors; core unchanged since 111-test pass. Normal play reopened, `_work/normal-play-dec068.log/.err`, no QA/bot flags, fresh-build FPS_WORLD. Startup logs emit viewport/portrait/attack coordinates on each resize. No injected gameplay or automated resize was performed. Player resize/recoil visual acceptance remains pending.

**Lamp still open:** Nico's new screenshot shows a rectangular yellow lamp after DEC-067. Do not claim its visual issue fixed; highlight-only emission was insufficient. Source model and texture were verified identical across builds, but presentation still needs investigation. Unlimited green starter and owned-ammo rules remain. Full Episode 1 is still unfinished.

---

# Current handoff â€” DEC-067 normal play open

Nico asked for the lamps to be fixed, an unlimited green starting blunderbuss, and no ammo before the relevant weapon is earned. **Normal play is open**, owned wrapper 56232, logs `_work/normal-play-dec067.log/.err`, fresh-build FPS_WORLD. No bot/QA flags. User controls belong to Nico; do not restart automated gameplay. Old processes were already gone. Final log-only nullability rebuild did not change running gameplay.

- Starter is **Percussion Shotgun 15323** (green, ilvl 50, required 45), `starter-blunderbuss`, slot 1, ammo None / HUD SHOTS infinity. Six 5-damage pellets at 1.4/s, tight 8-degree spread; RMB autocharges 0.35 s, twelve pellets, four-second recovery. The wand is removed from gameplay; four seeded boss upgrades remain, including finite stronger blunderbuss.
- Ordinary mobs remain 20â€“40 HP: 1â€“2 full starter blasts, depending on pellets landed. Earlier wand-based hit/time targets are historical. No new route timing.
- Ammo floor nodes stay invisible/non-monitoring until a held finite weapon uses their kind; enemy ammo drops are suppressed otherwise. Checkpoint rollback relocks ammo. The infinite starter never unlocks Shots. **70 authored pickups, 26 active on a fresh run, 44 dormant ammo**. Core enforces collection eligibility too.
- Lamp source GLB/texture are identical to the earlier bake. The old glow fix multiplied the whole unlit face by 3. New shader preserves source albedo/casing and adds emission only to bright texels (luminance 0.7â€“0.95, boost 0.8). Boot has no shader errors. **Visual success is pending Nico's review**, not claimed accepted.
- Core **111 pass**, client zero warnings/errors. Model pack 78 assets and UI/audio 1794 assets, zero required missing, refreshed under `_work/fresh-build`. `_work/starter-feedback/20260909-032131/receipt.json`. Source audit 206 paths passes. LAW/SPEC/DECISIONS/CURRENT-TASK/VERIFICATION current.

Original full <=1200 s four-boss episode remains unfinished; prior pending items/evidence below are historical unless explicitly retained. Do not run the bot without renewed authorization. Next take Nico's manual feedback, including the lamp appearance. A genuine fresh-output build and a complete route must be reverified after content/tuning changes when authorized.

---

## DEC-066 manual boot authorized and launched

Nico explicitly requested booting after changes so he can test. No prior Godot instance was running. Launched the latest normal-play client, owned wrapper PID 40188, plain --path godot, no QA/bot flags, fresh-build FPS_WORLD. Logs: `_work/normal-play-dec066.log/.err`. Startup confirms Quadro RTX 4000, vsync Enabled (play), source world and presentation packs. The previous statements that the current game still has the old build are now historical. Leave controls to Nico; no bot authorization was granted. Player acceptance remains pending.

---

# Latest handoff â€” DEC-066 built; player run untouched

Nico's latest feedback: room aggro too passive, RMB apparently dead, excessive ammo/drops, basic wand too colorful. **Changes are built but the current game has not been restarted.** Do not stop or drive the player's game. No bot/QA restart without renewed authorization (DEC-065). Normal-play logs remain `_work/normal-play.log/.err`; wrapper 28892 was started earlier, verify current process before any later operation.

- 40 yd sight range for ordinary roster and Gerstahn/Roccor/Grebmar; world LOS still required. Ring retains event start.
- Wand RMB click starts an automatic 0.8 s charge and fires once; four-second cooldown, no repeat while held, no cooldown queue, switch cancels. Raw short clicks latch across physics ticks; HUD shows pending charge after release. Other charged weapons still use hold/release.
- Floor pickups 225â†’70; roster drop entries 24â†’8. Melee/hounds no refill; ranged suppliers and heavies small caches. Per-kind corridor cache small, boss/secret cache large. Weapon pickup ammo/caps unchanged. Budget tool no longer creates caches; 20/73 conservative finite-only deficits intentionally require reserves, another weapon or wand. This is planning, not a complete route receipt.
- Basic wand kit unchanged, source visual scale 0.3 and impact lifetime 0.22 s; much lower light/recoil. No fresh capture or application verification.
- Core **110 pass**, client **zero warnings/errors**, source audit **206 paths pass**. `_work/feedback-qa/20260909-030625/receipt.json`. LAW/SPEC/DECISIONS/CURRENT-TASK/VERIFICATION updated. Only Nico grants player acceptance.

Next: let Nico restart when ready and review the changes in manual play. Do not pretend the currently loaded game has these changes. Full <=1200 s four-boss episode clear still unverified; earlier outstanding work remains below. Prior pickup counts/builds are historical.

---

# Current handoff â€” normal play belongs to Nico (DEC-065)

**Stop automated gameplay. Nico explicitly asked to play; do not restart the bot without renewed authorization.** The prior bot wrapper 74900 / engine 75688 were stopped. Normal interactive Godot is open through owned wrapper PID 28892, plain `--path godot`, no QA flags. Logs: `_work/normal-play.log` and `.err`. Fresh packs selected through process-local FPS_WORLD=`_work/fresh-build/world/brd/world.json`. Main menu: Enter Blackrock Depths; WASD/mouse, Escape pause. Preserve the player's process and profiles. Do not launch MSUIClient.

Latest change: nearby floor icon pickups occupy separate stable billboard slots, ordered key/weapon/health/armor/ammo then id; shared bob prevents interpenetration. Physical pickup positions and touch collection remain. Build passes with zero warnings/errors; normal boot confirms vsync Enabled (play), all packs, 21 rooms, 75 enemies, 7 doors, 225 pickups. Visual/play acceptance awaits Nico. See CURRENT-TASK for the latest owner request.

## Current verified evidence

- Source movement: `_work/movement-qa/20260909-024038/source-movement.json`, 16/16 movers, every patroller visits at least three corners in 35 s. Cached path corners now use horizontal arrival separately from navmesh height; this fixes stalled patrols.
- Full arena workload: `_work/performance-qa/20260909-023411/frames.json`, 2560x1440, 9 actors, at least 61 source projectiles, ordinary scheduling. Median 4.103 ms / p99 7.147 ms; ENG-03 fixture passes. Four >16 ms hitches remain (ENG-04). Entrance baseline was 78.31 ms median, reduced to 4.409 ms. Source occlusion, path reuse and hidden animation suppression are implemented. Play keeps vsync.
- Fresh output: `_work/fresh-build/compile-receipt.json` all stages succeeded. 106 core tests pass. Presentation `_work/presentation-qa/20260909-024121/` passes jump/lava/music/voices/cooldown and 1729 sound decodes. Interactions `_work/interactions-qa/20260909-024153/` passes two switches and three secrets with injected positioning; walked access unverified.
- Latest interrupted episode `_work/episode-qa/20260909-024250/`: Gerstahn 147.4 s cumulative including one death; killing duel 16.1 s / 40 normal wand hits and all three spells cast. Bot reached Roccor approach then did not acquire his moving patrol. Owner stopped automated gameplay. No complete entrance-to-Ring-exit receipt exists.

## Unfinished original objective (resume only consistent with owner steering)

Episode 1 is not finished or player accepted. Still need uninterrupted <=1200 s four-boss/exit result, current per-leg evidence, all weapon-drop room clearability beyond budget calculations, walked secret access, source kennel gate audit, remaining hitches/lighting review and physical fresh-PC acceptance. Source formation leader promotion and dead standing-add restoration on arena reset need review. Do not add isolated leg times and call them a full clear. Movement captures have a camera timing issue; use their trace only. Every milestone remains implemented / verified for fixtures / player accepted as separately recorded in VERIFICATION; only Nico grants the last.

The following headers are historical and their running-process/next-step claims are superseded by this header.

---

# Immediate priority â€” DEC-064 lag fix (2026-09-09 02:29Z)

Owner reports severe lag. It was CPU-bound: repeated NPC path invalidation and hidden rendering/animation. Path caching + source-opaque WMO occlusion + invisible-animation suppression + stationary-body sweep skipping reduce entrance median78.31ms to4.409ms (1920x1080); see VERIFICATION for exact receipts. Full1440pstress now running `_work/performance-run1.log/.err`, owned wrapper76572. No other intended game instance. Do not launch MSUIClient. Next inspect performance receipt, run movement fixture again (45898 patrol previously stuck after3.8yd; NPC stair-step now implemented), presentation/cooldown/interactions, full route <=1200s, fresh output build. Core106pass/client0warnings.

DEC-063 source motion now wired for ordinary NPCs, closets and bosses; normal mobs20â€“40HP,wand10damage2.5/s,ordinary incoming18â€“30/heavy35â€“45. Snapshot refreshed02:04:41Zread-only. All changes in law/spec/decisions. Earlier session4 header below is historical; run3/run4stopped and no full clear yet. 225pickups remain from conservative old budgets; new73budgets0deficits are planning only. `--profile-qa` diagnostic, `--movement-qa` source NPC motion, `--performance-qa` fullarena, `--presentation-qa`, `--interactions-qa`. New compile-data.ps1, check-source.py, docs/BUILD.md and SOUND-LEDGER.md still require clean-output execution.

---

# Active session 4 â€” owner corrections and Episode 1 continuation

**Read this update first. Episode 1 is not finished or player accepted.** The current full route rerun is `_work/episode-source-run3.log` / `.err`, seed 7, launched with `--episode-qa`; wrapper PID69024 belongs to this session. Only stop owned processes. Latest owner feedback: firing is too fast/feels OP. **DEC-062 wand primary5â†’2.5/s**, damage10/first boss400HP unchanged; four-second alternate cooldown retained. Run1 had a240s approach timeout from stale bot path after combat; periodic repathing fixes it. Run2 was stopped for the owner's cadence change. Neither is a completed full clear. Continue the source-placement correction and original M4â†’M8 task, incorporating all corrections in [CURRENT-TASK.md](CURRENT-TASK.md).

## Current build and immediate facts

- Core **104 tests pass**; Godot client builds. Build MVID `aaf80fab-0b29-4b7a-a4d2-d0fc79fe940d`. Two existing warnings: BossBar.Hide hides CanvasItem.Hide; nullable Ring door. Exit RID cleanup remains open.
- Gerstahn **400 HP / 40 normal wand hits**; caster holds 8â€“13 yd, source spell fan, slow explosive orb, expanding jumpable ground wave; no forced shield wait. Warden net plus telegraphed locked-direction charge, Torturer fan/orb, Guardsman ground arc. New actual-cast and landed-hit counters require the current route receipt.
- **DEC-061:** deleted Gerstahn's fabricated Ring portcullis and her phase-closet staging. All four chamber ordinary spawns are standing from the start at source coordinates. Source display selection and facing are now preserved instead of discarding facing/choosing a roster alternative. Source group fixture passes: `_work/chamber-qa/20260909-014524/source-placement.json`, all five guids 47250â€“47254, zero Gerstahn doors, equipment present. Frozen normal staging/camera capture, not a live clear. `source-chamber.png` sent to Nico. The second `open-approach.png` camera partly clips a foreground object; do not use it as a polished capture.
- Four additional copied Ring gates removed from Roccor/Grebmar after that fixture; source Ring gates retained. Open chambers now have explicit `checkpointAt` approaches. Grebmar's timed hound releases are still authored FPS behavior; they are not source fence placements. Audit/finish this distinction before declaring M6 source fidelity.
- Gerstahn staff owner override: source BRD item 11932, original NPC equip dagger10617 retained in export. Source equipment baked and attached to animated sockets for all NPCs (DEC-059). No sibling edits.
- **DEC-060:** HUD weapon name raised above eagle caps; top arsenal crops plain grey source stone, no upper trim/curved edge. Verified visually in chamber capture. Wand RMB charge has four-second recovery and countdown; primary remains usable; cooldown survives switching and cannot precharge (core test). Live cooldown capture remains pending.
- Fifteen named item candidates now have fixed authored alternate fire profiles selected with the seeded item. Five primaries unchanged for budget/TTK stability. Wand alternatives volley/fire-orb/piercing-lance; white-orb and lightning staff supers retained. No randomized stats. Application profiles and capture require the presentation fixture.
- Read-only snapshot refreshed `2026-09-09T01:21:45Z`, source `mangos`, 1103 creature rows / 476 gameobjects; provenance carries SQL and hashes. Lock.dbc inspected into `_work/audit-lock.dbc`: lock699 accepts item11140 Prison Cell Key; lock680 accepts item11000 Shadowforge Key. No fabricated chamber gate uses either key.

## Milestones and next checks

- M4 old isolated two-switch/two-secret receipt remains historical. Now three secrets and numeric per-room primary ammo columns; third secret is not walked/verified. InteractionQa must exclude the gated Ring exit from its isolated switch cases. Source placement correction invalidates old Gerstahn gate/closet acceptance.
- M5 prior 373 s entranceâ†’Roccor receipt predates tuning; later patrol run existed. Source MLIQ lava implemented (11680 quads), prior presentation fixture measured 30 damage/60 ticks but music failed before WMO-area fix. Current audio does play BRD kit2539.
- M6 isolated `--m6-qa --from-room=kennels-mouth`, `_work/m6-qa/20260909-001912/route.json`: **105.2 s, one death** (prior gates). Source own hounds, JSON, wave logic implemented. Capture sent.
- M7 isolated `_work/episode-qa/20260909-004935/route.json`: **108.3 s, no deaths**, Gorosh duel49 s, exit106.3 s; source eight summoned mobs and six-champion table, gates, exit switch and tally implemented. Capture sent. No full episode clear yet. Old interrupted full run is not a result.
- M8 source glue menus/options/end tally, race/sex voice selection, BRD music, source NPC voices/blood, staff supers implemented. `--presentation-qa` now checks active BRD music, sixteen voice selections, staff supers, ground hit/jump, lava30/s, decoding; run it again for current evidence and cooldown capture. Performance/loading prewarm and fresh-PC build remain outstanding.
- First-fight isolated old run `_work/m4-qa/20260909-012637/route.json`: one approach death, killing duel9.9 s at400HP; predates restored standing group and new actual-cast counters, not current acceptance.

Do not launch MSUIClient without Nico's say-so. Do not edit SuperUI-ARPG as a side effect. Keep all evidence marked implemented / verified for fixtures / player accepted (only Nico grants the last). Continue full route â‰¤1200s including deaths, then M8; never sum isolated leg times and call it a full clear.

---

# Handoff â€” 2026-09-08 (end of session 3)

Read this first in a new session, then [AGENTS.md](../AGENTS.md), [FPS-LAW.md](../FPS-LAW.md), [SPEC.md](../SPEC.md), [DECISIONS.md](../DECISIONS.md) and [VERIFICATION.md](VERIFICATION.md). Nico's standing instruction for this project: **"don't stop, go the full way"** through the SPEC milestones, keeping the evidence policy (implemented / verified for fixtures / player accepted) honest.

## What session 3 did (Nico's second round of notes, all recorded as DEC-041..047)

| Note | What changed | Where |
|---|---|---|
| "The enemies need to be the same spawns we have in the MMO world" | `ep1.json` legs 1â€“2 hold the 55 hostile map-230 spawns along the route, each as its own creature (row derived from the guid's entry; the validator rejects a stand-in); the Detention Block's cell block is staged off-route; Anvilrage Overseer 8889 joined the roster (display 8754 re-baked, 41 displays). ENEMY-03's ratio and ENC-06's count are reports now. | DEC-042; `Episode.ResolveRow/Composition`, `EpisodeStage`, `roster.json`, `data/build/creatures.json` |
| "The first boss is too hard; 20 mins max to the Ring of Law" | Gerstahn 3,000 â†’ 2,000 health, fan 10 every 6 s, orb 10/6/6 every 7 s, scream 8 every 12 s, melee 12; closets are her chamber's own Warden and hounds; ENC-06 target â‰¤ 20 min. | DEC-043; `gerstahn.json`, FPS-LAW ENC-06, SPEC Â§4/Â§7.1 |
| (from run 4) a death inside the arena left the player outside the locked gate | `EncounterRunner.Reset`, `Enemy.ResetToSpawn` resets a boss, `FpsGame.ResetArenas` takes the closets back and reopens the gate (it re-locks on re-entry); respawn is at **100 health** (Doom); a locked gate that finds the player outside reopens (safety net in `LockArenas`). | DEC-041; ENC-08 |
| "Health and mana should be the portrait, big bottom left; weapons at the top left, empty until found; the bottom shows the 1â€“3 attacks on left/right/middle click; Magic power / shots / arrows / mana" | `StatusBar` rewritten as three regions (arsenal top-left with `UI-Quickslot` empties, portrait block bottom-left, attacks bottom-centre with LMB/RMB/MMB labels, costs, pressed faces, charge fill). Captures sent. | DEC-046; HUD-01/02, WEAP-08 |
| "The spells are half clipping when we shoot" | The kit's cast phase plays on the view model at the weapon's business end (`WeaponRig.CastPresenter` â†’ `ViewModel.PresentCast`); the hitscan tracer drops the missile's ribbon; **every travel visual is turned +X â†’ forward** (MSUIClient `SpellMissileLaw`: authored +X is the flight axis; the Arcane Missile streak card lay sideways as a sheet through the floor). | DEC-044; WEAP-05, PRES-05 |
| "Lamps render weird, square yellow instead of light" | Diagnosed with the new `--doodad-qa=<asset>` fixture: the Dark Iron wall light is right up close (unlit crystal in an iron cage, per both M2 readers); at distance the unlit panel mip-averages to a flat quad. Unlit M2 batches now write above white (`emissive_boost` 2.0) and the environment glow blooms them (threshold 1.0, fine levels on): verified in `_work/m0-qa/20260908-223904/entrance.png` (a soft halo, no hard edge) and the close-up; captures sent. The cage is still dark because doodads miss the WMO interior ambient (PRES-02, open). | DEC-047; PRES-06 |
| "Screen is tearing a bit" | Play forces vsync Enabled and prints it; fixtures stay Disabled; `--vsync=off|on|adaptive|mailbox`. Not verifiable by the agent. | DEC-045 |

## Where things stand

| Milestone | State | Evidence |
|---|---|---|
| M0 Stand in BRD | done except portal culling, lava, MSUIClient landmark comparison, doodad interior ambient (PRES-02) | `_work/m0-qa/<run>/`; VERIFICATION Â§M0 |
| M1 Feel | done for fixtures | `_work/m1-qa/`, `_work/m1-shoot-qa/`; VERIFICATION Â§M1 |
| M2 Arsenal | done for fixtures; HUD v2 (DEC-046) and the view-model cast (DEC-044) captured | `_work/m2-qa/20260908-221255/`, `_work/viewmodel-qa/20260908-222535/`; VERIFICATION Â§M2 |
| M3 Bestiary | done for fixtures; 18 roster rows | `_work/m3-qa/`, `_work/nav-qa/`, `_work/infight-qa/`; VERIFICATION Â§M3 |
| M4 Gerstahn | **verified for fixtures** (run 7): the walk to the gate on the MMO's spawns (five rooms, 0 deaths, 133 s), the door death test at full health, the encounter reset on deaths inside, the gate lock/unlock, p1/p2/p3 with closets, **her death in 54 s** with the bow and the Prison Cell Key dropped and collected, `LEVEL-01.pass`. Left: switch doors, secrets, ammo budget, real play | `_work/m4-qa/20260908-223927/` (run 7; `gerstahn-dead.png`), `20260908-221320/` (run 5), `20260908-222558/` (run 6); VERIFICATION Â§M4 |
| M5â€“M8 | **not started â€” this is the bulk of the remaining work**: legs 3â€“5, three bosses, lava, the arena event, the shell | â€” |

Core: `dotnet test tests/Fps.Core.Tests` â†’ 87 passed. Client builds.

## Build and run (all verified on this PC)

```powershell
# world pack (once; ~5 s)
dotnet run --project src/Fps.PackBuilder -c Release -- global-wmo --client-data $ClientData --output _work/world/brd --map BlackrockDepths --force --spawn 456.929,34.0923,-68.0896,4.71239 --spawn-source "areatrigger_teleport 1466"
# navmesh (once per world bake; ~5 s; DEC-036/039) â€” after the client is built
<godot> --path godot -- --bake-navmesh
# presentation packs
dotnet run --project src/Fps.PackBuilder -c Release -- ui          --client-data <Data> --output _work/packs/fps-ui --force
dotnet run --project src/Fps.PackBuilder -c Release -- items       --client-data <Data> --output _work/packs/fps-items --force
dotnet run --project src/Fps.PackBuilder -c Release -- gameobjects --client-data <Data> --output _work/packs/fps-gameobjects --force
dotnet ..\SuperUI-ARPG\src\Arpg.PackBuilder\bin\Release\net9.0\Arpg.PackBuilder.dll vanilla-presentation --kind spells --client-data <Data> --recipes data/build --output _work/packs/fps-spell-visuals --force
dotnet ..\SuperUI-ARPG\src\Arpg.PackBuilder\bin\Release\net9.0\Arpg.PackBuilder.dll vanilla-creatures --client-data <Data> --output _work/packs/brd-creatures --pack-id brd-creatures --displays <comma list = data/build/creatures.json displayIds> --force
# client
dotnet build godot/Fps.Client.csproj
..\SuperUI-ARPG\_work\tools\godot-4.6.3\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64_console.exe --path godot -- --m4-qa --seed=7
```

Flags: `--m0-qa`, `--m1-qa`, `--m1-shoot-qa`, `--m2-qa`, `--viewmodel-qa` (add `--resolution 2560x1080` before `--` for 21:9), `--death-qa`, `--m3-qa`, `--nav-qa`, `--infight-qa`, `--m4-qa` (the route bot), `--route-probe` (paths, doors, spawns, heightmaps for authoring), `--bake-navmesh`, `--creature-qa=<displayId>` (four turn variants side by side), `--item-qa=<gearId>`, `--doodad-qa=<asset substring>` (a placed doodad up close with its material parameters printed), `--seed=<n>`, `--vsync=off|on|adaptive|mailbox`, `--debug` (F3 debug text; F1 fly camera; F12 screenshot). Fixtures write `_work/<name>/<utc>/` and quit (DEC-027). The plain game (no flag) stages Episode 1 (`data/episodes/ep1.json`): 53 enemies (7 rooms, one off-route), the gate, Gerstahn. All packs live under `_work/` (ignored). The vmangos snapshot: `python tools/brd-snapshot/export.py` (ssh, read-only; DEC-019/024). The vmangos scripts are readable over ssh at `~/vmangos/src/scripts/eastern_kingdoms/burning_steppes/blackrock_depths/` (read-only `cat`).

## Open (fix these first)

1. **Gerstahn's death is recorded (run 7)** â€” but read the run before trusting the difficulty: the bot died 7 times inside before the 54 s kill (fan bolts and the closet Warden's dash at close range), and its kiting band walked it back out through the gate mouth several times per attempt (the ENC-03 safety net reopened the gate each time: "the player is outside the locked gate; reopened"). Two follow-ups: teach the bot to kite *away from the gate* (pick the retreat direction that increases its distance to the gate), and let Nico's play decide whether DEC-043 needs another pass (candidates: fan 3 â†’ 2 bolts, or p3 without the 1.2Ã— cadence). The stale Godot console wrappers survive their engines; kill them before a build.
2. **Lamp halo â€” resolved for fixtures** (DEC-047): the first glow attempt (boost 0.9, coarse levels) saturated the panel without a halo; boost 2.0 with glow levels 1â€“3 and 5 on gives the soft light seen in `_work/m0-qa/20260908-223904/entrance.png`. If Nico wants more light on the walls around a lamp, the source-true next step is the M2's own light records (the static bake drops them) as small `OmniLight3D`s.
3. `--m0-qa` and the plain game stage the episode now, so the M0 frame numbers include 53 enemies; note that when re-measuring ENG-03.
4. Godot reports leaked RIDs at exit under fixtures; cosmetic; M8. The first instantiation of a spell kit hitches ~100 ms (ENG-04): prepare kits on load before M8.
5. The entrance reads greener than BRD's brown rock and doodads (the lamp cages) sit in the global 0.55 ambient instead of their WMO group's interior ambient (PRES-02); compare against MSUIClient before touching the `wow_ambient/diffuse` globals (PRES-01). Launching MSUIClient needs Nico's explicit permission.
6. A Brute standing on the player deals heavy melee damage in the stand-still fixture (97â€“131 per kill); tune once Nico plays.
7. Nico has not yet confirmed the vsync fix by eye (DEC-045) or the HUD/lamp captures; every DEC-041..047 row is provisional until he reads it.
8. The cast phase on the view model (`ViewModel.PresentCast`, scale 0.3 at the 60Â° second camera) reads a little large in `_work/viewmodel-qa/20260908-223912/wand-fire-1920x1080.png` (the Arcane Missiles sparkles); try 0.2 once Nico has seen it in play.

## The goal, restated (Nico, end of session 3)

Episode 1 is **the whole run from the entrance to the Ring of Law arena â€” four bosses â€” in 20 minutes or less** (ENC-06, DEC-043). Only leg 1â€“2 exists. Budget from the measurements so far: the route bot reaches Gerstahn's gate in 133 s and kills her in 54 s, so legs 1â€“2 cost ~3â€“4 minutes; that leaves ~16â€“17 minutes for the lava cavern (Roccor), the kennels (Grebmar) and the Ring of Law, about 5 minutes a leg with 45â€“90 s fights. Measure every new leg with the route bot and keep the running total in VERIFICATION; the full-episode bot clear at M7 is the number Nico wants.

## Next steps, in order

1. Finish M4's evidence (open item 1), fill the boss block in VERIFICATION Â§M4, send Nico `gerstahn-dead.png` (he has the gate-locked and p2 captures and the new HUD). Then M4's remaining gates: a switch door (ENC-04 wants two in the episode; `Door.Opens == "switch"` exists, no switch gameobject is wired yet â€” the Dark Keeper Portrait 164819 and the Shadowforge Lock 161460/161461 are the real buttons; MSUIClient `GameObjectAnimationLaw` states 0/1/2), secrets (ENC-05: reachable BRD spaces off the route with ammo/overheal; the Supply Room behind door 170561 near the first guard post is a natural first one, and the off-route cell block is already staged), the per-room ammo budget column.
2. **M5 Roccor** on the MMO's spawns (DEC-042): leg 3 rooms from the probe's `entranceâ†’roccor`/`gerstahnâ†’roccor` `spawnsWithin12yd` (Footmen 90705/91039/90870, hounds 45896â€“45898, Fireguard 90911, Guardsmen 45908/90869, Footmen 47823/90865 â€¦) â€” every entry on the leg needs a roster row (Footman and Fireguard exist; check Blazing Fireguard 8910 and Fireguard Destroyer 8911 displays are baked); `roccor.json` from EventAI (Ground Tremor 6524 every 9â€“14 s, initial 0â€“15 s; spell list Flame Shock 13729 / Earth Shock 13728; 48-point patrol in `movement.json` by guid 47899 â€” he patrols before waking); Ground Tremor as a ground-only Burst you jump over needs a `groundOnly` field on `EnemyAttack` (extend the Â§4 Burst note first, DEF-05); lava: the ARPG's `tools/MenuAssets/LiquidArtwork.cs` shows the MLIQ path (`WmoLiquid` per group, `BasicType` 2 = lava, `XTextures\lava\lava.{0}.blp` frames, `LiquidWorld` loads an `index.json`) â€” add an MLIQ stage to `GlobalWmoWorldBake` and a lava-damage volume (MOVE-07, 30/s). Keep the 20-minute total in view: legs 1â€“2 take the bot ~2.5 min to the gate.
3. **M6 Grebmar** (EventAI flees at 15 %; template Bloodlust 21049, Demoralizing Shout 13730, Pummel 15615 â€” no Shoot, so he is a Charger/Brute who calls hound waves, not SPEC Â§7.3's Gunner; kennel hounds 46269â€“46298), **M7 Ring of Law** (`npc_grimstone` in `blackrock_depths.cpp`: six fodder from 608.96,âˆ’235.32,âˆ’53.9 walking to 596.3,âˆ’188.7,âˆ’54.1, then one of six champions from 644.3,âˆ’176.0,âˆ’53.7; gates 161522â€“161525; yells 5441â€“5443 in `texts.json`), **M8 shell**.
4. Pending from M0: WMO portal culling (PRES-03), lava (PRES-01, with M5), doodad interior ambient (PRES-02), the MSUIClient landmark comparison (needs Nico's go-ahead).

## Lessons that cost time (don't relearn them)

- Put Python patch scripts in files (Write tool) and run them; inline Bash heredocs with quotes or backslashes fail to parse in this harness (reconfirmed: a `'\n'` inside a heredoc killed the shell).
- **Godot's stdout is buffered in a redirected log**: a running fixture's log lags by minutes; wait for the task notification, do not poll. A build fails while any Godot instance is alive; the console wrapper sometimes survives its engine â€” `tasklist | grep -i godot` then `taskkill //PID <pid> //F`.
- **Doodad materials**: `--doodad-qa` first. The bake renames materials to `tex:<hash>` (the blend key is gone from the name) but keeps `wowBlendMode` in the GLB extras and `KHR_materials_unlit`; the runtime's `PackGltf.ImportScene` already parses extras for one case and can read more. Both the ARPG's and MSUIClient's readers read batch flags identically.
- **Missiles fly along +X** (MSUIClient `SpellMissileLaw`); every travel visual under a âˆ’Z-looking mover needs `WeaponRig.OrientMissile`.
- **The route bot is a stand-in for a player**, and every failure so far was a missing player habit (aim at the hound, do not shoot the boss through the gate, kill adds first, keep moving after a tell, give up on an unhittable target, kite a boss, regain sight). Check the habit before tuning the encounter.
- **Navmesh** (DEC-039): recast indexes polygon vertices with 16 bits (keep vertices < 65,535: cell 0.35 for BRD); the navigation map's cell size/height must equal the mesh's; the ledge/low-height filters and a 1.9 yd agent cut corridors; detail sampling 12/2, or shared edges disagree by hundredths and the map falls into islands. The map syncs asynchronously: wait until a closest-point query lands near the body before pathing. `--route-probe` has the heightmap, corridor-width, pinch and seam scans that found all of this.
- **Baked creature GLBs face local +X**, every family (DEC-037). `--creature-qa=<id>` renders four turns; the one facing the camera is the truth.
- A boss must never wake by sound and the arena must lock only behind a player already inside; a bot that engages "any visible enemy" will shoot the boss through her gate.
- A `SubViewportContainer` under a `CanvasLayer` never pushes its size into its `SubViewport`; set both explicitly with `Stretch = false`.
- Screenshots stall the frame ~100â€“200 ms and Godot then runs several physics ticks in one iteration; capture in `_Process` two frames after the event.
- Teleporting the body in the frame step leaves its physics transform stale for one tick; restore checkpoints in `_PhysicsProcess`; new pickups ignore their first tick.
- Overheal rots 1 HP/s: count damage at the funnel (`FpsGame.PlayerDamageTaken`), never as a health delta.
- Rays from inside an enemy's capsule need `HitFromInside`. Quake's rocket: direct damage to the target, splash to the others.
- The entrance spawn is in a tunnel: fixtures that back away must stand 8 yd into the hall first.
- Godot's Euler order cannot express "cant about the model's length, then lean": compose `Basis` products (the bow).
- The eye camera must have physics interpolation off (its look is per frame) or Godot warns every frame.
- Godot's C# source generator needs node classes at top level; `Camera3D.Current = true` before `AddChild` into a `SubViewport` is ignored; the ARPG gear compiler skips ranged weapons; ranged auto-attack spells have no SpellVisual (DEC-028); a WDT's global MODF has no map-corner offset (DEC-026); nested `IN (SELECT â€¦)` on the vmangos MariaDB takes minutes.

## Owner boundaries still in force

Read-only against the world database; never deploy/restart/write the server; MSUIClient and SuperUI-ARPG are read-only references (the FPS references their projects and copies runtime scripts under `godot/scripts/Borrowed/` with source headers); no assets, packs or `_work/` in Git; only Nico grants "player accepted".

DEC-070 final audit: source tree211paths passes; final client build zero warnings/errors. Running game contains all gameplay/music changes. The only subsequent code change ensures the audio preference directory exists on future fresh boots; that directory was also created now for this run, without altering existing profiles or restarting the player's game. No new input was injected. Normal boot has no stderr; music remains menu-paused until Nico enters play.

Normal play relaunched after the audit (DEC-075): wrapper PID 83876, plain --path godot with no bot flags; `_work/normal-play-dec075.log` confirms Quadro RTX 4000, vsync Enabled, shared speed +25%, seed 639245301788854764, Fire Staff > Frost Staff > Bow > Blunderbuss, 23 rooms / 166 staged enemies, unlimited starter blunderbuss. Startup completed in 2309 ms; stderr empty. Player controls are available. This is a fresh normal-play seed, separate from the measured seed-7 fixtures.


## DEC-090 - Music verification

Run --music-qa --seed=7 with the three local MP3s installed. The fixture loads the manifest and Godot streams, samples room waypoints, advances the music clock and checks player state, crossfade overlap, brief boundary crossings, pause and backtracking. No gameplay input or player profile. PASS _work/music-qa/20261226-050936/results.json, eight tracks. Client build clean, 156 core tests passed. The three originals measured -10.8, -11.0 and -10.1 integrated LUFS respectively before per-track trims to match Frag Pulse at -14.2 LUFS. No listening or full-route acceptance claim.
