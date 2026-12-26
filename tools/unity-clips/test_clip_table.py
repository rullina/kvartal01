#!/usr/bin/env python3
"""Run clip table tests without Godot using python3 tools/unity-clips/test_clip_table.py"""
import copy
import csv
import io
import json
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(__file__))
import clip_table as ct  # noqa: E402


def load():
    with open(ct.VECTORS, encoding="utf-8") as f:
        return json.load(f)


class ClipTableTests(unittest.TestCase):
    def test_repo_is_consistent(self):
        rows, problems = ct.build(load())
        self.assertEqual(problems, [])
        self.assertEqual(len(rows), 57)
        self.assertEqual(sum(r["status"] == "unused" for r in rows), 10)
        self.assertEqual(ct.main(["x", "check"]), 0)

    def test_string_scanner_skips_comments_and_escapes(self):
        got = ct.gd_strings('var a = "rb/x" # "cb/no"\nvar b = \'q\\\'w\'  \n# "cb/also_no"\n')
        self.assertEqual(got, [(1, "rb/x"), (2, "q'w")])

    def test_missing_clip_is_reported(self):
        vec = load()
        vec["libs"]["cb"]["clips"] = [c for c in vec["libs"]["cb"]["clips"] if c["name"] != "ar_aim"]
        _, problems = ct.build(vec)
        self.assertTrue(any("cb/ar_aim" in p for p in problems), problems)

    def test_missing_runtime_clips_list_all_consumers_in_english(self):
        vec = load()
        missing = {
            "cb/death_c": "actor (death)",
            "cb/hit_chest": "actor (hit reaction)",
            "cb/sprint": "Police_Male_02 (player body)",
            "crowd/m_idle_nervous_01": "Male_Adult_01 (crowd)",
        }
        users = ct.observed(vec)
        for ref in missing:
            lib, name = ref.split("/")
            clips = vec["libs"]["rb" if lib == "crowd" else lib]["clips"]
            clips[:] = [c for c in clips if c["name"] != name]
        _, problems = ct.build(vec)
        for ref, role in missing.items():
            with self.subTest(clip=ref):
                prefix = "code selects missing clip " + ref + " "
                message, = [p for p in problems if p.startswith(prefix)]
                self.assertIn(role, message)
                self.assertNotRegex(message, r"[А-Яа-яЁё]")
                for user in users[ref]:
                    self.assertIn(user.split(" (")[0], message)

    def test_unknown_consumer_labels_survive_display(self):
        for label in ("CustomModel", "CustomModel (new role)", "Model (v2) (unknown)"):
            self.assertEqual(ct._display_user(label), label)

    def test_consumer_roles_round_trip(self):
        rows, problems = ct.build(load())
        self.assertEqual(problems, [])
        english = ct.to_csv(rows)
        parsed = list(csv.DictReader(io.StringIO(english)))
        self.assertEqual(ct.to_csv(parsed), english)
        self.assertEqual(ct.to_md(parsed, load()), ct.to_md(rows, load()))
        self.assertNotRegex(english, r"[\u0400-\u04ff]")
        # Emulate an old export and a mixed export from a partial migration.
        legacy = english
        for old, new in ct._ROLE_NAMES.items():
            self.assertIn("(" + new + ")", english)
            legacy = legacy.replace("(" + new + ")", "(" + old + ")")
            before = list(csv.DictReader(io.StringIO(legacy)))
            self.assertEqual(ct.to_csv(before), english)
            self.assertEqual(ct.to_md(before, load()), ct.to_md(rows, load()))
        self.assertEqual(ct.to_csv([{"used_by": "Model (other); A (v2) (unknown)"}]),
                         "used_by\nModel (other); A (v2) (unknown)\n")

    def test_lost_dynamic_clip_is_reported(self):
        vec = load()
        # Simulate dropping death_d from selection by removing it from the exported list.
        vec["deaths"] = [d for d in vec["deaths"] if d[3] != "death_d"]
        _, problems = ct.build(vec)
        self.assertTrue(any("death_d" in p for p in problems), problems)

    def test_new_animation_consumer_is_reported(self):
        saved = dict(ct.CONSUMERS)
        try:
            del ct.CONSUMERS["scripts/arrival/audience.gd"]
            _, problems = ct.build(load())
        finally:
            ct.CONSUMERS.clear()
            ct.CONSUMERS.update(saved)
        self.assertTrue(any("audience.gd" in p and "new animation script" in p for p in problems), problems)

    def test_unexpected_name_assembly_is_reported(self):
        saved = list(ct.DYNAMIC)
        try:
            ct.DYNAMIC.pop(0)
            _, problems = ct.build(load())
        finally:
            ct.DYNAMIC[:] = saved
        self.assertTrue(any("new dynamic clip name" in p for p in problems), problems)

    def test_unity_names_are_unique_and_valid(self):
        rows, _ = ct.build(load())
        names = [r["unity_name"] for r in rows]
        self.assertEqual(len(names), len(set(names)))
        for n in names:
            self.assertRegex(n, ct.UNITY_NAME_OK)


if __name__ == "__main__":
    unittest.main()
