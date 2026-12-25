"""Validate -carStudy against the ordinary -pairs run and summarize sampled intrusions."""
import csv
import math
import sys
from collections import defaultdict
from pathlib import Path

folder = Path(sys.argv[1])


def read(name):
    with (folder / name).open(encoding="utf-8-sig", newline="") as f:
        yield from csv.DictReader(f)


cases = ("direct80", "edge80", "direct30", "pass")
engines = ("ARSA", "Open Delirium++")
variants = ("baseline", "split", "moving")
reference = {(r["case"], r["engine"]): r for r in read("pairs.csv")
             if r["case"] in cases and r["pair"] == "1"}
cars = list(read("cars.csv"))
expected = [(c, e, v) for c in cases for v in variants for e in engines]
assert [(r["case"], r["engine"], r["variant"]) for r in cars] == expected
samples = defaultdict(list)
for s in read("segments.csv"):
    key = (s["case"], s["engine"], s["variant"])
    assert key in expected and key[0] != "pass", key
    assert 0 <= int(s["slot"]) < 21 and int(s["box"]) in (0, 1), s
    assert 0 <= int(s["part"]) < (17 if key[1] == "ARSA" else 21), s
    assert all(math.isfinite(float(s[k])) for k in ("display_m", "raw_m", "hip_z", "car_z")), s
    samples[key].append(s)

print("case,engine,variant,ticks,hip_changes,display_cm,slot,frame,sub,raw_cm,hip_max_m")
for key, r in zip(expected, cars):
    case, engine, variant = key
    ref = reference[case, engine]
    assert r["seed"] == "1301" and int(r["pair"]) == variants.index(variant)+1, key
    assert int(r["hits"]) == int(case != "pass") and int(r["damage"]) == 0, key
    assert "hip_inside_car" not in r["flags"] and math.isfinite(float(r["hip_max_m"])), key
    for field in ("contact", "slot", "kph", "action", "trace"):
        assert r[field] == ref[field], (key, field)
    if variant == "baseline":
        for field in ("depth_m", "hip_max_m"):
            assert abs(float(r[field])-float(ref[field])) < .0002, (key, field)
    if case == "pass":
        assert not samples[key] and float(r["depth_m"]) == 0 and r["contact"] == "-1", key
        continue
    steps = 1 if variant == "baseline" else 4
    start = int(r["contact"])
    assert start >= 0
    ticks = [(f, n) for f in range(start, start+240) for n in range(1, steps+1)]
    pelvis = [s for s in samples[key] if s["slot"] == s["box"] == "0"]
    assert [(int(s["frame"]), int(s["sub"])) for s in pelvis] == ticks, key
    for s in samples[key]:
        assert int(s["steps"]) == steps and 1 <= int(s["sub"]) <= steps, key
        assert start <= int(s["frame"]) < start+240, key
        assert s["hip_changed"] in ("True", "False"), key
    # For LEAD the SDK accumulates elapsed time. The first three poses are stale.
    if engine == "Open Delirium++":
        assert all(s["hip_changed"] == "False" for s in pelvis if int(s["sub"]) < steps), key
    solved = [s for s in samples[key] if engine == "ARSA" or int(s["sub"]) == steps]
    end_depth = max(0, max(float(s["display_m"]) for s in solved if int(s["sub"]) == steps))
    assert abs(end_depth-float(r["depth_m"])) < .0001, key
    peak = max(solved, key=lambda s: float(s["display_m"]))
    depth = max(0, float(peak["display_m"]))
    raw = max(0, max(float(s["raw_m"]) for s in solved))
    hit = [peak[k] for k in ("slot", "frame", "sub")] if depth else [""]*3
    changes = sum(s["hip_changed"] == "True" for s in pelvis)
    print(*key, len(ticks), changes, round(100*depth, 3), *hit, round(100*raw, 3),
          r["hip_max_m"], sep=",")
