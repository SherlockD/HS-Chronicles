#!/usr/bin/env python3
"""Compare one campaign card's facts and printed stats across historical snapshots."""
import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]


def catalog_files():
    chronology = ET.parse(ROOT / "engine/SabberStoneCore/resources/Data/CampaignEras.xml")
    order = {era.get("id"): index for index, era in enumerate(chronology.findall("Era"))}
    files = (path for path in (ROOT / "facts").glob("*.json") if "." not in path.stem)
    return sorted(files, key=lambda path: (order.get(path.stem, len(order)), path.stem))


def read_record(catalog, card_id):
    record = None
    origin = None
    extra = catalog.with_suffix(".encounters.json")
    for path in (catalog, extra) if extra.exists() else (catalog,):
        data = json.loads(path.read_text(encoding="utf-8-sig"))
        for card in data["cards"]:
            if card["id"] == card_id:
                if record is not None:
                    raise ValueError(f"{catalog.stem}: duplicate card {card_id}")
                origin = path.name
                record = {"facts": card}
    stats = ROOT / "data/campaign" / f"{catalog.stem}-stats.xml"
    build = None
    if stats.is_file():
        snapshot = ET.parse(stats).getroot()
        build = snapshot.get("sourceBuild")
        if origin == catalog.name:
            for row in snapshot.findall("Card"):
                if row.get("id") == card_id:
                    record["stats"] = dict(row.attrib)
                    break
    return build, origin, record


def fields(record):
    result = {}
    for section, row in record.items():
        for name, value in row.items():
            path = f"{section}.{name}"
            if name in {"tags", "refs", "reqs"}:
                for key, number in value:
                    result[f"{path}[{key}]"] = number
            else:
                result[path] = value
    return result


def display(value):
    return json.dumps(value, ensure_ascii=False, sort_keys=True)


def compare(card_id):
    found = False
    previous = previous_catalog = None
    for catalog in catalog_files():
        build, origin, record = read_record(catalog, card_id)
        print(f"{catalog.stem}" + (f" ({build})" if build else ""))
        if record is None:
            print("  absent")
        else:
            found = True
            print(f"  {origin}: {display(record['facts'])}")
            if "stats" in record:
                print(f"  {catalog.stem}-stats.xml: {display(record['stats'])}")
        if previous_catalog:
            before, after = fields(previous or {}), fields(record or {})
            if previous is None and record is not None:
                changes = ["card added"]
            elif previous is not None and record is None:
                changes = ["card removed"]
            else:
                changes = [
                    f"{key}: {display(before[key]) if key in before else '(absent)'}"
                    f" -> {display(after[key]) if key in after else '(absent)'}"
                    for key in sorted(before.keys() | after.keys()) if before.get(key) != after.get(key)
                ]
            print(f"  changes since {previous_catalog}: " + (", ".join(changes) or "none"))
        previous, previous_catalog = record, catalog.stem
    return found


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("card_id", metavar="CARD_ID", help="exact campaign ID, for example EX1_095")
    args = parser.parse_args()
    raise SystemExit(0 if compare(args.card_id) else 1)
