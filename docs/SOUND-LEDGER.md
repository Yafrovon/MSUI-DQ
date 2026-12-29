# Episode 1 sound ledger

Source: the player's mounted 1.12 MPQs. `FpsAudioAssets` builds `data/vanilla/audio` inside the local UI pack; `PackSpellVisuals` reads the source SpellVisual phase sounds. No source audio is committed. Runtime variation chooses among the source kit's files.

| Use | Source resolution | Runtime |
|---|---|---|
| BRD music | WMOAreaTable whole-WMO entry26723, WMO2213 → ZoneMusic196 → SoundEntries2539 | Two-stream crossfade; source variants; Music bus |
| Title screen | `Sound\Music\GlueScreenMusic\wow_main_theme.mp3` | Loops on the Music bus until the world is entered |
| Entering the world | SoundEntries `gsCharacterSelectionEnterWorld` | UI bus |
| Menu click/open/close | SoundEntries names `igMainMenuOption`, `igMainMenuOpen`, `igMainMenuClose` | Four bounded UI voices; UI bus |
| Weapon cast, projectile impact | Selected item's authored kit spell → SpellVisual/SpellVisualKit sound fields | Cast on the weapon; impact at contact; Combat bus |
| Enemy cast, melee and phase cues | Creature's own roster/encounter spell kit | Tell/source phase sound at the creature; never an invented spoken quote |
| Enemy attack/pain/death/aggro | Spawn display → CreatureDisplayInfo/CreatureModelData → CreatureSoundData | Source role kit; bounded sixteen-voice pool; spatial falloff |
| Player attack/pain/death | Selected race and sex → corresponding source display/CreatureSoundData | Same source voice pool; pain/attack cooldowns prevent chatter spam |
| Player hello/charge/cheer | EmotesTextSound and race/sex mapping | Selection preview, start cue, completion cue |
| Grimstone announcement | Exported broadcast-text sound id | Play only when the source has a nonzero sound; otherwise retain source text only |
| Door movement | GameObjectDisplayInfo sound slots3(open)/6(close) | Door-local source clips and spatial sound |

The December 29 standalone build resolved 834 sound kits and 216 creature displays. With seed 7, `--presentation-qa` decoded 2,018 audio streams and played BRD music kit 2539. It also exercised all 16 player voices. Listening quality and player acceptance remain open.

Missing sounds are reported as missing; no generic replacement or synthesized vanilla voice ships. This ledger describes source resolution, not a claim that every source creature has recorded dialogue for every action.


## DEC-069 — immediate trigger audio and physical gun presentation

**Diagnosis:** authored gun primary/secondary used hunter Scatter Shot 19503/Aimed Shot 20904 presentation. The 19503 kit's travel effect365 is the same fireball model as spell133. Pellet damage was instant, but the first three pellet rays each displayed that travel model and delayed impact sound until arrival. The kit has no cast sound. Moreover WeaponRig.PresentCast returned when HasVisual(cast) was false, discarding valid sound-only casts. Spell3018 has physical/no travel effects but binds **BowRelease1146**, so merely changing the spell would still give the wrong firing sound.

**Implemented:** every base/named fire mode has explicit FireSoundKitId, played once per shot (or beam presentation pulse) from a bounded eight-player listener-relative Combat pool. All selected sound variants preload during boot. Guns bind SoundEntries **1148 GunRelease**, bows **1146 BowRelease**, staves their inspected source cast sound. Cast visuals are silent to avoid duplicate firing sounds and no longer gate audio. Hitscan without a travel visual presents the actual hit immediately; no phantom travel timer, no impact on a miss, one impact sound per pellet blast. All gun modes now use physical kit3018; their charged slugs retain their existing gameplay but have no magical missile art. Starter spread 8→3 degrees / secondary10→5, damage30/60 and cadence unchanged. Its medium-range usability still needs manual assessment.

Named profiles are deliberately authored adaptations. A seed chooses a source item and its fixed profile; it never rolls arbitrary spells. Guns share family primaries and have penetration/heavy-slug/wide-blast alternates. Current mapping: [WEAPON-PROFILES.md](WEAPON-PROFILES.md). This explains design choices, not vanilla item powers.

**Verified for core/source/pack fixtures:** 111 core tests pass. Client/compiler builds zero warnings/errors. Source SoundEntries read from own MPQs into ignored `_work/soundentries-audit.dbc`; GunFire01/02/03 durations1.588/1.498/1.939 s and BowRelease variants0.433/0.355/0.563 s decode. Refreshed UI/audio pack1806assets, zero required missing,674source sound kits. Static pack audit confirms all43base/profile modes bind baked sound kits. `_work/weapon-audio-build.log`; `_work/weapon-audio/20260909-033429/receipt.json`. These are not heard-in-play timing/feel acceptance. No bot or input injection.

**Open:** lamp still rectangular in DEC-068 owner capture; do not call it fixed. Full episode clear, timing and player acceptance remain outstanding.


## DEC-070 — enemy silhouettes, quieter CC0 action layer, normal play

Owner feedback: reduce the common sphere attacks, add several copyright-free fast FPS tracks beneath BRD audio, and launch again. General enthusiasm is recorded, but no milestone/player-acceptance blanket is inferred.

**Implemented:** Wardens retain Shield Bash charge and now display their actual Hooked Net 14030 missile (effect618, `Spells\Web_Missile.m2`) without an orb overlay. Torturers fire three narrow ARPG shadow darts (16 yd/s) and a separate 80-degree, 18 yd shadow ground sweep (11 yd/s, one-second tell, 20 damage; jump/sidestep). Gerstahn Mana Burn fan uses narrow blue bolts while her slow explosive purple orb remains. Guardsman ground arcs, hound rush/bites, fireguard rockets/lobs and other source creatures remain. No ordinary roster row carries an orb accent. Source spells, HP, starter damage and fire rate unchanged. Ground tells now face the actual wave direction. New narrow bolt uses the locally borrowed ARPG tapered trail; actual projectile physics owns its lifetime.

**Music:** three CC0 tracks: Heavy Battle 2 (MintoDog), Megasong (Emma_MA), The Hunt (Sudocolon). Independent Action music volume/off; default18%, base-12dB, nominally8dB below BRD. Three-second fades, shuffled full playlist/no immediate repeats, pause with menus, stop at tally. Original BRD music remains. Manifest hashes and optional downloader keep audio ignored; no game network. Details/licences: [ACTION-MUSIC.md](ACTION-MUSIC.md). All files verified and preloaded/decoded on normal boot:83.03/224.26/173.59seconds. Listening/transition/mix acceptance pending.

**Verified for fixtures:**111 core tests pass, client builds zero warnings/errors. Pack audit confirms source net model. Downloader verifies all three cached hashes. Normal boot logs Quadro RTX4000, vsync Enabled, source music2539, all three decoded tracks, load2237ms, seed639245228719940264,21rooms/75enemies/70pickups/26active. No boot stderr. Evidence: `_work/enemy-music-feedback/20260909-035617/receipt.json`.

**Manual game launched:** wrapper37268 (verify current process before later action), `_work/normal-play-dec070.log/.err`, fresh-build FPS_WORLD, plain --path godot; no QA/bot/injected controls. Audio preference directory initialized for saving volume. Do not interrupt or drive Nico's game. No new route time or player acceptance. Original full <=1200 s run remains unfinished; lamp issue and earlier open items remain unless independently resolved.

DEC-071: all43 weapon modes audited against SoundEntries and baked WAV duration; `_work/spawn-audit/weapon-sounds.json`. Held lightning uses one dedicated source NatureCast2561 voice rather than stacking each visual pulse. BowRelease1146 and Fire/Magic/Ice/FrostNova source firing cues stay immediate and listener-relative. Manual quality acceptance pending.


## DEC-096 - audible at the trigger

`--weapon-audio-qa` plays every kit alone, then fires all 20 base weapon modes and records the live Combat bus. Times count from the shot.

| Kit | Source name | Used by | Clip starts at | Trim |
|---|---|---|---|---|
| 1148 | GunRelease | Shotgun, blunderbuss | 12 ms lead-in | -3.0 to -3.5 dB |
| 1146 | BowRelease | Bow, crossbow | 12 ms lead-in | +9 dB |
| 5415 | ShootWandLaunchFire | Wand primary | .065 s | -2.9 dB |
| 1484 | Fire Cast | Fire staff, wand secondary | .125 s | -.5 dB |
| 1641 | Arcane cast | Fire staff secondary | .135 s | -2.4 dB |
| 2559, 2561, 3076 | Ice cast, Nature cast, Frost Nova | Frost staff | .125, .115, .045 s | -2.9, +1.7, -4.0 dB |
| 3091 | Cleave swing | Sword, axe primary | .065 to .185 s | -1.2 to +.3 dB |
| 7081 | MissWhoosh2Handed | Axe secondary | .145 s | -.7 dB |

Removed: 1489, which is Divine Shield, from the axe. Boss cues added: Wolf_GhostAggro 6699 and Furious Howl 8464. `FpsAudioAssets` bakes every `cueSoundKitId` found in the encounters. Loudness on real speakers is Nico's to judge.


## DEC-101 and DEC-110 - a sound of its own for every weapon

The 12 seconds of DarkIronKegShotGun 6489 contain liquid, a pop and a hiss. The mortar scene 6266 also has a long wind-up. Both are gone from gun triggers. Guns use 3 dB less gain for the trigger and its layer. A single hard limiter on the combat bus holds peaks to −1 dB before the user volume setting. The weapon fixture checks that the recorded shot stays below full scale.

A mode may carry a second source sound 4 dB under its first (`layerSoundKitId`) and one where it lands (`impactSoundKitId`). `FpsAudioAssets` bakes all three for every item and upgrade. Everything comes from the player's MPQs.

| Weapon | Fire | Under it | Where it lands |
|---|---|---|---|
| Percussion Shotgun RMB | GunRelease 1148 | GunLoad 1147 | blade on metal 139 |
| Calibrated Boomstick | 1148 over GunLoad 1147; RMB 1148 | ShootWandLaunchArcane 5414 | Arcane Explosion 6539 |
| Houndmaster's Rifle RMB | Cannon01 1400 | ShootWandLaunchFire 5415 | Molten Blast 1507 |
| Shell Launcher | 1148 on LMB, 1400 on RMB | 1400 on LMB, 1148 on RMB | Rain of Fire 3181 on RMB |
| Dwarven Hand Cannon | Cannon01 1400 | 1148 on LMB, Flamestrike 3077 on RMB | Dynamite 4100 on RMB |
| Hurricane RMB | BowRelease 1146 | short Whirlwind 5674 | arrow hit 4296 |
| Heartseeking Crossbow | 1146 | Shadow 5419, Poison 5434 on RMB | Death Coil 743 |
| Flame Wrath | Flamestrike 3077 | 5415 on the orb | 1507, Infernal 7315 |
| Warden Staff | ShootWandLaunchIce 5417; channel 5435 | Ice Barrier 6616 on the nova | Ice Nuke 9060 |
| Stone of the Earth | MissWhoosh2Handed 7081 | Cleave swing 3091 on the thrust | Rockbiter 3620 |
| Battle Axe, Wraith Scythe | 7081; spin 5674 | Ghostly Strike 6477, Shadow Form 5756 (scythe) | axe on chain 160, 6477 |
| Torch of Austen | 5415; RMB Immolate 38 | Scorch 5755 | Molotov 8392 |

ScorchImpact 5755 was tried as a firing sound. It peaked at -17 dB, below the audible floor of the fixture, and now only lies under others. `--weapon-audio-qa --items` passes for every item and upgrade. Measured, not judged by ear.

## The campaign (DEC-109)

Films and the Scourge city use the client's own recordings by SoundEntries kit, listed in `data/build/audio.json`. Creatures, spells and zone music come with their creature, spell and zone as before.

| Where | Kits |
| --- | --- |
| VanCleef's last lines | 5780 to 5784 |
| Kel'Thuzad over Stormwind | 8819 summons, 8811 doom, 8810 scream |
| The necropolis | hum 8773, arrival 8933, damage 8929, departure 8932 |
| The storm | thunder 3090, rain 8535, night in the Plaguelands 4188, earthquake 1485 |
| The city | alarm bell 6594, fires 3244 and 8781, a citizen's death 1292, cheers 8571 and 8572 |
| Music | Stormwind 5054, Naxxramas 8677, 8884 and 8889, Plaguelands 6066 |

The guards' and citizens' lines have no recording in 1.12. They are subtitles only.

## DEC-111 · Enemy speech

`data/game/battle-calls.json` selects 29 individual variants for 86 creature entries from the client audio pack. Each number pair identifies a SoundEntries kit and a zero-based take. Rhahk'Zor, Mr. Smite and VanCleef have matching speech on their scripted beats. The original kobold candle and Defias Brotherhood texts have no dialogue audio on their records. The voices for those groups are adaptations of short client calls, including higher gnome calls for kobolds and a deeper human command voice for Garrick. His phase text remains the original dialogue.

One 3D Combat voice, one speaking enemy at a time. Require sight and range. Ordinary enemies speak once with at least eight seconds between calls. Boss phases can interrupt. The music fixture checks every selected recording decodes. See [local soundtrack instructions](MUSIC.md).
