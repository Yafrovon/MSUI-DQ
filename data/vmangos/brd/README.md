# Blackrock Depths snapshot (map 230)

A **read-only** export of the vmangos world database (DEC-019, DEC-024): `SELECT` only, never against anything but the world database. Produced by `python tools/brd-snapshot/export.py --host <world-host>`, which runs `tools/brd-snapshot/remote-mysql.sh` on the box over ssh; that wrapper reads the `WorldDatabase.Info` connection string from `mangosd.conf` on the box and pipes the SQL from stdin into `mysql -B`. No secret is printed and none travels in argv. `provenance.json` records the route, every query template, id-list sizes, row counts, timings and SHA-256 per file.

First export: 2026-09-08, database `mangos` on MariaDB 10.11, patch policy "highest patch ≤ 10 per entry".

## Files

| File | Rows (2026-09-08) | Source | Notes |
|---|---|---|---|
| `spawns.json` | 1,095 | `creature` (map 230) joined to `creature_template`, `creature_addon`, `creature_display_info_addon`, `creature_movement`, `pool_creature`, `game_event_creature` | ARPG `spawns.json` shape plus `entries` (alternate ids), `script_name`, `spell_list_id`, `spells` (template `spell_id1..4`), speeds, `detection_range`, `leash_range`, `movement_type`, `wander_distance`, `has_path`, `equipment_id`, `bounding_radius`, `combat_reach`. `hostile`/`attackable`/`zone`/`area` are null: derive from `FactionTemplate.dbc` and `AreaTable.dbc` at bake. |
| `creatures.json` | 96 | `creature_template` for every spawned entry and alternate, plus the script-summoned Ring of Law actors looked up by name (DEC-022) | Full template row with `spell_list` expanded (eight slots with probability, cast target, delays). |
| `creature-spells.json` | 53 | `creature_spells` | Raw spell lists by list id. |
| `movement.json` | 756 waypoints, 778 group rows | `creature_movement` (by guid), `creature_movement_template` (by entry; none on this map), `creature_groups` | Patrols (Lord Roccor) and pack formations. |
| `objects.json` | 476 | `gameobject` (map 230) joined to `gameobject_template` | ARPG `objects.json` shape plus `rotation`, `state`, `flags`, all 24 `data` fields, `script_name`. 47 doors (type 0), 11 buttons (type 1), 65 chests (type 3). |
| `creature-loot.json` | 5,973 | `creature_loot_template`, `reference_loot_template` (two levels), `gameobject_loot_template` | Normalised rows: `item` or `reference`, `chance`, `groupid`, `minimum`, `maximum`, `condition_id`, `source`. Boss loot sits behind single-use reference tables; trash references shared world-drop tables. |
| `items.json` | 1,506 | `item_template` (24 columns) | Every item in the loot rows above, plus every weapon of class 2 / subclass bow, gun, staff, crossbow, wand with required level 45–58 (DEC-020's catalog). |
| `teleports.json` | 1 | `areatrigger_teleport` (`target_map = 230`) | Trigger 1466, the entrance. |
| `scripts.json` | 91 EventAI events / 96 actions; 1 gameobject script; 2 areatrigger scripts; 9 scripted event ids | `creature_ai_events` + `creature_ai_scripts`, `creature_spells_scripts`, `gameobject_scripts`, `event_scripts`, `areatrigger_scripts`, `scripted_event_id`, and the distinct `script_name`s | Bosses with a C++ `script_name` (Gerstahn, Anub'shiah, Gorosh, Grizzle, Grimstone, Theldren, Emperor, Moira, Angerforge, Magmus, Plugger, Doom'rel) are transcribed from the C++ at ENC-01 time; the rest run on EventAI and spell lists, which are here. |
| `texts.json` | 6 | `broadcast_text` for every TALK action in the exported scripts | Yells used by C++ scripts are resolved from `broadcast_text` when those scripts are transcribed. |
| `script-texts.json` | 0 | legacy `script_texts` | Empty for BRD in this build; kept so the query is on record. |
| `raw/*.json` | — | every table above, untouched rows as typed JSON | The shaped files are derived from these; never hand-edit either. |
| `provenance.json` | — | — | Route, database, version, patch policy, per-query template/ids/rows/sha256, per-file rows/sha256. |

## Rules

- Do not hand-edit any exported file. A needed correction is a new export (`python tools/brd-snapshot/export.py --host <world-host>`; `--reuse-tsv` converts the last `_work/brd-snapshot/raw/*.tsv` without querying).
- The export does not decide the roster; `data/game/roster.json` does (SPEC §6), and every roster row must resolve to an `entry` in `creatures.json` and a spell that entry's template or spell list actually carries (ENEMY-01).
- Coordinates stay in WoW space in these files; the bake converts them once (PIPE-05).
- Dependent tables are queried with explicit literal id lists computed locally. Nested `IN (SELECT …)` subqueries took minutes on this MariaDB for `creature_equip_template`; literal lists take 0.2 s.
