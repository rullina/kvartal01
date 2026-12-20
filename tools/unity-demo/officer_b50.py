"""Check the five B50 takes from -kvOfficerCheck <folder> -kvB50."""
import argparse
import csv
import json
import math
from pathlib import Path

from officer_lab_report import angle, read_csv, vector

CASES = ("d2-open", "d2-block", "active-open", "active-block", "active-offset")


def pitch(frame):
    return math.degrees(math.asin(max(-1, min(1, float(frame["axis_y"])))))


def measure(prev, frame):
    def travel(key):
        return 100 * math.dist(vector(prev, key), vector(frame, key))
    return {
        "tick": int(frame["tick"]),
        "pitch_deg": pitch(frame),
        "delta_pitch_deg": pitch(frame) - pitch(prev),
        "delta_axis_deg": angle(vector(prev, "axis"), vector(frame, "axis")),
        "left_grip_error_cm": 100 * math.dist(vector(frame, "wrist"), vector(frame, "grip")),
        "left_wrist_step_cm": travel("wrist"),
        "pelvis_step_cm": travel("pelvis"),
        "pelvis_height_m": float(frame["pelvis_y"]),
        "pelvis_z_m": float(frame["pelvis_z"]),
        "physical_pelvis_step_cm": travel("physical_pelvis"),
    }


def check(folder):
    result, contacts = [], {}
    reference = None
    for case in CASES:
        path = folder / case
        settings = json.loads((path / "settings.json").read_text(encoding="utf-8-sig"))
        frames = read_csv(path / "frames.csv")
        events = read_csv(path / "events.csv")

        def require(ok, message):
            if not ok:
                raise ValueError(f"{case}: {message}")

        require([int(f["tick"]) for f in frames] == list(range(-24, 361)), "incomplete timeline")
        require(frames[-1]["mode"] == "animated", "no recovery")
        require(all(e["flag"] == "1" for e in events if e["kind"] == "shot"), "prohibited shot")
        hits = [e for e in events if e["kind"] == "hit"]
        require(len(hits) == 1 and hits[0]["tick"] == "0" and float(hits[0]["damage"]) == 50, "B50")
        inputs = [(e["tick"], e["kind"], e["part"], e["detail"], vector(e, "point"), vector(e, "vector"))
                  for e in events if int(e["tick"]) <= 0 and e["kind"] in ("input", "hit", "decision", "shot", "impulse")]
        signature = (settings["side"], settings["step"], settings["resolution"], inputs)
        if reference is None:
            reference = signature
        require(signature == reference, "different camera, shot phase, impact or impulse")
        contacts[case] = [e for e in events if e["kind"] == "contact" and e["detail"] == "block"]
        require(bool(contacts[case]) == ("open" not in case), "unexpected obstacle contact state")
        for event in contacts[case]:
            require(int(event["tick"]) > 0, "obstacle already touching at impact")
            require(abs(math.hypot(*vector(event, "vector")) - 1) < .01, "invalid contact normal")
            require(all(math.isfinite(x) for x in vector(event, "point")), "invalid contact point")
        if settings["captureFps"] and (path / "frames").exists():
            pictures = sorted(path.glob("frames/*/side/*.jpg"))
            require([f.stem for f in pictures] == [f"{n:04d}" for n in range(168)], "missing frames")
        rows = [measure(a, b) for a, b in zip(frames, frames[1:])]
        if case.startswith("active"):
            for row in rows:
                if 1 <= row["tick"] <= 12:
                    require(row["delta_axis_deg"] < 5, "abrupt muzzle motion")
                    require(row["left_grip_error_cm"] < 3, "lost left grip")
                    require(row["pelvis_step_cm"] < 4, "pelvis discontinuity")
        result.extend({"case": case, **r} for r in rows)
        first = contacts[case][:1]
        print(case, "contact:", [(e["tick"], e["part"], vector(e, "point")) for e in first])
    with (folder / "ticks.csv").open("w", newline="", encoding="utf-8-sig") as output:
        writer = csv.DictWriter(output, fieldnames=result[0])
        writer.writeheader()
        writer.writerows(result)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    check(parser.parse_args().folder)
