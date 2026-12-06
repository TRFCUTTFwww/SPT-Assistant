"""Repair invalid Scourge suitcase coordinates; --apply saves with a backup.

Edits the database file only. A running server keeps its already loaded tables.
"""
import argparse
import copy
import datetime
import hashlib
import json
import os
from pathlib import Path

SUITCASE = "6ac4e0e576842fabb501d5d0"


def repair(document, templates):
    result = copy.deepcopy(document)
    props = templates[SUITCASE]["_props"]["Grids"][0]
    width, height = props["_props"]["cellsH"], props["_props"]["cellsV"]
    moved = containers = 0
    for category in ("spawnpointsForced", "spawnpoints"):
        for spawn in result.get(category, []):
            items = spawn.get("template", {}).get("Items", [])
            roots = [item["_id"] for item in items if item.get("_tpl") == SUITCASE]
            for root in roots:
                containers += 1
                occupied, pending = set(), []
                children = [item for item in items if item.get("parentId") == root and item.get("slotId") == props["_name"]]
                for item in children:
                    template = templates[item["_tpl"]]["_props"]
                    w, h = template["Width"], template["Height"]
                    loc = item["location"]
                    if loc.get("r") in (1, "Vertical"):
                        w, h = h, w
                    assert 0 < w <= width and 0 < h <= height
                    x, y = loc["x"], loc["y"]
                    cells = {(x + dx, y + dy) for dx in range(w) for dy in range(h)}
                    if 0 <= x <= width - w and 0 <= y <= height - h and not cells & occupied:
                        occupied.update(cells)
                    else:
                        pending.append((item, w, h))
                for item, w, h in pending:
                    position = next(((x, y) for y in range(height - h + 1) for x in range(width - w + 1)
                                     if not {(x + dx, y + dy) for dx in range(w) for dy in range(h)} & occupied), None)
                    if position is None:
                        raise ValueError(f"Suitcase {root} cannot hold its contents; no file was changed")
                    x, y = position
                    item["location"]["x"], item["location"]["y"] = x, y
                    occupied.update((x + dx, y + dy) for dx in range(w) for dy in range(h))
                    moved += 1
    # Verify that coordinates are the only edits, including unrelated spawn rows.
    restored = copy.deepcopy(result)
    for category in ("spawnpointsForced", "spawnpoints"):
        for old_spawn, new_spawn in zip(document.get(category, []), restored.get(category, [])):
            for old_item, new_item in zip(old_spawn.get("template", {}).get("Items", []), new_spawn.get("template", {}).get("Items", [])):
                if isinstance(old_item.get("location"), dict) and "x" in old_item["location"] and "y" in old_item["location"]:
                    new_item["location"]["x"] = old_item["location"]["x"]
                    new_item["location"]["y"] = old_item["location"]["y"]
    assert restored == document, "Unexpected edits outside item coordinates"
    return result, {"grid": [width, height], "containers": containers, "moved": moved}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--server-root", type=Path, default=Path("D:/build/SPT_Runtime"))
    parser.add_argument("--backup-dir", type=Path, default=Path("D:/SPT_Install_48982/hit-followup-20261201"))
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    path = args.server_root / "SPT_Data/database/locations/laboratory/looseLoot.json"
    original = path.read_bytes()
    templates = json.loads((args.server_root / "SPT_Data/database/templates/items.json").read_text(encoding="utf-8-sig"))
    before = json.loads(original.decode("utf-8-sig"))
    after, report = repair(before, templates)
    assert repair(after, templates)[1]["moved"] == 0, "Repair is not stable"
    report["applied"] = False
    if args.apply and report["moved"]:
        args.backup_dir.mkdir(parents=True, exist_ok=True)
        backup = args.backup_dir / ("laboratory-looseLoot-before-" + datetime.datetime.now().strftime("%Y%m%d-%H%M%S-%f") + ".json")
        backup.write_bytes(original)
        candidate = json.dumps(after, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
        assert path.read_bytes() == original, "Database changed while planning"
        temporary = path.with_name(path.name + ".scourge-repair.tmp")
        with temporary.open("xb") as stream:
            stream.write(candidate)
            stream.flush()
            os.fsync(stream.fileno())
        os.replace(temporary, path)
        assert json.loads(path.read_text(encoding="utf-8")) == after
        report.update(applied=True, backup=str(backup), sha256=hashlib.sha256(candidate).hexdigest(), requiresServerRestart=True)
    print(json.dumps(report, ensure_ascii=False))


if __name__ == "__main__":
    main()
