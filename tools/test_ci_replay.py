"""Сверка повтора с обычным запуском CI без установки Godot."""
import os
from pathlib import Path
import shlex
import shutil
import subprocess
import tempfile
import time
import unittest

import ci_report


ROOT = Path(__file__).resolve().parents[1]
IMPORT = ["--headless", "--path", ".", "--import"]


class Replay(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.trace = self.root / "args"
        self.env = dict(os.environ, TMPDIR=temp.name, PATH=f'{temp.name}:{os.environ["PATH"]}',
                        TRACE=str(self.trace), RUNNER_TEMP=temp.name, GITHUB_JOB="smoke",
                        only_case="1", IMPORT_LOG="Godot Engine v4.6.2", IMPORT_CODE="0",
                        TEST_LOG="[feedback] failures=0", TEST_CODE="0")
        stub = self.root / "godot"
        stub.write_text(r'''#!/bin/sh
printf '%s\0' "$@" >> "$TRACE"
if [ "$2" = --path ]; then
    echo "$IMPORT_LOG"
    exit "$IMPORT_CODE"
fi
echo "$TEST_LOG"
exit "$TEST_CODE"
''')
        stub.chmod(0o755)

    def run_script(self, *args, code=0):
        self.trace.write_bytes(b"")
        proc = subprocess.run(["bash", *args], cwd=ROOT, env=self.env, timeout=10,
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        self.assertEqual(proc.returncode, code, proc.stdout)
        self.calls = self.trace.read_text().split("\0")[:-1]
        return proc.stdout

    def test_every_number_matches_the_full_suite(self):
        for job, suite in (("smoke", "ci-smoke"), ("regression", "regression")):
            self.env["GITHUB_JOB"] = job
            lines = (ROOT / f"tools/{suite}.sh").read_text().splitlines()
            cases = [shlex.split(line)[1:] for line in lines if line.startswith("run_case ")]
            self.env["TEST_LOG"] = "\n".join(case[0] for case in cases)
            self.run_script("tools/ci-stage.sh", "import")
            self.run_script("tools/ci-stage.sh", job)
            folder = self.root / "godot-ci"
            report = ci_report.collect(folder, job, time.time())
            summary = ci_report.markdown(report)
            self.assertEqual(len(report["cases"]), len(cases))
            for i, (row, case) in enumerate(zip(report["cases"], cases), 1):
                with self.subTest(job=job, number=i):
                    self.assertEqual(row["replay"], f"bash tools/ci-replay.sh {job} {i}")
                    self.assertIn(row["replay"], summary)
                    self.assertEqual(row["expected"], case[0])
                    args = shlex.split(row["command"])[1:]
                    self.assertEqual(args, ["--headless", "--fixed-fps", "60", "--quit-after", "4600", *case[1:]])
                    self.env["TEST_LOG"] = case[0]
                    output = self.run_script("tools/ci-replay.sh", job, str(i))
                    self.assertEqual(self.calls, IMPORT + args)
                    self.assertIn(case[0], output)
                    self.assertTrue(output.endswith("OK\n"))
            # Повтор не должен перезаписать журнал исходного задания.
            self.assertEqual(report, ci_report.collect(folder, job, time.time()))

    def test_import_gate_and_skipped_tests(self):
        self.env["IMPORT_LOG"] = "Script Error: Parse Error"
        self.run_script("tools/ci-stage.sh", "import", code=1)
        report = ci_report.collect(self.root / "godot-ci", "smoke", time.time())
        imp, suite = report["stages"][-2:]
        self.assertEqual(imp["replay"], "bash tools/ci-replay.sh smoke import")
        self.assertNotIn("replay", suite)
        self.assertIn(f'<pre>{imp["replay"]}</pre>', ci_report.markdown(report))
        self.run_script("tools/ci-replay.sh", "smoke", "2", code=1)
        self.assertEqual(self.calls, IMPORT)
        self.run_script("tools/ci-replay.sh", "regression", "import")
        self.assertEqual(self.calls, IMPORT)
        self.env["IMPORT_CODE"] = "17"
        self.run_script("tools/ci-replay.sh", "regression", "2", code=17)
        self.assertEqual(self.calls, IMPORT)

    def test_partial_records_use_original_numbers(self):
        for name in ("case-025", "case-026"):
            (self.root / f"{name}.start").write_bytes(b"10\0OK\0godot\0; echo unused\0")
        (self.root / "case-026.end").write_bytes(b"12 0")
        report = ci_report.collect(self.root, "regression", 13)
        self.assertNotIn("replay", report["stages"][-2])
        summary = ci_report.markdown(report)
        for row, number in zip(report["cases"], [25, 26], strict=True):
            self.assertEqual(row["replay"], f"bash tools/ci-replay.sh regression {number}")
            self.assertIn(f'<pre>{row["replay"]}</pre>', summary)

    def test_case_criteria(self):
        for code, log in ((0, ""), (0, "[feedback] failures="), (0, "[check] FAIL\n[feedback] failures=0"),
                          (9, "[feedback] failures=0")):
            with self.subTest(code=code, log=log):
                self.env.update(TEST_CODE=str(code), TEST_LOG=log)
                out = self.run_script("tools/ci-replay.sh", "smoke", "2", code=1)
                self.assertIn(f"код Godot {code}, проверка 1", out)
                self.assertIn("ожидалось [feedback] failures=0", out)

    def test_bad_selection_never_runs_a_suite(self):
        for args in ((), ("smoke",), ("setup", "1"), ("smoke", "0"), ("smoke", "01"),
                     ("smoke", "-1"), ("smoke", "1; echo oops"), ("smoke", "1", "2")):
            with self.subTest(args=args):
                self.run_script("tools/ci-replay.sh", *args, code=2)
                self.assertFalse(self.calls)
        out = self.run_script("tools/ci-replay.sh", "smoke", "9" * 80, code=2)
        self.assertEqual(self.calls, IMPORT)
        self.assertNotIn("OK", out)

    def test_timeout(self):
        self.env["REAL_TIMEOUT"] = shutil.which("timeout")
        wrapper = self.root / "timeout"
        wrapper.write_text('''#!/bin/sh
shift 2
if [ "$1" = sh ]; then
    exec "$REAL_TIMEOUT" 0.2s "$@"
fi
exec "$@"
''')
        wrapper.chmod(0o755)
        stub = self.root / "godot"
        stub.write_text(stub.read_text().replace('echo "$TEST_LOG"', 'exec sleep 5'))
        self.run_script("tools/ci-replay.sh", "smoke", "2", code=124)


if __name__ == "__main__":
    unittest.main()
