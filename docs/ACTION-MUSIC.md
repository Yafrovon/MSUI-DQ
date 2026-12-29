# Action soundtrack

## DEC-113 · Included with every checkout

The game plays the following 13 Suno recordings supplied by Yafrovon. The game verifies their SHA-256 hashes before playback. No music download or setup is required.

| Area or event | Recording |
| --- | --- |
| Northshire | The Breach at Dawn 2 |
| Elwynn Forest | Empty Farmland 2 |
| Westfall | Empty Farmland |
| Deadmines | Deep Knock 2 |
| Stormwind | The Breach at Dawn |
| BRD prison | Deep Knock |
| BRD foundry | Anvil Breathing |
| Sustained combat | Combat Sound Effects |
| Foundry combat | Anvil Breathing 2 |
| General bosses | The Toll of the Iron Bell 2 |
| Garrick Padfoot | The Toll of the Iron Bell |
| Hogger | Yellow Steppe Pursuit |
| Ring of Law champions | Yellow Steppe Pursuit 2 |

The four earlier recordings are included too. **Crown of Cinders** opens the throne section. **Frag Pulse**, **Cellblock Overdrive** and **Piston Choir** remain available to the original playlist when a dedicated area theme is unavailable.

## DEC-111 · Playback and personal playlists

See [the ten slots and Suno prompts](MUSIC.md). The game scans `_work/music/` on start. A valid personal track replaces the bundled music for its slot. Several takes in one slot shuffle. For three or more nearby active enemies, a three-second delay keeps a passing skirmish from interrupting the area. Combat holds for nine seconds after pressure drops, then uses the normal two-second section delay. Bosses and the two outdoor finales take priority. Use `09@foundry` for a section-specific combat mix or `10@hogger` for a boss-specific entrance. See [the slot guide](MUSIC.md). After a fight the area resumes from its previous position when enough of the track remains.

The action layer sits 8 dB lower during travel, 5 dB lower under pressure and 2 dB lower for bosses, before the player's volume setting. Dedicated themes and personal tracks lower the client area's music by another 24 dB over three seconds while Action music is on. The separate prison ambience stays audible. Campaign chapters select their own client zone music. The Action music control adjusts the entire score.

DEC-091 and DEC-113 keep the project recordings separate from the optional CC0 downloads below.

## Historical mix — DEC-070

The original BRD ZoneMusic continues. A separate, quieter action layer rotates through three CC0 tracks, with a three-second crossfade and a shuffled playlist that plays every track before reshuffling. No immediate repeat across shuffles. Transport fades out and pauses in menus, resumes with play, and stops at the episode tally. Options → Action music adjusts this independent bus, cycling through volumes and off. Its initial 18% volume and -12 dB player gain put it about 8 dB below the nominal BRD channel at the default mix; perceived loudness still needs manual review.

| Track | Artist | Licence/source | Decoded duration |
|---|---|---|---|
| Heavy Battle 2 | MintoDog | [CC0 source release](https://opengameart.org/content/heavy-battle-2) | 83.03 s |
| Megasong | Emma_MA | [CC0/public-domain release](https://opengameart.org/content/megasong) | 224.26 s |
| The Hunt | Sudocolon | [CC0 source release](https://opengameart.org/content/the-hunt) | 173.59 s |

Heavy Battle 2 is labelled 185 BPM by its author; Megasong supplies energetic retro metal, and The Hunt distorted bass/drums. These are independent tracks, not copies of Doom's soundtrack. Licence pages checked 2026-09-09 UTC. CC0 terms: https://creativecommons.org/publicdomain/zero/1.0/ . Credits retained even though attribution is not required by CC0.

Optional setup: `python tools/fetch-action-music.py`. Downloads are pinned by SHA-256 in `data/audio/action-music.json` and written only to ignored `_work/action-music`. Runtime rechecks hashes and decodes all three before play to avoid file I/O at track transitions. Missing files simply disable that optional layer; BRD audio remains. No network access occurs in the game. Optional downloads stay outside Git. This owner-authorized exception to P4/PRES-04 does not apply to effects or creature voices.

Build/boot and hash/decode verification do not constitute listening, transition or player mix acceptance. Normal play uses no QA/bot flags.
