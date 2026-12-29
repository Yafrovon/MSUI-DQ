# Campaign proposal

Nico's idea, December 28, 2026: start as Horde or Alliance, orc or human zone, clear objectives to open the next zone, keep earning upgrades in limited slots, end in Naxxramas. **The Alliance's first five chapters are built (DEC-106): Northshire, Elwynn Forest, Westfall, the Deadmines, and a Stormwind under attack that Nico added.** The rest is still a proposal.

## Route

| | Alliance | Horde |
| --- | --- | --- |
| 1 | Northshire and Elwynn, Hogger | Valley of Trials and Durotar |
| 2 | Westfall | The Barrens |
| 3 | The Deadmines | Wailing Caverns |
| 4 | Duskwood | Shadowfang Keep |

Then one road for both: 5 Scarlet Monastery, 6 Stranglethorn, 7 Zul'Farrak, 8 Burning Steppes, 9 **Blackrock Depths, as it is**, 10 Upper Blackrock Spire, 11 Blackwing Lair, 12 Zul'Gurub, 13 the Plaguelands, 14 Stratholme, 15 Naxxramas.

Fifteen chapters a side, nineteen places in all, one of them done. Left out for now: Molten Core, Onyxia, both Ahn'Qiraj raids, Scholomance.

## Length

The bot clears Blackrock Depths in 22 minutes with 718 kills. No person's time is on record. The enemies the source data puts in these places come to about 6,000 a side, or **eight Blackrock Depths**. Ten to fifteen hours means 75 to 110 minutes for one of them at the player's own pace.

| Place | Enemies | | Place | Enemies |
| --- | ---: | --- | --- | ---: |
| Northshire | 170 | | Blackrock Depths, staged | 955 |
| Valley of Trials | 97 | | Blackrock Spire, both halves | 621 |
| Deadmines | 197 | | Blackwing Lair, without 800 whelps | 202 |
| Wailing Caverns | 274 | | Zul'Gurub | 685 |
| Shadowfang Keep | 132 | | Stratholme | 518 |
| Scarlet Monastery | 347 | | Naxxramas | 813 |
| Zul'Farrak | 207 | | Outdoor chapters, planned | 300 each |

## Sight at 100 yards

Enemies charge when they see you within 100 yards. The game already pauses everything beyond 105. Creatures within 100 yards of a typical spawn, before hills and walls hide any:

| Zone | Typical | Crowded | Worst |
| --- | ---: | ---: | ---: |
| Elwynn | 20 | 45 | 74 |
| Durotar | 10 | 30 | 41 |
| The Barrens | 13 | 33 | 76 |
| Westfall and its borders | 32 | 88 | 188 |

Wolves, kobolds and boars are neutral in 1.12. Here everything attacks.

## A zone as a Doom level

Three objectives in any order, each a real place with a real leader, then a boss who holds the road. Elwynn: clear Echo Ridge, take the vineyard from Garrick Padfoot, empty the Fargodeep Mine, then Hogger. The world map shows what is open.

## Upgrades

Same as now: nine slots, one weapon family each, no bag and no choosing. Slots fill through the first chapters, then bosses replace what is in them. That needs roughly 40 upgrades instead of ten, all from the loot of these places. No levels: the player grows by weapon, the enemies by kind and number.

## What exists and what does not (written before DEC-106; the missing pieces below are now built)

- Every map above is already compiled on Nico's PC by SuperUI-ARPG, both continents included, in the pack format this game reads. Spawns are exported there too.
- This repository's own compiler lacks the outdoor stage. It would be vendored like the rest.
- Missing: loading more than one tile, sky and daylight, a navigation mesh over open ground, saving to disk, and the campaign map.
- Most of these creatures have no roster row yet. That is the largest share of the work.

## First step (done)

Northshire alone, as the human opening: outdoor loading, 100-yard sight, its 170 enemies, two objectives and Garrick Padfoot, reached from the title screen. It answers the one real unknown, whether this feels as good under an open sky as in a corridor.
