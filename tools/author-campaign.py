"""DEC-106..109: writes the Alliance chapters from the zone snapshots (data/vmangos/<zone>).

Definitions only: every enemy is a source creature with its own model, weapon and spells; every open-zone enemy stands on a
source spawn. The Scourge chapter has no source spawns inside the walls (the 1.11 event scripts them), so its dead stand where
Stormwind's own guards and citizens stand. Run after tools/zone-snapshot/export.py; rerun freely, it overwrites its own files.
"""
import json, math, collections
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
def read(p): return json.loads((ROOT / p).read_text(encoding='utf-8-sig'))
def write(p, v, compact=False):
    f = ROOT / p; f.parent.mkdir(parents=True, exist_ok=True)
    f.write_text((json.dumps(v, ensure_ascii=False, indent=2) if not compact else '[\n' + ',\n'.join(json.dumps(x, ensure_ascii=False) for x in v) + '\n]') + '\n', encoding='utf-8', newline='\n')
ZONES = ('elwynn', 'westfall', 'deadmines', 'stormwind')
SPAWNS = {z: read(f'data/vmangos/{z}/spawns.json') for z in ZONES}
OBJECTS = {z: read(f'data/vmangos/{z}/objects.json') for z in ZONES}
CREATURES = {}
for z in ZONES:
    for c in read(f'data/vmangos/{z}/creatures.json'): CREATURES.setdefault(c['entry'], c)
def displays(entry): return [d for d in (CREATURES[entry].get(f'display_id{k}') for k in (1, 2, 3, 4)) if d]
def own_spells(entry):
    c = CREATURES[entry]
    return {c.get(f'spell_id{k}') for k in (1, 2, 3, 4) if c.get(f'spell_id{k}')} | {s['spellId'] for s in (c.get('spell_list') or {}).get('spells', [])}

# ── enemies ───────────────────────────────────────────────────────────────────────────────────────────────────────────
ROWS = []
# These models have no helmet socket (11); their head is found by the mouth (17). HeadAttachment, DEC-077.
MOUTH = ('Kobold', 'Riverpaw', 'Murloc', 'Defias Digger', 'Defias Worker', 'Defias Miner', 'Defias Strip', 'Defias Watchman', 'Rusty Harvest', 'Harvest', 'Skeletal', 'Spectral', 'Ghoul', 'Infectious', 'Undead Excavator')
def row(entry, archetype, hp, speed, attack, *, drops=(), second=None, size=None, head=True, note=None, pain=.5):
    c = CREATURES[entry]
    r = dict(id=c['name'].lower().replace("'", '').replace('.', '').replace(' ', '-'), name=c['name'], entry=entry, displayIds=displays(entry), archetype=archetype,
             health=hp, speedFactor=speed, detectionRange=0, painChance=pain, attack=attack, drops=list(drops), intendedWeapon='starter-blunderbuss')
    if size: r.update(capsuleRadius=size[0], capsuleHeight=size[1], eyeHeight=size[2])
    if head: r.update(headRadius=.28 if head is True else head[0], headAttachment=11 if head is True else head[1])
    if head is True and c['name'].startswith(MOUTH): r.update(headAttachment=17, headOffset=[0, .06, 0])
    if second: r['secondaryAttack'] = second
    if note: r['note'] = note
    ROWS.append(r)
def swing(dmg, spell=0, clip='Attack1H', tell=.55, reach=1.9, every=1.2, **k): return dict(archetype='Burst', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=reach, arcDegrees=k.pop('arc', 120), cadenceSeconds=every, **k)
def bite(dmg, spell=0, tell=.42, reach=1.7, every=1.0, **k): return swing(dmg, spell, 'AttackUnarmed', tell, reach, every, arc=150, **k)
def cast(dmg, spell, speed, every=3.2, fan=1, spread=0, tell=.7, color='#ff8a3c', form=None, clip='SpellCastDirected', **k):
    a = dict(archetype='Bolt', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=45, holdMin=10, holdMax=20, cadenceSeconds=every, projectileSpeed=speed, accent='bolt', accentColor=color, accentRank=0)
    if fan > 1: a.update(fanCount=fan, fanDegrees=spread)
    if form: a['signature'] = form
    a.update(k); return a
def throw(dmg, spell, every=2.2, burst=1, tell=.55, clip='AttackThrown', **k): return dict(archetype='Hitscan', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=40, holdMin=10, holdMax=20, cadenceSeconds=every, burstCount=burst, burstInterval=.18, spreadDegrees=2, **k)
def wave(dmg, spell, reach=20, arc=45, speed=13, every=7, tell=.85, color='#dcaa6a', clip='Attack1H'): return dict(archetype='Burst', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=reach, arcDegrees=arc, groundOnly=True, waveSpeed=speed, cadenceSeconds=every, accentColor=color)
def rush(dmg, spell, clip='AttackUnarmed'): return dict(archetype='Burst', spellId=spell, clip=clip, tellSeconds=.7, damage=dmg, range=2.0, arcDegrees=130, cadenceSeconds=2, playerEffect='Push', pushSpeed=10, dashSpeedFactor=2.2, dashSeconds=.55)
SMALL, HOUND, BOAR, SPIDER, BIRD = (.45, 1.3, 1.0), (.5, 1.0, .7), (.55, 1.1, .7), (.6, 1.0, .6), (.45, 1.2, .8)
BEASTHEAD = (.4, 17)
# DEC-110: light bodies die to a close blast, runners and ranged defenders press the flanks.
row(6, 'Fodder', 20, .55, swing(5), size=SMALL); row(257, 'Fodder', 24, .6, swing(8, tell=.45), size=SMALL); row(80, 'Rusher', 28, .98, swing(10, tell=.42), size=SMALL)
row(299, 'Rusher', 22, .95, bite(6), size=HOUND, head=BEASTHEAD); row(69, 'Rusher', 30, 1.0, bite(8), size=HOUND, head=BEASTHEAD)
row(38, 'Rusher', 30, .91, swing(12, tell=.45))
# Elwynn.
row(475, 'Fodder', 28, .6, swing(7), size=SMALL); row(40, 'Grunt', 40, .65, swing(10, 6016), size=SMALL)
row(476, 'Caster', 32, .6, cast(14, 20793, 20, leadFactor=.4, form='Kiln'), drops=['mana-small'], size=SMALL,
    second=cast(12, 20793, 24, every=5.5, range=58, tell=.65, leadFactor=.75, burstCount=2, burstInterval=.35, form='Kiln'))
row(43, 'Rusher', 34, .95, bite(9, 744), size=SPIDER, head=False); row(30, 'Rusher', 30, .9, bite(8, 744), size=SPIDER, head=False)
row(525, 'Rusher', 30, 1.0, bite(9), size=HOUND, head=BEASTHEAD); row(118, 'Rusher', 40, 1.05, bite(11), size=HOUND, head=BEASTHEAD); row(1922, 'Rusher', 36, 1.0, bite(10), size=HOUND, head=BEASTHEAD)
row(822, 'Grunt', 60, .75, bite(14, tell=.6, reach=2.1, every=1.4), size=(.7, 1.5, 1.0), head=(.45, 17))
row(524, 'Charger', 60, .8, rush(12, 6268), size=BOAR, head=BEASTHEAD); row(113, 'Charger', 60, .8, rush(10, 6268), size=BOAR, head=BEASTHEAD)
row(116, 'Grunt', 44, .72, swing(13, 8646), second=wave(10, 8646)); row(94, 'Rusher', 32, .95, swing(12, 53, tell=.45))
row(474, 'Caster', 36, .6, cast(16, 13322, 20, leadFactor=.4, color='#8fd2ff', form='Glacier'), drops=['mana-small'],
    second=cast(12, 13322, 23, every=5, range=58, fan=3, spread=30, tell=.65, leadFactor=.6, color='#8fd2ff', form='Glacier'))
row(97, 'Fodder', 34, .62, swing(9)); row(478, 'Rusher', 42, .95, swing(12, 3417, tell=.45))
row(285, 'Fodder', 28, .62, bite(8)); row(735, 'Rusher', 34, .95, bite(10)); row(46, 'Grunt', 46, .7, bite(12, 3368, tell=.55)); row(732, 'Rusher', 46, .95, bite(13, 7159))
# Westfall.
row(95, 'Gunner', 36, .65, throw(11, 10277), drops=['arrows-small']); row(504, 'Grunt', 46, .7, swing(13, 12024)); row(481, 'Rusher', 40, .95, swing(12, 7159, tell=.45))
row(589, 'Caster', 38, .6, cast(18, 19816, 18, fan=3, spread=26, form='Kiln'), drops=['mana-small'])
row(122, 'Rusher', 48, .98, swing(15, 53, tell=.45)); row(121, 'Grunt', 48, .72, swing(14, 11972), second=wave(12, 11972)); row(449, 'Grunt', 58, .74, swing(16, 12555), second=wave(14, 12555))
row(824, 'Fodder', 38, .62, swing(10)); row(1727, 'Fodder', 40, .62, swing(10, 731)); row(594, 'Grunt', 56, .7, swing(15, 8242)); row(1725, 'Gunner', 40, .62, throw(13, 6660, clip='ReadyThrown'), drops=['arrows-small'])
row(619, 'Caster', 40, .6, cast(18, 9053, 19, fan=3, spread=24, form='Kiln'), drops=['mana-small']); row(1726, 'Caster', 40, .6, cast(20, 9053, 20, every=2.8, form='Kiln'), drops=['mana-small'])
row(117, 'Fodder', 38, .64, swing(10)); row(500, 'Gunner', 38, .65, throw(12, 6660, clip='ReadyThrown'), drops=['arrows-small']); row(123, 'Rusher', 46, .98, swing(13, 8016, tell=.45))
row(124, 'Brute', 190, .75, swing(24, 13730, tell=.75, reach=2.3, every=1.8), second=wave(16, 13730), size=(.55, 1.9, 1.5)); row(98, 'Grunt', 60, .74, swing(16, 3229), second=wave(14, 3229)); row(452, 'Rusher', 48, .96, swing(14, 53, tell=.45)); row(1426, 'Grunt', 48, .68, swing(13, 11971))
row(480, 'Grunt', 56, .5, swing(14, 8014, tell=.7)); row(36, 'Grunt', 60, .52, swing(15, tell=.7), size=(.6, 2.0, 1.6)); row(114, 'Brute', 200, .5, swing(22, tell=.8, reach=2.4, every=1.9), size=(.7, 2.3, 1.8)); row(115, 'Brute', 240, .55, swing(26, 7342, tell=.8, reach=2.6, every=1.9), size=(.7, 2.3, 1.8))
row(157, 'Charger', 60, .82, rush(15, 0), size=BOAR, head=BEASTHEAD); row(454, 'Charger', 60, .8, rush(13, 6268), size=BOAR, head=BEASTHEAD); row(547, 'Charger', 60, .85, rush(17, 6268), size=(.65, 1.3, .8), head=BEASTHEAD)
row(1109, 'Rusher', 34, 1.05, bite(11, 12166), size=BIRD, head=BEASTHEAD); row(199, 'Rusher', 30, 1.05, bite(10), size=BIRD, head=BEASTHEAD); row(154, 'Rusher', 40, 1.05, bite(12, 12166), size=BIRD, head=BEASTHEAD)
row(834, 'Rusher', 32, 1.05, bite(10), size=HOUND, head=BEASTHEAD); row(833, 'Rusher', 42, 1.05, bite(12, 3149), size=HOUND, head=BEASTHEAD)
row(171, 'Grunt', 52, .72, bite(15, tell=.55)); row(456, 'Caster', 40, .6, cast(17, 9532, 22, color='#8db8ff', form='Storm'), drops=['mana-small']); row(127, 'Elemental', 80, .65, dict(archetype='Burst', spellId=11831, clip='SpellCastOmni', tellSeconds=.9, damage=20, range=6, arcDegrees=360, cadenceSeconds=3)); row(458, 'Gunner', 42, .65, throw(13, 10277), drops=['arrows-small']); row(126, 'Rusher', 38, .95, bite(12, 7357))
row(623, 'Grunt', 56, .65, swing(15, 11976)); row(624, 'Grunt', 56, .65, swing(15)); row(846, 'Rusher', 46, .9, bite(14))
# The Deadmines.
row(598, 'Fodder', 40, .62, swing(11, 6016)); row(4416, 'Grunt', 52, .66, swing(14, 6016)); row(634, 'Brute', 180, .8, swing(22, 5115, tell=.7, reach=2.1, every=1.6), second=wave(16, 5115))
row(1729, 'Caster', 44, .6, cast(20, 4979, 19, fan=3, spread=24, form='Kiln'), drops=['mana-small']); row(4417, 'Gunner', 48, .65, throw(14, 6660, burst=2, clip='ReadyThrown'), drops=['arrows-small', ]); row(4418, 'Caster', 46, .6, cast(20, 9053, 19, fan=3, spread=30, form='Kiln'), second=cast(16, 113, 14, every=7, fan=5, spread=70, color='#9fd8ff', form='Glacier'), drops=['mana-small'])
row(1731, 'Fodder', 40, .66, swing(12), size=SMALL); row(641, 'Grunt', 50, .72, swing(14), size=SMALL); row(622, 'Fodder', 40, .66, swing(12), size=SMALL); row(3947, 'Fodder', 40, .7, swing(12), size=SMALL)
row(657, 'Rusher', 52, .95, swing(15, 5172, tell=.45)); row(1732, 'Caster', 46, .6, cast(20, 2138, 20, every=2.8, form='Kiln', color='#ffb060'), second=dict(archetype='Burst', spellId=122, clip='SpellCastOmni', tellSeconds=1, damage=16, range=9, arcDegrees=360, groundOnly=True, waveSpeed=10, cadenceSeconds=8, accentColor='#9fd8ff'), drops=['mana-small']); row(636, 'Rusher', 60, 1.0, swing(17, tell=.45))
# The Scourge (1.11 invasion creatures).
row(16438, 'Fodder', 40, .62, swing(12, 589)); row(16298, 'Grunt', 56, .72, swing(16, 16244), second=wave(14, 21081, color='#8fe0ff')); row(16299, 'Caster', 48, .62, cast(18, 17014, 20, fan=3, spread=22, color='#cfe8d8', form='Knives'), drops=['mana-small'])
row(16141, 'Rusher', 56, 1.05, bite(16, 7367)); row(16244, 'Rusher', 48, .98, bite(14, 13738)); row(16383, 'Caster', 50, .7, cast(20, 28314, 17, every=2.6, color='#7dff6a', form='Kiln'), drops=['mana-small'], note='Its touch 28314 is cast by the vmangos script scourge_invasion.cpp, not by its template.')
row(8555, 'Heavy', 220, .55, dict(archetype='Rocket', spellId=16594, clip='AttackUnarmed', tellSeconds=.9, damage=18, range=50, holdMin=12, holdMax=22, cadenceSeconds=3.6, projectileSpeed=13, splashRadius=2.2, splashDamage=12, accent='orb', accentColor='#9be36a', accentRank=1, signature='Serpent'), drops=['shot-small'], size=(.9, 1.8, 1.2), head=False)
row(16025, 'Heavy', 300, .5, dict(archetype='Lob', spellId=28311, clip='AttackUnarmed', tellSeconds=1, damage=26, range=45, holdMin=10, holdMax=20, cadenceSeconds=4, projectileSpeed=14, splashRadius=3, splashDamage=18, fieldRadius=2.6, fieldSeconds=5, fieldDamagePerSecond=8, accent='orb', accentColor='#8fdc45', accentRank=1), drops=['armor-light'], size=(1.0, 2.8, 2.0), head=False)
row(16573, 'Brute', 300, .8, bite(30, 15284, tell=.8, reach=2.8, every=1.7), size=(1.0, 2.0, 1.4), head=False)

# ── bosses ────────────────────────────────────────────────────────────────────────────────────────────────────────────
BOSSES = {}
def P(id, a, every, first, fan=1, spread=0, closet=None):
    p = dict(id=id, attack=a, cadenceSeconds=every, initialDelaySeconds=first)
    if fan > 1: p.update(fanCount=fan, fanDegrees=spread)
    if closet: p['releasesCloset'] = closet
    return p
def marks(spell, dmg, n=3, r=2.6, warn=.95, gap=.55, color='#ffb35c', form='Maw', clip='Attack1H', lead=.45, tell=.75, reach=60): return dict(archetype='Burst', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=reach, arcDegrees=360, burstCount=n, burstInterval=gap, markSeconds=warn, markRadius=r, leadFactor=lead, accentColor=color, signature=form)
def ring(spell, dmg, reach=19, n=1, speed=11, color='#ff8a4a', form='Howl', clip='Attack1H', tell=1.0): return dict(archetype='Burst', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=reach, arcDegrees=360, groundOnly=True, waveSpeed=speed, burstCount=n, burstInterval=.95, accentColor=color, signature=form)
def bolts(spell, dmg, speed, tell=.8, color='#ff8a3c', form='Kiln', clip='SpellCastDirected', n=1, gap=.3, lead=0, **k): return dict(archetype='Bolt', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=60, projectileSpeed=speed, burstCount=n, burstInterval=gap, leadFactor=lead, accent='bolt', accentColor=color, accentRank=1, signature=form, **k)
def lob(spell, dmg, speed=15, splash=3, field=0, color='#ff9a3c', form='Kiln', clip='AttackThrown', n=1, gap=.45, tell=.9):
    a = dict(archetype='Lob', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=55, projectileSpeed=speed, splashRadius=splash, splashDamage=round(dmg * .7), burstCount=n, burstInterval=gap, accent='orb', accentColor=color, accentRank=1, signature=form)
    if field: a.update(fieldRadius=splash, fieldSeconds=field, fieldDamagePerSecond=9)
    return a
def charge(spell, dmg, clip='Attack1H', speed=2.4, secs=.8, tell=.9, color='#ffcf7a'): return dict(archetype='Charge', spellId=spell, clip=clip, tellSeconds=tell, damage=dmg, range=40, dashSpeedFactor=speed, dashSeconds=secs, playerEffect='Push', pushSpeed=13, accentColor=color)
def spin(spell, dmg, n=6, reach=4.6, clip='Attack1H', color='#ff9a4a'): return dict(archetype='Burst', spellId=spell, clip=clip, tellSeconds=.9, damage=dmg, range=reach, arcDegrees=360, burstCount=n, burstInterval=.35, spinSpeedFactor=.4, accentColor=color, signature='Lash')
def pack(spell, dmg, speed=15, lanes=3.6, ranks=2, color='#ff6a2a', clip='Attack1H'): return dict(archetype='Bolt', spellId=spell, clip=clip, tellSeconds=1.1, damage=dmg, range=44, projectileSpeed=speed, laneSpacing=lanes, projectileRadius=.75, groundHugging=True, groundOnly=True, burstCount=ranks, burstInterval=.95, accentColor=color, signature='Pack')
ENRAGED = 'becomes enraged!'  # broadcast text 2384, the source's own emote
def boss(entry, hp, speed, melee, patterns, phases, script, *, size=(.5, 1.8, 1.4), key=None, drops=('health-large',), name=None, note=None, extra=None):
    c = CREATURES[entry]; k = key or c['name'].lower().replace("'", '').replace('.', '').replace(' ', '-')
    BOSSES[k] = dict(schemaVersion=1, key=k, name=name or c['name'], primaryEntry=entry, displayIds=displays(entry), health=hp, speedFactor=speed, detectionRange=0,
        capsuleRadius=size[0], capsuleHeight=size[1], eyeHeight=size[2], source=dict(script=script, path='data/vmangos (zone snapshot) creatures.json + scripts.json', **({'note': note} if note else {})),
        melee=melee, patterns=patterns, phases=phases, deathDrops=list(drops), **(extra or {}))
def phases(first, *later):
    out = [dict(id='opening', patterns=first)]
    for i, (at, ids, say, mult, *rest) in enumerate(later): out.append(dict(id=f'phase-{i + 2}', healthBelow=at, patterns=ids, say=say, cadenceMultiplier=mult, **(rest[0] if rest else {})))
    return out
AMMO = ('health-large', 'shot-large')
# Northshire
boss(103, 720, .86, swing(15, tell=.6, reach=3.0), [P('snap-kick', charge(8646, 14), 5, 1.5), P('knives', bolts(8646, 11, 22, lead=.5, form='Knives', color='#d8d8e8', clip='Attack1H', n=2), 5, 3.5, 3, 24), P('brothers', ring(8646, 12, reach=14), 9, 5)],
     phases(['knives', 'snap-kick'], (.66, ['knives', 'snap-kick', 'brothers'], 'The Brotherhood will not tolerate your actions.', 1.08), (.33, ['knives', 'snap-kick', 'brothers'], 'Feel the power of the Brotherhood!', 1.15)), 'creature_template 103; broadcast 1866, 1867', drops=('health-large', 'arrows-large'), extra=dict(revealScale=1.85),
     note="Garrick has no spell of his own in the source; his kick and knives use Snap Kick 8646, the Defias Bandits' own, on the same faction.")
# Elwynn
boss(79, 900, .66, swing(14, 9128, tell=.65), [P('cave-in', marks(9128, 14, n=3, r=2.4, form='Hammer', color='#e7b860'), 6.5, 2), P('taskmasters-shout', ring(9128, 14, reach=16, n=2), 9, 4.5), P('pick', charge(9128, 16, secs=.7), 8, 6)],
     phases(['cave-in', 'taskmasters-shout'], (.66, ['cave-in', 'taskmasters-shout', 'pick'], ENRAGED, 1.08), (.33, ['cave-in', 'taskmasters-shout', 'pick'], ENRAGED, 1.15)), 'spell list 790: Battle Shout 9128', size=(.5, 1.5, 1.2), drops=AMMO)
boss(471, 900, .78, bite(14, 16400, tell=.55, reach=2.6), [P('web', bolts(12023, 10, 16, form='Shackles', color='#e8f0ff', clip='AttackUnarmed'), 5, 2, 5, 60), P('ambush', charge(16400, 16, clip='AttackUnarmed'), 7, 4), P('brood', marks(16400, 12, n=4, r=2.2, form='Fangs', color='#9ad860', clip='AttackUnarmed'), 8, 6)],
     phases(['web', 'ambush'], (.66, ['web', 'ambush', 'brood'], ENRAGED, 1.1), (.33, ['web', 'ambush', 'brood'], ENRAGED, 1.2)), 'spell list 4710: Web 12023, Poison 16400', size=(.95, 1.4, .9), drops=('health-large', 'mana-large'))
boss(448, 1400, .84, swing(18, 6730, tell=.6, reach=2.4), [P('rushing-charge', charge(6268, 20, secs=.95, speed=2.6), 6, 2), P('head-butt', spin(6730, 7), 9, 5), P('gnolls', pack(6016, 14), 8, 4), P('eviscerate', marks(6016, 16, n=4, r=2.6, form='Cleaver', color='#ff6a4a'), 7, 6)],
     phases(['rushing-charge', 'gnolls'], (.66, ['rushing-charge', 'gnolls', 'head-butt'], 'More bones to gnaw on...', 1), (.33, ['rushing-charge', 'gnolls', 'head-butt', 'eviscerate'], ENRAGED, 1.2)), 'spell list 4480: Head Butt 6730, Pierce Armor 6016, Rushing Charge 6268; broadcast 1871', size=(.6, 2.1, 1.7), drops=('health-mega', 'shot-large', 'mana-large'), extra=dict(revealScale=1.4))
# Westfall
boss(573, 1500, .5, swing(24, 5568, tell=.75, reach=2.8, every=1.8), [P('reap', spin(5568, 9, n=7, reach=5.4), 9, 2.5), P('trample', ring(5568, 18, reach=22, n=2, form='Hammer', color='#ffce7a'), 8, 4.5), P('furrows', pack(5568, 16, speed=14, lanes=3.4, ranks=3, color='#ffd060'), 9, 6)],
     phases(['reap', 'furrows'], (.6, ['reap', 'furrows', 'trample'], ENRAGED, 1), (.3, ['reap', 'furrows', 'trample'], ENRAGED, 1.3)), 'spell list 5730: Trample 5568', size=(.8, 2.6, 2.0), drops=AMMO)
boss(506, 1500, .84, swing(20, 5164, tell=.6, reach=2.3), [P('knockdown', charge(5164, 20), 6, 2), P('screech', ring(3136, 16, reach=20, n=2), 9, 4), P('orders', pack(3136, 15), 8, 5.5)],
     phases(['knockdown'], (.66, ['knockdown', 'orders'], 'More bones to gnaw on...', 1), (.33, ['knockdown', 'orders', 'screech'], ENRAGED, 1.2)), 'spell list 5060: 3136, Knockdown 5164', size=(.6, 2.0, 1.6), drops=('health-large', 'arrows-large'))
boss(391, 1600, .8, bite(20, 3584, tell=.55, reach=2.2), [P('infection', lob(3584, 18, n=3, splash=2.6, field=4, color='#8fd84a', form='Serpent', clip='AttackUnarmed'), 6.5, 2), P('tide', ring(3584, 16, reach=24, n=3, color='#6ac8e8'), 9, 4.5), P('leap', charge(3584, 20, clip='AttackUnarmed'), 7, 6)],
     phases(['infection'], (.66, ['infection', 'tide'], ENRAGED, 1), (.33, ['infection', 'tide', 'leap'], ENRAGED, 1.2)), 'spell list 3910: Volatile Infection 3584', size=(.5, 1.7, 1.3), drops=('health-large', 'mana-large'))
boss(599, 1700, .7, swing(14, 9053, tell=.6), [P('fireball', bolts(9053, 22, 21, n=3, gap=.35, lead=.4), 4.5, 1.5), P('chains', bolts(512, 14, 15, form='Shackles', color='#a8e0ff'), 7, 4, 7, 80), P('sleep', marks(700, 18, n=5, r=2.6, form='Eclipse', color='#b487ff', clip='SpellCastDirected'), 8, 6)],
     phases(['fireball'], (.66, ['fireball', 'chains'], 'The Brotherhood will not tolerate your actions.', 1), (.33, ['fireball', 'chains', 'sleep'], 'Feel the power of the Brotherhood!', 1.2)), 'spell list 5990: Sleep 700, Polymorph 228, Chains of Ice 512, Fireball 9053', size=(.45, 1.8, 1.5), drops=('health-mega', 'mana-large', 'armor-light'), note='Polymorph takes the player out of play, which MOVE-04 forbids; it is left out.')
# The Deadmines
boss(644, 1700, .62, swing(28, 6304, tell=.75, reach=2.8, every=1.7), [P('slam', ring(6304, 20, reach=22, n=2, form='Hammer', color='#ffb86a', clip='Attack2H'), 6.5, 2), P('hammerfall', marks(6304, 22, n=3, r=3.2, form='Hammer', color='#ffc27a', clip='Attack2H', warn=1.05), 7, 4.5), P('stampede', charge(6304, 24, clip='Attack2H'), 8, 6)],
     phases(['slam'], (.66, ['slam', 'hammerfall'], 'VanCleef pay big for you heads!', 1), (.33, ['slam', 'hammerfall', 'stampede'], ENRAGED, 1.2)), "EventAI 64401; Rhahk'Zor Slam 6304; broadcast 5619, voice 5774", size=(.9, 3.0, 2.3), drops=AMMO)
boss(642, 2000, .58, swing(26, 3603, tell=.7, reach=2.9, every=1.6), [P('saw', spin(3603, 9, n=8, reach=5.2, color='#ffe08a'), 9, 3), P('timber', pack(3603, 18, speed=16, lanes=3.4, ranks=3, color='#d8a060'), 8, 1.5), P('terrify', ring(7399, 18, reach=24, n=2), 9, 5)],
     phases(['timber'], (.66, ['timber', 'saw'], ENRAGED, 1), (.33, ['timber', 'saw', 'terrify'], ENRAGED, 1.25)), "spell list 6420: Terrify 7399, Distracting Pain 3603", key='sneed', name="Sneed's Shredder", size=(.9, 2.8, 2.1), drops=('health-large', 'arrows-large'))
boss(1763, 1800, .66, swing(18, 5213, tell=.6), [P('molten-metal', lob(5213, 22, n=3, splash=3, field=5, color='#ff7a2a'), 5.5, 1.5), P('castings', bolts(5213, 18, 18, n=2), 7, 4, 7, 90), P('crucible', marks(5213, 22, n=5, r=2.8, form='Kiln', color='#ff8a3a'), 8, 6)],
     phases(['molten-metal'], (.66, ['molten-metal', 'castings'], 'Get those parts moving down to the ship!', 1), (.33, ['molten-metal', 'castings', 'crucible'], ENRAGED, 1.2)), 'spell list 17630: Molten Metal 5213; broadcast 1146', size=(.45, 1.4, 1.1), drops=('health-large', 'mana-large'))
boss(646, 2400, .74, swing(26, 6435, tell=.65, reach=2.7, every=1.5), [P('stomp', ring(6432, 22, reach=30, n=2, speed=12, form='Hammer', color='#ffd08a'), 7, 2), P('slam', charge(6435, 26, secs=.9), 6.5, 4), P('flurry', spin(6435, 9, n=7, reach=5), 9, 6)],
     phases(['stomp', 'slam'], (.66, ['stomp', 'slam', 'flurry'], "You land lubbers are tougher than I thought! I'll have to improvise!", 1), (.33, ['stomp', 'slam', 'flurry'], "D'ah! Now you're making me angry!", 1.3)), 'EventAI 64601-64606: stomp and a new weapon at 66% and 33%; broadcast 1149, 1344, 1345, voice 5777-5779', key='mr-smite', size=(.85, 2.9, 2.2), drops=('health-mega', 'shot-large'))
boss(647, 2200, .76, swing(22, 5532, tell=.6, reach=2.4), [P('harpoon', bolts(5208, 24, 27, form='Pinion', color='#b8e07a', clip='AttackThrown', n=3, gap=.4, lead=.5), 5, 1.5), P('cleave', spin(5532, 9), 9, 4), P('broadside', marks(5208, 22, n=5, r=3, form='Kiln', color='#ffb04a', clip='AttackThrown'), 8, 6)],
     phases(['harpoon'], (.66, ['harpoon', 'cleave'], ENRAGED, 1), (.33, ['harpoon', 'cleave', 'broadside'], ENRAGED, 1.2)), 'spell list 6470: Poisoned Harpoon 5208, Cleave 5532', key='captain-greenskin', size=(.5, 1.8, 1.4), drops=('health-large', 'arrows-large'))
boss(645, 1500, .8, bite(18, 6306, tell=.55), [P('acid', lob(6306, 20, n=4, splash=2.6, field=5, color='#9ade3a', form='Serpent', clip='AttackUnarmed'), 5.5, 1.5), P('cooking', marks(5174, 18, n=5, r=2.4, form='Vortex', color='#e8d05a', clip='AttackUnarmed'), 7, 4)],
     phases(['acid'], (.5, ['acid', 'cooking'], ENRAGED, 1.1)), "EventAI 64501 at 50%: Cookie's Cooking 5174; Acid Splash 6306", size=(.5, 1.5, 1.2), drops=('health-mega', 'armor-heavy'))
boss(639, 3200, .92, swing(22, 3417, tell=.45, reach=2.2, every=1.0), [P('thrash', charge(3417, 24, secs=.7, speed=2.8, tell=.7), 5, 1.5), P('thrown-blades', bolts(3391, 18, 22, form='Knives', color='#e8eaf4', clip='Attack1H', n=2, gap=.4), 5.5, 3, 5, 46), P('in-the-shadows', marks(3417, 24, n=5, r=2.7, form='Eclipse', color='#a04a5a', lead=.6), 7.5, 5), P('whirl', spin(3417, 9, n=8, reach=5), 10, 7)],
     phases(['thrash', 'thrown-blades'], (.75, ['thrash', 'thrown-blades', 'in-the-shadows'], 'Lapdogs, all of you!', 1), (.35, ['thrash', 'thrown-blades', 'in-the-shadows', 'whirl'], 'The Brotherhood shall prevail!', 1.25, {'releasesCloset': 'out-of-the-shadows'})), 'EventAI 63902-63907: yells on aggro, 75%, 50% (allies), 35%, 10%; broadcast 6061-6065, voice 5780-5784', key='edwin-vancleef', size=(.5, 1.9, 1.5), drops=('health-mega', 'armor-heavy', 'shot-large', 'mana-large'), extra=dict(requiresAll=False),
     note="The source calls his allies at 50% and yells again at 35% and 10%; a boss here has three phases (ENC-02), so the allies come at 35%.")
# Stormwind
EVENT = 'vmangos scourge_invasion.cpp (1.11 Scourge Invasion)'
boss(16394, 2600, .72, bite(26, 28315, tell=.65, reach=2.8, every=1.4), [P('damage-vs-guards', ring(28315, 20, reach=26, n=2, form='Rift', color='#8dff6a', clip='AttackUnarmed'), 7, 2), P('flames', bolts(28314, 18, 17, color='#7dff6a', form='Kiln'), 5.5, 3.5, 7, 70), P('graves', marks(28315, 22, n=6, r=2.7, form='Maw', color='#9dff7a', clip='AttackUnarmed', gap=.4), 8, 5)],
     phases(['flames'], (.66, ['flames', 'damage-vs-guards'], ENRAGED, 1), (.33, ['flames', 'damage-vs-guards', 'graves'], ENRAGED, 1.2)), EVENT, size=(1.0, 3.0, 2.2), drops=('health-large', 'mana-large'))
boss(16382, 3000, .66, bite(32, 28315, tell=.75, reach=3.2, every=1.6), [P('hook', charge(28315, 28, clip='AttackUnarmed', secs=1.0, speed=2.6), 6, 2), P('bile', lob(28311, 24, n=4, splash=3.2, field=6, color='#9ade3a', form='Serpent', clip='AttackUnarmed'), 7, 4), P('stitches', ring(28315, 22, reach=28, n=3, form='Hammer', color='#b8e86a', clip='AttackUnarmed'), 9, 6)],
     phases(['hook'], (.66, ['hook', 'bile'], ENRAGED, 1), (.33, ['hook', 'bile', 'stitches'], ENRAGED, 1.2)), EVENT, size=(1.1, 3.4, 2.5), drops=('health-large', 'shot-large'))
boss(14697, 2800, .6, bite(30, 5568, tell=.75, reach=3.2, every=1.6), [P('trample', ring(5568, 22, reach=28, n=3, form='Hammer', color='#c8d89a', clip='AttackUnarmed'), 7.5, 2), P('knockdown', charge(16790, 26, clip='AttackUnarmed', secs=1.0), 6.5, 4), P('bones', marks(16790, 24, n=5, r=3, form='Maw', color='#d8e8b0', clip='AttackUnarmed'), 8, 6)],
     phases(['trample'], (.66, ['trample', 'knockdown'], ENRAGED, 1), (.33, ['trample', 'knockdown', 'bones'], ENRAGED, 1.2)), EVENT + '; spell list: 16790, Trample 5568', size=(1.1, 3.4, 2.5), drops=('health-large', 'arrows-large'))
boss(16143, 4200, .8, bite(28, 16568, tell=.6, reach=2.8, every=1.3), [P('mind-flay', bolts(16568, 20, 20, color='#b07aff', form='Shackles', n=4, gap=.28, lead=.5), 5, 1.5), P('doom', marks(12542, 26, n=6, r=3, form='Eclipse', color='#9a5aff', clip='SpellCastDirected', gap=.45), 7, 3.5), P('dread', ring(12542, 22, reach=34, n=3, form='Rift', color='#7a5aff', clip='SpellCastDirected'), 9, 6), P('shades', bolts(16568, 20, 13, color='#c09aff', form='Orrery'), 8, 5, 11, 160)],
     phases(['mind-flay', 'doom'], (.66, ['mind-flay', 'doom', 'dread'], ENRAGED, 1, {'releasesCloset': 'the-court-of-the-dead'}), (.33, ['mind-flay', 'doom', 'dread', 'shades'], ENRAGED, 1.25)), EVENT + ': Mind Flay 16568, Fear 12542', size=(.9, 3.0, 2.2), drops=('health-mega', 'armor-heavy'))

# ── levels ────────────────────────────────────────────────────────────────────────────────────────────────────────────
def near(zone, name, i=0): return [s for s in SPAWNS[zone] if s['name'] == name][i]
def at(s): return [round(s['x'], 2), round(s['y'], 2), round(s['z'], 2)]
def fill(entries, x, y, r, every=1): return dict(entries=entries, at=[x, y], radius=r, every=every)
def zone_room(id, name, waypoint, fills=(), encounter=None, guid=None, checkpoint=False, **k):
    r = dict(id=id, name=name, waypoint=waypoint, stream=True, checkpoint=checkpoint, fill=list(fills), **k)
    if encounter: r['encounter'] = encounter
    if guid: r['encounterGuid'] = guid
    return r
SUPPLY = {'Food Crate': 'health-small', 'Barrel of Milk': 'health-small', 'Water Barrel': 'mana-small', 'Battered Chest': None}
def supplies(zone, rooms, play, gap=34, reach=1.15, most=46):
    """The source's food crates, milk and chests, where they stand, wherever there is a fight nearby (ENC-07)."""
    circles = [(f['at'][0], f['at'][1], f['radius'] * reach) for r in rooms for f in r['fill']]
    taken, out, chest = [], [], 0
    for o in sorted(OBJECTS[zone], key=lambda o: (o['name'] != 'Battered Chest', o['guid'])):
        if o['name'] not in SUPPLY or not (play[0] < o['x'] < play[1] and play[2] < o['y'] < play[3]): continue
        if not any(math.dist((o['x'], o['y']), c[:2]) < c[2] for c in circles) or any(math.dist((o['x'], o['y'], o['z']), t) < gap for t in taken): continue
        kind = SUPPLY[o['name']]
        if kind is None: kind = ['shot-small', 'armor-bonus', 'arrows-small', 'mana-small', 'armor-light', 'shot-large'][chest % 6]; chest += 1
        # DEC-112. Upgrade the chest on the actual path through Jasperlode before Mother Fang.
        # Preserve the rotation for every later supply.
        if zone == 'elwynn' and o['guid'] == 30782: kind = 'arrows-large'
        taken.append((o['x'], o['y'], o['z'])); out.append(dict(id=kind, at=[round(o['x'], 2), round(o['y'], 2), round(o['z'] + .3, 2)]))
        if len(out) >= most: break
    return out
def level(id, name, map, rooms, objectives, rewards, zone=None, play=None):
    # DEC-112. One route, with a soft pace target in seconds for each leg.
    routes = {
        'northshire': [('echo-ridge', 50), ('vineyards', 60), ('garrick', 45)],
        'elwynn': [('jasperlode', 150), ('crystal-lake', 90), ('fargodeep', 135), ('hogger', 145)],
        'westfall': [('molsen', 135), ('riverpaw', 90), ('longshore', 170), ('the-mine', 120)],
        'deadmines': [('rhahkzor', 90), ('sneed', 90), ('gilnid', 105), ('smite', 100), ('greenskin', 150), ('vancleef', 70)],
        'stormwind': [('trade', 80), ('mage-quarter', 110), ('cathedral', 105), ('dwarven', 100), ('old-town', 120), ('keep', 140)]
    }
    by_id = {o['id']: o for o in objectives}
    assert set(by_id) == {key for key, _ in routes[id]}
    objectives = []
    for key, seconds in routes[id]:
        goal = by_id[key]
        goal['parSeconds'] = seconds
        # All earlier stops matter when an old save has completed them out of order.
        goal['after'] = [o['id'] for o in objectives]
        objectives.append(goal)
    if zone:
        rooms[0].setdefault('pickups', []).extend(supplies(zone, rooms, play))
    write(f'data/episodes/campaign/{id}.json', dict(schemaVersion=1, id=id, name=name, map=map, startTrigger=0, objectives=objectives, rewards=rewards, rooms=rooms))
def kill(id, text, entries, count, where, after=(), within=0, supply=None):
    goal = dict(id=id, kind='Kill', text=text, entries=entries, count=count, at=where, after=list(after))
    if within: goal['within'] = within
    if supply: goal['supply'] = supply
    return goal
def beat(id, text, key, where, after=()): return dict(id=id, kind='Boss', text=text, encounter=key, at=where, after=list(after))
campaign = read('data/campaign/alliance.json'); PLAY = {c['id']: c['play'] for c in campaign['chapters']}; START = {c['id']: c['start'] for c in campaign['chapters']}

# DEC-110. Keep every fifth defender. Put Elwynn casters at selected *vacated* posts,
# retaining the source caster model and kit, with separate campaign identities for saves.
KOBOLD, WOLF, THUG = [6, 257, 80], [299, 69], [38]
reinforcements = []
def reinforce(entries, center, caster, first_guid, sentries):
    posts = sorted((s for s in SPAWNS['elwynn'] if s['entry'] in entries and math.dist(at(s)[:2], center) <= 260), key=lambda s: s['guid'])
    models = [s for s in SPAWNS['elwynn'] if s['entry'] == caster]
    ids = []
    available = {p['guid']: p for i, p in enumerate(posts) if i % 5}
    for i, post_guid in enumerate(sentries):
        post = available.pop(post_guid)
        source = models[i % len(models)]
        unit = {k: source[k] for k in ('entry', 'name', 'model', 'equipment_id', 'spells', 'speed_walk')}
        unit.update(guid=first_guid + i, postGuid=post_guid, casterGuid=source['guid'], movement_type=0, wander_distance=0, **{k: post[k] for k in ('x', 'y', 'z', 'facing')})
        reinforcements.append(unit)
        ids.append(dict(guid=unit['guid']))
    return ids
# Two sightlines into the mine approach, two along its slope and two guarding the turn south.
geomancers = reinforce(KOBOLD, (-8750, -170), 476, 9200001, [79994, 80021, 80024, 80033, 80094, 80108])
# Cover the crossing, the vineyard path and the approach to the shack in pairs.
wizards = reinforce(THUG, (-9050, -350), 474, 9200101, [80244, 80237, 80148, 80236, 80195, 80209])
write('data/campaign/northshire-spawns.json', reinforcements, compact=True)
# DEC-111. Anchor small paired supplies to known ground on the two opening maps.
def recovery(potion, scroll):
    def post(guid):
        x, y, z = at(next(s for s in SPAWNS['elwynn'] if s['guid'] == guid))
        return [x, y, round(z + .3, 2)]
    return [dict(id='health-small', at=post(potion)), dict(id='armor-small', at=post(scroll))]

garrick = near('elwynn', 'Garrick Padfoot')
level('northshire', 'Northshire', 0, [
    zone_room('abbey', 'Northshire Abbey', START['northshire'], [fill(WOLF, -8900, -160, 260, 5)], checkpoint=True, pickups=[dict(id='weapon-bow', at=START['northshire'])]),
    zone_room('echo-ridge', 'Echo Ridge Mine', [-8690.0, -130.0, 89.0], [fill(KOBOLD, -8750, -170, 260, 5)], spawns=geomancers, pickups=recovery(79995, 80000)),
    zone_room('vineyards', 'Northshire Vineyards', [-9060.0, -330.0, 73.0], [fill(THUG, -9050, -350, 260, 5)], spawns=wizards, pickups=recovery(80210, 80150)),
    zone_room('padfoot', "Garrick's Shack", at(garrick), encounter='garrick-padfoot', guid=garrick['guid']),
], [kill('echo-ridge', 'Echo Ridge kobolds', KOBOLD + [476], 12, [-8690.0, -130.0, 89.0], supply='arrows-large'),
    kill('vineyards', 'Vineyard Defias', THUG + [474], 10, [-9060.0, -330.0, 73.0], supply='arrows-large'),
    beat('garrick', 'Kill Garrick Padfoot', 'garrick-padfoot', at(garrick), ['echo-ridge', 'vineyards'])],
    {'echo-ridge': 'blunderbuss', 'garrick-padfoot': 'sword'}, 'elwynn', PLAY['northshire'])

narg, fang, hogger = near('elwynn', 'Narg the Taskmaster'), near('elwynn', 'Mother Fang'), near('elwynn', 'Hogger')
MURLOC = [285, 735, 46, 732]
# DEC-112. The mine approach has no original bears. Use known ground and the zone's
# own creatures, with distinct save identities. Keep the wolves at their original posts.
forest = []
for i, (post_guid, entry) in enumerate([(81099, 822), (81095, 30), (81110, 822), (81059, 822), (81056, 118)]):
    post = next(s for s in SPAWNS['elwynn'] if s['guid'] == post_guid)
    model = next(s for s in SPAWNS['elwynn'] if s['entry'] == entry)
    unit = {k: model[k] for k in ('entry', 'name', 'model', 'equipment_id', 'spells', 'speed_walk')}
    unit.update(guid=9200201 + i, postGuid=post_guid, creatureGuid=model['guid'], movement_type=0, wander_distance=0,
                **{k: post[k] for k in ('x', 'y', 'z', 'facing')})
    forest.append(unit)
write('data/campaign/elwynn-spawns.json', forest, compact=True)
wildlife = [dict(guid=s['guid']) for s in forest] + [dict(guid=g) for g in (79921, 81098, 81063)]

level('elwynn', 'Elwynn Forest', 0, [
    zone_room('road', 'The Goldshire Road', START['elwynn'], [fill([525, 1922, 118], -9500, 0, 720, 3), fill([524, 113], -9500, 0, 720, 3), fill([822], -9500, -200, 900, 2), fill([30], -9500, 0, 900, 3)], checkpoint=True, spawns=wildlife),
    zone_room('fargodeep', 'Fargodeep Mine', [-9790.0, 160.0, 25.0], [fill([475, 40, 476], -9820, 170, 230, 2)], encounter='narg-the-taskmaster', guid=narg['guid'], pickups=recovery(80620, 80617)),
    zone_room('jasperlode', 'Jasperlode Mine', [-9100.0, -560.0, 61.0], [fill([40, 476, 43, 475], -9180, -640, 260, 2)], encounter='mother-fang', guid=fang['guid'], pickups=recovery(80982, 80985)),
    zone_room('crystal-lake', 'Crystal Lake', [-9470.0, -350.0, 57.0], [fill(MURLOC, -9490, -330, 260, 2)], pickups=recovery(81065, 81051)),
    zone_room('brackwell', 'The Orchard and the Fields', [-9450.0, 470.0, 53.0], [fill([116, 474, 94], -9420, 480, 330), fill([116, 94], -9880, -150, 220)], offRoute=True),
    zone_room('forests-edge', "Forest's Edge", [-9960.0, 590.0, 40.0], [fill([97, 478], -9980, 620, 260)], encounter='hogger', guid=hogger['guid'], pickups=recovery(80505, 80731)),
], [beat('fargodeep', 'Narg the Taskmaster at Fargodeep', 'narg-the-taskmaster', at(narg)), beat('jasperlode', 'Mother Fang at Jasperlode', 'mother-fang', at(fang)), kill('crystal-lake', 'Crystal Lake murlocs', MURLOC, 12, [-9470.0, -330.0, 57.0]),
    beat('hogger', "Hogger at Forest's Edge", 'hogger', at(hogger), ['fargodeep', 'jasperlode', 'crystal-lake'])],
    {'narg-the-taskmaster': 'axe', 'mother-fang': 'crossbow', 'crystal-lake': 'frost-staff', 'hogger': 'fire-staff'}, 'elwynn', PLAY['elwynn'])

reaper, brash, murk, marisa = (near('westfall', n) for n in ('Foe Reaper 4000', 'Sergeant Brashclaw', 'Old Murk-Eye', "Marisa du'Paige"))
level('westfall', 'Westfall', 0, [
    zone_room('bridge', 'The Westfall Road', START['westfall'], [fill([834, 833], -10300, 1300, 900), fill([157, 454, 547], -10400, 1300, 900), fill([1109, 199, 154], -10400, 1300, 900, 2), fill([480, 481], -9850, 1000, 260)], checkpoint=True),
    zone_room('molsen', 'The Molsen Farm', at(reaper), [fill([114, 36, 115], -10200, 1400, 230), fill([95, 116], -10180, 1400, 200)], encounter='foe-reaper-4000', guid=reaper['guid']),
    zone_room('jansen', 'The Fields', [-10580.0, 1670.0, 42.0], [fill([114, 36, 589], -10580, 1670, 200), fill([95, 504], -10380, 1350, 220)], offRoute=True),
    zone_room('riverpaw', 'The Riverpaw Camp', at(brash), [fill([117, 500, 123, 124, 452], -10100, 1700, 300)], encounter='sergeant-brashclaw', guid=brash['guid']),
    zone_room('longshore', 'The Longshore', [-11130.0, 1960.0, 12.0], [fill([127, 171, 458], -11150, 1980, 260), fill([123, 124], -11000, 1950, 180)], encounter='old-murk-eye', guid=murk['guid']),
    zone_room('moonbrook', 'Moonbrook', [-11010.0, 1490.0, 43.0], [fill([589, 121, 122, 449, 95], -11020, 1520, 230), fill([589, 122, 121, 449], -11200, 1250, 220)]),
    zone_room('the-mine', 'The Mine under Moonbrook', at(marisa), [fill([824, 1727, 594, 1725, 619, 1726, 623, 624], -11200, 1560, 200)], encounter='marisa-dupaige', guid=marisa['guid']),
], [beat('molsen', 'Stop the Foe Reaper 4000 on the Molsen Farm', 'foe-reaper-4000', at(reaper)), beat('riverpaw', 'Kill Sergeant Brashclaw at the Riverpaw camp', 'sergeant-brashclaw', at(brash)), beat('longshore', 'Kill Old Murk-Eye on the Longshore', 'old-murk-eye', at(murk)),
    beat('the-mine', "Find the Deadmines: kill Marisa du'Paige under Moonbrook", 'marisa-dupaige', at(marisa), ['molsen', 'riverpaw', 'longshore'])],
    {'foe-reaper-4000': 'wand', 'sergeant-brashclaw': 'blunderbuss:2099', 'old-murk-eye': 'bow:2824', 'marisa-dupaige': 'sword:11786'}, 'westfall', PLAY['westfall'])

DM = {n: near('deadmines', n) for n in ("Rhahk'Zor", "Sneed's Shredder", 'Gilnid', 'Mr. Smite', 'Captain Greenskin', 'Cookie', 'Edwin VanCleef')}
allies = [s for s in SPAWNS['deadmines'] if s['entry'] == 636]; court = sorted(allies, key=lambda s: math.dist((s['x'], s['y'], s['z']), at(DM['Edwin VanCleef'])))[:2]
CREW = [598, 4416, 634, 1725, 1729, 4417, 4418, 1731, 641, 622, 3947, 657, 1732, 636]
def dm_room(id, name, way, x, y, r, z, **k):
    lo, hi = z; mine = [s for s in SPAWNS['deadmines'] if s['entry'] in CREW and s['guid'] not in {c['guid'] for c in court} and s['guid'] not in USED and math.dist((s['x'], s['y']), (x, y)) <= r and lo <= s['z'] <= hi]
    USED.update(s['guid'] for s in mine)
    return dict(id=id, name=name, waypoint=way, stream=True, spawns=[dict(guid=s['guid']) for s in sorted(mine, key=lambda s: s['guid'])], **k)
USED = set()
def supply(kind, x, y, z): return dict(id=kind, at=[x, y, z])
def crates(names, kinds, box):
    out = []
    for o in sorted(OBJECTS['deadmines'], key=lambda o: o['guid']):
        if o['name'] in names and box[0] <= o['y'] <= box[1] and not any(math.dist(at(o), p['at']) < 6 for p in out): out.append(dict(id=kinds[len(out) % len(kinds)], at=[round(o['x'], 2), round(o['y'], 2), round(o['z'] + .4, 2)]))
    return out
CHEST = ('Large Battered Chest', 'Box of Assorted Parts', 'Mysterious Deadmines Chest', "Smite's Chest"); FOOD = ('Food Crate', 'Barrel of Milk')
door = lambda guid, name, opens, **k: dict(guid=guid, name=name, opens=opens, **k)
rooms = [
    dm_room('the-mine', 'The Mine', START['deadmines'], -60, -395, 75, (40, 75), checkpoint=True, pickups=crates(CHEST, ['shot-large', 'armor-bonus', 'health-small'], (-450, -330))),
    dm_room('rhahkzor', "Rhahk'Zor's Hall", at(DM["Rhahk'Zor"]), -170, -430, 75, (40, 75), encounter='rhahkzor', encounterGuid=DM["Rhahk'Zor"]['guid'], checkpoint=True, checkpointAt=[-150.0, -420.0, 56.0], doors=[door(30533, 'Factory Door', 'defeat', encounter='rhahkzor')]),
    dm_room('the-timber-hall', 'The Lumber Mill', at(DM["Sneed's Shredder"]), -260, -500, 95, (40, 75), encounter='sneed', encounterGuid=DM["Sneed's Shredder"]['guid'], checkpoint=True, checkpointAt=[-248.0, -482.0, 50.0], doors=[door(26183, 'Heavy Door', 'approach'), door(26185, 'Mast Room Door', 'defeat', encounter='sneed')], pickups=crates(CHEST, ['shot-large', 'health-large', 'arrows-large', 'armor-light'], (-545, -455))),
    dm_room('the-foundry', 'The Foundry', at(DM['Gilnid']), -210, -580, 110, (10, 75), encounter='gilnid', encounterGuid=DM['Gilnid']['guid'], checkpoint=True, checkpointAt=[-236.0, -580.0, 51.0], doors=[door(26184, 'Heavy Door', 'approach'), door(26182, 'Foundry Door', 'defeat', encounter='gilnid')], pickups=crates(CHEST, ['mana-large', 'health-large', 'shot-large', 'armor-bonus'], (-612, -546))),
    dm_room('the-cannon', 'The Iron Clad Door', [-107.0, -655.0, 7.5], -125, -625, 70, (0, 30), switches=[dict(id='cannon', sourceGuid=26205, key='defias-gunpowder')], doors=[door(30534, 'Iron Clad Door', 'switch', switch='cannon')], checkpoint=True, checkpointAt=[-125.0, -640.0, 14.0],
            pickups=[dict(id='key-gunpowder', at=[round(v, 2) for v in at(next(o for o in OBJECTS['deadmines'] if o['guid'] == 26203))])]),
    dm_room('the-cove', "Ironclad Cove", at(DM['Mr. Smite']), -90, -730, 160, (-5, 22), encounter='mr-smite', encounterGuid=DM['Mr. Smite']['guid'], checkpoint=True, checkpointAt=[-62.0, -760.0, 10.0], pickups=crates(FOOD, ['health-large', 'health-small', 'health-small'], (-760, -670)) + crates(CHEST, ['shot-large', 'arrows-large', 'mana-large', 'armor-light', 'health-large'], (-900, -680))),
    dm_room('the-deck', 'The Juggernaut', at(DM['Captain Greenskin']), -70, -810, 110, (22, 60), encounter='captain-greenskin', encounterGuid=DM['Captain Greenskin']['guid'], checkpoint=True, checkpointAt=[-60.0, -780.0, 26.0],
            pickups=[dict(id=i, at=a) for i, a in (('health-large', [-71.5, -806.0, 40.6]), ('mana-large', [-66.5, -810.0, 40.9]), ('armor-light', [-69.5, -811.0, 40.8]))]), # before VanCleef's door
    dict(id='the-galley', name="Cookie's Galley", waypoint=at(DM['Cookie']), stream=True, offRoute=True, encounter='cookie', encounterGuid=DM['Cookie']['guid']),
    dict(id='the-cabin', name="VanCleef's Cabin", waypoint=at(DM['Edwin VanCleef']), stream=True, encounter='edwin-vancleef', encounterGuid=DM['Edwin VanCleef']['guid'], spawns=[dict(guid=c['guid'], closet='out-of-the-shadows') for c in court]),
]
rest = [s for s in SPAWNS['deadmines'] if s['entry'] in CREW and s['guid'] not in USED and s['guid'] not in {c['guid'] for c in court}]
rooms[-2]['spawns'] = [dict(guid=s['guid']) for s in rest]
def step(id, text, key, prev): return beat(id, text, key, at(next(v for k, v in DM.items() if k.lower().replace("'", '').replace('.', '').replace(' ', '-').startswith(key.split('-')[0]) or key == 'mr-smite' and k == 'Mr. Smite')), prev)
level('deadmines', 'The Deadmines', 36, rooms, [
    step('rhahkzor', "Kill Rhahk'Zor", 'rhahkzor', []), step('sneed', "Break Sneed's Shredder", 'sneed', ['rhahkzor']), step('gilnid', 'Kill Gilnid in the foundry', 'gilnid', ['sneed']),
    step('smite', 'Kill Mr. Smite', 'mr-smite', ['gilnid']), step('greenskin', 'Kill Captain Greenskin', 'captain-greenskin', ['smite']), step('vancleef', 'Kill Edwin VanCleef', 'edwin-vancleef', ['greenskin'])],
    {'rhahkzor': 'axe:11816', 'sneed': 'starter-blunderbuss:2100', 'gilnid': 'fire-staff:11809', 'mr-smite': 'crossbow:13040', 'captain-greenskin': 'wand:13004', 'edwin-vancleef': 'frost-staff:943'})

# Stormwind. Where a guard or a citizen stands in the source, the dead stand now.
MEN = [s for s in SPAWNS['stormwind'] if s['entry'] not in (16422, 16423, 6492, 3581) and s['kind'] not in (8,) and s['x'] > -9130 and s['y'] > 380]
DISTRICT = [('valley-of-heroes', 'The Valley of Heroes', -8960, 510, 110, ['trooper', 'trooper', 'ghoul', 'trooper', 'shock']), ('trade-district', 'The Trade District', -8830, 640, 105, ['ghoul', 'trooper', 'shock', 'berserker', 'flame']),
    ('cathedral-square', 'Cathedral Square', -8560, 840, 130, ['spectral', 'ghoul', 'fiend', 'shock', 'spectral']), ('dwarven-district', 'The Dwarven District', -8390, 630, 130, ['trooper', 'berserker', 'flame', 'ghoul', 'spewer']),
    ('old-town', 'Old Town', -8720, 400, 130, ['berserker', 'trooper', 'ghoul', 'spectral', 'flame']), ('mage-quarter', 'The Mage Quarter', -8930, 850, 160, ['spectral', 'shock', 'spectral', 'flame', 'fiend']),
    ('the-park', 'The Park', -8750, 1080, 130, ['ghoul', 'berserker', 'ghoul', 'fiend']), ('the-keep', 'Stormwind Keep', -8450, 360, 110, ['spectral', 'berserker', 'guard', 'shock', 'spectral'])]
DEAD = dict(trooper=16438, ghoul=16244, shock=16299, berserker=16141, flame=16383, spectral=16298, fiend=8555, spewer=16025, guard=16573)
extra, guid, sw = [], 9100000, []
def stand(entry, x, y, z, facing, wander=0):
    global guid; guid += 1
    extra.append(dict(guid=guid, entry=entry, name=CREATURES[entry]['name'], model=displays(entry)[guid % len(displays(entry))], equipment_id=CREATURES[entry].get('equipment_id') or 0, x=round(x, 2), y=round(y, 2), z=round(z, 2), facing=round(facing, 3), movement_type=1 if wander else 0, wander_distance=wander, speed_walk=1.0, spells=[]))
    return guid
left = list(MEN)
for id, name, x, y, r, mix in DISTRICT:
    here = sorted((s for s in left if math.dist((s['x'], s['y']), (x, y)) <= r), key=lambda s: s['guid']); left = [s for s in left if s not in here]
    ids, spots = [], []
    for s in here:
        if any(math.dist(at(s), t) < 5 for t in spots): continue
        spots.append(at(s)); ids.append(stand(DEAD[mix[len(ids) % len(mix)]], s['x'], s['y'], s['z'], s['facing'], 6 if s['z'] < 125 else 0))
        # One more beside every other post: a street, not a picket.
        if len(spots) % 2 == 0: ids.append(stand(DEAD[mix[(len(ids) + 1) % len(mix)]], s['x'] + 2.2 * math.cos(s['facing'] + 1.6), s['y'] + 2.2 * math.sin(s['facing'] + 1.6), s['z'], s['facing'], 5))
    sw.append(dict(id=id, name=name, waypoint=[x, y, 100.0], stream=True, spawns=[dict(guid=g) for g in ids], pickups=[]))
R = {r['id']: r for r in sw}
def lord(entry, key, x, y, z, facing, room):
    g = stand(entry, x, y, z, facing); R[room].update(encounter=key, encounterGuid=g, waypoint=[x, y, z]); return [x, y, z]
pallid = lord(16394, 'pallid-horror', -8818.0, 632.0, 94.2, 3.8, 'trade-district'); patch = lord(16382, 'patchwork-terror', -8560.0, 828.0, 106.6, 3.8, 'cathedral-square')
lumber = lord(14697, 'lumbering-horror', -8385.0, 636.0, 95.0, 3.8, 'dwarven-district'); shadow = lord(16143, 'shadow-of-doom', -8447.0, 338.0, 121.8, 5.4, 'the-keep')
bolvar = near('stormwind', 'Highlord Bolvar Fordragon')
R['the-keep']['spawns'] += [dict(guid=stand(e, bolvar['x'] + dx, bolvar['y'] + dy, 122.0, 5.4), closet='the-court-of-the-dead') for e, dx, dy in ((16298, -14, 8), (16298, -4, 18), (16141, -18, 2), (16141, 2, 14))]
R['valley-of-heroes'].update(waypoint=START['stormwind'], checkpoint=True)
for i, o in enumerate(sorted((o for o in OBJECTS['stormwind'] if o['name'] in FOOD), key=lambda o: o['guid'])):
    d = min(DISTRICT, key=lambda d: math.dist((o['x'], o['y']), d[2:4])); ps = R[d[0]]['pickups']
    if math.dist((o['x'], o['y']), d[2:4]) < d[4] * 1.2 and not any(math.dist(at(o), p['at']) < 22 for p in ps): ps.append(dict(id=['health-small', 'mana-small', 'health-large', 'shot-large', 'armor-bonus', 'arrows-small', 'health-small', 'armor-light'][i % 8], at=[round(o['x'], 2), round(o['y'], 2), round(o['z'] + .3, 2)]))
# The last road: something to stand on before the Shadow of Doom, and a place to come back to.
R['the-keep'].update(checkpoint=True, checkpointAt=[-8539.0, 478.0, 102.0]); R['the-keep']['pickups'] += [dict(id=i, at=a) for i, a in (('health-large', [-8541.0, 484.0, 102.0]), ('armor-light', [-8536.0, 474.0, 103.0]), ('mana-large', [-8533.0, 466.0, 104.0]))]
R['cathedral-square']['pickups'] += [dict(id=i, at=a) for i, a in (('health-large', [-8611.0, 772.0, 97.0]), ('armor-light', [-8607.0, 776.0, 97.0]), ('arrows-large', [-8614.0, 768.0, 97.0]))] # at the foot of the cathedral's stairs
order = ['valley-of-heroes', 'trade-district', 'cathedral-square', 'dwarven-district', 'old-town', 'mage-quarter', 'the-park', 'the-keep']
R['the-park']['offRoute'] = True
write('data/campaign/stormwind-spawns.json', extra, compact=True)
level('stormwind', 'Stormwind', 0, [R[k] for k in order], [
    beat('trade', 'Kill the Pallid Horror in the Trade District', 'pallid-horror', pallid), beat('cathedral', 'Kill the Patchwork Terror in Cathedral Square', 'patchwork-terror', patch, ['trade']), beat('dwarven', 'Kill the Lumbering Horror in the Dwarven District', 'lumbering-horror', lumber, ['trade']),
    kill('mage-quarter', 'Take back the Mage Quarter', sorted(DEAD.values()), 24, [-8930.0, 850.0, 100.0], ['trade'], 165), kill('old-town', 'Take back Old Town', sorted(DEAD.values()), 20, [-8720.0, 400.0, 100.0], ['trade'], 150),
    beat('keep', 'Kill the Shadow of Doom in Stormwind Keep', 'shadow-of-doom', shadow, ['cathedral', 'dwarven', 'mage-quarter', 'old-town'])], {'patchwork-terror': 'axe:11920'})

# ── files the compiler reads ──────────────────────────────────────────────────────────────────────────────────────────
write('data/game/roster-alliance.json', dict(schemaVersion=1, _law='DEC-108, ENEMY-01: the Alliance chapters. Written by tools/author-campaign.py from data/vmangos/{elwynn,westfall,deadmines,stormwind}.', rows=ROWS))
for old in (ROOT / 'data/encounters/campaign').glob('*.json'): old.unlink()
for k, v in BOSSES.items(): write(f'data/encounters/campaign/{k}.json', v)
actors = [r['entry'] for r in ROWS] + [b['primaryEntry'] for b in BOSSES.values()]
CAST = [68, 1976, 1756, 1748, 1747, 466, 11101, 7295] # guards, royal guards, Bolvar, Marcus Jonathan: the films
faces = sorted({d for e in actors for d in displays(e)} | {s['model'] for z in ZONES for s in SPAWNS[z] if s['entry'] in set(actors)} | {d for e in CAST if e in CREATURES for d in displays(e)})
c = read('data/build/creatures.json'); c['displayIds'] = sorted(set(c['displayIds']) | set(faces)); write('data/build/creatures.json', c)
spells = {a['spellId'] for r in ROWS for a in (r['attack'], r.get('secondaryAttack')) if a and a['spellId']} | {p['attack']['spellId'] for b in BOSSES.values() for p in b['patterns']} | {b['melee']['spellId'] for b in BOSSES.values() if b['melee']['spellId']}
s = read('data/build/spells.json'); s['spellIds'] = sorted(set(s['spellIds']) | spells); write('data/build/spells.json', s)
# Hands: the source's own equipment sets for these creatures.
items, sets = {}, {}
for z in ZONES:
    for i in read(f'data/vmangos/{z}/items.json'): items[i['entry']] = i
    for e in read(f'data/vmangos/{z}/equipment.json'): sets[e['entry']] = e
gear = read('data/build/gear.json'); known = {i['id'] for i in gear['items']}
def bind(e):
    out = []
    for i, slot in enumerate(('MainHand', 'OffHand', 'Ranged'), 1):
        item = items.get(e[f'item{i}'])
        if not item: continue
        inv, sub = item['inventory_type'], item['subclass']
        kind = 'Shield' if inv == 14 else 'Staff' if sub == 10 else 'Bow' if sub == 2 else 'Gun' if sub == 3 else 'Crossbow' if sub == 18 else 'TwoHanded' if inv == 17 else 'OneHand'
        key = f"npc-{item['entry']}"
        if key not in known: gear['items'].append(dict(id=key, displayName=item['name'], slot=slot, visual=dict(displayId=item['display_id'], sourceEra='vanilla', weaponClass=kind, inventoryType=inv))); known.add(key)
        out.append(dict(item=item['entry'], name=item['name'], assetId='models/vanilla/item/' + key, slot=slot, socket=0 if inv == 14 else 2 if slot == 'OffHand' or kind == 'Bow' else 1, weaponClass=kind, inventoryType=inv, sheath=item['sheath']))
    return out
wanted = {CREATURES[e].get('equipment_id') or 0 for e in actors + [c for c in CAST if c in CREATURES]} | {s['equipment_id'] or 0 for z in ZONES for s in SPAWNS[z] if s['entry'] in set(actors)}
write('data/game/equipment-alliance.json', dict(schemaVersion=1, source='data/vmangos/<zone>/equipment.json + items.json', equipment={str(k): bind(sets[k]) for k in sorted(wanted) if k in sets}, creatures={str(e): CREATURES[e].get('equipment_id') or 0 for e in sorted(set(actors))}, overrides={}))
write('data/build/gear.json', gear)
g = read('data/build/gameobjects.json')
for d, why in ((394, 'Deadmines factory, foundry, mast room and iron clad doors'), (400, 'Deadmines heavy doors'), (245, 'Defias Cannon'), (295, 'Door Lever'),
               (6678, 'Necropolis'), (6679, 'Scourge rune circle'), (5832, 'Hanging Scourge victim'), (5835, 'Hanging Scourge victim'), (4451, 'Skeleton lying'), (5732, 'Skeleton lying'), (4092, 'Plaguelands banner'), (4331, 'Plague cauldron')):
    if all((x if isinstance(x, int) else x.get('displayId')) != d for x in g['displays']): g['displays'].append(d if isinstance(g['displays'][0], int) else dict(displayId=d, name=why))
write('data/build/gameobjects.json', g)
p = read('data/game/pickups.json')
if all(x['id'] != 'key-gunpowder' for x in p['pickups']): p['pickups'].append(dict(id='key-gunpowder', kind='Key', keyId='defias-gunpowder', itemEntry=5397, label='Defias Gunpowder')); write('data/game/pickups.json', p)
for r in ROWS:
    alien = {a['spellId'] for a in (r['attack'], r.get('secondaryAttack')) if a and a['spellId']} - own_spells(r['entry'])
    if alien: print('not on its template:', r['name'], alien)
print(f'{len(ROWS)} enemies, {len(BOSSES)} bosses, {len(faces)} models, {len(spells)} spells, {len(extra)} of the dead in Stormwind')
