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
    shots, offsets = [], []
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
                offsets.append(100 * math.dist(vector(shown, "muzzle"), vector(e, "point")))
        if name in CAPTURED:
            for view in ("side", "player"):
                photos = folder / "frames" / name / view
                files = sorted(photos.glob("*.jpg"))
                require([p.name for p in files] == [f"{i:04}.jpg" for i in range((144 - START) // 2 + 1)],
                        f"{name} incomplete {view} recording")
            for detail in ("clip", "mapped", "torso", "arms", "drive"):
                require([int(e["tick"]) for e in log if e["kind"] == "pose" and e["detail"] == detail]
                        == list(timeline), f"{name} missing {detail} samples")

    incoming = [e for e in events["B50"] if e["kind"] == "hit"]
    require(len(incoming) == 1 and incoming[0]["tick"] == "0" and incoming[0]["part"] == "D2 Bip01 Spine2"
            and float(incoming[0]["damage"]) == 50, "B50 missed the chest")
    impulses = {e["part"]: vector(e, "vector") for e in events["B50"]
                if e["kind"] == "impulse" and e["tick"] == "0"}
    for segment, force in (("D2 Bip01 Pelvis", 13), ("D2 Bip01 Spine2", 44)):
        require(segment in impulses and math.dist(impulses[segment], (0, 0, force)) < .01,
                "B50 net impulse changed for " + segment)
    require(shots, "No game shots")
    aim = [r for r in frames["A01-control"] if int(r["tick"]) >= 0]
    push = [r for r in frames["A01-open"] if int(r["tick"]) >= -1]
    fall = [r for r in frames["B50"] if 0 <= int(r["tick"]) <= 144]
    errors = [angle(vector(r, "axis"), subtract(GOAL, vector(r, "muzzle"))) for r in aim]
    last = frames["B50"][-START - 1]
    require(last["mode"] == "animated" and all(row["mode"] == "down" for row in fall), "B50 transition")
    result = dict(aim_max_deg=max(errors), grip_max_cm=max(float(r["grip_after_ik_cm"]) for r in aim),
                  shot_count=len(shots), shot_median_deg=statistics.median(shots), shot_max_deg=max(shots),
                  shot_origin_median_cm=statistics.median(offsets),
                  muzzle_change_deg=angle(vector(fall[0], "axis"), vector(last, "axis")),
                  muzzle_change_cm=100 * math.dist(vector(fall[0], "muzzle"), vector(last, "muzzle")),
                  wrist_change_cm=100 * math.dist(vector(fall[0], "wrist"), vector(last, "wrist")),
                  step_cm=100 * subtract(vector(push[-1], "right"), vector(push[0], "right"))[0],
                  right_lift_cm=100 * max(0, max(float(r["right_gap_m"]) for r in push)),
                  pelvis_end_cm=float(fall[-1]["pelvis_y"]) * 100)
    drives = [vector(e, "vector") for e in events["B50"] if e["kind"] == "pose"
              and e["detail"] == "drive" and 9 <= int(e["tick"]) <= 144]
    result.update(pin_max=max(d[0] for d in drives), muscle_max=max(d[1] for d in drives),
                  damper_max=max(d[2] for d in drives),
                  pelvis_last_400ms_cm=100 * max(math.dist(vector(r, "pelvis"), vector(fall[-1], "pelvis"))
                                                 for r in fall[-25:]))
    print(folder.name, json.dumps(result, indent=2))
    return result


def compare(reference, candidate):
    old, new = check_inputs(reference, candidate)
    before = check_recording(reference, old)
    after = check_recording(candidate, new)
    require(after["aim_max_deg"] < 1 and after["grip_max_cm"] < 3, "Steady aim or grip")
    require(before["shot_count"] == after["shot_count"] and after["shot_max_deg"] < 1,
            "Shot count or visible barrel on shot frames")
    require(after["shot_median_deg"] < before["shot_median_deg"], "No improvement on shot frames")
    for key in ("muzzle_change_deg", "muzzle_change_cm", "wrist_change_cm"):
        require(after[key] < before[key], "First tick discontinuity: " + key)
    require(after["right_lift_cm"] > 3 and after["step_cm"] > 8, "No right recovery step")
    require(after["pin_max"] == after["muscle_max"] == 0 and after["damper_max"] < 1,
            "B50 still resisting after release")
    require(after["pelvis_end_cm"] < 25 and after["pelvis_last_400ms_cm"] < 3, "B50 did not settle")
    contacts = [e for e in read_csv(candidate / "events.csv") if e["id"] == "B50"
                and e["kind"] == "clearance" and e["detail"] == "rifle_trunk"]
    require([int(e["tick"]) for e in contacts] == list(range(4, 145)), "B50 missing rifle trajectory")
    # ReleaseRifle creates the box in AfterPhysics. The initial stock/shoulder
    # overlap at creation has not been through a single collision solve yet.
    depths = [100 * float(e["vector_y"]) for e in contacts]
    peak = max(depths[1:])
    print(f"B50 rifle/trunk overlap in cm: at creation {depths[0]:.3f}, after solving max {peak:.3f}")
    require(depths[0] < 5, "Rifle starts embedded deeper than its half-height")
    require(peak < 2, "B50 rifle crossed the trunk")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    args = parser.parse_args()
    compare(args.before, args.after)
