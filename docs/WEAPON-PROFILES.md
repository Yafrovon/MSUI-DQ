# Authored weapon profiles (DEC-069)

The source items supply names, models and icons. These FPS attacks are authored adaptations, not vanilla item powers. A seed picks the item and its fixed profile; it does not roll arbitrary spells. Family primaries are shared; named alternates differ.

| Weapon / source item | Primary | Alternate |
|---|---|---|
| Percussion Shotgun (15323) | Pellets, 5 per pellet, 1.4/s; unlimited | Unlimited basic shotgun; click RMB for one charged heavy blast. |
| Guttbuster (13139) | Pellets, 7 per pellet, 1.2/s; Shot | Charged three-target slug. |
| Houndmaster's Rifle (11629) | Pellets, 7 per pellet, 1.2/s; Shot | Charged heavy single-target slug. |
| Shell Launcher Shotgun (13146) | Pellets, 7 per pellet, 1.2/s; Shot | Charged close-range double scatter. |
| Dwarven Hand Cannon (2099) | Pellets, 7 per pellet, 1.2/s; Shot | Charged long-line four-target slug. |
| Gryphonwing Long Bow (13022) | Bolt, 12, 6/s; Arrows | Lob a persistent arrow volley field. |
| Houndmaster's Bow (11628) | Bolt, 12, 6/s; Arrows | Charge a piercing arrow through a line. |
| Hurricane (2824) | Bolt, 12, 6/s; Arrows | Charge a five-arrow burst. |
| Kindling Stave (11750) | Rocket, 90, 1/s; Mana | Slow white orb: concentrated impact plus a wide explosion. |
| Glowing Brightwood Staff (812) | Rocket, 90, 1/s; Mana | Slower white siege orb: broader explosion, lower direct impact. |
| Spire of the Stoneshaper (12532) | Bolt, 40, 2/s; Mana | Held lightning and a close-range frost nova. |
| Soulkeeper (1607) | Bolt, 40, 2/s; Mana | Stronger, hungrier lightning with a smaller, harder-hitting nova. |
| Guiding Stave of Wisdom (11932) | Bolt, 40, 2/s; Mana | Efficient lightning with a wider, shorter freeze nova. |

Guns: GunRelease SoundEntries 1148 at trigger time; no fireball travel art. Bow: BowRelease 1146. Staves: the selected source spell’s cast sound at trigger time, with separate travel/impact presentation.

Starter spread is 3 degrees, heavy blast 5 degrees. Wider/piercing finite upgrades reward closer positioning and lines of enemies. All tuning remains subject to manual play.

DEC-072: all charged alternates start on one RMB click and release automatically after their authored delay. Hold RMB for lightning; it resumes after replenishing Mana even if held while empty. RMB takes priority over simultaneous LMB. Action icons show LOW and a red cost when power is insufficient; the lightning threshold is one Mana, not a full second of drain. Gerstahn always gives a seeded staff.
