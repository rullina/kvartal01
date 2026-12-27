#!/usr/bin/env python3
"""Test check_repo.py in a temporary Git repository with python3 tools/unity-ci/test_check_repo.py."""
import contextlib
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
import warnings

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_repo  # noqa: E402

warnings.simplefilter("ignore", ResourceWarning)  # Temporary directories are cleaned up on exit.

SETTINGS = """EditorBuildSettings:
  m_Scenes:
  - enabled: 1
    path: Assets/Main.unity
    guid: abc
  - enabled: 0
    path: Assets/Off.unity
    guid: def
"""


class Repo:
    def __init__(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = self.tmp.name
        subprocess.run(["git", "init", "-q"], cwd=self.root, check=True)

    def put(self, rel, data=""):
        full = os.path.join(self.root, rel)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "wb") as f:
            f.write(data if isinstance(data, bytes) else data.encode())

    def add(self):
        subprocess.run(["git", "add", "-A", "-f"], cwd=self.root, check=True)

    def run(self, fn, *a, **kw):
        self.add()
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            rc = fn(self.root, *a, **kw)
        return rc, buf.getvalue()


def unity_project(r, base="unity/Kvartal01", tests=False):
    r.put(base + "/ProjectSettings/ProjectVersion.txt", "m_EditorVersion: 6000.3.30f1\nm_EditorVersionWithRevision: 6000.3.30f1 (x)\n")
    r.put(base + "/ProjectSettings/EditorBuildSettings.asset", SETTINGS)
    r.put(base + "/Assets/A.cs", "class A {}")
    r.put(base + "/Assets/A.cs.meta", "guid: 1")
    if tests:
        r.put(base + "/Assets/Tests/T.asmdef", '{"references":["UnityEngine.TestRunner"]}')
        r.put(base + "/Assets/Tests/T.asmdef.meta", "guid: 2")
        r.put(base + "/Assets/Tests.meta", "guid: 3")


class GuardTests(unittest.TestCase):
    def test_clean_repo_passes(self):
        r = Repo()
        unity_project(r)
        r.put("README.md", "x")
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 0, out)

    def test_big_file_fails(self):
        r = Repo()
        r.put("assets/big.bin", b"\0" * (check_repo.MAX_BYTES + 1))
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 1)
        self.assertIn("over 50 MB", out)

    def test_exactly_limit_passes(self):
        r = Repo()
        r.put("assets/edge.bin", b"\0" * check_repo.MAX_BYTES)
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 0, out)
        self.assertIn("over 25 MB", out)  # warning

    def test_build_formats_are_allowed(self):
        r = Repo()
        for p in ("builds/windows/Kvartal01.exe", "x/game.pck", "dist/a.zip", "exports/a.tpz"):
            r.put(p, "x")
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 0, out)

    def test_godot_import_cache_is_forbidden(self):
        r = Repo()
        r.put(".godot/imported/a", "x")
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 1, out)
        self.assertIn(".godot/imported/a", out)

    def test_generated_dirs_in_unity_tree(self):
        r = Repo()
        unity_project(r)
        r.put("unity/Kvartal01/Library/a.bin", "x")
        r.put("unity/Kvartal01/Tests~/AI/obj/project.assets.json", "x")
        r.put("unity/Kvartal01/Kvartal01.csproj", "x")
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 1)
        self.assertEqual(out.count("::error"), 3, out)

    def test_bin_outside_unity_is_fine(self):
        r = Repo()
        r.put("tools/bin/tool.sh", "x")
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 0, out)

    def test_missing_meta_warns_then_fails_strict(self):
        r = Repo()
        unity_project(r)
        r.put("unity/Kvartal01/Assets/B.cs", "class B {}")
        rc, out = r.run(check_repo.guard)
        self.assertEqual(rc, 0)
        self.assertIn("::warning file=unity/Kvartal01/Assets/B.cs::missing .meta", out)
        rc, out = r.run(check_repo.guard, strict_meta=True)
        self.assertEqual(rc, 1)

    def test_orphan_meta_and_folder_meta(self):
        r = Repo()
        unity_project(r, tests=True)
        r.put("unity/Kvartal01/Assets/Gone.cs.meta", "guid: 9")
        rc, out = r.run(check_repo.guard, strict_meta=True)
        self.assertEqual(rc, 1)
        self.assertIn("Gone.cs.meta::orphaned .meta", out)
        self.assertNotIn("Tests.meta", out)  # A .meta file for a nonempty directory is valid.

    def test_hidden_and_tilde_folders_ignored_for_meta(self):
        r = Repo()
        unity_project(r)
        r.put("unity/Kvartal01/Assets/Docs~/readme.txt", "x")
        r.put("unity/Kvartal01/Assets/.hidden/a.txt", "x")
        rc, out = r.run(check_repo.guard, strict_meta=True)
        self.assertEqual(rc, 0, out)


class PlanTests(unittest.TestCase):
    def plan(self, r, **kw):
        out = os.path.join(r.root, "gh_out.txt")
        rc, text = r.run(check_repo.plan, github_output=out, **kw)
        with open(out, encoding="utf-8") as f:
            outputs = dict(line.rstrip("\n").split("=", 1) for line in f)
        return json.loads(text), outputs

    def test_no_projects(self):
        r = Repo()
        r.put("README.md", "x")
        data, o = self.plan(r)
        self.assertEqual(o["count"], "0")
        self.assertEqual(json.loads(o["matrix"]), {"include": []})

    def test_project_details(self):
        r = Repo()
        unity_project(r, tests=True)
        unity_project(r, base="tools/unity203/Unity")
        data, o = self.plan(r)
        self.assertEqual(o["count"], "2")
        by = {p["path"]: p for p in data["projects"]}
        main = by["unity/Kvartal01"]
        self.assertEqual(main["version"], "6000.3.30f1")
        self.assertEqual(main["scenes"], ["Assets/Main.unity"])
        self.assertTrue(main["build"] and main["tests"])
        self.assertEqual(main["tag_prefix"], "unity")
        other = by["tools/unity203/Unity"]
        self.assertFalse(other["tests"])
        self.assertEqual(other["tag_prefix"], "unity-tools-unity203-unity")

    def test_fast_build_only_selects_main_project(self):
        r = Repo()
        unity_project(r, base="tools/unity203/Unity")
        unity_project(r, tests=True)
        r.add()
        out = os.path.join(r.root, "plan.txt")
        with contextlib.redirect_stdout(io.StringIO()):
            rc = check_repo.main(["plan", "--main-only", "--root", r.root, "--github-output", out])
        self.assertEqual(rc, 0)
        with open(out, encoding="utf-8") as f:
            outputs = dict(line.rstrip().split("=", 1) for line in f)
        self.assertEqual((outputs["found"], outputs["count"]), ("2", "1"))
        self.assertEqual(json.loads(outputs["matrix"])["include"][0]["path"], "unity/Kvartal01")

    def test_split_runs_main_project_in_three_parts(self):
        r = Repo()
        unity_project(r, base="tools/unity203/Unity")
        unity_project(r, tests=True)
        r.add()
        out = os.path.join(r.root, "plan.txt")
        with contextlib.redirect_stdout(io.StringIO()):
            rc = check_repo.main(["plan", "--split", "--root", r.root, "--github-output", out])
        self.assertEqual(rc, 0)
        with open(out, encoding="utf-8") as f:
            outputs = dict(line.rstrip().split("=", 1) for line in f)
        include = json.loads(outputs["matrix"])["include"]
        self.assertEqual([(p["path"], p.get("part")) for p in include], [
            ("unity/Kvartal01", "tests"), ("unity/Kvartal01", "player"), ("unity/Kvartal01", "m4"),
            ("tools/unity203/Unity", None)])
        self.assertEqual((outputs["count"], outputs["found"]), ("4", "2"))

    def test_fast_build_requires_enabled_scene(self):
        r = Repo()
        unity_project(r)
        r.put("unity/Kvartal01/ProjectSettings/EditorBuildSettings.asset", "m_Scenes: []")
        rc, _ = r.run(check_repo.plan, main_only=True)
        self.assertEqual(rc, 1)

    def test_changed_files_filter(self):
        r = Repo()
        unity_project(r)
        ch = os.path.join(r.root, "changed.txt")
        with open(ch, "w") as f:
            f.write("scripts/game.gd\nassets/x.png\n")
        _, o = self.plan(r, changed_file=ch)
        self.assertEqual((o["count"], o["found"], o["relevant"]), ("0", "1", "false"))
        with open(ch, "w") as f:
            f.write("scripts/game.gd\nunity/Kvartal01/Assets/A.cs\n")
        _, o = self.plan(r, changed_file=ch)
        self.assertEqual((o["count"], o["relevant"]), ("1", "true"))
        with open(ch, "w") as f:
            f.write(".github/workflows/unity.yml\n")
        _, o = self.plan(r, changed_file=ch)
        self.assertEqual(o["count"], "1")


if __name__ == "__main__":
    unittest.main(verbosity=2)
