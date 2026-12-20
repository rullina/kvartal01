"""Build a portable desktop comparison from the two directories produced by -kvOfficerPairs."""
import argparse
import base64
import json
from pathlib import Path

from verify_comparison import CAPTURED, GOAL, START, angle, compare, read_csv, subtract, vector


def take(folder):
    poses = {(e["id"], int(e["tick"])): vector(e, "vector")
             for e in read_csv(folder / "events.csv") if e["kind"] == "pose" and e["detail"] == "drive"}
    frames = {(f["id"], int(f["tick"])): f for f in read_csv(folder / "frames.csv")}
    cases = []
    for name in CAPTURED:
        data = []
        for i, tick in enumerate(range(START, 145, 2)):
            row = frames[name, tick]
            metrics = (
                angle(vector(row, "axis"), subtract(GOAL, vector(row, "muzzle"))),
                float(row["grip_after_ik_cm"]),
                100 * (float(row["right_x"]) - float(frames[name, -2]["right_x"])),
                100 * max(0, float(row["right_gap_m"])),
                100 * float(row["pelvis_y"]),
                100 * poses[name, tick][1],
            )
            photos = [base64.b64encode((folder / "frames" / name / view / f"{i:04}.jpg").read_bytes()).decode()
                      for view in ("side", "player")]
            data.append([*[round(x, 3) for x in metrics], *photos])
        cases.append(data)
    return cases


def build(before, after, destination):
    compare(before, after)
    source = json.loads((after / "settings.json").read_text())["source"]
    page = Path(__file__).with_name("view_pairs.html").read_text(encoding="utf-8")
    destination.write_text(page.replace("@SHA@", source[:7]).replace("@DATA@", json.dumps(
        [take(before), take(after)], allow_nan=False, separators=(",", ":"))), encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("before", "after", "destination"):
        parser.add_argument(key, type=Path)
    args = parser.parse_args()
    build(args.before, args.after, args.destination)
