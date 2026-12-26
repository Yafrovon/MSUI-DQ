"""DEC-050 / ENEMY-01: derive leg 3 identities from the inspected route probe and snapshot."""
import json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
def read(p): return json.loads((root/p).read_text(encoding='utf-8-sig'))
def write(p,d): (root/p).write_text(json.dumps(d,indent=2)+'\n',encoding='utf-8')
ep=read('data/episodes/ep1.json')
ep['rooms']=[r for r in ep['rooms'] if not r['id'].startswith(('roccor-','cavern-'))]
used={s['guid'] for r in ep['rooms'] for s in r.get('spawns',[])}
probe=read('_work/route-probe/20260908-212608/route.json')
leg=next(l for l in probe['legs'] if l['from']=='gerstahn' and l['to']=='roccor')
new=[s for s in leg['spawnsWithin12yd'] if s['guid'] not in used and s['entry'] not in (9018,9025,9319)]
groups=[('cavern-junction',[501.9,-158.5,-62],240),('cavern-hounds',[521.3,-200.1,-58.8],300),('cavern-fireguard',[552,-250,-70],375),('roccor-approach',[599.2,-267.8,-81.8],410)]
for name,at,end in groups:
    selected=[s for s in new if s['alongYards']<end]
    new=[s for s in new if s not in selected]
    picks=[]
    for i,(kind,count) in enumerate([('shot-large',2),('arrows-large',2),('mana-large',3),('health-large',2)]):
        for k in range(count): picks.append(dict(id=kind,at=[at[0]+(i-1)*1.1,at[1]+k*1.3,at[2]]))
    ep['rooms'].append(dict(id=name,name=name.replace('-',' ').title(),waypoint=at,spawns=[dict(guid=s['guid']) for s in selected],pickups=picks,note='DEC-050: own spawns from gerstahn→roccor route probe, no replacements. Finite-ammo planning supplies; measure each weapon clear.'))
ep['rooms'].append(dict(id='roccor-arena',name='Lord Roccor',waypoint=[615.522,-267.397,-83.59],checkpoint=True,encounter='roccor',spawns=[],doors=[dict(guid=0,display=3751,name='Roccor cavern gate',at=[608.8,-267.6,-83.2],facing=1.57,opens='encounter',encounter='roccor',startsOpen=True)],pickups=[dict(id='mana-large',at=[618,-264,-83.5]),dict(id='arrows-large',at=[619,-271,-83.5]),dict(id='shot-large',at=[618,-268,-83.5])],note='DEC-038 real portcullis authored at the approach; physical enclosure/reachability remain fixture gates.'))
write('data/episodes/ep1.json',ep)
e=dict(schemaVersion=1,key='roccor',name='Lord Roccor',primaryEntry=9025,displayIds=[5781],health=2400,speedFactor=.42,detectionRange=6,capsuleRadius=.9,capsuleHeight=3,eyeHeight=2.2,patrolGuid=47899,
 source=dict(script='EventAI 902503 + creature_spell_list 90250',path='data/vmangos/brd/scripts.json + creatures.json + movement.json',timers=['Ground Tremor 6524: event type 9, range 0–15 yd, repeat 9000–14000 ms; event_param1/2 are range, not an initial timer','Flame Shock 13729: initial 5–8 s, repeat 13–18 s','Earth Shock 13728: initial 7–11 s, repeat 9–14 s'],note='Snapshot inspected 2026-09-08. 48-point patrol by guid 47899. No source voice yell. FPS numbers are targets, not source damage.'),
 melee=dict(archetype='Burst',spellId=0,clip='AttackUnarmed',tellSeconds=.9,damage=16,range=2.5,arcDegrees=120,cadenceSeconds=2),
 patterns=[dict(id='flame-shock',attack=dict(archetype='Rocket',spellId=13729,clip='AttackUnarmed',tellSeconds=.8,damage=14,range=35,projectileSpeed=14,splashRadius=2.5,splashDamage=8),cadenceSeconds=5,initialDelaySeconds=2),
 dict(id='ground-tremor',attack=dict(archetype='Burst',spellId=6524,clip='AttackUnarmed',tellSeconds=1,damage=20,range=15,arcDegrees=360,groundOnly=True),cadenceSeconds=9,initialDelaySeconds=2),
 dict(id='earth-shock',attack=dict(archetype='Bolt',spellId=13728,clip='AttackUnarmed',tellSeconds=.8,damage=14,range=35,projectileSpeed=18),cadenceSeconds=6,initialDelaySeconds=3,fanCount=3,fanDegrees=28)],
 phases=[dict(id='p1',patterns=['flame-shock'],tellSeconds=1),dict(id='p2',healthBelow=.6,patterns=['flame-shock','ground-tremor'],say='Ground Tremor',saySpellKit=6524,tellSeconds=1),dict(id='p3',healthBelow=.3,patterns=['flame-shock','ground-tremor','earth-shock'],say='Earth Shock',saySpellKit=13728,tellSeconds=1)],deathDrops=[],note='DEC-050: phase labels are ability names, never fabricated spoken boss quotes. Actual source cast sounds announce phases. Ground Tremor checks grounded state after its tell.')
write('data/encounters/roccor.json',e)
