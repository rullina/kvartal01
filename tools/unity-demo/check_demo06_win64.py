#!/usr/bin/env python3
"""Exercise the packaged CourtyardNiva twice using desktop input.

Run with Python 3.10+, Pillow and an interactive Windows desktop. On Linux,
run inside an isolated X11 desktop with Wine, xdotool and ImageMagick.
The executable receives no command-line arguments. KVARTAL_ROUTE_TRACE=1
enables just the position and gameplay diagnostic logs.
"""

import argparse
from contextlib import contextmanager
import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time


SCAN = {"w": 0x11, "s": 0x1F, "d": 0x20, "e": 0x12, "c": 0x2E,
        "space": 0x39, "b": 0x30, "Escape": 0x01}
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
    def __init__(self, args, desktop, process, logs, started):
        self.args = args
        self.desktop = desktop
        self.process = process
        self.logs = logs
        self.started = started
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

    def read(self):
        if not self.log:
            self.log = next((p for p in self.logs() if p.is_file()
                             and p.stat().st_mtime >= self.started - 1), None)
        if not self.log:
            return
        self.raw = self.log.read_text(encoding="utf-8", errors="replace")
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
            if name in {"e", "c", "Escape"}:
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

    def walk_to(self, point):
        for _ in range(11):
            r, _ = self.fresh(range_state=False)
            remaining = distance(point, r)
            if remaining < .60:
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

        self.pulse("Escape")
        self.wait("Unlocked cursor disables PM", lambda r, g: g["ready"] == 0 and g["fx"] == 0)
        self.click()
        self.wait("First click only restores controls",
                  lambda r, g: g["ready"] == 1 and g["fx"] == 1)
        _, resume = self.fresh(3)
        require(resume["shots"] == 0 and resume["mag"] == 8,
                "The click used to recapture the cursor also fired.")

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


def run(args):
    require(args.player.is_file() and args.player.name.lower() == "kvartal01.exe",
            "Select the extracted Kvartal01.exe.")
    args.out.mkdir(parents=True, exist_ok=True)
    require(not (args.out / "route.jsonl").exists(), "Use a fresh output directory for each run.")
    env = os.environ.copy()
    env["KVARTAL_ROUTE_TRACE"] = "1"
    if sys.platform == "win32":
        from ctypes import windll
        require(not args.wine_prefix, "--wine-prefix is only available on Linux.")
        require(windll.user32.GetShellWindow(), "Use an interactive Windows desktop.")
        command = [str(args.player)]
        root = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow"
        logs = lambda: iter([root / "Kvartal" / "Kvartal01" / "Player.log"])
        desktop = WindowsDesktop()
    elif sys.platform.startswith("linux"):
        prefix = args.wine_prefix or args.out / "wine"
        env["WINEPREFIX"] = str(prefix)
        env.setdefault("WINEDEBUG", "-all")
        command = ["wine", str(args.player)]
        logs = lambda: (prefix / "drive_c" / "users").glob(
            "*/AppData/LocalLow/Kvartal/Kvartal01/Player.log")
        desktop = WineDesktop()
    else:
        raise CheckError("Run on Windows or on Linux with Wine and X11.")

    import PIL.Image  # Ensure screenshot support before starting the game.

    started = time.time()
    with (args.out / "console.log").open("wb") as console:
        process = subprocess.Popen(command, cwd=args.player.parent, env=env,
                                   stdout=console, stderr=subprocess.STDOUT)
        route = Route(args, desktop, process, logs, started)
        try:
            digest = hashlib.file_digest if hasattr(hashlib, "file_digest") else None
            with args.player.open("rb") as executable:
                exe_sha256 = (digest(executable, "sha256") if digest
                              else hashlib.sha256(executable.read())).hexdigest()
            route.note("Launched Kvartal01.exe without arguments", expected_sha=args.source_sha,
                       executable_sha256=exe_sha256, pid=process.pid)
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

            route.wait("Verified packaged source SHA and gameplay telemetry", matches_source, 60)
            route.pass_number = 1
            generation, original_spawn = route.route_pass(initial_gen=0)
            route.pass_number = 2
            route.route_pass(generation, original_spawn)
            route.read()
            # The courtyard scene reloads at the end of both passes in this process.
            require(START.findall(route.raw) == [args.source_sha] * 3,
                    "Expected one initial courtyard load and two B reloads at the same SHA.")
            route.note("PASS Two gameplay passes in one Win64 process", source_sha=args.source_sha,
                       executable_sha256=exe_sha256, pid=process.pid)
        except (CheckError, OSError, ValueError, KeyError, subprocess.SubprocessError) as error:
            route.note(f"FAIL {error}")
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
            route.read()
            if route.log:
                shutil.copyfile(route.log, args.out / "player.log")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--out", type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--source-sha", required=True)
    parser.add_argument("--wine-prefix", type=lambda value: Path(value).resolve())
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
