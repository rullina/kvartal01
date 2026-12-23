"""Synthetic XML for E2 reader plumbing only. Not a stand or original demo run."""
import contextlib
import copy
import io
import json
import os
from pathlib import Path
import tempfile
import subprocess
import sys
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET

import pair_evidence as e2


class Pair(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.dir = Path(tmp.name)
        self.paths = [self.dir / (n + ".xml") for n in ("t", "a", "o")]
        tape = ET.fromstring('<tape schema="democompare.input/1" seed="30" profile="fixture" tickHz="60" commandSchema="fixture/1"><command tick="3" commandId="c" kind="probe"><camera px="0" py="0" pz="1" qx="0" qy="0" qz="0" qw="1" fov="55"/><payload/></command></tape>')
        ET.ElementTree(tape).write(self.paths[0])
        for path, backend in zip(self.paths[1:], ["arsa", "open"]):
            run = ET.Element("run", schema="democompare.run/1", backend=backend, backendClass="native",
                             backendVersion="fixture", runId=backend+"1", inputSha256=e2.sha256(self.paths[0]))
            x = ET.SubElement(run, "observation", commandId="c", tick="3",
                              status="ok" if backend == "arsa" else "unsupported",
                              eventId="fixture" if backend == "arsa" else "",
                              reasonCode="" if backend == "arsa" else "fixture-unsupported",
                              reason="" if backend == "arsa" else "fixture only")
            ET.SubElement(x, "response").text = backend
            ET.SubElement(x, "snapshot")
            ET.ElementTree(run).write(path)
        for p in self.paths:
            Path(str(p) + ".sha256").write_text(e2.sha256(p), encoding="ascii")

    def replace(self, index, fn):
        doc = ET.parse(self.paths[index])
        fn(doc.getroot())
        doc.write(self.paths[index])

    def test_counts_keep_refusals_and_never_choose_winner(self):
        r = e2.inventory(*self.paths)
        self.assertEqual("NOT_ASSESSED", r["verdict"])
        self.assertEqual({"unsupported": 1}, r["runs"]["open"]["statusCounts"])
        self.assertFalse(r["rows"][0]["open"]["eventId"])
        self.assertTrue(r["rows"][0]["arsa"]["hasNativeResponse"])
        self.assertEqual("55", r["firstCommandCamera"]["fov"])
        self.assertEqual(3, r["firstCommandTick"])
        self.assertNotIn("startCamera", r)  # first command is not a startup observation

    def test_mismatched_tape_and_fake_are_rejected(self):
        for key, val in [("inputSha256", "0"*64), ("backendClass", "test"),
                         ("backend", "open"), ("schema", "democompare.run/2")]:
            with self.subTest(key=key):
                before = self.paths[1].read_bytes()
                self.replace(1, lambda x: x.set(key, val))
                with self.assertRaises(ValueError):
                    e2.inventory(*self.paths)
                self.paths[1].write_bytes(before)

    def test_two_different_commands_in_same_tick_keep_their_own_event(self):
        def add(root, to_run):
            second = copy.deepcopy(root[0])
            second.set("commandId", "second")
            if to_run and second.get("status") == "ok":
                second.set("eventId", "second-fx")
            root.append(second)
        self.replace(0, lambda root: add(root, False))
        for i in (1, 2):
            def change(root):
                root.set("inputSha256", e2.sha256(self.paths[0]))
                add(root, True)
            self.replace(i, change)
        rows = e2.inventory(*self.paths)["rows"]
        self.assertEqual([(3, "c", "fixture"), (3, "second", "second-fx")],
                         [(r["tick"], r["commandId"], r["arsa"]["eventId"]) for r in rows])
        self.assertTrue(all(r["open"]["eventId"] is None for r in rows))

    def test_missing_or_duplicate_observation(self):
        for fn in [lambda x: x.remove(x[0]), lambda x: x.append(copy.deepcopy(x[0]))]:
            before = self.paths[2].read_bytes()
            self.replace(2, fn)
            with self.assertRaises(ValueError):
                e2.inventory(*self.paths)
            self.paths[2].write_bytes(before)

    def test_duplicate_run_id(self):
        self.replace(2, lambda x: x.set("runId", "arsa1"))
        with self.assertRaises(ValueError):
            e2.inventory(*self.paths)

    def test_cli_fails_closed_if_verify_fails(self):
        with patch.object(e2.subprocess, "run") as runner, contextlib.redirect_stdout(io.StringIO()) as out, contextlib.redirect_stderr(io.StringIO()):
            runner.return_value.returncode = 9
            self.assertEqual(2, e2.main(list(map(str, self.paths))))
            self.assertEqual("", out.getvalue())
            self.assertIn("verify", runner.call_args.args[0])

    @unittest.skipUnless(os.environ.get("E2_REPLAY_PROJECT"), "set E2_REPLAY_PROJECT for E1 CLI integration")
    def test_real_validator_synthetic_input(self):
        # "native" is synthetic here. This exercises the actual E1 wire reader,
        # never a runtime, and no generated capture is checked in.
        project = Path(os.environ["E2_REPLAY_PROJECT"])
        args = [sys.executable, str(Path(e2.__file__)), *map(str, self.paths),
                "--replay-project", str(project)]
        proc = subprocess.run(args, capture_output=True, text=True)
        self.assertEqual(0, proc.returncode, proc.stderr)
        result = json.loads(proc.stdout)
        self.assertEqual("NOT_ASSESSED", result["verdict"])
        self.assertEqual("unsupported", result["rows"][0]["open"]["status"])
        self.paths[2].write_bytes(self.paths[2].read_bytes() + b" ")
        invalid = subprocess.run(args, capture_output=True, text=True)
        self.assertEqual(2, invalid.returncode)
        self.assertIn("E1 verify failed", invalid.stderr)
        self.assertEqual("", invalid.stdout)

    def test_missing_sidecar(self):
        Path(str(self.paths[0]) + ".sha256").unlink()
        with patch.object(e2.subprocess, "run") as runner:
            with self.assertRaises(FileNotFoundError):
                e2.report(self.paths, self.dir)
            runner.assert_not_called()


if __name__ == "__main__":
    unittest.main()
