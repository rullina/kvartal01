"""Проверки CI на маленьких логах. Из корня: python3 -B tools/test_ci_report.py"""
import json
import os
from pathlib import Path
import shlex
import subprocess
import tempfile
import unittest

import ci_report


ROOT = Path(__file__).resolve().parents[1]
HEADER = "Godot Engine v4.6.2.stable.official.71f334935\n"


class Diagnostics(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.folder = self.root / "godot-ci"
        self.folder.mkdir()
        stub = self.root / "godot"
        stub.write_text('#!/bin/sh\nprintf "%s" "$OUTPUT"\nexit "$CODE"\n')
        stub.chmod(0o755)
        self.env = dict(os.environ, PATH=f'{self.root}:{os.environ["PATH"]}',
                        RUNNER_TEMP=str(self.root), GITHUB_JOB="smoke", GITHUB_SHA="a" * 40,
                        GODOT_VERSION="4.6.2", FULL="false")

    def stage(self, stage, output, code=0):
        proc = subprocess.run(["bash", "tools/ci-stage.sh", stage], cwd=ROOT, timeout=10,
                              env=dict(self.env, OUTPUT=output, CODE=str(code)), capture_output=True)
        return proc.returncode

    def report(self):
        subprocess.run(["python3", "-B", "tools/ci_report.py", self.env["GITHUB_JOB"], self.folder],
                       cwd=ROOT, env=self.env, check=True, timeout=10)
        self.summary = (self.folder / "report.md").read_text()
        return json.loads((self.folder / "report.json").read_text())

    def test_success(self):
        self.assertEqual(self.stage("import", HEADER), 0)
        # Берём маркеры из самого набора. Списка тестов в сборщике нет.
        lines = (ROOT / "tools/ci-smoke.sh").read_text().splitlines()
        expected = [shlex.split(line)[1] for line in lines if line.startswith("run_case ")]
        self.assertEqual(self.stage("smoke", "\n".join(expected) + "\n"), 0)
        data = self.report()
        self.assertEqual(data["godot"], "4.6.2.stable.official.71f334935")
        self.assertEqual(data["sha"], "a" * 40)
        self.assertIs(data["full"], False)
        self.assertEqual(len(data["cases"]), len(expected))
        for row in data["stages"][-2:] + data["cases"]:
            self.assertEqual((row["status"], row["code"], row["result"]), ("passed", 0, 0))
            self.assertGreaterEqual(row["seconds"], 0)
        self.assertIn("tests/feedback.tscn -- --nomouse", self.summary)
        self.assertIn("Полная регрессия не запускалась", self.summary)

    def test_parse_error_overrides_zero_and_prioritizes_location(self):
        log = HEADER + "".join(f"ERROR: texture {n}\n" for n in range(20))
        log += "\x1b[31mSCRIPT ERROR: Parse Error: bad preload\x1b[0m\n  at: reload (res://a.gd:7)\n"
        self.assertEqual(self.stage("import", log), 1)
        imp, suite = self.report()["stages"][-2:]
        self.assertEqual((imp["status"], imp["code"], imp["result"]), ("failed", 0, 1))
        self.assertEqual(imp["errors"][:2], ["SCRIPT ERROR: Parse Error: bad preload", "at: reload (res://a.gd:7)"])
        self.assertEqual((suite["status"], suite["code"], suite["seconds"]), ("not_run", None, None))

    def test_nonzero_survives_tee_and_empty_log(self):
        self.assertEqual(self.stage("import", "", 17), 17)
        row = self.report()["stages"][-2]
        self.assertEqual((row["status"], row["code"], row["result"]), ("failed", 17, 17))
        self.assertIn("лог пуст", row["reason"])

    def test_resource_noise_does_not_hide_parse_errors(self):
        log = "".join(f"ERROR: Failed loading resource {n}\n" for n in range(10))
        log += "SCRIPT ERROR: Parse Error: Unexpected token: Identifier\n    at: reload (res://a.gd:7)\n"
        self.assertEqual(self.stage("import", log), 1)
        errors = self.report()["stages"][-2]["errors"]
        self.assertIn("Unexpected token: Identifier", errors[0])
        self.assertIn("res://a.gd:7", errors[1])
        self.assertLessEqual(len(errors), 8)

    def test_wrong_count_shows_actual_result(self):
        path = self.folder / "case-001.log"
        path.write_text("[joints] models=20 errors=0\nWARNING: resources left\n")
        errors, note, _ = ci_report.scan_log(path, "[joints] models=21 errors=0")
        self.assertEqual(errors, ["[joints] models=20 errors=0"])
        self.assertIn("нет ожидаемой строки", note)

    def test_failed_checks_and_real_command(self):
        output = "[check] FAIL one\n[check] FAIL two\n[check] FAIL one\n[preferences] failures=2\n"
        self.assertEqual(self.stage("smoke", output, 9), 1)
        case, = self.report()["cases"]
        self.assertEqual((case["code"], case["result"]), (9, 1))
        self.assertEqual(case["command"], "godot --headless --fixed-fps 60 --quit-after 4600 tests/preferences.tscn")
        self.assertEqual(case["errors"], ["[check] FAIL one", "[check] FAIL two", "[preferences] failures=2"])

    def test_truncated_result_is_not_success(self):
        self.assertEqual(self.stage("smoke", "[preferences] failures="), 1)
        case, = self.report()["cases"]
        self.assertEqual((case["code"], case["result"], case["status"]), (0, 1, "failed"))
        self.assertIn("[preferences] failures=0", self.summary)
        self.assertIn("нет ожидаемой строки", self.summary)

    def test_timeout_and_interruption(self):
        for code, status in ((124, "timeout"), (130, "interrupted"), (143, "interrupted")):
            with self.subTest(code=code):
                self.assertEqual(self.stage("import", HEADER, code), code)
                self.assertEqual(self.report()["stages"][-2]["status"], status)

    def test_deadline_before_launch(self):
        (self.folder / "deadline").write_text("1")
        self.assertEqual(self.stage("import", HEADER), 124)
        imp = self.report()["stages"][-2]
        self.assertEqual((imp["status"], imp["code"], imp["result"]), ("not_run", None, 124))
        self.assertIn("исчерпан лимит до старта", self.summary)

    def test_download_failure_stops_setup(self):
        curl = self.root / "curl"
        curl.write_text('#!/bin/sh\necho "curl: (22) The requested URL returned error: 504" >&2\nexit 22\n')
        curl.chmod(0o755)
        self.env["GITHUB_JOB"] = "regression"
        self.assertEqual(self.stage("setup", ""), 22)
        first, *rest = self.report()["stages"]
        self.assertEqual(first["code"], 22)
        self.assertIn("504", self.summary)
        self.assertTrue(all(row["status"] == "not_run" for row in rest))
        self.assertNotIn("версия подтверждена", self.summary)

    def test_marker_failure_and_multiple_cases(self):
        self.assertEqual(self.stage("smoke", "[check] FAIL exit\n[preferences] failures=0\n"), 1)
        for ext in ("start", "end", "log"):
            (self.folder / f"case-002.{ext}").write_bytes((self.folder / f"case-001.{ext}").read_bytes())
        (self.folder / "case-002.log").write_text("[check] FAIL second\n")
        data = self.report()
        self.assertEqual([case["status"] for case in data["cases"]], ["failed", "failed"])
        self.assertIn("FAIL exit", self.summary)
        self.assertIn("FAIL second", self.summary)

    def test_interrupted_case_and_partial_record(self):
        (self.folder / "case-001.start").write_bytes(b"100\0OK\0godot\0file name\0")
        (self.folder / "case-001.log").write_bytes(b"OK\n")
        case = ci_report.record(self.folder, "case-001", 102.5)
        self.assertEqual((case["status"], case["code"], case["seconds"]), ("interrupted", None, 2.5))
        self.assertEqual(case["command"], "godot 'file name'")
        (self.folder / "case-001.end").write_bytes(b"102 0")
        self.assertEqual(self.report()["cases"][0]["status"], "incomplete")

    def test_missing_data_does_not_invent_success(self):
        self.env["IMPORT_OUTCOME"] = "success"
        self.assertEqual(self.report()["stages"][-2]["status"], "incomplete")
        self.assertEqual(self.stage("import", ""), 0)
        self.assertEqual(self.report()["stages"][-2]["status"], "incomplete")
        (self.folder / "import.log").write_bytes(b"Godot En\xff")
        self.assertEqual(self.report()["stages"][-2]["status"], "incomplete")
        (self.folder / "import.log").unlink()
        self.assertEqual(self.report()["stages"][-2]["status"], "incomplete")

    def test_summary_is_bounded_and_escaped(self):
        log = "SCRIPT ERROR: TOKEN=hidden_value\n[check] FAIL <details>\n" + "ERROR: " + "x" * 2000
        self.assertEqual(self.stage("import", log), 1)
        data = self.report()
        self.assertNotIn("hidden_value", json.dumps(data) + self.summary)
        self.assertIn("&lt;details&gt;", self.summary)
        self.assertNotIn("x" * 241, self.summary)


if __name__ == "__main__":
    unittest.main()
