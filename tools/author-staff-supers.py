"""DEC-049: retain the five-weapon pool, replace each staff's RMB mode."""
import json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
p=root/'data/game/weapons.json'; d=json.loads(p.read_text(encoding='utf-8-sig'))
for w in d['weapons']:
    if w['id']=='fire-staff':
        w['modes'][1]=dict(slot='Secondary',archetype='Rocket',kitSpellId=13748,accent='arcane-orb',refirePerSecond=.5,ammoCost=25,damage=300,projectileSpeed=12,splashRadius=8,splashDamage=240,selfDamageFraction=.5)
        w['rewards']='Fireball for corridors; slow white Arcane Orb super for grouped enemies. Keep distance from the large explosion.'
    if w['id']=='frost-staff':
        w['modes'][1]=dict(slot='Secondary',archetype='Beam',kitSpellId=403,accent='lightning',refirePerSecond=10,ammoCost=25,damage=180)
        w['rewards']='Frostbolt controls approaching enemies; hold RMB lightning for high single-target damage at 25 Mana/s; track while strafing.'
p.write_text(json.dumps(d,indent=2)+'\n',encoding='utf-8')
for file,key in [('data/build/spells.json','spellIds'),('data/build/ui.json','iconSpells')]:
    p=root/file;d=json.loads(p.read_text(encoding='utf-8-sig')); d[key]=sorted(set(d[key]+[403,13748]));p.write_text(json.dumps(d,indent=2)+'\n',encoding='utf-8')
