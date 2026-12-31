"""Synthetic log and subprocess-boundary fixtures only. Never start a Player."""
from pathlib import Path
import base64
import tempfile
import unittest
from unittest.mock import patch

import replay

SHA = "a" * 40


def fixture(mode):
    start = (f"KV-GAME START sha={SHA} scene=CourtyardNiva\n"
             f"KV-PLAYABLE START mode=normal scene=CourtyardNiva sha={SHA}\n")
    if mode == "play":
        sequence = ("Startup Walk Enter Drive Brake Exit Approach AimPlate HitPlate AimPane "
                    "Shatter ReturnFire ReloadScene Restarted").split()
        mission = "START0 ADVANCE1 PARKED2 SAVE2 ADVANCE2 COMPLETE3 RELOAD0 RESTORE0"
    else:
        sequence = ["Startup", "LoadScene", "Resumed"]
        mission = "START0 RELOAD2 RESTORE2"
    lines = [start, f"KV-REPLAY START mode={mode} sha={SHA}"]
    for item in mission.split():
        lines.append(f"KV-MISSION {item[:-1]} scene=17 checkpoint={item[-1]} line=False")
    for i, (a, b) in enumerate(zip(sequence, sequence[1:])):
        last = b == sequence[-1]
        if last:
            lines.append(start)
        facts = {
            "Drive": "seated=True checkpoint=1",
            "Approach": "seated=False officers=4 checkpoint=2",
            "AimPane": "checkpoint=3 shots=1 mag=7 hits=1 target=75",
            "ReturnFire": "shots=2 mag=6 pane=True paneHit=True",
            "ReloadScene": "damage=True policeHit=True alert=True",
            "Restarted": "checkpoint=0 officers=0",
            "Resumed": "checkpoint=2 officers=4",
        }.get(b, "")
        if last:
            facts += " ready=True seated=False shots=0 mag=8 hits=0 target=100 pane=False hp=100.0"
        lines.append(f"KV-REPLAY STEP {a}->{b} scene={18 if last else 17} frame={10+i} {facts}")
    lines.append(f"KV-REPLAY END mode={mode} state={sequence[-1]} sha={SHA}")
    return "\n".join(lines)


class LogTests(unittest.TestCase):
    def test_two_modes(self):
        for mode in ("play", "resume"):
            replay.verify(fixture(mode), mode, SHA)

    def test_rejects_unproven_runs(self):
        good = fixture("play")
        for needle, replacement in [("normal", "smoke"), ("SAVE", "SKIP"), ("checkpoint=3", "checkpoint=2"),
                                    ("scene=18", "scene=17"), ("frame=11", "frame=10"),
                                    ("HitPlate->", "Miss->"), (SHA, "b" * 40), ("END", "FAIL"),
                                    ("target=75", "target=100"), ("policeHit=True", "policeHit=False"),
                                    ("hp=100.0", "hp=88.0"), ("paneHit=True", "")]:
            with self.subTest(needle=needle), self.assertRaises(ValueError):
                replay.verify(good.replace(needle, replacement), "play", SHA)
        with self.assertRaises(ValueError):
            replay.verify(good + "\nNullReferenceException: sample", "play", SHA)
        with self.assertRaisesRegex(ValueError, "Player error"):
            replay.verify(good + "\nNon-Legacy animations cannot be sampled outside the Editor", "play", SHA)
        with self.assertRaises(ValueError):
            replay.verify(good + "\n" + good, "play", SHA)
        with self.assertRaises(ValueError):
            replay.verify(fixture("resume"), "play", SHA)

    def test_launcher_keeps_one_isolated_slot_and_detects_overwrite(self):
        calls = []

        def simulate(args, *, cwd, env, timeout, check):
            mode = args[2]
            profile = Path(env["KVARTAL_SETTINGS_DIR"])
            calls.append((mode, profile))
            self.assertNotIn("KVARTAL_ROUTE_TRACE", env)
            self.assertNotIn("-kvReplayScreenshots", args)
            Path(args[-1]).write_text(fixture(mode), encoding="utf-8")
            (profile / "courtyard.mission").write_text(mode, encoding="ascii")
            return replay.subprocess.CompletedProcess(args, 0)

        with tempfile.TemporaryDirectory() as temp, patch.object(replay.subprocess, "run", simulate):
            exe = Path(temp) / "Kvartal01.exe"
            exe.touch()
            with self.assertRaisesRegex(ValueError, "overwritten"):
                replay.run(exe, Path(temp), SHA, 180)
            self.assertEqual([mode for mode, _ in calls], ["play", "resume"])
            self.assertEqual(calls[0][1], calls[1][1])
            self.assertEqual(calls[0][1].parent, Path(temp))

    def test_capture_frames_and_bounds(self):
        png = base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=")
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp)
            for mode in ("play", "resume"):
                log = fixture(mode)
                frames = {"Resumed": 11}
                if mode == "play":
                    # Expand the wait at Exit to include the cinematic screenshot on tick 60.
                    for frame in range(15, 23):
                        log = log.replace(f"frame={frame} ", f"frame={frame+230} ")
                    frames = dict(Walk=10, Drive=12, Brake=13, Exit=74, Approach=245,
                                  AimPane=248, ReturnFire=250, ReloadScene=251, Restarted=252)
                for stage, frame in frames.items():
                    path = folder / f"{mode}-{stage}.png"
                    path.write_bytes(png)
                    record = (f"KV-REPLAY CAPTURE mode={mode} stage={stage} frame={frame} "
                              f"width=1 height=1 bytes={len(png)}")
                    log += "\n" + record
                replay.verify(log, mode, SHA)
                replay.verify_captures(log, mode, folder)
                for wrong in (record, "", record.replace("width=1", "width=1281"),
                              record.replace("frame=", "frame=99"), record.replace("bytes=", "bytes=4194305")):
                    broken = log + "\n" + wrong if wrong == record else log.replace(record, wrong)
                    with self.assertRaises(ValueError):
                        replay.verify_captures(broken, mode, folder)
                path.write_bytes(png[:-1] + b"x")
                with self.assertRaisesRegex(ValueError, "CRC"):
                    replay.verify_captures(log, mode, folder)
                path.unlink()
                with self.assertRaises(ValueError):
                    replay.verify_captures(log, mode, folder)

    def test_nonzero_exit(self):
        with tempfile.TemporaryDirectory() as temp, patch.object(replay.subprocess, "run") as player:
            exe = Path(temp) / "Kvartal01.exe"
            exe.touch()
            player.return_value.returncode = 2
            with self.assertRaisesRegex(ValueError, "exit 2"):
                replay.run(exe, Path(temp), SHA, 180)
            player.assert_called_once()


if __name__ == "__main__":
    unittest.main()
