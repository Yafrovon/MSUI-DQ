# Doom combat reference — DEC-063

Owner target: ordinary creatures die in 2–4 hits, deliberate firing, dangerous avoidable enemy attacks. This is a coherent FPS adaptation, not exact Doom balance.

Inspected 2026-09-08: id Software's released [info.c](https://github.com/id-Software/DOOM/blob/master/linuxdoom-1.10/info.c) gives the former human 20 HP and shotgunner 30 HP. [p_pspr.c](https://github.com/id-Software/DOOM/blob/master/linuxdoom-1.10/p_pspr.c), `P_GunShot`, deals 5, 10 or 15 damage; `A_FirePistol` uses that function. This supports fragile early enemies and damage per deliberate shot. It does not imply every Doom enemy takes 2–4 hits.

Our mapping follows Nico's explicit target: deterministic 10-damage wand, 0.4-second refire, normal rows 20–40 HP. Warden 60, elemental 100, heavy/brute 270–360. Stronger weapons may one-shot normal rows. Ordinary incoming damage rises to about 20–30, with hound bites 18 and heavier telegraphed attacks 35–45. These are authored FPS values, not MMO stats or claims of Doom parity.

Core evidence: shipped normal rows take 2–4 wand hits; cooldown and refire tests exercise simulation input. Application route evidence belongs in VERIFICATION.md. Difficulty and feel still require Nico's acceptance.
