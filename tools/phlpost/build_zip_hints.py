"""
Builds the ZIP code hints behind the address forms (src/StrayPetsAdoption.Web/Data/Psgc/phlpost-zip.json) from the
PHLPost ZIP Code Locator, https://phlpost.gov.ph/zip-code-locator/ ("All content is in the public domain unless
otherwise stated", Philippine Postal Corporation).

Save that page (File > Save page as, HTML only), then run, from the repository folder:

    python tools/phlpost/build_zip_hints.py <saved page.html> <retrieved date, e.g. 2026-12-18>

It writes two files:
- tools/phlpost/zip-code-locator.csv: the locator's table, row for row and as published (typos included), so a
  refresh shows up as a readable diff.
- src/StrayPetsAdoption.Web/Data/Psgc/phlpost-zip.json: the hints, keyed by PSGC city/municipality code.

Matching to the PSGC list (Data/Psgc/psgc.json) is strict on purpose: a row is used only when its province AND its
city or municipality name match one PSGC place. Matching on the city name alone gave wrong hints (the locator's
"Samal, Davao del Norte" matched Samal, Bataan), so rows that do not match exactly are left out rather than guessed.
Names are compared ignoring case, accents, punctuation, "City"/"City of" and Sta./Sto./Gen. abbreviations.
ALIASES fixes the locator's plain misspellings; each one must name a real PSGC place in that province or the build
fails. The locator lists cities and municipalities (and some areas with their own ZIP code, which have no PSGC
place and are skipped), so hints are per city or municipality, never per barangay.
"""
import csv
import json
import re
import sys
import unicodedata
from collections import defaultdict
from html.parser import HTMLParser
from pathlib import Path

SOURCE_URL = "https://phlpost.gov.ph/zip-code-locator/"
ROOT = Path(__file__).resolve().parents[2]
PSGC = ROOT / "src/StrayPetsAdoption.Web/Data/Psgc/psgc.json"
SNAPSHOT = ROOT / "tools/phlpost/zip-code-locator.csv"
OUTPUT = ROOT / "src/StrayPetsAdoption.Web/Data/Psgc/phlpost-zip.json"

# (province as on the locator, city/municipality as on the locator) -> PSGC city/municipality name in that province.
ALIASES = {
    ("Laguna", "Caluan"): "Calauan",
    ("Nueva Ecija", "Carrangalan"): "Carranglan",
    ("Nueva Ecija", "Talugtog"): "Talugtug",
    ("Nueva Ecija", "Gen. M. Natividad"): "General Mamerto Natividad",
    ("Quezon", "Polilio"): "Polillo",
    ("Occidental Mindoro", "Palauan"): "Paluan",
    ("Palawan", "Batazara"): "Bataraza",
    ("Sultan Kudarat", "Pres. Quirino"): "President Quirino",
    ("Cotabato (North)", "Pre. Roxas"): "President Roxas",
    ("Surigao Del Sur", "Cortez"): "Cortes",
    ("Cavite", "Trece Martirez City"): "City of Trece Martires",
    ("Davao Oriental", "Gov. Generoso"): "Governor Generoso",
    ("Batangas", "Mataas na Kahoy"): "Mataasnakahoy",
    ("Misamis Occidental", "Ozamis City"): "Ozamiz City",
    ("Isabela", "Naguillan"): "Naguilian",
    ("Davao Del Norte", "Samal"): "Island Garden City of Samal",
}


class TableParser(HTMLParser):
    """Collects the text of every table cell, row by row. Reads markup only; nothing in the page is run."""

    def __init__(self):
        super().__init__()
        self.rows, self._row, self._cell = [], None, None

    def handle_starttag(self, tag, attrs):
        if tag == "tr":
            self._row = []
        elif tag in ("td", "th") and self._row is not None:
            self._cell = []

    def handle_endtag(self, tag):
        if tag in ("td", "th") and self._cell is not None:
            self._row.append(" ".join("".join(self._cell).split()))
            self._cell = None
        elif tag == "tr" and self._row is not None:
            self.rows.append(self._row)
            self._row = None

    def handle_data(self, data):
        if self._cell is not None:
            self._cell.append(data)


def norm(name):
    text = unicodedata.normalize("NFKD", name).encode("ascii", "ignore").decode().lower()
    text = re.sub(r"\(.*?\)", " ", text)
    text = re.sub(r"\bcity of\b|\bcity\b", " ", text)
    text = re.sub(r"\bsta\.?(?=\s|$)", "santa", text)
    text = re.sub(r"\bsto\.?(?=\s|$)", "santo", text)
    text = re.sub(r"\bgen\.?(?=\s|$)", "general", text)
    return " ".join(re.sub(r"[^a-z0-9]+", " ", text).split())


def main(page, retrieved):
    parser = TableParser()
    parser.feed(Path(page).read_text(encoding="utf-8"))
    rows = [r for r in parser.rows if len(r) == 4 and r[0] != "Region"]
    if len(rows) < 100:
        sys.exit(f"Only {len(rows)} table rows found: is this the saved ZIP Code Locator page?")

    with SNAPSHOT.open("w", encoding="utf-8", newline="") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow(["Region", "Province", "City/Municipality", "ZIP Code"])
        writer.writerows(rows)

    psgc = json.loads(PSGC.read_text(encoding="utf-8"))
    places = defaultdict(list)  # (province, city) -> [(code, province name, city name)]
    for region in psgc["regions"]:
        for province in region["p"]:
            for city in province["m"]:
                places[(norm(province["n"]), norm(city["n"]))].append((city["c"], province["n"], city["n"]))

    for (province, city), target in ALIASES.items():
        if len(places.get((norm(province), norm(target)), [])) != 1:
            sys.exit(f"Alias {province} / {city} -> {target}: no single PSGC place of that name in that province.")

    hints, skipped = {}, []
    for region, province, city, zip_code in rows:
        if not re.fullmatch(r"\d{4}", zip_code):
            skipped.append((province, city, zip_code, "not a 4-digit ZIP code"))
            continue
        name = ALIASES.get((province, city), city)
        match = places.get((norm(province), norm(name)), [])
        if len(match) != 1:
            skipped.append((province, city, zip_code, "no single PSGC place with this province and name"))
            continue
        code, province_name, city_name = match[0]
        entry = hints.setdefault(code, {"p": province_name, "m": city_name, "z": []})
        if zip_code not in entry["z"]:
            entry["z"].append(zip_code)

    output = {
        "source": f"PHLPost ZIP Code Locator, Philippine Postal Corporation, {SOURCE_URL} (public domain unless otherwise stated)",
        "retrieved": retrieved,
        "counts": {"locatorRows": len(rows), "places": len(hints), "skippedRows": len(skipped)},
        "places": {code: hints[code] for code in sorted(hints)},
    }
    OUTPUT.write_text(json.dumps(output, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")

    print(f"{len(rows)} locator rows -> {len(hints)} places with a ZIP code hint; {len(skipped)} rows skipped:")
    for province, city, zip_code, reason in skipped:
        print(f"  {province} | {city} | {zip_code}: {reason}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
