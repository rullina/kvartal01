"""Validate -p7ArsaMatrix against -carStudy in the same Runs directory."""
import csv
import math
import sys
from collections import defaultdict
from pathlib import Path

folder = Path(sys.argv[1])
cases = ("direct80", "edge80", "direct30", "pass", "left30", "right30",
         "yawL30", "yawR30", "left80", "right80", "yawL80", "yawR80")
seeds = ("1301", "1302", "1303")
modes = ("baseline", "split", "moving", "pose")


def read(name):
    with (folder / name).open(encoding="utf-8-sig", newline="") as src:
        yield from csv.DictReader(src)


def xyz(row):
    p = tuple(float(row[k]) for k in "xyz")
    assert all(map(math.isfinite, p)), row
    return p


def key(row):
    return row["case"], row["seed"], row["mode"]


rows = list(read("arsa.csv"))
expected = [(c, s, m) for c in cases for s in seeds
            for m in (modes + ("panels", "linear") if c == "direct80" else modes)]
assert list(map(key, rows)) == expected, "Incomplete, duplicate or reordered matrix"
runs = dict(zip(expected, rows))
paths = defaultdict(list)
for r in read("arsa-hip.csv"):
    assert key(r) in runs, r
    paths[key(r)].append((int(r["frame"]), int(r["sub"]), xyz(r)))

for (case, seed, mode), r in runs.items():
    hit = case != "pass"
    start = int(r["contact"])
    count = 1 if mode == "baseline" else 4
    assert int(r["hits"]) == int(hit) and (start >= 0 if hit else start == -1), r
    assert 0 <= float(r["end_m"]) <= float(r["display_m"]) <= .79, r
    assert 0 <= float(r["raw_m"]) <= .79 and math.isfinite(float(r["hip_m"])), r
    trail = paths[case, seed, mode]
    assert len(trail) == int(r["steps"]) == (240 * count if hit else 0), r
    assert [(f, n) for f, n, _ in trail] == [
        (start + j // count, j % count + 1) for j in range(len(trail))], r
    if hit:
        target = 30 if case.endswith("30") else 80
        assert abs(float(r["kph"]) - target) < 2, r
        angle = -10 if case.startswith("yawL") else 10 if case.startswith("yawR") else 0
        # Officer in chassis coordinates, so the sign opposes the vehicle offset.
        x = .88 if case.startswith("left") else -.88 if case.startswith(("right", "edge")) else 0
        assert abs(float(r["yaw_deg"]) - angle) < .1 and abs(float(r["lateral_m"]) - x) < .02, r
    else:
        assert float(r["raw_m"]) == float(r["display_m"]) == 0, r
    if mode == "pose":
        ref = runs[case, seed, "moving"]
        for field in ("contact", "kph", "raw_m", "hip_m", "ground", "fall", "recovery", "changed"):
            assert ref[field] == r[field], (case, seed, field)
        assert trail == paths[case, seed, "moving"], (case, seed, "pelvis changed")
        if case == "direct80":
            assert float(r["display_m"]) < float(ref["display_m"]) and float(r["raw_m"]) == 0, r
        if float(r["display_m"]) > float(ref["display_m"]):
            print("REGRESSION", case, seed, ref["display_m"], r["display_m"])

# Cross-check peaks at substeps, including the peak missed by the frame-end metric.
samples = defaultdict(list)
for r in read("segments.csv"):
    if r["engine"] == "ARSA":
        samples[r["case"], r["variant"]].append(r)
for r in read("cars.csv"):
    if r["engine"] != "ARSA":
        continue
    c, m = r["case"], r["variant"]
    test = runs[c, "1301", m]
    for field in ("contact", "kph", "hits", "fall", "recovery", "ground_frame", "hip_max_m"):
        assert r[field] == test[{"ground_frame": "ground", "hip_max_m": "hip_m"}.get(field, field)], r
    for field in ("raw_m", "display_m"):
        peak = max([0.] + [float(x[field]) for x in samples[c, m]])
        assert abs(peak - float(test[field])) < .000002, (c, m, field)
    assert abs(float(test["end_m"]) - float(r["depth_m"])) < .0001, r

for mode in ("split", "moving", "pose"):
    assert runs["direct80", "1301", mode]["changed"] == "960"
peak = max(samples["direct80", "moving"], key=lambda r: float(r["display_m"]))
assert (peak["slot"], peak["frame"], peak["sub"]) == ("14", "741", "3") and float(peak["raw_m"]) < 0

# D2 lengths and root position must survive rotation-only retargeting.
bones = defaultdict(dict)
for r in read("arsa-joints.csv"):
    frame = bones[r["mode"], int(r["frame"])]
    slot = int(r["slot"])
    assert slot not in frame, r
    frame[slot] = xyz(r)
assert len(bones) == 480
for f, n, hip in paths["direct80", "1301", "pose"]:
    if n != 4:
        continue
    a, b = bones["moving", f], bones["pose", f]
    assert set(a) == set(b) == set(range(21)) and a[0] == b[0]
    # Reading back Transform.position includes a world-local-world float round trip.
    assert math.dist(a[0], hip) < 1e-5, f
    for i in (13, 14, 15, 17, 18, 19):
        assert abs(math.dist(a[i], a[i+1]) - math.dist(b[i], b[i+1])) < 1e-5, (f, i)

print(f"PASS: {len(rows)} runs, {sum(map(len, paths.values()))} samples, matching pelvis paths and arm lengths")
for c in cases:
    print(c, *(f"{m}={100*max(float(runs[c, s, m]['display_m']) for s in seeds):.3f} cm" for m in modes))
