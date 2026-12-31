import json
import math
import os
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
import unittest
from types import SimpleNamespace
from unittest.mock import patch

from check_demo06_win64 import (CheckError, M4_CHECKPOINTS, Route, SandboxRoute, SandboxTrace,
                                player_environment, verify_game_starts, verify_m4_checkpoints)
from m4_frame_times import build_report, stats


SHA = "a" * 40
RUN = "run-current"
SCENE = -1


def start(run=RUN, sha=SHA, scene=SCENE):
    return (f"KV-ROUTE SESSION run={run} scene={scene}\n"
            f"KV-PLAYABLE START mode=normal scene=CourtyardNiva sha={sha}\n")


def route_state(run=RUN, scene=SCENE, frame=1):
    return f"KV-ROUTE STATE run={run} scene={scene} frame={frame}\n"


class GameStartupTests(unittest.TestCase):
    def test_expect_one_game_start_for_each_scene_and_revision(self):
        game = f"KV-GAME START sha={SHA} scene=CourtyardNiva\n"
        for expected in (3, 4):
            log = (start() + game + route_state()) * expected
            verify_game_starts(log, SHA, expected)
            for broken in (log.replace(game, "", 1), log.replace(game, game * 2, 1),
                           log.replace(game, game.replace(SHA, "b" * 40), 1),
                           log.replace(game, game.replace("CourtyardNiva", "Boot"), 1),
                           log.replace(game, "NullReferenceException: missing mission\n" + game, 1),
                           log.replace(game, "", 1) + game):
                with self.subTest(expected=expected, broken=broken), self.assertRaises(CheckError):
                    verify_game_starts(broken, SHA, expected)


class FocusTests(unittest.TestCase):
    def setUp(self):
        self.events = []
        self.frame = 0
        self.menu, self.lock = 0, 1
        self.shots = 0
        desktop = SimpleNamespace(focused=lambda: True, key=self.key, button=self.button)
        process = SimpleNamespace(poll=lambda: None, returncode=None)
        self.host = Route(None, desktop, process, None, {})
        self.host.read_log = self.log
        self.host.note = lambda *a, **kw: None
        self.host.read()
        self.clock = 0

    def key(self, name, down):
        self.events.append((name, down))
        if down and name == "Escape":
            self.menu = 1 - self.menu
            self.lock = 1 - self.menu
        if down and name == "F8":
            self.lock = 0

    def button(self, down):
        self.events.append(("mouse", down))
        if down:
            self.assertEqual((self.menu, self.lock), (0, 0))
            self.lock = 1

    def log(self):
        self.frame += 1
        self.host.raw += (f"KV-ROUTE STATE run=- scene=5 frame={self.frame} mode=walk "
                          f"menu={self.menu} focus=1 lock={self.lock}\n")
        if not self.menu:
            self.host.raw += (f"KV-RANGE STATE run=- scene=5 frame={self.frame} gen=0 "
                              f"ready={self.lock} fx={self.lock} shots={self.shots} mag={8-self.shots}\n")
        return True

    def run_focus(self):
        def tick():
            self.clock += .1
            return self.clock
        with patch("check_demo06_win64.time.monotonic", side_effect=tick), patch("check_demo06_win64.time.sleep"):
            self.host.check_focus()

    def test_menu_freezes_range_then_unlock_and_click_restore_controls(self):
        self.run_focus()
        self.assertEqual(self.events, [(name, down) for name in ("Escape", "Escape", "F8", "mouse")
                                       for down in (True, False)])
        self.assertGreater(self.host.route_rows, self.host.range_rows)

    def test_unlock_must_hide_weapon_and_release_key_on_failure(self):
        def visible():
            self.log()
            self.host.raw = self.host.raw.replace("fx=0", "fx=1")
            return True
        self.host.read_log = visible
        with self.assertRaisesRegex(CheckError, "Unlocked"):
            self.run_focus()
        self.assertEqual(self.events[-1], ("F8", False))

    def test_resume_rejects_stale_weapon_state(self):
        def stale():
            self.log()
            if len(self.events) >= 3:
                self.host.raw = self.host.raw.replace(f"STATE run=- scene=5 frame={self.frame} gen",
                                                      "STATE run=- scene=5 frame=1 gen")
            return True
        self.host.read_log = stale
        with self.assertRaisesRegex(CheckError, "resum"):
            self.run_focus()

    def test_recapture_cannot_fire(self):
        def fire(down):
            self.button(down)
            self.shots = 1
        self.host.desktop.button = fire
        with self.assertRaisesRegex(CheckError, "fired"):
            self.run_focus()
        self.assertEqual(self.events[-1], ("mouse", False))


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

    def test_positioning_lengthens_presses_lost_inside_a_slow_frame(self):
        route = SandboxRoute.__new__(SandboxRoute)
        state = {"cz": -15.293, "impacts": 0}
        durations = []
        route.fresh = lambda **_: (state.copy(), {})
        route.note = lambda *_, **__: None

        def drive(key, seconds):
            durations.append(seconds)
            if seconds > .87:
                state["cz"] -= .19

        route.pulse = drive
        route.brake = lambda: state.copy()
        self.assertLessEqual(route.position_car(-15.3, "s", 0)["cz"], -15.3)
        self.assertEqual(len(durations), 2)

    def test_windshield_staging_at_one_second_frames(self):
        # #450: after the first front impact the car must cover another 36.8 m.
        # Approximate distances from observed reverse stops, not a physics model.
        route = SandboxRoute.__new__(SandboxRoute)
        state = dict(cz=10.438, cx=0, impacts=1, mode="cabin", dt=.97, frame=1520)
        route.fresh = lambda **_: (state.copy(), {})
        route.note = lambda *_, **__: None
        stops = []

        def drive(key, seconds):
            self.assertEqual(key, "s")
            self.assertLessEqual(seconds, 2.4)
            state["cz"] -= .856 if seconds >= 1.94 else .18
            stops.append(state["cz"])

        route.pulse = drive
        route.brake = lambda: state.copy()
        parked = route.position_car(-26.4, "s", 1)
        self.assertTrue(-30 < parked["cz"] <= -26.4)
        self.assertLessEqual(len(stops), 44)

    def test_windshield_positioning_still_rejects_collision_and_overshoot(self):
        for cz, impacts in ((-30, 1), (-26.41, 2)):
            route = SandboxRoute.__new__(SandboxRoute)
            row = dict(cz=cz, impacts=impacts, mode="cabin", dt=.97)
            route.fresh = lambda **_: (row, {})
            with self.subTest(row=row), self.assertRaisesRegex(CheckError, "collision or overshoot"):
                route.position_car(-26.4, "s", 1)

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


class BoxRouteTests(unittest.TestCase):
    def setUp(self):
        self.origin = (-11.55, -6.1)
        self.player = (-11.152, -4.519)
        self.box = self.origin
        self.pushes = 0
        self.range_run = RUN
        self.frame = 67
        self.log = start()
        self.keys = []
        self.commands = 0
        self.crouched = False
        self.on_key_down = lambda: None
        self.on_key_up = lambda: None
        desktop = SimpleNamespace(focused=lambda: True, key=self.key)
        process = SimpleNamespace(poll=lambda: None, returncode=None)
        self.route = SandboxRoute(SimpleNamespace(source_sha=SHA), desktop, process, None, {}, RUN)
        self.route.pass_number = 1
        self.route.read_log = self.read_log
        self.route.note = lambda *_, **__: None

    def key(self, name, down):
        if name == "ctrl":
            self.crouched = down
            return
        self.keys.append((name, down))
        if down:
            self.commands += 1
            self.on_key_down()
        else:
            self.on_key_up()

    def read_log(self):
        self.frame += 1
        x, z = self.player
        box_x, box_z = self.box
        self.log += f"{route_state(frame=self.frame).rstrip()} px={x} pz={z}\n"
        self.log += (f"KV-RANGE STATE run={self.range_run} scene={SCENE} frame={self.frame} gen=0 yaw=90 "
                     f"boxx={box_x} boxz={box_z} boxspeed=0 boxspin=0 "
                     f"boxpushes={self.pushes}\n")
        self.route.raw = self.log
        return True

    def oscillate(self):
        self.player = (-11.096, -5.565 if self.commands % 2 else -4.399)

    def move_box(self):
        self.box = (-11.632, -6.742)
        self.pushes = 2

    def assert_keys_released(self):
        self.assertFalse(self.crouched)
        self.assertEqual(len(self.keys), 2 * self.commands)
        for down, up in zip(self.keys[::2], self.keys[1::2]):
            self.assertEqual((down, up), ((down[0], True), (down[0], False)))

    def assert_waypoint_failure(self):
        with self.assertRaisesRegex(CheckError, r"Could not walk to waypoint"):
            self.route.push_box(self.origin)
        self.assertEqual(self.commands, 24)
        self.assert_keys_released()

    def test_overshooting_slow_frames_switch_to_crouch_walk(self):
        self.player = (-12.098, -4.92)

        def take_frame():
            x, z = self.player
            metres = .64 if self.crouched else 1.16
            self.player = (x + metres * {"w": 1, "s": -1}[self.keys[-1][0]], z)

        self.on_key_down = take_frame
        self.route.walk_to((-11.55, -5.0), .47)
        self.assertEqual([name for name, down in self.keys if down], ["w", "s"])
        self.assert_keys_released()

    def test_box_moved_during_approach(self):
        def take_step():
            self.oscillate()
            self.move_box()

        self.on_key_down = take_step
        try:
            displacement = self.route.push_box(self.origin)
        except CheckError as error:
            self.fail(f"After {self.commands} movement commands: {error}")
        self.assertAlmostEqual(displacement, math.dist(self.origin, self.box))
        self.assertEqual(self.keys, [("d", True), ("d", False)])

    def test_box_that_sways_back_is_pushed_again(self):
        def take_step():
            self.box = (-11.55, -6.21 if self.commands == 1 else -6.3)
            self.pushes = self.commands

        def release():
            if self.commands == 1:
                self.box = (-11.55, -6.14)

        self.on_key_down, self.on_key_up = take_step, release
        self.assertAlmostEqual(self.route.push_box(self.origin), .2)
        self.assertEqual(self.commands, 2)
        self.assert_keys_released()

    def test_box_moved_while_player_made_no_progress(self):
        self.on_key_down = self.move_box
        self.assertAlmostEqual(self.route.push_box(self.origin), math.dist(self.origin, self.box))
        self.assertEqual(self.commands, 1)
        self.assert_keys_released()

    def test_box_already_moved_before_approach(self):
        self.move_box()
        self.assertAlmostEqual(self.route.push_box(self.origin), math.dist(self.origin, self.box))
        self.assertEqual(self.keys, [])

    def test_unreachable_waypoint_without_box_movement_still_fails(self):
        self.on_key_down = self.oscillate
        self.assert_waypoint_failure()

    def test_box_displacement_without_a_recorded_push_still_fails(self):
        def take_step():
            self.oscillate()
            self.box = (-11.632, -6.742)

        self.on_key_down = take_step
        self.assert_waypoint_failure()

    def test_box_push_at_exact_displacement_threshold_still_fails(self):
        self.origin = self.box = (0.0, -6.1)
        self.player = (.398, -4.519)

        def take_step():
            self.player = (.454, -5.565 if self.commands % 2 else -4.399)
            self.box = (.08, -6.1)
            self.pushes = 2

        self.on_key_down = take_step
        self.assert_waypoint_failure()

    def test_box_push_from_an_old_launch_still_fails(self):
        def take_step():
            self.move_box()
            self.range_run = "run-old"

        self.on_key_down = take_step
        with self.assertRaisesRegex(CheckError, "Stale KV-RANGE STATE from a different launch"):
            self.route.push_box(self.origin)
        self.assertEqual(self.commands, 1)
        self.assert_keys_released()

    def test_box_push_from_an_old_pass_cannot_complete_the_current_pass(self):
        self.route.pass_number = 2
        self.move_box()
        with self.assertRaisesRegex(CheckError, "Box telemetry is from a different pass"):
            self.route.push_box(self.origin)
        self.assertEqual(self.keys, [])

    def test_focus_error_during_approach_is_reported(self):
        def take_step():
            self.move_box()
            self.route.desktop.focused = lambda: False

        self.on_key_down = take_step
        with self.assertRaisesRegex(CheckError, "Player lost desktop focus"):
            self.route.push_box(self.origin)
        self.assertEqual(self.commands, 1)
        self.assert_keys_released()

    def test_box_moved_after_reaching_waypoint(self):
        def take_step():
            if self.commands == 1:
                self.player = (-11.55, -5.0)
            else:
                self.move_box()

        self.on_key_down = take_step
        self.assertAlmostEqual(self.route.push_box(self.origin), math.dist(self.origin, self.box))
        self.assertEqual(self.commands, 2)
        self.assert_keys_released()


def synthetic_m4():
    """Two 300-frame scenes at 50 FPS, a 100 ms impact at frame 520 and slow excluded frames."""
    trace = SandboxTrace(RUN, SHA)
    log = start() + route_state()
    checkpoints = []
    frames = []
    for n in (1, 2):
        offset = 300 * (n - 1)
        for f in range(1, 301):
            ms = 100 if offset + f == 520 else 20
            if f in (1, 3, 20, 66, 299):
                ms = 900
            frames.append(dict(run=RUN, scene=-n, frame=offset + f, ms=ms, paused=f == 20))
        marks = (6, 20, 29, 36, 45, 60, 70, 80, 110, 150, 240, 260, 270, 290, 302)
        for name, f in zip(M4_CHECKPOINTS, marks, strict=True):
            if name == "reset":
                log += f"KV-RANGE RESET run={RUN} scene={-n} gen={n}\n"
                log += start(scene=-n-1) + route_state(scene=-n-1, frame=offset+301)
            if name in ("light_contact", "strong_contact"):
                count, hit = (1, 130) if name == "light_contact" else (2, 220)
                log += (f"KV-ROUTE CONTACT run={RUN} scene={-n} frame={offset+hit} "
                        f"count={count} target=turnaround\n")
            log += route_state(scene=-n-int(name == "reset"), frame=offset+f)
            trace.read(log)
            row = {"pass": n, "checkpoint": name, "status": "passed", "route": trace.route.copy()}
            if name in ("light_contact", "strong_contact"):
                row["contact"] = trace.contacts[-1].copy()
            checkpoints.append(row)
    data = dict(run=RUN, firstFrame=1, endFrame=601, endScene=-3, startupMs=1234, frames=frames,
                unity="6000.3.30f1", os="synthetic", cpu="Test CPU", gpu="Test GPU",
                api="Direct3D11", width=1920, height=1080, pipeline="URP", quality="High",
                vSync=0, targetFrameRate=-1, msaa=2)
    verify_m4_checkpoints(checkpoints)
    return data, checkpoints, trace


class FrameTimeTests(unittest.TestCase):
    def test_fresh_b_and_unlock_are_scoped_to_the_host_child(self):
        inherited = {"KVARTAL_ROUTE_RUN": "stale", "KVARTAL_ROUTE_UNLOCK": "1",
                     "KVARTAL_ROUTE_FRESH_B": "0", "KVARTAL_SETTINGS_DIR": "user"}
        with patch.dict(os.environ, inherited):
            for route in ("f1", "m4"):
                env, run = player_environment(route, False)
                self.assertEqual(env["KVARTAL_ROUTE_TRACE"], "1")
                self.assertEqual(env["KVARTAL_ROUTE_FRESH_B"], "1")
                self.assertEqual(env.get("KVARTAL_ROUTE_RUN"), run)
                self.assertEqual(env.get("KVARTAL_ROUTE_UNLOCK"), "1" if route == "f1" else None)
                self.assertNotIn("KVARTAL_SETTINGS_DIR", env)
            for key, value in inherited.items():
                self.assertEqual(os.environ[key], value)

    def test_collection_requires_explicit_m4_option_and_is_scoped_to_child_process(self):
        with patch.dict(os.environ, {"KVARTAL_M4_FRAMES": "1"}):
            for route in ("f1", "m4"):
                env, _ = player_environment(route, False)
                self.assertNotIn("KVARTAL_M4_FRAMES", env)
            self.assertEqual(os.environ["KVARTAL_M4_FRAMES"], "1")
        with self.assertRaisesRegex(CheckError, "requires --route m4"):
            player_environment("f1", True)
        env, run = player_environment("m4", True)
        self.assertEqual(env["KVARTAL_M4_FRAMES"], "1")
        self.assertEqual(env["KVARTAL_ROUTE_RUN"], run)
        self.assertRegex(run, "^[0-9a-f]{32}$")

    def setUp(self):
        self.data, self.rows, self.trace = synthetic_m4()

    def report(self):
        return build_report(self.data, self.rows, self.trace, "synthetic", "synthetic")

    def test_report_reads_only_current_player_capture_and_writes_two_passes(self):
        with TemporaryDirectory() as directory:
            out = Path(directory)
            route = SandboxRoute.__new__(SandboxRoute)
            route.log, route.trace = out / "Player.log", self.trace
            route.args, route.pass_number = SimpleNamespace(out=out), 2
            (out / "m4-old.json").write_text(json.dumps(self.data))
            with self.assertRaisesRegex(CheckError, "Missing M4 frame capture"):
                route.frame_report(self.rows, "synthetic")
            self.assertFalse((out / "frame-times.json").exists())
            (out / f"m4-{RUN}.json").write_text(json.dumps(self.data), encoding="utf-8-sig")
            with patch("builtins.print"):
                route.frame_report(self.rows, "synthetic")
            result = json.loads((out / "frame-times.json").read_text(encoding="utf-8"))
            self.assertEqual(result["passes"], self.report()["passes"])
            self.assertEqual(json.loads((out / "route.jsonl").read_text(encoding="utf-8"))["frame_times"],
                             result)

    def test_interpolated_percentiles_and_isolated_spike_in_second_strong_contact(self):
        values = stats([{"frame": n, "ms": ms} for n, ms in enumerate([20, 10, 40, 30])])
        self.assertEqual((values["p50_ms"], values["p95_ms"], values["p99_ms"]), (25, 38.5, 39.7))
        report = self.report()
        self.assertEqual((report["source_sha"], report["run"]), (SHA, RUN))
        self.assertEqual([p["scene"] for p in report["passes"]], [-1, -2])
        for p in report["passes"]:
            segments, excluded = p["segments"], p["excluded"]
            self.assertEqual(segments["walk"]["frames"], 73)
            self.assertEqual(segments["light_contact"]["frames"], 38)
            self.assertEqual(sum(s["frames"] for s in (*segments.values(), *excluded.values())), 300)
            for s in excluded.values():
                self.assertEqual(s["max_ms"], 900)
            for name, s in segments.items():
                if p["pass"] == 2 and name == "strong_contact":
                    self.assertEqual((s["frames"], s["p99_ms"], s["max_ms"]), (34, 73.6, 100))
                    self.assertEqual((s["contact_frame"], s["max_frame"]), (520, 520))
                else:
                    self.assertEqual(s["max_ms"], 20)

    def test_empty_walk_and_paused_impact_cannot_pass(self):
        for f in self.data["frames"]:
            if 7 <= f["frame"] <= 60 or 271 <= f["frame"] <= 290:
                f["paused"] = True
        with self.assertRaisesRegex(ValueError, "Empty walk segment in pass 1"):
            self.report()
        self.data["frames"][8]["paused"] = False
        self.data["frames"][519]["paused"] = True
        with self.assertRaisesRegex(ValueError, "Missing active frame for strong_contact"):
            self.report()

    def test_missing_duplicate_invalid_and_foreign_frames_fail(self):
        frames = self.data["frames"]
        sample = frames[519]
        for change in (dict(frame=519), dict(frame=521), dict(ms=0), dict(ms=float("nan")),
                       dict(ms=float("inf")), dict(run="old"), dict(scene=-1), dict(scene=-3)):
            frames[519] = dict(sample, **change)
            with self.subTest(change=change), self.assertRaises(ValueError):
                self.report()
        frames[519] = sample
        frames.pop()
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            self.report()

    def test_wrong_launch_reset_and_contacts_fail(self):
        for record, key, wrong in ((self.data, "run", "old"), (self.data, "endScene", -2),
                                   (self.rows[14]["route"], "scene", -1),
                                   (self.rows[10]["contact"], "run", "old"),
                                   (self.rows[10]["contact"], "frame", 221)):
            with self.subTest(key=key), patch.dict(record, {key: wrong}), self.assertRaises(ValueError):
                self.report()
        self.trace.contacts.pop()
        with self.assertRaisesRegex(ValueError, "Contact checkpoints"):
            self.report()


class FrameTimeStatisticsTests(unittest.TestCase):
    def test_empty_input(self):
        self.assertEqual(stats([]), {"frames": 0, "total_ms": 0})

    def test_singleton_input(self):
        self.assertEqual(
            stats([{"frame": 73, "ms": 12.5}]),
            {
                "frames": 1,
                "total_ms": 12.5,
                "p50_ms": 12.5,
                "p95_ms": 12.5,
                "p99_ms": 12.5,
                "max_ms": 12.5,
                "max_frame": 73,
                "avg_fps": 80,
            },
        )

    def test_unsorted_trace_with_tied_outliers(self):
        samples = [
            *({"frame": frame, "ms": 12} for frame in range(100, 146)),
            {"frame": 301, "ms": 80},
            *({"frame": frame, "ms": 8} for frame in range(200, 252)),
            {"frame": 42, "ms": 80},
            *({"frame": frame, "ms": 20} for frame in range(400, 404)),
        ]
        original_samples = [sample.copy() for sample in samples]

        result = stats(samples)

        # Sorted durations: 52 at 8 ms, 46 at 12 ms, 4 at 20 ms, 2 at 80 ms.
        # The zero-based ranks are 51.5 (8 to 12), 97.85 (12 to 20),
        # and 101.97 (20 to 80). Two tied maxima still leave p99 interpolated.
        # The durations add up to 1208 ms, so 104 frames / 1.208 s is 86.09 FPS.
        self.assertEqual(
            result,
            {
                "frames": 104,
                "total_ms": 1208,
                "p50_ms": 10,
                "p95_ms": 18.8,
                "p99_ms": 78.2,
                "max_ms": 80,
                "max_frame": 301,  # The first maximum in input order.
                "avg_fps": 86.09,
            },
        )
        self.assertEqual(samples, original_samples)


if __name__ == "__main__":
    if sys.argv[1:] == ["--example"]:
        print(json.dumps(build_report(*synthetic_m4(), "synthetic", "synthetic"), indent=2))
    else:
        unittest.main(verbosity=2)
