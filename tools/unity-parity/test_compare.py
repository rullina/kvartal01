#!/usr/bin/env python3
"""Test compare.py on synthetic frames with python3 tools/unity-parity/test_compare.py
Requires ImageMagick. Runs without launching either game."""
from check_parity import map_rows
import compare
from pathlib import Path
from unittest.mock import patch

import json
import os
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))


def png(path, color, spot=None):
    cmd = ["convert", "-size", "1024x576", "xc:%s" % color]
    if spot:
        cmd += ["-fill", spot, "-draw", "rectangle 0,0 511,575"]
    subprocess.run(cmd + [path], check=True)


class ReportTextTest(unittest.TestCase):
    def test_english_labels_preserve_legacy_results(self):
        # No external renderer. Exercise the actual report writer, including both threshold edges.
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            g, u, out = root / "g", root / "u", root / "report"
            g.mkdir()
            u.mkdir()
            ids = ["no_unity", "no_godot", "size", "boundary", "pixels", "light"]
            points = root / "points.json"
            points.write_text(json.dumps({"points": [{"id": i} for i in ids]}), encoding="utf-8")
            for name in ids:
                if name != "no_godot":
                    (g / (name + ".png")).touch()
                if name != "no_unity":
                    (u / (name + ".png")).touch()

            def size(path):
                return (4, 2) if Path(path) == u / "size.png" else (2, 2)

            argv = ["compare.py", "--godot", str(g), "--unity", str(u),
                    "--out", str(out), "--points", str(points), "--max-luma", "25"]
            with patch.object(sys, "argv", argv), patch.object(compare, "size_of", size), \
                    patch.object(compare, "diff_percent", side_effect=[40, 40.01, 40]), \
                    patch.object(compare, "luma", side_effect=[.5, .625, .5, .5, .5, .626]), \
                    patch.object(compare, "pair_image"):
                self.assertEqual(compare.main(), 0)
            report = json.loads((out / "report.json").read_text(encoding="utf-8"))
            md = (out / "comment.md").read_text(encoding="utf-8")
            self.assertEqual([r["id"] for r in report], ids)
            self.assertEqual([r["status_en"] for r in report], [
                "Missing Unity frame", "Missing Godot frame", "Size mismatch ((2, 2) vs (4, 2))",
                "Within limits", "Outside limits", "Outside limits"])
            self.assertEqual([r["status"] for r in report], [
                'нет пары (нет Unity-кадра)',
                'нет пары (нет Godot-кадра)',
                'размеры разные: (2, 2) и (4, 2)',
                'в пороге',
                'расходится',
                'расходится'])
            for row in report:
                self.assertIn(row["status_en"], md)
            self.assertIn("Of 6 points, 5 exceed limits or lack a matching frame.", md)


class CompareTest(unittest.TestCase):
    def run_compare(self, g_color, u_color, u_spot=None, missing=False):
        tmp = tempfile.mkdtemp()
        gd, ud, out = (os.path.join(tmp, n) for n in ("g", "u", "out"))
        os.makedirs(gd)
        os.makedirs(ud)
        png(os.path.join(gd, "room_203.png"), g_color)
        if not missing:
            png(os.path.join(ud, "room_203.png"), u_color, u_spot)
        with open(os.path.join(gd, "metrics.json"), "w") as f:
            json.dump({"godot": "4.6.2", "points": [{"id": "room_203", "ms": 10.0, "draws": 100, "prims": 5000}]}, f)
        with open(os.path.join(ud, "metrics.json"), "w") as f:
            json.dump({"unity": "6000.3.30f1", "points": [{"id": "room_203", "ms": 12.0, "draws": 120, "prims": 4000}]}, f)
        r = subprocess.run([sys.executable, "-I", os.path.join(HERE, "compare.py"), "--godot", gd, "--unity", ud,
                            "--out", out], capture_output=True, text=True)
        self.assertEqual(r.returncode, 0, r.stderr)
        with open(os.path.join(out, "report.json")) as f:
            rep = json.load(f)
        with open(os.path.join(out, "comment.md"), encoding="utf-8") as f:
            md = f.read()
        return rep[0], md, out

    def test_legacy_and_english_smoke_markers(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = os.path.join(tmp, "map.md")
            with open(path, "w", encoding="utf-8") as f:
                for i, marker in enumerate(("да", "yes", "—")):
                    f.write(f"| R{i} | {marker} | ok | cmd | test | task | mode | note | state |\n")
            self.assertEqual([row["smoke"] for row in map_rows(path)], [True, True, False])

    def test_identical(self):
        item, md, out = self.run_compare("gray50", "gray50")
        self.assertEqual(item["diff_pct"], 0.0)
        self.assertEqual(item["status"], "в пороге")
        self.assertTrue(os.path.isfile(os.path.join(out, "room_203_pair.jpg")))
        self.assertIn("<!-- kvartal-parity -->", md)
        self.assertIn("Within limits", md)
        self.assertIn("draws 100 → 120 (+20%)", md)

    def test_half_changed_and_dark(self):
        item, md, _ = self.run_compare("gray50", "gray50", "black")
        self.assertIn("Outside limits", md)
        self.assertAlmostEqual(item["diff_pct"], 50.0, delta=1.0)
        self.assertEqual(item["status"], "расходится")

    def test_missing_unity(self):
        item, md, _ = self.run_compare("gray50", "gray50", missing=True)
        self.assertIn("нет Unity-кадра", item["status"])
        self.assertIn("Missing Unity frame", md)


if __name__ == "__main__":
    unittest.main()
