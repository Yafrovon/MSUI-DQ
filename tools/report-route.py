"""DEC-075: summarize measured route pressure; never infer player acceptance."""
import argparse,json,statistics
from pathlib import Path
ap=argparse.ArgumentParser();ap.add_argument("run",type=Path);args=ap.parse_args();root=args.run
rows=[]
for line in (root/"combat.jsonl").read_text(encoding="utf-8").splitlines():
 try: rows.append(json.loads(line))
 except json.JSONDecodeError: pass
samples=[r for r in rows if r["kind"]=="sample"]
rooms=json.loads((root/"rooms-progress.json").read_text(encoding="utf-8")) if (root/"rooms-progress.json").exists() else []
def pct(a,p):
 a=sorted(a);return round(a[min(len(a)-1,int(len(a)*p))],2) if a else None
result=[]
for room in dict.fromkeys(r["room"] for r in samples):
 s=[r for r in samples if r["room"]==room];a=s[0];b=s[-1];seconds=b["t"]-a["t"]
 damage=b["damage"]-a["damage"]
 result.append(dict(room=room,observedSeconds=round(seconds,1),damage=damage,damagePerMinute=round(damage*60/max(seconds,1),1),minimumHealth=min(x["health"] for x in s),lowHealthFraction=round(sum(x["health"]<=25 for x in s)/len(s),3),peakAwake=max(x["awake"] for x in s),peakVisible=max(x["visible"] for x in s),peakSimultaneousTells=max(x["tells"] for x in s),shots=b["shots"]-a["shots"],kills=b["kills"]-a["kills"],deaths=b["deaths"]-a["deaths"]))
fires={}
for row in rows:
 if row["kind"]!="fire":continue
 key=row["enemy"]+"/"+str(row["spell"])+"/"+row["shot"]
 fires.setdefault(key,[]).append(row["t"])
patterns={k:dict(count=len(v),medianGap=round(statistics.median([b-a for a,b in zip(v,v[1:])]),2) if len(v)>1 else None) for k,v in fires.items()}
summary=dict(status="complete receipt" if (root/"route.json").exists() else "in progress; not a clear",latest=samples[-1] if samples else None,rooms=result,patterns=patterns,completedRooms=rooms)
(root/"combat-summary.json").write_text(json.dumps(summary,indent=2)+"\n",encoding="utf-8")
print(json.dumps(dict(status=summary["status"],latest=summary["latest"],rooms=result),indent=2))
