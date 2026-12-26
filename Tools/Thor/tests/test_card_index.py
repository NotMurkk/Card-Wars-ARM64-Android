"""Run with python -B -m unittest discover -s Tools/Thor/tests."""
import csv
import io
import runpy
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from datetime import datetime, timedelta, timezone
from pathlib import Path


index = runpy.run_path(str(Path(__file__).resolve().parents[1] / "card-index.py"))


class CardIndexTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.catalog = index["cards"]()
        cls.source = {row["CardID"]: row for row in index["blueprint"]("GachaWeights")}

    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.output = Path(directory.name) / "index.csv"
        self.owned = self.output.with_name("owned.txt")

    def export(self, *options):
        with redirect_stdout(io.StringIO()):
            index["main"]([str(self.output), *map(str, options)])
        with self.output.open(encoding="utf-8-sig", newline="") as exported:
            rows = list(csv.DictReader(exported))
        self.assertEqual(len(rows), len(self.catalog))
        return {row["Record ID"]: row for row in rows}

    def test_positional_export_preserves_cost_rarity_and_absent_floop(self):
        rows = self.export()
        self.assertEqual(set(rows), set(self.catalog))
        self.assertEqual({r["Type"] for r in rows.values()}, {"Creature", "Spell", "Building"})
        knight = rows["Creature_BL_LogKnight"]
        self.assertEqual((knight["Magic Cost"], knight["Rarity (stars)"], knight["Floop Cost"]), ("0", "5", "2"))
        self.assertEqual(rows["Building_BlueCastle"]["Floop Cost"], "")
        self.assertTrue(all(r["Name"] and not r["Name"].startswith("!!") for r in rows.values()))

    def test_complete_collection_then_sell_one_and_last_copy(self):
        key = next(iter(self.catalog))
        self.owned.write_text("\n".join([*self.catalog, key]), encoding="utf-8-sig")
        full = self.export("--owned", self.owned)
        self.assertEqual(full[key]["Owned copies"], "2")
        self.assertTrue(all(r["Eligible coin weight"] == r["Active coin weight"] for r in full.values()))
        self.owned.write_text("\n".join(self.catalog), encoding="utf-8")
        self.assertEqual(self.export("--owned", self.owned)[key]["Next coin chance (%)"],
                         full[key]["Next coin chance (%)"])
        self.owned.write_text("\n".join(k for k in self.catalog if k != key), encoding="utf-8")
        sold = self.export("--owned", self.owned)
        self.assertEqual(float(sold[key]["Next coin chance (%)"]), 100)
        self.assertTrue(all(int(r["Eligible coin weight"]) == 0 for k, r in sold.items() if k != key))

    def test_weights_are_renormalized_over_missing_ids(self):
        raw = {k: int(self.source.get(k, {}).get("NormalChestWeight") or 0) for k in self.catalog}
        heavy, rare = max(raw, key=raw.get), min(raw, key=raw.get)
        self.assertEqual(raw[rare], 0)
        self.owned.write_text("\n".join(set(raw) - {heavy, rare}), encoding="utf-8")
        rows = self.export("--owned", self.owned)
        self.assertEqual(int(rows[rare]["Eligible coin weight"]), 1)
        self.assertEqual(int(rows[heavy]["Eligible pool total"]), raw[heavy] + 1)
        self.assertAlmostEqual(float(rows[rare]["Next coin chance (%)"]), 100 / (raw[heavy] + 1))
        self.assertAlmostEqual(sum(float(r["Next coin chance (%)"]) for r in rows.values()), 100)

    def test_recurring_premium_events_leave_coin_weights_unchanged(self):
        for date, column in [("2026-10-31", "HalloweenCarnival"), ("2026-12-25", "HolidayCarnival"),
                             ("2026-12-26", "PremiumChestWeight")]:
            with self.subTest(date=date):
                rows = self.export("--at", date)
                for key, row in rows.items():
                    raw = self.source.get(key, {})
                    self.assertEqual(row["Active premium columns"], column)
                    self.assertEqual(int(row["Active premium weight"]), int(raw.get(column) or 0))
                    self.assertEqual(int(row["Active coin weight"]), max(1, int(raw.get("NormalChestWeight") or 0)))

    def test_every_party_keeps_coin_weights_and_uses_mapped_premium_weights(self):
        table = index["schemes"](index["blueprint"]("GachaSchedule"), True)
        parties = {p["ID"]: p["SchemeName"] for p in index["blueprint"]("Party")}
        for event in index["projected_windows"](table, 2026):
            with self.subTest(start=event.start, party=event.party):
                column = parties[event.party]
                for row in index["catalog_rows"](self.catalog, {}, event.start):
                    raw = self.source.get(row["Record ID"], {})
                    self.assertEqual(row["Active premium columns"], column)
                    self.assertEqual(row["Active premium weight"], int(raw.get(column) or 0))
                    self.assertEqual(row["Active coin weight"], max(1, int(raw.get("NormalChestWeight") or 0)))

    def test_party_mapping_overrides_conflicting_schedule_column(self):
        # Weight1 for these windows is reversed in the legacy schedule.
        for year in (2024, 2026, 2027):
            for date, column in [("10-08", "RareCarnival"), ("04-02", "SandCarnival")]:
                with self.subTest(year=year, date=date):
                    rows = self.export("--date", f"{year}-{date}T12:00")
                    self.assertEqual({r["Active premium columns"] for r in rows.values()}, {column})
                    for key, row in rows.items():
                        self.assertEqual(int(row["Active premium weight"]), int(self.source.get(key, {}).get(column) or 0))

    def test_calendar_exports_all_starts_and_cross_year_overlaps(self):
        calendar = self.output.with_name("events.csv")
        parties = {p["ID"]: p["SchemeName"] for p in index["blueprint"]("Party")}
        for year in (2026, 2027):
            with self.subTest(year=year):
                self.export("--at", f"{year}-01-01", "--calendar", calendar)
                with calendar.open(encoding="utf-8-sig", newline="") as file:
                    rows = list(csv.DictReader(file))
                self.assertEqual(len(rows), 27)
                starts = [datetime.fromisoformat(row["Start (local, inclusive)"]) for row in rows]
                ends = [datetime.fromisoformat(row["End (local, exclusive)"]) for row in rows]
                self.assertEqual(starts, sorted(set(starts)))
                self.assertEqual({start.year for start in starts}, {year})
                self.assertEqual(ends[-1].year, year + 1)
                self.assertTrue(all(a < b for a, b in zip(starts, ends)))
                for row in rows:
                    self.assertEqual(row["Weight column"], parties[row["Party ID"]])
                overlap = [row for row in rows if row["Overlaps"]]
                self.assertEqual([row["Party ID"] for row in overlap], ["party_swamp", "party_rare", "party_obsidian"])
                self.assertIn("party_obsidian resumes", overlap[0]["Overlaps"])
                self.assertNotIn("resumes", overlap[1]["Overlaps"])
                self.assertIn("party_swamp", overlap[2]["Overlaps"])
                self.assertIn("party_rare", overlap[2]["Overlaps"])
                self.assertIn(f"{year + 1}-01", overlap[2]["Overlaps"])

    def test_all_projected_boundaries_across_time_zones(self):
        schedule = index["blueprint"]("GachaSchedule")
        delta = timedelta(microseconds=1)
        for offset in (-12, -7, -5, 0, 1, 5.5, 14):
            zone = timezone(timedelta(hours=offset))
            table = index["schemes"](schedule, True, zone)
            originals = sorted((s for s in table if s.start.year == 2024), key=lambda s: s.start)
            self.assertEqual(len(originals), 27)
            self.assertEqual(originals[0].start, datetime(2024, 1, 14, 16) + timedelta(hours=offset + 7))
            self.assertEqual(originals[-2].end, datetime(2024, 12, 26))
            for year in (2026, 2027):
                events = sorted(index["projected_windows"](table, year), key=lambda s: s.start)
                self.assertEqual(len(events), 27)
                for event, original in zip(events, originals):
                    with self.subTest(offset=offset, start=event.start, party=event.party):
                        self.assertEqual(event.start, original.start.replace(year=year))
                        self.assertEqual(event.end, original.end.replace(year=year + original.end.year - 2024))
                        self.assertEqual(event.party, original.party)
                        current = index["current_scheme"]
                        self.assertNotEqual(current(table, event.start - delta)[1], event)
                        self.assertEqual(current(table, event.start)[1], event)
                        if event.end.year == year:
                            self.assertEqual(current(table, event.end - delta)[1], event)
                        else:
                            self.assertEqual(current(table, event.end - delta)[1].party, "party_rare")
                        self.assertNotEqual(current(table, event.end)[1], event)

    def test_original_priority_and_january_handoffs(self):
        zone = timezone(timedelta(hours=-7))
        table = index["schemes"](index["blueprint"]("GachaSchedule"), True, zone)
        for instant, party in [
            ("2025-01-15", "party_obsidian"),      # Last explicit window outranks a replay.
            ("2025-01-28T23:59", "party_obsidian"),
            ("2025-01-29", "party_rare"),
            ("2026-01-14T15:59", "party_obsidian"),
            ("2026-01-14T16:00", "party_swamp"),
            ("2026-01-17", "party_obsidian"),
            ("2026-01-28T15:59", "party_obsidian"),
            ("2026-01-28T16:00", "party_rare"),
            ("2026-01-29", "party_rare"),
            ("2026-01-31", ""),
            ("2026-10-28T16:00", "party_halloween"),
            ("2026-11-06", ""),
            ("2026-12-25T23:59", "party_holiday"),
            ("2026-12-26", ""),
            ("2026-12-26T16:00", "party_obsidian"),
        ]:
            with self.subTest(instant=instant):
                self.assertEqual(index["current_scheme"](table, datetime.fromisoformat(instant))[1].party, party)

    def test_only_dated_premium_parties_repeat(self):
        source = next(r for r in index["blueprint"]("GachaSchedule") if r["StartDate"].startswith("2024-"))
        for row, premium in [(dict(source, ChestType="Normal"), False), (dict(source, Party=""), True)]:
            self.assertFalse(list(index["projected_windows"](index["schemes"]([row], premium), 2026)))

    def test_invalid_input_does_not_overwrite_output_or_owned_file(self):
        self.output.write_text("keep", encoding="utf-8")
        for value in ("unknown", "Leader_Jake", "creature_pig"):
            self.owned.write_text(value, encoding="utf-8")
            with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                self.export("--owned", self.owned)
        card = next(iter(self.catalog))
        self.owned.write_text(card, encoding="utf-8")
        for options in [
            ("--at", "2026-02-30"),
            ("--owned", self.output),
            ("--owned", self.output.with_suffix(".absent")),
            ("--calendar", self.output),
            ("--calendar", self.output.parent),
            ("--calendar", self.output.parent / "absent" / "events.csv"),
            ("--calendar", self.owned, "--owned", self.owned),
            ("--calendar", self.output.with_name("calendar.csv"), "--at", "2024-01-01"),
        ]:
            with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                self.export(*options)
        self.assertEqual(self.output.read_text(encoding="utf-8"), "keep")
        self.assertEqual(self.owned.read_text(encoding="utf-8"), card)


if __name__ == "__main__":
    unittest.main()
