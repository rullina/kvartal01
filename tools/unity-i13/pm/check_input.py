"""Exercise the instrumented Win64 player on an isolated Wine/X11 display."""
import argparse
import math
from pathlib import Path
import re
import subprocess
import time


TICK = "I13 PM TICK "
INPUT = "I13 PM INPUT "
FIELDS = re.compile(r"(\w+)=(\([^)]*\)|\S+)")


def vector(fields, key):
    return tuple(map(float, fields[key][1:-1].split(",")))


class Player:
    def __init__(self, log, window):
        self.log = log
        self.tick = None
        self.samples = []
        self.xdo("windowactivate", "--sync", window)

    @staticmethod
    def xdo(*args):
        subprocess.run(["xdotool", *args], check=True, timeout=10)

    def wait(self, predicate, context):
        deadline = time.monotonic() + 15
        while time.monotonic() < deadline:
            line = self.log.readline()
            if not line:
                time.sleep(.02)
                continue
            if line.startswith(INPUT):
                self.samples.append(dict(FIELDS.findall(line)))
            if line.startswith(TICK):
                self.tick = dict(FIELDS.findall(line))
            if predicate(line):
                return
        raise RuntimeError(f"Timed out waiting for {context}. Last tick: {self.tick}")

    def wait_tick(self, predicate, context):
        self.wait(lambda line: line.startswith(TICK) and predicate(self.tick), context)
        return self.tick

    def key_until(self, key, predicate, context):
        self.xdo("keydown", key)
        try:
            self.wait(predicate, context)
        finally:
            self.xdo("keyup", key)

    def reset(self, key, engine):
        prefix = f"I13 START {engine} "
        # Baseline players log the original scene title.
        titles = ("PM on the move", "ПМ на ходу")
        starts = tuple(prefix + title + " " for title in titles)
        self.key_until(key, lambda line: line.startswith(starts), prefix)
        self.wait_tick(lambda tick: tick["drawn"] == "True", "draw completion")

    def walk_to(self, key, axis, target, sign):
        self.key_until(key, lambda line: line.startswith(TICK)
                       and sign * vector(self.tick, "pos")[axis] >= sign * target, f"{key} to {target}")
        self.wait_tick(lambda tick: vector(tick, "move") == (0, 0), f"release {key}")

    def aim(self, pressed, effective):
        self.xdo("mousedown" if pressed else "mouseup", "3")
        self.wait_tick(lambda tick: tick["aim"] == str(effective), "aim state")
        self.settle()

    def settle(self):
        last = int(self.tick["tick"])
        self.wait_tick(lambda tick: int(tick["tick"]) >= last + 12, "12 idle ticks")

    def look(self, dx, dy, scaled):
        self.settle()
        first = self.tick
        first_sample = len(self.samples)
        self.xdo("mousemove_relative", "--", str(dx), str(dy))
        self.wait_tick(lambda tick: vector(tick, "look") != (0, 0), "mouse command")
        applied = self.tick
        self.settle()

        # With X11, extra samples can occur in frames between fixed steps.
        # Sum the input and compare to final camera angles across those steps.
        motion = [vector(sample, "motion") for sample in self.samples[first_sample:]
                  if sample["accepted"] == "True"]
        assert motion, self.samples[first_sample:]
        sign_x = (dx > 0) - (dx < 0)
        sign_y = (dy > 0) - (dy < 0)
        raw_x, raw_y = map(sum, zip(*motion))
        assert (raw_x * sign_x > 0 if dx else raw_x == 0), motion
        assert (raw_y * sign_y < 0 if dy else raw_y == 0), motion
        scale = .72 if scaled else 1
        expected = (raw_x * scale, -raw_y * scale)
        delta = tuple(float(self.tick[key]) - float(first[key]) for key in ("yaw", "pitch"))
        for measured, wanted in zip(delta, expected):
            assert math.isclose(measured, wanted, abs_tol=.003), (delta, expected)
        assert self.tick["pos"] == first["pos"] and self.tick["cam"] == first["cam"], (first, self.tick)
        yaw, pitch = (math.radians(float(self.tick[key])) for key in ("yaw", "pitch"))
        forward = (math.sin(yaw) * math.cos(pitch), -math.sin(pitch), math.cos(yaw) * math.cos(pitch))
        for measured, wanted in zip(vector(self.tick, "forward"), forward):
            assert math.isclose(measured, wanted, abs_tol=.0002), (self.tick, forward)
        assert vector(applied, "kick") == (0, 0) and self.tick["shots"] == "0", applied
        return tuple(round(value, 4) for value in delta)

    def shot(self):
        # Hold LMB until its edge is consumed, then release it before the next shot.
        self.xdo("mousedown", "1")
        try:
            tick = self.wait_tick(lambda sample: sample["result"] == "fired", "fresh LMB")
        finally:
            self.xdo("mouseup", "1")
        assert (tick["mag"], tick["reserve"], tick["shots"], tick["bullets"]) == ("7", "40", "1", "1"), tick

    def run(self, baseline):
        for scene_key, engine in [("2", "ARSA"), ("Tab", "Open Delirium++")]:
            self.reset(scene_key, engine)
            self.reset("b", engine)
            start = vector(self.tick, "pos")
            path = [start]
            for key, axis, target, sign in [
                ("a", 0, -2, -1), ("w", 2, 1.7, 1), ("d", 0, 3.4, 1),
                ("s", 2, -5, -1), ("a", 0, 0, -1),
            ]:
                self.walk_to(key, axis, target, sign)
                path.append(vector(self.tick, "pos"))

            directions = [(-36, 0), (36, 0), (0, -36), (0, 36)]
            free = [self.look(dx, dy, False) for dx, dy in directions]
            self.aim(True, True)
            ads = [self.look(dx, dy, True) for dx, dy in directions]

            self.reset("b", engine)  # Keep holding RMB across B.
            assert self.tick["hold"] == str(baseline) and self.tick["aim"] == "False", self.tick
            # Measure speed from consecutive ticks away from the target and walls.
            self.xdo("keydown", "w")
            try:
                first = self.wait_tick(lambda tick: vector(tick, "move") == (0, 1), "W applied")
                second = self.wait_tick(lambda tick: vector(tick, "move") == (0, 1), "next W tick")
            finally:
                self.xdo("keyup", "w")
            speed = (vector(second, "pos")[2] - vector(first, "pos")[2]) * 60
            assert math.isclose(speed, 2.15 if baseline else 3.48, abs_tol=.01), speed
            self.wait_tick(lambda tick: vector(tick, "move") == (0, 0), "release W")
            held = self.look(36, 0, baseline)
            self.aim(False, False)
            self.aim(True, True)
            self.aim(False, False)

            self.shot()
            self.reset("b", engine)
            self.settle()
            assert all(self.tick[key] == "0" for key in ("shots", "bullets", "hits")), self.tick
            assert (self.tick["mag"], self.tick["reserve"]) == ("8", "40"), self.tick
            self.shot()
            self.key_until("r", lambda line: line.startswith(TICK) and self.tick["reload"] == "True",
                           "reload edge")
            self.wait_tick(lambda tick: (tick["mag"], tick["reserve"]) == ("8", "39"), "reload finished")
            print(f"{engine}: path (x,z)={[(x, z) for x, _, z in path]}, "
                  f"free yaw/pitch={free}, ADS={ads}, RMB across B={speed:.2f} m/s, yaw/pitch={held}",
                  flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("log", type=Path, help="Player log from -kvI13 -p7PmInput")
    parser.add_argument("window", help="X11 window ID on the test DISPLAY")
    parser.add_argument("--baseline", action="store_true", help="Expect RMB slowdown after B on the base")
    args = parser.parse_args()
    with args.log.open(encoding="utf-8") as log:
        player = Player(log, args.window)
        try:
            player.run(args.baseline)
        finally:
            player.xdo("mouseup", "1", "mouseup", "3")


if __name__ == "__main__":
    main()
