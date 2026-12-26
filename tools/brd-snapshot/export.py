#!/usr/bin/env python3
"""Blackrock Depths (map 230) read-only snapshot of the vmangos world database.

Route (DEC-019): ssh to the box, run `remote-mysql.sh` there, which reads the
world-database connection string from mangosd.conf and executes the SQL given on
stdin with `mysql -B` (tab-separated, header row). SELECT only. Nothing is written
on the box; no secret is printed or passed in argv.

The export runs in phases: the map-230 rows are fetched first, then every dependent
table is queried with an explicit literal id list computed locally. Nested
`IN (SELECT ...)` subqueries were measured at minutes on MariaDB 10.11 for these
tables; literal lists are index lookups and finish in seconds.

Outputs (see data/vmangos/brd/README.md for the contract):
  _work/brd-snapshot/raw/<query>.tsv      the untouched batch output (ignored by git)
  data/vmangos/brd/raw/<table>.json       the same rows as typed JSON records
  data/vmangos/brd/<shaped>.json          spawns, creatures, creature-spells, movement,
                                          objects, creature-loot, items, teleports, scripts
  data/vmangos/brd/provenance.json        route, queries, row counts, sha256 per file

Usage: python tools/brd-snapshot/export.py --host <world-host> [--patch 10]
"""
from __future__ import annotations

import argparse
import datetime as dt
import hashlib
import json
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
RAW_TSV = REPO / "_work" / "brd-snapshot" / "raw"
OUT = REPO / "data" / "vmangos" / "brd"
OUT_RAW = OUT / "raw"

MAP = 230
WEAPON_SUBCLASSES = (2, 3, 10, 18, 19)  # bow, gun, staff, crossbow, wand
WEAPON_LEVELS = (45, 58)

SCRIPTED_ACTORS = (
    "Dredge Worm", "Deep Stinger", "Dark Screecher", "Burrowing Thundersnout", "Cave Creeper", "Borer Beetle",
    "High Justice Grimstone", "Anub'shiah", "Eviscerator", "Gorosh the Dervish", "Grizzle", "Hedrum the Creeper",
    "Ok'thor the Breaker", "Theldren", "Lefty", "Malgen Longspear", "Gnashjaw", "Korv", "Rezznik", "Rotfang",
    "Snokh Blackspine", "Va'jashni", "Volida",
)

# Pickup identities (FPS-LAW ENC-07, SPEC 8.2) that no BRD creature drops, exported by exact name.
PICKUP_ITEM_NAMES = (
    "Minor Healing Potion", "Lesser Healing Potion", "Healing Potion", "Greater Healing Potion", "Superior Healing Potion",
    "Major Healing Potion", "Minor Mana Potion", "Lesser Mana Potion", "Mana Potion", "Greater Mana Potion", "Superior Mana Potion",
    "Major Mana Potion", "Scroll of Protection", "Scroll of Protection II", "Scroll of Protection III", "Scroll of Protection IV",
    "Light Armor Kit", "Medium Armor Kit", "Heavy Armor Kit", "Thick Armor Kit", "Rugged Armor Kit",
    "Rough Arrow", "Sharp Arrow", "Jagged Arrow", "Razor Arrow", "Wicked Arrow", "Thorium Headed Arrow",
    "Light Shot", "Heavy Shot", "Solid Shot", "Accurate Slugs", "Thorium Shells", "Prison Cell Key", "Shadowforge Key", "Dark Iron Scraps",
)

SCRIPT_TEXT_KEYS = (
    "blackrock_depths", "grimstone", "thaurissan", "moira", "gerstahn", "roccor", "grebmar", "ring_of_law",
    "angerforge", "magmus", "incendius", "argelmach", "flamelash", "plugger", "hurley", "phalanx", "panzor",
    "stilgiss", "darkvire", "loregrain", "bael_gar", "baelgar", "doomrel", "windsor", "brd_", "blackrockdepths",
)


class Exporter:
    def __init__(self, host: str, reuse: bool):
        self.host = host
        self.reuse = reuse
        self.wrapper = (HERE / "remote-mysql.sh").read_text(encoding="utf-8").replace("\r\n", "\n")
        self.raw: dict[str, list[dict]] = {}
        self.prov: dict[str, dict] = {}
        RAW_TSV.mkdir(parents=True, exist_ok=True)

    # -- transport -----------------------------------------------------------------
    def _ssh(self, sql: str) -> str:
        proc = subprocess.run(
            ["ssh", "-o", "BatchMode=yes", "-o", "ConnectTimeout=10", self.host, self.wrapper],
            input=(sql + ";\n").encode("utf-8"), capture_output=True, timeout=300,
        )
        err = proc.stderr.decode("utf-8", "replace").replace("\r", "")
        err_lines = [l for l in err.splitlines() if l and not l.startswith("remote-mysql:")]
        if proc.returncode != 0 or err_lines:
            raise RuntimeError("query failed (rc=%d): %s" % (proc.returncode, "\n".join(err_lines)[:2000]))
        return proc.stdout.decode("utf-8", "replace").replace("\r\n", "\n").replace("\r", "\n")

    def fetch(self, name: str, template: str, ids: list[int] | None = None, id_name: str = "ids") -> list[dict]:
        """Run one query. `template` may contain `{ids}`, filled with a literal list."""
        if ids is not None:
            ids = sorted({int(i) for i in ids if i})
            if not ids:
                self.raw[name] = []
                self.prov[name] = {"sql_template": template, id_name: 0, "rows": 0, "skipped": "empty id list"}
                print("%-28s      0 rows (skipped, empty id list)" % name, file=sys.stderr)
                return []
            sql = template.replace("{ids}", "(" + ",".join(str(i) for i in ids) + ")")
        else:
            sql = template
        tsv_path = RAW_TSV / (name + ".tsv")
        t0 = dt.datetime.now()
        if self.reuse and tsv_path.exists():
            text = tsv_path.read_text(encoding="utf-8")
        else:
            text = self._ssh(sql)
            tsv_path.write_text(text, encoding="utf-8", newline="\n")
        rows = parse_tsv(text)
        self.raw[name] = rows
        self.prov[name] = {"sql_template": template, "rows": len(rows), "tsv_sha256": sha256_file(tsv_path),
                           "seconds": round((dt.datetime.now() - t0).total_seconds(), 1)}
        if ids is not None:
            self.prov[name][id_name] = len(ids)
        print("%-28s %6d rows  %5.1fs" % (name, len(rows), self.prov[name]["seconds"]), file=sys.stderr)
        return rows

    # -- the plan --------------------------------------------------------------------
    def run(self) -> dict:
        probe = self.fetch("probe", (
            "SELECT DATABASE() AS db, VERSION() AS version, (SELECT COUNT(*) FROM creature WHERE map=%d) AS brd_spawns,"
            " (SELECT COUNT(*) FROM gameobject WHERE map=%d) AS brd_objects" % (MAP, MAP)))[0]

        # Phase 1: everything filtered by map on the server.
        creature = self.fetch("creature", "SELECT * FROM creature WHERE map=%d ORDER BY guid" % MAP)
        gameobject = self.fetch("gameobject", "SELECT * FROM gameobject WHERE map=%d ORDER BY guid" % MAP)
        self.fetch("areatrigger_teleport", "SELECT * FROM areatrigger_teleport WHERE target_map=%d ORDER BY id, patch" % MAP)
        self.fetch("script_texts", (
            "SELECT entry,content_default,sound,type,language,emote,comment FROM script_texts WHERE "
            + " OR ".join("comment LIKE '%%%s%%'" % k for k in SCRIPT_TEXT_KEYS) + " ORDER BY entry DESC"))

        guids = [c["guid"] for c in creature]
        entries = [c[k] for c in creature for k in ("id", "id2", "id3", "id4", "id5")]
        go_ids = [g["id"] for g in gameobject]

        # Phase 2: templates and per-spawn tables by literal id lists.
        ct = self.fetch("creature_template", "SELECT * FROM creature_template WHERE entry IN {ids} ORDER BY entry, patch", entries, "entries")
        # Script-summoned actors have no static spawn on the map (the Ring of Law announcer,
        # its six champions and Theldren's team), so they are looked up by exact name.
        names = ",".join("'%s'" % n.replace("'", "''") for n in SCRIPTED_ACTORS)
        extra = self.fetch("creature_template_scripted", "SELECT * FROM creature_template WHERE name IN (%s) ORDER BY entry, patch" % names)
        known = {r["entry"] for r in ct}
        ct = ct + [r for r in extra if r["entry"] not in known]
        self.raw["creature_template"] = ct
        entries = entries + [r["entry"] for r in extra]
        got = self.fetch("gameobject_template", "SELECT * FROM gameobject_template WHERE entry IN {ids} ORDER BY entry, patch", go_ids, "entries")
        addon = self.fetch("creature_addon", "SELECT * FROM creature_addon WHERE guid IN {ids} ORDER BY guid, patch", guids, "guids")
        self.fetch("creature_movement", "SELECT * FROM creature_movement WHERE id IN {ids} ORDER BY id, point", guids, "guids")
        self.fetch("creature_movement_template", "SELECT * FROM creature_movement_template WHERE entry IN {ids} ORDER BY entry, point", entries, "entries")
        self.fetch("creature_groups", "SELECT * FROM creature_groups WHERE leader_guid IN {ids} OR member_guid IN {ids}", guids, "guids")
        self.fetch("pool_creature", "SELECT * FROM pool_creature WHERE guid IN {ids}", guids, "guids")
        self.fetch("game_event_creature", "SELECT * FROM game_event_creature WHERE guid IN {ids}", guids, "guids")

        spell_lists = [t["spell_list_id"] for t in ct]
        loot_ids = [t["loot_id"] for t in ct]
        equip_ids = [t["equipment_id"] for t in ct] + [a["equipment_id"] for a in addon]
        display_ids = [t[k] for t in ct for k in ("display_id1", "display_id2", "display_id3", "display_id4")] + [a["display_id"] for a in addon]
        go_loot_ids = [t["data1"] for t in got if t["type"] == 3]

        # Phase 3: spells, equipment, display metrics, loot.
        self.fetch("creature_spells", "SELECT * FROM creature_spells WHERE entry IN {ids} ORDER BY entry", spell_lists, "lists")
        self.fetch("creature_equip_template", "SELECT * FROM creature_equip_template WHERE entry IN {ids} ORDER BY entry", equip_ids, "entries")
        self.fetch("creature_display_info_addon", "SELECT * FROM creature_display_info_addon WHERE display_id IN {ids} ORDER BY display_id", display_ids, "displays")
        cl = self.fetch("creature_loot_template", "SELECT * FROM creature_loot_template WHERE entry IN {ids} ORDER BY entry, item", loot_ids, "loot_ids")
        gl = self.fetch("gameobject_loot_template", "SELECT * FROM gameobject_loot_template WHERE entry IN {ids} ORDER BY entry, item", go_loot_ids, "loot_ids")

        # Phase 4: reference loot, two levels deep.
        refs1 = [-r["mincountOrRef"] for r in cl + gl if r["mincountOrRef"] < 0]
        rl1 = self.fetch("reference_loot_template", "SELECT * FROM reference_loot_template WHERE entry IN {ids} ORDER BY entry, item", refs1, "refs")
        refs2 = [-r["mincountOrRef"] for r in rl1 if r["mincountOrRef"] < 0 and -r["mincountOrRef"] not in set(refs1)]
        rl2 = self.fetch("reference_loot_template_l2", "SELECT * FROM reference_loot_template WHERE entry IN {ids} ORDER BY entry, item", refs2, "refs")
        self.raw["reference_loot_template"] = rl1 + rl2

        # Phase 5: items dropped here, plus every level-45..58 weapon in the five families (DEC-020).
        item_ids = [r["item"] for r in cl + gl + rl1 + rl2 if r["mincountOrRef"] > 0]
        item_ids += [r[k] for r in self.raw["creature_equip_template"] for k in ("item1","item2","item3") if r[k]>0]
        cols = ("entry,patch,class,subclass,name,description,display_id,quality,flags,inventory_type,item_level,"
                "required_level,delay,range_mod,ammo_type,dmg_min1,dmg_max1,dmg_type1,sheath,material,bonding,"
                "max_durability,allowable_class,sell_price")
        names = ",".join("'%s'" % n.replace("'", "''") for n in PICKUP_ITEM_NAMES)
        pickups = self.fetch("item_template_pickups", "SELECT %s FROM item_template WHERE name IN (%s) ORDER BY entry, patch" % (cols, names))
        self.fetch("item_template", (
            "SELECT %s FROM item_template WHERE entry IN {ids} OR (class=2 AND subclass IN (%s) AND required_level BETWEEN %d AND %d) ORDER BY entry, patch"
            % (cols, ",".join(str(s) for s in WEAPON_SUBCLASSES), *WEAPON_LEVELS)), item_ids, "loot_items")
        known = {(r["entry"], r["patch"]) for r in self.raw["item_template"]}
        self.raw["item_template"] = self.raw["item_template"] + [r for r in pickups if (r["entry"], r["patch"]) not in known]

        # Phase 6: behaviour and scripts. Bosses without a C++ script_name run on EventAI
        # (creature_ai_events -> creature_ai_scripts); doors/levers on gameobject_scripts and
        # event_scripts; spell lists on creature_spells_scripts. TALK actions (command 0)
        # reference broadcast_text, which is where every yell lives in this vmangos build.
        ai_events = self.fetch("creature_ai_events", "SELECT * FROM creature_ai_events WHERE creature_id IN {ids} ORDER BY creature_id, id", entries, "entries")
        action_ids = [e[k] for e in ai_events for k in ("action1_script", "action2_script", "action3_script")]
        ai_scripts = self.fetch("creature_ai_scripts", "SELECT * FROM creature_ai_scripts WHERE id IN {ids} ORDER BY id, delay, priority", action_ids, "actions")
        spell_script_ids = [sl["scriptId_%d" % i] for sl in self.raw["creature_spells"] for i in range(1, 9)]
        spell_scripts = self.fetch("creature_spells_scripts", "SELECT * FROM creature_spells_scripts WHERE id IN {ids} ORDER BY id, delay, priority", spell_script_ids, "scripts")
        go_scripts = self.fetch("gameobject_scripts", "SELECT * FROM gameobject_scripts WHERE id IN {ids} ORDER BY id, delay, priority", [g["guid"] for g in gameobject] + go_ids, "ids")
        event_ids = [t["data2"] for t in got if t["type"] == 10] + [t["data6"] for t in got if t["type"] == 3]
        event_scripts = self.fetch("event_scripts", "SELECT * FROM event_scripts WHERE id IN {ids} ORDER BY id, delay, priority", event_ids, "events")
        self.fetch("areatrigger_scripts", "SELECT * FROM areatrigger_scripts ORDER BY id, delay, priority")
        self.fetch("scripted_event_id", "SELECT * FROM scripted_event_id ORDER BY id")
        text_ids = [r[k] for r in ai_scripts + spell_scripts + go_scripts + event_scripts if r["command"] == 0
                    for k in ("dataint", "dataint2", "dataint3", "dataint4")]
        text_ids += list(range(5441, 5447))  # npc_grimstone's six C++ broadcast ids
        self.fetch("broadcast_text", "SELECT * FROM broadcast_text WHERE entry IN {ids} ORDER BY entry", text_ids, "texts")
        return probe


def unescape(cell: str):
    """mysql -B escapes tab, newline, backslash and NUL; NULL is printed literally."""
    if cell == "NULL":
        return None
    if "\\" in cell:
        out, i = [], 0
        while i < len(cell):
            c = cell[i]
            if c == "\\" and i + 1 < len(cell):
                out.append({"t": "\t", "n": "\n", "\\": "\\", "0": "\0"}.get(cell[i + 1], cell[i + 1]))
                i += 2
            else:
                out.append(c)
                i += 1
        cell = "".join(out)
    s = cell.strip()
    if s.lstrip("-").isdigit():
        return int(s)
    try:
        if any(ch in s for ch in ".eE") and s and s[0] in "-0123456789.":
            return float(s)
    except ValueError:
        pass
    return cell


def parse_tsv(text: str) -> list[dict]:
    lines = text.split("\n")
    while lines and lines[-1] == "":
        lines.pop()
    if not lines:
        return []
    header = lines[0].split("\t")
    rows = []
    for line in lines[1:]:
        cells = line.split("\t")
        if len(cells) != len(header):
            raise ValueError("column count mismatch: %d vs %d in %r" % (len(cells), len(header), line[:120]))
        rows.append({h: unescape(c) for h, c in zip(header, cells)})
    return rows


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def write_json(path: Path, obj) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(obj, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")


def latest_patch(rows: list[dict], key: str, patch: int) -> dict[int, dict]:
    """Rows carry a `patch` column; keep the highest patch <= the target per key."""
    best: dict[int, dict] = {}
    for r in rows:
        if r.get("patch") is not None and r["patch"] > patch:
            continue
        k = r[key]
        if k not in best or (r.get("patch") or 0) > (best[k].get("patch") or 0):
            best[k] = r
    return best


def in_patch(r: dict, patch: int) -> bool:
    lo, hi = r.get("patch_min"), r.get("patch_max")
    return (lo is None or lo <= patch) and (hi is None or hi >= patch)


def shape(raw: dict[str, list[dict]], patch: int) -> dict[str, object]:
    ct = latest_patch(raw["creature_template"], "entry", patch)
    got = latest_patch(raw["gameobject_template"], "entry", patch)
    items = latest_patch(raw["item_template"], "entry", patch)
    addon = latest_patch(raw["creature_addon"], "guid", patch)
    display_addon = {r["display_id"]: r for r in raw["creature_display_info_addon"]}
    spells = {r["entry"]: r for r in raw["creature_spells"]}
    move_by_guid: dict[int, list] = {}
    for r in raw["creature_movement"]:
        move_by_guid.setdefault(r["id"], []).append(r)
    move_by_entry: dict[int, list] = {}
    for r in raw["creature_movement_template"]:
        move_by_entry.setdefault(r["entry"], []).append(r)
    pooled = {r["guid"] for r in raw["pool_creature"]}
    evented = {r["guid"]: r["event"] for r in raw["game_event_creature"]}

    spawns = []
    for c in raw["creature"]:
        if not in_patch(c, patch):
            continue
        t = ct.get(c["id"])
        if t is None:
            continue
        a = addon.get(c["guid"])
        display = (a["display_id"] if a and a.get("display_id") else 0) or t["display_id1"]
        dia = display_addon.get(display, {})
        spawns.append({
            "guid": c["guid"], "entry": c["id"],
            "entries": [e for e in (c["id"], c["id2"], c["id3"], c["id4"], c["id5"]) if e],
            "map_id": c["map"], "name": t["name"], "title": t["subname"], "flags": t["npc_flags"], "faction": t["faction"],
            "model": display, "display_scale": t["display_scale1"],
            "bounding_radius": dia.get("bounding_radius"), "combat_reach": dia.get("combat_reach"),
            "level": t["level_min"], "level_max": t["level_max"], "rank": t["rank"], "kind": t["type"],
            "unit_class": t["unit_class"], "loot_id": t["loot_id"],
            "health_multiplier": t["health_multiplier"], "damage_multiplier": t["damage_multiplier"],
            "gold_min": t["gold_min"], "gold_max": t["gold_max"],
            "respawn_seconds": c["spawntimesecsmin"], "respawn_seconds_max": c["spawntimesecsmax"],
            "x": c["position_x"], "y": c["position_y"], "z": c["position_z"], "facing": c["orientation"],
            "movement_type": c["movement_type"], "wander_distance": c["wander_distance"],
            "spawn_flags": c["spawn_flags"], "pooled": c["guid"] in pooled, "game_event": evented.get(c["guid"]),
            "speed_walk": t["speed_walk"], "speed_run": t["speed_run"], "detection_range": t["detection_range"],
            "leash_range": t["leash_range"], "call_for_help_range": t["call_for_help_range"],
            "spell_list_id": t["spell_list_id"],
            "spells": [s for s in (t["spell_id1"], t["spell_id2"], t["spell_id3"], t["spell_id4"]) if s],
            "auras": t["auras"], "ai_name": t["ai_name"], "script_name": t["script_name"],
            "mechanic_immune_mask": t["mechanic_immune_mask"], "school_immune_mask": t["school_immune_mask"],
            "equipment_id": (a["equipment_id"] if a and a.get("equipment_id") else t["equipment_id"]),
            "has_path": bool(move_by_guid.get(c["guid"]) or move_by_entry.get(c["id"])),
            "zone": None, "area": None, "hostile": None, "attackable": None,
        })

    creatures = []
    for entry, t in sorted(ct.items()):
        row = dict(t)
        sl = spells.get(t["spell_list_id"]) if t["spell_list_id"] else None
        row["spell_list"] = None
        if sl:
            slots = []
            for i in range(1, 9):
                if sl.get("spellId_%d" % i):
                    d = {k[: -len("_%d" % i)]: sl[k] for k in sl if k.endswith("_%d" % i)}
                    d["slot"] = i
                    slots.append(d)
            row["spell_list"] = {"entry": sl["entry"], "name": sl["name"], "spells": slots}
        creatures.append(row)

    objects = []
    for g in raw["gameobject"]:
        if not in_patch(g, patch):
            continue
        t = got.get(g["id"])
        if t is None:
            continue
        objects.append({
            "guid": g["guid"], "entry": g["id"], "map_id": g["map"],
            "x": g["position_x"], "y": g["position_y"], "z": g["position_z"], "facing": g["orientation"],
            "rotation": [g["rotation0"], g["rotation1"], g["rotation2"], g["rotation3"]],
            "name": t["name"], "type": t["type"], "display_id": t["displayId"], "size": t["size"], "flags": t["flags"],
            "faction": t["faction"], "state": g["state"], "spawn_flags": g["spawn_flags"],
            "data": [t["data%d" % i] for i in range(24)], "script_name": t["script_name"],
            "respawn_seconds": g["spawntimesecsmin"],
        })

    def loot_rows(rows, source):
        out = []
        for r in rows:
            if not in_patch(r, patch):
                continue
            ref = r["mincountOrRef"] < 0
            out.append({
                "entry": r["entry"], "item": None if ref else r["item"], "reference": -r["mincountOrRef"] if ref else None,
                "chance": r["ChanceOrQuestChance"], "groupid": r["groupid"],
                "minimum": None if ref else r["mincountOrRef"], "maximum": r["maxcount"],
                "condition_id": r["condition_id"], "source": source,
            })
        return out

    creature_loot = (loot_rows(raw["creature_loot_template"], "creature")
                     + loot_rows(raw["reference_loot_template"], "reference")
                     + loot_rows(raw["gameobject_loot_template"], "gameobject"))

    script_names = sorted({t["script_name"] for t in ct.values() if t.get("script_name")}
                          | {t["script_name"] for t in got.values() if t.get("script_name")})
    by_id = lambda rows: {}
    def group(rows, key):
        out: dict = {}
        for r in rows:
            out.setdefault(str(r[key]), []).append(r)
        return out
    ai_actions = group(raw["creature_ai_scripts"], "id")
    ai = []
    for e in raw["creature_ai_events"]:
        ai.append(dict(e) | {"actions": [ai_actions.get(str(e[k]), []) for k in ("action1_script", "action2_script", "action3_script") if e[k]]})
    scripts = {
        "script_names": script_names,
        "eventai": ai,
        "creature_spells_scripts": group(raw["creature_spells_scripts"], "id"),
        "gameobject_scripts": group(raw["gameobject_scripts"], "id"),
        "event_scripts": group(raw["event_scripts"], "id"),
        "areatrigger_scripts": group(raw["areatrigger_scripts"], "id"),
        "scripted_event_id": raw["scripted_event_id"],
    }

    return {
        "spawns.json": spawns,
        "creatures.json": creatures,
        "creature-spells.json": [spells[k] for k in sorted(spells)],
        "movement.json": {"by_guid": move_by_guid, "by_entry": move_by_entry, "groups": raw["creature_groups"]},
        "objects.json": objects,
        "creature-loot.json": creature_loot,
        "items.json": [dict(v) for _, v in sorted(items.items())],
        "teleports.json": [r for r in raw["areatrigger_teleport"] if r.get("patch") is None or r["patch"] <= patch],
        "script-texts.json": raw["script_texts"],
        "scripts.json": scripts,
        "texts.json": raw["broadcast_text"],
    }


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", help="SSH host for the world database")
    ap.add_argument("--patch", type=int, default=10, help="1.12.1 content patch (vmangos numbering)")
    ap.add_argument("--reuse-tsv", action="store_true", help="convert existing _work TSVs without querying")
    args = ap.parse_args()

    if not args.host and not args.reuse_tsv:
        ap.error("--host is required for a live export")
    started = dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds")
    ex = Exporter(args.host, args.reuse_tsv)
    probe = ex.run()
    raw = dict(ex.raw)
    raw.pop("probe")
    raw.pop("reference_loot_template_l2", None)
    raw.pop("creature_template_scripted", None)
    raw.pop("item_template_pickups", None)
    for name, rows in raw.items():
        write_json(OUT_RAW / (name + ".json"), rows)

    shaped = shape(raw, args.patch)
    for fname, obj in shaped.items():
        write_json(OUT / fname, obj)

    files = {}
    for p in sorted(OUT.rglob("*.json")):
        if p.name == "provenance.json":
            continue
        obj = json.loads(p.read_text(encoding="utf-8"))
        files[p.relative_to(OUT).as_posix()] = {"rows": len(obj) if isinstance(obj, (list, dict)) else None, "sha256": sha256_file(p)}

    prov = dict(ex.prov)
    prov.pop("probe", None)
    provenance = {
        "source": "vMaNGOS world database, read-only SELECT only (DEC-019)",
        "route": "ssh (world host), tools/brd-snapshot/remote-mysql.sh -> mysql -B on the box; connection string from mangosd.conf WorldDatabase.Info",
        "database": probe.get("db"), "server_version": probe.get("version"),
        "map": MAP,
        "patch_policy": "highest patch <= %d per entry; spawn/loot rows kept when patch_min <= %d <= patch_max" % (args.patch, args.patch),
        "exported_utc": started,
        "server_counts": {"creature_map_230": probe.get("brd_spawns"), "gameobject_map_230": probe.get("brd_objects")},
        "weapon_catalog": "item_template class 2, subclasses %s, required_level %d..%d, plus every item in the exported loot rows" % (WEAPON_SUBCLASSES, *WEAPON_LEVELS),
        "not_filled": [
            "spawns[].hostile / attackable / zone / area (derive from FactionTemplate.dbc and AreaTable.dbc at bake)",
            "triggers.json (AreaTrigger.dbc is client-side; the bake reads it directly)",
        ],
        "queries": prov,
        "files": files,
    }
    write_json(OUT / "provenance.json", provenance)
    print("wrote %d shaped files + %d raw tables to %s" % (len(shaped), len(raw), OUT), file=sys.stderr)
    return 0


if __name__ == "__main__":
    sys.exit(main())
