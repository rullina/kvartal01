import unittest
from types import SimpleNamespace
from unittest.mock import patch

from check_demo06_win64 import CheckError, M4_CHECKPOINTS, SandboxRoute, SandboxTrace, verify_m4_checkpoints


SHA = "a" * 40
RUN = "run-current"
SCENE = -1


def start(run=RUN, sha=SHA, scene=SCENE):
    return (f"KV-ROUTE SESSION run={run} scene={scene}\n"
            f"KV-PLAYABLE START mode=normal scene=CourtyardNiva sha={sha}\n")


def route_state(run=RUN, scene=SCENE, frame=1):
    return f"KV-ROUTE STATE run={run} scene={scene} frame={frame}\n"


class SandboxTraceTests(unittest.TestCase):
    def test_waits_for_a_complete_line_and_reads_two_reloads(self):
        trace = SandboxTrace(RUN, SHA)
        log = start() + route_state()
        trace.read(log[:-1])
        self.assertEqual(trace.route_rows, 0)
        trace.read(log)
        self.assertEqual(trace.route_rows, 1)
        for generation in (1, 2):
            old_scene = -generation
            new_scene = old_scene - 1
            log += f"KV-RANGE RESET run={RUN} scene={old_scene} gen={generation}\n"
            log += start(scene=new_scene) + route_state(scene=new_scene, frame=generation + 1)
            trace.read(log)
        self.assertEqual(trace.scenes, [-1, -2, -3])
        self.assertEqual((trace.starts, trace.resets, trace.route_rows), (3, 2, 3))

    def test_wrong_sha_fails(self):
        with self.assertRaisesRegex(CheckError, "Unexpected player revision"):
            SandboxTrace(RUN, SHA).read(start(sha="b" * 40))

    def test_stale_lines_fail_even_with_the_right_build_sha(self):
        for log in (start(run="run-old"), start() + route_state(run="run-old"),
                    start() + route_state() + route_state(),
                    start() + f"KV-RANGE RESET run={RUN} scene={SCENE} gen=1\n"
                    + start(scene=-2) + route_state()):
            with self.subTest(log=log), self.assertRaisesRegex(CheckError, "Stale"):
                SandboxTrace(RUN, SHA).read(log)

    def test_scene_reload_without_b_fails(self):
        with self.assertRaisesRegex(CheckError, "without the expected B reset"):
            SandboxTrace(RUN, SHA).read(start() + start(scene=-2))

    def test_missing_checkpoint_fails_in_the_correct_pass(self):
        checkpoints = [{"pass": n, "checkpoint": name, "status": "passed"}
                       for n in (1, 2) for name in M4_CHECKPOINTS]
        verify_m4_checkpoints(checkpoints)
        missing = [r for r in checkpoints if (r["pass"], r["checkpoint"]) != (2, "strong_contact")]
        with self.assertRaisesRegex(CheckError, "pass 2, strong_contact"):
            verify_m4_checkpoints(missing)

    def test_second_contact_requires_a_larger_physx_impulse(self):
        light = {"count": 1, "impulse": 7800, "dv": 6.5, "damage": .10, "mesh": .22}
        strong = {"count": 2, "impulse": 13000, "dv": 10.75, "damage": .26, "mesh": .43}
        SandboxRoute.check_stronger_contact(light, strong)
        for impulse in (7800, 7799):
            with self.subTest(impulse=impulse), self.assertRaisesRegex(CheckError, "impulse did not increase"):
                SandboxRoute.check_stronger_contact(light, dict(strong, impulse=impulse))

    def test_positioning_releases_throttle_without_waiting_for_live_telemetry(self):
        route = SandboxRoute.__new__(SandboxRoute)
        state = {"cz": -9.0, "impacts": 0}
        pulses, stops = [], []
        route.fresh = lambda **_: (state.copy(), {})
        route.note = lambda *_, **__: None

        def drive(key, seconds):
            pulses.append((key, seconds))
            state["cz"] -= .099

        def brake():
            stops.append(state["cz"])
            return state.copy()

        route.pulse, route.brake = drive, brake
        parked = route.position_car(-15.3, "s", 0)
        self.assertLessEqual(parked["cz"], -15.3)
        self.assertEqual(len(pulses), 64)
        self.assertEqual(len(pulses), len(stops))
        self.assertTrue(all(key == "s" and .75 <= seconds <= 2.4 for key, seconds in pulses))

    def test_positioning_completes_long_approach_at_low_frame_rate(self):
        route = SandboxRoute.__new__(SandboxRoute)
        state = {"cz": -32.325, "impacts": 1}
        durations = []
        route.fresh = lambda **_: (state.copy(), {})
        route.note = lambda *_, **__: None

        def drive(key, seconds):
            self.assertEqual(key, "w")
            durations.append(seconds)
            # At low frame rates a short pulse may move the car by just one physics update.
            state["cz"] += .18 if seconds < 1.35 else .8

        route.pulse = drive
        route.brake = lambda: state.copy()
        parked = route.position_car(-17, "w", 1)
        self.assertGreaterEqual(parked["cz"], -17)
        self.assertLess(len(durations), 48)
        self.assertGreater(durations[0], 1.35)
        self.assertLess(durations[-1], 1)

    def test_brake_reapplies_input_when_telemetry_still_reports_reverse(self):
        route = SandboxRoute.__new__(SandboxRoute)
        route.route = {"frame": 330}
        route.read = lambda: None
        route.alive = lambda: None
        route.note = lambda *_, **__: None
        keys = []
        route.desktop = SimpleNamespace(key=lambda name, down: keys.append((name, down)))
        now = 0.0
        parked = {"frame": 357, "handbrake": 1, "pedal": 0, "speed": 0}

        def wait(label, predicate, seconds, *, record):
            nonlocal now
            self.assertFalse(predicate(dict(parked, frame=330), {}))
            now = 4.1
            still_reversing = {"frame": 355, "handbrake": 0, "pedal": -1, "speed": 0}
            self.assertFalse(predicate(still_reversing, {}))
            self.assertFalse(predicate(dict(parked, frame=355), {}))
            self.assertFalse(predicate(dict(parked, frame=356, speed=.12), {}))
            self.assertTrue(predicate(parked, {}))
            return parked, {}

        route.wait = wait
        with patch("check_demo06_win64.time.monotonic", side_effect=lambda: now):
            self.assertEqual(route.brake(), parked)
        self.assertEqual(keys, [("space", True), ("w", False), ("s", False),
                                ("space", False), ("space", True), ("space", False)])

    def test_walking_keys_follow_the_camera_after_leaving_the_car(self):
        player = {"px": 0, "pz": 0}
        for point, yaw, key in (((-2, 0), 90, "s"), ((0, 2), 90, "a"),
                                ((0, 2), 270, "d"), ((2, 0), 0, "d")):
            with self.subTest(point=point, yaw=yaw):
                self.assertEqual(SandboxRoute.walking_key(point, player, {"yaw": yaw}), (key, 2))


if __name__ == "__main__":
    unittest.main(verbosity=2)
