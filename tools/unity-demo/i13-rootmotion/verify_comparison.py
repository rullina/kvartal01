"""Check that both I-13 recordings can be compared without changing their inputs."""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from officer_lab_report import CAPTURED, FPS, START, group, read_csv, vector


def compare(d2, candidate):
    settings = [json.loads((folder / "settings.json").read_text()) for folder in (d2, candidate)]
    for field in ("source", "unity", "rig", "rifle", "avatar", "bones", "slots", "clips", "segmentCount",
                  "bodyMass", "chestMass", "step", "pointChestLocal", "blockSize", "floorDynamicFriction",
                  "floorStaticFriction", "solverPosition", "solverVelocity", "player", "side", "captureFps"):
        if settings[0][field] != settings[1][field]:
            raise ValueError(f"Mismatched {field}")

    baseline_inputs = read_csv(d2 / "inputs.csv")
    candidate_inputs = read_csv(candidate / "inputs.csv")
    if [run["id"] for run in baseline_inputs] != [run["id"] for run in candidate_inputs]:
        raise ValueError("Different trial matrix")

    frames = group(read_csv(candidate / "frames.csv"))
    events = group(read_csv(candidate / "events.csv"))
    if set(frames) != set(events) or set(frames) != {run["id"] for run in candidate_inputs}:
        raise ValueError("Different trial IDs in the RootMotion frames and events")

    for ref, run in zip(baseline_inputs, candidate_inputs):
        name = run["id"]
        if run["variant"] != "PuppetMaster + Final IK" or any(run[key] != ref[key] for key in ref if key != "variant"):
            raise ValueError(f"{name}: the two variants did not get the same inputs")
        end = int(run["end_tick"])
        if [int(row["tick"]) for row in frames[name]] != list(range(START, end + 1)):
            raise ValueError(f"{name}: incomplete frame timeline")
        for row in frames[name]:
            gaps = (float(row["grip_before_ik_cm"]), float(row["grip_after_ik_cm"]))
            if not all(math.isfinite(gap) and gap >= 0 for gap in gaps):
                raise ValueError(f"{name}: invalid IK measurement at tick {row['tick']}")
            if abs(gaps[1] - 100 * math.dist(vector(row, "wrist"), vector(row, "grip"))) > .002:
                raise ValueError(f"{name}: final IK measurement differs from the recorded grip points")

        trial_events = events[name]
        if run["method"] == "A":
            if any(row["hits"] != "0" or int(row["dynamic"]) != settings[1]["segmentCount"] for row in frames[name]):
                raise ValueError(f"{name}: the active rig changed simulation mode or took damage in A")
            if float(run["impulse_ns"]) > 0:
                measured = [e for e in trial_events if (e["kind"], e["detail"]) == ("impulse", "balance")]
                expected = (int(run["side"]) * float(run["impulse_ns"]), 0, 0)
                if len(measured) != 1 or math.dist(vector(measured[0], "vector"), expected) > .01:
                    raise ValueError(f"{name}: the physics input did not accept the prescribed impulse")
        else:
            hits = sum(e["kind"] == "hit" for e in trial_events)
            falls = sum((e["kind"], e["detail"]) == ("decision", "fall") for e in trial_events)
            prohibited = sum(e["kind"] == "shot" and e["flag"] == "0" for e in trial_events)
            print(f"{name}: hits={hits}, game falls={falls}, prohibited NPC shots={prohibited}")

        if name in CAPTURED:
            count = (end - START) // (FPS // settings[1]["captureFps"]) + 1
            for view in ("side", "player"):
                if len(list(candidate.glob(f"frames/{name}/{view}/*.jpg"))) != count:
                    raise ValueError(f"{name}: incomplete {view} capture")

    print(f"I-13 compared {len(candidate_inputs)} trials with matching settings and inputs.")


if __name__ == "__main__":
    compare(*(Path(arg) for arg in sys.argv[1:]))
