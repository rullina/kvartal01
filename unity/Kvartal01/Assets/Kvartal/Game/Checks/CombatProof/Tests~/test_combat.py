"""Synthetic log and launcher rejection tests only. Never launch a Player."""
import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from combat import run, verify


SHA = "1" * 40
BOOT = f"""KV-PLAYABLE START mode=normal scene=CourtyardNiva sha={SHA}
KV-GAME START sha={SHA} scene=CourtyardNiva"""
LOG = f"""{BOOT}
KV-MISSION START scene=8 checkpoint=0 line=False
KV-COMBAT START sha={SHA}
""" + "".join(f"KV-COMBAT BLOCK shots={i} wall={125 - i * 25} crate=75 scene=8\n"
              for i in range(1, 6)) + f"""KV-COMBAT CLEAR shots=6 crate=50 scene=8
KV-COMBAT HIT receiver=foot hp=90 lost=10 deaths=0 dot=1.0000 scene=8
KV-COMBAT HIT receiver=foot hp=0 lost=90 deaths=1 dot=1.0000 scene=8
KV-MISSION RELOAD checkpoint=0 backup=False
KV-RANGE RESET run=- scene=8 gen=1
KV-COMBAT RESTART mode=automatic elapsed=3.983 checkpoint=0 scene=8
{BOOT}
KV-MISSION RESTORE scene=-9 checkpoint=0 line=False
KV-MISSION ADVANCE scene=-9 checkpoint=1 line=False
KV-COMBAT SEAT metres=5.36 samples=75 checkpoint=1 scene=-9
KV-COMBAT PANEL hp=100 scene=-9
KV-COMBAT HIT receiver=window hp=90 lost=10 deaths=0 dot=1.0000 scene=-9
KV-COMBAT HIT receiver=window hp=0 lost=90 deaths=1 dot=1.0000 scene=-9
KV-MISSION RELOAD checkpoint=1 backup=False
KV-RANGE RESET run=- scene=-9 gen=2
KV-COMBAT RESTART mode=manual elapsed=1.133 checkpoint=1 scene=-9
{BOOT}
KV-MISSION RESTORE scene=10 checkpoint=1 line=False
KV-COMBAT PASS sha={SHA} bindings=3
"""


class CombatTests(unittest.TestCase):
    def test_valid_log(self):
        verify(LOG.replace("\n", "\r\n"), SHA)

    def test_missing_evidence(self):
        lines = LOG.splitlines()
        for i, line in enumerate(lines):
            with self.subTest(line=line), self.assertRaises(ValueError):
                verify("\n".join(lines[:i] + lines[i + 1:]), SHA)

    def test_contradictions(self):
        for old, bad in [
            ("mode=normal", "mode=smoke"), (SHA, "2" * 40), ("scene=10", "scene=8"),
            ("crate=75", "crate=74"), ("crate=50", "crate=75"), ("wall=100", "wall=125"),
            ("shots=6", "shots=7"), ("dot=1", "dot=-1"), ("lost=90", "lost=120"),
            ("deaths=1", "deaths=2"), ("elapsed=1.133", "elapsed=0.999"),
            ("elapsed=3.983", "elapsed=8.00"), ("window", "foot"), ("samples=75", "samples=1"),
            ("metres=5.36", "metres=0.00"), ("PANEL hp=100", "PANEL hp=90"),
            ("RELOAD checkpoint=1", "RELOAD checkpoint=0"), ("bindings=3", "bindings=2"),
            ("KV-RANGE RESET", "KV-RANGE RESET run=- scene=8 gen=1\nKV-RANGE RESET"),
        ]:
            self.assertIn(old, LOG)
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                verify(LOG.replace(old, bad, 1), SHA)
        for extra in ("KV-COMBAT FAIL", "NullReferenceException: error", "Assertion failed", "Crash!!!",
                      "Non-Legacy animations cannot be sampled outside the Editor"):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                verify(LOG + extra, SHA)

    @patch.dict(os.environ, KVARTAL_ROUTE_TRACE="1", KVARTAL_M4_FRAMES="1")
    @patch("combat.subprocess.run")
    def test_isolated_launcher(self, process):
        with TemporaryDirectory() as directory:
            root = Path(directory)
            exe = root / "Kvartal01.exe"
            exe.touch()
            process.return_value.returncode = 2
            with self.assertRaisesRegex(ValueError, "Player exit 2"):
                run(exe, root, SHA)
            args, options = process.call_args
            self.assertEqual(args[0][1], "-kvCombatProof")
            self.assertEqual(options["timeout"], 180)
            self.assertNotIn("KVARTAL_ROUTE_TRACE", options["env"])
            self.assertNotIn("KVARTAL_M4_FRAMES", options["env"])
            folder = Path(options["env"]["KVARTAL_SETTINGS_DIR"])
            self.assertEqual(folder.parent, root)
            self.assertRegex(folder.name, r"^[0-9a-f]{32}$")
            self.assertEqual(Path(args[0][-1]), folder / "combat.log")


if __name__ == "__main__":
    unittest.main()
