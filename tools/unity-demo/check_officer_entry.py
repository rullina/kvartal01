#!/usr/bin/env python3
"""Exercise the standard I-13 entry and keyboard input in a real Win64 Wine window."""
import argparse
import os
import subprocess
import time
from contextlib import contextmanager
from pathlib import Path

from check_demo06_win64 import CheckError, WineDesktop, require


MARKER = "KV-I13 MANUAL "
COURTYARD = "KV-PLAYABLE START mode=normal scene=CourtyardNiva "


def wait_for(process, predicate, label, timeout=30):
    end = time.monotonic() + timeout
    while time.monotonic() < end:
        require(process.poll() is None, f"Win64 exited before {label}: {process.returncode}")
        result = predicate()
        if result is not None and result is not False:
            return result
        time.sleep(.035)
    raise CheckError(f"Timed out waiting for {label}.")


def read_log(path):
    try:
        return path.read_text(errors="replace")
    except FileNotFoundError:
        return ""


def check_panel(path):
    # At the requested 960x540, this crop spans the status line beneath the
    # buttons. The previous frame with a blank font has no bright pixels here.
    ink = subprocess.check_output(
        ["convert", str(path), "-crop", "480x30+10+476", "+repage", "-colorspace", "gray",
         "-threshold", "55%", "-format", "%[fx:mean]", "info:"], text=True, timeout=10,
    )
    require(float(ink) >= .01, "I-13 status text is missing from the rendered panel.")


@contextmanager
def window(player, output, *game_args):
    output.mkdir(parents=True, exist_ok=True)
    log = output / "player.log"
    log.write_text("")
    wine_log = "Z:" + str(log).replace("/", chr(92))
    desktop = WineDesktop()
    with (output / "console.log").open("w") as console:
        process = subprocess.Popen(
            ["wine", str(player), "-force-d3d11", "-screen-fullscreen", "0",
             "-screen-width", "960", "-screen-height", "540", "-logFile", wine_log, *game_args],
            cwd=player.parent, stdout=console, stderr=subprocess.STDOUT,
        )
        try:
            wait_for(process, lambda: desktop.find_and_focus(process.pid), "the Win64 window", timeout=50)
            wait_for(process, desktop.focused, "focus")
            yield process, desktop, log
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


def check(player, output):
    with window(player, output, "-kvOfficerLab") as (process, desktop, log):
        def wait_record(record, after=0, timeout=30, *, tick=False):
            def find():
                wanted = MARKER + record
                for i, line in enumerate(read_log(log).splitlines()[after:], start=after):
                    if tick and line.startswith(wanted):
                        return i, int(line[len(wanted):])
                    if not tick and line == wanted:
                        return i
                return None
            return wait_for(process, find, record, timeout=timeout)

        def key_until(name, record, after, *, tick=False):
            require(desktop.focused(), f"Win64 window lost focus before {name}.")
            desktop.key(name, True)
            try:
                # Release on the first acknowledged frame, even with a slow renderer.
                return wait_record(record, after, timeout=4, tick=tick)
            finally:
                desktop.key(name, False)

        active = wait_record("config variant=active block_cm=off")
        start = wait_record("start=auto trial=B50", active + 1)
        down = wait_record("state trial=B50 mode=down hits=1", start + 1)
        time.sleep(.5)
        desktop.frame(output / "i13-first-fall.png")
        check_panel(output / "i13-first-fall.png")
        rise = wait_record("state trial=B50 mode=rising hits=1", down + 1)
        recovered = wait_record("state trial=B50 mode=animated hits=1", rise + 1)
        end = wait_record("complete trial=B50 mode=animated hits=1", recovered + 1)
        replay = key_until("space", "start=input trial=B50", end + 1)
        replay_down = wait_record("state trial=B50 mode=down hits=1", replay + 1)
        reset = key_until("BackSpace", "reset trial=B50 mode=animated hits=0", replay_down + 1)
        time.sleep(.2)
        desktop.frame(output / "i13-reset.png")
        check_panel(output / "i13-reset.png")
        print("KV-I13 ENTRY PASS auto-hit, fall, rise, keyboard replay, keyboard reset", flush=True)

        center = key_until("b", "config variant=active block_cm=0", reset + 1)
        moved = key_until("q", "config variant=active block_cm=-15", center + 1)
        stock = key_until("1", "config variant=stock block_cm=-15", moved + 1)
        balance = key_until("2", "config variant=active block_cm=-15", stock + 1)
        blocked = key_until("r", "start=input trial=B50-block", balance + 1)
        falling = wait_record("state trial=B50-block mode=down hits=1", blocked + 1)
        paused, tick = key_until("p", "paused tick=", falling + 1, tick=True)
        time.sleep(.2)
        stepped = key_until("period", f"step tick={tick + 1}", paused + 1)
        time.sleep(.2)
        desktop.frame(output / "i13-step.png")
        check_panel(output / "i13-step.png")
        key_until("b", "config variant=active block_cm=off", stepped + 1)
        print("KV-I13 B50 PASS active/stock, offset, pause, one tick, remove block", flush=True)

    with window(player, output / "courtyard") as (process, _, log):
        wait_for(process, lambda: COURTYARD in read_log(log), "the normal CourtyardNiva entry")
        require(MARKER not in read_log(log), "I-13 opened without a lab flag.")
        print("KV-I13 COURTYARD PASS standard player without a lab flag", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("player", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    require(os.environ.get("DISPLAY"), "Run in an active X11 session or xvfb-run.")
    check(args.player.resolve(strict=True), args.output.resolve())


if __name__ == "__main__":
    main()
