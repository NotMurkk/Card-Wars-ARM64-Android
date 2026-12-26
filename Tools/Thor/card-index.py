"""Export playable cards and next-draw odds for the Thor coin chest.

The default models an empty collection at the computer's local time. Pass
--owned with one current card ID per line, including repeats for extra copies.
--at uses the same local clock as the game. --calendar exports the annual
premium windows starting in that local year. Premium columns report weights
only, since premium chests have their own leader rules and no collection filter.
"""

import argparse
import csv
import json
import math
import re
import xml.etree.ElementTree as ET
from collections import Counter
from datetime import datetime
from pathlib import Path
from typing import NamedTuple


ASSETS = Path(__file__).resolve().parents[2] / "Assets"
REPLAY_YEAR = 2024
FESTIVALS = {"party_halloween": (11, 1), "party_holiday": (12, 26)}


def blueprint(name):
    source = ASSETS / "StreamingAssets" / "Blueprints" / f"db_{name}.json"
    return json.loads(source.read_text(encoding="utf-8-sig"))


def cards():
    names = {}
    for category in ("Names", "Descriptions"):
        xml = ASSETS / "Resources" / "languages" / f"EN_{category}.bytes"
        names.update((node.get("name"), node.text) for node in ET.parse(xml).getroot())

    catalog = {}
    for kind in ("Creature", "Spell", "Building"):
        for card in blueprint(kind + "s"):
            key = card["ID"]
            if not key or key in catalog or key.lower().startswith("leader_"):
                raise ValueError(f"Invalid or duplicate playable card ID {key!r}")
            script = card["ScriptName"]
            if not (ASSETS / "Scripts" / "Assembly-CSharp" / f"{script}.cs").is_file():
                raise ValueError(f"Missing C# script {script!r} for {key}")
            catalog[key] = {
                "Record ID": key,
                "Name": names.get(card["Name"]) or card["Name"],
                "Type": kind,
                "Quality": card.get("Quality", ""),
                "Faction": card.get("Faction", ""),
                "Magic Cost": int(card["Cost"]),
                "Rarity (stars)": int(card["Rarity"]),
                "Floop Cost": card.get("FloopCost", ""),
                "Attack": card.get("ATK", ""),
                "Defense": card.get("DEF", ""),
                "C# script": script,
                "Value 1": card.get("val1", card.get("Val1", "")),
                "Value 2": card.get("val2", card.get("Val2", "")),
            }
    if not catalog:
        raise ValueError("No playable cards found")
    return catalog


def read_owned(path, catalog):
    owned = Counter()
    if path is not None:
        with path.open(encoding="utf-8-sig") as source:
            for number, line in enumerate(source, 1):
                key = line.strip()
                if not key:
                    continue
                if key not in catalog:
                    raise ValueError(f"{path} line {number} needs an exact playable Record ID")
                owned[key] += 1
    return owned


def chest_time(text, zone=None):
    # The original dates include one-digit offsets like -7:00. Convert the
    # historical instant to local wall time before projecting a recurring year.
    text = re.sub(r"([+-])(\d):(\d\d)$", r"\g<1>0\2:\3", text.strip())
    stamp = datetime.strptime(text, "%Y-%m-%d %H:%M %z")
    return stamp.astimezone(zone).replace(tzinfo=None)


class Scheme(NamedTuple):
    start: datetime
    end: datetime
    party: str
    columns: tuple
    premium: bool


def schemes(rows, premium, zone=None):
    result = []
    for row in rows:
        if (row["ChestType"].lower() == "premium") != premium:
            continue
        party = row.get("Party", "")
        start, end = datetime.min, datetime.max
        if row["StartDate"].lower() != "default":
            start = chest_time(row["StartDate"], zone)
            end = chest_time(row["EndDate"], zone)
            if party in FESTIVALS:
                end = max(end, datetime(end.year, *FESTIVALS[party]))
        columns = []
        for i in range(1, 11):
            name = row.get(f"Weight{i}")
            if not name:
                break
            columns.append(name)
        result.append(Scheme(start, end, party, tuple(columns), premium))
    return sorted(result, key=lambda scheme: scheme.end - scheme.start)


def projected_windows(table, year):
    """Replay each premium window by its original *local* start date."""
    if year <= REPLAY_YEAR or year > datetime.max.year:
        return
    for original in table:
        if not original.premium or not original.party:
            continue
        if original.start.year != REPLAY_YEAR or original.start >= original.end:
            continue
        # Obsidian starts in December and ends in January of the next year.
        end_year = year + original.end.year - REPLAY_YEAR
        if end_year <= datetime.max.year:
            yield original._replace(start=original.start.replace(year=year),
                                    end=original.end.replace(year=end_year))


def current_scheme(table, now):
    # GetCurrentScheme checks explicit dates first, shortest duration first.
    default = next((s for s in table if s.start == datetime.min), None)
    if default is None:
        raise ValueError("Missing default chest schedule")
    for s in table:
        if s.start != datetime.min and s.start <= now < s.end:
            return default, s

    # A January promotion temporarily takes priority over December's carryover.
    # Once the shorter promotion ends, any remaining carryover is active again.
    active = (s for year in (now.year - 1, now.year)
              for s in projected_windows(table, year) if s.start <= now < s.end)
    return default, max(active, key=lambda s: s.start, default=default)


def party_columns():
    return {p["ID"]: p["SchemeName"] for p in blueprint("Party")}


def premium_columns(scheme, parties):
    # CWGachaChooseChest calls PickPremium(party.gachaId) for active parties,
    # even when the old schedule's Weight1 disagrees with that party.
    return (parties[scheme.party],) if scheme.party in parties else scheme.columns


def overlap_note(event, other):
    if event == other or event.end <= other.start or other.end <= event.start:
        return ""
    if other.start.year <= REPLAY_YEAR:
        return f"Original {other.party} takes priority until {other.end.isoformat()}."
    earlier, later = sorted((event, other), key=lambda s: s.start)
    end = min(earlier.end, later.end)
    note = (f"{later.party} overrides {earlier.party} from {later.start.isoformat()} "
            f"until {end.isoformat()}.")
    if earlier.end > later.end:
        note += f" {earlier.party} resumes at {end.isoformat()}."
    return note


def calendar_rows(table, parties, year):
    """One row per projected start, including overlaps across the year boundary."""
    windows = sorted(projected_windows(table, year), key=lambda s: s.start)
    adjacent = [s for y in (year - 1, year + 1) for s in projected_windows(table, y)]
    adjacent.extend(s for s in table if s.start != datetime.min and s.end.year >= year)
    for event in windows:
        notes = (overlap_note(event, other) for other in windows + adjacent)
        yield {
            "Party ID": event.party,
            "Weight column": "+".join(premium_columns(event, parties)),
            "Start (local, inclusive)": event.start.isoformat(),
            "End (local, exclusive)": event.end.isoformat(),
            "Overlaps": " ".join(filter(None, notes)),
        }


def weight(row, columns):
    # TFUtils.LoadInt treats empty fields as zero. RecalculateWeights adds
    # columns before discarding nonpositive sums.
    return max(0, sum(math.floor(float(row.get(c) or 0) + 0.5) for c in columns))


def coin_pool(weights, owned):
    """Return eligible weights for a paid draw, falling back only at completion."""
    missing = {key: value for key, value in weights.items() if owned.get(key, 0) == 0}
    return missing or weights


def catalog_rows(catalog, owned, now):
    schedule = blueprint("GachaSchedule")
    normal, active = current_scheme(schemes(schedule, False), now)
    premium, event = current_scheme(schemes(schedule, True), now)
    parties = party_columns()
    columns = premium_columns(event, parties)
    source = {}
    for row in blueprint("GachaWeights"):
        key = row.get("CardID")
        if key in catalog:
            source.setdefault(key, row)  # GachaManager.Load keeps the first row.
    weights = {key: max(1, weight(source.get(key, {}), active.columns)) for key in catalog}
    eligible = coin_pool(weights, owned)
    total = sum(eligible.values())
    for key, card in catalog.items():
        row = source.get(key, {})
        rolls = eligible.get(key, 0)
        yield {
            **card,
            "Base coin weight (raw)": weight(row, normal.columns),
            "Active coin weight": weights[key],
            "Owned copies": owned.get(key, 0),
            "Eligible coin weight": rolls,
            "Eligible pool total": total,
            "Next coin chance (%)": f"{100 * rolls / total:.9f}",
            "Base premium weight": weight(row, premium.columns),
            "Halloween premium weight": weight(row, (parties["party_halloween"],)),
            "Holiday premium weight": weight(row, (parties["party_holiday"],)),
            "Active premium weight": weight(row, columns),
            "Premium event ID": event.party,
            "Active premium columns": "+".join(columns),
            "As of (local)": now.isoformat(timespec="seconds"),
        }


def write_csv(path, rows):
    with path.open("w", encoding="utf-8-sig", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("index", type=Path, help="output CSV path")
    parser.add_argument("--owned", type=Path, help="UTF-8 text file with one current Record ID per line")
    parser.add_argument("--at", "--date", type=datetime.fromisoformat, metavar="YYYY-MM-DD[THH:MM]",
                        help="local game date or timestamp, default now")
    parser.add_argument("--calendar", type=Path, metavar="EVENTS.csv",
                        help="also export projected premium events for the selected year after 2024")
    args = parser.parse_args(argv)
    try:
        paths = [p for p in (args.index, args.owned, args.calendar) if p]
        for i, path in enumerate(paths):
            for previous in paths[:i]:
                if (path.resolve() == previous.resolve() or
                        (path.exists() and previous.exists() and path.samefile(previous))):
                    raise ValueError("The ownership file, card index and calendar must use separate paths")
        for dest in (args.index, args.calendar):
            if dest and (not dest.parent.is_dir() or (dest.exists() and not dest.is_file())):
                raise ValueError(f"Expected a file path in an existing output directory: {dest}")
        now = args.at or datetime.now()
        if now.tzinfo is not None:
            now = now.astimezone().replace(tzinfo=None)
        if args.calendar:
            table = schemes(blueprint("GachaSchedule"), True)
            calendar = list(calendar_rows(table, party_columns(), now.year))
            if not calendar:
                raise ValueError("The annual calendar needs a replay year after 2024")
        catalog = cards()
        owned = read_owned(args.owned, catalog)
        rows = sorted(catalog_rows(catalog, owned, now),
                      key=lambda r: (r["Type"], r["Quality"], r["Name"], r["Record ID"]))
        write_csv(args.index, rows)
        if args.calendar:
            write_csv(args.calendar, calendar)
            print(f"Exported {len(calendar)} premium events starting in {now.year}.")
    except (OSError, ValueError, OverflowError, KeyError, ET.ParseError) as error:
        parser.error(str(error))

    eligible = sum(bool(r["Eligible coin weight"]) for r in rows)
    mode = "complete collection, full pool" if len(owned) == len(rows) else "missing cards only"
    print(f"{len(rows)} playable cards, {len(owned)} owned IDs, {eligible} eligible ({mode})")
    print(f'Coin pool has {rows[0]["Eligible pool total"]} rolls. Premium uses {rows[0]["Active premium columns"]}.')


if __name__ == "__main__":
    main()
