"""Run only on a dedicated foreground Win64 game slot. Keep both logs and the isolated save."""
import argparse
import binascii
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import uuid


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def verify(log, mode, sha):
    """Check the game and mission owners' evidence independently of the replay end marker."""
    error = re.search(r"KV-REPLAY FAIL|\b\w*Exception\b|Assertion failed|Non-Legacy animations cannot be sampled|Crash!!!|"
                      r"KV-PLAYABLE START mode=smoke|KV-\w+ FAIL", log)
    require(not error, f"Player error at {error.start()}" if error else "")
    lines = log.splitlines()
    for event in (f"KV-GAME START sha={sha} scene=CourtyardNiva",
                  f"KV-PLAYABLE START mode=normal scene=CourtyardNiva sha={sha}"):
        require(lines.count(event) == 2, f"expected launch and one reload: {event}")
    require(lines.count(f"KV-REPLAY START mode={mode} sha={sha}") == 1, "wrong replay start")
    if mode == "play":
        stages = ("Startup Walk Enter Drive Brake Exit Approach AimPlate HitPlate AimPane "
                  "Shatter ReturnFire ReloadScene Restarted").split()
        mission = [("START", "0"), ("ADVANCE", "1"), ("PARKED", "2"), ("SAVE", "2"),
                   ("ADVANCE", "2"), ("COMPLETE", "3"), ("RELOAD", "0"), ("RESTORE", "0")]
    else:
        stages = ["Startup", "LoadScene", "Resumed"]
        mission = [("START", "0"), ("RELOAD", "2"), ("RESTORE", "2")]
    events = re.findall(r"^KV-MISSION (\w+) [^\r\n]*?checkpoint=(\d+)\b", log, re.M)
    require(events == mission, f"mission history {events}")
    steps = re.findall(r"^KV-REPLAY STEP (\w+)->(\w+) scene=(-?\d+) frame=(\d+)", log, re.M)
    require([(a, b) for a, b, _, _ in steps] == list(zip(stages, stages[1:])), "incomplete replay")
    require(all(scene == steps[0][2] for _, _, scene, _ in steps[:-1])
            and steps[-1][2] != steps[0][2], "scene was not replaced exactly once")
    frames = [int(step[3]) for step in steps]
    require(frames == sorted(set(frames)), "stale or duplicate frames")
    evidence = {line.split()[2].split("->")[-1]: dict(re.findall(r"(\w+)=(\S+)", line))
                for line in lines if line.startswith("KV-REPLAY STEP ")}

    def expect(stage, **values):
        for field, expected in values.items():
            actual = evidence[stage].get(field)
            require(actual == str(expected), f"{stage} {field} expected {expected}, got {actual}")

    if mode == "play":
        expect("Drive", seated=True, checkpoint=1)
        expect("Approach", seated=False, officers=4, checkpoint=2)
        expect("AimPane", checkpoint=3, shots=1, mag=7, hits=1, target=75)
        expect("ReturnFire", shots=2, mag=6, pane=True, paneHit=True)
        expect("ReloadScene", damage=True, policeHit=True, alert=True)
        expect("Restarted", checkpoint=0, officers=0)
    else:
        expect("Resumed", checkpoint=2, officers=4)
    expect(stages[-1], ready=True, seated=False, shots=0, mag=8, hits=0, target=100, pane=False, hp="100.0")
    ends = [line for line in lines if line.startswith("KV-REPLAY END")]
    require(ends == [f"KV-REPLAY END mode={mode} state={stages[-1]} sha={sha}"], "wrong replay end")


def verify_captures(log, mode, profile):
    """Bind every PNG to an observed frame, including the optional mid-exit view."""
    expected = ({"Walk", "Drive", "Brake", "Approach", "AimPane", "ReturnFire", "ReloadScene", "Restarted"}
                if mode == "play" else {"Resumed"})
    frames = {stage: int(frame) for stage, frame in
              re.findall(r"^KV-REPLAY STEP \w+->(\w+) scene=-?\d+ frame=(\d+)", log, re.M)}
    if mode == "play" and frames["Approach"] - frames["Exit"] > 60:
        frames["Exit"] += 60
        expected.add("Exit")
    captures = re.findall(r"^KV-REPLAY CAPTURE mode=(\w+) stage=(\w+) frame=(\d+) "
                          r"width=(\d+) height=(\d+) bytes=(\d+)$", log, re.M)
    require(len(captures) == len(expected) and {row[1] for row in captures} == expected, "missing or duplicate capture")
    require({p.stem for p in profile.glob(f"{mode}-*.png")} == {f"{mode}-{s}" for s in expected},
            "unexpected capture set")
    for run_mode, stage, frame, width, height, size in captures:
        w, h, count = int(width), int(height), int(size)
        require(mode == run_mode and frames[stage] == int(frame), f"wrong capture frame {stage}")
        path = profile / f"{mode}-{stage}.png"
        require(0 < w <= 1280 and 0 < h <= 720 and 0 < count <= 4194304 and path.stat().st_size == count,
                f"invalid capture bounds {stage}")
        check_png(path.read_bytes(), w, h)


def check_png(data, width, height):
    require(data.startswith(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR" + struct.pack(">II", width, height)),
            "wrong PNG header")
    offset = 8
    pixels = False
    while offset + 12 <= len(data):
        length, kind = struct.unpack_from(">I4s", data, offset)
        end = offset + 8 + length
        require(end + 4 <= len(data), "truncated PNG")
        require(binascii.crc32(data[offset + 4:end]) == struct.unpack_from(">I", data, end)[0], "bad chunk CRC")
        pixels |= kind == b"IDAT" and length > 0
        offset = end + 4
        if kind == b"IEND":
            require(pixels and not length and offset == len(data), "incomplete PNG")
            return
    raise ValueError("missing PNG end")


def run(exe, out, sha, timeout, screenshots=False):
    require(exe.is_file() and exe.name.lower() == "kvartal01.exe", "supply Kvartal01.exe")
    require(re.fullmatch("[0-9a-f]{40}", sha), "supply the full build revision")
    profile = out / uuid.uuid4().hex
    profile.mkdir(parents=True)
    print(f"Replay evidence in {profile}", flush=True)
    env = os.environ.copy()
    for key in ("KVARTAL_ROUTE_RUN", "KVARTAL_ROUTE_TRACE", "KVARTAL_M4_FRAMES"):
        env.pop(key, None)
    env["KVARTAL_SETTINGS_DIR"] = str(profile)
    slot = profile / "courtyard.mission"
    saved = None
    for mode in ("play", "resume"):
        log = profile / f"{mode}.log"
        flags = ["-kvReplayScreenshots"] if screenshots else []
        result = subprocess.run([str(exe), "-kvGameReplay", mode, *flags, "-screen-fullscreen", "0",
                                 "-screen-width", "1280", "-screen-height", "720", "-logFile", str(log)],
                                cwd=exe.parent, env=env, timeout=timeout, check=False)
        require(result.returncode == 0, f"{mode} exit {result.returncode}, see {log}")
        text = log.read_text(encoding="utf-8-sig", errors="replace")
        verify(text, mode, sha)
        if screenshots:
            verify_captures(text, mode, profile)
        current = slot.read_bytes()
        require(current and (saved is None or saved == current), "empty or overwritten checkpoint")
        saved = current
    print(f"KV-REPLAY VERIFIED sha={sha} logs={profile}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("exe", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("sha")
    parser.add_argument("--timeout", type=int, default=180, help="seconds per process")
    parser.add_argument("--screenshots", action="store_true", help="save up to ten 1280x720 PNGs in the replay profile")
    args = parser.parse_args()
    try:
        run(args.exe.resolve(), args.out.resolve(), args.sha, args.timeout, args.screenshots)
    except (ValueError, OSError, subprocess.TimeoutExpired) as failure:
        sys.exit(f"KV-REPLAY FAILED {failure}")
