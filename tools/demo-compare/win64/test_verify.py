"""Portable harness tests: artificial bytes only, no player, no live SDK."""
import io
import json
from contextlib import redirect_stdout
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

import verify as v


class Cases(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.base = Path(self.tmp.name)
        self.build = self.base / "pristine"
        self.build.mkdir()
        fake = bytearray(128)
        fake[:2] = b"MZ"
        struct.pack_into("<I", fake, 60, 80)
        fake[80:86] = b"PE\x00\x00\x64\x86"
        for name, data in (("Player.exe", fake), ("A.dll", b"one"), ("B.dll", b"two"), ("data.bin", b"other")):
            (self.build / name).write_bytes(data)
        (self.build / "source.txt").write_text("c"*40)
        self.tape = self.base / "game.xml"
        self.tape.write_text("fixture only", encoding="utf-8")
        self.side = Path(str(self.tape) + ".sha256")
        self.side.write_text(v.digest(self.tape), encoding="ascii")
        self.lock = {"schema": "kv.e3.build-lock/1", "files": v.inventory(self.build),
                     "player": "Player.exe", "source": "c" * 40, "sourceStamp": "source.txt", "unityVersion": "6000.3.30f1",
                     "sdks": {"arsa": {"version": "fixture A", "files": ["A.dll"]},
                              "open": {"version": "fixture B", "files": ["B.dll"]}},
                     "tapeSha256": v.digest(self.tape)}
        self.dest = self.base / "case"

    def stage(self, case):
        return v.stage(self.lock, self.build, self.tape, self.dest, case)

    def test_real_matrix_has_both_restarts(self):
        with redirect_stdout(io.StringIO()) as out:
            v.main(["plan"])
        lines = out.getvalue().splitlines()
        self.assertEqual(len(lines), 12)
        self.assertEqual(len(set(lines)), 12)
        self.assertEqual(v.CASES["yard"], ())
        self.assertEqual(v.CASES["duo"], ("-kvDuo",))
        self.assertTrue(all(line.endswith("NOT_RUN") for line in lines))

    def test_positive_stage_and_tape(self):
        (self.build / "empty").mkdir()
        exe, tape, excluded = self.stage("arsa")
        self.assertTrue((exe.parent / "empty").is_dir())
        self.assertEqual(v.inventory(exe.parent), self.lock["files"])
        self.assertEqual(v.checked_tape(tape), v.digest(self.tape))
        self.assertEqual(excluded, [])

    def test_remove_arsa_only(self):
        exe, _, omitted = self.stage("no-arsa")
        self.assertEqual(omitted, ["A.dll"])
        self.assertFalse((exe.parent / "A.dll").exists())
        self.assertTrue((exe.parent / "B.dll").is_file())
        self.assertEqual(v.inventory(self.build), self.lock["files"])

    def test_remove_open_only(self):
        exe, _, omitted = self.stage("no-open")
        self.assertEqual(omitted, ["B.dll"])
        self.assertTrue((exe.parent / "A.dll").is_file())
        self.assertFalse((exe.parent / "B.dll").exists())

    def test_added_file_rejected(self):
        (self.build / "unexpected.dll").touch()
        with self.assertRaisesRegex(ValueError, "differs from lock"):
            self.stage("arsa")

    def test_bad_sidecar(self):
        self.side.write_text("bad")
        with self.assertRaisesRegex(ValueError, "sidecar"):
            self.stage("open")

    def test_tape_not_interchangeable(self):
        self.tape.write_text("another")
        self.side.write_text(v.digest(self.tape))
        with self.assertRaisesRegex(ValueError, "differs from lock"):
            self.stage("open")

    def test_shared_sdk_artifact_rejected(self):
        self.lock["sdks"]["open"]["files"] = ["A.dll"]
        with self.assertRaisesRegex(ValueError, "overlapping"):
            self.stage("no-open")

    def test_existing_output_untouched(self):
        self.dest.mkdir()
        with self.assertRaisesRegex(ValueError, "not reuse"):
            self.stage("yard")

    def test_case_directory_cannot_be_build(self):
        with self.assertRaisesRegex(ValueError, "overlaps"):
            v.stage(self.lock, self.build, self.tape, self.build / "case", "arsa")

    def test_unsafe_paths(self):
        for path in ("../A.dll", "A/B/../C", "C:/A.dll", "NUL", "A.dll:ads", "A.", "/file"):
            with self.subTest(path=path), self.assertRaises(ValueError):
                v.safe_rel(path)

    def test_wrong_machine_type(self):
        player = self.build / "Player.exe"
        v.amd64_image(player)
        player.write_bytes(player.read_bytes().replace(b"\x64\x86", b"\x4c\x01"))
        with self.assertRaisesRegex(ValueError, "AMD64"):
            v.amd64_image(player)

    def test_wrong_host_fails_before_file_access(self):
        with patch.object(v, "win64", return_value=False), self.assertRaisesRegex(ValueError, "BLOCKED"):
            v.main(["run", "--build", "missing", "--lock", "missing", "--out", "unused",
                    "--tape", "missing", "--case", "duo", "--round", "1"])

    def test_full_lock_and_inventory_cli(self):
        repo = self.base / "source"
        repo.mkdir()
        def git(*args):
            return subprocess.check_output(["git", "-C", str(repo), *args], text=True).strip()
        git("init", "--quiet")
        for name in (v.PROJECT_VERSION, "unity/Kvartal01/Assets/Kvartal/DemoCompare/Host/demo.cs",
                     "tools/demo-compare/replay/replay.cs", "docs/unity/demo-compare/acceptance/README.md"):
            p = repo / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_text("m_EditorVersion: 6000.3.30f1\n" if name == v.PROJECT_VERSION else "fixture")
        git("add", ".")
        git("-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "-qm", "fixture")
        sha = git("rev-parse", "HEAD")
        cmd = ["seal", "--repo", str(repo), "--source", sha, "--source-stamp", "source.txt",
               "--build", str(self.build), "--out", str(self.base / "lock.json"),
               "--tape", str(self.tape), "--exe", "Player.exe", "--arsa", "A.dll",
               "--open", "B.dll", "--arsa-version", "fixture-a", "--open-version", "fixture-b"]
        with self.assertRaisesRegex(ValueError, "build-time source stamp"):
            v.main(cmd)
        (self.build/"source.txt").write_text(sha)
        with redirect_stdout(io.StringIO()):
            v.main(cmd)
        locked = json.loads((self.base / "lock.json").read_text())
        self.assertEqual(locked["source"], sha)
        with redirect_stdout(io.StringIO()) as out, self.assertRaisesRegex(ValueError, "12/12"):
            v.main(["inventory", "--out", str(self.base / "absent"), "--lock", str(self.base/"lock.json")])
        self.assertEqual(out.getvalue().count("NOT_RUN"), 12)

    def test_mixed_run_rejected(self):
        d = self.base / "arsa-1"
        d.mkdir()
        v.write_new(d / "case.json", {"schema":"kv.e3.case/1", "case":"open", "round":1})
        with self.assertRaisesRegex(ValueError, "mismatched case"):
            v.inventory_cases(self.base, self.lock)

    def execution_record(self, case):
        folder = self.base / (case + "-1")
        folder.mkdir()
        log = folder / "Player.log"
        log.write_bytes(b"fixture log")
        record = {"schema":"kv.e3.case/1", "case":case, "round":1, "execution":"EXITED",
                  "lockId":v.fingerprint(self.lock), "source":self.lock["source"],
                  "tapeSha256":self.lock["tapeSha256"], "logSha256":v.digest(log),
                  "argv":v.evidence_argv(self.lock, case), "excluded":v.exclusions(self.lock, case),
                  "playerPid":42, "playerExit":0}
        return folder, record

    def test_wrong_mode_argv_rejected(self):
        folder, record = self.execution_record("duo")
        record["argv"] = v.evidence_argv(self.lock, "yard")
        v.write_new(folder / "case.json", record)
        with redirect_stdout(io.StringIO()), self.assertRaisesRegex(ValueError, "incorrect mode"):
            v.inventory_cases(self.base, self.lock)

    def test_missing_sdk_exclusion_rejected(self):
        folder, record = self.execution_record("no-arsa")
        record["excluded"] = []
        v.write_new(folder / "case.json", record)
        with redirect_stdout(io.StringIO()), self.assertRaisesRegex(ValueError, "SDK exclusions"):
            v.inventory_cases(self.base, self.lock)

    def test_empty_even_if_hashed_log_rejected(self):
        folder, record = self.execution_record("open")
        log = folder / "Player.log"
        log.write_bytes(b"")
        record["logSha256"] = v.digest(log)
        v.write_new(folder / "case.json", record)
        with redirect_stdout(io.StringIO()), self.assertRaisesRegex(ValueError, "unverified process log"):
            v.inventory_cases(self.base, self.lock)

    @unittest.skipUnless(v.win64(), "real Windows API only")
    def test_windows_job_worker(self):
        out = subprocess.check_output([sys.executable, v.__file__, "_worker", sys.executable,
                                      "-c", "import sys; sys.exit(7)"], text=True)
        self.assertEqual(json.loads(out)["playerExit"], 7)

    def test_seal_refuses_overwrite(self):
        p = self.base / "lock.json"
        v.write_new(p, {"v":1})
        with self.assertRaises(FileExistsError):
            v.write_new(p, {})
        self.assertEqual(json.loads(p.read_text()), {"v":1})


if __name__ == "__main__":
    unittest.main()
