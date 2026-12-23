"""Synthetic parser regressions; these fixtures are not Unity player runs."""
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


CHECKER = Path(__file__).with_name("duo-check.py")
STAND = "DUO STAND tick=180 arsa=(-1.50, 0.75, 0.00) open=(1.50, 0.75, 0.00)"
OK = "DUO OK tick=250 arsa=(1.50, 0.75, 6.02) open=(-1.50, 0.75, 6.10)"


def fixture(upper="0.080", wrist="0.120"):
    engines = ("ARSA", "Open Delirium++")
    contacts = [f"DUO CONTACT tick={tick} engine={engine} shot={shot} slot=10 ok=True synthetic"
                for tick, shot in ((8, True), (28, False)) for engine in engines]
    rigs = [f"DUO RIG engine={engine} arm={arm} upper={upper} wrist={wrist}"
            for engine in engines for arm in (14, 18)]
    return "\n".join(["DUO START synthetic", *contacts, *rigs, STAND, OK, ""])


class DuoCheckTests(unittest.TestCase):
    def cli(self, *logs):
        with tempfile.TemporaryDirectory() as tmp:
            paths = []
            for index, log in enumerate(logs):
                path = Path(tmp) / f"synthetic-{index}.log"
                path.write_text(log, encoding="utf-8")
                paths.append(path)
            return subprocess.run([sys.executable, str(CHECKER), *map(str, paths)],
                                  capture_output=True, text=True, check=False)

    def assert_rejected(self, log, reason):
        run = self.cli(log)
        self.assertEqual(run.returncode, 1, run.stdout + run.stderr)
        self.assertIn(reason, run.stderr)
        self.assertNotIn("PASS", run.stdout)

    def test_two_locales_one_cli_and_invariant_vectors(self):
        # Both scalar spellings keep ", " between vector components.
        run = self.cli(fixture(), fixture("0,080", "0,120"))
        self.assertEqual(run.returncode, 0, run.stderr)
        self.assertEqual(run.stdout.count("PASS 250 ticks, ARSA dz=6.02, Open++ dz=6.1"), 2)

    def test_printed_limits_and_one_millimetre_over(self):
        for sep in (".", ","):
            with self.subTest(sep=sep):
                # The player tests unrounded values before reporting success.
                edge = fixture(f"0{sep}090", f"0{sep}130")
                run = self.cli(edge)
                self.assertEqual(run.returncode, 0, run.stderr)
                for bad in (edge.replace("090", "091", 1), edge.replace("130", "131", 1)):
                    self.assert_rejected(bad, "D2 arm outside native pose")
                self.assert_rejected(edge + "DUO FAILED synthetic\n", "exception in Unity")

    def test_reject_malformed_scalars(self):
        for bad in ("NaN", "Infinity", "-0,080", "0,08.0", "0,,080", "0, 080", "0,"):
            with self.subTest(bad=bad):
                self.assert_rejected(fixture(upper=bad), "unknown or repeated arm measurement")

    def test_reject_malformed_vectors(self):
        for broken in ("(-1,50, 0,75, 0,00)", "(-1,50,0,75,0,00)",
                       "(-1.50,0.75,0.00)", "(-1.50; 0.75; 0.00)", "(-1.50, 0.75)"):
            with self.subTest(broken=broken):
                log = fixture("0,080", "0,120").replace("(-1.50, 0.75, 0.00)", broken, 1)
                self.assert_rejected(log, "unexpected event")

    def test_reject_incomplete_or_repeated_records(self):
        good = fixture("0,080", "0,120")
        rig = next(line for line in good.splitlines(True) if line.startswith("DUO RIG"))
        contact = next(line for line in good.splitlines(True) if line.startswith("DUO CONTACT"))
        for bad, reason in (
            (good.replace(rig, "", 1), "incomplete D2 rig check"),
            (good + rig, "unknown or repeated arm measurement"),
            (good.replace(contact, "", 1), "missing, rejected or repeated contact"),
            (good.replace(OK, ""), "incomplete session"),
            (good + "InvalidOperationException: synthetic\n", "exception in Unity"),
        ):
            with self.subTest(reason=reason):
                self.assert_rejected(bad, reason)

    def test_vector_thresholds_not_relaxed(self):
        good = fixture("0,080", "0,120")
        self.assert_rejected(good.replace("0.75", "0.49", 1), "invalid initial pose")
        self.assert_rejected(good.replace("6.10", "0.14", 1), "missing response after side swap")


if __name__ == "__main__":
    unittest.main()
