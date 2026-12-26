"""DEC-054: Grebmar's own snapshot hounds, template spells and real gate displays."""
import json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
def read(p): return json.loads((root/p).read_text(encoding='utf-8-sig'))
def write(p,d): (root/p).write_text(json.dumps(d,indent=2)+'\n',encoding='utf-8')
ep=read('data/episodes/ep1.json')
ep['rooms']=[r for r in ep['rooms'] if not r['id'].startswith(('kennels-','grebmar-'))]
def supplies(at):
    return [dict(id=kind,at=[at[0]+i*1.2,at[1]+j*1.2,at[2]]) for i,kind in enumerate(['health-large','shot-large','arrows-large','mana-large']) for j in range(3)]
ep['rooms'].append(dict(id='kennels-trail',name='Hounds above the cavern',waypoint=[620,-244,-82],spawns=[dict(guid=g) for g in [90860,90867,90868]],pickups=supplies([619,-244,-82])))
ep['rooms'].append(dict(id='kennels-mouth',name='The kennels mouth',waypoint=[614,-215,-83.7],spawns=[],pickups=supplies([614,-217,-83.7])))
def gate(name,at,facing,**kw): return dict(guid=0,display=3751,scale=2.1,name=name,at=at,facing=facing,**kw)
ep['rooms'].append(dict(id='grebmar-arena',name='Houndmaster Grebmar and the kennels',waypoint=[607.671,-174.768,-84.4864],checkpoint=True,encounter='grebmar',
    spawns=[dict(guid=g,closet='grebmar-hounds-1') for g in [46269,46270,46271,46272]]+[dict(guid=g,closet='grebmar-hounds-2') for g in [46273,46281,46297,46298]],
    doors=[gate('Grebmar approach gate',[614,-214,-84],0,opens='encounter',encounter='grebmar',startsOpen=True),
           gate('East kennel gate',[615,-190,-84.5],1.57,closet='grebmar-hounds-1'),
           gate('West kennel gate',[604,-181,-84.5],1.57,closet='grebmar-hounds-2')],pickups=supplies([608,-179,-84.4]),
    note='DEC-054: all eight source hounds retain their positions and identities. Gate coverage is an application fixture requirement.'))
write('data/episodes/ep1.json',ep)
e=dict(schemaVersion=1,key='grebmar',name='Houndmaster Grebmar',primaryEntry=9319,displayIds=[9212],health=2800,speedFactor=.62,detectionRange=18,capsuleRadius=.5,capsuleHeight=1.8,eyeHeight=1.4,
 source=dict(script='EventAI 931901 + creature_template 9319',path='data/vmangos/brd/scripts.json + creatures.json',timers=['EventAI health 0–15%: flee once','Template spells 21049 Bloodlust, 13730 Demoralizing Shout, 15615 Pummel'],note='The attached list 89130 is named Twilight Emissary; use the three spells on Grebmar himself. The eight kennel hounds are snapshot guids, not duplicates.'),
 melee=dict(archetype='Burst',spellId=15615,clip='Attack1H',tellSeconds=.8,damage=16,range=2.2,arcDegrees=120,cadenceSeconds=2),
 patterns=[dict(id='pummel',attack=dict(archetype='Burst',spellId=15615,clip='Attack1H',tellSeconds=1,damage=22,range=4,arcDegrees=120,playerEffect='Push',pushSpeed=9),cadenceSeconds=6,initialDelaySeconds=3),
           dict(id='shout',attack=dict(archetype='Burst',spellId=13730,clip='SpellCastOmni',tellSeconds=1,damage=10,range=12,arcDegrees=360),cadenceSeconds=10,initialDelaySeconds=2)],
 phases=[dict(id='p1',patterns=['pummel'],releasesCloset='grebmar-hounds-1',tellSeconds=1),
         dict(id='p2',healthBelow=.6,patterns=['pummel','shout'],releasesCloset='grebmar-hounds-2',say='Demoralizing Shout',saySpellKit=13730,tellSeconds=1),
         dict(id='p3',healthBelow=.3,patterns=['pummel','shout'],cadenceMultiplier=1.4,say='Bloodlust',saySpellKit=21049,tellSeconds=1)],deathDrops=[])
write('data/encounters/grebmar.json',e)
