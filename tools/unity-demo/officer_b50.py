"""Validate five B50 takes, then derive per-tick and per-take metrics."""
import argparse
import csv
import json
import math
from pathlib import Path

from officer_lab_report import angle, read_csv, vector

CASES = ("d2-open", "d2-block", "active-open", "active-block", "active-offset")
START, END = -24, 360


def pitch(frame):
    return math.degrees(math.asin(max(-1, min(1, float(frame["axis_y"])))))


def measure(prev, frame):
    def travel(key):
        return 100 * math.dist(vector(prev, key), vector(frame, key))

    def grip(prefix):
        return 100 * math.dist(vector(frame, prefix + "wrist"), vector(frame, prefix + "grip"))

    return {
        "tick": int(frame["tick"]),
        "mode": frame["mode"],
        "pitch_deg": pitch(frame),
        "delta_pitch_deg": pitch(frame) - pitch(prev),
        "delta_axis_deg": angle(vector(prev, "axis"), vector(frame, "axis")),
        "left_grip_error_cm": grip(""),
        "left_before_ik_cm": 100 * float(frame["left_gap_before_ik_m"]) if "rise_ik" in frame else None,
        "rise_ik": int(frame["rise_ik"]) if "rise_ik" in frame else None,
        "right_grip_error_cm": grip("right_") if "right_wrist_x" in frame else None,
        "left_wrist_step_cm": travel("wrist"),
        "pelvis_step_cm": travel("pelvis"),
        "pelvis_height_m": float(frame["pelvis_y"]),
        "pelvis_z_m": float(frame["pelvis_z"]),
        "physical_pelvis_step_cm": travel("physical_pelvis"),
        "left_depth_cm": 100 * float(frame["left_depth_m"]),
        "right_depth_cm": 100 * float(frame["right_depth_m"]),
    }


def verify_take(path, data_only=False):
    case = path.name
    settings = json.loads((path / "settings.json").read_text(encoding="utf-8-sig"))
    frames = read_csv(path / "frames.csv")
    events = read_csv(path / "events.csv")
    trials = read_csv(path / "inputs.csv")
    active, blocked = case.startswith("active"), not case.endswith("open")
    full = settings.get("fullB50", False)
    trial = "B50-block" if blocked else "B50"

    def require(ok, message):
        if not ok:
            raise ValueError(f"{case}: {message}")

    require(len(trials) == 1 and trials[0]["id"] == trial and trials[0]["block"] == str(int(blocked))
            and trials[0]["variant"] == ("D2-active" if active else "D2"), "wrong scenario or controller")
    require(all(f["id"] == trial for f in frames + events), "mixed takes")
    require(abs(settings["step"] - 1 / 60) < 1e-7 and settings["captureStartTick"] == START, "wrong timing")
    if blocked:
        for key, expected in (("blockSize", (.84, .65, .42)),
                              ("blockCenter", (-.45 if case == "active-offset" else 0, .325, .92))):
            actual = tuple(settings[key][axis] for axis in "xyz")
            require(math.dist(actual, expected) < .0001, f"wrong {key}")
    require([int(f["tick"]) for f in frames] == list(range(START, END + 1)), "incomplete timeline")
    transitions = [(int(f["tick"]), f["mode"]) for p, f in zip(frames, frames[1:]) if p["mode"] != f["mode"]]
    require(frames[0]["mode"] == "animated" and transitions[:1] == [(0, "down")]
            and [mode for _, mode in transitions[1:]] == ["rising", "animated"], "missing fall or recovery")
    require(all(START <= int(e["tick"]) <= END for e in events), "out-of-range event")
    require([(e["tick"], e["detail"]) for e in events if e["kind"] == "input"] == [("0", "rifle")],
            "missing input")
    require(all(e["flag"] == "1" and frames[int(e["tick"]) - START]["mode"] == "animated"
                for e in events if e["kind"] == "shot"), "prohibited shot")
    hits = [e for e in events if e["kind"] == "hit"]
    require(len(hits) == 1 and hits[0]["tick"] == "0" and float(hits[0]["damage"]) == 50
            and hits[0]["detail"] == "torso", "B50 hit")
    require([(e["tick"], e["detail"]) for e in events if e["kind"] == "decision"] == [("0", "fall")],
            "not the B50 fall decision")
    impulses = [e for e in events if e["kind"] == "impulse"]
    require(len(impulses) == 2 and all(e["tick"] == "0" for e in impulses)
            and all(any(e["part"] == part and math.dist(vector(e, "vector"), (0, 0, z)) < .01
                        for e in impulses) for part, z in (("D2 Bip01 Pelvis", 13), ("D2 Bip01 Spine2", 44))),
            "unexpected impulses")
    inputs = [(e["tick"], e["kind"], e["part"], e["detail"], vector(e, "point"), vector(e, "vector"))
              for e in events if int(e["tick"]) <= 0 and e["kind"] in ("input", "hit", "decision", "shot", "impulse")]
    signature = ([settings[k] for k in ("source", "side", "player", "step", "resolution")], inputs, full)
    contacts = [e for e in events if e["kind"] == "contact" and e["detail"] == "block"]
    require(bool(contacts) == blocked, "unexpected obstacle contact state")
    for event in contacts:
        require(0 < int(event["tick"]) <= END, "invalid time of contact")
        require(abs(math.hypot(*vector(event, "vector")) - 1) < .01, "invalid contact normal")
        require(all(math.isfinite(x) for x in vector(event, "point")), "invalid contact point")
    if settings["captureFps"] and not data_only:
        require(settings["captureFps"] == 60, "wrong video rate")
        for view in (("side", "player") if full else ("side",)):
            pictures = sorted((path / "frames" / trial / view).glob("*.jpg"))
            count = len(frames) if full else 168
            require([f.stem for f in pictures] == [f"{n:04d}" for n in range(count)]
                    and all(f.stat().st_size for f in pictures), f"missing {view} frames")

    rows = [measure(a, b) for a, b in zip(frames, frames[1:])]
    rise_tick = transitions[1][0]
    for row in rows:
        require(all(math.isfinite(v) for v in row.values() if isinstance(v, float)), "invalid measurement")
        if active and blocked and row["tick"] >= rise_tick:
            for side in ("left", "right"):
                require(0 <= row[side + "_depth_cm"] < .1,
                        f"{side} foot inside block at tick {row['tick']}")
        right = row["right_grip_error_cm"]
        require(right is not None or "fullB50" not in settings, "right wrist missing")
        if row["rise_ik"] is not None:
            require(row["rise_ik"] == int(active and row["mode"] == "rising"), "IK outside active rise")
            if row["rise_ik"]:
                require(row["left_grip_error_cm"] < 3 and right < 3, "lost grip on rise")
            else:
                require(abs(row["left_before_ik_cm"] - row["left_grip_error_cm"]) < .001,
                        "grip changed outside rise")
        if active and 1 <= row["tick"] <= 12:
            require(row["delta_axis_deg"] < 5, "abrupt muzzle motion")
            require(row["left_grip_error_cm"] < 3, "lost left grip")
            require(right is None or right < 3, "lost right grip")
            require(row["pelvis_step_cm"] < 4, "pelvis discontinuity")
    return signature, rows, contacts


def summary(case, rows, contacts):
    early = [r for r in rows if 1 <= r["tick"] <= 12]
    rising = [r for r in rows if r["mode"] == "rising"]
    down = [r for r in rows if r["mode"] == "down"]
    first = contacts[0] if contacts else {}
    return {
        "case": case,
        "first_pitch_change_deg": early[0]["delta_pitch_deg"],
        "max_axis_step_12_deg": max(r["delta_axis_deg"] for r in early),
        "max_pelvis_step_12_cm": max(r["pelvis_step_cm"] for r in early),
        "first_contact_tick": first.get("tick"),
        "first_contact_part": first.get("part"),
        "rise_tick": rising[0]["tick"],
        "max_left_before_ik_rising_cm": max(r["left_before_ik_cm"] for r in rising)
        if rising[0]["left_before_ik_cm"] is not None else None,
        "control_tick": rising[-1]["tick"] + 1,
        "max_foot_depth_from_rise_cm": max(max(r["left_depth_cm"], r["right_depth_cm"])
                                           for r in rows if r["tick"] >= rising[0]["tick"]),
        **{f"max_{hand}_gap_{phase}_cm": max(r[hand + "_grip_error_cm"] for r in samples)
           if samples[0][hand + "_grip_error_cm"] is not None else None
           for phase, samples in (("12", early), ("down", down), ("rising", rising))
           for hand in ("left", "right")},
    }


def write_csv(path, rows):
    with path.open("w", newline="", encoding="utf-8-sig") as output:
        writer = csv.DictWriter(output, fieldnames=rows[0])
        writer.writeheader()
        writer.writerows(rows)


def compare_replay(folder, reference):
    """Check that turning capture on or off did not change the underlying run."""
    for case in CASES:
        for file in ("inputs.csv", "frames.csv", "events.csv"):
            original = read_csv(reference / case / file)
            replay = read_csv(folder / case / file)
            for a, b in zip(original, replay):
                if a != b:
                    field = next(k for k in a.keys() | b.keys() if a.get(k) != b.get(k))
                    tick = a.get("tick", "input")
                    raise ValueError(f"{case}/{file}: different {field} at tick {tick}")
            if len(original) != len(replay):
                raise ValueError(f"{case}/{file}: different row count")


def check(folder, data_only=False):
    ticks, totals = [], []
    reference = None
    for case in CASES:
        signature, rows, contacts = verify_take(folder / case, data_only)
        if reference is None:
            reference = signature
        if signature != reference:
            raise ValueError(f"{case}: different build, camera, shot phase, impact or impulse")
        ticks.extend({"case": case, **r} for r in rows)
        totals.append(summary(case, rows, contacts))
        print(case, "contact:", [(e["tick"], e["part"], vector(e, "point")) for e in contacts[:1]])
    write_csv(folder / "ticks.csv", ticks)
    write_csv(folder / "summary.csv", totals)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--data-only", action="store_true", help="check a CSV export without the original JPEG files")
    parser.add_argument("--match", type=Path, help="compare all recorded input, physics and event rows to a previous run")
    args = parser.parse_args()
    check(args.folder, args.data_only)
    if args.match:
        compare_replay(args.folder, args.match)
        print("Five takes match the reference.")
