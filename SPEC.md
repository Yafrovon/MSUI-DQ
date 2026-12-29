# SPEC — Episode 1: Blackrock Depths

Governed by [FPS-LAW.md](FPS-LAW.md). This document says *what Episode 1 contains*; the law says *what the game is* and *how to decide the rest*. Every number here is a project target (DEF-03). Every Azeroth identity here is "expected, snapshot wins" until the map-230 export exists (PIPE-04). Facts marked **verified** were checked in the source repositories on 2026-09-08.

---

## 1. Pitch

Quake in Blackrock Depths. Enter the Detention Block with the Percussion Shotgun. Fight through Shadowforge, the Grim Guzzler, the Seven and the Lyceum. Every boss stands between you and the Emperor. Weapons change how you play.

---

## 2. Engine decision

**Godot 4.6 .NET (C#), Forward+ renderer, Jolt physics, as a new client project that consumes SuperUI-ARPG packs.** Approved by Nico on 2026-09-08 (DEC-001, DEC-017). Unity was considered and is not recommended for the prototype. Reasoning, so it does not get re-litigated:

1. **The moat is the pipeline and the runtime asset code, not the renderer.** The ARPG already has, in Godot C#: MPQ → GLB/PNG bake, M2 skinned models with baked animation clips, WMO meshes with collision, spell visuals with cast/travel/impact/area phases including emitters, ribbons and missile models, FrameXML nine-slice UI with the Friz font, the vanilla glue screens and loading curtain, liquids, audio. In Unity every one of those is a re-port before the first shot is fired (custom pack importer, M2 blend-mode materials, billboard bone basis, emitter semantics onto Unity's particle system, WMO material flags). That is weeks of work that produces nothing the player can feel.
2. **The fidelity ceiling is the 2004 asset.** What makes BRD look good is MOCV vertex lighting, WMO light sources, emissive lava, and correct additive particles. Those are pipeline and shader correctness problems and cost the same in either engine. Forward+ (Vulkan) gives SSAO, glow and volumetric fog if wanted; the ARPG currently runs on GL Compatibility (**verified**: `godot/project.godot` `renderer/rendering_method="gl_compatibility"`), so the FPS switches to Forward+ and validates the borrowed shaders at M0.
3. **Smoothness is engineering, not engine.** A fixed-tick simulation with render interpolation, per-frame raw look, no physics on the camera, and no loading during play (ENG-02..05). The ARPG already runs its rules at a fixed 60 Hz in an engine-free assembly; Jolt is Godot 4.6's default 3D physics; 3D physics interpolation exists since 4.3. 144 Hz at 1440p inside a single WMO with 40 enemies is not in doubt for either engine.
4. **Same language, same conventions, same agents.** The ARPG's laws, QA flags, evidence policy and partial-class layout carry over unchanged. Agents already trained on those rules work here on day one.
5. **The hedge.** `Fps.Core` is engine-free (ENG-02) and the packs are engine-neutral (GLB, PNG, JSON). If Unity is ever wanted, it is a client port, not a game port. Start that port only when a concrete Unity-only need is written down; "nicer graphics" is not one, per point 2.

Where Unity would have won: a console or mobile shipping target with a content team, or a specific Unity-only technology. Neither applies to a Windows prototype.

---

## 3. What is borrowed, and the repo shape

### 3.1 SuperUI-ARPG source subset (PIPE-02, DEC-092)

| Area | Files (verified) | How the FPS uses it |
|---|---|---|
| Format readers and writers | `vendor/SuperUI-ARPG/src/Arpg.Formats/` — `Mpq/MpqArchive.cs`, `Blp/BlpDecoder.cs`, `Dbc/*`, `Adt/WdtReader.cs` (parses `UsesGlobalWmo`, `GlobalWmoPath`, the single MODF), `M2/M2Reader.cs`, `M2/SkinnedGlbWriter.cs`, `Wmo/WmoReader.cs`, `Wmo/WmoMeshBuilder.cs`, `Terrain/CollisionMeshBuilder.cs`, `Glb/*` | Referenced as-is. |
| Pack compilers | `vendor/SuperUI-ARPG/src/Arpg.PackBuilder/` | Packaging, creature and spell compilers, texture extraction and region ID normalization. The FPS CLI supplies world, UI, item and game object bakes. |
| Orchestration | `tools/compile-data.ps1` | Build the local FPS compiler, tests, game, packs and navigation. No private source, server or ARPG data build. |
| Godot runtime | `godot/scripts/World/RegionPack.cs`, `PackManifest.cs`, `AssetCache.cs`, `PackGltfCache.cs`, `RegionScene.cs` (collision → `ConcavePolygonShape3D`), `PackCharacter.cs` (M2 clip playback), `PackSpellVisuals.cs`, `SpellSourceMotion.cs`, `SpellSocketFollower.cs`, `LiquidWorld.cs` + `shaders/liquid.gdshader`, `FrameXmlUi.cs` (nine-slice `FrameXmlPanel`), `ClassicGlueScene.cs`, `ClassicLoadingCurtain.cs`, `AlphaGame.Audio.cs`, the M2 material shaders under `godot/shaders/` | Copied into `godot/scripts/Borrowed/` with the source path in a header comment; diverging edits are allowed there and only there. |
| Data shapes | `data/vmangos/world/spawns.json` (fields: `guid, entry, map_id, name, model, level, rank, kind, health_multiplier, x, y, z, facing, hostile…`), `data/vmangos/provenance.json`, `data/build/{worlds,spells,creatures,gear,spell-icons}.json` | The FPS's `data/` uses the same shapes so the same compilers read them. |
| Contracts | `docs/GAMEPLAY-CONTRACT.md` (rule-ID form), `docs/REFERENCE-PARITY.md` + template, `docs/ABILITY-PRESENTATION.md` (kit-binding table form), `docs/VERIFICATION.md` (evidence form), `AGENTS.md` | Form inherited; content replaced by FPS-LAW.md. |

**Not borrowed:** `AlphaCombat*` (2D combat math with an elevation float — wrong for an FPS), classes/talents/runes/passives, Lootifier gameplay and loot beams, quests/vendors/travel/summoning stones, the ARPG HUD and menus' content, `WorldStreamer` tile streaming (a global-WMO map is one region; streaming degenerates to load-all), the overhead floor-cut shaders (`interior_cut.gdshaderinc`, `AlphaGame.CutFloor.cs`).

### 3.2 From MSUIClient (read-only law; never a build dependency)

| Question | Read this (verified) |
|---|---|
| Is BRD a terrain map or a global WMO? | `docs/systems/SYSTEM_INSTANCES.md` §2: global WMO (`MPHD 0x0001`, 0 ADT tiles, 1 MODF). The branch is always `WdtFile.UsesGlobalWmo`. |
| Can BRD be loaded standalone with collision? | `tools/global-wmo-clinical-check/Program.cs` loads `BlackrockDepths.wdt`, its MODF, every `_NNN.wmo` group, builds a `CollisionWorld`, and raycasts a floor at the entrance. This is the M0 reference. |
| Where is the entrance? | `data/reference/areatrigger_teleport.tsv` row 1466: map 230, (456.929, 34.0923, −68.0896), facing 4.71239. |
| How do WMO portals cull? | `docs/systems/SYSTEM_WMO_PORTALS.md`, `World/Wmo/WmoRenderer.cs` (MOPV/MOPT/MOPR traversal, per-group draw reasons). |
| How are units lit indoors? | `shared_docs/INTERIOR_UNIT_LIGHT.md`, `World/Wmo/InteriorUnitLight.cs`, `docs/systems/SYSTEM_WMO_INTERIOR_LIGHTING.md` (MOCV under the feet). |
| How does a spell kit resolve and fly? | `Formats/SpellVisualCatalog.cs` (SpellVisual → Kit → EffectName, missile ordinals), `World/Units/SpellMissileLaw.cs`, `SpellEffectPlaybackLaw.cs`, `World/Particles/ParticleRenderer.cs` (emitter semantics), `World/Units/SpellRibbonRenderer.cs`. |
| How does M2 animation math work? | `World/Units/M2Animator.cs`. |
| How is a boss declared? | `encounters/onyxia.json` (schema v1: actors, phases, transitions with `HealthBelow` triggers, ordered steps, provenance, GAP notes) and `docs/current/ENCOUNTER_LAB.md`. |
| Where do the FrameXML layout numbers come from? | `Engine/UI/WowSkin.cs` (transcribed `<Backdrop>` blocks), `GameLoop/Hud/GameLoop.VanillaUi.cs`. |
| Sounds and footsteps? | `Formats/SoundEntriesCatalog.cs`, `Formats/FootstepCatalog.cs`, `docs/systems/SYSTEM_PARTICLES.md`. |
| Step-up and wall-slide reference? | `Player/CharacterController.cs` (the mechanics, not the WoW feel). |
| Navmesh fallback? | `Formats/MmapFormat.cs` reads server `.mmtile` navmeshes; only if the Godot bake (PIPE-03) fails on BRD. |

### 3.3 Repo shape

```
MSUI-DQ/      (DEC-092; standalone public checkout)
  AGENTS.md  FPS-LAW.md  SPEC.md  DECISIONS.md
  docs/            VERIFICATION.md, reference-parity/quake-feel.md
  data/build/      worlds.json (a globalWmo entry), spells.json, creatures.json, spell-icons.json
  data/vmangos/    brd/{spawns,creatures,objects,provenance}.json   (SELECT snapshot, map 230)
  data/game/       weapons.json, roster.json, pickups.json
  data/episodes/   ep1.json
  data/encounters/ gerstahn.json, roccor.json, grebmar.json, ring-of-law.json
  src/Fps.Core/         engine-free simulation (movement intent, weapons, enemies, encounters, pickups) + tests
  src/Fps.PackBuilder/  global-WMO bake, navmesh bake, data validation  (refs Arpg.Formats, Arpg.PackBuilder)
  godot/                Fps.Client.csproj, scenes/Fps.tscn, scripts/{Borrowed,World,Player,Weapons,Enemies,Hud,Qa}
  tools/                compile-data.ps1 (wraps the ARPG compiler), check-source.py
  tests/
  _work/                ignored: packs, QA evidence, profiles
```

---

## 4. Episode 1 route

**Map:** 230 `BlackrockDepths`, global WMO (**verified**). **Entry:** area trigger 1466 (**verified** coordinates above; the level-40 gate is ignored). **Exit:** the Imperial Seat victory tally.

DEC-087, DEC-093. The table gives the guided order, which the locks now enforce from the Ring onward. Before it, the three prison bosses can be fought or skipped. The 48 rooms in `data/episodes/ep1.json` include five side areas. Encounter dependencies live in the individual encounter files.

| # | Leg | Rooms (intent) | Teaches | Weapon found | Boss |
|---|---|---|---|---|---|
| 1 | Entrance hall | First guard post | Shotgun, melee tells and charges | Shotgun at start, sword and wand on the floor | — |
| 2 | Detention Block | The guard post and its kennel, the cell corridors with their Torturers, the hound pen, the cell block beside the route; a locked block door; a lever. | Rushers in packs, Casters behind Grunts, Chargers; the first key. | staff, drop 1 of 6 (ENC-09) | **High Interrogator Gerstahn** → drops the **Prison Cell Key** and a weapon |
| 3 | Lava cavern | The large cavern with lava floor and bridges. | Elementals, a Heavy, lava, jumping. | boss drop 2 of 6 | **Lord Roccor** → a weapon |
| 4 | Kennels | The hound pens below the block. | Rushers in packs, a Charger. | boss drop 3 of 6 | **Houndmaster Grebmar** → a weapon |
| 5 | Ring of Law | Arena and gates; stepping in starts it | Waves, then two seeded champions at once | Drop 4 | Two of six Ring champions |
| 6 | Monument and the key | Up from the Ring, then back to the doors by the entrance | Fetch a key, open a known door | **Shadowforge Key** at the Monument; drop 5 | Loregrain |
| 6b | Shadowforge and vault | Behind the keyed doors: the highway, the anvil, the vault | Control adds and watch the ledges | Final two drops in kill order; forced upgrades from Fineous, Stilgiss and Doomgrip | Bael’Gar, Incendius, Fineous, Verek, Stilgiss, Doomgrip |
| 7 | Manufactory | Reinforcements and constructs | Dodge charges and crossing volleys | Forced upgrades: great axe, unlimited shotgun | Angerforge, Argelmach |
| 8 | Grim Guzzler | Bar door | Fight through the bar in order | Forced upgrades from Ribbly (bow) and Plugger (wand) | Ribbly, Hurley, Plugger, Phalanx |
| 9 | Beyond the bar | Foundry and tomb | Rotating volleys, then seven duels of rising strength behind a closed door | Forced upgrades: fire staff, sword; the Wraith Scythe in the Chest of The Seven | Flamelash, Panzor and each of the Seven |
| 10 | Lyceum and Imperial Seat | Torch, braziers, Golem Room, throne | Light both braziers and clear all remaining bosses | Torch from a Flame Keeper | Magmus, Moira, Dagran |

**Verified doors (snapshot, 47 doors and 11 buttons on the map):** Cell Door 170562/170563 (`go_cell_door` script), Giant Doors 157923, The Shadowforge Lock 161460 with Giant Door Mechanism 161461 (gameobject script 15351 opens the sequence), ArenaGate01–04, Supply Room Door 170561, Shadowforge Gate 170559/170560, The Lyceum 170558, Ironfel 164688, Dark Keeper Portrait 164819 (button, `go_dark_keeper_portrait`). Entrance teleport 1466 confirmed in the database export.

**Weapon order (ENC-09, DEC-087)** starts with the shotgun. Gerstahn drops the first staff from the shuffled blunderbuss, bow, crossbow, axe, fire staff and frost staff pool. The other five keep their relative order. Pick up that staff to release Roccor.

**Manual tuning (DEC-072):** Options has movement boost minus/plus in 5% steps, 0–50%, initially +25%, shared by player and all enemy movement. DEC-076 base speed10.8 becomes13.5yd/s at the default+25%. Horizontal acceleration/friction thresholds scale consistently; jump/gravity and firing timing retain authored values. All Charge secondary profiles use click-to-charge automatic release; lightning is held. Action buttons show charging, cooldown and insufficient power. Lamp acceptance requires the actual entrance Torch prop's alpha edges, not only the distinct DarkIronLight prop.

ENC-06 retains the 20-minute target for entrance through Ring. Report the full run separately, including deaths and retries. The 29 encounters comprise 28 prerequisites plus the Emperor. Death and F9 restore the latest in-memory checkpoint (ENC-08).

---

## 5. Weapons

DEC-087 supersedes the historical prototype table below. Current slots, modes, seeded item profiles and forced upgrades (DEC-100) live in [weapons.json](data/game/weapons.json). The guns' right clicks are the magic bullets of DEC-101. See [the campaign guide](docs/CAMPAIGN.md) for controls and route.

**Current owner addition (DEC-049):** retain five seeded weapon drops/families; adapt a staff super to the ARPG's slow white Arcane Orb with a large impact explosion and another staff's RMB to a powerful continuous lightning channel with rapid Mana drain. These replace modes in the table below once their source presentation is inspected and their ammo/TTK fixtures pass. Enemy spells are FPS adaptations of their own kits, not literal MMO mechanics.

Twelve fire modes on five weapons. Kits are the source spell whose visual is played (WEAP-05); the gameplay identity is the archetype row, not the spell's MMO mechanics (same principle as the ARPG's `ABILITY-PRESENTATION.md`). Item displays are chosen at M2 under DEC-020: level-appropriate for BRD, preferring weapons in the map-230 loot tables, otherwise `item_template` weapons of required level 45–58 in the family; the family labels in the table are placeholders, not choices. Snapshot-verified candidates (rare or better, level 45+, in BRD's own loot tables; dropping creature in brackets), recorded as DEC-023: **wand** Wand of Eternal Light 22254 [Warbringer Construct], Torch of Austen 13004 [Shadowforge Senator/citizens], Pyric Caduceus 11748 [Pyromancer Loregrain, E2]; **gun** Guttbuster 13139 [Anvilrage guards], Houndmaster's Rifle 11629 [Grebmar], Shell Launcher Shotgun 13146 [Shadowforge citizens], Dwarven Hand Cannon 2099 (epic) [BRD heavies]; **bow** Gryphonwing Long Bow 13022 [Anvilrage guards], Houndmaster's Bow 11628 [Grebmar], Hurricane 2824 (epic); **staff** Kindling Stave 11750 [Loregrain, E2], Spire of the Stoneshaper 12532 [Anvilrage/golems], Soulkeeper 1607 [Anvilrage guards], Guiding Stave of Wisdom 11932 [Emperor, E3], Glowing Brightwood Staff 812 (epic); **crossbow** Heartseeking Crossbow 13040 [Bloodhound Mastiff/Shadowforge citizens].

| Slot | Weapon (candidate display) | Ammo | Range / shape / targets (WEAP-10) | Mode | Archetype | Source kit | Refire | Damage seed | Extra | Rewards this positioning |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | **Wand** (BRD-tier display, DEC-020) | none | mid / single / 1 | Primary | `Hitscan` | 7268 Arcane Missiles presentation | 2.5/s | 10 | — | Precision plinking while strafing; Fodder cleanup; never empty. |
| | | | | Secondary | `Charge` (AutoCharge)→`Bolt`×3 | 7268 Arcane Missiles (travel model) | click; 0.8 s automatic charge, 4 s recovery | 3 × 30 | straight, no homing | Click to charge; aim when it fires. |
| 2 | **Blunderbuss** (BRD-tier gun display, DEC-020) | Shot (cap 100) | point-blank / spread / 1–3 | Primary | `Pellets` 8 | 75 Auto Shot (gun flash/sound) | 1.2/s | 8 × 7 | cone 12° | Close in, fire, back out; Rushers. |
| | | | | Secondary | `Charge`→`Pierce` | 19434 Aimed Shot | 0.6 s hold, 2 Shot | 120 | passes through 3 | Line enemies up in a corridor. |
| 3 | **Bow** (BRD-tier bow display, DEC-020) | Arrows (cap 200) | mid / stream / 1 | Primary | `Bolt` | 2643 (arrow missile) | 4/s | 19 | fast, flat | Track a target while circle-strafing; the nailgun. |
| | | | | Secondary | `Lob` | 1510 Volley | 1/s, 10 Arrows | 40 land + 20/s field 6 s, r 4 yd | field | Deny a doorway; punish a pack that chases. |
| 4 | **Fire Staff** (BRD-tier staff display, DEC-020) | Mana (cap 100) | mid-long / splash / many | Primary | `Rocket` | 133 Fireball | 1/s, 5 Mana | 90 direct + 60 splash r 4 yd, self ½ | rocket-jump | Distance and geometry; corners; Heavies. |
| | | | | Secondary | `Lob` | 2120 Flamestrike | 0.7/s, 10 Mana | 30 land + 25/s field 5 s, r 5 yd | field | Zone control; retreat through your own fire. |
| | | | | Tertiary | `Hitscan` | 2948 Scorch | 3/s, 1 Mana | 20 | — | Cheap finisher without splash risk. |
| 5 | **Frost Staff** (BRD-tier staff display, DEC-020) | Mana (cap 100) | mid / single+status / 1 | Primary | `Bolt` | 116 Frostbolt | 2/s, 2 Mana | 40 | enemy slow 50 % for 2 s | Kite the Brute; make the Charger miss. |
| | | | | Secondary | `Pellets` 8 | 120 Cone of Cold | 1/s, 5 Mana | 8 × 10 | enemy chill 1 s | Turn and fire when a pack closes. |
| | | | | Tertiary | `Burst` | 122 Frost Nova | 0.5/s, 8 Mana | 30, r 6 yd | enemy freeze 2 s | Panic button when surrounded; then run. |

Ammo caps follow Quake's shape (WEAP-08): Shot 100, Arrows 200, Mana 100. Status effects apply to enemies only (MOVE-04). Damage seeds are chosen so that, at the intended weapon, the ENEMY-02 bands hold: wand vs Grunt 80 HP ≈ 2.8 s (DEC-062 slower starter); blunderbuss vs Rusher 40 HP = one blast; fireball vs Heavy 450 HP ≈ 4 s; boss ≈ 60–90 s at 50 % uptime.

**View models (WEAP-09):** the held item M2 plus the player race's arms from the character model (geosets other than arms hidden), rendered on a dedicated layer by a second camera at 60° vertical FOV, scale 1.0× (wand, bow) to 1.2× (staves) rising from the lower-right corner toward the reticle (DEC-031), animation family per WEAP-02, kick-back on fire, bob on movement. Default player body: dwarf male (cosmetic).

---

## 6. Enemy roster (Episode 1 candidates)

Identities are from the map-230 snapshot exported 2026-09-08 (`data/vmangos/brd/`); rows flagged **not in the snapshot** must be replaced with a creature that is (ENEMY-01). Spell choices per row come from `creatures.json` (`spell_id1..4` and `spell_list`) at M3. One attack each. Snapshot roster by spawn count on the whole map: Anvilrage Reservist 244, Bloodhound 96, Anvilrage Guardsman 58, Anvilrage Footman 54, Fireguard Destroyer 45, Shadowforge Peasant 42, Anvilrage Soldier 38, Anvilrage Warden 35, Shadowforge Senator 34, Anvilrage Medic 31, Twilight's Hammer Torturer 24, Doomforge Arcanasmith 24, Arena Spectator 24, Doomforge Craftsman 24, Weapon Technician 21, Anvilrage Officer 20, Blazing Fireguard 19, Twilight Emissary 18, Doomforge Dragoon 16, Anvilrage Marshal 12, Warbringer Construct 12; 79 distinct spawned entries in all, 47 of them with EventAI rows.

| Creature (snapshot entry, spawn count) | Archetype | HP seed | Speed | Attack (archetype, source spell) | Drop |
|---|---|---|---|---|---|
| Anvilrage Reservist (8901, 244 spawns) | `Fodder` | 30 | ×0.6 | Melee, weak | Small pickup of the player's lowest ammo |
| Anvilrage Guardsman (8891, 58 spawns) | `Grunt` | 80 | ×0.7 | Melee, 0.5 s wind-up (Strike) | Shot small |
| Anvilrage Footman (8892, 54 spawns) | `Grunt` (shield) | 100 | ×0.7 | Melee; shield blocks frontal `Bolt`s | Shot small |
| Anvilrage Soldier (8893, 38 spawns) | `Grunt` | 80 | ×0.7 | Melee (Cleave-shaped arc) | Shot small |
| Anvilrage Officer (8895, 20 spawns) | `Gunner` | 80 | ×0.6 | `Hitscan` burst ×3 after 0.4 s aim (Shoot) | Shot large |
| Anvilrage Warden (8890, 35 spawns) | `Charger` | 140 | ×0.8 / dash ×2.5 | `Charge` push then melee (Charge 100 kit) | Health +10 |
| Anvilrage Medic (8894, 31 spawns) | `Priority` | 60 | ×0.9 | Heal on ally (Heal kit), flees the player | Health +25 |
| Anvilrage Marshal (8898, 12 spawns) | `Brute` | 500 | ×0.9 | Melee, big wind-up, big push | Armor 100 |
| Twilight's Hammer Ambassador (8915, 12 spawns) | `Caster` | 80 | ×0.6 | `Bolt` Shadow Bolt, 3-shot volley, 0.6 s cast pose | Mana small |
| Twilight Emissary (8913, 18 spawns) | `Caster` | 90 | ×0.6 | `Rocket` Shadow Bolt (larger, splash r 2 yd) | Mana small |
| Twilight's Hammer Torturer (8912, 24 spawns) | `Caster` (beam) | 100 | ×0.6 | `Beam` Mind Flay that tracks slowly; break line of sight | Mana large |
| Bloodhound (8921, 96 spawns) | `Rusher` | 40 | ×1.1 | Bite, short wind-up | — (pack) |
| Bloodhound Mastiff (8922, 6 spawns) | `Rusher` | 60 | ×1.1 | Bite | Health +10 |
| Fireguard (8909, 11 spawns) | `Elemental` | 130 | ×0.7 | `Burst` Fire Nova after 0.8 s telegraph; takes ½ from fire | Mana small |
| Molten War Golem (8908, 6 spawns) | `Heavy` | 450 | ×0.5 | `Lob` lava splash leaving a burning field | Mana large + Shot large |
| Warbringer Construct (8905, 12 spawns) | `Heavy` | 400 | ×0.5 | `Rocket` slow bolt with splash | Arrows large |
| Ragereaver Golem (8906, 4 spawns) | `Brute` | 550 | ×0.9 | Melee, big wind-up, big push | Armor 100 |

Room composition (ENEMY-03 as re-read under DEC-042): rooms hold the MMO's own spawns, so the ranged share is what the snapshot gives and is reported per room in VERIFICATION. Legs 1–2 add the **Anvilrage Overseer (8889, 5 spawns on the route)** as a `Grunt` (Strike 15580) because the entrance hall is Overseers and Wardens over friendly Slaves; the Slaves (10116/10117, faction 35) are not enemies and are not staged. DEC-074 disables infighting: enemies only target/damage the player, and their missiles pass through allies.

---

## 7. Bosses

Each is a `data/encounters/*.json` in the MSUIClient schema shape, transcribed from the vmangos script (path recorded in `provenance`), then re-timed for the FPS (ENC-01). The spell lists below are expected from the scripts and must be confirmed against the snapshot and the script source at M4–M7.

### 7.1 High Interrogator Gerstahn — Detention Block (M4)

Source (snapshot): entry 9018, level 52, C++ script `boss_high_interrogator_gerstahn`, template spells 14033, 13704, 14032, 12040 (Mana Burn, Psychic Scream, Shadow Word: Pain, Shadow Shield). HP **400**: approximately 40 landed starting-wand primary shots, per Nico’s tech-demo correction (DEC-058). No minimum duration and no shield wait. She holds 8–13 yd, stops to cast a five-bolt fan, launches a slow exploding shadow orb, and sends an expanding ground wave that can be jumped. Arena: her chamber; the authored portcullis (DEC-038) locks behind the player. Her chamber’s own spawns are the closets (DEC-042): a Warden and a hound in phase 2, a hound in phase 3. Warden net and charge/strike, Torturer fan and orb, and hound pursuit create distinct pressure.

| Phase | Trigger | Pattern (all dodgeable) | Tell |
|---|---|---|---|
| P1 | wake | `Bolt` Mana Burn fan: 3 bolts fanned 30°, 10 each, every 6 s. Shadow Word: Pain is a slow orb (`Lob`) that lands for 10, splashes 6 and leaves a shadow field (6/s, 4 s) every 7 s. | Cast pose 0.6 s; orb has the SW:P kit's travel model. |
| P2 | 66 % | Adds Psychic Scream: radial push (MOVE-04: push only), 8 damage, every 12 s, 1 s tell; the first scream opens her cells (a Warden and a Bloodhound, her chamber's own spawns). | Scream kit. |
| P3 | 33 % | Shadow Shield: 6 s invulnerable while the kennel releases a Bloodhound; then the P2 pattern at 1.2× cadence. Melee 12. | Shield aura visible; boss bar greys. |

Death: drops the **Prison Cell Key** (real icon) and the run's first weapon (ENC-09), keeps the key for the source locked cells near the entrance; no chamber door is unlocked. Checkpoint.

### 7.2 Lord Roccor — Lava cavern (M5)

DEC-094 supersedes the pattern values below. Health is unchanged. Flame Shock leads the run by three quarters at 17 yd/s (26 direct, 18 splash) and leaves a 2.4 yd burning patch for 3.5 s. Ground Tremor comes twice, .95 s apart, 22 damage, every 11 s. The boulder ring returns once through its own gaps. From 60% **Magma Steps** marks the floor under the player four times, half a second apart; each erupts .85 s later inside 2.8 yd for 20. The answers are to turn, to jump twice, and to keep running.

Source: entry9025, patrol guid47899 and source spells6524 Ground Tremor,13729 Flame Shock,13728 Earth Shock. DEC-073 keeps2700HP and the source patrol. Collider radius1.6yd matches the source1.59735yd bounding radius; combat spacing keeps companions distinct. Missing nearby source guids45909,90707,90812,90862 restored in place. Fireguard90862 uses its own Fireball15242,270HP (nine full30-damage starter blasts),10yd/s projectile and12–22yd firing band. All Fireguards share this Heavy roster role; their intended heavy weapon is Fire Staff, while the unlimited basic remains viable.

| Phase | Trigger | Pattern | Response |
|---|---|---|---|
| P1 | wake | Large Flame Shock rocket every3s,0.65s tell,15yd/s,32direct,4yd splash22; plus charge every12s with0.75s tell, locked destination and2s maximum travel, then stationary7yd Earth Shock burst after1.25s,45damage. | Sidestep the rocket; turn and run outside the marked circle when the charge arrives. No dash contact damage. |
| P2 | 60% | Adds Ground Tremor:1s tell,12yd/s expanding grounded-only wave to22yd,26damage,every10s. | Jump the ring. |
| P3 | 30% | Same three responses, cadence×1.2. | Maintain movement while choosing targets. |

Timelines serialize attacks, so a fireball due during a committed charge waits rather than overlapping the escape tell. Values are authored targets, not measured live clear timing. No minimum duration or HP increase. Spell Creator layered composition in data/game/boss-effects.json shows full fixed danger boundary plus shrinking countdown and radial ring/spokes/fissures at impact. Render recipe radius/tell derive from the damaging attack.

### 7.3 Houndmaster Grebmar — Kennels (M6)

DEC-095 supersedes the pattern values below. 1950 HP and the source hound releases are unchanged.

| Attack | Source spell | What happens | Response |
|---|---|---|---|
| Loose the Pack | Demoralizing Shout 13730 | Five spectral DarkHounds rise in their lanes during a 1.1 s tell, then run 44 yd abreast at 15 yd/s. A second rank .95 s later covers the gaps. 20 damage. | Step into a gap, then move again or jump. |
| Jaws of the Kennel | Pummel 15615 | Three iron jaws open under the run, .6 s apart, and shut after .9 s. 2.7 yd, 20 damage. | Leave the ring and do not stop. |
| Chains | Whirlwind 15589 | He walks forward swinging three chains out to 5 yd for six hits of 8. | Give ground. |
| Howl (60%) | Demoralizing Shout 13730 | The master of the pack rears behind him and two low waves of fire cross the floor. 20 damage. | Jump twice. |

DEC-073 preserves source Pummel15615, Demoralizing Shout13730 and Bloodlust21049;3400HP and original source hound releases. Opens with Pummel and a committed Pummel charge with6yd/1.25s/36damage delayed slam every11s. At60%, adds a19yd grounded shout wave at10yd/s,22damage,1s tell. At30%, cadence×1.4. Hounds retain their identity and source spawn coordinates; no fireball hounds or made-up gun spell. Combat spacing applies to all moving companions. Player feel/clear time pending.

### 7.4 Ring of Law — Arena (M7)

DEC-093 supersedes the entry condition and stage 3 below. Stepping through ArenaGate04 starts the event at any time. After eight source beasts, two different champions of the six enter 2.5 s apart with 1700 health each and their own patterns, each with its own bar. Killing one leaves health and mana and opens nothing. Killing both counts as one victory and one drop.

Source (snapshot): High Justice Grimstone 10096 `npc_grimstone` announces; beast waves from the cage doors; one champion of six: Anub'shiah 9031 `boss_anubshiah`, Eviscerator 9029 (spell list 14331/15245/7121), Gorosh the Dervish 9027 `boss_gorosh_the_dervish`, Grizzle 9028 `boss_grizzle`, Hedrum the Creeper 9032 (Web Explosion 15474 on aggro; list 15475/3609/15474), Ok'thor the Breaker 9030 (list 15453/13323/13747/15254). Theldren 16059 `npc_theldren` and his team are the 1.10+ alternative, exported but outside Episode 1. 24 Arena Spectator spawns; gates ArenaGate01–04 (entries 161525, 161522, 161524, 161523). The event order comes from the C++ `npc_grimstone` script at M7. The FPS keeps the structure and the announcer, locks the gates (ENC-03), and re-attacks the champion with one §4 archetype per phase:

| Stage | Content |
|---|---|
| 1 | Gates lock; Grimstone's announcement (source text + sound); wave 1: 6 Fodder from the cages. |
| 2 | Wave 2: 4 Rushers + 2 Casters. |
| 3 | The champion, drawn from the six at random with a fixed seed per run: `Caster` (Anub'shiah, `Rocket` shadow), `Brute` (Eviscerator, Gorosh, Grizzle), `Charger` (Hedrum), `Heavy` (Ok'thor). HP seed 3,500; two phases: pattern, then pattern at 1.3× cadence with a Fodder closet. |
| 4 | Gates open; the exit switch; the Doom tally (LEVEL-03). |

---

## 8. Systems numbers (targets, with derivations)

### 8.1 Movement (MOVE-01..03), from Quake anchors at 1 unit = 1 inch, 1 yd = 0.9144 m

| Quantity | Quake anchor | Converted | Project target |
|---|---|---|---|
| Ground speed | 320 ups | 8.13 m/s = 8.9 yd/s | **9 yd/s** (WoW run is 7) |
| Ground accel / friction | sv_accelerate 10, sv_friction 4 | — | 10 / 4 (dimensionless, per-tick form as in Quake) |
| Gravity | 800 ups² | 20.3 m/s² = 22.2 yd/s² | **22 yd/s²** |
| Jump impulse | 270 ups | apex 45.6 u = 1.16 m = 1.27 yd | apex **1.25 yd** |
| Step height | 18 u | 0.46 m = 0.50 yd | **0.5 yd** |
| Player capsule | 32 w × 56 h | 0.89 × 1.56 yd | radius 0.45, height **2.4 yd** (DEC-040: BRD is built at WoW's scale; Nico asked for a yard more) |
| Eye height | origin +24, view +22 = 46 u | 1.17 m = 1.28 yd | **2.2 yd** (DEC-040) |
| FOV | 90° horizontal at 4:3 | 73.7° vertical | **74° vertical** (hor+), options 60–100 |
| Weapon switch | ~instant | — | ≤ 150 ms raise, cancellable |

### 8.2 Health, armor, pickups (ENC-07)

| Pickup (1.12 identity) | Effect | Cap |
|---|---|---|
| Greater Healing Potion | +10 health | 100 |
| Superior Healing Potion | +25 health | 100 |
| Major Healing Potion (overheal) | +100 health | 200 |
| Scroll of Protection | +1 armor or +5 in recovery caches (DEC-111) | 200 |
| Leather armor kit → "Armor 100" | armor = 100, absorbs ⅓ | — |
| Dark Iron plate scraps → "Armor 200" | armor = 200, absorbs ⅔ | — |
| Shot small / large | +10 / +25 Shot | 100 |
| Arrows small / large | +25 / +50 Arrows | 200 |
| Mana crystal small / large | +10 / +25 Mana | 100 |
| Weapon | the weapon + its large ammo | — |
| Prison Cell Key | opens the Detention Block door | — |

Armor absorbs the fraction from every hit until depleted (Quake anchor 30/60/80 %, collapsed to two tiers). Lava: 30/s while touching (Quake anchor). Death → last checkpoint with that checkpoint's loadout and armor at **100 health** (Doom's respawn, DEC-041); a death inside an arena restarts the encounter (ENC-08).

### 8.3 Simulation and rendering (ENG-02..04)

Fixed tick 60 Hz in `Fps.Core`; Godot applies `MoveAndSlide` with the tick's wish velocity; render interpolation on; look per frame. Projectiles are `CharacterBody3D`-free kinematic bodies with shape-cast continuous collision; hitscan is one `PhysicsDirectSpaceState3D.IntersectRay`; splash is `IntersectShape` sphere + LOS ray. Navmesh: `NavigationMesh` baked from the WMO collision at pack build, agents via `NavigationAgent3D` with avoidance on.

---

## 9. HUD layout (HUD-01..08)

**Current owner revision (DEC-051):** keep three regions but restyle bottom-left as an oversized WoW player/portrait frame with health and armor, centre attacks as a dragon-framed skill bar sized automatically to the available 1–3 modes, and top weapons inside a matching skill-bar frame. Cosmetic race and sex selection chooses the player's source portrait/voice identity. Add available source player vocal cues, enemies' own voices, and source blood/hit effects. The old no-face diagram below is superseded by this request; no class, race stats or inventory is added.

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ [1][ ][ ][ ][ ]  arsenal: empty slots until found        (boss bar, top-centre)│
│  ∞                                                                            │
│                                                                              │
│                                   +                                          │
│                                                                              │
│ ┌────────────────────────┐          Wand                                     │
│ │  HEALTH     MAGIC POWER│      [LMB]  [RMB]                                 │
│ │   100          ∞       │     Shoot  Missiles   ← the weapon's attacks       │
│ │ ARMOR 0      [key]     │       ∞       ∞                                   │
│ └────────────────────────┘                                                    │
└──────────────────────────────────────────────────────────────────────────────┘
```

Nico's layout of 2026-09-08 (DEC-046). Portrait block ≈ 36 % × 15 % of screen height at the bottom-left in `UI-DialogBox-Border` dark-iron recolor with `UI-StatusBar` fills; health and power digits ≈ 7 % of screen height (Skurri); the power caption is the family's word (Magic Power / Shots / Arrows / Mana); keys as their real icons inside the block. Arsenal top-left: `UI-Quickslot` (empty) → `UI-Quickslot2` + item icon + count when found, `ButtonHilight-Square` on the held one. Attacks bottom-centre: `UI-Quickslot2` faces with the modes' spell icons, LMB/RMB/MMB as the hotkey label, cost under each, `UI-Quickslot-Depress` while down. Reticle centre; boss bar top-centre in `UI-TargetingFrame` art; messages top-centre in `UIErrorsFrame` style. No other persistent elements.

---

## 10. Milestones

Each milestone ends with the named evidence in `docs/VERIFICATION.md` and is "verified for fixtures", never "player accepted", until Nico plays it.

| M | Name | Delivers | Acceptance evidence |
|---|---|---|---|
| **M0** | Stand in BRD | Global-WMO bake path in `Fps.PackBuilder` (WMO mesh, doodad sets, liquids, collision, navmesh, MOCV) → one BRD pack; `worlds.json` `globalWmo` entry; Godot `Fps.Client` on Forward+ boots into the pack at trigger 1466 with a free-fly camera; portal culling; borrowed shaders validated on Forward+ (or blocker recorded and Compatibility kept). | Bake receipt with group/doodad/liquid counts; three landmark captures vs MSUIClient at the same coordinates; p99 frame time table; the entrance floor raycast lands. |
| **M1** | Feel | `Fps.Core` movement (§8.1) + Jolt integration + raw look; wand primary with the 5019 kit, muzzle light, kick; one Fodder (Anvilrage Reservist) with wake/flinch/death/drop; checkpoint at entrance; the Quake-feel dossier opened (DEF-04). | MOVE-01..07 fixtures; WEAP-11 capture; TTK fixture; input-to-photon check. |
| **M2** | Arsenal | All five weapons, twelve modes, ammo kinds and caps, pickups, view models, status bar v1 with chunky numerals, weapon row, messages. | WEAP-01..11 fixtures; HUD captures at 720p/1440p; blind weapon identification; ammo-until-empty runs. |
| **M3** | Bestiary | Every §6 archetype on the route; navmesh pursuit; no enemy friendly fire; wake by sight/sound; drops. The map-230 snapshot exists (`data/vmangos/brd/`, exported 2026-09-08; rerun with `python tools/brd-snapshot/export.py`). | ENEMY-01..08 fixtures per roster row; route reachability run. |
| **M4** | Detention Block + Gerstahn | Rooms of legs 1–2 authored in `ep1.json`; lever door; encounter runner + `gerstahn.json`; arena lock; Prison Cell Key; checkpoint at the boss door. | ENC-01..04, ENC-08 fixtures; phase log; die-and-respawn fixture. |
| **M5** | Roccor | Leg 3, lava, Fireguards, the Heavy, `roccor.json`. | Same shape as M4 plus lava fixture. |
| **M6** | Grebmar | Leg 4, pens as gameobject gates, waves, `grebmar.json`. | Same shape plus wave timing log. |
| **M7** | Ring of Law | Leg 5, the event, the champion table and passage onward. | Ring fixture and continued play. |
| **DEC-087** | Full Blackrock Depths | All 29 encounters through the Imperial Seat, session checkpoints, nine weapons and exit tally. | Continuous episode bot clear, checkpoint retries, all champion and boss casts. |
| **M8** | Shell | Main/pause/options/end menus on the glue look, BRD zone music plus a quieter optional rotating CC0 action layer with independent volume (DEC-070), portrait states, secrets, sound ledger, performance pass, VERIFICATION baseline, fresh-PC build from MPQs. | HUD-08, PRES-04 including CC0 provenance/decode and manual mix review, ENG-03/04 evidence; PIPE-01 fresh-PC build receipt. |

---

## 11. Risks

| Risk | Why it is real | Mitigation |
|---|---|---|
| Global-WMO bake is new code | The ARPG's `worlds.json` only has tiled maps (Azeroth, DeadminesInstance, Stratholme, Kalimdor — **verified**); no zero-tile world has been baked. | The ARPG's `WdtReader` already parses the global MODF (**verified**), `WmoMeshBuilder`/`CollisionMeshBuilder` exist, and MSUIClient's clinical-check harness is a working load of BRD. M0 is scoped to exactly this. |
| Forward+ port of borrowed shaders | The ARPG is on GL Compatibility; M2 blend modes, liquid and particle shaders may assume it. | Validate at M0 on three landmark rooms; keep Compatibility as the recorded fallback. |
| Portal culling does not exist in the ARPG | It relied on tile streaming and overhead floor cuts; BRD is one WMO with many groups. | Implement MOPR traversal to a visible-group set per frame from the MSUIClient law; measure draw calls at M0. |
| Navmesh on BRD stairs, bridges and ledges | The ARPG has no navmesh (direct steering with a floor heuristic — **verified**). | Godot `NavigationMesh` bake from the collision at pack build; fallback to the server `.mmtile` via MSUIClient's `MmapFormat.cs` reader; last resort Quake-style direct steering with ledge checks. |
| First-person arms from WoW rigs | WoW models have no separate arm meshes; hiding geosets and framing a second camera is fiddly. | WEAP-09's fallback (reticle + kit) through M1; arms at M2. |
| ~~The map-230 snapshot needs a read-only route to the world database~~ | Resolved 2026-09-08. | Exported over `ssh` + `mysql -B` with `tools/brd-snapshot/export.py`: 1,095 spawns, 96 creature templates, 476 objects, 1,506 items, EventAI and scripts. |
| Wand and gun kits are visually thin | 5019/75 are small effects compared with staves. | WEAP-11's six impact channels (muzzle light, kick, sound, impact kit, flinch, shake) carry the feel; PRES-05 forbids inventing effects. |

---

## 12. Shadowforge City through the Imperial Seat

DEC-087 incorporates the former Episodes 2 and 3 into the same run. The Ring opens the next section. The bar door opens on Phalanx’s death. One Shadowforge Torch lights both source braziers with E in either order. Both are required for Magmus. Magmus opens the throne room. Moira and every other encounter must fall before the Emperor can engage.

---

## 13. The campaign (DEC-106, DEC-110)

One row per chapter in `data/campaign/alliance.json`. Each opens the next. `tools/author-campaign.py` writes the levels, bestiary and bosses from the source snapshots and may be run again at any time.

| Chapter | Hour | Objectives | Last |
| --- | --- | --- | --- |
| Northshire | morning to dusk | Take the Abbey bow. Defeat 12 kobolds at Echo Ridge and 10 Defias in the vineyards. Both groups have casters and leave arrows. | Garrick Padfoot appears at his shack at 1.85× size. |
| Elwynn Forest | noon to dusk | Defeat Mother Fang in Jasperlode Mine, kill 12 murlocs at Crystal Lake, then defeat Narg in Fargodeep Mine. | Hogger appears at Forest’s Edge at 1.4× size. |
| Westfall | evening | The Foe Reaper 4000 on the Molsen Farm. Sergeant Brashclaw at the Riverpaw camp. Old Murk-Eye on the Longshore. | Marisa du'Paige in the mine under Moonbrook |
| The Deadmines | underground | One after the other: Rhahk'Zor, Sneed's Shredder, Gilnid, the cannon and the Iron Clad Door, Mr. Smite, Captain Greenskin | Edwin VanCleef, then a film |
| Stormwind | 2 at night | After a film, the Pallid Horror in the Trade District. Then 24 Scourge in the Mage Quarter, the Patchwork Terror at the Cathedral, the Lumbering Horror in the Dwarven District and 20 Scourge in Old Town. | The Shadow of Doom in the Keep |

The arrow points to the current objective and follows local turns. Beat all tasks and the final boss to open the next chapter. Reloading an earlier checkpoint must reverse a boss reveal and keep the next chapter locked.

Acceptance per chapter: the bot finishes it, every objective can be finished with a fifth of its enemies to spare, no reward is weaker than what it replaces, and no enemy, pickup or guide lies where the player cannot walk or swim.

---

## 14. Decisions

All six open decisions were resolved by Nico on 2026-09-08 and are recorded in [DECISIONS.md](DECISIONS.md) as DEC-016 to DEC-021: repo `SuperUI-FPS`; Forward+; Episode 1 ends at the Ring of Law; the agent exports the map-230 snapshot read-only; weapon displays are BRD-tier, chosen at M2; the M0 walk fixes the Roccor/Grebmar order.


**DEC-059 (Nico; ENEMY-01, PRES-01):** Creatures visibly carry their source equipment on animated hand/shield sockets. Gerstahn carries a real BRD staff (Guiding Stave of Wisdom 11932) by explicit owner request; her original equipment record is dagger 10617. This cosmetic override does not change player weapon drops. Draw/attachment convention is borrowed from ARPG PackGear/CharacterWeapons; source equipment ids and item ids remain auditable.

### Owner correction — attack recovery and item profiles (DEC-060)

The weapon name clears the centre eagle silhouettes. Top arsenal uses only grey source stone without XP-style trim or a curved end. The wand secondary recovers for four seconds after release, with a dimmed icon and countdown; primary stays available. Named item candidates carry authored alternate fire profiles selected by the same run seed as their model. Family primary/ammo budgets stay stable. White-orb and held-lightning staff supers remain; alternate profiles are FPS remixes, not original item procs.

### Source chamber correction (DEC-061)

Gerstahn has no fence and no phase-spawned adds. Restore her complete source chamber group at its source positions and facing. Keep her key for later use on its source cell doors near the entrance. This supersedes the M4 arena-lock/closet acceptance and any old phase-table references below §7.1; death still resets the encounter. Other relocated doors require a source audit.

### Starter cadence correction (DEC-062)

Wand primary fires2.5shots/s, damage10, free. First boss stays400HP. Its fallback TTK ceiling doubles from the original5/s assumptions; other families retain their different firing rhythms pending measurements. No health inflation to undo the correction.

### Owner combat and movement correction (DEC-063)

Ordinary mobs take2–4 wand hits at2.5/s; tougher roles step up to60–120HP, heavies180–360. Ordinary attacks20–30damage, hound18, heavy40–50; existing tells/own spell kits remain. Source waypoint/random/group motion must be loaded from refreshed vmangos, not left static. Stationary source NPCs remain stationary. This supersedes the older HP and TTK tables; first boss400HP remains.

M8 correction (DEC-064): owner reports severe lag on Quadro RTX 4000. Profile actual frame/CPU/GPU costs, fix repeated NPC path queries and hidden rendering/animation, then measure the full arena at 1440p with 60 live projectiles. Entrance-only timing is diagnostic, not M8 acceptance.


**DEC-065 (Nico, floor pickup readability and manual play):** Nearby floor icon cards must not flicker between items. Arrange cards within 0.9 yd horizontally and 0.3 yd vertically on a shared billboard plane and synchronized bob, in separate slots ordered key, weapon, health, armor, ammo, then definition id. Preserve physical pickup positions and collection rules; keep world depth testing. Manual play uses no QA flags and no scripted input. Stop automated gameplay when the owner asks to play; do not restart the bot without renewed authorization.


**DEC-066 (Nico, room aggro / RMB / scarcity / basic wand):** Ordinary enemies and the three roaming/open-room bosses acquire a player they can see within 40 yd; Ring champions still obey the event trigger, with world line of sight still required; source positions/patrols remain intact and ranged enemies retain their firing distance. Wand secondary gains an explicit `AutoCharge` delivery option: a click starts the 0.8 s charge, fires once automatically even after release, then recovers for four seconds. Holding does not repeat; clicks during recovery do not queue. Switching cancels the pending charge. Other Charge modes retain hold/release behavior. The HUD shows charging even after the initiating click ends. Basic wand source travel/impact effects are smaller and shorter, with reduced muzzle light/kick; spell identity and damage remain unchanged.

Ammo is a limited resource: remove automatic 50%-accuracy cache funding and repeated per-room bundles. Keep at most one floor pickup per ammo kind per room (small in corridors, large at boss fights and secrets), one routine health pickup (two at boss fights), and authored armor/secrets. Only ranged suppliers (Gunners/Casters/Priority) and Heavy/Brute rows drop one small cache; routine melee/fodder/hounds do not drop a refill. No adaptive lowest-resource replenishment in the shipped roster. A weapon pickup still grants its large ammo. LEVEL-02 means any seeded drop plus the starting wand can complete the route; it does not promise enough local ammo to fire one finite weapon exclusively or sustain missed shots/supers. Budgets report finite-ammo shortfalls honestly rather than automatically eliminating them. Player tuning acceptance and full-route verification remain outstanding. No bot restart or interruption of the player's current game.


**DEC-067 (Nico, starter gun / earned ammunition / lamps):** Replace the starting wand with `starter-blunderbuss`, slot 1: Percussion Shotgun (item 15323, green quality 2, item level 50, required level 45 in the exported vmangos catalog). It is the unlimited-ammo fallback: six 5-damage pellets at 1.4 shots/s, tight 8-degree spread; RMB autocharges a stronger shotgun blast for 0.35 s and recovers for four seconds. Source gun kit 19503; no wand/torch start. The other four families remain seeded boss upgrades, including the stronger finite-ammo blunderbuss. Five slots and four boss drops remain. Starter HUD says SHOTS infinity. Earlier 40-wand-hit and wand fallback tuning is superseded for manual testing; no new boss-time claim.

Floor ammunition is visible/collectible only while the arsenal owns a finite weapon consuming that kind; enemy ammunition drops are suppressed when no held weapon uses them. Unlimited starter never unlocks Shot pickups. Dormant authored floor ammo activates when an applicable weapon is acquired and deactivates on checkpoint rollback. Ammo has no pickup/use prompt. Health/armor/secrets remain authored. This keeps all seeded orders supported without stocking ammo for weapons not yet earned.

Lamp correction supersedes the DEC-047 blanket unlit multiplier: retain the source texture and opaque material, preserve its darker casing, and derive HDR emission only from bright source texels. Do not replace real lamp geometry or disguise missing texture/blend data with arbitrary quads. Record source asset/material checks, boot shader errors, and pending player visual acceptance. Boot normal play after changes per Nico's request; no bot.


**DEC-068 (Nico, HUD moves upward/off-center after resizing):** The portrait, attack bar and arsenal are screen-space controls independent of weapon pose, recoil and sway. Recompute their edge/center anchors and uniform UI scale on viewport resize, including maximize/fullscreen changes; use the original layout scale consistently when constructing replacement fire-mode cells. Portrait stays bottom-left, attack bar bottom-center, arsenal top-left. A weapon switch cannot move the HUD. Evidence must distinguish layout coordinates/build/boot checks from player visual acceptance.


**DEC-069 (Nico, trigger audio and gun identity):** A player shot has an immediate firing cue independent of whether its cast phase has a visible model. `FireSoundKitId` explicitly binds a source SoundEntries kit, played once per trigger/beam presentation pulse on the player's Combat bus. Impact sounds remain separate. Guns use SoundEntries 1148 GunRelease (GunFire01–03), bows 1146 BowRelease; do not mistake spell 3018's BowRelease binding for gun audio. Other modes bind the inspected source cast sound of their selected spell. Prewarm these source sounds. A missing cast effect must never suppress firing audio.

Guns present physical shot/slug attacks: replace hunter Scatter Shot 19503 and its fireball travel/impact art, and Aimed Shot 20904's magic visuals, with the effect-free physical shot kit 3018. Pellet damage stays instant; without a travel model, resolve presentation at the hit immediately, once per shot for impact audio, and never create three flying fireballs. Starter spread tightens from 8 to 3 degrees (RMB 10 to 5) for reliable room-distance hits; retain damage/cadence/ammo until manually assessed. Named gun primaries share the family pattern; authored alternatives remain slug penetration/heavy slug/wider blast, not random spells. Names/models come from vmangos; FPS attacks are deliberate authored profiles, not claimed vanilla item powers. Record that distinction and the current mapping for the owner. Boot normal play after changes; no bot.

**DEC-070 (Nico, enemy silhouettes and action music):** Keep source creature/spell identity and the existing dodge grammar. Reserve ARPG sphere accents for deliberate slow explosive attacks; Warden Hooked Net uses its actual source net missile, Torturer fires narrow ARPG bolt accents and a ground shadow sweep, and Gerstahn's Mana Burn fan uses narrow bolts alongside her distinct slow purple orb. Borrow the ARPG tapered bolt accent locally, aligned with the projectile; it complements source cast/impact kits. Ground wave tells must face the same direction as the damaging wave. No change to enemy HP or starter fire rate. Counterexample: every ranged enemy throwing the same sphere. Evidence: source/data/core fixtures, then player review; no bot.

P4/PRES-04 owner exception: add three CC0 fast metal/electronic action tracks as a secondary, quieter layer beneath BRD audio. Keep an independent Action music volume/off control, pause transport with play, rotate tracks without immediate repeats, and fade transitions. Record original author, source page, CC0 URL, download URL and SHA-256. Audio remains in ignored _work; a reproducible opt-in downloader is source-controlled. This exception covers background music only. Decode/mix diagnostics are fixtures; only Nico accepts the sound/feel. Relaunch normal play after these changes.

**DEC-071 (Nico, complete hall spawns / sight pursuit / red damage flash):** Restore all ordinary hostile snapshot spawns in the entrance/Detention main hall and immediate exit thresholds, not merely creatures near the authoring route line. Audited WoW footprint X440..555/Y-165..0/Z-70..-58 contains36 hostile faction54 source guids;17 were staged and19 omitted. Keep their own roster, display, equipment, position, facing and source motion; preserve source friendly omissions. Gerstahn chamber remains the complete five actors47250..47254. Other Detention side corridors/cells still require broader completeness audit; do not claim the whole dungeon is complete.

ENEMY-08 overrides DEC-066's40yd cap: detectionRange0 means unobstructed sight at any distance; ordinary rows and open-room bosses use0. Closed world geometry still blocks sight; no camera-facing requirement. Idle LOS checks may be staggered at100ms for CPU cost, then wake and immediately approach. Positive ranges remain explicit optional encounter constraints. Melee closes; ranged closes to its existing firing band, preserving distinct attacks. Attack reach/speed/tells unchanged, Ring remains event-spawned. Counterexample: a clearly visible dwarf at60yd stays asleep due to a distance cap. Evidence: sight/blocked-sight/pursuit core fixtures and manual play; no bot.

HUD-05/PRES-06: taking damage flashes the entire viewport red, including the centre, with a short fade (0.3s), bounded opacity and no accumulating opaque overlay; repeated damage refreshes the flash. Reticle remains readable. This replaces the previous four rectangular edge indicators. Evidence: damage-funnel binding/build plus manual visual review. Preserve profiles; normal play is booted after changes under the standing owner instruction.

**DEC-071 expanded owner scope:** Nico asked whether the starting run contains every pack, so the main-hall-only audit is superseded by `data/episodes/ep1-opening-coverage.json`: source-floor bounds for the full opening Detention Block/Gerstahn area, plus any patrol crossing those bounds and the transitive closure of its source groups. The read-only snapshot requires149 hostile actors including Gerstahn; all149 are now present exactly once. Restore87 omissions total (19main hall,68adjacent galleries/cells/pack members). Stage the adjoining northern/southern galleries separately; Gerstahn retains exactly her four source companions. Friendly slaves/quest prisoners are excluded from enemies. This is complete against the named opening footprint/snapshot, not a claim that legs3–5 or allBRD are complete. New side galleries are off-route and have no invented refill caches. Rerun `python tools/audit-opening-spawns.py` to guard completeness; source export remains untouched.

Nico also requested bow/staff firing quality. All43base/item-profile modes bind immediate source firing sounds: BowRelease1146, GunRelease1148, Fire Cast1484, Magic Cast1641, Ice Cast2559, Nature Cast2561, FrostNova3076. Allsource variants decode with nonzero duration and full source gain on the player Combat bus. Lightning now has one channel audio voice refreshed by actual paid beam ticks; no stacked sound per visual pulse. It stops within100ms of release, empty mana, switching or pause. Listening/feel remains for Nico; no bot input.

DEC-073 Ring update: every champion now opens with at least two dodge responses. Gorosh/Grizzle/Eviscerator have a source-kit committed charge and delayed6yd slam; Grizzle also has a jumpable Ground Tremor. Ok'thor pairs an arcane rocket with a floor wave; Anub'shiah has a three-bolt fan plus web wave; Hedrum pairs poison bolts with web wave. Source spells remain the same; phase changes/cadence and source event waves remain. Gerstahn already has fan/orb/wave variety and is unchanged.

DEC-073 visual refinement: warning outer boundary/radial countdown are floor-conforming additive light with soft alpha edges/halo. Expanding waves likewise use a thin core and faint glow. Source Spell Creator geometry and ARPG AttackAccent blending; damage area/timing unchanged.

DEC-074: all magical accents share soft additive/alpha layers, not only Roccor. Opening Torturer uses a small luminous core with layered spiral trails instead of a tapered triangle, retaining14032 source kit/damage/speed/fan. Warden net14030 travels12.375yd/s (+12.5%). Player weapon energy uses the same soft accents; source solid net/arrow/debris materials remain identifiable.

**DEC-075 (Nico, full bot run reauthorized):** Resume a complete entrance-to-Ring exit bot run, measuring total elapsed time including deaths, per-leg combat pressure, boss behavior, spell readability and frame pacing. This explicitly supersedes the previous no-bot instruction for this audit. Use the current +25% movement profile, normal damage/ammo/spawns and earned weapons; record seed/build/input and external renderer contention. Repair missing bot habits before tuning game difficulty. No skipped room, teleport, granted weapon or artificial durability qualifies as a full clear. Capture real attacks during the run, distinguish objective telemetry from visual judgment, and leave player acceptance to Nico.

DEC-075 measured follow-up: seed7 full run exits at540.3s game time;542.4s fixture including2s tally capture,593.3s wall including render/capture overhead,5deaths,133kills,4bosses,18/18route rooms. All boss drops earned. This is a complete fixture, not player acceptance. Grebmar exposed bot wall pushing and distance-threshold weapon thrashing: add local collision/nav escape scoring and bow selection hysteresis before the second run. HUD now chooses the closest awake living boss within60yd and restores that bar after another boss dies/resets; enemy aggro remains unchanged. The60yd presentation cutoff is a DEF-01 readability choice: a boss180yd away cannot own the status bar of the current room. Performance run1 is poor and contended: boss-room medians22–27ms, p99~39–43ms at1440p/vsyncOn with other Godot renderers running; no ENG-03/04 pass. Second run adds GPU/render-CPU/physics samples and actual-fire-delayed captures.

DEC-075 final: two fullseed7clears exit540.3s/532.2s; all4bosses. Bot-only active-pattern/ledge refinement separatelypassesRoccor59.3s,no deaths. HUD60ydclosestawake presentation fixed; gameplaydataunchanged. Performance remainsunverified/failing as documented in docs/VERIFICATION.md; onlyNicoacceptsplay.


**DEC-076 (Nico, QuakeDoom intensity):** MOVE-01/02 base horizontal movement increases 20% for player and enemies: 9→10.8 yd/s before the saved shared 0–50% option, so default +25% now gives13.5 yd/s. Scale stopspeed/air cap with it; source patrol/formation conversion remains relative to the historical9yd/s so those also gain20%. Jump/gravity, damage, firing and projectile clocks stay authored. WEAP-11/PRES-05: gun/arrow hits produce larger directional source BloodSpurt sprays, bounded to one spray per target per60ms; elementals do not bleed. Guns emit short rising source SmokeToon01 wisps at the barrel in the view-model world, including effect-free physical gun kits. PRES-04: frequent staggered nearby source creature vocals with same-creature cooldown, bounded simultaneous voices and no immediate kit-variant repeat; no fabricated speech. Loop source SoundEntries6597 BlackRockDepthJail/BlackRockJail.wav throughout the authored prison footprint (audited opening bounds plus entrance tunnel), fade over2s, raise BRD music6dB there and duck the optional action layer8dB. Preserve saved volume/mute settings. Successful weapon pickup uses the selected race/sex cheer; useful health below100 before collection uses thank, shared8s throttle. ENEMY-03/PRES-05 magical projectile accent RGB energy4x, impact3x; retain colors, soft additive alpha, distinct bolt/orb/net silhouettes and current hitboxes. These are FPS presentation adaptations using source artwork/recordings, not source-model parity. Unacceptable: faster player alone, silent physical gun muzzle, a choir on every tick, health thank-you at full health, dungeon ambience missing between rooms, or opaque energy balls. Required evidence: movement/core tests, source pack build, targeted intensity QA/captures/decoding and normal boot; subjective loudness, gore and feel remain Nico's acceptance.


## DEC-077 — louder metal, three Roccor attacks, opening precision and swing pressure

Nico's current feedback overrides DEC-076 music ducking and previous opening HP targets. WEAP-06/ENEMY-02: opening ordinary entries8889,8890,8891,8892,8912,8921 use60HP, two full starter blasts or one full2x headshot blast; pellet misses still matter. This applies to those roster rows wherever reused. Bosses, area damage and magical attacks have no headshot bonus. Author a bounded critical region per eligible row; humanoids use source animated helmet socket11, hound uses an explicit gameplay head region. Physics reports hit geometry; engine-free rules calculate the multiplier. ENEMY-03/DEF-05: melee dwarves may periodically deliver their existing source strike spell as a bright, directional, jumpable ground arc after an0.8s sword wind-up,6–8s staggered cadence. Existing ranged secondaries remain. ENC-02: Roccor's source Ground Tremor6524 is active from full health, alongside the existing orb and charge/detonation. AUDIO: remove the12dB action-track pad and8dB prison duck; player volume/mute stays authoritative, source prison ambience stays continuous. Music research must cite creator license pages; source-only distribution and pinned ignored downloads remain mandatory. Fixture verification is not player acceptance.


## DEC-078 — faster metal and Nico's Frag Pulse

Nico requests the currently playing Untitled Metal Track sped up40%, and use of his own downloaded AI music Frag Pulse. Render Untitled at1.4x tempo with FFmpeg atempo, preserving pitch (145.20s becomes about103.71s); pin original and derivative hashes plus reproducible transform. Add Frag Pulse unchanged as optional user-provided audio and play it first on the next session, then retain shuffled rotation/crossfades. Per-track provenance overrides the playlist's default CC0 tag; never label Nico's track CC0. Original download remains untouched. No machine paths/audio binaries ship in source; assets stay in ignored _work/action-music. User-provided files have no automatic public download. Existing game volume and prison ambience remain as DEC-077.


## DEC-079 - pursuit snarls,56% rock default, explicit headshot confirmation

Nico wants nearly constant hound pursuit snarls and music56% by default, and questions headshot registration. Source attack kit574 offers five hound snarl variants; play them with0.1s gaps for up to two nearest active hounds, following their positions, stopping on death/idle/out of range, pausing with gameplay. Keep source gain0.7, remove ambient attenuation for this dedicated pursuit layer, avoid immediate variant repeats and suppress duplicate attack cues. ActionMusic default becomes0.56; existing saved choices remain authoritative (Nico already selected0.56; BRD bus remains his saved0.4). Head-shape collision is authoritative for a physical direct critical hit: don't reject it using a later animated transform. Body/capsule hits retain the engine-free bounded head-region test,2x multiplier, and no boss/magic/splash bonus. A confirmed critical gives a0.3s orange crosshair tick plus throttled Headshot text in the existing source-font HUD. Verify actual pellet registration at multiple ranges and moving actors, source snarl cadence/variants, pause/death behavior, and normal boot; only Nico accepts the feel.


## DEC-080 - two starting weapons and headshot voice reactions

Nico requests an infinite shotgun plus a limited stronger multi-hit weapon at BRD entry, and character-specific headshot approval. WEAP-01/ENC-09: data/game/weapons.json startingLoadout defines slot1 starter-blunderbuss and slot2 blunderbuss with12Shot, source item13139 and its authored profile. Start selected on slot1. Finite primary stays8x7damage/1shell; charged0.6s secondary becomes65damage per target, up to3 distinct targets,2shells. Exclude both starting weapons from boss drop pool; first boss still gives a seeded staff, three later weapon unlocks total, fourth boss has its existing exit/key reward. Checkpoints preserve both weapons and the saved ammo, no bonus pickup ammo during initialization. Fix pierce limit's off-by-one and treat head/body as one pierced enemy; physical direct piercing hits may critically hit. Headshots use selected race/sex source congratulate emote (all16 available),6s cooldown shared with pickup speech, one utterance per pellet burst and no overlapping player speech. Prewarm source lines. No new art, invented voice or source spell. Fixture evidence must cover exact starting ammo, paid multi-target shot and hard target limit, checkpoint restoration, pool uniqueness, all16voice maps/decodes and actual headshot-triggered speech. Numbers remain subject to Nico's play acceptance.


## DEC-081 - replace second starting gun with six paid RMB blasts

Nico supersedes DEC-080's two-weapon start: retain one infinite-LMB shotgun, move the65damage/up-to3-target charged piercing attack to its RMB, and start with six uses (12Shot reserve,2per RMB). Fire modes may specify an ammoType override; primary remains AmmoNone. HUD shows remaining RMB blasts separately from LMB infinity. Normal shell pickups replenish the finite shared Shot reserve. Starting loadout supports an explicit ammoType without a second weapon; all four boss weapon rewards return, and Guttbuster's original120damage profile is restored. Preserve DEC-080 headshot voice reactions and corrected distinct-target pierce limit. Check ammo consumption through six paid uses, dry seventh RMB, continued unlimited LMB, refill and checkpoint restoration. The earlier two-gun evidence is superseded, not acceptance of the final design.


## DEC-082 - instant shotgun RMB, recovery fill and reactive ready light

Nico rejects starter RMB charging: click fires immediately; the former charging fill now climbs during recovery, then the source action-button highlight pulses briefly like a reactive ability. Starter secondary becomes press-only instantaneous Pierce (65 damage per target, up to3 distinct enemies,2 Shot,12 starting Shot unchanged) with1.6s post-shot recovery, preserving the prior0.6s charge plus1s recovery cadence. Cast and aim resolve at the click from the camera ray; muzzle travel remains cosmetic. FireMode may use PressOnly for one event per click and InstantHit for a Pierce ray. Recoveries cannot prequeue shots; held RMB cannot automatically spend another charge. LMB remains unlimited and usable during RMB recovery. Cooldown fill uses the existing source status-bar texture, with a0.9s gold source ButtonHilight-Square ready pulse only when ammo remains. No ready pulse at empty, on initial spawn, or on merely selecting a weapon. Check immediate kills through the crosshair, distinct3target limit, world obstruction, click/recovery cadence, six-use budget, and cooldown/ready/expired/empty HUD captures. Current feedback supersedes DEC-081 pre-fire charge; all other ammo and voice behavior remains.


## DEC-083 - centered shotgun damage must meet the two-body/one-head contract

Nico repeatedly observes3body shots and nonlethal headshots on opening dwarves.60HP equals exactly12 ordinary5damage pellets or6 critical10damage pellets; random3degree spread made the former target require perfect pellet registration, even with the crosshair centered. The prior5yd fixture did not establish ordinary-range behavior. Current feedback overrides DEC-077's full-pellet caveat for centered starter shots. FireMode.CenterPellets resolves a crosshair hit as the whole pellet budget (6x5=30), classified once before wound animation changes head pose;2x head remains60. The full budget goes to that target, never stacks with scattered damage. If the center misses, ordinary spread remains glancing damage. Walls still occlude, no enlarged hitboxes/target snapping/health reductions, same refire and unlimited LMB. Source multiple travel streaks, muzzle smoke, blood spray, and headshot speech stay. Finite RMB remains DEC-082. DirectDamage exposes the per-shot budget in the core table. Verify normal episode-staged health plus actual fired body/head shots at5/15/25yd across the opening entries, and moving actors; report exact health after each click and distinguish centered from glancing aim. Earlier close-range/per-pellet fixtures are insufficient evidence of this contract.


## DEC-084 - staff fire shows spells and plays audible elemental cues

Nico reports icon-like shapes in front of staff shots and inaudible fire/frost cues. Stop mounting the staffs' source hand-cast models on the first-person viewmodel: FireMode.ShowCastVisual may disable that phase without affecting sound or gameplay. Keep the actual source Fireball/Frostbolt/Arcane missile, lightning, impact and nova effects. Staff cast sound must remain independent of mesh creation. Prewarm all source staff sound kits from every item profile; play them immediately on a dedicated player-spell mix feeding the user's Combat volume. Apply modest compression/makeup gain to these quiet source spell cues only; gun/bow/music levels and user preferences remain unchanged. Retain bounded channel playback, and show Frost Nova at the player's feet in world space rather than attached to the staff. Verify every authored staff profile/mode through actual fire input, source sound identity, active playback/bus output, projectile/channel/impact effects, and screenshots without viewmodel cast shapes. No new generic art or invented sounds; no gameplay tuning implied.

DEC-084 visual review also identified source Frostbolt259 emitter2 as large snowflake cards and Arcane408 glitter as screen-filling stars. Per-mode HiddenTravelEmitters omits Frostbolt emitter2, while TravelParticleScale scales remaining frost quads0.5 and arcane quads0.2; missile geometry, mist and the existing orb accent stay. These adjustments apply to player weapons only. Nova is lifted0.12yd above the feet to avoid floor clipping.

DEC-084 schema name: HiddenTravelEmitter is the nullable single source emitter index. Keep its source-motion binding alive but hide/disable rendering; do not free a node still referenced by the source animation callbacks.


## DEC-085 - boss specials, delayed Roccor activation and headshot glow

Nico requests two distinct Houndmaster specials, a softer particulate/additive Roccor ground ring, a24-small-boulder radial volley every15s, Roccor staying home until Gerstahn is engaged, and a glowing top-center headshot confirmation. ENC-02/DEF-05: adapt Grebmar Pummel into a moving1.75s whirlwind (six8damage radial pulses,4.5yd,1s tell) and Demoralizing Shout into a three-projectile ranged concussion volley (18damage,16yd/s,0.9s tell). These replace the old Pummel/charge specials; retain phase2 grounded Shout and source hound releases. Roccor retains his existing three attacks and gains24distinct horizontal Boulder missiles at12yd/s,12direct/1.2yd8splash,1.1s tell;15s cadence is phase-independent, serialized behind any committed tell/charge. Source Boulder9483 travel is an explicitly requested cosmetic adaptation of Earth Shock13728, not a claim that vanilla Roccor cast9483. Existing Pummel sound/identity remains for the whirlwind, with source15589 Whirlwind impact art. No health changes.

Encounter ActivateAfterEncounter gates idle pathing, sight and group wake until the prerequisite runner is awake/dead; direct player damage intentionally engages a boss. Death resets the gate when Gerstahn remains unbeaten/asleep. Source spawn/path coordinates stay intact. EnemyAttack supports spin movement during its existing repeated Fire pulses, a travel-only source kit, and particulate ring presentation.360degree fans divide by count to avoid duplicate end directions. HUD headshots use a separate source-font gold-white additive flare below the boss bar, brief rise/pulse/fade, independent of pickup messages; only actual critical events trigger it. Required evidence: core timing/reset/unique-direction tests, targeted runtime attacks/gate/headshot captures, build/source gates and visible normal boot. Fixture verification does not establish player acceptance or full-arena performance.

DEC-085 evidence: --boss-upgrade-qa --seed=7 PASS at _work/boss-upgrade-qa/20260910-193431/results.json; gate/input/headshot/24-ray/pulse assertions and six captures, 131 core tests, clean builds. Actual boulder launches may defer behind committed tells/charges (observed 16.133s and32.516s); timer is15s. See docs/VERIFICATION.md for fixture restrictions. Headshot flare uses source Cooldown/star4 and Friz with additive layers. Player acceptance remains Nico-only.


## DEC-086 - hound headshots follow the visible animated head

Nico again reports nonlethal hound headshots. WEAP-06/ENEMY-02/PRES-01: a centered starter blast to the visible Bloodhound skull or muzzle must kill in one shot, including running/biting poses. The prior fixed head point (eyeHeight0.7 plus0.35 forward) and fixtures aiming at that same point did not establish this. Bind the query region to DarkHound's actual animated muzzle attachment17 with a small source-local offset back toward the skull; include Mastiff's1.15source scale. EnemyRow.HeadOffset may specify a three-component local offset; existing humanoid defaults remain. Keep physical-only2x critical damage, normal HP and ordinary torso damage. No full-body critical region or target snapping. Required evidence: baseline failures and fixed actual shots aimed independently at source skull bone22/key6 and muzzle17 in multiple poses, angles/ranges and live pursuit; inspect aim screenshots. A fixture aimed at Enemy.HeadCenter alone is insufficient.

DEC-086 final coverage: Attachment_17 local offset [-0.1,0.04,0], world radii 0.45yd Bloodhound / 0.5yd Mastiff. Baseline 12/12 visible-head shots failed; final independently aimed runtime fixture passed 120/120 plus torso control at shared +25% speed: _work/hound-head-qa/20260910-194915/results.json. See docs/VERIFICATION.md for conditions and intermediate failures. 132 core tests pass; player acceptance remains Nico-only.

## DEC-087 — Blackrock Depths through the Imperial Seat

Nico, 2026-12-17. Supersedes the Ring endpoint and ranged-only scope (SCOPE-01, LEVEL-01/03, WEAP-02/03, HUD-02, ENC-08/09, DEC-018/030/041/085). One continuous map. All authored bosses must fall before Dagran can engage. The Ring remains a seeded champion event. Death rewinds the current session to the last checkpoint, including exact health, armor, selected weapon, ammunition, enemy population, floor items, keys, doors, switches and objectives. No save on disk. Checkpoints are taken outside active boss patterns.

The starter shotgun keeps its controls. Add a sword and axe using a directional, line-of-sight limited Burst with a reach, arc and target cap. Add a wand and crossbow. Keys 1–9 and the wheel select weapons. Opening floor weapons are excluded from the seeded boss pool. Roccor waits until the first boss is dead and the staff has been claimed. Supply drops replace exhausted weapon rewards. Extend PRES-05 with timed, school-colored layers around the source kits, using the December MSUIClient workshop as the visual target. All tuning remains provisional until measured.


## DEC-088 — Moving spell forms

All boss specials, including all six champion choices, declare a signature in their attack rows. Capture windup, release and dissipation in Godot. Include weapon spell contacts and respect the shot archetype. A release count alone cannot establish visual quality.


## DEC-089 - Opening hall and sight (ENEMY-08, LEVEL-01, ENC-08/09)

Nico wants enemies to engage on clear sight and one opening weapon upgrade. Active ordinary enemies and eligible bosses use unrestricted line of sight (detectionRange 0). Keep world occlusion, encounter locks, Ring triggers, streaming and attack ranges. Place the sword alone in the main hall at (495, -90, -62.2) beyond the ramp. Remove the entrance wand and its mana. The wand joins the seven unique seeded boss rewards, with a staff still first.


## DEC-090 - Section music (P4, AUDIO, PIPE-01)

Nico requested fast, heavy instrumental metal across BRD with changes by section. Original ElevenLabs Music v2.5 tracks are optional local assets in _work/action-music. Keep their provenance, hashes and playback gains in data/audio/action-music.json. Do not redistribute audio or store signed links. Cellblock Overdrive opens the prison through the Ring, Piston Choir opens the district from Loregrain through Panzor, and Crown of Cinders opens the Seven through the throne. Each section also rotates the shared tracks. DEC-078's Frag Pulse stays available as the fallback opener. Use the nearest room waypoint with extra weight on floor height, two seconds of stable section change and the existing three-second crossfade. Keep pause and Action music volume controls.


## DEC-091 - Bundled project soundtrack (PIPE-01, Nico)

Supersedes the local-only distribution of the DEC-078 and DEC-090 tracks. Ship Frag Pulse, Cellblock Overdrive, Piston Choir and Crown of Cinders directly in `data/audio`. Verify the four approved MP3s by path and SHA-256. Client audio stays in locally compiled packs and optional third-party music stays under `_work`.

## DEC-111 - Campaign and BRD audio and supplies

Ordinary kills 10, 30, ... drop a small potion, 20, 40, ... a +5 armor scroll in addition to the roster. Restore cadence with checkpoints. Add a potion and scroll near both Northshire objectives and near each of Elwynn's four fights. One enemy speech channel with boss priority. Area, sustained combat and boss music slots follow [the soundtrack guide](docs/MUSIC.md).

## DEC-112 · Campaign playtest adjustments

Show one stage at a time with a countdown that continues into overtime. Restore the clock with the checkpoint. Northshire goes through the mine and vineyards to Garrick. Elwynn goes through Jasperlode, Crystal Lake and Fargodeep to Hogger. Preserve armor, reduce early healing, place arrows before Mother Fang, slow base bow primary to four arrows per second, and draw local wildlife into the opening forest crossing. Respect humanoid display metadata. Animate ripples from the local splash and wake BLPs.

## DEC-113 · Soundtrack on first launch

A checkout includes 17 verified MP3s. Seven area themes, two combat themes and four boss cues play through DEC-111 routing on a fresh install. Keep Crown of Cinders as the throne opener. A player can override a single slot with numbered files under `_work/music/`. No additional download or copying is required for the score.
