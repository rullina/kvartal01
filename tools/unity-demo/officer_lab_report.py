#!/usr/bin/env python3
"""Check an I-13 Unity recording and derive one CSV row per trial."""
import argparse
import csv
import json
import math
from collections import defaultdict
from pathlib import Path

START = -24
FPS = 60
GRIP_LIMIT_CM = 3
CAPTURED = ("A01-open", "A01-block", "B49", "B-rise")
EXPECTED_B = {"B49": (1, 0), "B50": (1, 1), "B-series": (3, 1), "B-rise": (2, 2), "B-dead": (1, 1)}
AXES = "xyz"


def read_csv(path):
    with path.open(newline="", encoding="utf-8-sig") as file:
        return list(csv.DictReader(file))


def group(rows):
    result = defaultdict(list)
    for row in rows:
        result[row["id"]].append(row)
    return result


def vector(row, prefix):
    return tuple(float(row[f"{prefix}_{axis}"]) for axis in AXES)


def subtract(a, b):
    return tuple(x - y for x, y in zip(a, b))


def angle(a, b):
    cosine = sum(x * y for x, y in zip(a, b)) / (math.hypot(*a) * math.hypot(*b))
    return math.degrees(math.acos(max(-1, min(1, cosine))))


def ms(tick):
    return round(int(tick) * 1000 / FPS, 1)


def yes(row, key):
    return row[key] == "1"


def planted(row, foot):
    return (yes(row, foot + "_ground") or yes(row, foot + "_block") or
            float(row[foot + "_gap_m"]) <= .018)


def ground_support(row):
    left, right = planted(row, "left"), planted(row, "right")
    return "both" if left and right else "left" if left else "right" if right else "none"


def horizontal(a, b, point):
    delta = subtract(vector(a, point), vector(b, point))
    return math.hypot(delta[0], delta[2])


def window_start(rows, passes, length=3):
    start, count = None, 0
    for row in rows:
        if not passes(row):
            count = 0
            continue
        if not count:
            start = row["tick"]
        count += 1
        if count == length:
            return ms(start)
    return ""


def longest_streak(rows, passes):
    longest = current = 0
    for row in rows:
        current = current + 1 if passes(row) else 0
        longest = max(longest, current)
    return longest


def verify(inputs, frames, events, checks, folder):
    ids = {row["id"] for row in inputs}
    if set(frames) != ids or set(events) != ids:
        raise ValueError("IDs differ between inputs, frames and events")
    for run in inputs:
        name = run["id"]
        expected = list(range(START, int(run["end_tick"]) + 1))
        if [int(row["tick"]) for row in frames[name]] != expected:
            raise ValueError(f"{name}: missing or duplicate physics samples")
        if sum(e["kind"] == "input" for e in events[name]) == 0:
            raise ValueError(f"{name}: no logged input")
    blocks = [row for row in inputs if yes(row, "block")]
    if len(blocks) != 5 or sum(yes(row, "holdout") for row in blocks) != 1:
        raise ValueError("five pairs and one held-out start required")
    indexed = {row["id"]: row for row in inputs}
    for block in blocks:
        name = block["id"]
        opened = indexed[name.replace("-block", "-open")]
        paired_keys = set(block) - {"id", "block"}
        if any(block[key] != opened[key] for key in paired_keys):
            raise ValueError(f"{name}: inconsistent pair")
        event = next(e for e in events[name] if e["kind"] == "input")
        other = next(e for e in events[opened["id"]] if e["kind"] == "input")
        if not yes(event, "flag") or math.dist(vector(event, "point"), vector(other, "point")) > .001:
            raise ValueError(f"{name}: obstacle overlaps at start or impact points differ")
        for tick in range(START, 0):
            if math.dist(vector(frames[name][tick - START], "pelvis"),
                         vector(frames[opened["id"]][tick - START], "pelvis")) > .001:
                raise ValueError(f"{name}: different pre-impact trajectory at {tick}")

    for name in ids:
        series = events[name]
        if any(e["kind"] == "shot" and not yes(e, "flag") for e in series):
            raise ValueError(f"{name}: NPC fired in a prohibited state")
        if indexed[name]["method"] == "A":
            if any(row["dynamic"] != "0" or row["hp"] != "300" for row in frames[name]):
                raise ValueError(f"{name}: D2 changed its native mode or took damage in A")
        elif name in EXPECTED_B:
            expected_hits, falls = EXPECTED_B[name]
            hits = [e for e in series if e["kind"] == "hit"]
            if len(hits) != expected_hits or any(e["detail"] != "torso" for e in hits):
                raise ValueError(f"{name}: wanted {expected_hits} torso hits, got {[(e['tick'], e['detail']) for e in hits]}")
            if sum(e["kind"] == "decision" and e["detail"] == "fall" for e in series) != falls:
                raise ValueError(f"{name}: stock gameplay issued an unexpected fall count")
            if frames[name][-1]["mode"] != ("dead" if name == "B-dead" else "animated"):
                raise ValueError(f"{name}: unexpected final mode")
    if not any(e["kind"] == "shot" for trial in events.values() for e in trial):
        raise ValueError("no actual NPC shot was recorded")
    for name in ("camera_shift", "before_second_reset", "reset_1", "reset_2"):
        if not any(check["id"] == name and yes(check, "passed") for check in checks):
            raise ValueError(f"failed or missing {name}")
    if folder.joinpath("frames").is_dir():
        for name in CAPTURED:
            counts = [len(list(folder.glob(f"frames/{name}/{view}/*.jpg"))) for view in ("side", "player")]
            end = int(indexed[name]["end_tick"])
            if counts != [(end - START) // 5 + 1] * 2:
                raise ValueError(f"{name}: missing synchronized capture frames: {counts}")


def summarize(run, frames, events, control):
    initial = frames[-1]
    samples = [frames[tick] for tick in sorted(frames) if tick >= 0]
    by_type = defaultdict(list)
    for event in events:
        by_type[event["kind"]].append(event)
    width = lambda row: 100 * math.dist(vector(row, "grip"), vector(row, "wrist"))
    exceeded = [row for row in samples if yes(row, "grip_required") and width(row) > GRIP_LIMIT_CM]
    required = [row for row in samples if yes(row, "grip_required")]
    separated = longest_streak(samples, lambda row: yes(row, "grip_required") and width(row) > GRIP_LIMIT_CM)

    aim = []
    step = []
    for row in samples:
        tick = int(row["tick"])
        baseline = control[tick] if control else initial
        aim.append(angle(vector(row, "axis"), vector(baseline, "axis")))
        if control and any(planted(row, foot) and horizontal(row, baseline, foot) >= .06
                           for foot in ("left", "right")):
            step.append(row)

    aim_excursion = next((i for i, a in enumerate(aim) if a > 3), None)
    if aim_excursion is None:
        aim_return = 0
    else:
        aim_return = window_start(samples[aim_excursion + 1:], lambda row: aim[int(row["tick"])] <= 3, 6)

    transitions = [e for e in by_type["mode"] if int(e["tick"]) >= 0]
    interrupted = any(e["detail"].endswith((">stagger", ">down", ">rising", ">dead")) for e in transitions)
    returns = [e for e in transitions if e["detail"].endswith(">animated")]
    pots = [row for row in samples if row["mode"] == "dead"]
    late = pots[-FPS:]
    late_move = max((math.dist(vector(late[0], "pelvis"), vector(p, "pelvis")) for p in late), default=0)

    pairs = list(zip([initial] + samples[:-1], samples))
    slide = {}
    for foot in ("left", "right"):
        slide[foot] = sum(horizontal(a, b, foot) for a, b in pairs[:FPS]
                          if planted(a, foot) and planted(b, foot))
    pelvis_jump = max(math.dist(vector(a, "pelvis"), vector(b, "pelvis")) for a, b in pairs)
    root_jump = max(math.dist(vector(a, "root"), vector(b, "root")) for a, b in pairs)
    gap_jump = max((math.dist(subtract(vector(a, "pelvis"), vector(a, "root")),
                                  subtract(vector(b, "pelvis"), vector(b, "root")))
                        for a, b in pairs if a["mode"] != b["mode"]), default=0)
    depth = lambda row: max(float(row["left_depth_m"]), float(row["right_depth_m"]))
    block_contact = [row for row in samples if yes(row, "left_block") or yes(row, "right_block")]
    overlaps = [row for row in samples if depth(row) > .001]
    fault = pelvis_jump > .25 or longest_streak(samples, lambda row: depth(row) > .025) >= 3
    shot_flags = sum(not yes(event, "flag") for event in by_type["shot"])
    result = {
        **run, "support_at_input": ground_support(initial), "dynamic_before": initial["dynamic"],
        "world_impact_xyz_m": " ".join(by_type["input"][0][f"point_{axis}"] for axis in AXES),
        "input_result": by_type["input"][0]["detail"],
        "fall_commands": sum(e["detail"] == "fall" for e in by_type["decision"]),
        "outcome": "disabled" if late else "fell_recovered" if any(e["detail"] == "fall" for e in by_type["decision"]) and returns else
                   "interrupted" if interrupted else "held_mode",
        "control_return_ms": ms(returns[-1]["tick"]) if returns else "" if interrupted else 0,
        "corrective_step_ms": ms(step[0]["tick"]) if step else "",
        "left_slide_cm_first_second": round(100 * slide["left"], 3),
        "right_slide_cm_first_second": round(100 * slide["right"], 3),
        "foot_block_solver_ticks": len(block_contact), "foot_block_overlap_ticks": len(overlaps),
        "max_block_depth_cm": round(100 * max(map(depth, samples)), 3),
        "max_pelvis_step_cm": round(100 * pelvis_jump, 3), "max_root_step_cm": round(100 * root_jump, 3),
        "mode_switch_root_pelvis_cm": round(100 * gap_jump, 3),
        "dead_last_second_pelvis_cm": round(late_move * 100, 3) if late else "",
        "max_grip_cm_all": round(max(map(width, samples)), 3),
        "max_grip_cm_required": round(max(map(width, required), default=0), 3),
        "required_grip_separation_ms": ms(len(exceeded)), "longest_grip_separation_ms": ms(separated),
        "grip_return_ms": window_start(samples, lambda row: int(row["tick"]) > int(exceeded[0]["tick"]) and
                                       yes(row, "grip_required") and width(row) <= GRIP_LIMIT_CM) if exceeded else "",
        "grip_released_by_command_ticks": 0,
        "max_aim_delta_deg": round(max(aim), 3), "aim_return_ms": aim_return,
        "hp_before": initial["hp"], "hp_after": samples[-1]["hp"],
        "hits": len(by_type["hit"]), "shots": len(by_type["shot"]), "forbidden_shots": shot_flags,
        "max_shot_axis_error_deg": round(max((float(e["angle_deg"]) for e in by_type["shot"]), default=0), 3)
                                  if by_type["shot"] else "",
        "game_net_impulses_ns": " | ".join(
            f"{e['tick']}:{e['part']}={math.hypot(*vector(e, 'vector')):.3f}" for e in by_type["impulse"]),
        "screening_fault": int(fault or shot_flags > 0),
    }
    return result


def dataset(folder):
    settings = json.loads((folder / "settings.json").read_text(encoding="utf-8-sig"))
    inputs = read_csv(folder / "inputs.csv")
    frames = group(read_csv(folder / "frames.csv"))
    events = group(read_csv(folder / "events.csv"))
    checks = read_csv(folder / "checks.csv")
    verify(inputs, frames, events, checks, folder)
    perf = read_csv(folder / "frame-time.csv")
    ins = {name: {int(row["tick"]): row for row in rows} for name, rows in frames.items()}
    totals = [summarize(run, ins[run["id"]], events[run["id"]], ins.get(run["control"])) for run in inputs]
    return settings, totals, checks, perf, frames, events


def write_summary(path, totals):
    with path.open("w", newline="", encoding="utf-8") as file:
        writer = csv.DictWriter(file, fieldnames=list(totals[0]))
        writer.writeheader()
        writer.writerows(totals)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="directory written by -kvOfficerCheck")
    parser.add_argument("--check", action="store_true", help="validate the scene recording")
    parser.add_argument("--csv", type=Path, help="write the per-trial comparison")
    opts = parser.parse_args()
    settings, totals, checks, perf, _, _ = dataset(opts.folder)
    if opts.csv:
        write_summary(opts.csv, totals)
    print(f"I-13 {settings['source']}: {len(totals)} trials, {len(checks)} scene checks, "
          f"{sum(row['hits'] for row in totals)} game hits, {sum(row['forbidden_shots'] for row in totals)} prohibited shots")
    for row in perf:
        print(f"{row['scenario']} unrecorded frame ms p50/p95/p99: "
              f"{row['p50_ms']}/{row['p95_ms']}/{row['p99_ms']} ({row['samples']} frames)")


if __name__ == "__main__":
    main()
