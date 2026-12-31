#!/usr/bin/env python3
"""Exercise the packaged CourtyardNiva twice using desktop input.

Run with Python 3.10+, Pillow and an interactive Windows desktop. On Linux,
run inside an isolated X11 desktop with Wine, xdotool and ImageMagick.
The executable receives no command-line arguments. KVARTAL_ROUTE_TRACE=1
enables position and gameplay diagnostics. The host requests a fresh scene
on physical B with KVARTAL_ROUTE_FRESH_B=1. F1 uses KVARTAL_ROUTE_UNLOCK=1
for a real F8 cursor release followed by mouse recapture. --route m4 --frame-times also requests
passive frame timings in this player process (KVARTAL_M4_FRAMES=1).
"""

import argparse
from contextlib import contextmanager, nullcontext
import hashlib
import json
import math
import os
from pathlib import Path
import platform
import re
import shutil
import subprocess
import sys
import time
import uuid

from m4_frame_times import build_report


SCAN = {"w": 0x11, "a": 0x1E, "s": 0x1F, "d": 0x20, "e": 0x12, "c": 0x2E,
        "space": 0x39, "b": 0x30, "Escape": 0x01, "F8": 0x42, "ctrl": 0x1D}
ROUTE = "KV-ROUTE STATE "
RANGE = "KV-RANGE STATE "
START = re.compile(r"^KV-PLAYABLE START mode=normal scene=CourtyardNiva sha=([0-9a-f]{40})\s*$", re.M)
RANGE_KEYS = ("gen", "yaw", "pitch", "ex", "ey", "ez", "shots", "mag",
              "reserve", "target", "targethp", "pane", "officer", "alert",
              "reply", "body", "hp", "bullets", "shards", "ready", "fx")

FIRING_LINE = (-1.90, 9.10)
TARGET = (2.10, 1.25, 11.19)
PANE = (7.55, 1.80, 4.00)
STOP = (1.394, 6.358)
PLAYER_POS = ("px", "py", "pz")
CAR_POS = ("cx", "cy", "cz")
BOX_POS = ("boxx", "boxy", "boxz")
BOX_ROT = ("boxqx", "boxqy", "boxqz", "boxqw")
M4_CHECKPOINTS = (
    "yard_spawn", "school_entry", "npc_passage", "prop_moved", "school_exit",
    "driver_door", "seated", "camera", "road", "light_contact", "strong_contact",
    "stopped", "car_exit", "on_foot", "reset",
)


class CheckError(RuntimeError):
    pass


def require(condition, detail):
    if not condition:
        raise CheckError(detail)


def read_fields(line, prefix):
    fields = {}
    for token in line.removeprefix(prefix).split():
        key, value = token.split("=", 1)
        try:
            if key != "run":
                value = float(value)
        except ValueError:
            pass
        fields[key] = value
    return fields


def distance(point, row, keys=("px", "pz")):
    return math.hypot(*(row[key] - value for key, value in zip(keys, point)))


def angle_delta(goal, actual):
    return (goal - actual + 180) % 360 - 180


class WineDesktop:
    def __init__(self):
        require(os.environ.get("DISPLAY"), "Wine requires an interactive X11 display.")
        for tool in ("wine", "xdotool", "import"):
            require(shutil.which(tool), f"Missing desktop dependency {tool}.")
        self.window = None

    def xdo(self, *args):
        result = subprocess.run(["xdotool", *map(str, args)], capture_output=True,
                                text=True, timeout=6)
        require(result.returncode == 0, f"xdotool {args} failed: {result.stderr.strip()}")
        return result.stdout.strip()

    def find_and_focus(self, _):
        if self.window:
            return True
        try:
            windows = self.xdo("search", "--onlyvisible", "--name", "^Kvartal01")
        except CheckError:
            return False
        if not windows:
            return False
        self.window = windows.splitlines()[-1]
        self.xdo("windowfocus", "--sync", self.window)
        return True

    def focused(self):
        return self.xdo("getwindowfocus") == self.window

    def key(self, name, down):
        self.xdo("keydown" if down else "keyup", name)

    def button(self, down):
        self.xdo("mousedown" if down else "mouseup", "1")

    def move(self, dx, dy):
        self.xdo("mousemove_relative", "--", dx, dy)

    def frame(self, path):
        result = subprocess.run(["import", "-window", self.window, str(path)],
                                capture_output=True, text=True, timeout=12)
        require(result.returncode == 0, f"Window capture failed: {result.stderr.strip()}")

    def close(self):
        self.xdo("key", "Alt+F4")


class WindowsDesktop:
    def __init__(self):
        import ctypes as ct
        from ctypes import wintypes as wt

        class Mouse(ct.Structure):
            _fields_ = [("dx", wt.LONG), ("dy", wt.LONG), ("mouseData", wt.DWORD),
                        ("flags", wt.DWORD), ("time", wt.DWORD),
                        ("extra", ct.c_size_t)]

        class Keyboard(ct.Structure):
            _fields_ = [("vk", wt.WORD), ("scan", wt.WORD), ("flags", wt.DWORD),
                        ("time", wt.DWORD), ("extra", ct.c_size_t)]

        class Payload(ct.Union):
            _fields_ = [("mouse", Mouse), ("key", Keyboard)]

        class Input(ct.Structure):
            _anonymous_ = ("payload",)
            _fields_ = [("type", wt.DWORD), ("payload", Payload)]

        self.Mouse, self.Keyboard, self.Input = Mouse, Keyboard, Input
        self.ct, self.wt = ct, wt
        self.api = ct.WinDLL("user32", use_last_error=True)
        self.api.SetProcessDPIAware()
        self.api.GetForegroundWindow.restype = wt.HWND
        self.window_callback = ct.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)
        self.api.EnumWindows.argtypes = [self.window_callback, wt.LPARAM]
        self.api.GetWindowThreadProcessId.argtypes = [wt.HWND, ct.POINTER(wt.DWORD)]
        self.api.IsWindowVisible.argtypes = [wt.HWND]
        self.api.GetWindowTextLengthW.argtypes = [wt.HWND]
        self.api.GetWindowTextW.argtypes = [wt.HWND, wt.LPWSTR, ct.c_int]
        self.api.SetForegroundWindow.argtypes = [wt.HWND]
        self.api.GetClientRect.argtypes = [wt.HWND, ct.POINTER(wt.RECT)]
        self.api.ClientToScreen.argtypes = [wt.HWND, ct.POINTER(wt.POINT)]
        self.api.PostMessageW.argtypes = [wt.HWND, wt.UINT, wt.WPARAM, wt.LPARAM]
        self.api.SendInput.argtypes = [wt.UINT, ct.POINTER(Input), ct.c_int]
        self.window = None

    def find_and_focus(self, pid):
        @self.window_callback
        def visit(window, _):
            creator = self.wt.DWORD()
            self.api.GetWindowThreadProcessId(window, self.ct.byref(creator))
            if creator.value == pid and self.api.IsWindowVisible(window):
                size = self.api.GetWindowTextLengthW(window)
                name = self.ct.create_unicode_buffer(size + 1)
                self.api.GetWindowTextW(window, name, size + 1)
                if name.value.startswith("Kvartal01"):
                    self.window = window
                    return False
            return True

        self.api.EnumWindows(visit, 0)
        if self.window:
            if not self.focused():
                self.api.SetForegroundWindow(self.window)
            return self.focused()
        return False

    def focused(self):
        return self.api.GetForegroundWindow() == self.window

    def send(self, event):
        require(self.api.SendInput(1, self.ct.byref(event), self.ct.sizeof(event)) == 1,
                f"SendInput failed with Windows error {self.ct.get_last_error()}.")

    def key(self, name, down):
        event = self.Input(type=1)
        event.key = self.Keyboard(0, SCAN[name], 8 if down else 10, 0, 0)
        self.send(event)

    def button(self, down):
        event = self.Input(type=0)
        event.mouse = self.Mouse(0, 0, 0, 2 if down else 4, 0, 0)
        self.send(event)

    def move(self, dx, dy):
        event = self.Input(type=0)
        event.mouse = self.Mouse(dx, dy, 0, 1, 0, 0)
        self.send(event)

    def frame(self, path):
        from PIL import ImageGrab
        rect, origin = self.wt.RECT(), self.wt.POINT()
        require(self.api.GetClientRect(self.window, self.ct.byref(rect))
                and self.api.ClientToScreen(self.window, self.ct.byref(origin)),
                "Could not read Windows player client bounds.")
        bounds = (origin.x, origin.y, origin.x + rect.right, origin.y + rect.bottom)
        ImageGrab.grab(bbox=bounds, all_screens=True).save(path)

    def close(self):
        self.api.PostMessageW(self.window, 0x0010, 0, 0)  # WM_CLOSE


class Route:
    def __init__(self, args, desktop, process, logs, prior_logs):
        self.args = args
        self.desktop = desktop
        self.process = process
        self.logs = logs
        self.prior_logs = prior_logs
        self.raw = ""
        self.log = None
        self.route = {}
        self.range = {}
        self.route_rows = 0
        self.range_rows = 0
        self.pass_number = 0
        self.yaw_gain, self.pitch_gain = .12, .12

    def note(self, label, **fields):
        row = {"label": label, "pass": self.pass_number, **fields}
        with (self.args.out / "route.jsonl").open("a", encoding="utf-8") as output:
            output.write(json.dumps(row, ensure_ascii=False) + "\n")
        print(label, flush=True)

    def read_log(self):
        if not self.log:
            self.log = next((p for p, stamp in log_files(self.logs()).items()
                             if self.prior_logs.get(p) != stamp), None)
        if not self.log:
            return False
        self.raw = self.log.read_text(encoding="utf-8", errors="replace")
        return True

    def read(self):
        if not self.read_log():
            return
        # Unity may be part way through writing the current line when the log is read.
        lines = self.raw.splitlines() if self.raw.endswith("\n") else self.raw.splitlines()[:-1]
        routes = [line for line in lines if line.startswith(ROUTE)]
        ranges = [line for line in lines if line.startswith(RANGE)]
        if len(routes) > self.route_rows:
            self.route_rows = len(routes)
            self.route = read_fields(routes[-1], ROUTE)
        if len(ranges) > self.range_rows:
            self.range_rows = len(ranges)
            self.range = read_fields(ranges[-1], RANGE)

    def alive(self):
        require(self.process.poll() is None,
                f"Player exited before the route completed (status {self.process.returncode}).")
        require(self.desktop.focused(), "Player lost desktop focus.")

    def wait(self, label, predicate, seconds=8, *, record=True):
        deadline = time.monotonic() + seconds
        while time.monotonic() < deadline:
            self.alive()
            self.read()
            if self.route and self.range and predicate(self.route, self.range):
                if record:
                    self.note(label, route=self.route, range=self.range)
                return self.route, self.range
            time.sleep(.04)
        raise CheckError(f"Timed out waiting for {label}. Route={self.route}, range={self.range}")

    def fresh(self, count=1, *, range_state=True):
        rows = self.range_rows if range_state else self.route_rows
        return self.wait("fresh telemetry", lambda r, g: (
            self.range_rows if range_state else self.route_rows) >= rows + count,
            seconds=5, record=False)

    @contextmanager
    def held(self, name):
        self.alive()
        self.desktop.key(name, True)
        try:
            yield
        finally:
            self.desktop.key(name, False)

    def pulse(self, name, duration=.18):
        with self.held(name):
            if name in {"e", "c"}:
                self.fresh()
            time.sleep(duration)

    def click(self):
        self.alive()
        self.desktop.button(True)
        try:
            self.fresh()
            time.sleep(.18)
        finally:
            self.desktop.button(False)

    def capture(self, label):
        from PIL import Image
        self.alive()
        path = self.args.out / f"p{self.pass_number}-{label}.png"
        for _ in range(16):
            self.desktop.frame(path)
            with Image.open(path) as frame:
                width, height = frame.size
                sample = list(frame.convert("RGB").resize((64, 36)).getdata())
                colors = {(r >> 4, g >> 4, b >> 4) for r, g, b in sample}
                pink = sum(r > 205 and g < 50 and b > 205 for r, g, b in sample)
            if width >= 400 and height >= 280 and len(colors) >= 12 and pink < len(sample) * .02:
                self.note(f"Captured {path.name}", width=width, height=height,
                          sha256=hashlib.sha256(path.read_bytes()).hexdigest())
                return path.read_bytes()
            time.sleep(.6)
        raise CheckError(f"Rendered client frame is blank, too small or shows missing materials: {path}")

    def orient(self, yaw, pitch):
        # Unity camera yaw turns right; positive X rotation is down. Keep each
        # relative move below the available cursor travel even on a narrow window.
        unchanged = 0
        _, current = self.fresh()
        for _ in range(34):
            delta_yaw = angle_delta(yaw, current["yaw"])
            delta_pitch = angle_delta(pitch, current["pitch"])
            if max(abs(delta_yaw), abs(delta_pitch)) <= .75:
                return
            dx = max(-155, min(155, round(delta_yaw / self.yaw_gain)))
            dy = max(-100, min(100, round(delta_pitch / self.pitch_gain)))
            self.alive()
            self.desktop.move(dx, dy)
            _, moved = self.fresh()
            yaw_change = angle_delta(moved["yaw"], current["yaw"])
            pitch_change = angle_delta(moved["pitch"], current["pitch"])
            unchanged = unchanged + 1 if abs(yaw_change) + abs(pitch_change) < .09 else 0
            require(unchanged < 5, "Relative desktop mouse movement did not reach the Unity camera.")
            if abs(dx) >= 8 and abs(yaw_change) >= .2:
                self.yaw_gain = yaw_change / dx
            if abs(dy) >= 8 and abs(pitch_change) >= .2 and abs(moved["pitch"]) < 79:
                self.pitch_gain = pitch_change / dy
            current = moved
        raise CheckError(f"Camera did not converge to yaw {yaw:.2f}, pitch {pitch:.2f}.")

    def walk_to(self, point, tolerance=.60):
        for _ in range(15):
            r, _ = self.fresh(range_state=False)
            remaining = distance(point, r)
            if remaining < tolerance:
                self.note(f"Reached waypoint {point}", route=r)
                return
            self.orient(math.degrees(math.atan2(point[0] - r["px"], point[1] - r["pz"])), 0)
            self.pulse("w", min(.65, max(.11, remaining / 3.5 - .04)))
        raise CheckError(f"Could not walk to waypoint {point}; position was {self.route}.")

    def aim_at(self, point):
        _, current = self.fresh()
        dx, dy, dz = (value - current[key] for key, value in zip(("ex", "ey", "ez"), point))
        self.orient(math.degrees(math.atan2(dx, dz)), -math.degrees(math.atan2(dy, math.hypot(dx, dz))))

    def shoot(self, point, label, result):
        self.aim_at(point)
        _, state = self.fresh()
        prior = state["shots"]
        self.click()
        return self.wait(label, lambda r, g: g["shots"] == prior + 1
                         and g["mag"] == state["mag"] - 1 and result(g), seconds=5)

    def check_focus(self):
        # Paused frames still report the cursor but do not tick the weapon.
        initial, baseline = self.fresh(range_state=False)
        scene, generation = initial["scene"], baseline["gen"]

        def cursor(label, after, menu, locked):
            return self.wait(label, lambda r, g:
                             r["frame"] > after and r["scene"] == scene and r["mode"] == "walk"
                             and r["focus"] == 1 and r["menu"] == menu and r["lock"] == locked)[0]

        def weapon(label, edge, ready):
            _, state = self.wait(label, lambda r, g:
                                 r["scene"] == g["scene"] == scene and g["gen"] == generation
                                 and r["focus"] == 1 and r["menu"] == 0 and r["lock"] == ready
                                 and g["frame"] >= edge["frame"] and g["ready"] == g["fx"] == ready)
            require(state["shots"] == 0 and state["mag"] == 8, f"{label}: weapon fired.")

        weapon("PM ready before pause", initial, 1)
        with self.held("Escape"):
            paused = cursor("Menu paused and cursor unlocked", initial["frame"], 1, 0)
        released = cursor("Escape released while paused", paused["frame"], 1, 0)
        with self.held("Escape"):
            resumed = cursor("Menu resumed and cursor locked", released["frame"], 0, 1)
        weapon("PM ready after resume", resumed, 1)

        # Test click recapture separately, outside the menu, so both the
        # disabled weapon and the suppressed first click remain observable.
        with self.held("F8"):
            unlocked = cursor("Unlocked cursor on foot", resumed["frame"], 0, 0)
        weapon("Unlocked cursor disables PM", unlocked, 0)
        self.click()
        captured = cursor("Click recaptured cursor", unlocked["frame"], 0, 1)
        weapon("First click only restores controls", captured, 1)
        _, resume = self.fresh(3)
        require(resume["shots"] == 0 and resume["mag"] == 8,
                "The click used to recapture the cursor also fired.")

    @staticmethod
    def restored(g):
        return (g["shots"], g["mag"], g["reserve"], g["target"], g["targethp"],
                g["pane"], g["officer"], g["alert"], g["reply"], g["body"],
                g["hp"], g["bullets"], g["shards"]) == (0, 8, 40, 0, 100, 0, 0, 0, 0, 0, 100, 0, 0)

    def route_pass(self, initial_gen=None, original_spawn=None):
        spawn, baseline = self.wait("Walking spawn with pristine gameplay",
                                    lambda r, g: r["mode"] == "walk" and r["near"] == 0
                                    and g["ready"] == 1 and g["fx"] == 1 and self.restored(g)
                                    and (initial_gen is None or g["gen"] == initial_gen))
        start_player, start_car = (spawn["px"], spawn["pz"]), (spawn["cx"], spawn["cz"])
        if original_spawn:
            require(distance(original_spawn[0], spawn) < .2
                    and distance(original_spawn[1], spawn, ("cx", "cz")) < .2,
                    "Reset did not restore the original player and car positions.")
        self.capture("01-courtyard")

        self.pulse("e")
        far, _ = self.fresh(3, range_state=False)
        require(far["mode"] == "walk" and far["near"] == 0,
                "The player entered from outside the driver's door reach.")
        with self.held("w"):
            self.wait("Reached driver's door", lambda r, g: r["mode"] == "walk"
                      and r["near"] == 1 and distance(start_player, r) > 1.5)
        self.pulse("e")
        seated, _ = self.wait("Seated in exterior view", lambda r, g: r["mode"] == "exterior"
                              and g["ready"] == 0 and g["fx"] == 0)
        exterior = self.capture("02-exterior")

        self.click()
        _, protected = self.fresh(3)
        require(protected["shots"] == 0 and protected["mag"] == 8 and protected["officer"] == 0,
                "Seated trigger operated or SWAT activated before exit.")

        blocked_events = self.raw.count("KV-ROUTE EXIT_BLOCKED speed")
        with self.held("w"):
            self.wait("Accelerated and left the initial parking position",
                      lambda r, g: r["mode"] == "exterior" and r["speed"] > 2
                      and distance(start_car, r, ("cx", "cz")) > 3)
            self.pulse("e")
            self.wait("Exit at speed rejected", lambda r, g: r["mode"] == "exterior"
                      and self.raw.count("KV-ROUTE EXIT_BLOCKED speed") > blocked_events, 4)
            self.pulse("c")
            self.wait("Cabin camera while driving", lambda r, g: r["mode"] == "cabin"
                      and r["speed"] > 1, 4)
        with self.held("space"):
            self.wait("Braked from driving speed", lambda r, g: abs(r["speed"]) < .14, 10)
            require(self.capture("03-cabin") != exterior, "Cabin and exterior screenshots are identical.")
        self.pulse("c")
        self.wait("Returned to exterior camera", lambda r, g: r["mode"] == "exterior", 4)
        for _ in range(9):
            stopped, _ = self.fresh(range_state=False)
            if distance(STOP, stopped, ("cx", "cz")) <= 2.2:
                break
            with self.held("w" if stopped["cz"] < STOP[1] else "s"):
                self.wait("Creeping towards the Stop marker",
                          lambda r, g: abs(r["speed"]) > 1.7, 10)
            with self.held("space"):
                stopped, _ = self.wait("Stopped the Niva",
                                       lambda r, g: abs(r["speed"]) < .14, 10)
        require(distance(STOP, stopped, ("cx", "cz")) <= 3.1,
                f"The car stopped outside the Stop area: {stopped}.")

        self.pulse("e", .13)
        exit_row, _ = self.wait("Exited alongside the stopped car", lambda r, g: r["mode"] == "walk"
                                and g["officer"] == 1 and distance((stopped["cx"], stopped["cz"]), r) < 3
                                and distance(start_player, r) > 2)
        self.capture("04-after-exit")
        self.wait("Walking controls and PM enabled after exit", lambda r, g: g["ready"] == 1 and g["fx"] == 1)
        self.pulse("s", .36)
        walked, _ = self.fresh(2, range_state=False)
        require(distance((exit_row["px"], exit_row["pz"]), walked) >= .65
                and distance((stopped["cx"], stopped["cz"]), walked, ("cx", "cz")) < .45,
                "Continuing on foot after exit did not move the player independently of the car.")
        self.orient(0, 0)
        self.capture("05-after-step-and-turn")
        if walked["px"] > stopped["cx"]:
            self.walk_to((3.10, 9.10))
        self.walk_to(FIRING_LINE)
        self.capture("06-firing-line")

        self.check_focus()

        self.shoot(TARGET, "PM hit the target exactly once",
                   lambda g: g["target"] == 1 and g["targethp"] == 75 and g["alert"] == 1)
        self.capture("07-target-hit")
        self.shoot(PANE, "PM broke the window with a second shot",
                   lambda g: g["pane"] == 1 and g["target"] == 1)
        self.capture("08-window-broken")
        _, encounter = self.wait("SWAT replied and damaged the player",
                                 lambda r, g: g["reply"] >= 1 and g["hp"] < 100, seconds=15)
        if {"swx", "swy", "swz"}.issubset(encounter):
            self.aim_at((encounter["swx"], encounter["swy"] + 1.35, encounter["swz"]))
        self.capture("09-swat")
        resets = self.raw.count("KV-RANGE RESET")
        with self.held("b"):
            self.wait("B key registered", lambda r, g: self.raw.count("KV-RANGE RESET") > resets,
                      seconds=5, record=False)
        _, final = self.wait("B restored ammo, health, targets, glass and SWAT",
                             lambda r, g: g["gen"] == baseline["gen"] + 1
                             and self.restored(g) and r["mode"] == "walk"
                             and distance(start_player, r) < .2
                             and distance(start_car, r, ("cx", "cz")) < .2)
        self.capture("10-reset")
        return final["gen"], (start_player, start_car)


def verify_game_starts(raw, sha, expected):
    """A pilot marker alone cannot establish successful game-root installation."""
    count = 0
    pending = False
    for line in raw.splitlines():
        if line.startswith("KV-PLAYABLE START "):
            match = START.fullmatch(line)
            require(not pending and match and match[1] == sha, f"Missing or invalid game start before {line}")
            pending = True
        elif line.startswith("KV-GAME START "):
            require(pending and line == f"KV-GAME START sha={sha} scene=CourtyardNiva",
                    f"Duplicate, out-of-order or invalid game start: {line}")
            count += 1
            pending = False
        elif re.match(r"^[\w.]*Exception:", line):
            raise CheckError(f"Player exception during game route: {line}")
    require(not pending and count == expected, f"Expected {expected} game starts, saw {count}.")


def log_files(paths):
    files = {}
    for path in paths:
        try:
            stat = path.stat()
        except FileNotFoundError:
            continue
        files[path] = (stat.st_ino, stat.st_size, stat.st_mtime_ns)
    return files


class SandboxTrace:
    """Collect complete log lines and bind each to this launch and scene load."""

    def __init__(self, run_id, source_sha):
        self.run_id = run_id
        self.source_sha = source_sha
        self.complete = ""
        self.scenes = []
        self.first_frames = {}
        self.starts = 0
        self.resets = 0
        self.route = {}
        self.range = {}
        self.route_rows = 0
        self.range_rows = 0
        self.contacts = []

    def read(self, raw):
        complete = raw[:raw.rfind("\n") + 1]
        require(complete.startswith(self.complete), "Player.log changed during the run.")
        for line in complete[len(self.complete):].splitlines():
            self.read_line(line)
        self.complete = complete

    def read_line(self, line):
        session = "KV-ROUTE SESSION "
        reset = "KV-RANGE RESET "
        touch = "KV-ROUTE TOUCH "
        contact = "KV-ROUTE CONTACT "
        if line.startswith("KV-PLAYABLE START "):
            match = START.fullmatch(line)
            require(match and match[1] == self.source_sha,
                    f"Unexpected player revision or mode: {line}")
            require(len(self.scenes) == self.starts + 1, "START is missing a fresh session marker.")
            self.starts += 1
            return
        prefix = next((p for p in (session, reset, ROUTE, RANGE, touch, contact) if line.startswith(p)), None)
        if prefix is None:
            return
        row = read_fields(line, prefix)
        require(row.get("run") == self.run_id, f"Stale {prefix.strip()} from a different launch.")
        scene = row["scene"]
        if prefix == session:
            require(scene not in self.scenes and self.starts == len(self.scenes) == self.resets,
                    f"Scene {scene} loaded without the expected B reset.")
            self.scenes.append(scene)
            self.route, self.range = {}, {}
            return
        require(self.scenes and scene == self.scenes[-1] and self.starts == len(self.scenes),
                f"Stale {prefix.strip()} for scene {scene}.")
        if prefix == reset:
            require(row["gen"] == self.starts == self.resets + 1, "Unexpected reset generation.")
            self.resets += 1
        elif prefix == ROUTE:
            require(row["frame"] > self.route.get("frame", -1), "Stale route frame.")
            self.first_frames.setdefault(scene, row["frame"])
            self.route = row
            self.route_rows += 1
        elif prefix == RANGE:
            require(row["gen"] == self.starts - 1 and row["frame"] > self.range.get("frame", -1),
                    "Stale range frame or generation.")
            self.range = row
            self.range_rows += 1
        elif prefix == contact:
            require(not self.contacts or row["frame"] >= self.contacts[-1]["frame"],
                    "Stale contact frame.")
            require(not self.contacts or self.contacts[-1]["scene"] != scene
                    or row["count"] > self.contacts[-1]["count"], "Stale contact index.")
            self.contacts.append(row)


def verify_m4_checkpoints(rows):
    expected = [(n, stage) for n in (1, 2) for stage in M4_CHECKPOINTS]
    actual = [(row["pass"], row["checkpoint"]) for row in rows if row.get("status") == "passed"]
    for index, (pass_number, stage) in enumerate(expected):
        require(index < len(actual) and actual[index] == (pass_number, stage),
                f"Missing or out-of-order checkpoint: pass {pass_number}, {stage}.")
    require(len(actual) == len(expected), "Unexpected extra checkpoints.")


class SandboxRoute(Route):
    def __init__(self, args, desktop, process, logs, prior_logs, run_id):
        super().__init__(args, desktop, process, logs, prior_logs)
        self.trace = SandboxTrace(run_id, args.source_sha)
        self.checkpoint = "startup"

    def read(self):
        if self.read_log():
            self.trace.read(self.raw)
            self.route, self.range = self.trace.route, self.trace.range
            self.route_rows, self.range_rows = self.trace.route_rows, self.trace.range_rows

    def frame_report(self, checkpoints, environment):
        source = self.log.with_name(f"m4-{self.trace.run_id}.json")
        require(source.is_file(), "Missing M4 frame capture. Check the Win64 build and the two B resets.")
        raw = self.args.out / "frames.json"
        shutil.move(source, raw)
        report = build_report(json.loads(raw.read_text(encoding="utf-8-sig")), checkpoints,
                              self.trace, environment, platform.platform())
        path = self.args.out / "frame-times.json"
        path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        self.note("M4 frame times: frame-times.json", frame_times=report)
        print("pass segment         frames   p50 ms   p95 ms   p99 ms   max ms  peak frame  avg FPS")
        for result in report["passes"]:
            for name, s in result["segments"].items():
                print(f"{result['pass']:4} {name:15} {s['frames']:6} {s['p50_ms']:8.2f} {s['p95_ms']:8.2f}"
                      f" {s['p99_ms']:8.2f} {s['max_ms']:8.2f} {s['max_frame']:11} {s['avg_fps']:8.2f}")

    @contextmanager
    def at(self, name):
        self.checkpoint = name
        self.note(f"M4 pass {self.pass_number} started {name}", status="started", checkpoint=name)
        evidence = {}
        yield evidence
        route, range_state = self.fresh(range_state=False)
        self.note(f"M4 pass {self.pass_number} {name}", status="passed", checkpoint=name,
                  route=route, range=range_state, **evidence)

    @staticmethod
    def pristine(r, g):
        return (r["mode"] == "walk" and r["near"] == 0 and r["speed"] < .14
                and r["damage_ready"] == 1 and r["impacts"] == r["damage"] == r["mesh"] == 0
                and g["ready"] == 1 and g["fx"] == 1 and g["adults"] == 3
                and g["npc_arrivals"] == 0
                and g["boxpushes"] == 0 and g["boxspeed"] < .04 and g["boxspin"] < .04
                and Route.restored(g))

    @staticmethod
    def same_spawn(origin, r, g):
        first_r, first_g = origin
        return (math.dist([first_r[k] for k in PLAYER_POS], [r[k] for k in PLAYER_POS]) < .12
                and math.dist([first_r[k] for k in CAR_POS], [r[k] for k in CAR_POS]) < .12
                and first_r["gear"] == r["gear"]
                and abs(angle_delta(first_r["cyaw"], r["cyaw"])) < 1
                and abs(angle_delta(first_g["yaw"], g["yaw"])) < 1
                and abs(first_g["pitch"] - g["pitch"]) < 1
                and math.dist([first_g[k] for k in BOX_POS], [g[k] for k in BOX_POS]) < .035
                and abs(sum(first_g[k] * g[k] for k in BOX_ROT)) > .997)

    @staticmethod
    def walking_key(point, r, g):
        dx, dz = point[0] - r["px"], point[1] - r["pz"]
        yaw = math.radians(g["yaw"])
        forward = dx * math.sin(yaw) + dz * math.cos(yaw)
        right = dx * math.cos(yaw) - dz * math.sin(yaw)
        if abs(forward) >= abs(right):
            return ("w" if forward > 0 else "s"), abs(forward)
        return ("d" if right > 0 else "a"), abs(right)

    def walk_to(self, point, tolerance=.60, *, stop_when=None):
        previous, crouched = None, False
        for _ in range(24):
            r, g = self.fresh(range_state=False)
            if stop_when is not None and stop_when(g):
                return g
            if max(abs(point[0] - r["px"]), abs(point[1] - r["pz"])) <= tolerance:
                self.note(f"Reached waypoint {point}", route=r)
                return
            key, remaining = self.walking_key(point, r, g)
            start = (r["px"], r["pz"])
            step = min(1.45, max(.12, remaining - tolerance * .80))
            # A slow frame moves up to 1.2 m, wider than a tight window: after an overshoot, crouch-walk.
            crouched = crouched or {previous, key} in ({"w", "s"}, {"a", "d"})
            previous = key
            with self.held("ctrl") if crouched else nullcontext(), self.held(key):
                _, g = self.wait(f"walking toward {point} with {key}",
                                 lambda row, state: (stop_when is not None and stop_when(state))
                                 or distance(start, row) >= step, 10, record=False)
            if stop_when is not None and stop_when(g):
                return g
        raise CheckError(f"Could not walk to waypoint {point}: {self.route}")

    def check_civilian_detour(self):
        self.walk_to((-14.55, -5))
        # The wall stops the player at the north side of the civilian's path.
        # This works with whole keyboard steps on a slow software-rendered frame.
        self.walk_to((-14.55, -2.20))
        standing, civilian = self.fresh(2)
        arrivals = civilian["npc_arrivals"]
        detour = None

        def passed_player(r, g):
            nonlocal detour
            if (abs(g["npc_x"] - r["px"]) < .54 and g["npc_z"] < -3.04
                    and abs(g["npc_z"] - r["pz"]) >= .46
                    and distance((standing["px"], standing["pz"]), r) < .13):
                detour = (g["npc_x"], g["npc_z"])
            return detour is not None and g["npc_arrivals"] >= arrivals + 2

        _, arrived = self.wait("civilian walks around the stationary player and reaches both ends",
                               passed_player, 22)
        self.walk_to((standing["px"], -5))
        self.walk_to((-11.7, -5))
        return {"player": [standing["px"], standing["pz"]], "detour": detour,
                "arrivals": arrived["npc_arrivals"] - arrivals}

    def push_box(self, origin):
        generation = self.pass_number - 1

        def displacement(box):
            return distance(origin, box, ("boxx", "boxz"))

        def pushed(box):
            require(box["gen"] == generation, "Box telemetry is from a different pass.")
            return box["boxpushes"] > 0 and displacement(box) > .08

        def retained():
            # A push can tip the box, which then sways back. Reset sees only the resting offset.
            self.fresh(2)
            _, box = self.wait("school box at rest", lambda r, g: g["boxspeed"] < .04 and g["boxspin"] < .04,
                               record=False)
            return displacement(box) if pushed(box) else None

        for _ in range(4):
            _, box = self.fresh()
            if not pushed(box):
                target = (box["boxx"], box["boxz"])
                if self.walk_to((target[0], target[1] + 1.1), .47, stop_when=pushed) is None:
                    r, g = self.fresh(range_state=False)
                    if not pushed(g):
                        key, _ = self.walking_key(target, r, g)
                        with self.held(key):
                            self.wait("push the school box or pass its edge", lambda r, g: pushed(g)
                                      or r["pz"] < target[1] - .35, 14, record=False)
            offset = retained()
            if offset is not None:
                return offset
        raise CheckError(f"The school box did not retain a measurable displacement: {self.range}")

    def brake(self):
        self.read()
        frame = self.route["frame"]
        with self.held("space"):
            retry_at = time.monotonic() + 4

            def stopped(row, _):
                nonlocal frame, retry_at
                if row["frame"] <= frame:
                    return False
                if row["handbrake"] == 1 and row["pedal"] == 0:
                    return row["speed"] < .11
                if time.monotonic() >= retry_at:
                    self.note("Reapplying handbrake after unacknowledged input", route=row)
                    for key in ("w", "s", "space"):
                        self.desktop.key(key, False)
                    self.desktop.key("space", True)
                    frame = row["frame"]
                    retry_at = time.monotonic() + 4
                return False

            return self.wait("handbrake received and car fully stopped", stopped, 20, record=False)[0]

    def position_car(self, z, key, expected_impacts, contact_cursor=None):
        """Use short drives and confirm each stop before moving again."""
        direction = -1 if key == "s" else 1

        def contacted():
            return contact_cursor is not None and len(self.trace.contacts) > contact_cursor

        max_pulses, stretch = 64, 0.0
        for attempt in range(max_pulses + 1):
            row, _ = self.fresh(range_state=False)
            if contacted():
                return row
            within_road = row["cz"] > -30 if direction < 0 else row["cz"] < 7
            require(row["impacts"] == expected_impacts and within_road,
                    f"Unexpected collision or overshoot while positioning on the road: {row}")
            remaining = direction * (z - row["cz"])
            if remaining <= 0:
                return row
            if attempt == max_pulses:
                break
            # Telemetry can arrive in bursts under software rendering. Release the
            # accelerator on a timer, then use telemetry to confirm the car stopped.
            duration = .75 + remaining * .16 + stretch
            if key == "s" and row.get("mode") == "cabin":
                # W-03 can render at ~1 Hz under Wine. One sampled reverse frame
                # moves only ~0.18 m. Allow two samples plus input jitter even
                # near the staging point, retaining the hard throttle cutoff.
                duration = max(duration, 2.25 * row["dt"])
            self.pulse(key, min(2.4, duration))
            parked = self.brake()
            # A press and release inside one slow frame is never read: hold longer next time.
            if abs(parked["cz"] - row["cz"]) < .01:
                stretch += .4
            self.note("Road positioning stop", route=parked)
            if contacted():
                return parked
        raise CheckError(f"Could not position the Niva at z={z}.")

    def hit_barrier(self, staging_z=None):
        before, _ = self.fresh(range_state=False)
        cursor = len(self.trace.contacts)
        if staging_z is not None:
            self.position_car(staging_z, "s", before["impacts"], contact_cursor=cursor)
        if len(self.trace.contacts) == cursor:
            with self.held("s"):
                self.wait("new PhysX contact at turnaround", lambda r, g:
                          len(self.trace.contacts) > cursor, 28, record=False)
        hit = self.trace.contacts[cursor]
        require(hit["target"] == "turnaround" and abs(hit["z"] + 34.09) < .5
                and hit["count"] > before["impacts"] and hit["impulse"] > 0 and hit["dv"] >= .85,
                f"Expected a new collision with the turnaround barrier: {hit}")
        require(hit["panels"] >= 1 and hit["mesh"] > before["mesh"] + .001
                and hit["damage"] > before["damage"], f"Contact did not deform the body: {hit}")
        self.brake()
        return hit

    def check_windshield_on_road(self):
        self.checkpoint = "windshield"
        self.walk_to((-1.7, -9))
        self.wait("driver door reached for W-03", lambda r, g: r["near"] == 1)
        with self.held("e"):
            self.wait("seated for W-03", lambda r, g: r["mode"] == "exterior")
        with self.held("c"):
            self.wait("stock windshield visible in the cabin", lambda r, g:
                      r["mode"] == "cabin" and r["windshield"] == 0 and r["windshield_displayed"] == 1)
        self.capture("windshield-original")

        for state, label in ((1, "cracked"), (2, "laminated")):
            cursor = len(self.trace.contacts)
            staged = self.position_car(-26.4, "s", state - 1)
            require(len(self.trace.contacts) == cursor and -30 < staged["cz"] <= -26.4
                    and abs(staged["cx"]) < 1.2, f"Could not stage the front contact: {staged}")
            with self.held("w"):
                self.wait("front contact while driving through the courtyard",
                          lambda r, g: len(self.trace.contacts) > cursor, 38, record=False)
            hit = self.trace.contacts[cursor]
            require(abs(hit["z"] - 12.20) < .5 and hit["count"] == state and hit["glass"] > 0,
                    f"Expected a front contact that changes the glazing: {hit}")
            self.brake()
            self.wait(f"{label} windshield material visible in the cabin", lambda r, g:
                      r["mode"] == "cabin" and r["windshield"] == state and r["windshield_displayed"] == 1)
            self.capture("windshield-" + label)
            self.note(f"W-03 {label} glass after PhysX contact", checkpoint="windshield-" + label,
                      contact=hit)

        old_scene = self.trace.scenes[-1]
        with self.held("b"):
            self.wait("B registered after the glazing drive", lambda r, g: self.trace.resets == 3)
        self.wait("B restored original windshield and car", lambda r, g:
                  r["scene"] != old_scene and g["gen"] == 3 and self.pristine(r, g)
                  and r["windshield"] == 0 and r["windshield_displayed"] == 1, 45)
        self.note("PASS W-03: cabin materials changed after both front contacts and reset with B")

    @staticmethod
    def check_stronger_contact(light, strong):
        require(strong["impulse"] > light["impulse"],
                f"Second PhysX contact impulse did not increase: "
                f"{light['impulse']:.3f} -> {strong['impulse']:.3f} N·s.")
        require(strong["count"] > light["count"] and strong["dv"] > max(light["dv"] * 1.25, light["dv"] + .65)
                and strong["damage"] > light["damage"] and strong["mesh"] > light["mesh"] + .001,
                f"Second contact did not add a stronger dent: light={light}, strong={strong}")

    def route_pass(self, origin=None):
        generation = self.pass_number - 1
        with self.at("yard_spawn"):
            spawn, baseline = self.wait("pristine courtyard spawn", lambda r, g:
                                        g["gen"] == generation and self.pristine(r, g), 40)
            require(distance((-5.6, -8.95), spawn) < .15
                    and distance((0, -9), spawn, ("cx", "cz")) < .15,
                    f"Unexpected courtyard spawn: {spawn}")
            if origin is None:
                origin = spawn, baseline
            require(self.same_spawn(origin, spawn, baseline), "Spawn differs from the first pass.")
            self.capture("courtyard")

        with self.at("school_entry"):
            self.walk_to((-5.6, -5))
            self.walk_to((-8.7, -5))
            self.walk_to((-10.8, -5))
            self.wait("inside school", lambda r, g: r["px"] < -10.15 and r["mode"] == "walk")
        with self.at("npc_passage") as evidence:
            self.walk_to((-13.85, -5))
            self.wait("clear aisle by adult NPCs", lambda r, g: g["adults"] == 3
                      and .45 < g["npc_gap"] < 2.65 and r["px"] < -13.2)
            self.capture("school")
            evidence["civilian_detour"] = self.check_civilian_detour()
        with self.at("prop_moved") as evidence:
            evidence["displacement_m"] = self.push_box((baseline["boxx"], baseline["boxz"]))
        with self.at("school_exit"):
            self.walk_to((-10.8, -5))
            self.walk_to((-8.7, -5))
            self.walk_to((-6.2, -5))
            self.wait("outside school in courtyard", lambda r, g: r["px"] > -7 and r["mode"] == "walk")
        with self.at("driver_door"):
            self.walk_to((-5.6, -8.95))
            r, g = self.fresh(range_state=False)
            key, _ = self.walking_key((-1.5, -9), r, g)
            with self.held(key):
                self.wait("driver door reached", lambda r, g: r["near"] == 1 and r["mode"] == "walk", 12)
        with self.at("seated"):
            with self.held("e"):
                self.wait("seated in exterior view", lambda r, g: r["mode"] == "exterior" and g["ready"] == 0)
        with self.at("camera"):
            with self.held("c"):
                self.wait("cabin camera active", lambda r, g: r["mode"] == "cabin"
                          and distance((r["cx"], r["cz"]), g, ("ex", "ez")) < .9)
            self.capture("cabin")
        with self.at("road"):
            row = self.position_car(-15.3, "s", 0)
            require(abs(row["cx"]) < 1.3 and row["mode"] == "cabin",
                    f"The car did not reach the light-contact approach cleanly: {row}")
        with self.at("light_contact") as evidence:
            light = self.hit_barrier(staging_z=-25.8)
            evidence["contact"] = light
        with self.at("strong_contact") as evidence:
            run_up = self.position_car(-17, "w", expected_impacts=1)
            require(abs(run_up["cx"]) < 1.3, f"The car left the road before the strong contact: {run_up}")
            evidence["approach_start_z"] = run_up["cz"]
            strong = self.hit_barrier()
            self.check_stronger_contact(light, strong)
            evidence["contact"] = strong
        with self.at("stopped"):
            stopped = self.brake()
            require(stopped["cz"] < -28.5 and stopped["damage"] >= strong["damage"],
                    f"The Niva did not stop in the turnaround: {stopped}")
            with self.held("c"):
                self.wait("exterior camera restored", lambda r, g: r["mode"] == "exterior")
            self.capture("turnaround")
        with self.at("car_exit"):
            with self.held("e"):
                exit_row, _ = self.wait("exited at the stopped Niva", lambda r, g: r["mode"] == "walk"
                                        and g["ready"] == 1 and distance((stopped["cx"], stopped["cz"]), r) < 2.5)
        with self.at("on_foot"):
            self.walk_to((exit_row["px"], exit_row["pz"] + 1.65))
            walked, _ = self.fresh(range_state=False)
            require(walked["pz"] - exit_row["pz"] > .75
                    and distance((stopped["cx"], stopped["cz"]), walked, ("cx", "cz")) < .20,
                    f"The player did not move independently of the car: {walked}")
        with self.at("reset") as evidence:
            previous, box = self.fresh()
            box_offset = math.dist([baseline[k] for k in BOX_POS], [box[k] for k in BOX_POS])
            require(previous["impacts"] == 2, f"Expected exactly two damaging contacts before B: {previous}")
            require(box["boxpushes"] > 0 and box_offset > .06 and previous["mesh"] >= strong["mesh"],
                    "Displaced box and deformed mesh must persist until B is pressed.")
            evidence["before_reset"] = {"box_distance_m": box_offset, "mesh_m": previous["mesh"],
                                        "damage": previous["damage"]}
            old_scene = self.trace.scenes[-1]
            with self.held("b"):
                self.wait("B registered in the active scene", lambda r, g:
                          self.trace.resets == generation + 1, 20, record=False)
            self.wait("B restored player, car, mesh and box", lambda r, g:
                      r["scene"] != old_scene and g["gen"] == generation + 1
                      and self.trace.resets == generation + 1
                      and self.pristine(r, g) and self.same_spawn(origin, r, g), 45)
            self.capture("reset")
        return origin


def player_environment(route, frame_times):
    require(not frame_times or route == "m4", "--frame-times requires --route m4.")
    env = os.environ.copy()
    env["KVARTAL_ROUTE_TRACE"] = "1"
    env["KVARTAL_ROUTE_FRESH_B"] = "1"
    for key in ("KVARTAL_ROUTE_RUN", "KVARTAL_ROUTE_UNLOCK", "KVARTAL_M4_FRAMES", "KVARTAL_SETTINGS_DIR"):
        env.pop(key, None)
    if route == "f1":
        env["KVARTAL_ROUTE_UNLOCK"] = "1"
    run_id = uuid.uuid4().hex if route == "m4" else None
    if run_id:
        env["KVARTAL_ROUTE_RUN"] = run_id
        if frame_times:
            env["KVARTAL_M4_FRAMES"] = "1"
    return env, run_id


def run(args):
    env, run_id = player_environment(args.route, args.frame_times)
    require(args.player.is_file() and args.player.name.lower() == "kvartal01.exe",
            "Select the extracted Kvartal01.exe.")
    args.out.mkdir(parents=True, exist_ok=True)
    require(not any((args.out / name).exists() for name in ("route.jsonl", "frames.json", "frame-times.json")),
            "Use a fresh output directory for each run.")
    if sys.platform == "win32":
        from ctypes import windll
        require(not args.wine_prefix, "--wine-prefix is only available on Linux.")
        require(windll.user32.GetShellWindow(), "Use an interactive Windows desktop.")
        command = [str(args.player)]
        environment = "Windows desktop / D3D11"
        root = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow"
        logs = lambda: iter([root / "Kvartal" / "Kvartal01" / "Player.log"])
        desktop = WindowsDesktop()
    elif sys.platform.startswith("linux"):
        prefix = args.wine_prefix or args.out / "wine"
        env["WINEPREFIX"] = str(prefix)
        env.setdefault("WINEDEBUG", "-all")
        command = ["wine", str(args.player)]
        wine_version = subprocess.check_output(["wine", "--version"], text=True).strip()
        renderer = "software requested" if env.get("LIBGL_ALWAYS_SOFTWARE") == "1" else "system default"
        environment = f"Linux / X11 / {wine_version} / {renderer}"
        logs = lambda: (prefix / "drive_c" / "users").glob(
            "*/AppData/LocalLow/Kvartal/Kvartal01/Player.log")
        desktop = WineDesktop()
    else:
        raise CheckError("Run on Windows or on Linux with Wine and X11.")

    import PIL.Image  # Ensure screenshot support before starting the game.

    profile = args.out / "profile"
    profile.mkdir()  # Never inherit settings, saves or a previous run's profile.
    env["KVARTAL_SETTINGS_DIR"] = str(profile) if sys.platform == "win32" else "Z:" + str(profile).replace("/", "\\")
    prior_logs = log_files(logs())
    with (args.out / "console.log").open("wb") as console:
        process = subprocess.Popen(command, cwd=args.player.parent, env=env,
                                   stdout=console, stderr=subprocess.STDOUT)
        route = (SandboxRoute(args, desktop, process, logs, prior_logs, run_id) if run_id
                 else Route(args, desktop, process, logs, prior_logs))
        try:
            digest = hashlib.file_digest if hasattr(hashlib, "file_digest") else None
            with args.player.open("rb") as executable:
                exe_sha256 = (digest(executable, "sha256") if digest
                              else hashlib.sha256(executable.read())).hexdigest()
            route.note("Launched Kvartal01.exe without arguments", expected_sha=args.source_sha,
                       executable_sha256=exe_sha256, pid=process.pid, run_id=run_id,
                       environment=environment, os=platform.platform())
            deadline = time.monotonic() + 90
            while not desktop.find_and_focus(process.pid):
                require(process.poll() is None, f"Player exited during startup ({process.returncode}).")
                require(time.monotonic() < deadline, "The player did not acquire a window.")
                time.sleep(.15)

            def matches_source(_r, g):
                matches = START.findall(route.raw)
                require(not matches or matches == [args.source_sha], f"Unexpected player revision: {matches}")
                if matches:
                    require(set(RANGE_KEYS).issubset(g), f"Range telemetry is incomplete: {g}")
                return bool(matches)

            if run_id:
                route.wait("Verified fresh M4 player session and source SHA",
                           lambda r, g: route.trace.starts == 1 and g["gen"] == 0, 60)
                origin = None
                for route.pass_number in (1, 2):
                    origin = route.route_pass(origin)
                route.checkpoint = "final_report"
                route.read()
                require(route.trace.starts == 3 and route.trace.resets == 2,
                        "Expected three scene loads and two B resets in this player process.")
                with (args.out / "route.jsonl").open(encoding="utf-8") as report:
                    checkpoints = [json.loads(line) for line in report]
                verify_m4_checkpoints(checkpoints)
                if args.frame_times:
                    route.frame_report(checkpoints, environment)
                route.pass_number = 3
                route.check_windshield_on_road()
            else:
                route.wait("Verified packaged source SHA and gameplay telemetry", matches_source, 60)
                route.pass_number = 1
                generation, original_spawn = route.route_pass(initial_gen=0)
                route.pass_number = 2
                route.route_pass(generation, original_spawn)
                route.read()
                require(START.findall(route.raw) == [args.source_sha] * 3,
                        "Expected one initial courtyard load and two B reloads at the same SHA.")
            # Older pilot-only builds have no game root. Game builds must bind
            # once per scene, including the final B reset after W-03.
            if (args.player.parent / "Kvartal01_Data/Managed/Kvartal.Game.dll").is_file():
                route.read()
                verify_game_starts(route.raw, args.source_sha, 4 if run_id else 3)
            route.note("PASS Two gameplay passes in one Win64 process", source_sha=args.source_sha,
                       executable_sha256=exe_sha256, pid=process.pid, route_name=args.route,
                       environment=environment)
        except (CheckError, OSError, ValueError, KeyError, subprocess.SubprocessError, KeyboardInterrupt) as error:
            checkpoint = getattr(route, "checkpoint", None)
            detail = "route interrupted" if isinstance(error, KeyboardInterrupt) else str(error)
            route.note(f"FAIL pass {route.pass_number}, checkpoint {checkpoint}: {detail}",
                       status="failed", checkpoint=checkpoint, route=route.route, range=route.range)
            try:
                if process.poll() is None and desktop.window and desktop.focused():
                    desktop.frame(args.out / "failure.png")
            except (CheckError, OSError, subprocess.SubprocessError):
                pass
            raise
        finally:
            if process.poll() is None:
                try:
                    if desktop.window and desktop.focused():
                        desktop.close()
                        process.wait(5)
                except (CheckError, OSError, subprocess.SubprocessError):
                    pass
                if process.poll() is None:
                    process.terminate()
                    try:
                        process.wait(5)
                    except subprocess.TimeoutExpired:
                        process.kill()
                        process.wait()
            route.read_log()
            if route.log:
                shutil.copyfile(route.log, args.out / "player.log")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--out", type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--source-sha", required=True)
    parser.add_argument("--wine-prefix", type=lambda value: Path(value).resolve())
    parser.add_argument("--route", choices=("f1", "m4"), default="f1",
                        help="F1 courtyard smoke or the M4 school and road route")
    parser.add_argument("--frame-times", action="store_true",
                        help="Record both M4 passes in frames.json and summarize them in frame-times.json")
    args = parser.parse_args()
    if not re.fullmatch("[0-9a-f]{40}", args.source_sha):
        parser.error("--source-sha requires the full lowercase build SHA")
    try:
        run(args)
    except (CheckError, OSError, ValueError, KeyError, subprocess.SubprocessError) as error:
        print(f"ERROR {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
