import subprocess
import sys
import unittest
from pathlib import Path


TOOL = Path(__file__).resolve().parents[2] / "tools/compare_card.py"


def compare(card):
    return subprocess.run([sys.executable, "-I", "-B", str(TOOL), card], capture_output=True, text=True)


class CompareCardTests(unittest.TestCase):
    def test_stats_change_without_recipe_change(self):
        result = compare("EX1_095")
        self.assertEqual(result.returncode, 0)
        self.assertIn("changes since classic-2014: none", result.stdout)
        self.assertIn('changes since curse-of-naxxramas: stats.cost: "5" -> "6"', result.stdout)

    def test_changed_facts_and_encounter_only_card(self):
        power = compare("DS1h_292")
        self.assertEqual(power.returncode, 0)
        self.assertIn('facts.effect: "damage-enemy-hero" -> "gvg-steady-shot"', power.stdout)
        encounter = compare("NAX2_01")
        self.assertEqual(encounter.returncode, 0)
        self.assertIn("curse-of-naxxramas.encounters.json:", encounter.stdout)
        self.assertIn("changes since classic-2014: card added", encounter.stdout)
        self.assertIn("changes since curse-of-naxxramas: card removed", encounter.stdout)

    def test_unknown_id(self):
        result = compare("missing-fixture")
        self.assertEqual(result.returncode, 1)
        self.assertIn("absent", result.stdout)
