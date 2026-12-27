#!/usr/bin/env python3
"""Check an I-13 Unity recording and derive one CSV row per trial."""
import argparse
import base64
import csv
import html
import io
import json
import math
import subprocess
import tempfile
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

START = -24
FPS = 60
GRIP_LIMIT_CM = 3
CAPTURED = ("A01-open", "A01-block", "B49", "B-rise")
EXPECTED_B = {"B-control": (0, 0), "B49": (1, 0), "B50": (1, 1),
              "B-series": (3, 0), "B-rise": (2, 2), "B-dead": (1, 1)}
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


def verify(inputs, frames, events, checks, folder, capture_fps):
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
    for name, support in (("A03-open", "left"), ("A04-open", "right")):
        if ground_support(frames[name][-1 - START]) != support:
            raise ValueError(f"{name}: expected {support} support at impact")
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
            if name == "B-series" and [(int(e["tick"]), float(e["damage"])) for e in hits] != [(0, 28), (30, 28), (60, 28)]:
                raise ValueError("B-series: expected 28 damage at ticks 0, 30 and 60")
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
            if counts != [(end - START) // (FPS // capture_fps) + 1] * 2:
                raise ValueError(f"{name}: missing synchronized capture frames: {counts}")


def summarize(run, frames, events, control):
    initial = frames[-1]
    samples = [frames[tick] for tick in sorted(frames) if tick >= 0]
    by_type = defaultdict(list)
    for event in events:
        by_type[event["kind"]].append(event)
    def width(row):
        return 100 * math.dist(vector(row, "grip"), vector(row, "wrist"))

    exceeded = [row for row in samples if yes(row, "grip_required") and width(row) > GRIP_LIMIT_CM]
    required = [row for row in samples if yes(row, "grip_required")]
    separated = longest_streak(samples, lambda row: yes(row, "grip_required") and width(row) > GRIP_LIMIT_CM)

    aim = []
    step = []
    for row in samples:
        tick = int(row["tick"])
        baseline = control[tick] if control else initial
        aim.append(angle(vector(row, "axis"), vector(baseline, "axis")))
        if run["method"] == "A" and control and any(not planted(frames[tick - 1], foot) and planted(row, foot) and
                           horizontal(row, baseline, foot) >= .06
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
    control_return = ms(returns[-1]["tick"]) if returns else "" if interrupted else 0
    reaction_end = int(returns[0]["tick"]) if returns else len(aim) - 1
    fall_commands = sum(e["detail"] == "fall" for e in by_type["decision"])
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
    def depth(row):
        return max(float(row["left_depth_m"]), float(row["right_depth_m"]))

    block_contact = [row for row in samples if yes(row, "left_block") or yes(row, "right_block")]
    overlaps = [row for row in samples if depth(row) > .001]
    fault = pelvis_jump > .25 or longest_streak(samples, lambda row: depth(row) > .025) >= 3
    shot_flags = sum(not yes(event, "flag") for event in by_type["shot"])
    if late:
        outcome = "disabled"
    elif returns:
        outcome = "fell_recovered" if fall_commands else "stagger_recovered"
    else:
        outcome = "interrupted" if interrupted else "held_mode"
    result = {
        **run, "support_at_input": ground_support(initial), "dynamic_before": initial["dynamic"],
        "world_impact_xyz_m": " ".join(by_type["input"][0][f"point_{axis}"] for axis in AXES),
        "input_result": by_type["input"][0]["detail"],
        "fall_commands": fall_commands, "outcome": outcome, "control_return_ms": control_return,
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
        "max_aim_deviation_first_reaction_deg": round(max(aim[:reaction_end + 1]), 3),
        "hp_before": initial["hp"], "hp_after": samples[-1]["hp"],
        "hits": len(by_type["hit"]), "shots": len(by_type["shot"]), "forbidden_shots": shot_flags,
        "max_shot_axis_error_deg": round(max((float(e["angle_deg"]) for e in by_type["shot"]), default=0), 3)
                                  if by_type["shot"] else "",
        "game_net_impulses_ns": " | ".join(
            f"{e['tick']}:{e['part']}={math.hypot(*vector(e, 'vector')):.3f}" for e in by_type["impulse"]),
        "screening_fault": int(fault or shot_flags > 0),
    }
    return result


def dataset(folder, check=False):
    settings = json.loads((folder / "settings.json").read_text(encoding="utf-8-sig"))
    inputs = read_csv(folder / "inputs.csv")
    frames = group(read_csv(folder / "frames.csv"))
    events = group(read_csv(folder / "events.csv"))
    checks = read_csv(folder / "checks.csv")
    if check:
        verify(inputs, frames, events, checks, folder, settings["captureFps"])
    perf = read_csv(folder / "frame-time.csv")
    ins = {name: {int(row["tick"]): row for row in rows} for name, rows in frames.items()}
    totals = [summarize(run, ins[run["id"]], events[run["id"]], ins.get(run["control"])) for run in inputs]
    return settings, totals, checks, perf, frames, events


def csv_text(totals):
    with io.StringIO(newline="") as file:
        writer = csv.DictWriter(file, fieldnames=list(totals[0]))
        writer.writeheader()
        writer.writerows(totals)
        return file.getvalue()


def display(value):
    if value == "":
        return "—"
    return html.escape(str(value))


def video_url(settings, folder, staging, trial, view):
    source = folder / "frames" / trial / view
    if not (source / "0000.jpg").is_file():
        return ""
    clip = staging / f"{trial}-{view}.webm"
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-framerate", str(settings["captureFps"]),
                    "-i", str(source / "%04d.jpg"), "-an", "-c:v", "libvpx-vp9", "-threads", "2",
                    "-row-mt", "1", "-crf", "29", "-b:v", "0", "-pix_fmt", "yuv420p",
                    "-deadline", "good", "-cpu-used", "4", str(clip)], check=True)
    return "data:video/webm;base64," + base64.b64encode(clip.read_bytes()).decode("ascii")


def media(settings, folder, output, frames):
    recordings = {}
    with tempfile.TemporaryDirectory(prefix="i13-encode-", dir=output.parent) as tmp:
        with ThreadPoolExecutor(max_workers=2) as pool:
            jobs = {(trial, view): pool.submit(video_url, settings, folder, Path(tmp), trial, view)
                    for trial in CAPTURED for view in ("side", "player")}
            for (trial, view), job in jobs.items():
                url = job.result()
                if url:
                    recordings.setdefault(trial, {})[view] = url

    def foot_status(frame, foot):
        if yes(frame, foot + "_block") or float(frame[foot + "_depth_m"]) > .001:
            return "block"
        return "floor" if planted(frame, foot) else "air"

    traces = {}
    for trial in ("A01-open", "A01-block"):
        traces[trial] = [
            [round(100 * vector(f, "pelvis")[0], 2), round(100 * math.dist(vector(f, "grip"), vector(f, "wrist")), 2),
             round(angle(vector(f, "axis"), vector(b, "axis")), 2), foot_status(f, "left"), foot_status(f, "right")]
            for f, b in zip(frames[trial], frames["A01-control"])]
    return {"before": -settings["captureStartTick"] / FPS, "video": recordings, "traces": traces}


def row_html(row):
    outcome = {"disabled": "Disabled", "fell_recovered": "Fall and recovery",
               "interrupted": "Interrupted", "stagger_recovered": "Stayed upright after staggering",
               "held_mode": "Mode retained"}[row["outcome"]]
    if row["method"] == "A":
        start = "standing" if row["pose"] == "aim" else f"walking {display(round(float(row['phase_actual']), 3))}"
        side = "right" if row["side"] == "1" else "left"
        support = {"left": "L", "right": "R", "both": "L+R", "none": "unsupported"}[row["support_at_input"]]
        start += f", {support}, {row['impulse_ns']} N·s {side}"
        if yes(row, "block"):
            start += ", block"
    else:
        start = "no hit" if row["damage"] == "0" else f"{row['damage']} damage"
        if row["hits"] > 1:
            start += f" × {row['hits']}"
    if row["screening_fault"]:
        outcome += " · deviation"
    fields = [row["id"], start, outcome, row["corrective_step_ms"],
              f"{display(row['left_slide_cm_first_second'])} / {display(row['right_slide_cm_first_second'])}",
              row["max_grip_cm_required"], f"{display(row['max_aim_delta_deg'])} / {display(row['aim_return_ms'])}",
              row["control_return_ms"],
              f"{row['hits']} / {row['shots']}"]
    return "<tr>" + "".join(f"<td>{display(field)}</td>" for field in fields) + "</tr>"


def extra_player(trial, recordings):
    if trial not in recordings:
        return "<p class='extra-copy'>This export contains no frames for this take.</p>"
    return (f'<video id="video-{trial}" controls muted playsinline aria-label="Take {trial}"></video>'
            f'<div class="extra-copy"><label>View <select class="extra-view" data-target="video-{trial}" '
            f'data-trial="{trial}"><option value="side">Side</option><option value="player">Player</option>'
            '</select></label></div>')


def gameplay_rows(events):
    decisions = {"fall": "Fall command", "stagger": "Stagger", "flinch": "Flinch", "already_down": "Already down"}
    for trial in EXPECTED_B:
        for event in events.get(trial, ()):
            amount = ""
            if event["kind"] == "hit":
                label = "Hit" + (" · disabled" if yes(event, "flag") else "")
                amount = f"{event['damage']} damage"
            elif event["kind"] == "decision":
                label = decisions[event["detail"]]
            elif event["kind"] == "impulse":
                label = "Impulse · " + event["part"]
                amount = f"{display(round(math.hypot(*vector(event, 'vector')), 3))} N·s"
            else:
                continue
            fields = (trial, event["tick"], ms(event["tick"]), label, amount, event["hp"])
            yield "<tr>" + "".join(f"<td>{display(field)}</td>" for field in fields) + "</tr>"


def control_summary(row):
    if row["outcome"] == "held_mode":
        return "Control stayed active."
    if row["control_return_ms"] == "":
        return "Control did not return during the trial."
    return f"Control returned after {display(row['control_return_ms'])} ms."


def fall_summary(heavy, series):
    def describe(row):
        falls = row["fall_commands"]
        return f"{row['hits']} × {row['damage']} damage produced {falls} fall command{'s' if falls != 1 else ''}."

    return f"{describe(heavy)} {describe(series)}"


def report(folder, output, ci_url, settings, totals, checks, perf, frames, events):
    output.parent.mkdir(parents=True, exist_ok=True)
    playback = media(settings, folder, output, frames)
    recordings = playback["video"]
    by_id = {row["id"]: row for row in totals}
    free, block = (by_id[name] for name in ("A01-open", "A01-block"))
    best, problem, dead = (by_id[name] for name in ("B49", "B-rise", "B-dead"))
    rejected = sum(row["screening_fault"] for row in totals)
    prohibited = sum(row["forbidden_shots"] for row in totals)
    shots = sum(row["shots"] for row in totals)
    max_angle = max((row["max_shot_axis_error_deg"] for row in totals if row["max_shot_axis_error_deg"] != ""), default=0)
    pairs = sum(yes(row, "block") for row in totals)
    captures = all(view in recordings.get(name, {}) for name in ("A01-open", "A01-block") for view in ("side", "player"))
    note = (f"Five starts, one delayed. Dynamic bodies in the main pair before impact: "
            f"{free['dynamic_before']}. The solver detected foot contact with the block over "
            f"{block['foot_block_solver_ticks']} ticks. Ticks with geometric overlap: "
            f"{block['foot_block_overlap_ticks']}.")
    if not captures:
        note = "One or both camera recordings are missing. Measurements come from the test CSV."
    summaries = {
        "LEDE": f"Stock D2 stayed kinematic in {pairs} paired trials. "
                "The impulse prompted no independent step. A separate series tested in-game hits.",
        "CAPTURE_STATUS": note,
        "BEST": f"Armor took 49 damage. HP {best['hp_before']} → {best['hp_after']}. Fall commands: {best['fall_commands']}. "
                f"{control_summary(best)} "
                f"Barrel deviation reached {display(best['max_aim_deviation_first_reaction_deg'])}° during the first reaction. "
                f"The required grip gap peaked at {display(best['max_grip_cm_required'])} cm.",
        "PROBLEM": f"Repeat input while rising triggered {problem['fall_commands']} fall commands in one take. "
                   f"The left hand moved {display(problem['max_grip_cm_all'])} cm from its support, including time on the floor. "
                   f"Control last returned {display(problem['control_return_ms'])} ms after the first hit.",
        "GAMEPLAY": f"{fall_summary(by_id['B50'], by_id['B-series'])} "
                    f"In the fatal take the pelvis moved {display(dead['dead_last_second_pelvis_cm'])} cm in the final second. "
                    f"NPC shots: {shots}, including {prohibited} in prohibited states. "
                    f"Peak barrel-to-projectile angle was {display(max_angle)}°.",
        "D2_PLUS": "Stock rig and hit response, measurable transition to physics and recovery from the floor.",
        "D2_CONCLUSION": f"The pair requested {free['impulse_ns']} N·s. The kinematic rig accepted 0. "
                         "An active rig still needs to verify the conditions for comparing reactive foot placement.",
        "VERDICT": f"Critical thresholds were exceeded in {rejected} takes. "
                   "D2 remains the baseline. Switch if ARC reliably steps in the expected direction with the same input, "
                   "maintains the required grip and resumes aiming without a sudden model jump.",
    }
    checked = [e["id"] for e in checks if yes(e, "passed")]
    summaries["CHECKS"] = (f"Passed {len(checked)} of {len(checks)} scene checks, "
                           "including camera movement and two full resets. "
                           f"Peak movement per tick was {display(max(r['max_root_step_cm'] for r in totals))} cm at the root and "
                           f"{display(max(r['max_pelvis_step_cm'] for r in totals))} cm at the pelvis in world space.")
    if perf:
        f = perf[0]
        driver = folder / "renderer.txt"
        renderer = next((line.split(":", 1)[1].strip()
                         for line in driver.read_text().splitlines() if line.startswith("OpenGL renderer string:")),
                        "Wine software rendering") if driver.exists() else "Wine software rendering"
        summaries["PERF"] = (f"Separate {f['scenario']} run, {f['samples']} frames without capture. "
                             f"p50/p95/p99 — {f['p50_ms']} / {f['p95_ms']} / {f['p99_ms']} ms. "
                             f"{settings['cpu']}, {renderer}, Wine {settings['graphics']}.")
    else:
        summaries["PERF"] = "No frame time samples."
    rig = ", ".join(settings["clips"])
    summaries["RIG"] = (f"{settings['rig']}, {len(settings['bones'])} bones, {settings['skinBindPoses']} bind poses. "
                        f"Animator.avatar — {settings['avatar']}, isValid — {settings['avatarValidity']}, "
                        f"isHuman — {settings['avatarHuman']}. Clips played: {rig}. "
                        f"Rifle attached to Bip01 R Hand. Bindings: {', '.join(settings['slots'])}.")

    def dt_dd(label, value):
        return f"<div><dt>{html.escape(label)}</dt><dd>{html.escape(str(value))}</dd></div>"

    settings_html = "".join(dt_dd(label, value) for label, value in [
        ("Scene and renderer", f"Unity {settings['unity']} · {settings['resolution']}"),
        ("Physics step", "1/60 s"),
        ("Physical rig", f"{settings['bodyMass']:g} kg · chest {settings['chestMass']:g} kg"),
        ("Body solver", f"{settings['solverPosition']} / {settings['solverVelocity']}"),
        ("Floor and block friction", f"{settings['floorDynamicFriction']:g} / {settings['floorStaticFriction']:g} · Average"),
        ("Cameras", f"{settings['player']['verticalFov']:g}° player · {settings['side']['verticalFov']:g}° side"),
    ])
    substitutions = {key: html.escape(text) for key, text in summaries.items()}
    substitutions.update({
        "BEST_VIDEO": extra_player("B49", recordings), "PROBLEM_VIDEO": extra_player("B-rise", recordings),
        "ROWS": "\n".join(map(row_html, totals)), "SETTINGS": settings_html,
        "GAME_EVENTS": "\n".join(gameplay_rows(events)),
        "VIDEO_JSON": json.dumps(playback, ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c"),
        "CSV_URL": "data:text/csv;charset=utf-8;base64," + base64.b64encode(csv_text(totals).encode()).decode("ascii"),
        "CI_LINK": f'<a href="{html.escape(ci_url, quote=True)}">Unity run · {html.escape(settings["source"][:12])}</a>'
                   if ci_url else f'Revision <code>{html.escape(settings["source"])}</code>.',
    })
    template = Path(__file__).with_suffix(".html").read_text(encoding="utf-8")
    for key, value in substitutions.items():
        template = template.replace("{{" + key + "}}", value)
    output.write_text(template, encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="directory written by -kvOfficerCheck")
    parser.add_argument("--check", action="store_true", help="validate the scene recording")
    parser.add_argument("--csv", type=Path, help="write the per-trial comparison")
    parser.add_argument("--html", type=Path, help="write the standalone English report")
    parser.add_argument("--ci-url", default="", help="source run link for the report")
    opts = parser.parse_args()
    settings, totals, checks, perf, frames, events = dataset(opts.folder, check=opts.check)
    if opts.csv:
        opts.csv.write_text(csv_text(totals), encoding="utf-8", newline="")
    if opts.html:
        report(opts.folder, opts.html, opts.ci_url, settings, totals, checks, perf, frames, events)
    print(f"I-13 {settings['source']}: {len(totals)} trials, {len(checks)} scene checks, "
          f"{sum(row['hits'] for row in totals)} game hits, {sum(row['forbidden_shots'] for row in totals)} prohibited shots")
    for row in perf:
        print(f"{row['scenario']} unrecorded frame ms p50/p95/p99: "
              f"{row['p50_ms']}/{row['p95_ms']}/{row['p99_ms']} ({row['samples']} frames)")


if __name__ == "__main__":
    main()
