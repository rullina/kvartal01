#!/usr/bin/env python3
"""Check I-24 in the packaged player using an isolated X11 desktop and PulseAudio sink."""

import argparse
import array
import configparser
from contextlib import contextmanager
import math
import os
from pathlib import Path
import shutil
import statistics
import subprocess
import sys
import time

from PIL import Image
from check_demo06_win64 import (
    CheckError, Route, START, WineDesktop, angle_delta, distance, require,
)


def note(message):
    print(f"KV-I24 {message}", flush=True)


class PauseRoute(Route):
    def fresh(self, count=1, *, range_state=True):
        self.read()
        before = self.range_rows if range_state else self.route_rows
        return self.wait("fresh telemetry", lambda _r, _g: (
            self.range_rows if range_state else self.route_rows) >= before + count,
            seconds=18, record=False)


@contextmanager
def start_player(args, profile, name):
    run = args.out / name
    run.mkdir()
    env = os.environ.copy()
    env["WINEPREFIX"] = str(args.out / "wine")
    env["KVARTAL_SETTINGS_DIR"] = "Z:" + str(profile).replace("/", "\\")
    env["KVARTAL_ROUTE_TRACE"] = "1"
    logs = lambda: (Path(env["WINEPREFIX"]) / "drive_c/users").glob(
        "*/AppData/LocalLow/Kvartal/Kvartal01/Player.log")
    desktop = WineDesktop()
    started = time.time()
    with (run / "console.log").open("wb") as console:
        process = subprocess.Popen(["wine", str(args.player)], cwd=args.player.parent,
                                   env=env, stdout=console, stderr=subprocess.STDOUT)
        route = PauseRoute(argparse.Namespace(out=run), desktop, process, logs, started)
        try:
            deadline = time.monotonic() + 100
            while not desktop.find_and_focus(process.pid):
                require(process.poll() is None and time.monotonic() < deadline,
                        f"{name}: no player window ({process.poll()}).")
                time.sleep(.2)
            desktop.xdo("windowsize", desktop.window, 1024, 640)
            require(desktop.find_and_focus(process.pid), f"{name}: window did not acquire focus.")

            def loaded(r, g):
                sources = START.findall(route.raw)
                require(not sources or sources == [args.source_sha],
                        f"Unexpected source revision: {sources}")
                return bool(sources) and r["mode"] == "walk" and g["ready"] == 1 and route.range_rows >= 5

            route.wait("Default CourtyardNiva entry", loaded, 85)
            note(f"{name} start pid={process.pid} mode=normal sha={args.source_sha}")
            yield route
            route.alive()
            desktop.close()
            require(process.wait(20) == 0, f"{name}: player exit code {process.returncode}.")
            note(f"{name} closed pid={process.pid}")
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(6)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()
            route.read()
            if route.log and route.log.is_file():
                shutil.move(route.log, run / "player.log")


def tap(route, name):
    with route.held(name):
        route.fresh(2, range_state=False)


def panel_bounds(image, color, center_x, expected_top, scale):
    pixels = image.load()
    width, height = image.size
    middle = round(center_x)
    best = None
    for row in range(max(0, round(expected_top - 55 * scale)),
                     min(height, round(expected_top + 115 * scale))):
        if pixels[middle, row] != color:
            continue
        left = right = middle
        while left > 0 and pixels[left - 1, row] == color:
            left -= 1
        while right + 1 < width and pixels[right + 1, row] == color:
            right += 1
        if 330 * scale < right - left < 710 * scale and (best is None or right - left > best[1] - best[0]):
            best = (left, right, row)
    if best is None:
        return None
    left, right, row = best
    scale = (right - left + 1) / 460
    probe = round(left + 14 * scale)
    if pixels[probe, row] != color:
        return None
    top = bottom = row
    while top > 0 and pixels[probe, top - 1] == color:
        top -= 1
    while bottom + 1 < height and pixels[probe, bottom + 1] == color:
        bottom += 1
    if abs((bottom - top + 1) - 278 * scale) > 5:
        return None
    return (left + right) / 2, top, scale


def menu_layout(route):
    path = route.args.out / "menu.png"
    deadline = time.monotonic() + 8
    panel = button = None
    while time.monotonic() < deadline:
        route.alive()
        subprocess.run(["import", "-window", "root", str(path)], check=True, timeout=12)
        with Image.open(path) as grab:
            image = grab.convert("RGB")
        width, height = image.size
        scale = min(width / 960, height / 540)
        x, y = width / 2, height / 2 - 139 * scale
        panel = image.getpixel((round(x - 187 * scale), round(y + 39 * scale)))
        button = image.getpixel((round(x - 130 * scale), round(y + 216 * scale)))
        measured = panel_bounds(image, panel, x, y, scale) if max(panel) < 125 and panel[2] > panel[0] + 4 else None
        if measured:
            x, y, scale = measured
            button = image.getpixel((round(x - 130 * scale), round(y + 216 * scale)))
            if min(button) < 154:
                continue
            label_pixels = []
            for row in (78, 142):
                bounds = (round(x - 193 * scale), round(y + (row - 12) * scale),
                          round(x + 182 * scale), round(y + (row + 12) * scale))
                label_pixels.append(sum(min(color) > 154 for color in image.crop(bounds).getdata()))
            note(f"menu screen={width}x{height} origin=({x:.1f},{y:.1f}) scale={scale:.3f} "
                 f"visible_label_pixels={label_pixels}")
            require(min(label_pixels) > 20, "A settings label is missing from the rendered menu.")
            return x, y, scale
        time.sleep(.2)
    raise CheckError(f"Pause overlay is not visible. Panel pixel={panel}, button pixel={button}")


def click_menu(route, layout, offset_x, offset_y, *, keep_paused=False):
    x, y, scale = layout
    route.alive()
    mouse_x, mouse_y = round(x + offset_x * scale), round(y + offset_y * scale)
    route.read()
    previous_rows = route.range_rows
    route.desktop.xdo("mousemove", mouse_x, mouse_y)
    route.fresh(1, range_state=False)
    route.desktop.button(True)
    try:
        route.fresh(2, range_state=False)
    finally:
        route.desktop.button(False)
    route.fresh(2, range_state=False)
    note(f"menu click x={mouse_x} y={mouse_y} gameplay_frames={route.range_rows - previous_rows}")
    if keep_paused:
        require(route.range_rows == previous_rows, f"The menu closed during a slider click at y={offset_y}.")


def pause(route, mode):
    tap(route, "Escape")
    layout = menu_layout(route)
    initial, previous_range = route.fresh(2, range_state=False)
    before_keys = route.range_rows
    require(initial["mode"] == mode, f"Expected paused {mode}, got {initial['mode']}.")
    for key in ("w", "e", "c", "b"):
        tap(route, key)
    final, _ = route.fresh(3, range_state=False)
    require(route.range_rows == before_keys, f"Gameplay resumed during paused keyboard input ({mode}).")
    require(final == initial, f"World changed in the pause menu: {initial} -> {final}")
    note(f"{mode} paused position and speed frozen speed_mps={initial['speed']:.3f}")
    return layout, previous_range["shots"], initial


def resume(route, layout, mode, expected_shots):
    click_menu(route, layout, -120, 216)
    r, g = route.fresh(3)
    require(r["mode"] == mode and g["shots"] == expected_shots,
            f"Continue changed mode or leaked a click: {r}, shots={g['shots']}")
    if mode == "walk":
        require(g["ready"] == 1, "Continue did not restore locked gameplay input.")


def mouse_turn(route):
    turns = []
    for dx in (45, -45, 45, -45):
        _, before = route.fresh(2)
        route.desktop.move(dx, 0)
        _, after = route.fresh(3)
        angle = angle_delta(after["yaw"], before["yaw"])
        require(angle * dx > .1, f"Relative mouse input did not turn the camera: dx={dx}, yaw={angle:.3f}")
        turns.append(abs(angle))
    return statistics.median(turns)


def output_rms():
    time.sleep(.45)
    result = subprocess.run(
        ["ffmpeg", "-nostdin", "-v", "error", "-f", "pulse", "-i", "kvartal_i24.monitor",
         "-t", "1.65", "-ac", "2", "-ar", "48000", "-f", "s16le", "pipe:1"],
        check=True, capture_output=True, timeout=16)
    samples = array.array("h", result.stdout)
    require(len(samples) >= 48000 * 2, "Insufficient samples at the audio output.")
    return math.sqrt(sum(sample * sample for sample in samples) / len(samples)) / 32768


def read_settings(config_path):
    cfg = configparser.ConfigParser()
    with config_path.open(encoding="utf-8-sig") as handle:
        cfg.read_file(handle)
    return cfg["view"].getfloat("sensitivity"), cfg["audio"].getfloat("Master")


def check_effects(route, name, baseline_turn, baseline_rms, sensitivity, volume):
    turn = mouse_turn(route)
    level = output_rms()
    turn_ratio, audio_ratio = turn / baseline_turn, level / baseline_rms
    note(f"{name} yaw_degrees={turn:.3f} yaw_ratio={turn_ratio:.3f} "
         f"output_rms={level:.6f} audio_ratio={audio_ratio:.3f}")
    require(.82 * sensitivity < turn_ratio < 1.18 * sensitivity,
            f"{name}: camera ratio {turn_ratio:.3f} does not match {sensitivity:.2f}.")
    require(.43 * volume / 100 < audio_ratio < 1.85 * volume / 100,
            f"{name}: audio ratio {audio_ratio:.3f} does not match {volume:.1f}%.")
    return turn


def check_cabin(route, spawn, spawn_view, turn):
    route.yaw_gain = route.pitch_gain = turn / 45
    route.orient(spawn_view["yaw"], spawn_view["pitch"])
    with route.held("w"):
        route.wait("Walked to driver's door", lambda r, g: r["mode"] == "walk"
                   and r["near"] == 1 and distance((spawn["px"], spawn["pz"]), r) > 2, 12)
    tap(route, "e")
    route.wait("Seated", lambda r, g: r["mode"] == "exterior")
    tap(route, "c")
    route.wait("Cabin view", lambda r, g: r["mode"] == "cabin")
    with route.held("w"):
        route.wait("Accelerated", lambda r, g: r["mode"] == "cabin" and r["speed"] > 2, 12)
    layout, shots, frozen = pause(route, "cabin")
    require(frozen["speed"] > .6, "Vehicle was stationary before pausing.")
    resume(route, layout, "cabin", shots)
    with route.held("w"):
        route.wait("Driving resumed", lambda r, g: r["mode"] == "cabin"
                   and distance((frozen["cx"], frozen["cz"]), r, ("cx", "cz")) > .5, 10)
    note("cabin Continue restored driving")


def check(args):
    require(args.player.name == "Kvartal01.exe" and args.player.is_file(), "Expected stock Kvartal01.exe.")
    args.out.mkdir()
    profile = args.out / "isolated-settings"
    cfg = profile / "settings.cfg"
    first_problem = None
    saved_sensitivity, saved_volume = 2.5, 25.0

    with start_player(args, profile, "first") as route:
        require(not cfg.exists(), "The isolated first launch already has a config.")
        spawn, spawn_view = route.fresh(2)
        original_turn, original_rms = mouse_turn(route), output_rms()
        note(f"first yaw_degrees={original_turn:.3f} output_rms={original_rms:.6f}")
        require(original_rms > .0003, "No baseline game signal at the audio output.")
        try:
            tap(route, "Escape")
            layout = menu_layout(route)
            resume(route, layout, "walk", spawn_view["shots"])
            note("walk Continue verified from a standalone click")
            layout, shots, frozen = pause(route, "walk")
            click_menu(route, layout, 44, 104, keep_paused=True)
            click_menu(route, layout, -94, 168, keep_paused=True)
            still, _ = route.fresh(2, range_state=False)
            require(still == frozen, "Slider clicks reached the walking simulation.")
            resume(route, layout, "walk", shots)
            require(cfg.is_file(), f"Settings file missing after clicks. Warnings: "
                    f"{[line for line in route.raw.splitlines() if line.startswith('KV-SETTINGS')]}")
            values = read_settings(cfg)
            require(2.25 <= values[0] <= 2.8 and 17 <= values[1] <= 33,
                    f"UI clicks did not save both settings: {values}.")
            saved_sensitivity, saved_volume = values
            note(f"written sensitivity={saved_sensitivity:.2f} master={saved_volume:.1f}")
            turn = check_effects(route, "live", original_turn, original_rms, saved_sensitivity, saved_volume)
            check_cabin(route, spawn, spawn_view, turn)
        except CheckError as error:
            first_problem = str(error)
            note(f"first UI check failed: {first_problem}")

    if first_problem:
        profile.mkdir(exist_ok=True)
        cfg.write_text(f"[view]\nsensitivity={saved_sensitivity}\n[audio]\nMaster={saved_volume}\n", encoding="utf-8")
        note("restart uses a fixture config after the first UI failure")

    with start_player(args, profile, "restart") as route:
        require(read_settings(cfg) == (saved_sensitivity, saved_volume), "Settings changed at restart.")
        spawn, spawn_view = route.fresh(2)
        turn = check_effects(route, "restart", original_turn, original_rms, saved_sensitivity, saved_volume)
        layout, shots, _ = pause(route, "walk")
        click_menu(route, layout, -194, 168, keep_paused=True)
        resume(route, layout, "walk", shots)
        require(read_settings(cfg)[1] == 0, "Could not set Master to zero through the slider.")
        muted = output_rms()
        note(f"mute output_rms={muted:.6f}")
        require(muted <= max(.00008, original_rms * .015), "Muted game still reaches the audio output.")
        if first_problem:
            check_cabin(route, spawn, spawn_view, turn)

    cfg.write_text("[view]\nsensitivity=NaN\n[audio]\nMaster=broken\n", encoding="utf-8")
    with start_player(args, profile, "corrupt") as route:
        check_effects(route, "corrupt defaults", original_turn, original_rms, 1, 100)
        layout, shots, _ = pause(route, "walk")
        click_menu(route, layout, 44, 104, keep_paused=True)
        click_menu(route, layout, -94, 168, keep_paused=True)
        resume(route, layout, "walk", shots)
        repaired = read_settings(cfg)
        require(2.25 <= repaired[0] <= 2.8 and 17 <= repaired[1] <= 33,
                f"Corrupt profile did not repair: {repaired}.")
    require(not (profile / "checkpoint.save").exists(), "Settings profile contains a checkpoint.")
    require(not first_problem, f"First UI check failed: {first_problem}")
    note(f"PASS sha={args.source_sha} argv=none launches=3 profiles=1")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--out", type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--source-sha", required=True)
    try:
        check(parser.parse_args())
    except (CheckError, OSError, ValueError, KeyError, subprocess.SubprocessError) as error:
        note(f"FAIL {error}")
        sys.exit(1)
