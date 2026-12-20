"""Small synthetic recordings isolate report checks from the Unity simulation."""
import json
import tempfile
import unittest
from pathlib import Path

from officer_b50 import CASES, END, START, compare_replay, summary, verify_take, write_csv


def xyz(name, x=0, y=0, z=0):
    return dict(zip((name + "_" + axis for axis in "xyz"), (x, y, z)))


class B50Tests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.path = Path(tmp.name) / "active-offset"
        self.path.mkdir()
        case = "B50-block"
        self.settings = dict(source="test", side={}, player={}, resolution="960x540", step=1/60,
                             captureStartTick=START, blockSize=dict(x=.84, y=.65, z=.42),
                             blockCenter=dict(x=-.45, y=.325, z=.92), captureFps=0, fullB50=True)
        write_csv(self.path / "inputs.csv", [dict(id=case, variant="D2-active", block=1)])
        self.frames = []
        for tick in range(START, END + 1):
            mode = "animated" if tick < 0 or tick >= 214 else "down" if tick < 145 else "rising"
            self.frames.append(dict(id=case, tick=tick, mode=mode, left_depth_m=0, right_depth_m=0,
                                    **xyz("axis", z=1),
                                    **xyz("pelvis"), **xyz("physical_pelvis"), **xyz("wrist"),
                                    **xyz("grip"), **xyz("right_wrist"), **xyz("right_grip")))
        self.events = [
            dict(id=case, tick=t, kind=kind, detail=detail, part=part, damage=damage, flag=0,
                 **xyz("vector", z=z), **xyz("point"))
            for t, kind, detail, part, damage, z in (
                (0, "input", "rifle", "", 50, 84), (0, "hit", "torso", "D2 Bip01 Spine2", 50, 84),
                (0, "decision", "fall", "", 0, 0), (0, "impulse", "net", "D2 Bip01 Pelvis", 0, 13),
                (0, "impulse", "net", "D2 Bip01 Spine2", 0, 44), (34, "contact", "block", "I-13 Rifle", 0, 1))]

    def verify(self):
        (self.path / "settings.json").write_text(json.dumps(self.settings), encoding="utf-8")
        write_csv(self.path / "frames.csv", self.frames)
        write_csv(self.path / "events.csv", self.events)
        return verify_take(self.path)

    def test_measure_both_hands_by_phase(self):
        self.frames[145-START]["wrist_y"] = .18
        self.frames[7-START]["right_wrist_x"] = .02
        _, rows, contacts = self.verify()
        stats = summary(self.path.name, rows, contacts)
        self.assertEqual(stats["max_left_gap_down_cm"], 0)
        self.assertEqual(stats["max_left_gap_rising_cm"], 18)
        self.assertEqual(stats["max_right_gap_12_cm"], 2)
        self.assertEqual(stats["control_tick"], 214)

    def test_right_grip_is_checked_independently(self):
        self.frames[12-START]["right_wrist_y"] = .04
        with self.assertRaisesRegex(ValueError, "lost right grip"):
            self.verify()

    def test_rise_ik_preserves_the_raw_distance(self):
        for f in self.frames:
            rising = f["mode"] == "rising"
            f.update(rise_ik=int(rising), left_gap_before_ik_m=.12 if rising else 0)
        _, rows, contacts = self.verify()
        stats = summary(self.path.name, rows, contacts)
        self.assertEqual(stats["max_left_before_ik_rising_cm"], 12)
        self.assertEqual(stats["max_left_gap_rising_cm"], 0)
        self.frames[30 - START]["rise_ik"] = 1
        with self.assertRaisesRegex(ValueError, "IK outside active rise"):
            self.verify()

    def test_wrong_offset(self):
        self.settings["blockCenter"]["x"] = 0
        with self.assertRaisesRegex(ValueError, "blockCenter"):
            self.verify()

    def test_foot_depth_is_checked_through_the_end_of_the_take(self):
        for side, tick in (("left", 145), ("left", 191), ("right", 215), ("right", END)):
            with self.subTest(side=side, tick=tick):
                frame = self.frames[tick - START]
                frame[side + "_depth_m"] = .001
                with self.assertRaisesRegex(ValueError, f"{side} foot inside block at tick {tick}"):
                    self.verify()
                frame[side + "_depth_m"] = 0

    def test_dynamic_contacts_are_separate_from_rise_depth(self):
        self.frames[144 - START]["left_depth_m"] = .005
        self.frames[214 - START]["right_depth_m"] = .0004
        _, rows, contacts = self.verify()
        stats = summary(self.path.name, rows, contacts)
        self.assertAlmostEqual(stats["max_foot_depth_from_rise_cm"], .04)

    def test_invalid_foot_depth(self):
        self.frames[190 - START]["right_depth_m"] = float("nan")
        with self.assertRaisesRegex(ValueError, "invalid measurement"):
            self.verify()

    def test_missing_video_folder(self):
        self.settings["captureFps"] = 60
        with self.assertRaisesRegex(ValueError, "missing side"):
            self.verify()

    def test_changed_contact_in_repeat(self):
        original, replay = self.path / "original", self.path / "replay"
        for folder in (original, replay):
            for name in CASES:
                (folder / name).mkdir(parents=True)
                for file in ("inputs.csv", "frames.csv", "events.csv"):
                    write_csv(folder / name / file, [dict(tick=31, part="rifle")])
        compare_replay(replay, original)
        write_csv(replay / "active-block/events.csv", [dict(tick=31, part="hand")])
        with self.assertRaisesRegex(ValueError, "different part at tick 31"):
            compare_replay(replay, original)

    def test_missing_impulse(self):
        del self.events[3]
        with self.assertRaisesRegex(ValueError, "impulses"):
            self.verify()

    def test_empty_recovery(self):
        for f in self.frames:
            if f["mode"] == "rising":
                f["mode"] = "down"
        with self.assertRaisesRegex(ValueError, "recovery"):
            self.verify()
