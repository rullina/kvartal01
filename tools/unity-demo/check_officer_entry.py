#!/usr/bin/env python3
"""Exercise the standard I-13 entry and keyboard input in a real Win64 Wine window."""
import argparse
import os
import subprocess
import time
from pathlib import Path

from check_demo06_win64 import CheckError, WineDesktop, require


MARKER = "KV-I13 MANUAL "


def wait_for(process, predicate, label, timeout=30):
    end = time.monotonic() + timeout
    while time.monotonic() < end:
        require(process.poll() is None, f"Win64 exited before {label}: {process.returncode}")
        result = predicate()
        if result is not None and result is not False:
            return result
        time.sleep(.035)
    raise CheckError(f"Timed out waiting for {label}.")


def player_records(path):
    if not path.exists():
        return []
    return [line.removeprefix(MARKER) for line in path.read_text(errors="replace").splitlines()
            if line.startswith(MARKER)]


def check(player, output):
    output.mkdir(parents=True, exist_ok=True)
    log = output / "player.log"
    wine_log = "Z:" + str(log).replace("/", chr(92))
    desktop = WineDesktop()
    with (output / "console.log").open("w") as console:
        process = subprocess.Popen(
            ["wine", str(player), "-kvOfficerLab", "-force-d3d11", "-screen-fullscreen", "0",
             "-screen-width", "960", "-screen-height", "540", "-logFile", wine_log],
            cwd=player.parent, stdout=console, stderr=subprocess.STDOUT,
        )

        def wait_record(record, after=0):
            def find():
                return next((i for i, line in enumerate(player_records(log)) if i >= after and line == record), None)
            return wait_for(process, find, record)

        def key(name):
            desktop.key(name, True)
            try:
                time.sleep(.16)
            finally:
                desktop.key(name, False)

        try:
            wait_for(process, lambda: desktop.find_and_focus(process.pid), "the I-13 window", timeout=50)
            wait_for(process, desktop.focused, "focus")
            start = wait_record("start=auto trial=B50")
            wait_record("state trial=B50 mode=down hits=1", start)
            # Give the falling body a few actual rendered frames before recording the UI.
            time.sleep(.5)
            desktop.frame(output / "i13-first-fall.png")
            wait_record("state trial=B50 mode=rising hits=1", start)
            wait_record("state trial=B50 mode=animated hits=1", start)
            end = wait_record("complete trial=B50 mode=animated hits=1", start)
            key("space")
            replay = wait_record("start=input trial=B50", end + 1)
            wait_record("state trial=B50 mode=down hits=1", replay)
            key("BackSpace")
            wait_record("reset trial=B50 mode=animated hits=0", replay + 1)
            desktop.frame(output / "i13-reset.png")
            print("KV-I13 ENTRY PASS auto-hit, fall, rise, keyboard replay, keyboard reset", flush=True)
        finally:
            if process.poll() is None and desktop.window:
                try:
                    desktop.close()
                    process.wait(timeout=8)
                except (CheckError, subprocess.TimeoutExpired):
                    pass
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("player", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    require(os.environ.get("DISPLAY"), "Run in an active X11 session or xvfb-run.")
    check(args.player.resolve(strict=True), args.output.resolve())


if __name__ == "__main__":
    main()
