#!/usr/bin/env python3
"""Read-only snapshots of campaign zones from the vmangos world database (DEC-106; the DEC-019 route).

Reuses tools/brd-snapshot/export.py: same ssh wrapper, same patch policy, same shaped files. A zone is a map plus an
optional box in WoW space, and creatures without a spawn (summons, event actors) are looked up by exact name. SELECT only.

Usage: python tools/zone-snapshot/export.py --host <world-host> [--zone elwynn] [--reuse-tsv]
Writes data/vmangos/<zone>/*.json and provenance.json. The untouched batch output stays in _work/zone-snapshot.
"""
from __future__ import annotations

import argparse
import datetime as dt
import importlib.util
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
spec = importlib.util.spec_from_file_location("brd_export", HERE.parent / "brd-snapshot" / "export.py")
brd = importlib.util.module_from_spec(spec)
spec.loader.exec_module(brd)

# x is north, y is west. Boxes overlap a little; a chapter's own file decides which spawns stand in it.
ZONES = {
    "elwynn": dict(map=0, box=(-10150, -8580, -1750, 980), actors=("Hogger", "Garrick Padfoot", "Goldtooth", "Princess", "Morgaine the Sly", "Gug Fatcandle",
        "Mother Fang", "Narg the Taskmaster", "Thuros Lightfingers", "Fedfennel", "Gruff Swiftbite", "Grizzled Black Bear")),
    "westfall": dict(map=0, box=(-11500, -9680, 760, 2250), actors=("Benny Blaanco", "Klaven Mortwake", "Foe Reaper 4000", "Sergeant Brashclaw", "Slark",
        "Vultros", "Leprithus", "Brack", "Master Digger", "Marisa du'Paige", "The Defias Traitor", "Defias Messenger", "Brainwashed Noble")),
    "deadmines": dict(map=36, box=None, actors=("Sneed", "Sneed's Shredder", "Remote-Controlled Golem", "Defias Blackguard", "Edwin VanCleef", "Miner Johnson")),
    "stormwind": dict(map=0, box=(-9180, -8250, 230, 1250), actors=(
        # The 1.11 Scourge Invasion sent these against the capitals.
        "Pallid Horror", "Patchwork Terror", "Shadow of Doom", "Flameshocker", "Skeletal Shocktrooper", "Skeletal Trooper", "Ghoul Berserker", "Spectral Soldier",
        "Spectral Spirit", "Spectral Apparition", "Lumbering Horror", "Bone Witch", "Spirit of the Damned", "Necrotic Shard", "Damaged Necrotic Shard",
        "Necropolis", "Cultist Engineer", "Faint Necrotic Crystal", "Cracked Necrotic Crystal",
        # Naxxramas and the Plaguelands, for the bosses and the ranks that serve them.
        "Kel'Thuzad", "Sapphiron", "Gothik the Harvester", "Noth the Plaguebringer", "Anub'Rekhan", "Patchwerk", "Grobbulus", "Gluth", "Thaddius",
        "Highlord Mograine", "Baron Rivendare", "Death Knight", "Death Knight Captain", "Death Knight Cavalier", "Crypt Fiend", "Crypt Guard", "Necro Knight", "Necro Stalker",
        "Stitched Giant", "Stitched Spewer", "Living Monstrosity", "Bile Retcher", "Plague Ghoul", "Unrelenting Trainee", "Unrelenting Rider", "Unrelenting Death Knight",
        "Naxxramas Cultist", "Naxxramas Acolyte", "Carrion Spinner", "Dread Creeper", "Infectious Ghoul", "Doom Touched Warrior", "Deathknight Understudy",
        "Highlord Bolvar Fordragon", "Lady Katrana Prestor", "Stormwind City Guard", "Stormwind City Patroller", "Stormwind Royal Guard", "Field Marshal Afrasiabi",
        "Major Samuelson", "Archbishop Benedictus", "Marcus Jonathan", "General Marcus Jonathan")),
}
# The gunpowder of the Defias cannon, and what the Deadmines bosses are remembered for dropping.
KEEP = {"deadmines": {5397, 1937, 5187, 5191, 5192, 5194, 5196, 5197, 5198, 5200, 5201, 7230}}
SHIP = ("spawns.json", "creatures.json", "creature-spells.json", "movement.json", "objects.json", "teleports.json", "scripts.json", "texts.json", "items.json")


class ZoneExporter(brd.Exporter):
    """The BRD plan with the map filter replaced by a map and a box, and without the BRD weapon catalogue."""

    def __init__(self, host, reuse, zone):
        self.zone = zone
        self.spec = ZONES[zone]
        brd.RAW_TSV = REPO / "_work" / "zone-snapshot" / zone
        brd.MAP = self.spec["map"]
        brd.SCRIPTED_ACTORS = self.spec["actors"]
        brd.WEAPON_LEVELS = (1000, 1001)
        super().__init__(host, reuse)

    def fetch(self, name, template, ids=None, id_name="ids"):
        box = self.spec["box"]
        if box and name in ("creature", "gameobject"):
            x0, x1, y0, y1 = box
            template = template.replace(" ORDER BY", f" AND position_x BETWEEN {x0} AND {x1} AND position_y BETWEEN {y0} AND {y1} ORDER BY")
        if name in ("script_texts", "areatrigger_scripts", "scripted_event_id"):
            template = template.split(" WHERE ")[0].split(" ORDER ")[0] + " WHERE 1=0" if name == "script_texts" else template.split(" ORDER ")[0] + " LIMIT 0"
        return super().fetch(name, template, ids, id_name)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--host")
    ap.add_argument("--zone", action="append", choices=sorted(ZONES))
    ap.add_argument("--patch", type=int, default=10)
    ap.add_argument("--reuse-tsv", action="store_true")
    args = ap.parse_args()
    if not args.host and not args.reuse_tsv:
        ap.error("--host is required unless --reuse-tsv is given")
    for zone in args.zone or ZONES:
        ex = ZoneExporter(args.host or "", args.reuse_tsv, zone)
        probe = ex.run()
        # Children of a box keep only what belongs to it: movement by entry is shared, movement by guid is not.
        shaped = brd.shape(ex.raw, args.patch)
        out = REPO / "data" / "vmangos" / zone
        out.mkdir(parents=True, exist_ok=True)
        used = {i for row in ex.raw["creature_equip_template"] for i in (row.get("item1"), row.get("item2"), row.get("item3")) if i}
        used |= KEEP.get(zone, set())
        shaped["items.json"] = [i for i in shaped["items.json"] if i["entry"] in used]  # what they carry; loot is not a rule here
        shaped["equipment.json"] = ex.raw["creature_equip_template"]
        files = {}
        for name in SHIP + ("equipment.json",):
            path = out / name
            rows = shaped[name]
            if isinstance(rows, list):
                text = "[\n" + ",\n".join(json.dumps(r, ensure_ascii=False, separators=(",", ":")) for r in rows) + "\n]\n"
            else:
                text = json.dumps(rows, ensure_ascii=False, separators=(",", ":")) + "\n"
            path.write_text(text, encoding="utf-8", newline="\n")
            files[name] = {"rows": len(rows), "sha256": brd.sha256_file(path)}
        (out / "provenance.json").write_text(json.dumps({
            "source": "vMaNGOS world database, read-only SELECT only (DEC-019, DEC-106)",
            "route": "ssh (world host), tools/brd-snapshot/remote-mysql.sh -> mysql -B on the box; connection string from mangosd.conf WorldDatabase.Info",
            "database": probe["db"], "server_version": probe["version"], "map": ex.spec["map"], "box_wow_x0_x1_y0_y1": ex.spec["box"], "actors_by_name": ex.spec["actors"],
            "patch_policy": "highest patch <= %d per entry; spawn rows kept when patch_min <= %d <= patch_max" % (args.patch, args.patch),
            "exported_utc": dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds"), "queries": ex.prov, "files": files}, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
        print(zone, {k: v["rows"] for k, v in files.items()})
    return 0


if __name__ == "__main__":
    sys.exit(main())
