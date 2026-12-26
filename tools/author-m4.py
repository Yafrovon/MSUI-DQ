"""ENC-04/05/07, DEC-048: reproducible Episode 1 interaction authoring."""
import json
from pathlib import Path

root = Path(__file__).resolve().parents[1]
p = root / 'data/episodes/ep1.json'
ep = json.loads(p.read_text(encoding='utf-8-sig'))
rooms = {r['id']: r for r in ep['rooms']}
rooms['detention-guardpost']['switches'] = [dict(id='supply-portrait', sourceGuid=43130, at=[410,-64,-63.8], facing=1.31)]
rooms['detention-guardpost']['doors'] = [dict(guid=15380, opens='switch', switch='supply-portrait', name='Supply Room Door')]
rooms['entrance-hall']['switches'] = [dict(id='entrance-lock', sourceGuid=15351, at=[491,12,-70.25], facing=3.14159)]
rooms['entrance-hall']['doors'] = [dict(guid=15617, opens='switch', switch='entrance-lock', name='Shadowforge Gate')]
rooms['detention-cells']['secret'] = True
rooms['detention-cells']['pickups'] = [dict(id='health-mega', at=[367,-130.1,-64.9]), dict(id='mana-large', at=[369,-130.1,-64.9])]
if 'supply-room' not in rooms:
    ep['rooms'].insert(2, dict(id='supply-room', name='Supply Room', waypoint=[398,-57,-63.8], offRoute=True, secret=True, spawns=[], pickups=[dict(id='health-mega', at=[398,-57,-63.8]), dict(id='mana-large', at=[398,-59,-63.8])], note='ENC-05: existing room behind snapshot Supply Room Door 170561 / guid 15380. DEC-048 button is an authored placement of Dark Keeper Portrait. Reachability must be measured.'))
room = next(r for r in ep['rooms'] if r['id'] == 'supply-room')
room['waypoint'] = [397.56,-61,-62.07]
room['pickups'] = [dict(id='health-mega', at=[397.56,-61,-62.07]), dict(id='mana-large', at=[396.5,-61,-62.07])]
p.write_text(json.dumps(ep, indent=2)+'\n', encoding='utf-8')
