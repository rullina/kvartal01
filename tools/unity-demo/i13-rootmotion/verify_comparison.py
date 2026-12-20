"""Check paired Win64 takes. Report rendered muzzle error separately from shot-time error."""
import argparse
import json
import math
import statistics
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from officer_lab_report import EXPECTED_B, START, angle, group, read_csv, subtract, vector

CAPTURED = ("A01-control", "A01-open", "B50")
GOAL = (0, 1.40, 5)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def check_inputs(reference, candidate):
    keys = ("source", "unity", "rig", "rifle", "bones", "slots", "clips", "segmentCount", "bodyMass",
            "chestMass", "step", "pointChestLocal", "blockSize", "floorDynamicFriction", "floorStaticFriction",
            "solverPosition", "solverVelocity", "player", "side", "captureFps", "captureStartTick", "resolution")
    a, b = [json.loads((path / "settings.json").read_text()) for path in (reference, candidate)]
    for key in keys:
        require(a[key] == b[key], f"Different {key}")
    require(a["captureFps"] == 30 and a["captureStartTick"] == START, "Unexpected capture rate or start")
    rows = [read_csv(path / "inputs.csv") for path in (reference, candidate)]
    require(len(rows[0]) == len(rows[1]) == 24, "Incomplete matrix")
    for old, new in zip(*rows):
        require(old["variant"] != new["variant"], "Identical controller labels")
        require(all(old[key] == new[key] for key in old if key != "variant"), f"Input mismatch {old['id']}")
    return rows


def check_recording(folder, inputs):
    frames = group(read_csv(folder / "frames.csv"))
    events = group(read_csv(folder / "events.csv"))
    checks = read_csv(folder / "checks.csv")
    require(len(checks) == 4 and all(e["passed"] == "1" for e in checks), "Reset or camera check failed")
    require(len(frames) == 24 and set(frames) == set(events) == {r["id"] for r in inputs}, "Trial IDs differ")
    shots = []
    for trial in inputs:
        name = trial["id"]
        rows = frames[name]
        timeline = range(START, int(trial["end_tick"]) + 1)
        require([int(f["tick"]) for f in rows] == list(timeline), f"{name} timeline")
        for row in rows:
            require(row["dynamic"] == "14", f"{name} changed physical rig")
            gap = math.dist(vector(row, "wrist"), vector(row, "grip")) * 100
            require(abs(gap - float(row["grip_after_ik_cm"])) < .002, f"{name} grip")
            require(abs(math.hypot(*vector(row, "axis")) - 1) < .001, f"{name} barrel")
        log = events[name]
        if float(trial["impulse_ns"]) > 0:
            applied = [e for e in log if (e["kind"], e["detail"]) == ("impulse", "balance")]
            expected = (float(trial["side"]) * float(trial["impulse_ns"]), 0, 0)
            require(len(applied) == 1 and math.dist(vector(applied[0], "vector"), expected) < .01,
                    f"{name} impulse")
        if name in EXPECTED_B:
            hits = sum(e["kind"] == "hit" for e in log)
            falls = sum(e["kind"] == "decision" and e["detail"] == "fall" for e in log)
            require((hits, falls) == EXPECTED_B[name], f"{name} hits and falls: {hits}, {falls}")
        for e in log:
            if e["kind"] == "shot":
                require(e["flag"] == "1", f"{name} fired when prohibited")
                shown = rows[int(e["tick"]) - START]
                shots.append(angle(vector(shown, "axis"), vector(e, "vector")))
        if name in CAPTURED:
            for view in ("side", "player"):
                photos = folder / "frames" / name / view
                files = sorted(photos.glob("*.jpg"))
                require([p.name for p in files] == [f"{i:04}.jpg" for i in range((144 - START) // 2 + 1)],
                        f"{name} incomplete {view} recording")
            for detail in ("clip", "mapped", "torso", "arms", "drive"):
                require([int(e["tick"]) for e in log if e["kind"] == "pose" and e["detail"] == detail]
                        == list(timeline), f"{name} missing {detail} samples")

    aim = [r for r in frames["A01-control"] if int(r["tick"]) >= 0]
    push = [r for r in frames["A01-open"] if int(r["tick"]) >= -1]
    fall = [r for r in frames["B50"] if 0 <= int(r["tick"]) <= 144]
    errors = [angle(vector(r, "axis"), subtract(GOAL, vector(r, "muzzle"))) for r in aim]
    result = dict(aim_max_deg=max(errors), grip_max_cm=max(float(r["grip_after_ik_cm"]) for r in aim),
                  shot_count=len(shots), shot_median_deg=statistics.median(shots), shot_max_deg=max(shots),
                  step_cm=100 * subtract(vector(push[-1], "right"), vector(push[0], "right"))[0],
                  right_lift_cm=100 * max(float(r["right_gap_m"]) for r in push),
                  pelvis_end_cm=float(fall[-1]["pelvis_y"]) * 100)
    print(folder.name, json.dumps(result, indent=2))
    return result


def compare(reference, candidate):
    old, new = check_inputs(reference, candidate)
    before = check_recording(reference, old)
    after = check_recording(candidate, new)
    require(after["aim_max_deg"] < 1 and after["grip_max_cm"] < 3, "Steady aim or grip")
    require(after["shot_median_deg"] < before["shot_median_deg"], "No improvement on shot frames")
    require(after["right_lift_cm"] > 3 and after["step_cm"] > 8, "No right recovery step")
    require(after["pelvis_end_cm"] < 25, "B50 did not settle")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    args = parser.parse_args()
    compare(args.before, args.after)
