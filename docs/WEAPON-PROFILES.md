# Authored weapon profiles (DEC-069, DEC-100, DEC-101)

Bold items are forced upgrades and name the boss that carries them. All values, looks and sounds are in [weapons.json](../data/game/weapons.json).

The source items supply names, models and icons. These FPS attacks are authored adaptations, not vanilla item powers. A seed picks the item and its fixed profile; it does not roll arbitrary spells. Family primaries are shared; named alternates differ.

| Weapon / source item | Primary | Alternate |
|---|---|---|
| Percussion Shotgun (15323) | Pellets, 5 per pellet, 1.4/s; unlimited | Ironbolt: gold round, 65 each through three. |
| **Precisely Calibrated Boomstick (2100)**, Argelmach | Pellets, 6 × 8, 1.6/s; unlimited | Seeker: violet round, 105 each, bends up to ten yards between five enemies. |
| Houndmaster's Rifle (11629) | Pellets, 7 per pellet, 1.2/s; Shot | Tracer: red shell, 170 and 60 splash within 3 yd, .9 s charge. |
| Shell Launcher Shotgun (13146) | Pellets, 7 per pellet, 1.2/s; Shot | Scatter: sixteen burning pellets of 10, .6 s charge. |
| **Dwarven Hand Cannon (2099)**, Fineous | Pellets, 9 × 10, 1.3/s; Shot | Starforge: molten shell, 240 and 160 splash within 6 yd, .5 s charge. |
| Gryphonwing Long Bow (13022) | Bolt, 12, 6/s; Arrows | Lob a persistent arrow volley field. |
| Houndmaster's Bow (11628) | Bolt, 12, 6/s; Arrows | Charge a piercing arrow through a line. |
| **Hurricane (2824)**, Ribbly | Bolt, 8/s; Arrows | Nine arrows at once. |
| Kindling Stave (11750) | Rocket, 90, 1/s; Mana | Slow white orb: concentrated impact plus a wide explosion. |
| **Flame Wrath (11809)**, Flamelash | Fireball that leaves the ground burning; Mana | Golden orb, ten-yard burst. |
| Spire of the Stoneshaper (12532) | Bolt, 40, 2/s; Mana | Held lightning and a close-range frost nova. |
| Soulkeeper (1607) | Bolt, 40, 2/s; Mana | Stronger, hungrier lightning with a smaller, harder-hitting nova. |
| Guiding Stave of Wisdom (11932) | Bolt, 40, 2/s; Mana | Efficient lightning with a wider, shorter freeze nova. |
| **Warden Staff (943)**, Stilgiss | Colder bolts; Mana | Golden channel for less Mana, nine-yard nova. |
| **Stone of the Earth (11786)**, Panzor | Three at a cut | Long thrust. |
| **Torch of Austen (13004)**, Plugger | Hotter sparks | Five brands in a fan. |
| Skull Splitting Crossbow (13039) | Heavy bolt | Ironbolt through six. |
| **Heartseeking Crossbow (13040)**, Doomgrip | Crimson bolt through four | Ironbolt through nine. |
| **Angerforge's Battle Axe (11816)**, Angerforge | Heavier sweep | Wider spin. |
| **Wraith Scythe (11920)**, Chest of The Seven | Sweep, 3 health per enemy cut | Spin, the same. |

The sounds below are those of the first weapons. Upgrades and right clicks differ; see the ledger.

Guns: GunRelease SoundEntries 1148 at trigger time; no fireball travel art. Bow and crossbow: BowRelease 1146. Staves: the selected source spell’s cast sound at trigger time, with separate travel/impact presentation. Wand: ShootWandLaunchFire 5415 for sparks, Fire Cast 1484 for the burst. Sword: the Cleave swing 3091. Axe: 3091 for the sweep and MissWhoosh2Handed 7081 for the spin. Onset and level rules are DEC-096.

Starter spread is 3 degrees, heavy blast 5 degrees. Wider/piercing finite upgrades reward closer positioning and lines of enemies. All tuning remains subject to manual play.

DEC-072: all charged alternates start on one RMB click and release automatically after their authored delay. Hold RMB for lightning; it resumes after replenishing Mana even if held while empty. RMB takes priority over simultaneous LMB. Action icons show LOW and a red cost when power is insufficient; the lightning threshold is one Mana, not a full second of drain. Gerstahn always gives a seeded staff.
