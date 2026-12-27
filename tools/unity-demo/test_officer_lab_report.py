"""Synthetic OfficerLabStage rows exercise the report without Unity or video."""
import unittest
from pathlib import Path

import officer_lab_report as report


class OfficerLabReportTests(unittest.TestCase):
    def test_light_contact_preserves_control(self):
        events = {"B49": [dict(kind="decision", detail="flinch", tick="0", hp="263.25")]}
        self.assertIn("Flinch", next(report.gameplay_rows(events)))
        self.assertEqual(report.control_summary(dict(outcome="held_mode", control_return_ms=0)),
                         "Control stayed active.")
        self.assertIn("did not return", report.control_summary(dict(outcome="disabled", control_return_ms="")))
        self.assertIn("130 ms", report.control_summary(dict(outcome="stagger_recovered", control_return_ms=130)))

    def setUp(self):
        self.inputs, self.frames, self.events = [], {}, {}
        for i in range(1, 6):
            for suffix in ("open", "block"):
                name = f"A{i:02}-{suffix}"
                self.inputs.append(dict(id=name, method="A", block=str(int(suffix == "block")),
                                        holdout=str(int(i == 5)), end_tick="0"))
                self.frames[name] = [dict(tick=str(t), dynamic="0", hp="300",
                                          pelvis_x="0", pelvis_y="1", pelvis_z="0",
                                          left_ground=str(int(i != 4)), right_ground=str(int(i != 3)),
                                          left_block="0", right_block="0", left_gap_m=".1", right_gap_m=".1")
                                     for t in range(report.START, 1)]
                self.events[name] = [dict(kind="input", flag="1", point_x="0", point_y="0", point_z="0")]
        self.checks = [dict(id=name, passed="1") for name in
                       ("camera_shift", "before_second_reset", "reset_1", "reset_2")]
        self.inputs.append(dict(id="B-series", method="B", block="0", end_tick="360"))
        self.frames["B-series"] = [dict(tick=str(t), mode="animated") for t in range(report.START, 361)]
        self.series = self.events["B-series"] = [dict(kind="shot", flag="1")]
        for tick in ("0", "30", "60"):
            self.series.extend([dict(kind="input", detail="rifle", tick=tick, damage="28"),
                                dict(kind="hit", detail="torso", tick=tick, damage="28"),
                                dict(kind="decision", detail="stagger", tick=tick)])

    def verify(self):
        report.verify(self.inputs, self.frames, self.events, self.checks, Path(__file__), 0)

    def test_spaced_plate_hits_stay_upright(self):
        self.verify()

    def test_third_hit_fall_is_a_regression(self):
        self.series[-1]["detail"] = "fall"
        with self.assertRaisesRegex(ValueError, "B-series.*fall"):
            self.verify()

    def test_wrong_timing_damage_or_zone_is_rejected(self):
        for key, value in (("tick", "61"), ("damage", "1"), ("detail", "arm")):
            with self.subTest(key=key):
                hit = self.series[-2]
                original = hit[key]
                hit[key] = value
                with self.assertRaisesRegex(ValueError, "B-series"):
                    self.verify()
                hit[key] = original

    def test_forbidden_shots_still_fail(self):
        self.series[0]["flag"] = "0"
        with self.assertRaisesRegex(ValueError, "prohibited state"):
            self.verify()

    def test_report_uses_recorded_falls_even_without_validation(self):
        series = dict(hits=3, damage="28", fall_commands=0)
        heavy = dict(hits=1, damage="50", fall_commands=1)
        self.assertIn("3 × 28 damage produced 0 fall commands", report.fall_summary(heavy, series))
        series["fall_commands"] = 1
        self.assertIn("3 × 28 damage produced 1 fall command.", report.fall_summary(heavy, series))
