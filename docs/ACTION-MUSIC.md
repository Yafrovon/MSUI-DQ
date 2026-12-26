# Action soundtrack

DEC-091 ships Frag Pulse, Cellblock Overdrive, Piston Choir and Crown of Cinders in `data/audio`. The game verifies their SHA-256 hashes before playback. These recordings are separate from the optional CC0 downloads below.

## Historical mix — DEC-070

The original BRD ZoneMusic continues. A separate, quieter action layer rotates through three CC0 tracks, with a three-second crossfade and a shuffled playlist that plays every track before reshuffling. No immediate repeat across shuffles. Transport fades out and pauses in menus, resumes with play, and stops at the episode tally. Options → Action music adjusts this independent bus, cycling through volumes and off. Its initial 18% volume and -12 dB player gain put it about 8 dB below the nominal BRD channel at the default mix; perceived loudness still needs manual review.

| Track | Artist | Licence/source | Decoded duration |
|---|---|---|---|
| Heavy Battle 2 | MintoDog | [CC0 source release](https://opengameart.org/content/heavy-battle-2) | 83.03 s |
| Megasong | Emma_MA | [CC0/public-domain release](https://opengameart.org/content/megasong) | 224.26 s |
| The Hunt | Sudocolon | [CC0 source release](https://opengameart.org/content/the-hunt) | 173.59 s |

Heavy Battle 2 is labelled 185 BPM by its author; Megasong supplies energetic retro metal, and The Hunt distorted bass/drums. These are independent tracks, not copies of Doom's soundtrack. Licence pages checked 2026-09-09 UTC. CC0 terms: https://creativecommons.org/publicdomain/zero/1.0/ . Credits retained even though attribution is not required by CC0.

Optional setup: `python tools/fetch-action-music.py`. Downloads are pinned by SHA-256 in `data/audio/action-music.json` and written only to ignored `_work/action-music`. Runtime rechecks hashes and decodes all three before play to avoid file I/O at track transitions. Missing files simply disable that optional layer; BRD audio remains. No network access occurs in the game. No audio is committed. This owner-authorized exception to P4/PRES-04 does not apply to effects or creature voices.

Build/boot and hash/decode verification do not constitute listening, transition or player mix acceptance. Normal play uses no QA/bot flags.
