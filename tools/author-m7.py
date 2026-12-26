"""DEC-055: source ring tables, own summoned creatures and approach route."""
import json,hashlib,copy
from pathlib import Path
root=Path(__file__).resolve().parents[1]
def read(p):return json.loads((root/p).read_text(encoding='utf-8-sig'))
def write(p,d):(root/p).write_text(json.dumps(d,indent=2)+'\n',encoding='utf-8')
cs={c['entry']:c for c in read('data/vmangos/brd/creatures.json')}
roster=read('data/game/roster.json'); mobs=[8925,8926,8927,8928,8933,8932]
for entry in mobs:
 c=cs[entry];spell=c['spell_list']['spells'][0]['spellId']
 row=dict(id='ring-'+str(entry),name=c['name'],entry=entry,displayIds=[c['display_id1']],archetype='Rusher',health=40,speedFactor=1.1,detectionRange=80,painChance=.5,
  attack=dict(archetype='Burst',spellId=spell,clip='AttackUnarmed',tellSeconds=.5,damage=8,range=1.8,arcDegrees=120,cadenceSeconds=1.5),drops=['lowest-small'],intendedWeapon='wand',note='Script-summoned RingMob entry, source summon position; DEC-055.')
 roster['rows']=[r for r in roster['rows'] if r['entry']!=entry]+[row]
write('data/game/roster.json',roster)
def attack(spell,kind='Burst',**kw):return dict(archetype=kind,spellId=spell,clip='AttackUnarmed' if kind=='Burst' else 'SpellCastDirected',tellSeconds=1,damage=16,range=12 if kind=='Burst' else 35,arcDegrees=360,**kw)
def pattern(id,a,t=7):return dict(id=id,attack=a,cadenceSeconds=t,initialDelaySeconds=2)
specs={
 9027:[pattern('whirlwind',attack(15589)),pattern('mortal-strike',attack(15708),8)],
 9028:[pattern('ground-tremor',attack(6524,groundOnly=True),8)],
 9029:[pattern('cleave',attack(15245),7),pattern('acid-spit',attack(14331,'Bolt',projectileSpeed=18),6)],
 9030:[pattern('arcane-bolt',attack(15254,'Bolt',projectileSpeed=18),5),pattern('arcane-explosion',attack(15453),8)],
 9031:[pattern('shadow-bolt',attack(15472,'Bolt',projectileSpeed=18),5),pattern('enveloping-web',attack(15471,'Bolt',projectileSpeed=14),8)],
 9032:[pattern('poison',attack(15475,'Bolt',projectileSpeed=18),5),pattern('web',attack(15474,'Bolt',projectileSpeed=14),8)]}
announcements={9027:(15708,21049),9028:(6524,8269),9029:(14331,7121),9030:(15453,13747),9031:(15471,13787),9032:(15474,3609)}
champions=[]
for entry,patterns in specs.items():
 c=cs[entry];p1=[patterns[0]['id']];p2=[p['id'] for p in patterns]
 phases=[dict(id='p1',patterns=p1,tellSeconds=1),dict(id='p2',healthBelow=.6,patterns=p2,cadenceMultiplier=1.15 if len(patterns)==1 else 1,say='The champion changes tactics',saySpellKit=announcements[entry][0],tellSeconds=1),dict(id='p3',healthBelow=.3,patterns=p2,cadenceMultiplier=1.35,say='The champion presses the attack',saySpellKit=announcements[entry][1],tellSeconds=1)]
 champions.append(dict(schemaVersion=1,key='ring-of-law',name=c['name'],primaryEntry=entry,displayIds=[c['display_id1']],health=3400,speedFactor=.55,detectionRange=100,capsuleRadius=.65,capsuleHeight=2.5,eyeHeight=1.8,
  source=dict(script=c['script_name'] or 'creature_spell_list '+str(c['spell_list_id']),path='data/vmangos/brd/creatures.json; vmangos Blackrock Depths C++ scripts',timers=['Source ability ids retained; FPS cadences and health are measured targets'],note='Phase text describes the action, not invented spoken dialogue; sound is the source kit.'),
  melee=dict(archetype='Burst',spellId=0,clip='AttackUnarmed',tellSeconds=.8,damage=14,range=2.5,arcDegrees=120,cadenceSeconds=2),patterns=patterns,phases=phases,deathDrops=[]))
ring=copy.deepcopy(champions[0]);ring['name']='Ring of Law';ring['champions']=champions;ring['summonEntries']=mobs
ring['source']=dict(script='npc_grimstone',path='vmangos/src/scripts/eastern_kingdoms/burning_steppes/blackrock_depths/blackrock_depths.cpp',timers=['8 mobs: 1,2,1 then 1,2,1; source waits 3/4/12/3/4 seconds; 10 s after all mobs die before boss stage'],scriptSha256=hashlib.sha256((root/'_work/blackrock_depths.cpp').read_bytes()).hexdigest(),note='MAX_MOB_AMOUNT=8; exact six RingMob and six RingBoss entries; DEC-055.')
write('data/encounters/ring-of-law.json',ring)
ep=read('data/episodes/ep1.json');ep['rooms']=[r for r in ep['rooms'] if not r['id'].startswith('ring-')]
def supplies(at):return [dict(id=kind,at=[at[0]+i,at[1]+j,at[2]]) for i,kind in enumerate(['health-large','shot-large','arrows-large','mana-large']) for j in range(3)]
ep['rooms'] += [dict(id='ring-return',name='Return up the cavern',waypoint=[550,-252,-71],spawns=[],pickups=supplies([552,-250,-70])),dict(id='ring-stairs',name='Stairs to the Ring of Law',waypoint=[535,-216,-58],spawns=[dict(guid=90702)],pickups=supplies([531,-226,-61])),dict(id='ring-approach',name='Ring entrance',waypoint=[550,-203.7,-53],spawns=[],pickups=supplies([549,-203,-53]))]
ep['rooms'].append(dict(id='ring-arena',name='Ring of Law',waypoint=[596.285156,-188.698944,-54.132176],checkpoint=True,encounter='ring-of-law',spawns=[],
 doors=[dict(guid=15309,opens='encounter',encounter='ring-of-law',startsOpen=True),dict(guid=18280,opens='switch',switch='ring-exit'),dict(guid=15332,opens='switch',switch='ring-exit'),dict(guid=15295,opens='switch',switch='ring-exit')],
 switches=[dict(id='ring-exit',sourceGuid=15351,at=[582,-148,-52.9],facing=3.14)],pickups=supplies([588,-186,-54.1]),note='DEC-055: entrance gate 04 closes; gate 01 summons mobs; gate 02 admits champion; gate 03 exits after E. All are their own source placements.'))
write('data/episodes/ep1.json',ep)
displays=read('data/build/creatures.json');displays['displayIds']=sorted(set(displays['displayIds']+[cs[e]['display_id1'] for e in mobs+[10096]]));write('data/build/creatures.json',displays)
spells=read('data/build/spells.json');ids=set(spells['spellIds'])
for c in champions:
 ids.update(p['attack']['spellId'] for p in c['patterns']);ids.update(p['saySpellKit'] for p in c['phases'] if 'saySpellKit' in p)
ids.update(r['attack']['spellId'] for r in roster['rows']);spells['spellIds']=sorted(ids);write('data/build/spells.json',spells)
