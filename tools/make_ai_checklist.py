#!/usr/bin/env python3
"""Writes docs/enemy-ai-checklist.md: every unit of the game by biome or dungeon, with a tick for the units that have an AI made for them
and a note for the units that are part of a formation.

Run it from anywhere, standard library only:

    python tools/make_ai_checklist.py [--out docs/enemy-ai-checklist.md] [--config path/to/configBinary]

Reads (all optional except the first two):
  Server/data/units_config.txt        the game's units (gitignored; falls back to Launcher/dist/server/data)
  Server/unit-origins.json            which dungeon or biome each unit belongs to (Settings > Units of the launcher)
  Server/ai/brains, Server/ai/formations, Server/maps/*.json, Server/enemies.json   where an AI is made or used
  Server/dungeons.json                dungeon names
  world-enemy-defaults.json           biome names (Server/ or Launcher/dist/server/)
  configBinary                        the names the game shows (Server/data, Launcher/dist/server/data, the Steam depot)
"""
import argparse
import json
import lzma
import os
import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DIST = ROOT / "Launcher" / "dist" / "server"
KINDS = ["Bosses", "Armed units", "Walls and scenery", "Unarmed units"]


# ------------------------------------------------------------------ reading files

def strip_comments(text):
    """JSON with // and /* */ comments and trailing commas (the files of Server/ai and the host settings)."""
    out, i, in_str = [], 0, False
    while i < len(text):
        c = text[i]
        if in_str:
            out.append(c)
            if c == "\\" and i + 1 < len(text):
                out.append(text[i + 1])
                i += 2
                continue
            in_str = c != '"'
        elif c == '"':
            in_str = True
            out.append(c)
        elif text.startswith("//", i):
            while i < len(text) and text[i] != "\n":
                i += 1
            continue
        elif text.startswith("/*", i):
            j = text.find("*/", i + 2)
            i = len(text) if j < 0 else j + 2
            continue
        else:
            out.append(c)
        i += 1
    return re.sub(r",(\s*[}\]])", r"\1", "".join(out))


def load_json(path):
    return json.loads(strip_comments(Path(path).read_text(encoding="utf-8-sig")))


def first_existing(*paths):
    for p in paths:
        if p and Path(p).exists():
            return Path(p)
    return None


def game_names(config_path):
    """The names the game shows for its units (Texts/en-US/units of configBinary), lowercase unit -> name."""
    if config_path is None:
        return {}
    raw = config_path.read_bytes()
    magic, version, comp, enc = struct.unpack_from("<iBBB", raw, 0)
    if magic != 860704227 or version != 1 or enc != 0 or comp != 3:
        return {}
    props = raw[7]
    filters = [{"id": lzma.FILTER_LZMA1, "dict_size": struct.unpack_from("<I", raw, 8)[0],
                "lc": props % 9, "lp": (props // 9) % 5, "pb": props // 45}]
    size = struct.unpack_from("<q", raw, 12)[0]
    body = lzma.LZMADecompressor(format=lzma.FORMAT_RAW, filters=filters).decompress(raw[20:], max_length=size)
    pos = 0

    def u8():
        nonlocal pos
        pos += 1
        return body[pos - 1]

    def varint():
        value = shift = 0
        while True:
            b = u8()
            value |= (b & 0x7F) << shift
            shift += 7
            if not b & 0x80:
                return value

    def string():
        nonlocal pos
        n = varint()
        pos += n
        return body[pos - n:pos].decode("utf-8")

    strings = {}
    pos = 4
    for _ in range(struct.unpack_from("<i", body, 0)[0]):
        key = varint()
        strings[key] = string()

    def text(kind):
        return None if kind == 0 else string() if kind == 240 else strings.get(varint())

    def node():
        t = u8()
        if t == 1:
            return {(text(u8()) or ""): node() for _ in range(varint())}
        if t == 2:
            return [node() for _ in range(varint())]
        return text(u8()) if t == 3 else None

    count = struct.unpack_from("<H", body, pos)[0]
    pos += 2
    names = {}
    for _ in range(count):
        file_name = string()
        pos += 16
        value = node()
        if file_name == "Texts/en-US/units":
            for key, v in value.items():
                label = v if isinstance(v, str) else (v.get("name") if isinstance(v, dict) else "")
                if label:
                    names[key.lower()] = label
    return names


# ------------------------------------------------------------------ the data

def read_units():
    path = first_existing(ROOT / "Server/data/units_config.txt", DIST / "data/units_config.txt")
    if path is None:
        sys.exit("units_config.txt not found: run SteambirdsGameFiles.exe first (it writes Server/data).")
    units, armed = {}, set()
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        f = line.split("\t")
        if f[0] == "unit" and len(f) >= 20:
            units[f[1]] = {"wall": f[13] == "1", "player": f[14] == "1", "boss": f[15] == "1"}
        elif f[0] == "gun" and len(f) > 12:
            try:
                if float(f[11]) > 0:
                    armed.add(f[1])
            except ValueError:
                pass
    for name, info in units.items():
        info["kind"] = ("Bosses" if info["boss"] else "Walls and scenery" if info["wall"]
                        else "Armed units" if name in armed else "Unarmed units")
    return units


def is_generic(ai):
    return not ai or ai.lower().startswith("generic_")


def read_ai():
    """For each unit (lowercase): the AIs made for it, and the formations it leads or belongs to."""
    own = {}          # unit -> {ai id: where}
    leads, member = {}, {}   # unit -> {formation id}
    generic_in_formation = {}

    def add(unit, ai, where):
        if unit and not is_generic(ai):
            own.setdefault(unit.lower(), {}).setdefault(ai, where)

    brains = ROOT / "Server/ai/brains"
    for path in sorted(brains.rglob("*.json")):
        if path.parent.name == "generic" and path.parent.parent == brains:
            continue
        doc = load_json(path)
        for unit in doc.get("units") or []:
            add(unit, path.stem, "file")

    for path in sorted((ROOT / "Server/ai/formations").rglob("*.json")):
        doc = load_json(path)
        fid = path.stem
        leader = doc.get("leader") or {}
        if leader.get("unit"):
            leads.setdefault(leader["unit"].lower(), set()).add(fid)
            add(leader["unit"], leader.get("ai") or doc.get("leaderAi"), "formation " + fid)
        for m in doc.get("members") or []:
            unit = (m.get("unit") or "").lower()
            if not unit:
                continue
            member.setdefault(unit, set()).add(fid)
            if is_generic(m.get("ai")):
                if m.get("ai"):
                    generic_in_formation.setdefault(unit, set()).add(m["ai"])
            else:
                add(unit, m["ai"], "formation " + fid)

    def from_types(types, where):
        for key, t in (types or {}).items():
            if not isinstance(t, dict):
                continue
            for option in str(t.get("template") or key).split("|"):
                option = option.strip()
                if option and not option.startswith("auto:"):
                    add(option, t.get("ai"), where)
                    break

    for path in sorted((ROOT / "Server/maps").glob("*.json")):
        if path.name.startswith(("dungeon_", "tutorial")):
            from_types(load_json(path).get("types"), "map " + path.stem)
    from_types(load_json(ROOT / "Server/enemies.json").get("types"), "enemies.json")
    return own, leads, member, generic_in_formation


def places(units):
    """Ordered (heading, key, [unit names]) for the biomes, the dungeons and what is in neither."""
    origins = load_json(ROOT / "Server/unit-origins.json")["units"]
    defaults = first_existing(ROOT / "Server/world-enemy-defaults.json", DIST / "world-enemy-defaults.json")
    regions = load_json(defaults)["regions"] if defaults else {}
    dungeon_list = load_json(ROOT / "Server/dungeons.json").get("dungeons", [])
    dungeon_names = {d["map"][len("dungeon_"):].split("_by_")[0]: d["name"] for d in dungeon_list if str(d.get("map", "")).startswith("dungeon_")}
    dungeon_names["tutorial"] = "Training Grounds (tutorial)"

    by_world, by_dungeon = {}, {}
    for unit, info in origins.items():
        for b in info.get("world", []):
            by_world.setdefault(b, []).append(unit)
        for d in info.get("dungeons", []):
            by_dungeon.setdefault(d, []).append(unit)

    result = []
    for b in sorted(by_world, key=lambda k: (regions.get(k, {}).get("tier", 99), k)):
        zone = {"events": "Event bosses", "tutorial": "Tutorial missions"}.get(b, regions.get(b, {}).get("zone", b))
        tier = regions.get(b, {}).get("tier")
        result.append(("Open world: %s" % zone, "`%s`%s" % (b, ", tier %s" % tier if tier is not None else ""), by_world[b]))
    ordered = [d for d in dungeon_names if d in by_dungeon] + sorted(d for d in by_dungeon if d not in dungeon_names)
    for d in ordered:
        result.append(("Dungeon: %s" % dungeon_names.get(d, d), "`%s`" % d, by_dungeon[d]))
    assigned = {u for u, info in origins.items() if info.get("dungeons") or info.get("world") or info.get("generic")}
    leftover_labels = [
        ("player_planes", "Player planes"), ("player_gear", "Player turrets and mines"),
        ("event_bosses", "Event bosses"), ("daily_quests", "Daily quests"),
        ("special_missions", "Special missions"), ("sky_bosses", "Sky bosses"),
        ("escort_missions", "Escort missions"), ("meowza", "Meowza"), ("combat_sim", "Combat Sim"),
        ("dungeon_extras", "Dungeon extras"), ("wrecks", "Wrecks"), ("chests", "Chests and loot"),
        ("walls_gates", "Walls and gates"), ("belts", "Belts and carts"),
        ("traps_lasers", "Traps, mines and lasers"), ("shots", "Shots and bombs"),
        ("spawners", "Spawners and controllers"), ("markers", "Markers and beacons"),
        ("tests", "Tests"), ("other_enemies", "Other enemies"), ("other", "Other units")
    ]
    by_category = {}
    for unit, info in units.items():
        if unit in assigned or info["player"]:
            continue
        stored = (origins.get(unit) or {}).get("category") or ""
        category = stored if stored else "other"
        by_category.setdefault(category, []).append(unit)
    for category, label in leftover_labels:
        listed = sorted(by_category.pop(category, []), key=str.lower)
        if listed:
            result.append(("Leftover: %s" % label, "units in no dungeon and no biome; Settings > Units", listed))
    for category, listed in sorted(by_category.items()):
        result.append(("Leftover: %s" % category, "units in no dungeon and no biome; Settings > Units", sorted(listed, key=str.lower)))
    return result


# ------------------------------------------------------------------ the page

def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--out", default=str(ROOT / "docs" / "enemy-ai-checklist.md"))
    parser.add_argument("--config", help="configBinary of the game (for the names the game shows)")
    args = parser.parse_args()

    units = read_units()
    own, leads, member, generic_in_formation = read_ai()
    config = first_existing(args.config, ROOT / "Server/data/configBinary", DIST / "data/configBinary")
    names = game_names(config)
    groups = places(units)

    def kind_of(unit):
        return units[unit]["kind"] if unit in units else "Unarmed units"

    def has_ai(unit):
        return unit.lower() in own

    def line(unit):
        key = unit.lower()
        parts = ["- [%s] `%s`" % ("x" if has_ai(unit) else " ", unit)]
        if names.get(key):
            parts.append(names[key])
        ais = sorted(own.get(key, {}))
        if ais:
            parts.append("AI " + ", ".join("`%s`" % a for a in ais[:3]) + (" +%d" % (len(ais) - 3) if len(ais) > 3 else ""))
        elif key in generic_in_formation:
            parts.append("AI in its formation: " + ", ".join("`%s`" % a for a in sorted(generic_in_formation[key])))
        if key in leads:
            parts.append("**leads formation** " + ", ".join("`%s`" % f for f in sorted(leads[key])))
        if key in member:
            parts.append("**part of formation** " + ", ".join("`%s`" % f for f in sorted(member[key])))
        return " - ".join(parts)

    def counts(listed):
        fighters = [u for u in listed if kind_of(u) in ("Bosses", "Armed units")]
        return len(listed), len(fighters), sum(1 for u in fighters if has_ai(u))

    out = []
    out.append("# Enemy AI checklist\n")
    out.append("Every unit of the game by biome of the open world and by dungeon, and which ones already have an AI made for them.")
    out.append("Written by `tools/make_ai_checklist.py` from `Server/unit-origins.json` (where a unit belongs; Settings > Units), the AI files in `Server/ai`,")
    out.append("the types of the dungeon maps and `Server/enemies.json`. Run it again after making AIs; do not tick boxes by hand.\n")
    out.append("- `[x]` a non-generic AI is made for the unit: an AI file that lists it in `units`, a map or `enemies.json` type that runs one, or a formation that gives it one.")
    out.append("  In the Enemy AI tab it is green once that AI (or, without one, the formation it leads) is marked ready. `[ ]` the unit runs a generic AI or none (a unit of the open world with no entry in the host's list runs the default AI of Settings > Units, `generic_chase` until the host picks another).")
    out.append("- **leads formation** the unit is the leader of that formation file (`Server/ai/formations`).")
    out.append("- **part of formation** the unit is one of the pieces another unit brings (shields, a chain, escorts): its own AI is the formation's, not a file of its own.")
    out.append("- *Walls and scenery* and *unarmed units* rarely need an AI; they are listed so no unit of the game is missing. A unit that is in several places is listed in each.\n")

    all_listed = sorted({u for _, _, us in groups for u in us}, key=str.lower)
    total, fighters, done = counts(all_listed)
    out.append("## Summary\n")
    out.append("| Place | Units | Armed and bosses | With an AI | Part of a formation |")
    out.append("|---|---:|---:|---:|---:|")
    for heading, _, listed in groups:
        n, f, d = counts(listed)
        out.append("| %s | %d | %d | %d | %d |" % (heading, n, f, d, sum(1 for u in listed if u.lower() in member)))
    out.append("| **Whole game (each unit once)** | **%d** | **%d** | **%d** | **%d** |\n" % (
        total, fighters, done, sum(1 for u in all_listed if u.lower() in member)))

    for heading, note, listed in groups:
        n, f, d = counts(listed)
        out.append("## %s\n" % heading)
        out.append("%s - %d units, %d of %d armed units and bosses have an AI.\n" % (note, n, d, f))
        fold = heading.startswith("Leftover:")
        for kind in KINDS:
            chosen = sorted((u for u in listed if kind_of(u) == kind), key=str.lower)
            if not chosen:
                continue
            if fold and kind != "Bosses":
                out.append("<details><summary><b>%s</b> (%d)</summary>\n" % (kind, len(chosen)))
                out.extend(line(u) for u in chosen)
                out.append("\n</details>\n")
                continue
            out.append("**%s** (%d)\n" % (kind, len(chosen)))
            out.extend(line(u) for u in chosen)
            out.append("")

    with open(args.out, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out).rstrip() + "\n")
    print("%s: %d units, %d armed or bosses, %d with an AI (names: %d)" % (args.out, total, fighters, done, len(names)))


if __name__ == "__main__":
    main()
