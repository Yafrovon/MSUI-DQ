# Heavy-metal candidates — DEC-077

Creator pages and license deeds checked2026-09-10 UTC. The genre/fit descriptions below are a shortlist based on creator descriptions, not a claim of listening acceptance. Nico chooses the final sound.

| Candidate | Rights / cost | Why audition it | Local status |
|---|---|---|---|
| [Untitled Metal Track — Kistol](https://opengameart.org/content/untitled-metal-track) | Free CC0 | Original title music for Cult of Damaskus; metal candidate for the dark prison palette | Added to optional playlist, hash-pinned; audition in game |
| [German Industrial Metal — Bogart VGM](https://opengameart.org/content/german-industrial-metal) | Free CC BY4.0; author requests credit and Facebook link | Aggressive guitar, drums and synth; industrial direction | Shortlisted; not included yet |
| [D.E.M.O.N — Tom Feldmann](https://tomfeldmann.itch.io/demon-industrial-metal-music-pack) | Current creator page$17.99,30tracks, CC0 | Explicitly designed for Doom/Wolfenstein-inspired FPS; battle/boss/ambience material | Strongest on-paper full-soundtrack match; no purchase made |

[CC0](https://creativecommons.org/publicdomain/zero/1.0/) permits copying, modification and commercial redistribution without permission. [CC BY4.0](https://creativecommons.org/licenses/by/4.0/) permits commercial redistribution with attribution, license link and changes identified. These are explicit reuse rights, not a promise that automated copyright claims can never happen. Preserve creator/licensing evidence with any released audio.

For Bogart, include title, creator, [source page](https://opengameart.org/content/german-industrial-metal), [license](https://creativecommons.org/licenses/by/4.0/), [requested creator link](https://www.facebook.com/BogartVGM/), and any edits in distributed credits before adding it. The current game playlist stays entirely CC0. Older posts calling D.E.M.O.N free do not override its current paid download page.

All runtime audio stays under ignored `_work/action-music`. `data/audio/action-music.json` pins the original files; `tools/fetch-action-music.py` reconstructs them. No audio binaries are added to source distribution. New Kistol MP3 SHA256:4616ba62005e668bd5d1d6ba7327ec280876f076b7195e2eed923b6d52e8dcd3.

The action track has0dB extra gain/pad and no prison duck. Existing player ActionMusic slider and mute are preserved. This is12dB louder outside prison and20dB louder inside than DEC-076 at the same saved volume. BRD jail ambience still loops continuously on its own source music bus.


## DEC-078 — faster metal and Nico's Frag Pulse

Nico requests the currently playing Untitled Metal Track sped up40%, and use of his own downloaded AI music Frag Pulse. Render Untitled at1.4x tempo with FFmpeg atempo, preserving pitch (145.20s becomes about103.71s); pin original and derivative hashes plus reproducible transform. Add Frag Pulse unchanged as optional user-provided audio and play it first on the next session, then retain shuffled rotation/crossfades. Per-track provenance overrides the playlist's default CC0 tag; never label Nico's track CC0. Original download remains untouched. No machine paths/audio binaries ship in source; assets stay in ignored _work/action-music. User-provided files have no automatic public download. Existing game volume and prison ambience remain as DEC-077.
