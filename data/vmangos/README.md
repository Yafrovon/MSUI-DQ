# World snapshots

`brd/` has [its own page](brd/README.md). The others belong to the campaign (DEC-106). All are **read-only** exports of a vmangos world database: `SELECT` only.

| Folder | Map | Spawns | Objects | Used by |
| --- | --- | ---: | ---: | --- |
| `elwynn` | Azeroth | 2,111 | 2,565 | Northshire, Elwynn Forest |
| `westfall` | Azeroth | 1,293 | 1,010 | Westfall |
| `deadmines` | Deadmines | 207 | 75 | The Deadmines |
| `stormwind` | Azeroth | 478 | 1,763 | Stormwind: standing places, doors and scenery. Its people are not the enemies. |

`python tools/zone-snapshot/export.py --help` lists the arguments. The files have the shapes described for `brd/`. `provenance.json` holds every query with its row count and hash. Do not edit these by hand; `tools/author-campaign.py` reads them. A player never needs a database.
