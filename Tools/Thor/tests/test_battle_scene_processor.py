"""Audit the exact BattleScene revision before enabling build-copy cleanup.

Run from the checkout with python -B -m unittest discover -s Tools/Thor/tests.
This reads source text only. No Unity scenes or prefabs are opened in the editor.
"""
import hashlib
import re
import unittest
from collections import Counter
from pathlib import Path


ASSETS = Path(__file__).resolve().parents[3] / "Assets"
SCENE = ASSETS / "Scene/_hirez/Scenes/BattleScene.unity"
PROCESSOR = ASSETS / "Editor/ThorBattleSceneProcessor.cs"
EMPTY = """MonoBehaviour:
  m_ObjectHideFlags: 0
  m_PrefabParentObject: {fileID: 0}
  m_PrefabInternal: {fileID: 0}
  m_GameObject: {fileID: OWNER}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 0}
  m_Name:
  m_EditorClassIdentifier:"""


def audited_slots(text):
    parts = re.split(r"^--- !u!\d+ &(\d+)\n", text, flags=re.MULTILINE)
    records = dict(zip(parts[1::2], parts[2::2]))
    incoming = Counter(re.findall(r"\{fileID: (\d+)[,}]", text))

    def path(owner):
        names = []
        while owner != "0":
            game_object = records[owner]
            names.append(re.search(r"^  m_Name: (.*)$", game_object, re.MULTILINE)[1])
            transform = re.search(r"  - component: \{fileID: (\d+)\}", game_object)[1]
            parent = re.search(r"  m_Father: \{fileID: (\d+)\}", records[transform])[1]
            if parent == "0":
                break
            owner = re.search(r"  m_GameObject: \{fileID: (\d+)\}", records[parent])[1]
        return "/".join(reversed(names))

    slots = {}
    for slot, record in records.items():
        if "  m_Script: {fileID: 0}" not in record:
            continue
        owner = re.search(r"  m_GameObject: \{fileID: (\d+)\}", record)[1]
        name = path(owner)
        actual = "\n".join(line.rstrip() for line in record.splitlines())
        if actual != EMPTY.replace("OWNER", owner):
            raise ValueError(f"Unreviewed state in {name}")
        components = re.findall(r"  - component: \{fileID: (\d+)\}", records[owner])
        if incoming[slot] != 1 or slot not in components or name in slots:
            raise ValueError(f"Unexpected component reference in {name}")
        slots[name] = components.index(slot)
    return slots


class BattleSceneProcessorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.scene = SCENE.read_text(encoding="utf-8-sig")

    def test_audited_revision_matches_processor(self):
        processor = PROCESSOR.read_text(encoding="utf-8-sig")
        pin = re.search(r'const string AuditedScene = "([0-9a-f]{64})";', processor)[1]
        self.assertEqual(hashlib.sha256(self.scene.encode()).hexdigest(), pin)

    def test_only_unreferenced_stateless_slots_are_targeted(self):
        expected = {"Battle UI Panel/_E_Back/BackButton": 3}
        for pack in range(2, 7):
            for star in range(3, 7):
                expected[f"Battle UI Panel/P/R_MarketGems/Gems_{pack}/Stars/Star_{star}"] = 2
        self.assertEqual(audited_slots(self.scene), expected)

    def test_serialized_state_or_incoming_link_rejects_cleanup(self):
        marker = "  m_Script: {fileID: 0}"
        changed = self.scene.replace(marker, marker + "\n  keepThisField: 42", 1)
        with self.assertRaisesRegex(ValueError, "Unreviewed state"):
            audited_slots(changed)
        owner = self.scene[:self.scene.index(marker)].rsplit("--- !u!114 &", 1)[1].splitlines()[0]
        linked = self.scene + f"  anotherReference: {{fileID: {owner}}}\n"
        with self.assertRaisesRegex(ValueError, "Unexpected component reference"):
            audited_slots(linked)


if __name__ == "__main__":
    unittest.main()
