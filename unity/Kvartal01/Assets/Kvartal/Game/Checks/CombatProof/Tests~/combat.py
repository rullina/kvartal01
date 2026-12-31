"""Run in a focused Windows desktop session. Require evidence from both game and proof."""
import argparse
import os
from pathlib import Path
import re
import subprocess
import uuid


def require(ok, message):
    if not ok:
        raise ValueError(message)


def verify(log, sha):
    lines = log.splitlines()
    require(not re.search(r"KV-\w+ FAIL|\b\w*Exception\b|Assertion failed|Non-Legacy animations cannot be sampled|Crash!!!", log), "Player error")
    for prefix, event in (
        ("KV-GAME START", f"KV-GAME START sha={sha} scene=CourtyardNiva"),
        ("KV-PLAYABLE START", f"KV-PLAYABLE START mode=normal scene=CourtyardNiva sha={sha}"),
    ):
        require([s for s in lines if s.startswith(prefix)] == [event] * 3, prefix)
    events = [s for s in lines if s.startswith("KV-COMBAT ")]
    require(events[:1] == [f"KV-COMBAT START sha={sha}"] and
            events[-1:] == [f"KV-COMBAT PASS sha={sha} bindings=3"], "incomplete run")
    events = events[1:-1]

    def take(kind):
        require(events and events[0].startswith(f"KV-COMBAT {kind} "), f"missing {kind}")
        return dict(field.split("=", 1) for field in events.pop(0).split()[2:])

    history = re.findall(r"^KV-MISSION (\w+) [^\r\n]*?checkpoint=(\d+)\b", log, re.M)
    require(history == [("START", "0"), ("RELOAD", "0"), ("RESTORE", "0"), ("ADVANCE", "1"),
                        ("RELOAD", "1"), ("RESTORE", "1")], f"unexpected mission history {history}")
    scenes = re.findall(r"^KV-MISSION (?:START|RESTORE) scene=(-?\d+) ", log, re.M)
    require(len(scenes) == len(set(scenes)) == 3, "scene reuse")
    require(re.findall(r"^KV-RANGE RESET .*?scene=(-?\d+) ", log, re.M) == scenes[:2], "wrong reset count")

    shots, wall = 0, 125
    while wall > 0:
        event = take("BLOCK")
        shots += 1
        require(event["scene"] == scenes[0] and int(event["shots"]) == shots and
                0 <= float(event["wall"]) < wall and float(event["crate"]) == 75, "wall leaked or missed")
        wall = float(event["wall"])
    clear = take("CLEAR")
    require(clear["scene"] == scenes[0] and shots + 1 == int(clear["shots"]) <= 8 and
            0 <= float(clear["crate"]) < 75, "missing clear shot")

    for i, (source, mode) in enumerate((("foot", "automatic"), ("window", "manual"))):
        if i:
            seat = take("SEAT")
            require(seat["scene"] == scenes[i] and seat["checkpoint"] == "1" and
                    float(seat["metres"]) >= 4 and int(seat["samples"]) >= 5, "insufficient drive")
            require(take("PANEL") == {"hp": "100", "scene": scenes[i]}, "panel hit leaked")
        for hp, loss, deaths in ((90, 10, 0), (0, 90, 1)):
            hit = take("HIT")
            require(hit["receiver"] == source and hit["scene"] == scenes[i] and
                    float(hit["hp"]) == hp and float(hit["lost"]) == loss and
                    int(hit["deaths"]) == deaths and .999 <= float(hit["dot"]) <= 1, "wrong damage or direction")
        restart = take("RESTART")
        elapsed = float(restart["elapsed"])
        require(restart["mode"] == mode and int(restart["checkpoint"]) == i and
                restart["scene"] == scenes[i] and
                (1.1 <= elapsed < 1.3 if i else 3.92 <= elapsed <= 4.08), "wrong death restart")
    require(not events, "unexpected combat events")


def run(exe, output, sha):
    require(exe.is_file() and exe.name.lower() == "kvartal01.exe", "supply Kvartal01.exe")
    require(re.fullmatch(r"[a-f0-9]{40}", sha), "supply full build revision")
    profile = output / uuid.uuid4().hex
    profile.mkdir(parents=True)
    log = profile / "combat.log"
    env = dict(os.environ, KVARTAL_SETTINGS_DIR=str(profile))
    for key in ("KVARTAL_ROUTE_RUN", "KVARTAL_ROUTE_TRACE", "KVARTAL_M4_FRAMES"):
        env.pop(key, None)
    print(f"Combat log {log}", flush=True)
    result = subprocess.run([str(exe), "-kvCombatProof", "-screen-fullscreen", "0",
                             "-screen-width", "1280", "-screen-height", "720", "-logFile", str(log)],
                            cwd=exe.parent, env=env, timeout=180, check=False)
    require(result.returncode == 0, f"Player exit {result.returncode}")
    verify(log.read_text(encoding="utf-8-sig", errors="replace"), sha)
    print(f"KV-COMBAT VERIFIED sha={sha} log={log}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("exe", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("sha")
    args = parser.parse_args()
    run(args.exe.resolve(), args.output.resolve(), args.sha)
