# Reference dossier: Quake (1996) feel — movement, weapon handling, pickups

Opened under FPS-LAW DEF-04 using the SuperUI-ARPG `REFERENCE-PARITY-TEMPLATE.md`. This is a working record, not a completed verification. Filled in at milestone M1; until then every value below is **remembered, not inspected**, and is labelled so.

## Request and scope — REF-01

- Exact user request: "imagine 1995 doom / 1996 quake (quake might be the better analog), but of course set inside 1.12 azeroth"; "fast movement; strong weapon sway/recoil/impact; enemies that are dangerous because of positioning/projectiles, not just health bars; ammo scattered through rooms and dropped from enemies; weapon drops that meaningfully alter playstyle; stylized first-person weapon models that feel oversized and readable" (2026-09-08).
- Fidelity target: **coherent adaptation** of Quake's feel and Doom's level grammar into Azeroth; not a 1:1 recreation of either game's content.
- Reference: Quake (id Software, 1996), PC, shipped single-player rules (not QuakeWorld's air physics). Secondary: Doom (1993) for level/encounter design (separate dossier when needed).
- Affected rules: MOVE-01..07, WEAP-03/04/07/08/09/11, ENC-07/08, HUD-01.
- Scope boundary: movement constants, weapon switch/refire cadence, pickup values and caps, view-model framing, status-bar reading. Excluded: Quake's specific weapons, monsters and maps.

## Sources — REF-02

| ID | URL or path/revision | Version / accessed | Page, timestamp or capture | Status | Supported claim and limits |
|---|---|---|---|---|---|
| S-001 | Quake 1.06 QuakeC source (`sv_user.c`, `client.qc`, `weapons.qc`, `items.qc`) — public GPL release | to fill | — | **located, not inspected** | Movement constants (sv_accelerate 10, sv_friction 4, sv_maxspeed 320, sv_gravity 800, jump 270), weapon damages, pickup values |
| S-002 | Quake engine source (`sv_phys.c`, `sv_user.c`, `pmove.c` for QW) | to fill | — | **located, not inspected** | Step height 18, player bbox 32×56, view offset 22 |
| S-003 | Gameplay capture of E1M1 at 4:3, fov 90 | to fill | — | **unavailable** | View-model framing and scale, bob amplitude, switch timing |

## Coverage — REF-03

Catalog: movement (speed, accel, friction, air accel, gravity, jump, step, bbox, eye), weapons (switch time, refire per weapon, self-damage fraction, ammo caps), pickups (health small/large/mega, armor tiers and absorb, ammo boxes), HUD (status bar height and content). All entries currently **unresolved** pending inspection.

## Azeroth mapping — REF-04

See SPEC §8.1 for the conversion table (1 unit = 1 inch assumption; to be confirmed from S-002) and §5/§8.2 for the weapon and pickup mapping. Departures: two armor tiers instead of three; four ammo kinds named for Azeroth; jump apex rounded to 1.25 yd.

## Acceptance matrix — REF-05

| Requirement | Rules | Observable outcome | Negative example | Fixture | Acceptance | Verdict |
|---|---|---|---|---|---|---|
| R-001 ground speed | MOVE-01 | 9 yd/s in all directions while firing | strafe slower than forward | speed trace | within 1 % | Unverified |
| R-002 air control | MOVE-02 | landing point shifts with mid-air input | locked takeoff vector | jump-and-turn trace | measurable shift | Unverified |
| R-003 jump/gravity | MOVE-03 | apex 1.25 yd, Quake hang time | floaty arc | apex trace | ±10 % | Unverified |
| R-004 switch time | WEAP-03 | ≤ 150 ms to first shot | 0.5 s holster | latency table | all pairs ≤ 150 ms | Unverified |
| R-005 self-damage | WEAP-07 | rocket-jump possible | no self splash | point-blank fireball | ½ direct | Unverified |
| R-006 view-model framing | WEAP-09 | oversized, lower-right, readable | twig-scale staff | captures 16:9/21:9 | blind ID 5/5 | Unverified |

## Execution and comparison — REF-06

To fill at M1.

## Gate verdicts — REF-07

Evidence: unverified. Coverage: unverified. Mapping: proposed. Function: unverified. Presentation: unverified. Integration: unverified.
