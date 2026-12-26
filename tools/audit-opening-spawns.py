"""DEC-071: opening population completeness against the read-only snapshot, including entire packs."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
def read(path):
    return json.loads((ROOT / path).read_text(encoding='utf-8-sig'))

def required_spawns():
    coverage = read('data/episodes/ep1-opening-coverage.json')
    source = {p['guid']: p for p in read('data/vmangos/brd/spawns.json')}
    motion = read('data/vmangos/brd/movement.json')
    b = coverage['wowBounds']
    def inside(x, y, z):
        return b['minX'] <= x <= b['maxX'] and b['minY'] <= y <= b['maxY'] and b['minZ'] <= z <= b['maxZ']
    def hostile(guid):
        return guid in source and source[guid]['faction'] in coverage['hostileFactions']
    required = {g for g, p in source.items() if hostile(g) and inside(p['x'], p['y'], p['z'])}
    for guid, path in motion['by_guid'].items():
        if hostile(int(guid)) and any(inside(p['position_x'], p['position_y'], p['position_z']) for p in path):
            required.add(int(guid))
    before = -1
    while before != len(required):
        before = len(required)
        for group in motion['groups']:
            members = {group['leader_guid'], group['member_guid']}
            if members & required:
                required.update(g for g in members if hostile(g))
    return coverage, source, required

if __name__ == '__main__':
    coverage, source, required = required_spawns()
    episode = read('data/episodes/ep1.json')
    staged = [p['guid'] for r in episode['rooms'] for p in r['spawns']] + coverage['bossGuids']
    roster = {r['entry'] for r in read('data/game/roster.json')['rows']}
    missing = sorted(required - set(staged))
    duplicate = sorted(g for g in required if staged.count(g) > 1)
    unknown = sorted(g for g in required if g not in coverage['bossGuids'] and source[g]['entry'] not in roster)
    receipt = dict(passed=not (missing or duplicate or unknown), snapshotUtc=read('data/vmangos/brd/provenance.json')['exported_utc'],
                   required=len(required), staged=len(required & set(staged)), missing=missing, duplicate=duplicate,
                   withoutRoster=unknown, guids=sorted(required), inputSource='read-only source/data audit; no gameplay input')
    output = ROOT / '_work/spawn-audit/opening-coverage.json'
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(receipt, indent=2) + '\n')
    print(json.dumps({k: v for k, v in receipt.items() if k != 'guids'}))
    raise SystemExit(0 if receipt['passed'] else 1)
