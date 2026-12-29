## DEC-110 · Opening chapters, December 29, 2026

The client built with zero warnings or errors. All 240 core tests passed. The chapter runs used Godot 4.6.3 .NET, build `e75acfd2-5217-473e-8dd6-1c2aff4be380`, seed 1, a 60 Hz fixed step and the fixture's 25% shared speed boost. Input came from the chapter bot. All profiles below were isolated in `_work/qa-profiles`. Receipt paths are relative to `_work`.

| Chapter | Previous seed 1 run | Revised seed 1 run | Receipt |
| --- | --- | --- | --- |
| Northshire | 186 s, 188 kills, 14 damage taken | 79 s, 46 kills, 61 damage taken, 0 deaths | `chapter-qa/20261229-144652` |
| Elwynn | 420 s, 191 kills, 178 damage taken | 384 s, 108 kills, 208 damage taken, 1 death | `chapter-qa/20261229-144736` |

The bot followed the suggested route and waited for the actual chapter transition. Earlier runs used nearest-first routing. Both fights and route choice affect these times. Northshire places 15 wolves, 25 mine defenders and 22 vineyard defenders, with six casters at each objective. Geomancers and Rogue Wizards both fired in the seed 1 run. The player can clear the two goals in either order. The final saves pointed to Elwynn and Westfall respectively.

- `zone-qa/20261229-144445`, `144506`, `144529`, `144539` and `144600` on build `a7ab7af5-625b-42ff-b624-f24f4e57c36d`, seed 7. All four player capsule sweeps hit the correct wall in each of five chapters. The earlier plane implementation failed both road probes.
- `flow-qa/20261229-144501` on the same build passed 30 checks using scripted clicks and keys with injected kills and objectives. The title created campaign seed `639341523016555696`. Checks included both exit roads, the early boss lock, the Abbey bow, reveal, F9 rewind, Continue, replay and film transitions. The existing Deadmines warning for display 184's missing sheathed dagger socket remains.
- `chapter-qa/20261229-144336` on build `ba65000c-4a24-49a1-bb06-3eab5d0f608b`, seed 7. Inspected the rendered arrow and Garrick fight at 1280 × 720. The run took 76 s with 45 kills. The fixed 30 fps picture run cannot establish frame pacing.
- `weapon-audio-qa/20261229-144037` on that build, seed 7. All ten gun modes passed at normal speed with scripted trigger input and live combat bus capture. Shell Launcher LMB and RMB began at 34 and 42 ms. Peak levels were −8.6 and −1.0 dB respectively. These figures cover the combat bus. Listening preference and human difficulty remain open.

## Standalone campaign build (PIPE-01/02/03, DEC-092, DEC-106)

On December 29, 2026, a Windows source ZIP built in an empty folder outside the working tree. It contained no Git metadata, sibling checkout, generated packs or profiles. The run used SDK 9.0.316, new NuGet package and HTTP caches, a separate Godot 4.6.3 .NET installation and 18 local player MPQs. All 17 stages in `compile-receipt.json` completed in 5 min 23 s. All 232 tests passed. The compiler and client built with zero warnings and errors.

- Navigation saved successfully for Blackrock Depths and the five chapters. The world build produced 81 Azeroth tiles and 36 Deadmines tiles. Godot reported rounding to the navigation grid during baking.
- Build `c358fb4f-3e76-479b-825d-f0e8a15dbca9`, seed 7, isolated fixtures at 1600 × 900. `--chamber-qa` matched all five source placements using the inspection camera. `--music-qa` passed with simulated 60 Hz frames and the four bundled tracks.
- `--presentation-qa` passed with scripted input at 60 Hz. The supplied wand spent four mana and recovered. The fixture recorded 30 lava damage in 60 ticks and decoded 2,018 streams. The compiler reported unavailable optional sound kits and variants.

A second run from an independent Windows Git clone reproduced the six pack manifests and three world indexes byte for byte. All 78 snapshot files matched their provenance hashes and row counts. The Release solution built cleanly and passed all 232 tests. The campaign flow check (build `9ea61e2a-0fab-4907-a262-a4798ca63ce4`, seed 7) passed 23 checks using an isolated save, scripted clicks and keys, and injected kills and objectives. The Deadmines logged a missing attachment for the Defias Watchman's sheathed dagger. Display 184 has no attachment 32. The dagger is skipped.

The title check exposed two unparented logo controls when Options was opened and refreshed. After the HUD-08 fix, build `a1c4363b-702d-42bf-9f77-f21d5e05b2e6` passed all 22 title checks at 1600 × 900 with scripted input, seed 7 and an isolated profile. The verbose shutdown log reported no leaks. Opening-room, presentation and music checks passed again.

These tests used disposable directories on one configured PC. Player acceptance and performance remain open.

## DEC-106 to DEC-109 · The Alliance campaign, December 28 and 29

Implemented and verified for fixtures. **Nico has not played it.** Local packs, isolated QA profiles. Directories are under `_work`. The bot aims perfectly, sees everything awake, never uses cover and never strafes for long; its deaths and times are no forecast for a person.

| Check | Receipt | Result |
| --- | --- | --- |
| Core tests | `dotnet test` | 231/231. New: campaign, objectives, saves, content of all five chapters, films by name, swimming, the path graph. |
| Northshire, bot | `chapter-qa/20261229-011834` | Won in 186 s, 188 kills, no deaths. |
| Elwynn Forest, bot | `chapter-qa/20261229-011858` | Won in 420 s, 191 kills, 1 death (Hogger). |
| Westfall, bot | `chapter-qa/20261229-011859` | Won in 384 s, 224 kills, no deaths. |
| The Deadmines, bot | `chapter-qa/20261229-012923` | Won in 551 s, 173 kills, 2 deaths on the ship. Six earlier attempts that night failed, mostly by the bot falling off gangplanks; what they showed is in DEC-107 and DEC-108. |
| Stormwind, bot | `chapter-qa/20261229-011853` | Won in 456 s, 161 kills, 2 deaths. Between 1 and 9 deaths over five wins. |
| The road between chapters | `flow-qa/20261229-013237` | PASS, 23 checks at 1600 x 900 with real clicks and keys: Begin, calm save, Return to title, Continue at the same place with the same dead, chapter end, on to Elwynn, VanCleef's film and its skip, on to Stormwind, the Scourge film, Chapters. Kills and objectives were injected. Stills looked at. |
| Films | `film-qa/20261228-232850`, `-233023` | Both played to the end; the camera comes back to the player. Every shot looked at. |
| Water | `swim-qa/` | Out of Stormwind's canal in three places, the Deadmines cove in two, off Westfall's coast and an Elwynn lake. A tree behind one parapet blocks that spot; a step aside works. |
| Ways outdoors | `--zone-qa --compare-nav` | 59 ways in each chapter against the engine's navigation: none missing, floors agree, lengths 1 to 5% shorter. |
| Title | `title-qa/20261229-013420` | PASS, all 22 checks, with the campaign's buttons. |
| Frame pacing | `chapter-qa/`, windowed, 1600 x 900, one at a time, another session at about 15% load, the bot's own rays included | About 30 s each. Median and p99: Elwynn 3.8 and 8.2 ms, the Deadmines 4.3 and 11.5, Westfall 5.3 and 13.5, Stormwind 5.9 and 13.5. Two to eight frames over 25 ms, worst 63. **ENG-03's 8 ms is not met outdoors.** Elwynn before DEC-107: p99 20 ms, 164 frames over 25 ms in a minute, worst 128. |
| Blackrock Depths | `campaign-qa/20261229-013241`, `crowd-qa/20261229-013244` | PASS. 29 encounters, doors, keys, retry and patrols unchanged. |
| Source gate | `check-source.py --all` | PASS. |

Not verified: a person's difficulty and pace, sound by ear, a build on a fresh PC with the new outdoor stages (the script was parsed, its commands were run one by one), Northshire's frame pacing.

## DEC-103 to DEC-105 · Title screen, wide bodies, hidden parts, December 28

Implemented and verified for fixtures. Player acceptance is open. Local packs, isolated QA profiles. Directories are under `_work`. The PC was shared with other sessions, so load times are upper bounds and no frame time is claimed.

| Check | Receipt | Scope |
| --- | --- | --- |
| Core tests | `dotnet test` | 196/196. New: seven on going round a wide body, leaving one, and passing an unreachable waypoint. |
| Title | `title-qa/20261228-205032` | PASS, 22 checks at 1920 x 1080 with real clicks and keys: scene moves, theme plays, race, voice, options carried into the world, curtain, play, pause, Restart, Return to title. Also passed at 1280 x 720 (`20261228-193657`). Stills looked at. |
| Load times | `title-qa/20261228-194212`, `-193657` | Title on screen 3.2 to 6.8 s after start. World behind the curtain 10 to 23 s, busy PC. |
| Hidden parts | `creature-qa/creature-5781*.png`, `creature-5488*.png` | Roccor and a Fireguard Destroyer standing, dying and dead. Parts listed per moment in the log. Looked at. |
| Roccor in his cave | `roccor-before-after.png` | Same spot, old build and new. Four arms, then two. |
| Wide bodies, patrol | `crowd-qa/20261228-205049` | PASS. Hounds passed 0.68 yd from his centre; now 2.41, and they finish their route. |
| Wide bodies, fights | `m4-qa/20261228-204032*` to `-204826*` | Tried, then left out. Rule on against off, same seed and speed: identical at Gerstahn and Fineous. After Angerforge the bot died 2 times with it and 4 without at five spread speeds, but more often with it near the usual speed. In the cavern 16 against 12 over five pairs, and that leg does not repeat exactly even with the rule off. Not proof either way. On the final build the Angerforge leg is the same with the rule on and off (`-205048*`). |
| Every boss, in stretches | `m5-qa/20261228-205313`, `m6-qa/20261228-210021*`, `m4-qa/20261228-205313*`, `-210021`, `-210615`, `-210616` | All 29 beaten by the bot on the final movement code, in eight stretches run side by side. Preceding wins and weapons were injected for all but the first. Starts placed on top of Roccor, Bael'Gar, Incendius or Fineous end in a death loop and say nothing about the game. Hate's gate is marked wrong, as in every run since December 27. |
| Whole episode in one go | `episode-qa/20261228-195626`, `-195629` | **Not finished today.** Both were cut off at 900 s on a full processor, before DEC-105. The last full clears are from December 27. Seed 11 died 12 times at Gerstahn, coming back with about 10 health each time: the open question about saving at low health. |
| Menus after load | `presentation-qa/20261228-194233` | FAIL, and stale rather than broken: it expects a wand in slot 1 (DEC-081 put the shotgun there). Its lava check was stale too and is fixed: 30 damage in 60 ticks. |
| Unlock order, death | `campaign-qa/20261228-194224`, `death-qa` | Exited 0. Not repeated after DEC-105. |
| Source gate | `check-source.py --all` | PASS. |

## DEC-099 to DEC-102 · Safe saves, forced upgrades, magic bullets, solid spells, December 27

Implemented and verified for fixtures. Player acceptance is open. Local packs, isolated QA profiles, scripted application input. Directories are under `_work`. Final build 23e4e784-1e01-40c2-ad21-ef5babeca731. Rows marked † ran on 81e579f3-741e-409b-af83-235300658f7d, which differs in how the player's own missiles grow from the hand, how the bot resumes after a rewind, and one option of the timing fixture.

| Check | Receipt | Scope |
| --- | --- | --- |
| Core tests | `dotnet test` | 189/189. New: calm rule, upgrade ladder against the BRD loot snapshot, every gun its own bullet, no upgrade feels like the old weapon, no upgrade hurts its owner more. |
| Whole episode by the bot † | `episode-qa/20261227-195927`, `20261227-195935` | Seeds 11 and 99 from the entrance, all enemies. **43/43 rooms, 29 bosses and the tally** in 1420 s with 3 deaths and 1276 s with 4. The first complete runs since DEC-089. |
| Whole episode, not cleared | `episode-qa/20261227-200800`, `20261227-200805`, `20261227-200802` | Seeds 7, 21 and 53 on build 6b7069a0. Seed 7 timed out at Fineous (28 deaths) and seed 21 at Roccor (21). Seed 53 lost to Fineous seven times, got past, and was at Moira after 1665 s and 15 deaths when it was stopped by hand. See below. |
| Later legs | `episode-qa/20261227-195046`, `20261227-195049` | Seed 53 from Angerforge: 18/18 rooms, 2 deaths. Seed 7 from Dope'rel: 5/5 rooms, 1 death. Loadout injected. |
| Boss lengths without ordinary enemies | `episode-qa/20261227-194049` | Seed 7, `--duel` from Fineous. The Seven take 3.6, 8.8, 6.7, 6.7, 4.1, 10.9 and 11.9 s; before the health change 3.1, under 1, 1.6, 2.1, 1.6, 2.6 and 8.8 s. |
| Safe save and ten swaps | `upgrade-qa/20261227-201727` | PASS. Waits beside an awake hound, saves when it is dead, all ten swaps, rewind gives the old axe back, burning ground, 3 health per cut. |
| Every item, every button | `arsenal-qa/20261227-201735`, `20261227-201737` | PASS. Damage per target recorded; the seeking round found 4 of 4. Stills looked at. |
| Solid pieces | `relief-qa/20261227-201733` | PASS. Fifteen studies at 0, 45 and 90 degrees, looked at. |
| Spell forms † | `signature-qa/20261227-200112` | 21/21 forms, `--fixed-fps 30`. |
| Every boss's first attack † | `encounter-qa/20261227-200221` | Exited 0. |
| Weapon sounds † | `weapon-audio-qa/20261227-200221`, `-200224`, `-200227`, `-200230`, `-200233` | PASS for every item, upgrade and layer with `--items`. Real audio device, measured on the bus and not judged by ear. |
| Unlock graph, death | `campaign-qa/20261227-201730`, `death-qa` same minute | Exited 0. Kills injected. |
| Stations, pursuit, early bosses, hand † | `unlock-qa/20261227-200106`, `pursuit-qa/20261227-200109`, `boss-upgrade-qa/20261227-195943`, `viewmodel-qa/20261227-195938` | PASS or exited 0. |
| Frame time, old against new | `performance-qa/baseline-db3c0fe-201031`, `20261227-201120`, `baseline-db3c0fe-201210` | 2560 x 1440, taking turns on a busy PC. Last commit: median 10.7 and 10.2 ms, p99 18.9 and 19.6. This work: 10.6 and 19.5. |
| Frame time with solid spells | `performance-qa/20261227-201543`, `20261227-201631` | Without 12.8 / 23.4 ms, with `--spells` 10.1 / 17.9 ms. The cost is below the noise. |

**The 8 ms frame target was not met today, by the old build either.** Other programs held about half of the processor and graphics card. September's 7.1 ms stands as the last quiet measurement. Repeat it on a quiet PC.

**A save can still be a weak one.** All three uncleared runs repeat a fight from a save taken in calm at 51 to 58 health in front of a boss. The bot plays nearly the same way each time, so it loses nearly the same way; one of the three broke out. A win is also lost if the player dies before the room is calm. At these restores at most two enemies were awake anywhere in the dungeon, so the calm rule held. Whether a save should also wait for health is Nico's decision.

**Bosses are still short.** The bot aims perfectly and ends later bosses in 4 to 25 s. ENEMY-02 asks for 45 to 90 s. Nobody has timed a person.

## DEC-093 to DEC-098 · Unlock cycle, spells and sounds, December 27

Implemented and verified for fixtures. Player acceptance is open. Local packs, isolated QA profiles, scripted application input. Each directory is under `_work`. Final build 9a075776-2c18-4615-b0d7-30c6523adc16. Rows marked † ran on 34660525-3f04-41a0-8c2c-70613a414163, which differs only in how two unfilled texture slots are drawn.

| Check | Receipt | Scope |
| --- | --- | --- |
| Core tests | `dotnet test` | 170/170. New: two different champions, both must fall, reset clears both, the unlock chain, lead and mark limits. |
| Unlock graph | `campaign-qa/20261227-172244` | Seed 53. Only Gerstahn, Roccor, Grebmar and the Ring can be reached at the start. Every boss becomes reachable in order. The keyed doors refuse without the key. Chest, rewind and tally pass. Kills are injected. |
| Stations | `unlock-qa/20261227-172243` | Seed 7, 1600 × 900. Captures looked at: two champion bars, one left, key at the Monument, Giant Doors shut from both sides and open, tomb shut, second of the Seven rising, Chest of The Seven. Kills and placement are injected, ordinary enemies removed. |
| Boss chain by the bot † | `episode-qa/20261227-171215` | Seed 7, `--from-room=roccor-arena --duel`. 25 victories from Roccor to Doom'rel in order, no deaths, ordinary enemies removed. The leg stops at the Lyceum because its torches drop from the Flame Keepers it removed. |
| Doom'rel to the tally by the bot | `episode-qa/20261227-172603` | Seed 7, `--from-room=doom-court`, all enemies present. Lyceum torch and braziers, Magmus, Moira, Dagran and the tally in 185 s, no deaths. |
| Whole episode by the bot † | `episode-qa/20261227-171207` | Seed 7, from the entrance. Not a full clear. 11 victories in one run, Gerstahn to Doomgrip, including the Ring, the key at the Monument and the keyed doors. Seven deaths, all before the Ring. Stopped at 890 s of game time to make room for the final build. A repeat on the final build looped in the hound kennel, see below. |
| Spell forms † | `signature-qa/20261227-171345` | Seed 7, `--fixed-fps 30`. All 21 forms present. Pack, Maw, Lash and Howl looked at in `20261227-164031`. |
| Every boss's first attack | `encounter-qa/20261227-172403` | Seed 7. Exited 0. |
| Early bosses | `boss-upgrade-qa/20261227-170812` | Build ff092121-a32c-4ecc-908f-7a564deae134, before the door clip change. PASS. |
| Weapon sounds | `weapon-audio-qa/20261227-164818` | Build 114a1fc2-2302-4c9f-acc7-ac9dcffa69ff, before the melee and door changes. Real audio device. 20/20 fire modes audible within 63 ms of the shot. Measured on the bus, not judged by ear. |
| Switches, death, pursuit † | `interactions-qa/20261227-171222`, `death-qa/20261227-171214`, `pursuit-qa/20261227-171347` | Seed 7. All exited 0. |
| Creature backs and hair | `creature-qa/creature-8760.png`, `-8762`, `-8681` | Before and after compared. No black slab, no magenta. |
| Bow and axe † | `viewmodel-qa/20261227-171347` | Captures looked at: string on the archer's side, axe from right to left in eight held moments per mode. |

**Fairness of the changed fights.** With no other enemies near, the bot beat Roccor in both distinct duels without dying: 11.9 s for 79 damage and 11.5 s for 30 (`episode-qa/20261227-165943`, `20261227-170211`). Grebmar cost 0, 84 and 26 over 13 to 15 s. The Ring pair, met with three boss weapons, fell in about 12 s at 1450 health each and in 14.7 s at 1700, for 0 to 26 damage. The bot circles and never reads a tell, so this bounds the fights and does not grade them. In the full run, with the room's crowd awake as well, Roccor took one death and Grebmar two; December's clears also lost to Grebmar up to twice.

**The bot does not clear the opening rooms cleanly.** On the unchanged commit db3c0fe, seed 7, it needed 55.2 s and 56 damage for the entrance hall, against 21.8 s in the last full clear. DEC-089 made ordinary enemies engage on sight and came after that clear. No continuous entrance-to-tally run exists since. The three bot rows above overlap and together cover the whole route.

**A checkpoint can trap the player.** `episode-qa/20261227-172243`: the bot reached the kennel checkpoint with 26 health while hounds were already awake. Death restores exact health by DEC-087, so it died about every nine seconds from then on and never got out. This rule is Nico's and was left alone.

**Not covered.** Frame pacing with ten hounds running, listening quality, and whether the new fights feel right.

## DEC-088 · Signature forms, December 18

Reviewed the local Workshop Signatures-27 and Tomes-FE8 sequences. In the FPS project, `_work/signature-qa/20261218-161650/Blackrock-Depths.mp4` contains the gameplay renderer's output at 1280 × 720. The 17 chapters cover all forms in the authored campaign. Highlights include Gerstahn's eclipse, Stilgiss's orrery and ice crown, Angerforge's axe, Grebmar's jaws, Roccor's fire and Moira's wings. The telegraph time, release and last frame of each clip are recorded in the adjacent JSON. All 1,595 frames decoded.

Build 7125802b-c18e-4c05-a4de-c7584f2b2b09 also recorded 34/34 first windups and releases with seed 7 in `_work/encounter-qa/20261218-161741`. Both runs used Forward+, a fixed 30 Hz capture clock, Dummy audio and an isolated QA profile. They placed actors at the entrance with stationary chase and suppressed damage. The sequence test issues one selected attack per form. The 154 passing core tests include coverage of every attack assignment and follow-up. See [capture commands](BUILD.md).

The data has 87 specials across 34 playable boss variants, plus two patterns on the Ring event template. The first pass showed white clipping on the player's Arcane Orb and a nova obstructing the reticle. Retained the source effects, reduced the secondary orb radius and brightness, flattened the player-only ice crown and split the channel into three angular leads. Build 0d5f0086-7b25-4e80-89db-ba9e737c492e passed all 15 staff profile/mode cases at normal clock speed. See `_work/staff-qa/20261218-162027`. The verbose run logged a Vulkan layer registry lookup warning at startup and exited zero. A prior run reported a shutdown object warning. The final fixture allows the last voices and animation to finish and had no such warning. Dummy audio verifies the in-engine bus only.

The reel predates the player-only staff adjustments. No campaign balance changes or sustained render-speed claims are part of DEC-088. The earlier full bot run predates the effects and is gameplay evidence only.

## DEC-087 · Campaign verification

Runs use local packs and isolated QA input. Each evidence directory below is relative to `_work`. The setup and flags are in [BUILD.md](BUILD.md).

| Check | Receipt | Scope |
| --- | --- | --- |
| Seed 7 full route after cleanup | `episode-qa/20261217-065757/route.json` | Build ed680dc0-f271-4c39-b31e-73b6af222d7c. Headless 60 Hz simulation, shared +25%, entrance to tally, no injected victories. 43/43 guided rooms, 29 bosses, 718 kills, two deaths, zero secrets. 1317.2 s on game clock, 1316.4 s from route start. Godot exited 0. |
| Switches and secrets | `interactions-qa/20261217-070315/interactions.json` | Seed 7. All eight checks passed. Entrance lock, supply portrait, denied torchless use, west then east braziers and all three secrets. Placed at the locations with enemies removed. Godot exited 0. |
| Seed 7 with catwalk route | `episode-qa/20261217-065124/route.json` | Build e8db97d0-27f7-4ba3-9d29-534d20acab5d. Headless, +25%, 43/43, 29/29, 706 kills, 1363.7 s. Two deaths at Grebmar and one at Dagran. Godot reported a fatal error on shutdown after writing the tally. |
| Seed 7 combat clear | `episode-qa/20261217-064320/route.json` | Build ce8b7467-9062-4471-852a-d1e0e1abab69. Continuous headless 60 Hz simulation, +25% shared speed. Bot used movement, aim, fire, pickups and use. 43/43 main-route rooms, 29 bosses, 720 kills, 7 deaths, 1557.4 route seconds. Five falls on the way out from Incendius. No side-room clear or frame-pacing claim. |
| Seed 7 live death | `death-qa/20261217-064448/death.json` | Three hounds killed the player after a bow pickup and five shots. Entrance location, shotgun, 12 Shot, floor bow and input restored. Post-checkpoint hounds removed. |
| Seed 53 retries | `campaign-qa/20261217-065004/results.json` | 47 health, 37 heavy armor, selected sword, items, enemy resurrection, key and switch rewind. Two further retries after Gerstahn and staff collection. All nine view models, primary melee front/back controls, 29 navmesh destinations, locked Emperor and scripted tally. Uses accelerated Ring ticks and direct kills. |
| Early bosses | `boss-upgrade-qa/20261217-063929/results.json` | Seed 7. Other actors frozen. Zero Roccor drift, the first boss engaged with a real shot, staff prerequisite checked by injecting completion. Two distinct 24-way boulder volleys, six whirlwind pulses and nine shout shots. |
| Boss visuals | `encounter-qa/20261217-063547/results.json` | Seed 7. First telegraph and release for all 34 boss variants in an entrance staging area. Chase speed and player damage suppressed. |
| Boss visuals after cleanup | `encounter-qa/20261217-065733/results.json` | Build ed680dc0-f271-4c39-b31e-73b6af222d7c. Forward+ at 1280 × 720, 34/34 first tells and releases. Godot exited 0. |

All 153 core tests passed. The final full run left the entrance hall at 21.8 s, fought Gerstahn for 11.6 s and Roccor for 21.0 s, died at Grebmar and Moira, lit the braziers east then west and beat Dagran in 24.0 s. The interaction fixture exercised the other brazier order. The five optional rooms remain outside the bot route.

The earlier shutdown failure occurred while .NET was still releasing native resources. The game now clears spell caches and drains pending finalizers when the root leaves the scene tree. The visual, route and interaction processes all returned zero afterward.

**Previous tuning run.** In the 1363.7 s run the bot left the first room at 22.8 s, fought Gerstahn for 15.1 s and Roccor for 30.9 s, and cleared the Ring by 445.7 s. The 1200 s target applies to this initial section. Each boss fired at least twice. The Seven were brief duels lasting 4.9 to 7.7 s each. The bot skipped the two optional entrance weapons and the secrets.

The first 1557.4 s receipt precedes the extra approach checkpoints, the measured catwalk guide and the shorter second-pattern delays. The follow-up run in `episode-qa/20261217-064748` repeatedly took the inside of the catwalk bend and fell before Incendius. Earlier probes also revealed low-health returns on the vault route, loss of lava contact after deep submersion and the brazier blocking its own use ray. The code and fixtures address these cases. Graphical fixtures used Forward+ and the Dummy audio driver. Only Nico grants player acceptance.

## DEC-086 - visible hound headshots (fixture verified)

The Bloodhound's old fixed head region was about 0.6 yd below its visible animated skull/muzzle; Mastiff had no head region. Previous DEC-079/083 tests aimed at Enemy.HeadCenter, so they did not verify the visible anatomy and their hound headshot claim was insufficient. Baseline --hound-head-qa --hound-head-baseline --seed=7 reproduced 12/12 nonlethal shots with zero critical events, aimed independently at source skull bone22/key6 and muzzle attachment17: _work/hound-head-qa/20260910-194112/results.json, build d3ea9ac9-2d6c-40f3-80bd-084fa93ded59.

Both source DarkHound variants now bind head collision to animated Attachment_17 with local offset [-0.1,0.04,0]; world radius 0.45 yd for Bloodhound8921 and 0.5 yd for 1.15-scale Mastiff8922. EnemyRow.HeadOffset is validated; attached HeadCenter and collision use the same transformed local offset. Existing humanoid default offset remains. Normal HP stays 60/30, centered starter LMB stays 30 body / 60 physical head damage. No target snapping or full-body critical region.

Final --hound-head-qa --seed=7 PASS: _work/hound-head-qa/20260910-194915/results.json, build 6b5775b5-ed9b-48f9-ba65-6f0de4def5ff, 1920x1080, isolated _work/qa-profiles/fps-interface, player 13.5 yd/s and pursuing hounds 14.85 yd/s. All 120 actual starter shots killed in one shot with critical events: both hound entries, skull/muzzle/snout targets independent of configured head, Stand/Run/AttackUnarmed poses, front/side angles, 5/15/25 yd, plus live frontal pursuit at 15/25 yd. Pose fixtures freeze actor physics but retain source animation; pursuit uses live AI. No direct damage calls or modified health. Torso negative control remained 30 HP with zero criticals. Source aim and hit captures visually inspected. Stderr empty. This is anatomical fixture verification, not full-route performance or player acceptance.

Intermediate _work/hound-head-qa/20260910-194501/results.json passed 118/120 with the narrower initial region; two frontal bite-pose snout shots at 15/25 yd failed. Final offset/radii cover that motion. Intermediate speed was 10.8 yd/s; final fixture explicitly applies +25% through PlayerBody without saving preferences. Earlier startup attempt failed roster validation until attachment17 was allowed; its logs remain. 132 core tests pass; client and Release core/isolated PackBuilder builds clean; source gate 238 paths passes. No sibling edits, pack rebuild, server actions or player profile deletion. Existing full-arena performance issue remains open. Only Nico grants player acceptance.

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

Final --intensity-qa --seed=7 evidence: `_work/intensity-qa/20260910-030521/` results.json/review.md/receipt.json and four captures. PASS:6gun hits/one spray/smoke,2arrow hits/two sprays, health+loot speech/full-health silence, ambient vocals, prison boundary fade/return,13.5tuning,1741audio decodes; stderr empty.121coretests pass, client+packbuilder0warnings/errors, opening149/149, source gate224paths. New flag uses isolated `_work/qa-profiles`; fixture600HP actors/frozen physics/direct collect/staged energy are labelled, no full-route/performance/listening claim. No sibling edits, no server writes, no profiles removed. Player acceptance pending Nico. Existing full-workload performance issue remains open. See review for rejected first-fixture/sandbox-startup diagnostics. Normal boot receipt follows.

---

# Verification baseline

Evidence per FPS-LAW Â§12. States: **implemented** (code exists), **verified for fixtures** (checks pass on the named machine), **player accepted** (Nico approved the experience). Local media under `_work/` are not distributed; this file describes them.

Machine: Windows 11, Quadro RTX 4000, .NET SDK 10.0.301 (projects target net9.0), Godot 4.6.3 .NET, MPQs at `MSUIClient/GameData/Data` (15 archives, 1.12.1).

## Core fixtures (engine-free)

`dotnet test tests/Fps.Core.Tests` â€” 87 passed, 0 failed (2026-09-08, session 3: adds the encounter reset, the spawn-identity rule and the composition report).

| Rules | Fixture | Result |
|---|---|---|
| MOVE-01 | forward/strafe/back/diagonal reach 9 yd/s within 1 %, never overshoot | verified |
| MOVE-02 | air control bends velocity, no air friction, air cap small | verified |
| MOVE-03 | jump apex 1.25 yd Â± 10 % at 22 yd/sÂ² | verified |
| MOVE-05 (yaw convention) | yaw 0 â†’ âˆ’Z, +90Â° â†’ âˆ’X | verified |
| WEAP-03 | raise 150 ms, firing cancels it | verified |
| WEAP-04 | wand primary fires forever; ammo counts down; clicks at zero | verified |
| WEAP-08 | caps 100/200/100; full ammo refused | verified |
| WEAP-10 | shipped table's (range, shape, targets) triples unique; duplicate rejected | verified |
| Charge/Beam | Charge fires only after a full hold on release; Beam drains per second | verified (Charge); Beam has no shipped mode yet |
| ENC-07 | health 100/200 with megahealth rot; armor â…“/â…” absorb; worse armor refused | verified |
| ENC-09 | seeded drop order is a permutation; â‰¥3 distinct orders over 8 seeds; display variants deterministic | verified |
| ENC-08 / DEC-041 | `EncounterRunner.Reset` after a death inside: full health, asleep, no phase, timers and shield cleared, the log kept; wakes again into p1 | verified |
| ENEMY-01 / DEC-042 | every `ep1.json` spawn resolves to the roster row of its own snapshot entry; a Guardsman row on a Bloodhound guid, an unknown guid and a creature without a row are rejected | verified |
| ENEMY-03 / ENC-06 | the per-room composition report exists for every room (ratio and count are observations under DEC-042) | verified |

## M0 â€” Stand in BRD (2026-09-08)

**Bake** (`Fps.PackBuilder global-wmo`, 2026-09-08): `world\wmo\dungeon\az_blackrock\blackrock_lower_instance.wmo`, 48 groups, 57 primitives, 281,097 triangles, 91,241 collision triangles, 57 WMO textures; doodad set 0: 209 models, 0 missing, 2,265 placed; 560 assets, 33 MB; content id in `_work/world/brd/world.json`. Spawn (trigger 1466) converts to region space (âˆ’34.09, âˆ’68.09, âˆ’456.93) and lies inside the WMO bounds. Finding recorded as DEC-026: a WDT's global MODF is placement space without the map-corner offset.

**Client** (`Godot --path godot -- --m0-qa`, run `_work/m0-qa/20260908-190914/`): Forward+ on the Quadro RTX 4000; load 2,254 ms; 2,266 placements, 1,546 collision bodies, 384 bound textures; the floor raycast under the spawn lands (camera settles at y = âˆ’68.3). `entrance.png` shows the entrance tunnel, iron-bound pillars, torchlight, floor clutter, MOCV vertex lighting.

| Measure | Value | Note |
|---|---|---|
| p50 / p95 / p99 frame time | 16.67 / 18.36 / 25.38 ms | **vsync was on**; numbers are the 60 Hz cap, not a measurement. Re-measured below once QA disables vsync. |
| draw calls / primitives | 2,097 / 511,889 | no portal culling yet: the whole WMO and every doodad draw every frame |

**Gate status for M0 (SPEC Â§10):**

| Acceptance item | Status |
|---|---|
| Bake receipt with group/doodad/liquid counts | verified (no liquid count: lava is not baked yet, see below) |
| Three landmark captures vs MSUIClient at the same coordinates | **unverified** â€” one FPS capture exists; MSUIClient was not launched (its AGENTS.md needs Nico's explicit permission per session) |
| p99 frame time table | **unverified** â€” vsync-capped run only |
| Entrance floor raycast lands | verified |
| Forward+ validated on the borrowed shaders | verified for the WMO/doodad path (`vanilla_model.gdshaderinc` compiles and renders); liquid and spell shaders not yet exercised |
| Portal culling (PRES-03) | **not implemented** |
| Navmesh bake (PIPE-03) | **not implemented** |
| Lava liquids (PRES-01) | **not implemented** â€” the ARPG bakes MLIQ through `tools/MenuAssets` separately; the FPS bake ignores MLIQ for now |

Known defects: Godot reports leaked RIDs/instances at exit under `--m0-qa` (prototype nodes are freed in `_ExitTree`, but the quit path leaves duplicates); cosmetic until the shell milestone. The entrance reads greener than BRD's brown rock; PRES-01's side-by-side against MSUIClient will decide whether the ambient/diffuse globals (0.55/0.45) are wrong.

**Lamps** (Nico, 2026-09-08: "square yellow instead of light"; DEC-047). `--doodad-qa=darkironlight01` (`_work/doodad-qa/doodad-darkironlight01.png`, log `_work/doodad-run1.log`) showed the Dark Iron wall light correct up close: cage surface lit with the 256Â² metal texture, crystal surface unlit with the 128Ã—256 crystal texture bound, white tints, no vertex colour, both blend 0 as the M2 says (the ARPG's and MSUIClient's readers agree). At corridor range the unlit panel mip-averaged to a flat quad â€” `entrance.png` pixel at the lamp (255, 192, 54) with hard edges in run `20260908-190914`. After the glow (unlit batches written at Ã—3, environment glow threshold 1.0 with the fine levels on): run `_work/m0-qa/20260908-223904/entrance.png` shows the lamp as a bright core (255, 255, 129) falling off into a halo over the wall ((197, 142, 34) 17 px out, (122, 96, 18) 40 px below) with no hard edge, and the lit walls unchanged; the close-up (`doodad-run3.log`, boost 2 on the crystal surface only) glows onto its cage. Verified for fixtures; the cage is still dark because doodads sit in the global ambient, not their WMO group's (PRES-02, open).

## M1 â€” Feel (in progress, 2026-09-08)

**Movement through the application path** (`Godot --path godot -- --m1-qa`, run `_work/m1-qa/20260908-191835/`, input source: injected `PlayerBody.ScriptedInput`, physics 60 Hz, Jolt, vsync off): the body stands at the entrance and runs the fixture schedule inside the real WMO collision.

| Rule | Measure | Result |
|---|---|---|
| MOVE-01 | max forward speed / time to 99 % / max strafe speed | 9.00 yd/s / 0.18 s / 9.08 yd/s â€” pass |
| MOVE-02 (friction) | full stop after release | 0.55 s â€” pass (â‰¤ 1.2 s) |
| MOVE-03 | jump apex / air time | 1.30 yd / 0.67 s â€” pass (1.25 Â± 15 %) |
| MOVE-03 (step-up) | stair helper firings over an 8 s run on the entrance floor | 59 â€” **works but over-eager**: the cave floor's bumps count as risers; tighten so only motion the raised test travels farther than the ground test counts |
| ENG-03 | frame time p50 / p95 / p99 over 4,080 frames, no culling | 1.76 / 2.38 / 3.02 ms |

**Shooting through the application path** (`-- --m1-shoot-qa`, runs `_work/m1-shoot-qa/20260908-192717/` without aim and `20260908-192806/` with the fixture aiming at the hound; injected input; Bloodhound 8921 display 8180 placed 10 yd ahead; wand primary held 4 s):

| Rule | Measure | Result |
|---|---|---|
| WEAP-04 | shots in 4 s at 5/s, wand never empty | 20 â€” pass |
| WEAP-05 | every shot presents cast, travel and impact through kit 7268 | 20 impacts spawned; `shot-1.png` shows the Arcane Missiles impact sparks |
| WEAP-06 | one damage funnel | 4 hits Ã— 10 = 40 damage through `IHittable.Hit` |
| ENEMY-03/08 | wake by sight, close at speed Ã—1.1, telegraphed bite | 10 â†’ 1.6 yd in â‰ˆ 1 s; four bites of 8 landed in the no-aim run (100 â†’ 68), none in the aimed run |
| ENEMY-04 | pain roll flinch with CombatWound | 1 flinch on 4 hits (60 % chance) |
| ENEMY-05 | death clip and corpse | dead at 0.82 s, corpse stays 30 s |
| ENEMY-02 | time to kill from first hit | 0.58 s â€” a 40 HP Rusher under the 50 dps wand; the band (1â€“2 s) is for the intended weapon, tuning stays open (DEF-03) |
| MOVE-06 | camera kick â‰¤ 1.5Â°, recovers within 150 ms | by construction (30 ms time constant); not yet traced |

Lesson recorded in the fixture: aiming matters â€” a horizontal ray at 1.3 yd eye height passes over a 1 yd hound, so the no-aim run scored 0/20.

Not yet in M1: raw-look latency check (MOVE-05 input-to-photon), real-play feel (needs Nico), the stair helper re-measure after tightening. Movement and shooting are **verified for fixtures**, not player accepted.

**Presentation packs baked** with the ARPG's compilers (2026-09-08): `_work/packs/brd-creatures` (39 Episode 1 displays, clips Stand/Death/Walk/Run/wounds/attacks/ready); `_work/packs/fps-spell-visuals` (the weapon and Episode 1 creature spells). Finding: `Shoot` 5019 and `Auto Shot` 75 have no SpellVisual in 1.12 (ranged auto-attacks draw the ammo/weapon, not a kit), so the wand, bow and gun primaries present through real ranged kits chosen at M2 (recorded when chosen).

## M2 â€” Arsenal (in progress, 2026-09-08)

**Packs baked:** `_work/packs/fps-ui` (59 assets: 17 FrameXML textures, 4 fonts incl. Skurri, 25 item icons, 12 spell icons, via `Fps.PackBuilder ui`), `_work/packs/fps-items` (7 weapon models via `Fps.PackBuilder items`: the ARPG's gear compiler never models ranged items, so the FPS applies its main-hand rule to every weapon), `_work/packs/fps-spell-visuals` re-baked with 68 kits (DEC-028 ranged kits).

**Pickups and arsenal through the application path** (`-- --m2-qa --seed=7`, run `_work/m2-qa/20260908-194835/`, injected input; ten pickups on a zigzag line ahead of the entrance: the four boss-pool weapons in the seed's drop order bow > fire-staff > blunderbuss > frost-staff with the loot ceremony, then health-small, armor-light, shot-large, mana-large, the Prison Cell Key and health-mega; the body runs the line):

| Rule | Measure | Result |
|---|---|---|
| WEAP-01 / ENC-09 | all five weapons held after the run; order came from the seed | pass (5 held; DropOrder is a permutation, Core test) |
| ENC-07 | small potion refused at full health and left lying; mega taken to 200 (198 after rot); armor 100 taken; ammo capped (Shot 50, Arrows 50, Mana 75); key taken once | pass |
| ENC-09 presentation | beam in quality colour, real item model spinning (Guttbuster, Kindling Stave, Hurricaneâ€¦), name plaque | `approach.png` |
| HUD-01/02/03 | status bar strip with Skurri numerals, five quickslots with real icons, active highlight, 1.5Ã— active icon, ammo kind, key icon | `statusbar.png` |
| HUD-07 | top-centre pickup line | shown; centred after the first run drew it at the left |
| ENC-08 | checkpoint restore (player only, DEC-030) | implemented; death fixture not yet run |

Core: 34 tests pass (adds PickupTable, RunState, arsenal checkpoint round-trip).

**View models** (`-- --viewmodel-qa --seed=7`, runs `_work/viewmodel-qa/20260908-201125/` at 1920Ã—1080 and `20260908-201139/` at 2560Ã—1080; later pose runs `20260908-202130/`, `20260908-203046/`; injected input; each slot selected, an idle capture after the raise and a capture on the frame after a primary shot):

| Rule | Measure | Result |
|---|---|---|
| WEAP-09 | second camera renders at the window size (bug 1 of the handoff: it was 2Ã—2) | 1920Ã—1080 and 2560Ã—1080 â€” pass |
| WEAP-09 | every weapon has a model (all 15 display candidates baked into `fps-items`) | 5/5 with meshes at seed 7 (displays 22254, 11629, 2824, 11750, 11932) â€” pass |
| WEAP-11 | every primary fired and kicked the model on the captured frame | kick 0.09â€“0.78 at capture (the wand's first kit instantiation hitches ~100 ms, ENG-04 note) â€” pass |
| WEAP-09 pose | lower-right, angled in, sized per DEC-031 | `<weapon>-idle-*.png` at both aspects; Nico's three notes (smaller/lower/right; guns forward; bow mirrored and lower) applied in sequence, captures sent |

Blind identification (WEAP-09) and real weapon feel still need Nico.

**Death and checkpoint** (`-- --death-qa`, run `_work/death-qa/20260908-202240/`; injected input; the body collects a blunderbuss 2.5 yd ahead, fires 5 shots, and three Bloodhounds at 3 yd kill it):

| Rule | Measure | Result |
|---|---|---|
| ENC-08 | died to enemies at 9.47 s; restored 1.67 s of physics time later (2 s wall clock) at the checkpoint (feet 0.04 yd, yaw 0) with health 100, armor 0, input back | pass |
| ENC-08 | loadout is the checkpoint's: wand only, Shot 0 | pass |
| DEC-032 | the blunderbuss returned to the floor where it was collected; living hounds back at their spawn points at full health on the restore tick (and re-woke at 3 yd within half a second, ENEMY-08) | pass |
| DEC-030 | kills counted before death kept | pass |

Lesson: a teleport from the frame step leaves the body's physics transform stale for one tick, so the restore now runs in the physics step and pickups ignore their first tick.

**Enemy drops** (ENEMY-05, DEC-033): implemented in `FpsGame.OnEnemyDied` from the roster's drop column, measured per row by the M3 fixture below.

**HUD v2** (Nico's layout of 2026-09-08, DEC-046; `-- --m2-qa --seed=7`, run `_work/m2-qa/20260908-221255/statusbar.png`; `--viewmodel-qa` run `20260908-221305/wand-idle-1920x1080.png` for the fresh-run state):

| Rule | Measure | Result |
|---|---|---|
| HUD-01 | the portrait block bottom-left: HEALTH (Skurri 73 px at 1080p, red) with ARMOR under it, the power beside it with the family caption; no face | `statusbar.png`: HEALTH 199 / ARMOR 100 / MANA 75 with the frost staff held; the wand shows MAGIC POWER âˆž (`wand-idle`) â€” pass |
| HUD-02 | the arsenal top-left: empty `UI-Quickslot` until a weapon is found, then its icon and count; the held one highlighted | fresh run: slot 1 filled, 2â€“5 empty; after the pickups: five icons with âˆž / 50 / 50 / 75 / 75 â€” pass |
| HUD-02 | the attacks bottom-centre: the held weapon's modes with their spell icons, LMB / RMB / MMB labels, the cost under each, the weapon's name above | Frost Staff: Frostbolt 2 Â· Cone of Cold 5 Â· Frost Nova 8; Wand of Eternal Light: Shoot âˆž Â· Missiles âˆž â€” pass |
| WEAP-08 | the caption is the family's word, wands unlimited | MAGIC POWER / MANA seen; SHOTS and ARROWS by the same table (not captured) |

**Cast on the view model and the missile axis** (DEC-044; `--viewmodel-qa` runs `20260908-221305/` and `20260908-223912/wand-fire-1920x1080.png`): the Arcane Missiles cast sparkle sits on the wand's star tip inside the view-model world, no longer half hidden behind the weapon or inside a wall. The first capture also showed the wand's tracer as a yard-wide purple sheet cutting through the floor â€” not the ribbon (dropping it changed nothing) but the Arcane Missile's streak card lying sideways: MSUIClient's `SpellMissileLaw` says a missile's authored +X points down the flight path and our movers look down âˆ’Z. Every travel visual now turns a quarter about up (`WeaponRig.OrientMissile`, used by the player's tracers and projectiles and the enemies' bolts); in the second capture the streak flies along the path toward the impact sparks. Verified for fixtures.

**Vsync** (DEC-045): play forces `VSyncMode.Enabled` and prints it at startup (`[fps] vsync Enabled (play)`); fixtures stay Disabled for measurement. Not verified by eye: the agent cannot see the monitor; Nico's next play session is the check.

Not yet in M2: Beam archetype (no shipped mode uses it), viewmodel arms, real weapon feel and blind identification (need Nico). The presentation is **verified for fixtures**, not player accepted.

## M3 â€” Bestiary (2026-09-08)

**Data and core.** `data/game/roster.json`: 17 rows, every Â§5 archetype but Boss; every row's entry, name, displays and attack spell resolve to `data/vmangos/brd/creatures.json` and `data/build/creatures.json` (ENEMY-01; `RosterTests.EveryRowResolvesToTheSnapshot`). Seven SPEC Â§6 assignments were not on the templates and changed under ENEMY-01 (DEC-035, each row carries a `note`): the Warden dashes then lands Shield Bash, the Ambassador is a shock Gunner, the Emissary is the Arcane Explosion Elemental, the Torturer's Shadow Word: Pain is a slow orb, the Fireguard is a Fireball Caster, the Heavy is the Fireguard Destroyer with Fireball Volley (the Molten War Golem has no spell), the Warbringer Construct is a Skull Crack Brute. Melee is a `Burst` with reach and arc; `Heal` is the Priority's ally action (DEC-034). The engine-free `EnemyBrain` (wake, chase/hold/flee, tell â†’ fire, bursts, dash, flinch rules, infighting retarget, frost statuses) has 15 unit fixtures; `dotnet test` â†’ 74 passed.

**Packs re-baked:** `fps-spell-visuals` 99 kits (every roster spell), `brd-creatures` 40 displays (adds the Fireguard Destroyer 5488).

**Bestiary through the application path** (`-- --m3-qa`, run `_work/m3-qa/20260908-205449/`; injected input; one row at a time 8 yd into the entrance hall, placed 5 yd (melee), 8 yd (Elemental, Charger) or 14 yd (ranged, Heavy) ahead; the body aims, dodges from the tell as a player would (back away from a swing, strafe from everything else) while the telegraphed attack is live, then stands and fires the row's intended weapon until the kill; `<row>-tell.png` per row):

| Rule | Measure | Result |
|---|---|---|
| ENEMY-08 | woke by sight | 17/17 within the first tick in view |
| ENEMY-03 | first fire came â‰¥ the row's tell after the tell started | 17/17 (0.40â€“0.82 s; melee 0.4â€“0.5, casters 0.6â€“0.7, Elemental/Brutes 0.82) |
| ENEMY-03 | damage from the telegraphed attack while dodging from the tell | 0 on 17/17 (the Gunner's aim is locked at the tell start, so a strafing body is missed; projectiles are aimed at launch and outrun) |
| ENEMY-02 | time to kill from the first hit at the intended weapon | 14/17 in band: Fodder 0.38; Grunts 1.38â€“1.78; Gunners 1.38; Casters 1.58â€“1.78; Charger 2.58; Elemental 2.38; Heavy 4.98; Brutes 4.92â€“5.87 (fire staff, direct hits only). Out of band by design or behaviour: Rushers 0.82 (one blunderbuss blast, SPEC Â§5), Medic 0.98 (60 HP under the wand; the band is meant to come from fleeing, DEF-03 tuning open) |
| ENEMY-04 | flinches on light hits (Fodder/Grunt/Rusher 30â€“70 %), Brutes only to Rocket | 0â€“4 per row; the Warbringer Construct 0 in 6 fireballs at 30 % |
| ENEMY-05 | drop appeared in the death tick | 17/17 (the Bloodhound's 0/0 by rule); corpses persist |
| Priority | heal landed on a hurt ally | Medic healed a Reservist 15 â†’ 30 (one Heal 15586 cast) |
| Brutes | damage taken by a body standing on a Brute for 5 s | 128â€“155 (the push and the 0.8 s tell make it avoidable in play; open bug 4 in the handoff) |

**Navmesh** (`-- --bake-navmesh`, receipt `_work/world/brd/navmesh.json`, DEC-036): 109,830 polygons / 77,086 vertices from 149,253 source triangles in 8.3 s; agent radius 0.5, height 1.9, climb 0.5, slope 50Â°, cell 0.25/0.2. A 110k-polygon region uploads asynchronously: the map reports a sync iteration before it answers queries (closest point = origin), so enemies and fixtures wait for a queryable map (~2.5 s after load).

**Pursuit** (`-- --nav-qa`, run `_work/nav-qa/20260908-205842/`; four Guardsmen placed on navmesh points 37â€“40 yd from the body with the straight line blocked, woken by sound):

| Rule | Measure | Result |
|---|---|---|
| ENEMY-06 | arrived within 2.5 yd | 4/4 in 6.8â€“7.1 s along 46â€“48 yd paths (detour ratio 1.16â€“1.28; 7.3â€“7.6 s expected at 0.7 Ã— 9 yd/s) |

**Infighting** (`-- --infight-qa`, run `_work/infight-qa/20260908-205240/`; a Fireguard 14 yd ahead casts at the standing body with a Guardsman 1.5 yd in front of it on the line; `crossfire.png`):

| Rule | Measure | Result |
|---|---|---|
| ENEMY-07 | the stray fireball damaged the Guardsman through the one funnel with the caster as attacker | hit at 1.02 s |
| ENEMY-07 | the victim retargeted the attacker, closed and swung | retargeted at 1.03 s, swung at 2.47 s, Fireguard 90 â†’ 78; the two then traded blows (4 caster hits on the grunt) so the 8 s release never came within the 16 s window â€” the timer itself is `EnemyBrainTests.InfightingRetargetsTheAttackerForEightSecondsBossesNever` |

**Regressions after the enemy rewrite:** `--death-qa` pass, `--m1-shoot-qa` 20 shots / 4 hits / hound dead (unchanged).

Not yet in M3: the route reachability run (needs the M4 route), agent avoidance (enemies collide with each other instead), the Officer's aim pose (`Attack1H`; the baked dwarf carries no rifle clips), the Footman's shield block, real play (needs Nico). M3 is **verified for fixtures**, not player accepted.

## M4 â€” Detention Block + Gerstahn (in progress, 2026-09-08)

**Route authoring** (`-- --route-probe`, report `_work/route-probe/20260908-212608/route.json`): navmesh paths from areatrigger 1466 to every Episode 1 boss with the doors and spawns along them. Entrance â†’ Gerstahn 324 yd, Gerstahn â†’ Roccor 412 yd, Roccor â†’ Grebmar 95 yd, Grebmar â†’ arena gate 313 yd; every leg reached in both directions (DEC-021: Roccor before Grebmar). Getting there took four navmesh fixes (DEC-039): recast's 16-bit polygon vertex limit (cell 0.25 â†’ 0.35), the map's cell size/height matched to the mesh, the ledge/low-height filters and agent height, and the detail-mesh sampling (12 / 2) that had left near-duplicate vertices on shared edges. The bake receipt (`_work/world/brd/navmesh.json`) now reads 28,153 polygons / 27,976 vertices; a 0.03 yd weld stays as a guard (merged nothing).

**Doors** (`Fps.PackBuilder gameobjects` â†’ `_work/packs/fps-gameobjects`): 9 displays baked skinned with the door clips MSUIClient's GameObjectAnimationLaw names (146 Close / 147 Closed / 148 Open / 149 Opened), collision boxes and their DBC open/close sounds (Cell Door 6532/6533, Shadowforge Gate 6487/6488). `Door.cs` plays the rest and motion clips, follows the state with its collider, and opens on approach unless keyed, switched or held by an encounter (HUD-07 names the key).

**Data.** `data/episodes/ep1.json` legs 1â€“2 hold **the MMO's own spawns** (DEC-042, session 3): the 55 hostile map-230 spawns within 30 yd of the probe's entrance â†’ Gerstahn path, each standing as its own creature (the row is derived from the guid's entry; friendly Slaves 10116/10117 are left out), in seven rooms â€” the cell block beside the corridor is staged **off-route** (its 16 spawns are in the world, the bot does not walk it). Floor pickups per room (ENC-07), the arena gate as an authored placement of the Dark Iron portcullis at the chamber's 10 yd mouth (DEC-038). The Anvilrage Overseer 8889 joined the roster (Grunt, Strike 15580; display 8754 baked into `brd-creatures`, now 41 displays). `data/encounters/gerstahn.json` (DEC-043): health 2,000, Mana Burn as a 3-bolt fan (10 each, every 6 s), Shadow Word: Pain as a slow orb with a shadow field (10 / 6 / 6 per s, every 7 s), Psychic Scream as a push burst (8, every 12 s) that opens her cells (a Warden and a hound, her chamber's own spawns), Shadow Shield as a 6 s invulnerability that opens her kennel (a hound); three phases at 66 % and 33 %. Validators unit-tested (`EncounterTests`, `EpisodeTests`).

Per-room composition (ENEMY-03 and ENC-06 as observations, `Episode.Composition`):

| Room | Standing | Ranged | Melee | Closet | Rows |
|---|---|---|---|---|---|
| entrance-hall | 4 | 0 | 4 | 0 | Overseer Ã—2, Warden Ã—2 |
| detention-guardpost | 12 | 0 | 12 | 0 | Overseer Ã—2, Warden Ã—4, Bloodhound Ã—6 |
| detention-corridor | 5 | 2 | 3 | 0 | Warden, Torturer Ã—2, Guardsman Ã—2 |
| detention-kennel | 8 | 1 | 7 | 0 | Bloodhound Ã—6, Guardsman, Torturer |
| detention-cells (off-route) | 16 | 7 | 9 | 0 | Torturer Ã—7, Warden Ã—4, Guardsman Ã—3, Bloodhound Ã—2 |
| gerstahn-approach | 6 | 1 | 5 | 0 | Warden Ã—3, Bloodhound Ã—2, Torturer |
| gerstahn-arena | 1 | 1 | 0 | 3 | Torturer; closets Warden, Bloodhound Ã—2 |

The Detention Block is a melee dungeon in the snapshot (Wardens dash, hounds rush); its danger is numbers and pushes, and the Torturers stand behind them where the MMO put them.

**Runtime.** `EpisodeStage` stages every room at load (ENG-04); `FpsGame` places doors, spawns the boss with its runner, locks the gate once the boss is awake and the player is inside (never in front of a player outside), releases closets on cues, shows the boss bar (HUD-06, no portrait), drops the run's next weapon with the loot ceremony plus the Prison Cell Key on the death, unlocks the gate and saves the checkpoint; the gate is also the boss-door checkpoint (ENC-08). Bosses wake by sight (12 yd) or damage, never by sound.

**Route bot, run 5 on the real spawns** (`-- --m4-qa --seed=7`, run `_work/m4-qa/20260908-221320/`, log `_work/m4-run5.log`; injected input; 53 enemies staged; the bot paths room to room over the navmesh, fights what it sees, dodges tells):

| Room | Time | Kills | Damage taken | Deaths |
|---|---|---|---|---|
| entrance-hall | 27.5 s | 4 | 0 | 0 |
| detention-guardpost | 21.8 s | 9 | 0 | 0 |
| detention-corridor | 33.4 s | 16 (the cell block answered the shots) | 75 | 0 |
| detention-kennel | 23.1 s | 11 | 15 | 0 |
| gerstahn-approach | 240 s (timed out) | 8 | 15 | 0 |
| gerstahn-arena | 240 s (timed out) | 1 | 1,745 | 18 |

The four Detention Block rooms are clean at 106 s and 40 kills with 0 deaths on the MMO's spawns. At the gate (run 5):

| Rule | Measure | Result |
|---|---|---|
| ENC-08 / DEC-041 | die at the boss door to three hounds, respawn there with the loadout at full health | died 354 s, back at 356 s, 0.44 yd from the door checkpoint, same weapons and ammo, **health 100** (was 41 before DEC-041) â€” pass |
| ENC-03 | the boss wakes by sight and the gate closes behind the player | woke at 12.0 yd with the bot 5.4 yd inside the gate; "arena locked behind the player" the next tick (`gerstahn-gate-locked.png`) â€” pass |
| ENC-08 / DEC-041 | a death inside restarts the encounter and reopens the gate | **18 times**: "encounter reset after the player's death; the gate is open again", the bot re-entered, she woke at 12 yd, the gate locked again â€” pass |
| ENC-02 | phase 2 announced and its pattern seen | `gerstahn-p2.png`: "You will be interrogated!", the three fan bolts, the scream kit â€” seen |
| ENC-01/02/09 | the fight to her death, the drops, the unlock | **not reached in run 5**: the bot ignored the Torturer at her side and stopped dodging when her tell ended, so it died every ~13 s (17 deaths inside); the antechamber timed out before that because the bot kept firing at a caster it could see but not hit through the cell bars. Bot habits fixed for run 6 (adds first, keep moving 1 s past a tell, give up on an unhittable enemy) |

**Run 6** (`_work/m4-qa/20260908-222558/`, log `_work/m4-run6.log`; the first three bot habits in): the five rooms to the gate in 133 s with 48 kills and 0 deaths (the antechamber 13 s â€” the give-up habit ended the stalemate); the door death test passed again (health 100 back at 0.45 yd); the bot then reached **phase 3 within 27 s of her wake three times** (p2 at 13.6 s each time; `gerstahn-p3.png`: "Shadow Shield!", the bar greyed), the cells closet released 2 and the kennel 1 each time, and it died twice standing at arm's length from her (it never kept distance from a boss). On the third attempt her scream pushed it out of her sight and it fired at a wall for the rest of the 600 s budget, because a boss was engaged without a line-of-sight check. Room total: 10 kills (adds), 348 damage, 2 deaths inside, 3 resets. Two more bot habits and an ENC-03 safety net followed (kite a boss at 8â€“18 yd; walk back into sight of a boss you cannot see, logging bot/boss/gate positions; a locked gate that finds the player outside reopens). Run 7 is the check.

**Run 7 â€” Gerstahn dies** (`-- --m4-qa --seed=7`, run `_work/m4-qa/20260908-223927/`, log `_work/m4-run7.log`; all six bot habits and the gate safety net in; injected input): the six rooms in 431 s with 65 kills and 8 deaths, `LEVEL-01.pass` true.

| Rule | Measure | Result |
|---|---|---|
| ENC-01/02 | phases by health with a yell and a tell, each adding one pattern | on the killing attempt p1 at wake, p2 at 13.6 s ("You will be interrogated!", the scream, her cells released a Warden and a hound), p3 at 34.4 s ("Shadow Shield!", 6 s greyed bar, the kennel released a hound, 1.2Ã— cadence); 102 casts over the room â€” pass (`gerstahn-p2.png`, `gerstahn-p3.png`) |
| ENC-02 / DEC-043 | a boss fight is 45â€“90 s | wake 374.9 s â†’ death 429.1 s: **54.2 s** with the wand alone â€” pass |
| ENC-03 | the gate locks behind the player and opens on her death | locked on every entry; `gateOpenOnDeath` true (`gerstahn-dead.png`) â€” pass |
| ENC-08 / DEC-041 | deaths inside restart the fight; the gate never keeps a living player out | 7 deaths inside, 8 resets, each re-entry re-locked; the safety net reopened the gate whenever the kiting bot backed out past it ("the player is outside the locked gate; reopened") â€” pass |
| ENC-09 | one weapon from the seeded pool plus the key, the ARPG ceremony, touch to collect | `dropsOnFloor` weapon-bow + key-prison-cell (seed 7's first drop is the bow); `heldAfter` bow + wand, `keys` prison-cell-key, `gateOpen` true â€” pass |
| ENC-08 | the checkpoint after the kill | saved on her death (`SaveCheckpoint` in `OnBossDied`); not exercised further in this run |

What the run also says: the bot's kiting band (8â€“18 yd) took it back out through the gate mouth several times per attempt â€” the safety net handled it, but the bot should kite away from the gate, not through it (handoff). With the wand alone the fight is winnable but punishing for a bot (7 deaths inside before the kill: the fan and the closet Warden's dash at close range); Nico's play decides whether DEC-043 needs another pass. The Detention Block on the MMO's spawns takes the bot 133 s to the gate; the whole leg, deaths included, 7.2 min.

Three earlier runs stopped at the gate for fixture reasons fixed in turn (the boss woke on a player outside â€” detection 30 yd; then by the room's gunfire â€” bosses now ignore sound; then because the bot shot her through the open gate â€” bosses are engaged only inside); run 4 found the missing encounter reset (DEC-041).

M4's route, gate, death, reset, phases, drop and unlock are **verified for fixtures** (run 7). Not yet in M4: the switch doors (ENC-04 asks for two by the episode's end; none on legs 1â€“2), secrets (ENC-05), the ammo-budget column per room, real play (needs Nico). The HUD changed under Nico's notes during this milestone: eye 2.2 yd, no portrait (DEC-040), then the three-region layout (DEC-046).

## Not yet started

### Session 4 â€” M4 interaction additions

**Implemented:** E-use on real source button displays, linked switch-door opening, secrets counted once independently of cache capacity, per-room budget estimator (`AmmoBudget`, direct primary damage at 50% hit rate; no splash credited). Authored button placements are DEC-048. Two first secrets are Supply Room and the off-route cells. Source gameobjects remain unchanged in the snapshot.

**Verified for isolated fixtures:** `--interactions-qa --seed=7`, `_work/interactions-qa/20260908-233657/interactions.json`, build MVID `f870f465-aa8b-4eea-8dc8-278aee08794e`, injected positioning followed by the actual use action: 2/2 buttons activated and linked doors open; 2/2 secrets discovered, navmesh proximity 0.38 / 0.33 yd, player remained on the floor. Run 1 found the Supply Room cache below/outside walkable space; run 3 corrects it. This fixture does **not** establish the walked secret route or discoverability. Source-model framing of the Portrait needs a front-view capture. Core tests: 88 passed. No new player acceptance.

M4 per-room ammo budget (intended weapon is the free starting wand, ENC-07; the other floor supplies are retained for backtracking after a boss):

| Room | Wand Magic Power cost | Floor supply | Creature drops |
|---|---:|---|---|
| entrance-hall | 0 | 10 Shots; health | Overseer/Warden roster drops |
| detention-guardpost | 0 | 10 Shots; health | Overseer/Warden roster drops; hounds none |
| detention-corridor | 0 | 10 Mana + 10 Shots | Torturer Mana, Guardsman Shots, Warden health |
| detention-kennel | 0 | 25 Shots; health | Torturer Mana, Guardsman Shots; hounds none |
| detention-cells (secret) | 0 | 25 Mana + overheal | Its own roster drops |
| supply-room (secret) | 0 | 25 Mana + overheal | None |
| gerstahn-approach | 0 | 25 Mana + armor | Its own roster drops |
| gerstahn-arena | 0 | None | Boss weapon + Prison Cell Key; closets' roster drops |

All M4 fights have an unlimited intended weapon, so finite supply covers the intended cost. This is a planning column, not a finite-weapon clear measurement; later rooms require separate budgets and application-path clears for every possible drop.

M5â€“M7 encounters, M8 shell.


## Session 4 â€” M5 first measured route (provisional)

**Implemented:** Roccor source spells and ground-only Burst, exported patrol, MLIQ liquid bake/render and fractional 30/s lava damage, leg 3 on its own snapshot identities. **Verified for fixtures, limited:** `_work/m5-qa/20260908-234911/route.json`, seed 7, injected application route input, 11/11 route rooms, entrance through Roccor in 372.8 s (6:13 rounded), one death. Gerstahn successful fight 53.7 s; Roccor 41.5 s. The run predates patrol integration and gate half-plane correction; it does not establish the final M5 acceptance. Captures include `roccor-dead.png`. The small boss-time shortfall and gate behavior are being addressed. **Player accepted:** no.

Core: 91 tests passed after staff channel/patrol additions (channel damage and Mana accounting; ground-only Burst; lava 90 damage in 3 seconds). Client builds. Source liquid bake reports 11,680 quads; this is bake evidence, not player lava-contact verification. M6 `grebmar.json` and three route rooms are authored but not yet measured. M7/M8 remain outstanding.


## Session 4 â€” owner source correction (DEC-058..061)

**Implemented:** 400-HP first boss, three source-spell attack deliveries, caster hold band, Warden net/charge, Torturer fan/orb, moving jumpable ground wave, NPC hand equipment including explicit owner staff override, source spawn display/facing preservation. Removed Gerstahn's authored gate and closet triggers; her five source creatures stand from the start. Removed four other copied arena/kennel gates. Open rooms checkpoint at authored approach positions without physical barriers.

**Verified for fixtures:** 104 core tests pass, client builds. `_work/chamber-qa/20260909-014524/source-placement.json`, build `aaf80fab-0b29-4b7a-a4d2-d0fc79fe940d`, seed7, ordinary episode staging frozen before AI and injected inspection camera: guids47250â€“47254 all match source entry, display, position (+0.2yd settle allowance), facing; equipment counts1/1/2/0/0; Gerstahn door count0. `source-chamber.png` sent to Nico. This establishes initial staging, not live combat or exact lighting parity. The copied-gate removal elsewhere followed this fixture and requires route evidence.

**Source key evidence:** read MPQ `DBFilesClient/Lock.dbc` through Fps.PackBuilder inspect-client into ignored `_work/audit-lock.dbc`: lock699 requires item11140 (Prison Cell Key), lock680 item11000 (Shadowforge Key). Snapshot Cell Doors use699; Shadowforge gates use680. No key opens a fabricated Gerstahn barrier. Key stays held for later source-cell use.

**HUD/weapon correction implemented (DEC-060):** raised bottom name, plain grey source stone top backing, four-second wand alternate recovery/countdown, fifteen seeded fixed named-item alternate profiles. Chamber capture verifies name clearance and absence of top trim. Core verifies cooldown survives switching, blocks precharge, and leaves primary firing available; selected profiles preserve primary budgets. Live cooldown/profile presentation fixture pending.

**Previous isolated route evidence, now historical:** M6 `_work/m6-qa/20260909-001912/route.json` 105.2s/one death; M7 `_work/episode-qa/20260909-004935/route.json`108.3s/no deaths, Gorosh49s, exit106.3s. Both preceded this source correction. The full entranceâ†’Ring run is being remeasured; no completed full-episode result exists yet.

**Player accepted:** no. Earlier Gerstahn gate/closet fixture claims are superseded by the owner's source correction, not carried forward as acceptance.

## DEC-063 source motion and combat / DEC-064 lag diagnosis

**Implemented:** refreshed read-only vmangos snapshot2026-09-09T02:04:41Z; source per-guid waypoint paths, waits/facing, wander radius, walk multiplier, formation offsets and aggro group flags. Normal rows20â€“40HP at10damage/0.4s wand refire; Warden60, elemental100, heavy/brute270â€“360. Ordinary attacks18â€“30, heavy35â€“45. 106core tests pass; client builds without warnings. Updated73available-weapon room ammo budgets report zero deficits; planning only.

**Verified for limited fixtures:** movement run `_work/movement-qa/20260909-022055/source-movement.json`, seed7/build9dddb180-cc61-4708-a7cc-36863b9511b0:16/16movers displaced during35s, source wanderers stay within5yd. This is not proof of every complete loop:45898andfollowers bunched after3.8yd; subsequent colliding stair-step fix requires remeasurement. Run021819 predates idle-body collision correction.

**Lag diagnosis, actual Quadro RTX4000,1920x1080,seed7,ordinary scheduling,vsync off:** `_work/profile-qa/20260909-022345/frames.json` baseline78.31msmedian/148.17p99,GPU4.25ms,5501draws. AI-disabled17.8ms; animation-disabled9.4ms. After path caching/source occlusion `_work/profile-qa/20260909-022708/frames.json`:5.826msmedian/11.956p99,479draws. After stationary-body/never-visible-animation fix `_work/profile-qa/20260909-022843/frames.json`:4.409msmedian/8.044p99;wand firing4.318ms/8.714p99. Each diagnostic phase1ssettle+4ssample, cumulative subsystem exclusions. These are entrance diagnostics, **not ENG-03 arena acceptance**. Full1440pstress measurement pending.

Full route run3 reached Grebmar death at about477s but stalled approaching Ring; interrupted without a completed result. Run4 interrupted after early rooms for source movement corrections. Neither is a full clear.

**Player accepted:** no.


## Latest verification and manual-play handoff (DEC-063â€“065)

**Verified for fixtures:** source movement `_work/movement-qa/20260909-024038/source-movement.json`, fresh packs, seed 7, build `c2f39402-8ca7-43b8-916c-ac4742e75fce`: 16/16 movers; patrols visit at least three corners in 35 s. Guids 45924/91100/91101/45898/90867/Roccor visit 9/8/9/13/8/10 corners. Source wander stays within its 5 yd radius. This supersedes the weak displacement-only result; full loop and formation leader replacement are not verified. Movement screenshots have a camera timing issue and are not visual acceptance.

**ENG-03 verified for workload fixture:** `_work/performance-qa/20260909-023411/frames.json`, build `64c086c3-a6e4-4e9b-9926-05823acbd630`, seed 7, 2560x1440, Quadro RTX 4000, Forward+, ordinary scheduling, vsync disabled for measurement; eight source wave actors plus champion with fixture durability and 64 replenished colliding source-kit projectiles (minimum observed 61). Five seconds warmup, 30 seconds measured, 6779 frames: median 4.103 ms, p95 6.267 ms, p99 7.147 ms. Four frames exceed 16 ms, maximum 48.486 ms: ENG-04 zero-hitch condition remains open. Capture `ring-workload.png` sent. Normal play retains vsync.

**Presentation fixtures:** `_work/presentation-qa/20260909-024121/results.json` passes on fresh packs, seed 7, build c2f39402: ground wave hits grounded player and misses jumping player; lava 30 damage over 60 ticks; 25 voice checks including 16 race/sex combinations; BRD music kit 2539 playing. `audio-decoding.json`: 1729 decoded, pass. Menu, portrait, cooldown, staff-super and lava captures retained. `wand-cooldown.png` inspected: name clear of eagle caps, grey top backing, four-second RMB countdown. Particle presentation still needs player review.

**Interaction fixtures:** `_work/interactions-qa/20260909-024153/interactions.json`, same fresh packs/build, five cases pass: two real switch interactions and three secret counter increments. Injected positioning and nav proximity establish interaction wiring, not walked secret accessibility. Ring exit is excluded and still requires the complete event/run.

**Clean output build:** `_work/fresh-build/compile-receipt.json` completed true, every stage exit 0, about 53 s. Own MPQs plus sibling ARPG projects, no SQL/SSH or existing output packs. Compiler, core tests, client, world, UI, item, gameobject, spell, creature and navmesh stages completed. Subsequent fixtures boot those packs. This is a clean-output build on the development PC, not physical fresh-PC acceptance. Core 106 tests pass; source audit `--all` passes 206 paths. No git metadata is present for a staged audit.

**Interrupted full run, not a completion:** `_work/episode-qa/20260909-024250/`, seed 7, fresh packs, 2560x1440, build c2f39402. Gerstahn dead at 147.4 s including one death; successful duel 16.1 s, 40 landed wand hits, casts 14033/14032/13704 = 4/3/2. Entered Roccor arena around 203 s, then bot waited without acquiring the moving boss. Owner requested manual play; owned bot processes were stopped. No full-episode total or full-run performance receipt exists.

**DEC-065 implemented and build/boot verified:** co-located floor cards now occupy separate billboard slots, ordered by kind/id, using a shared anchor and bob clock. World depth and original collection volumes remain. Client builds with zero warnings/errors. `_work/normal-play.log/.err`: normal game boots, Quadro RTX 4000, vsync Enabled (play), 21 rooms, 75 enemies, 7 doors, 225 pickups, no startup errors. No QA flags, default non-scripted controls. No automated gameplay was run after the owner asked to play. Pickup visual behavior and user controls await player feedback.

**Player accepted:** not granted. Full Episode 1, every-drop room clears, walked secrets, source kennel gate audit, and remaining hitch/lighting issues remain open.



## DEC-066 â€” sight response, reliable wand RMB, scarce supplies and subdued primary

**Implemented:** all ordinary roster rows and Gerstahn/Roccor/Grebmar have 40 yd sight detection with world LOS still required; source positions/motion unchanged, ranged enemies retain their firing bands. Ring remains event-triggered. Wand secondary uses click-to-start AutoCharge: fires once after 0.8 s even if released early, four-second recovery, no holding to repeat or cooldown input queue, switching cancels a pending charge. Fast raw mouse presses are latched for the next physics tick. HUD charge fill persists after a tap. Other charged weapons retain their hold/release behavior.

Basic wand retains kit 7268, 10 damage and 2.5/s. Travel/impact scale 0.3, impact duration 0.22 s instead of 1.2 s; muzzle energy 0.54 instead of 6; camera kick 0.15 instead of 0.4, weapon kick 0.18 instead of 0.45. Source colors are retained at much smaller visual coverage; no generic effect replacement. Source 5019 was inspected but has visualId 0, so it was not substituted.

Floor supplies reduced **225 to 70**, removing 80 automatic budget caches and repeated bundles. One ammo pickup per kind per room, small in corridors/large at bosses and secrets; one ordinary health pickup or two in boss rooms. Authored armor and secrets retained. Roster drop entries **24 to 8**: ranged suppliers/heavies retain one small cache, ordinary melee and hounds drop nothing. Weapon pickups still give large ammo. Ammo caps and weapon damage/cadence unchanged. `tools/budget-episode.py` no longer funds deficits or adds placements: 73 reports, 20 finite-only shortfalls at conservative 50% accuracy without carry-in. These report the need for reserves/other held weapons/the wand, not a gameplay failure or proof of completion. LEVEL-02 now explicitly includes the starting wand fallback under the owner's scarcity request.

**Verified for core/data fixtures:** 110 tests pass, including taps for all three wand item profiles, no held auto-repeat, recovery across switching, canceled charge on switching, ordinary hold/release preservation and sight waking at 35 yd but not through occlusion or beyond 40 yd. Client builds with zero warnings/errors. Source audit --all passes 206 paths. Receipt `_work/feedback-qa/20260909-030625/receipt.json` records artifact hashes and evidence boundaries.

**Application/visual/player verification:** pending. No bot, gameplay QA, screenshot, restart or injected user input was performed. Nico's existing game still runs the previous loaded build; changes take effect on reopening. Therefore no claim that the RMB symptom or appearance is player accepted, and no new route time/performance acceptance. Full Episode 1 remains unfinished.


## DEC-066 manual boot authorized and launched

Nico explicitly requested booting after changes so he can test. No prior Godot instance was running. Launched the latest normal-play client, owned wrapper PID 40188, plain --path godot, no QA/bot flags, fresh-build FPS_WORLD. Logs: `_work/normal-play-dec066.log/.err`. Startup confirms Quadro RTX 4000, vsync Enabled (play), source world and presentation packs. The previous statements that the current game still has the old build are now historical. Leave controls to Nico; no bot authorization was granted. Player acceptance remains pending.


## DEC-067 â€” unlimited green starter gun, owned ammunition and lamp correction

**Implemented:** start weapon replaced with `starter-blunderbuss`, slot 1, real Percussion Shotgun 15323 from the read-only vmangos catalog: quality 2 (green), item level 50, required level 45, ItemDisplayInfo 28557. Source MPQ model `Firearm_2H_Shotgun_B_01`, 218 triangles, source texture. Primary six 5-damage pellets, 8-degree spread, 1.4/s, unlimited; secondary click autocharges 0.35 s then fires twelve pellets with four-second recovery. Stronger finite blunderbuss/bow/two staves remain the four seeded boss upgrades. No starting wand or torch remains in the gameplay table. Ordinary 20â€“40 HP mobs take 1â€“2 fully landed starter blasts; actual pellet hit/room/boss timing needs manual play.

Ammo eligibility now follows owned finite weapons. The unlimited starter does not unlock Shot. Authored floor ammo stays invisible and non-monitoring until an applicable weapon is held, and relocks after checkpoint rollback. Enemy ammo drops are omitted while that kind has no owned consumer. Core collection also rejects unearned ammunition. Normal new run: 70 authored pickups, **26 active**, 44 dormant ammo pickups. Health, armor and secret contents remain.

**Lamp diagnosis and implementation:** the earlier world bake and fresh bake contain the identical darkironlight01 GLB hash `4c78ebf538e4ec1aee7ae66100be9d8fda5429ecfb1302d78d43d034973cd9c0`. Its source unlit opaque texture `3a4ba80c9f8c553d9eeb6c87a45cf94a4348a4c0c6168fef59f803167b636ece` is a detailed 128x256 crystal/casing, inspected directly; not a blank texture or missing alpha. DEC-047 was an insufficient visual fix: the shader multiplied the entire unlit surface by 3, risking clipping and making its rectangle more obvious. DEC-067 leaves source ALBEDO intact and adds emission only above source luminance 0.7â€“0.95, at boost 0.8; bloom remains enabled. This is a targeted correction, not a claim that the owner's visual symptom is accepted or fully resolved.

**Verified for core/build/boot fixtures:** 111 tests pass, including unlimited cadence, charge/recovery, five-slot/four-drop order, source identities, new starter hit bands and all three ammo-kind ownership/collection/rollback cases. Client builds zero warnings/errors. Model pack 78 assets, UI/audio pack 1794 assets, zero required missing; build logs `_work/starter-items-build.log` and `_work/starter-ui-build.log`. Source audit 206 paths passes. Receipt `_work/starter-feedback/20260909-032131/receipt.json`. First pack refresh refused replacing different content; rerun with --force against explicitly verified ignored workspace pack paths succeeded.

**Manual boot:** no prior Godot process was running. Owned wrapper PID 56232 launched normal play with fresh-build FPS_WORLD, no QA flags. `_work/normal-play-dec067.log/.err`: Quadro RTX 4000, vsync Enabled (play), all packs, starter gun model/camera and ammo None; no startup/shader errors observed. The final later rebuild only changed null-safe startup logging; the running gameplay/shader behavior is identical. No inputs were injected or bot run. Lamp appearance, starter feel and ammo pacing remain for Nico's review. Full Episode 1 timing and player acceptance remain outstanding.


## DEC-068 â€” responsive HUD, normal play boot

Owner screenshot shows portrait/attacks stranded above the bottom and attacks left of center after maximizing. Code confirms StatusBar laid out its children only in _Ready, while ViewModel already handled viewport SizeChanged. The HUD is a sibling of ViewModel on the canvas; it was not parented to recoil. Added viewport SizeChanged handling: scale the three regions consistently, place portrait at bottom-left and attack root at horizontal center with a fixed scaled bottom margin. Mode cells rebuilt after weapon switching use the original layout height, avoiding double scaling. Top-left arsenal scales with the same factor.

**Implemented/build verified:** client zero warnings/errors; core unchanged since 111-test pass. Normal play reopened, `_work/normal-play-dec068.log/.err`, no QA/bot flags, fresh-build FPS_WORLD. Startup logs emit viewport/portrait/attack coordinates on each resize. No injected gameplay or automated resize was performed. Player resize/recoil visual acceptance remains pending.

**Lamp still open:** Nico's new screenshot shows a rectangular yellow lamp after DEC-067. Do not claim its visual issue fixed; highlight-only emission was insufficient. Source model and texture were verified identical across builds, but presentation still needs investigation. Unlimited green starter and owned-ammo rules remain. Full Episode 1 is still unfinished.


## DEC-069 â€” immediate trigger audio and physical gun presentation

**Diagnosis:** authored gun primary/secondary used hunter Scatter Shot 19503/Aimed Shot 20904 presentation. The 19503 kit's travel effect365 is the same fireball model as spell133. Pellet damage was instant, but the first three pellet rays each displayed that travel model and delayed impact sound until arrival. The kit has no cast sound. Moreover WeaponRig.PresentCast returned when HasVisual(cast) was false, discarding valid sound-only casts. Spell3018 has physical/no travel effects but binds **BowRelease1146**, so merely changing the spell would still give the wrong firing sound.

**Implemented:** every base/named fire mode has explicit FireSoundKitId, played once per shot (or beam presentation pulse) from a bounded eight-player listener-relative Combat pool. All selected sound variants preload during boot. Guns bind SoundEntries **1148 GunRelease**, bows **1146 BowRelease**, staves their inspected source cast sound. Cast visuals are silent to avoid duplicate firing sounds and no longer gate audio. Hitscan without a travel visual presents the actual hit immediately; no phantom travel timer, no impact on a miss, one impact sound per pellet blast. All gun modes now use physical kit3018; their charged slugs retain their existing gameplay but have no magical missile art. Starter spread 8â†’3 degrees / secondary10â†’5, damage30/60 and cadence unchanged. Its medium-range usability still needs manual assessment.

Named profiles are deliberately authored adaptations. A seed chooses a source item and its fixed profile; it never rolls arbitrary spells. Guns share family primaries and have penetration/heavy-slug/wide-blast alternates. Current mapping: [WEAPON-PROFILES.md](WEAPON-PROFILES.md). This explains design choices, not vanilla item powers.

**Verified for core/source/pack fixtures:** 111 core tests pass. Client/compiler builds zero warnings/errors. Source SoundEntries read from own MPQs into ignored `_work/soundentries-audit.dbc`; GunFire01/02/03 durations1.588/1.498/1.939 s and BowRelease variants0.433/0.355/0.563 s decode. Refreshed UI/audio pack1806assets, zero required missing,674source sound kits. Static pack audit confirms all43base/profile modes bind baked sound kits. `_work/weapon-audio-build.log`; `_work/weapon-audio/20260909-033429/receipt.json`. These are not heard-in-play timing/feel acceptance. No bot or input injection.

**Open:** lamp still rectangular in DEC-068 owner capture; do not call it fixed. Full episode clear, timing and player acceptance remain outstanding.


## DEC-069 manual boot

Normal play launched with a new owned wrapper (verify current process before any later operation), logs `_work/normal-play-dec069.log/.err`, fresh-build FPS_WORLD, plain --path godot. No bot or injected gameplay. The transient m0 diagnostic observed earlier was not launched or operated in this task and exited before normal boot. Source audit now passes 207 paths. Player audio/weapon feel acceptance remains pending.


## DEC-070 â€” enemy silhouettes, quieter CC0 action layer, normal play

Owner feedback: reduce the common sphere attacks, add several copyright-free fast FPS tracks beneath BRD audio, and launch again. General enthusiasm is recorded, but no milestone/player-acceptance blanket is inferred.

**Implemented:** Wardens retain Shield Bash charge and now display their actual Hooked Net 14030 missile (effect618, `Spells\Web_Missile.m2`) without an orb overlay. Torturers fire three narrow ARPG shadow darts (16 yd/s) and a separate 80-degree, 18 yd shadow ground sweep (11 yd/s, one-second tell, 20 damage; jump/sidestep). Gerstahn Mana Burn fan uses narrow blue bolts while her slow explosive purple orb remains. Guardsman ground arcs, hound rush/bites, fireguard rockets/lobs and other source creatures remain. No ordinary roster row carries an orb accent. Source spells, HP, starter damage and fire rate unchanged. Ground tells now face the actual wave direction. New narrow bolt uses the locally borrowed ARPG tapered trail; actual projectile physics owns its lifetime.

**Music:** three CC0 tracks: Heavy Battle 2 (MintoDog), Megasong (Emma_MA), The Hunt (Sudocolon). Independent Action music volume/off; default18%, base-12dB, nominally8dB below BRD. Three-second fades, shuffled full playlist/no immediate repeats, pause with menus, stop at tally. Original BRD music remains. Manifest hashes and optional downloader keep audio ignored; no game network. Details/licences: [ACTION-MUSIC.md](ACTION-MUSIC.md). All files verified and preloaded/decoded on normal boot:83.03/224.26/173.59seconds. Listening/transition/mix acceptance pending.

**Verified for fixtures:**111 core tests pass, client builds zero warnings/errors. Pack audit confirms source net model. Downloader verifies all three cached hashes. Normal boot logs Quadro RTX4000, vsync Enabled, source music2539, all three decoded tracks, load2237ms, seed639245228719940264,21rooms/75enemies/70pickups/26active. No boot stderr. Evidence: `_work/enemy-music-feedback/20260909-035617/receipt.json`.

**Manual game launched:** wrapper37268 (verify current process before later action), `_work/normal-play-dec070.log/.err`, fresh-build FPS_WORLD, plain --path godot; no QA/bot/injected controls. Audio preference directory initialized for saving volume. Do not interrupt or drive Nico's game. No new route time or player acceptance. Original full <=1200 s run remains unfinished; lamp issue and earlier open items remain unless independently resolved.

DEC-070 final audit: source tree211paths passes; final client build zero warnings/errors. Running game contains all gameplay/music changes. The only subsequent code change ensures the audio preference directory exists on future fresh boots; that directory was also created now for this run, without altering existing profiles or restarting the player's game. No new input was injected. Normal boot has no stderr; music remains menu-paused until Nico enters play.

## DEC-071 â€” complete opening packs, room-wide sight, red damage flash, firing audio

**Owner requests:** more/all source spawns in the starting run; enemies seeing the player across a room should approach; whole-screen red flash on damage; make bow/staff firing sounds work well. Standing instruction: boot after changes, no route bot or injected controls.

**Source result:** opening coverage requires149 hostile actors including Gerstahn. All149 now staged exactly once with roster coverage, source coordinates/display/equipment/facing and motion. Restored87 omissions:19 main hall +68 adjoining galleries/cells/patrol/pack members. Coverage takes the Detention opening source-floor footprint and adds crossing patrols plus transitive source formation members. Source export2026-09-09T02:04:41Z unchanged. `tools/audit-opening-spawns.py` validates against snapshot, not just against a hand-picked list; manifest `data/episodes/ep1-opening-coverage.json`. Evidence `_work/spawn-audit/opening-coverage.json`, restored guids in `restored.json`/`restored-opening.json` there. The latter file records initial audit assignment; final room membership is ep1.json. Northern/southern galleries have separate off-route room records, no invented ammo caches. Gerstahn remains her complete original five actors47250..47254; no other mobs were added to her reset membership. Friendly slaves/quest prisoners remain excluded from combat. This certifies the defined opening footprint and crossing packs, not legs3â€“5 or allBRD.

**Sight/pursuit:** authored detectionRange0 means no distance cutoff on unobstructed sight. Ordinary rows and three open-room bosses use0; positive explicit encounter ranges still work. Idle queries stagger over100ms, with stationary idle physics still skipped after a blocked sight result. Acquisition immediately produces chase/attack intent. Melee closes; ranged closes to the existing firing band; no wall bypass and attack tells remain. Ring is still event-spawned. Tests cover visible120yd pursuit, blocked sight and explicit constrained ranges.

**Damage flash:** replace four edge rectangles with red across the entire viewport, centre included; peak alpha0.38, linear fade0.3s; refresh rather than accumulate on repeated hits. Uses the existing actual-player-damage funnel. Reticle draws above tint. Implemented/build verified; visual acceptance is pending.

**Weapon audio:** audited all43 base/item-profile modes and every selected source variant. BowRelease1146 (.355â€“.563s), FireCast1484 (.8s), MagicCast1641 (.829s), IceCast2559 (.8s), NatureCast2561 (.66s), FrostNova3076 (1.791s), GunRelease1148 (1.498â€“1.939s). Immediate player firing playback already applies to all modes. Lightning now uses one dedicated voice while paid beam ticks continue; no new stacked audio on each0.3s visual pulse. Sound ends within100ms after release/out-of-mana/switch/pause. `_work/spawn-audit/weapon-sounds.json`; listening/quality still Nico's review. No claim of a heard test for unearned weapons.

**Verified for fixtures:**113 core tests pass, zero build warnings/errors, source gate213paths pass;149/149 opening completeness (no missing/duplicates/missing roster). Two initial regression failures caught adjoining packs being incorrectly assigned to Gerstahn's metadata; fixed by separate gallery rooms, preserving original chamber/reset semantics. Per-room budget recalculated:75 available-weapon cases,23 finite-only shortfalls; no extra supplies added. Unlimited basic gun remains fallback; no new route-time guarantee.

**Normal play boot:** wrapper37956 (verify live process before later operation), plain --path godot, fresh-build FPS_WORLD, `_work/normal-play-dec071.log/.err`. No prior game was still running at launch. Startup2236ms, seed639245242190847230,23rooms/162ordinary staged enemies/7doors/70pickups/26active,vsync enabled. Logs show Nico entered and fired; no bot/input injection. Leave this game alone for Nico. Detailed receipt `_work/spawn-audit/20260909-041912/receipt.json`. Original <=1200s full episode and performance under this larger population remain unverified; only Nico grants player accepted. Known lamp issue remains open unless independently resolved.



## DEC-072 — speed options, source torch transparency, secondary recovery, first staff

**Owner request:** everyone moves20–30% faster, adjustable5% steps; entrance lights still yellow squares; many RMB attacks fail; first boss should drop a staff. Standing instruction: boot for manual play, no route bot.

**Implemented:** Options “Everyone's speed” minus/plus,0–50% in5% steps, default+25%. Player baseline9→11.25yd/s and enemy combat, dash, source patrol and formation speed scale together. Horizontal StopSpeed/AirWishCap scale; jump, gravity, projectiles, attack cadence/tells unchanged. Saves movement/boostPercent in existing fps-options.cfg; updates immediately. Fixtures remain baseline0 unless explicitly exercising boost. No profile deletion.

**Secondary fixes:** all9 base/named Charge secondary rows use click-to-charge automatic release at authored delays (previous short clicks silently cancelled on six named guns/bows plus the family base). Beam remains held. RMB has priority over primary while held/charging, preserving power for the super; no recovery click queue. Action icon shows LOW/red cost when short, with lightning checking1Mana rather than a full second's cost. Fixed actual beam debt bug: failed empty ticks formerly accumulated drain forever, potentially blocking later refills. Failed ticks now leave fractional consumption unchanged. Charge/cooldown/ammo costs retain authored values.

**First boss:** RunState moves the first staff in its seeded permutation to index0; Gerstahn always drops Fire or Frost Staff, chosen by seed. Remaining3upgrades preserve their relative order, no duplicate/lost weapon; item profiles remain seeded. This overrides unrestricted first-drop ENC-09, not source item identity.

**Torch root cause and rendered fix:** earlier diagnoses inspected DarkIronLight01, but the entrance uses WORLD/GENERIC/PASSIVEDOODADS/LIGHTS/TORCH.m2 (51placements). Its blend2 yellow texture cd2d56b029143af2 has alpha0–153. Godot imported this external-texture material as opaque before texture binding, dropping the source transparency. Local Borrowed/RegionPack restores wowBlendMode extras and stores metadata, VanillaWorldMaterials uses it. Also restores cutout/additive source modes consistently. No ARPG/MSUI reader or source pack edits. Before static render log says depth_draw_opaque; after says depth_draw_never with source alpha. Paired1920×1080preview captures show the background entrance torch's hard rectangle gone and cage/edges visible. Isolated render duplicate/camera inspection only, no gameplay bot. First sandbox render launch crashed before startup; elevated diagnostic succeeded, final shader/boot stderr empty. This is fixture visual verification, not player acceptance or a full-world visual audit.

**Verified for fixtures:**118core tests pass, client0warnings/errors, source gate215paths pass. Allbase/named secondaries emit ononeclick withavailableammo (held Beam tick), all3lightning profiles recover after20seconds emptyhold/refill,100seeds preserve staff-first unique drops, all11speedsteps meet direction speed targets and preserve jump velocity. Existing hold/release grammar retained and tested explicitly. Evidence `_work/speed-secondary-lamps/receipt.json`, `torch-before.png`, `torch-after.png`, `_work/torch-before.log`, `_work/torch-after.log`. Options interaction/saving, movement feel and live secondary presentation await Nico. Original full<=1200sEpisode1 and larger-population performance remain unverified. Only Nico grants player accepted.



## DEC-072 — adjustable speed, torch transparency, secondary recovery, first staff

Owner requests: shared20–30% speed boost in adjustable5% steps; fix yellow-square lamps; fix failing secondary attacks; Gerstahn should drop a staff. Standing instruction: boot normal play for Nico, no route bot.

**Implemented:** Options “Everyone's speed” minus/plus,0–50% in5% steps, initially+25%. Baseline9 becomes11.25yd/s. Horizontal player tuning and enemy combat/dash/patrol/formation speed scale together; jump/gravity and authored attack/projectile/tell clocks remain unchanged. Saves movement/boostPercent in existing fps-options.cfg, applies immediately. Static fixtures default0; profiles preserved.

All9 base/named Charge secondary rows now start from one click and release automatically at the authored delay. Lightning stays held. RMB takes priority over simultaneous LMB/pending charge, preserving power for the super. Recovery clicks do not queue. Action icons show LOW/red cost when insufficient; lightning threshold is1Mana rather than a full second's drain. Actual lightning bug fixed: failed empty ticks accumulated unpaid drain, blocking later refills. Only paid ticks now advance consumption. Costs/cadence/recovery unchanged.

Gerstahn gives the first staff in the seeded four-upgrade permutation, moved to first place. Remaining3upgrades retain relative order, no duplicates/missing drops. Item profiles remain seeded. Overrides unrestricted first-drop ENC-09.

**Torch diagnosis verified:** previous fixes inspected DarkIronLight01, but the entrance uses WORLD/GENERIC/PASSIVEDOODADS/LIGHTS/TORCH.m2 (51placements). Source blend2 yellow glow cd2d56b029143af2 has alpha0–153. Godot's import discarded transparency before the external pack texture was bound. Local Borrowed/RegionPack restores wowBlendMode extras, and VanillaWorldMaterials consumes the metadata. Restores cutout/additive modes consistently too. No sibling/source-reader or pack changes. Before rendered as depth_draw_opaque; after alpha with depth_draw_never. Paired1920×1080static preview shows the background entrance torch rectangle removed and its source edges/cage visible. Preview duplicates one prop and aims a diagnostic camera; no gameplay bot. Initial sandbox launch crashed before startup; elevated render succeeded; corrected render stderr empty. Player visual acceptance remains pending.

**Verified for fixtures:**118core tests pass, client0warnings/errors, source gate215paths pass. Every base/named secondary emits after one click with available power;3lightning profiles recover after prolonged empty hold and refill;100seeds preserve staff-first unique drops; all11speed steps meet direction speed targets and preserve jump velocity. Options feel/saving and live secondary presentation await Nico. Original full<=1200sEpisode1 and larger-population performance remain unverified. Only Nico grants player accepted.

Evidence `_work/speed-secondary-lamps/receipt.json`, `torch-before.png`, `torch-after.png`, `_work/torch-before.log`, `_work/torch-after.log`. Normal game launched with owned wrapper81828 (verify live process before later operation), plain --path godot, fresh-build FPS_WORLD, `_work/normal-play-dec072.log/.err`. No prior Godot instance remained. Nico is already interacting; leave controls/game alone. Boot details appended below.


DEC-072 normal boot receipt:2363ms, seed639245253966567394, Fire Staff > Bow > Blunderbuss > Frost Staff, shared+25%/11.25yd/s,23rooms162enemies7doors70authored26activepickups, vsyncEnabled, empty stderr. Nico is interacting; leave this instance alone.


## DEC-073 — Roccor pressure, readable support, other boss variety, additive rings

Owner requests: Roccor too easy/melee plus one short fireball; separate overlapping adds, support about8–10shots with slow fireballs; boss large fireball every3seconds, charge then delayed escapable explosion, shockwave; use Spell Creator and apply concept to other bosses. Follow-up rejects opaque rings: use proper alpha/additive effects. Standing boot after changes, manual controls, no route bot.

**Implemented:** Roccor2700HP unchanged. P1 large Flame Shock13729 rocket at15yd/s,every3s,0.65s tell,32direct/4yd22splash,large orange orb; plus source Earth Shock13728 charge every12s,0.75s tell,locked destination,2.2xplayer dash/max2s. Stop at destination/collision/time limit; fresh stationary1.25s countdown then7yd45damage burst. No dash contact damage; this explosion affects airborne players. P2 adds actual grounded-only22yd Ground Tremor6524 wave at12yd/s,26damage,1s tell. P3 cadence1.2x. Sequential cast queue defers casts due during a charge; it cannot replace the escape tell. Numeric values are authored targets.

**Support:** snapshot near47899 revealed omitted original guids45909,90707,90812,90862; restored in roccor-arena at unchanged source coordinates/rows. Only90862 is a Fireguard; dwarves/hounds keep their own spell identities, no invented Fireguard pair or fireball hound. Every source Fireguard now uses its Heavy roster role:270HP=9full30damage starter blasts (about3Fire Staff direct hits),slow10yd/s Fireball15242,every4s with0.9s tell,hold12–22yd. Source radius.75; Roccor collider1.6 matches sourcebounding1.59735. Colliding separation applies to awake moving/holding enemies, respects frost speed; it neither relocates source spawns nor moves stationary blast tells. Source patrol/formation rules unchanged. Live spacing still needs Nico's play review.

**Other bosses:** Grebmar opens with Pummel plus committed Pummel charge/delayed6yd36damage slam; P2 adds grounded Shout wave, source hound releases unchanged. Every Ring champion now has two opening dodge responses. Melee champions get committed slams; ranged champions get differentiated projectile/floor wave combinations (Ok'thor rocket,Anub fan,Hedrum poison). Gerstahn already has fan/orb/ground wave and is unchanged. Source kit IDs retained.

**Spell Creator/rejected rings:** read ARPG ComposedSpell.cs, SpellComposition.cs and AttackAccent.cs; local borrowed FpsBossComposition reuses strip/fissure composition geometry with data/game/boss-effects.json. First preview used blend_mix and looked solid; Nico rejected it. Final uses ARPG additive strip shader, sin^1.5 feathering, restrained fine core, broad14%halo, transparent42%countdown, no depth writes; actual solid rock debris keeps normal material blending. Closed rings have no seam fade. Fixed outer boundary=damage radius, contracting inner boundary=time remaining. One25x25 source-floor height map per warning conforms both lines to uneven WMO, sampled in vertex shader; no per-frame physics queries. Existing moving GroundFront waves now also use fine50%core plus12%halo instead of thick saturated band. No sibling edits or creator app/MSUI launch.

**Verified for fixtures:**121core tests pass, client0warnings/errors. Boss opening variety, locked-charge arrival/full tell/no override, reset, baseline Quake turn/reversal escapes blast,3srocket data, support9starter-hit/source-spell assertions. Ranged test now derives wait from its slower authored cadence; outdated forced Caster-count assertion replaced with real projectile-role coverage perDEC-042. Opening audit149/149stillpasses. Source gate219paths passes. Budgets recomputed75cases/26finite-onlydeficits, no supplies added. No full-route/timing or larger-population performance claim.

**Static visual evidence:** --boss-art-qa freezes gameplay and stages source model5781 plus the recipe at the entrance floor with a raised inspection camera. No combat/input/bot. Initial rejected captures `_work/boss-art-qa/20260909-045138/`. Final additive warning/impact `_work/boss-art-qa/20260909-045428/`, log `_work/boss-art-dec073-additive.log/.err`, empty stderr. Warning capture confirms continuous floor-conforming light with floor detail visible. The later moving-wave styling is build-verified, not separately captured. These are art/core fixtures; movement/spacing/danger/subjective effect acceptance remain Nico's. Only Nico grants player accepted. Full<=1200sEpisode1 still outstanding; no route-bot authorization.

Normal play launched owned wrapper48816 (verify process before any later operation), plain --path godot, fresh-build FPS_WORLD, `_work/normal-play-dec073.log/.err`; no previous normal instance remained. Leave controls with Nico. Boot details appended after startup.


DEC-073 normal boot: owned wrapper48816; [fps] vsync Enabled (play) | [fps] BlackrockDepths loaded in 2381 ms: 2266 placement(s), 1546 collision bodies, 384 textures; navmesh 28153 polygons; spawn (-34.0918, -68.0896, -456.9297) facing 4.71; seed 639245266890240177; drop order fire-staff > blunderbuss > bow > frost-staff | [movement] shared boost 25%; player 11.25 yd/s; enemy combat/patrol/formation scaled together | [fps] episode ep1: 23 rooms, 166 enemies staged, 7 doors, 70 authored pickups, 26 active; starter starter-blunderbuss, ammo None; stderr empty=True. No QA/bot flags.


## DEC-074 — no enemy infighting, shared soft spell effects, caster trails, faster nets

**Current owner feedback:** Enemies attacking each other is wrong. Apply soft additive glow rings to everyone/all spells; opening wand users need layered arcane-missile-like effects instead of pink triangles; nets should travel 10–15% faster. Standing instruction: boot normal manual play after changes; no route bot or injected gameplay.

**Implemented:** EnemyBrain and Enemy.Hit reject non-player attacker damage before health, wake, pain, status or boss handling. Enemy runtime targets the player. Enemy projectile/hitscan queries exclude allies; splash, moving waves and enemy fields only damage the player. Physical body collisions and source identities/positions remain. This explicitly replaces ENEMY-07's former infighting design; it was authored behavior, not a zone/faction-data error. Historical --infight-qa and its old acceptance evidence are superseded and must not be used as current requirements.

All shared Bolt accents now have a small luminous head, faint halo and two animated spiral ribbons plus a fine core, using the borrowed ARPG additive feathered shaders. Opening Torturer keeps source14032 and its existing fan/timing/damage, with blue-violet presentation. Shared GroundFront and OrbImpact use fine cores and faint broad halos for every owner; boss warning composition retains DEC-073 floor conformity. PackSpellVisuals now resolves source M2 blend metadata before name fallback, carries it into SpellSourceMotion's shader binding, and retains source cutout/additive/multiply semantics. Physical nets/arrows/debris do not acquire arbitrary energy overlays. Warden Hooked Net14030 speed11→12.375yd/s (+12.5%); tell/damage unchanged.

**Verified for fixtures:**121core tests pass, including all roster roles plus Boss rejecting enemy hits across five shot types while player damage still works. Client build0warnings/errors. Runtime query/damage paths audited. New --spell-art-qa freezes actors and stages the caster accent, actual net travel kit, and shared ground ring for artwork inspection only: no combat, route, or player input. Final1920×1080capture `_work/spell-art-qa/20260909-051257/caster-net-ground-wave.png`; `_work/spell-art-dec074-final.log/.err`, stderr empty. The source net's actual ShaderMaterial logs blend_add/depth_draw_never; caster14032 has no travel mesh surface, its layered accent supplies the visible missile. Initial diagnostic incorrectly counted StandardMaterial surfaces after shader conversion (0); final counts ShaderMaterial (1 additive source surface). Screenshot confirms two readable soft trails and floor visible through the shared ring. This is not an exhaustive render audit of every source spell or a gameplay/performance claim.

**Player accepted:** pending Nico. Original full-episode <=1200s clear and larger-population performance remain outstanding; no renewed route-bot authorization. Normal boot details and hash receipt follow after startup. No sibling edits, MSUI launch, server operations or profile deletion.


DEC-074 normal boot: owned wrapper61692, plain --path godot; [fps] vsync Enabled (play) | [fps] BlackrockDepths loaded in 2597 ms: 2266 placement(s), 1546 collision bodies, 384 textures; navmesh 28153 polygons; spawn (-34.0918, -68.0896, -456.9297) facing 4.71; seed 639245276422163914; drop order frost-staff > bow > blunderbuss > fire-staff | [movement] shared boost 25%; player 11.25 yd/s; enemy combat/patrol/formation scaled together | [fps] episode ep1: 23 rooms, 166 enemies staged, 7 doors, 70 authored pickups, 26 active; starter starter-blunderbuss, ammo None. stderr empty. Source gate220paths passes; receipt `_work/enemy-spells-dec074/receipt.json`. Leave controls with Nico.


## DEC-075 live audit — bot reauthorized, first full clear recorded

Owner explicitly requested full bot runs measuring intensity, visuals and boss behavior. Prior no-bot restrictions are superseded for this audit. Run1 `_work/episode-qa/20260909-051955/` is COMPLETE: seed7,1440p,+25%,vsyncOn, normal source spawns/health/ammo, four earned drops, no isolated-leg/teleports/door death injection. Exit540.3s game; fixture542.4s including2s tally capture; wall593.3s including rendering/capture overhead. 18/18route records,4bosses,133unique kills,5deaths,exit switch+tally. Gerstahn161.3cumulative/16.2winning fight; Roccor264.1cumulative (encounter timer149.1includes distant pre-aggro; bot engages around197s); Grebmar409.7cumulative/52.3winning fight,3arena deaths; Ring542.4cumulative/47.6Gorosh,noarena deaths. First2deaths in opening. FireStaff/Bow/Blunderbuss/FrostStaff seeded order. First opening audit149/149stillpasses.

Actual-fire telemetry: Roccor rockets median3.017s; stationary post-charge tell minimum/median1.267s; ground-wave tell1.017s. First boss fan/orb/wave allfire. Performance FAIL/unresolved: boss-room median22–27ms,p99~39–43ms; Detention p9967ms. Other ARPG Godot sessions use GPU/CPU; do not close them. Baseline before run2 GPU35%,4377/8192MiB. Run2 adds GPU/renderCPU/physics telemetry: opening GPU~4ms,physics~26ms; CPUwork is primary measured cost, not clean ENG acceptance.

Run2 ACTIVE: wrapper82128 (verify before stopping), `_work/episode-dec075-run2.log/.err`, evidence `_work/episode-qa/20260909-053217/`, same seed/resolution/speed/vsync. Corrected HUD chooses closest awake living boss within60yd and restores it after another boss ends; aggro unchanged. Bot bow hysteresis and local wall-avoidance added. Run2 exposed unsafe ledge escape nearRoccor: fell tolowerhazard and died, reset then continued. Counts towardrun2. Pending source edits add support-floor ray and24ydhome bound; NOT in running DLL. Also pending diagnostic timing wrappers in Enemy and FrameProfileQa to measure total/nav/idle/sight/stair cost before optimizing physics. Do not claim those tested until built/run. Source data gameplay remains unchanged.

Artifacts: RouteQa.Telemetry.cs records combat.jsonl, actual-fire/tell captures, weapon use, room frame tables, walltime. tools/report-route.py summarizespressure; combat-summary.json,boss-behavior.json inrun1. Captures visually inspected: opening trails legible, source net distinct, boss rings retainfloor; chargecloseup often occludesground, limited visualclaim. Update final VERIFICATION/CURRENT-TASK after run2 andperformance diagnosis. Only Nico grants player acceptance; firstfullclear is fixture proof only, not allseeds/sixchampions/fresh-PC shell/performancecompletion.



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


Normal play relaunched after the audit (DEC-075): wrapper PID 83876, plain --path godot with no bot flags; `_work/normal-play-dec075.log` confirms Quadro RTX 4000, vsync Enabled, shared speed +25%, seed 639245301788854764, Fire Staff > Frost Staff > Bow > Blunderbuss, 23 rooms / 166 staged enemies, unlimited starter blunderbuss. Startup completed in 2309 ms; stderr empty. Player controls are available. This is a fresh normal-play seed, separate from the measured seed-7 fixtures.

## DEC-092 · Standalone archive verification

On 2026-12-26 a source archive with no sibling checkout and no generated packs built from 17 local player MPQs with Godot 4.6.3 .NET on Windows. The compiler passed 156 core tests and baked a 28,153-polygon navigation mesh. The five presentation pack manifests matched the prior sibling build byte for byte. A second clean extraction built the solution in Release and Godot client in Debug under SDK 9.0.316 with zero warnings and errors.

Godot build `83abc366-48ea-4903-b00e-260e5c364be9`, seed 7, no player profile. Opening-room source placement passed with the injected inspection camera. Music QA passed using campaign waypoints and simulated 60 Hz frames. Local receipts live under `_work/standalone/MSUI-DQ/_work/` in `compile-receipt.json`, `chamber-qa/20261226-053836/` and `music-qa/20261226-053840/`. This checks source independence on one configured PC. Different client archives and a fresh Windows installation remain untested.

## DEC-111 · Recovery, battle calls and soundtrack

Godot 4.6.3 .NET. Client build clean and 244 core tests passing. Each Godot receipt records build and seed. QA saves only. Movement and combat input from the route bots.

- Seed 1, 60 Hz headless, `_work/chapter-qa/20261229-151533` and `20261229-151620`. Northshire finished 3/3 in 81 s, 46 kills. Elwynn finished 4/4 in 353 s, 108 kills. Zero deaths in both. Health and armor collections appeared in the Northshire log.
- Seed 7, headless `_work/music-qa/20261229-152359`. Controlled streams passed the eight area slots, fight hold and return, scoped fight and boss overrides, section openers, pause and crossfades. All selected battle call variants decoded for 86 creature entries.
- Seed 1, 1280×720, fixed 30 FPS, `--chapter-qa --chapter=northshire --with-music`, `_work/chapter-qa/20261229-152519`. Thirteen installed local tracks preloaded. Area to Garrick at the 56 s sky change and back. Eight calls including kobolds, both Defias groups and all three Garrick phases. 3/3 in 81 s. Logs document playback events. The player still judges mix quality.
- Seed 7, headless `--episode-qa --until=gerstahn`, `_work/m4-qa/20261229-151653`. Dark Iron, Twilight and Gerstahn speech and recovery drops observed. The route timed out at Gerstahn after 44 deaths in 5/6 rooms. The isolated 30 Hz encounter with `--duel --from-room=gerstahn-arena --with-music` in `_work/m4-qa/20261229-152558` killed Gerstahn in 5.8 s and returned from boss music to prison music. The bot spent 40 s trying to collect a drop. Full route clearance is open.

## DEC-112 · One active objective, early supplies and presentation

Godot 4.6.3 .NET with local 1.12.1 assets and isolated QA profiles. Builds and seeds are in the receipts. Route bots inject movement and aim with the shared 25% speed boost. These checks do not measure player difficulty or performance.

- The Defias previews under `_work/creature-qa` for 5035, 5036 and 2359 show the selected humanoid outfits. The two thug previews exposed a surplus preview instance, removed before the wizard preview.
- Seed 1, Northshire `_work/chapter-qa/20261229-160404`. All three objectives in 89 s, 45 kills, 47 damage and no deaths. The first two fights lead to Garrick. The HUD shows the current objective and its pace target.
- Isolated window input with injected objective completions, `_work/flow-qa/20261229-160652/results.json`, recorded seed 639341572130014334. All 32 checks passed including save, resume and chapter progression. The log also reported a missing sheath for 1725. Its HumanThief model has hand sockets and no hip attachment. The subsequent Deadmines load kept the drawn bow and omitted the spare dagger without an equipment error.
- Seed 1, Elwynn `_work/chapter-qa/20261229-161516`, headless 60 FPS, before the last supply adjustment. All four objectives in 350 s, 126 kills, no deaths. One path retry near the lake. Five kills by 20 s. From 110 to 125 s the five-second samples show 35 kills and no enemies awake on the return road.
- Elwynn at 1280×720, seed 1, fixed 30 FPS, `20261229-161101`. All three new bears engaged. The bot cleared Jasperlode and Crystal Lake in 158 s. The ordinary 25-arrow chest left zero arrows at Mother Fang’s death. The 60 FPS run left four. The pickup position in the log identified Battered Chest 30782. That chest now has the larger stack. The separate off-route placement was removed. In `20261229-161248` the bot waited for melee at the start. Three swings recorded and the first claw trail is visible in `elwynn-swipe-1.png`.
- Seed 7, scripted swims at 1280×720, fixed 60 FPS. `_work/swim-qa/20261229-161351` in the Deadmines recorded 4 rings, 48 wakes, bank exit at 5.7 s. Westfall `20261229-161409` recorded 9 rings, 23 wakes, exit at 4.1 s. Checked overhead trail images with independently tiled frames. Depth uses yards over terrain and a constant for WMO pools. The shader budgets 24 simultaneous marks. Exact client parity and player acceptance remain open.
- Seed 1, headless 30 FPS, `_work/chapter-qa/20261229-161632`, final chest placement. The bot collected 50 Thorium Headed Arrows and finished Mother Fang at 103 s with 29 arrows left. It cleared all four objectives in 322 s, 117 kills, no deaths and one successful path retry at the lake.
- A clean export of 476 source paths passed the source gate. The pack builder and Godot C# client built without warnings, and all 252 core tests passed there. This build used no local packs. Gameplay fixtures used the existing player data with both tiled worlds refreshed.

## DEC-113 · Bundled music from a clean checkout

A clean export of the Git index included 17 MP3s totaling 68,282,957 bytes. Each of the 13 new recordings matched its supplied original byte for byte. The client built without warnings and all 253 tests passed, including manifest hash verification. The following Godot 4.6.3 .NET checks reused the player’s world and client audio through `FPS_WORLD`. No personal playlist, original exports or optional music cache was present in the export.

- `--music-qa`, headless seed 7, build `8c788f24-0352-4b57-87e0-969890779298`, no player profile. All 40 checks passed with scripted room positions and music frames. The game preloaded 17 tracks and selected every new cue before the fixture added any personal overrides. Receipt in `_work/music-qa/20261229-180548/results.json`.
- Northshire `--chapter-qa --with-music`, seed 1, isolated QA profile, headless 30 FPS, route bot. The Breach at Dawn 2 gave way to Combat Sound Effects during the pack fight. The area theme returned, then The Toll of the Iron Bell played for Garrick. All three objectives completed in 97 seconds. Receipt in `_work/chapter-qa/20261229-180610/chapter.json`. These verify playback and selection. Listening levels remain a player judgment.
