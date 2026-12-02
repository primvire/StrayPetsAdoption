"""
Builds src/StrayPetsAdoption.Web/Data/Psgc/psgc.json, the address list behind the adoption form's
Region > Province > City/Municipality > Barangay dropdowns.

Source: the Philippine Standard Geographic Code (PSGC) of the Philippine Statistics Authority, through the
community JSON API at https://psgc.gitlab.io/api/. Download these into one folder, then run:

    python tools/psgc/build_psgc.py <folder> <retrieved-date, e.g. 2026-12-02>

    regions.json  provinces.json  districts.json  cities-municipalities.json
    sub-municipalities.json  barangays.json

Shape of the output (short keys keep the file small):
    {"source": ..., "retrieved": ..., "counts": {...},
     "regions": [{"c": code, "n": name, "p": [{"c": code, "n": name, "m": [{"c": code, "n": name, "b": [barangay, ...]}]}]}]}

How the PSGC hierarchy is flattened to four levels:
- NCR has no provinces; its four districts take the province level.
- The City of Manila's barangays belong to 14 sub-municipalities (Tondo I/II, Sampaloc, ...); each barangay is
  listed under Manila as "Barangay 1 (Tondo I/II)".
- Cities with neither a province nor a district (Isabela City, Cotabato City) are their own province-level entry.
"""
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

folder, retrieved = Path(sys.argv[1]), sys.argv[2]
load = lambda name: json.loads((folder / f"{name}.json").read_text(encoding="utf-8"))
regions, provinces, districts = load("regions"), load("provinces"), load("districts")
places, submunicipalities, barangays = load("cities-municipalities"), load("sub-municipalities"), load("barangays")


def region_label(region):
    code_name, name = region["regionName"], region["name"]
    if code_name == name:
        return name
    return f"{code_name} ({name})" if code_name.startswith("Region") else f"{name} ({code_name})"


def sort_key(name):
    # "City of Imus" sorts with "Imus", as people look it up; numbers sort by value (Barangay 2 before 10).
    return [int(part) if part.isdigit() else part for part in re.split(r"(\d+)", name.removeprefix("City of ").casefold())]


submunicipality_names = {s["code"]: s["name"] for s in submunicipalities}
barangays_by_place = defaultdict(list)
for barangay in barangays:
    if barangay["subMunicipalityCode"]:
        # Every sub-municipality belongs to the City of Manila.
        manila = next(p["code"] for p in places if p["name"] == "City of Manila")
        barangays_by_place[manila].append(f'{barangay["name"]} ({submunicipality_names[barangay["subMunicipalityCode"]]})')
    else:
        barangays_by_place[barangay["cityCode"] or barangay["municipalityCode"]].append(barangay["name"])

places_by_parent = defaultdict(list)
independent = []
for place in places:
    parent = place["provinceCode"] or place["districtCode"]
    if parent:
        places_by_parent[parent].append(place)
    else:
        independent.append(place)


def place_entry(place):
    return {"c": place["code"], "n": place["name"], "b": sorted(barangays_by_place[place["code"]], key=sort_key)}


output_regions = []
for region in regions:
    parents = [p for p in provinces + districts if p["regionCode"] == region["code"]]
    entries = [
        {"c": parent["code"], "n": parent["name"], "m": [place_entry(p) for p in sorted(places_by_parent[parent["code"]], key=lambda p: sort_key(p["name"]))]}
        for parent in parents
    ]
    entries += [{"c": p["code"], "n": p["name"], "m": [place_entry(p)]} for p in independent if p["regionCode"] == region["code"]]
    output_regions.append({"c": region["code"], "n": region_label(region), "p": sorted(entries, key=lambda e: sort_key(e["n"]))})

counts = {
    "regions": len(output_regions),
    "provinceLevel": sum(len(r["p"]) for r in output_regions),
    "citiesAndMunicipalities": sum(len(p["m"]) for r in output_regions for p in r["p"]),
    "barangays": sum(len(m["b"]) for r in output_regions for p in r["p"] for m in p["m"]),
}
assert counts["citiesAndMunicipalities"] == len(places), counts
assert counts["barangays"] == len(barangays), counts
assert all(m["b"] for r in output_regions for p in r["p"] for m in p["m"]), "a city or municipality has no barangays"

result = {
    "source": "Philippine Standard Geographic Code (PSGC), Philippine Statistics Authority, via https://psgc.gitlab.io/api/",
    "retrieved": retrieved,
    "counts": counts,
    "regions": output_regions,
}
target = Path(__file__).resolve().parents[2] / "src" / "StrayPetsAdoption.Web" / "Data" / "Psgc" / "psgc.json"
target.parent.mkdir(parents=True, exist_ok=True)
target.write_text(json.dumps(result, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
print(target, f"{target.stat().st_size:,} bytes", counts)
