For installation and first launch, follow [README.md](README.md). Stop if the player lacks their own 1.12.1 MPQs.

# Azeroth FPS — agent guide (any agent: Claude, Codex, Cursor, a human)

A new session starts with [docs/HANDOFF.md](docs/HANDOFF.md) (state, commands, open bugs, next steps, lessons). Then read, in this order, before changing anything: [FPS-LAW.md](FPS-LAW.md) (binding: what the game is and how to decide what the spec does not say), [SPEC.md](SPEC.md) (Episode 1 content and milestones), [DECISIONS.md](DECISIONS.md) (choices already made under the law's ladder). Current feedback from Nico overrides all three; when it does, update the rule, the spec row and the decision together.

## What this is

A Quake/Doom-style first-person shooter in the real vanilla 1.12.1 world: Blackrock Depths, and a campaign that starts in Northshire (DEC-106). Built in Godot 4.6 .NET (C#), Forward+, Jolt, on the SuperUI-ARPG asset pipeline (approved by Nico 2026-09-08). No classes: the weapon is the class. Old-school status bar in FrameXML art. See SPEC §1–2.

## Standing rules (short form; the law files have the why)

1. **The ladder decides.** When the spec is silent: Quake feel → Doom level design → 1.12 source data → SuperUI-ARPG convention → MSUIClient rendering law → simplest green option, recorded in DECISIONS.md (FPS-LAW DEF-01). Never invent an Azeroth fact; never import a modern-FPS or MMO convention (DEF-02).
2. **Grammar over enumeration.** A weapon is a row in `data/game/weapons.json` using the §4 shot archetypes; an enemy is a row in `data/game/roster.json` using the §5 enemy archetypes; a boss is a `data/encounters/*.json` in the MSUIClient encounter schema shape. Extend the vocabulary in the law first if something does not fit (DEF-05).
3. **Numbers are targets until measured** (DEF-03). 1.12 health and damage are never used as-is. Time-to-kill bands are the acceptance condition.
4. **Nothing generic ships** (P4): real WMO, real creatures with real spells, real spell kits, real sounds, real UI art, real fonts. No Godot default particles or theme anywhere.
5. **The simulation is engine-free** in `src/Fps.Core`, fixed-tick, unit-tested; Godot collides and renders (ENG-02). Look is per frame from raw mouse deltas (MOVE-05).
6. **Borrow, don't rebuild** (PIPE-02). `Arpg.Formats` and `Arpg.PackBuilder` are project references under `vendor/SuperUI-ARPG/src` (DEC-092); runtime scripts copied from it live only under `godot/scripts/Borrowed/` with their source path in a header. Reader fixes go upstream as an ARPG PR. MSUIClient is read-only law and never a build dependency.
7. **Scope is closed** (§11): no classes, levels, XP, gear, inventory, loot, quests, vendors, mounts, multiplayer, controller. Other places come as campaign chapters (DEC-106), never on the side. A stub for an out-of-scope feature is deleted, not kept.
8. **Evidence, not claims.** Tag changes with rule IDs; QA entry points are `--<feature>-qa` flags writing to `_work/<feature>-qa/<run>/`; record build/seed/profile/input source; "implemented", "verified for fixtures" and "player accepted" are different states and only Nico grants the last. Performance is measured under the full arena workload with ordinary scheduling.

## Distribution boundary (inherited from SuperUI-ARPG)

- DEC-091 and DEC-113 permit the 17 owner-supplied soundtrack MP3s pinned by path and SHA-256 in the source gate. Ship gameplay definitions under `data/` and all compiler source. Never commit MPQs, extracted models/textures/audio, generated packs, builds, saves, credentials or machine paths. `_work/` is ignored. `python tools/check-source.py --staged` gates every commit; do not bypass it to add assets.
- Player setup uses this public checkout and the player’s own complete 1.12.1 MPQs. Never require a sibling checkout, SQL, SSH, a database dump or a prebuilt cache.
- The map-230 vmangos snapshot under `data/vmangos/brd/` is produced **by an agent** as a read-only export (DEC-019): `SELECT` only, through MangosSuperUI's `/Database/Export/mangos/<table>` endpoint or `ssh` + `mysql -B` on the box, with `provenance.json` recording the query, row counts and hashes. Agents never deploy, restart, or write to a server or its database, and never run the export against anything but the world database.

## Setup and local development

- Windows, .NET 9 SDK, Godot 4.6.3 .NET/Mono (the C# edition), and the 1.12.1 MPQ path.
- `.\tools\compile-data.ps1 -ClientData '<path>\Data' -Godot '<Godot .NET console executable>'` builds the in-tree compiler, adds the global-WMO bake for BlackrockDepths, validates `data/` ids against the DBCs, builds `Fps.Core` tests and the Godot client. Rerun after interruption; valid stages are reused.
- Run: `& '<godot-mono>' --path .\godot`. QA flags per milestone (each writes evidence under `_work/<name>/<utc>/` and quits): `--m0-qa`, `--m1-qa`, `--m1-shoot-qa`, `--m2-qa`, `--viewmodel-qa`, `--death-qa`, `--m3-qa`, `--nav-qa`, `--infight-qa`, `--m4-qa`; campaign: `--chapter-qa`, `--zone-qa`, `--film-qa`, `--swim-qa`, `--flow-qa`; builds: `--bake-navmesh`; authoring: `--route-probe`; previews: `--creature-qa=<displayId>`, `--item-qa=<gearId>`. The full list with arguments is in docs/HANDOFF.md.
- BRD snapshot: `python tools/brd-snapshot/export.py --host <world-host>` re-exports `data/vmangos/brd/` over ssh with read-only `mysql -B` (DEC-019; contract in `data/vmangos/brd/README.md`). Query dependent tables with literal id lists; nested `IN (SELECT ...)` subqueries were measured at minutes on this MariaDB.
- Local game QA is allowed: boot, play, create isolated QA profiles, close your own instance. Preserve `_work/profiles`. Do not modify `SuperUI-ARPG` or `MSUIClient` as a side effect; if a reader fix is needed there, say so and stop.

## Code map

- `src/Fps.Core`: movement intent (Quake accel/friction/air control), weapons and fire modes, enemy archetype behavior, encounter runner, pickups, checkpoints; deterministic 60 Hz tick; xunit tests in `tests/`.
- `src/Fps.PackBuilder`: the global-WMO world bake (WMO mesh + doodad sets + liquids + collision + navmesh + MOCV), roster/weapon/pickup validation against DBCs. References `Arpg.Formats` and `Arpg.PackBuilder`.
- `godot/scripts/Borrowed`: ARPG runtime copies (pack loading, M2 playback, spell visuals, liquids, FrameXML panel, glue scenes, audio).
- `godot/scripts/World`: pack world load, portal culling, interior unit lighting, doors and triggers.
- `godot/scripts/Player`: `CharacterBody3D` integration, look, view-model camera and layer.
- `godot/scripts/Weapons`, `Enemies`, `Hud`: presentation of the `Fps.Core` state through the source kits, navmesh agents, the status bar.
- `src/Fps.Core/Campaign`, `src/Fps.Core/Navigation`: chapters, objectives and saves; ways over open ground (DEC-106 to DEC-108).
- `godot/scripts/FpsGame.{Zone,Chapters,City,Films}.cs`, `godot/scripts/Cinema`: the campaign's worlds, its order, Stormwind's dress and the films.
- `godot/scripts/Qa`: the `--*-qa` entry points.
- `data/`: see SPEC §3.3.

## Find code

Prefer file-scoped reads over tree-wide greps. The MSUIClient repo enforces locate-first via its own hook when its locator host is running; that hook does not apply here, but the habit does: read the code map, open the file, then search inside it.
