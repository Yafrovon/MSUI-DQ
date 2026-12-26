"""ENC-07/LEVEL-02: reproducible conservative planning columns, never a claimed play clear.
DEC-066: report shortfalls; never create pickups to fund every weapon at 50% accuracy.
"""
import json, math
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
def read(path): return json.loads((ROOT/path).read_text(encoding='utf-8-sig'))

episode=read('data/episodes/ep1.json');table=read('data/game/weapons.json')
roster={r['entry']:r for r in read('data/game/roster.json')['rows']}
entries={s['guid']:s['entry'] for s in read('data/vmangos/brd/spawns.json')}
pickups={p['id']:p for p in read('data/game/pickups.json')['pickups']}
bosses=0;report=[]
for room in episode['rooms']:
    rows=[roster[entries[s['guid']]] for s in room['spawns']]
    hp=[r['health'] for r in rows]
    if room.get('encounter'):
        encounter=read('data/encounters/'+room['encounter']+'.json')
        hp.append(max([encounter['health']]+[c['health'] for c in encounter.get('champions',[])]))
        if room['encounter']=='ring-of-law': hp += [max(roster[e]['health'] for e in encounter['summonEntries'])]*8
    def budget(weapon):
        mode=weapon['modes'][0];ammo=weapon['ammo']
        damage=mode['damage']*(mode.get('pelletCount',1) if mode['archetype']=='Pellets' else 1)
        cost=sum(math.ceil(h/max(1,damage))*2*mode['ammoCost'] for h in hp)
        def amount(id):
            p=pickups.get(id,{})
            return table['ammo'][ammo][p['size']] if p.get('kind')=='Ammo' and p.get('ammo')==ammo else 0
        floor=sum(amount(p['id']) for p in room['pickups'] if not p.get('secret'))
        drops=sum(amount(id) for r in rows for id in r['drops'])
        return dict(cost=cost,floor=floor,drops=drops,covered=floor+drops>=cost,shortfall=max(0,cost-floor-drops))
    available=table['weapons'] if bosses else [w for w in table['weapons'] if w['id'] in {s['weaponId'] for s in table['startingLoadout']}]
    room['ammoBudget']={w['id']:budget(w) for w in table['weapons']}
    room['ammoBudgetBasis']='Direct primary hits at 50% accuracy, each creature rounded separately, including closets and boss; Ring uses the largest champion and wave HP. No splash, infighting or lowest-small drops credited. Planning only; no carry-in credited. Shortfalls intentionally require conserved reserves, another held weapon, or the unlimited starter gun. Available weapons before boss 1: infinite LMB starter shotgun with six paid piercing RMB blasts. Initial12Shot (six RMB blasts) carry-in is not credited in these per-room planning columns.'
    for w in available:
        b=budget(w);report.append(dict(room=room['id'],weapon=w['id'],**b))
    if room.get('encounter'):bosses+=1
(ROOT/'data/episodes/ep1.json').write_text(json.dumps(episode,indent=2)+'\n',encoding='utf-8')
out=ROOT/'_work/ammo-budget.json';out.parent.mkdir(exist_ok=True)
out.write_text(json.dumps(dict(basis='DEC-066 planning, not a gameplay clear; finite-only shortfalls are intentional, use reserves or starter gun fallback',finiteOnlyCovered=all(b['covered'] for b in report),rows=report),indent=2)+'\n')
print(f'{len(report)} available-weapon room budgets; {sum(not b["covered"] for b in report)} deficits; {out}')
