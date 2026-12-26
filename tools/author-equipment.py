"""DEC-059: NPC hands from the exported source equipment; explicit owner staff override.
Definitions only. The item compiler reads geometry/textures from the player's MPQs.
"""
import json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def read(p):return json.loads((ROOT/p).read_text(encoding='utf-8-sig'))
def write(p,v):(ROOT/p).write_text(json.dumps(v,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
items={i['entry']:i for i in read('data/vmangos/brd/items.json')}
gear=read('data/build/gear.json');known={i['id'] for i in gear['items']}
templates=read('data/vmangos/brd/creatures.json');equips={r['entry']:r for r in read('data/vmangos/brd/raw/creature_equip_template.json')}
def bindings(row):
 result=[]
 for i,slot in enumerate(['MainHand','OffHand','Ranged'],1):
  id=row['item'+str(i)]
  if id<=0:continue
  item=items[id];inv=item['inventory_type'];sub=item['subclass']
  kind='Shield' if inv==14 else 'Staff' if sub==10 else 'Bow' if sub==2 else 'Gun' if sub==3 else 'Crossbow' if sub==18 else 'TwoHanded' if inv==17 else 'OneHand'
  key='npc-'+str(id)
  if key not in known:
   gear['items'].append(dict(id=key,displayName=item['name'],slot=slot,visual=dict(displayId=item['display_id'],sourceEra='vanilla',weaponClass=kind,inventoryType=inv)));known.add(key)
  result.append(dict(item=id,name=item['name'],assetId='models/vanilla/item/'+key,slot=slot,socket=0 if inv==14 else 2 if slot=='OffHand' or kind=='Bow' else 1,weaponClass=kind,inventoryType=inv,sheath=item['sheath']))
 return result
mapping={str(k):bindings(v) for k,v in equips.items()}
# Owner requested a staff on Gerstahn; keep the original record intact.
override=bindings(dict(item1=11932,item2=0,item3=0))
write('data/game/equipment.json',dict(schemaVersion=1,source='data/vmangos/brd/raw/creature_equip_template.json + items.json',equipment=mapping,creatures={str(c['entry']):c['equipment_id'] for c in templates},overrides={'9018':override},note='DEC-059: Gerstahn alone uses the owner-requested Guiding Stave of Wisdom 11932 instead of source dagger 10617. Cosmetic equipment never changes seeded player drops.'))
write('data/build/gear.json',gear)
print(f'{len(mapping)} source equipment sets, {len(gear["items"])} total item models')
