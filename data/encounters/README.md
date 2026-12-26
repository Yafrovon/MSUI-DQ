# Encounters

One JSON per boss, in the shape of MSUIClient's `encounters/onyxia.json` (schema v1): `key`, `name`, `primaryEntry`, `memberEntries`, `mapIds`, `provenance` (the vmangos script path and the content patch), `actors` (entry, displayId, position, facing, level, maxHealth, speeds, detectionRange), and `phases` with `transitions` (`trigger: { kind: HealthBelow | Timer, … }`, ordered `steps`: `Say`, `Cast`, `MoveTo`, `Wait`, `SetSpeed`, `OpenDoor`, `ReleaseCloset`).

FPS additions on top of that schema (FPS-LAW ENC-01/02):

- every `Cast` step names a **shot archetype** from FPS-LAW §4 (`Hitscan`, `Pellets`, `Bolt`, `Rocket`, `Lob`, `Beam`, `Pierce`, `Burst`, `Charge`) plus the source `spellId` whose kit presents it, a `cadenceSeconds`, a `tellSeconds` (≥ 0.4), and `playerEffect: none | push`;
- a phase lists at most one new pattern; a transition may `ReleaseCloset` (spawn guids from `ep1.json`) and must include a `Say` with the boss's source yell;
- `arena`: the locking door gameobject guids and the checkpoint position.

Files expected for Episode 1: `gerstahn.json`, `roccor.json`, `grebmar.json`, `ring-of-law.json` (SPEC §7). Each is transcribed from the vmangos script first (verbatim, as Onyxia's was), then re-timed; both versions stay in the file under `source` and `fps` so the departure is visible.
