"""Validate -openStudy and compare solved poses with -carStudy in the same Runs."""
import csv
import math
import sys
from collections import defaultdict
from itertools import product
from pathlib import Path

CASES = ("direct80", "edge80", "direct30", "pass", "left30", "right30",
         "yaw-30", "yaw+30", "left80", "right80", "yaw-80", "yaw+80")
SEEDS = ("1301", "1302", "1303")
MODES = ("baseline", "split", "moving", "sweep")
PEAKS = ("display_m", "raw_m", "foot_m")


def read(folder, name):
    with (folder / name).open(encoding="utf-8-sig", newline="") as stream:
        yield from csv.DictReader(stream)


def key(r):
    return r["case"], r["seed"], r["variant"]


def check_run(k, row, path):
    case, _, mode = k
    hit = case != "pass"
    start = int(row["contact"])
    assert int(row["hits"]) == int(hit), k
    assert (start >= 0 if hit else start == -1), k
    if hit:
        assert abs(float(row["kph"]) - (30 if case.endswith("30") else 80)) < 2, k
    assert len(path) == int(row["steps"]) == (240 if hit else 769), k
    assert "hip_inside_car" not in row["flags"], k
    for i, p in enumerate(path, max(start, 0)):
        assert int(p["frame"]) == i, (k, i)
        for field in (*PEAKS, "hip_x", "hip_y", "hip_z", "hip_distance", "head_y",
                      "foot_y", "front_m", "floor_min_m"):
            assert math.isfinite(float(p[field])), (k, i, field)
        back = float(p["back_s"])
        assert 0 <= back <= (1/60 if mode == "sweep" else 0), (k, i)
        if back > 0 and i > start:
            previous = path[i-start-1]
            assert previous["support"] == "False" and float(previous["hip_y"]) >= .5, (k, i)
    assert int(row["shifts"]) == sum(float(p["back_s"]) > 0 for p in path), k
    for field in PEAKS:
        peak = max(0, max(float(p[field]) for p in path))
        assert abs(peak - float(row[field])) < .000002, (k, field, peak)
    assert abs(max(float(p["hip_distance"]) for p in path) - float(row["hip_max_m"])) < .0001, k
    fell = hit and any(float(p["hip_y"]) < .5 for p in path)
    assert row["fall"] == str(fell), k
    if not hit:
        assert row["recovery"] == "NA" and float(row["display_m"]) == float(row["raw_m"]) == 0, k
    if fell:
        stable = 0
        recovery = "not_observed"
        down = float(path[0]["hip_y"]) < .5
        for prev, cur in zip(path, path[1:]):
            distance = math.dist([float(prev[f]) for f in ("hip_x", "hip_y", "hip_z")],
                                 [float(cur[f]) for f in ("hip_x", "hip_y", "hip_z")])
            height = float(cur["hip_y"])
            standing = (height > .8 and cur["support"] == "True" and
                        float(cur["head_y"]) - height > .53 and distance < .026)
            stable = stable + 1 if standing else 0
            down |= height < .5
            if down and stable >= 30:
                recovery = cur["frame"]
                break
        assert row["recovery"] == recovery, k
    if k == ("direct80", "1301", "moving"):
        p = path[724-start]
        assert p["raw_slot"] == p["display_slot"] == "6", p
        assert float(p["floor_min_m"]) > 0 and .17635 < float(p["foot_m"]) < .17638, p


def check(folder):
    expected = list(product(CASES, SEEDS, MODES))
    rows = list(read(folder, "open.csv"))
    assert list(map(key, rows)) == expected, "missing, duplicated or reordered trial"
    runs = {key(r): r for r in rows}
    paths = defaultdict(list)
    for p in read(folder, "open-path.csv"):
        paths[key(p)].append(p)
    assert set(paths) == set(runs)
    for k, row in runs.items():
        check_run(k, row, paths[k])
        for field in ("contact", "kph", "steps"):
            assert row[field] == runs[k[:2]+("moving",)][field], (k, field)

    control = [r for r in read(folder, "cars.csv") if r["engine"] == "Open Delirium++"]
    assert set(map(key, control)) == set(product(CASES[:4], SEEDS[:1], MODES[:3]))
    for r in control:
        trial = runs[key(r)]
        for field in ("contact", "kph", "hits", "hip_max_m", "fall", "recovery"):
            assert trial[field] == r[field], (key(r), field)
        assert abs(float(trial["display_m"]) - float(r["depth_m"])) < .0001, key(r)

    pelvis = [p for p in read(folder, "segments.csv") if p["case"] == "direct80" and
              p["engine"] == "Open Delirium++" and p["variant"] == "moving" and
              p["slot"] == p["box"] == "0"]
    assert len(pelvis) == 960
    for i, p in enumerate(pelvis):
        assert (int(p["frame"]), int(p["sub"])) == (722+i//4, i%4+1)
        assert p["hip_changed"] == str(i%4 == 3), p

    print("case,seed,display_delta_cm,raw_delta_cm,foot_delta_cm,hip_delta_m")
    for case, seed in product(CASES, SEEDS):
        before, after = (runs[case, seed, m] for m in MODES[2:])
        delta = [100*(float(after[f])-float(before[f])) for f in PEAKS]
        assert max(delta) <= .001, (case, seed, delta)
        assert "below_floor" not in after["flags"], (case, seed)
        if case == "direct80":
            assert all(d < 0 for d in delta), (case, seed, delta)
        print(case, seed, *(round(d, 4) for d in delta),
              round(float(after["hip_max_m"])-float(before["hip_max_m"]), 4), sep=",")
    print("I13 OPEN PASS: 144 trials, 240/960 hip changes in moving direct80", file=sys.stderr)


if __name__ == "__main__":
    check(Path(sys.argv[1]))
