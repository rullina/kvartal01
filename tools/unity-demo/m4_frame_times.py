"""Join per-frame Unity timings to the two verified M4 passes. All times are in ms."""

import math


BEFORE_MS, AFTER_MS = 250, 500
CONTACTS = ("light_contact", "strong_contact")
SEGMENTS = ("walk", "drive", *CONTACTS)
EXCLUDED = ("loading", "warmup", "paused", "transition", "reset")


def stats(samples):
    if not samples:
        return {"frames": 0, "total_ms": 0}
    times = sorted(s["ms"] for s in samples)

    def percentile(p):
        # Same interpolated rank as BenchRunner.Percentile.
        rank = p / 100 * (len(times) - 1)
        lo, hi = math.floor(rank), math.ceil(rank)
        return round(times[lo] + (times[hi] - times[lo]) * (rank - lo), 3)

    total = sum(times)
    return {"frames": len(times), "total_ms": round(total, 3),
            "p50_ms": percentile(50), "p95_ms": percentile(95), "p99_ms": percentile(99),
            "max_ms": percentile(100), "max_frame": max(samples, key=lambda s: s["ms"])["frame"],
            "avg_fps": round(1000 * len(times) / total, 2)}


def pass_report(number, scene, samples, rows, first_state, contacts):
    """Checkpoint ranges exclude their left boundary and include their right one."""
    marks = {r["checkpoint"]: r["route"]["frame"] for r in rows}
    starts = {}
    elapsed = 0.0
    for sample in samples:
        starts[sample["frame"]] = elapsed
        if not sample["paused"]:
            elapsed += sample["ms"]
    if first_state not in starts or first_state > marks["yard_spawn"] or marks["on_foot"] not in starts:
        raise ValueError(f"Missing frame coverage for pass {number}")

    windows = {}
    previous = marks["road"]
    for name, contact in zip(CONTACTS, contacts, strict=True):
        frame = contact["frame"]
        if (contact["scene"] != scene or not previous < frame <= marks[name]
                or frame not in starts or contact["target"] != "turnaround"):
            raise ValueError(f"Misplaced {name} in pass {number}")
        windows[name] = (starts[frame] - BEFORE_MS, starts[frame] + AFTER_MS)
        previous = marks[name]

    groups = {name: [] for name in (*SEGMENTS, *EXCLUDED)}
    for sample in samples:
        frame = sample["frame"]
        if sample["paused"]:
            group = "paused"
        elif frame <= first_state:
            group = "loading"
        elif frame <= marks["yard_spawn"]:
            group = "warmup"
        elif frame > marks["on_foot"]:
            group = "reset"
        elif frame <= marks["driver_door"] or frame > marks["car_exit"]:
            group = "walk"
        elif marks["camera"] < frame <= marks["stopped"]:
            start = starts[frame]
            hits = [name for name, (left, right) in windows.items()
                    if start < right and start + sample["ms"] > left]
            if len(hits) > 1:
                raise ValueError(f"Overlapping contact windows in pass {number}")
            group = hits[0] if hits else "drive"
        else:
            group = "transition"
        groups[group].append(sample)

    for name in SEGMENTS:
        if not groups[name]:
            raise ValueError(f"Empty {name} segment in pass {number}")
    segments = {name: stats(groups[name]) for name in SEGMENTS}
    for name, contact in zip(CONTACTS, contacts, strict=True):
        if not any(s["frame"] == contact["frame"] for s in groups[name]):
            raise ValueError(f"Missing active frame for {name} in pass {number}")
        segments[name]["contact_frame"] = contact["frame"]
    return {"pass": number, "scene": scene, "segments": segments,
            "excluded": {name: stats(groups[name]) for name in EXCLUDED}}


def build_report(capture, checkpoints, trace, environment, host_os):
    """Use only the first two scenes. The third confirms the last reset and starts W-03."""
    if (capture["run"] != trace.run_id or trace.starts != 3 or trace.resets != 2
            or capture["endScene"] != trace.scenes[2]):
        raise ValueError("Wrong launch or incomplete M4 resets")
    settings = {key: capture[key] for key in (
        "unity", "os", "cpu", "gpu", "api", "pipeline", "quality",
        "width", "height", "vSync", "targetFrameRate", "msaa")}
    if (not all(settings[k] for k in ("unity", "os", "cpu", "gpu", "api", "pipeline", "quality"))
            or settings["width"] <= 0 or settings["height"] <= 0):
        raise ValueError("Incomplete player configuration")

    samples = capture["frames"]
    if (not samples or len(samples) != capture["endFrame"] - capture["firstFrame"]
            or capture["endFrame"] > trace.first_frames[capture["endScene"]]):
        raise ValueError("Incomplete M4 frame capture")
    by_scene = {scene: [] for scene in trace.scenes[:2]}
    for expected, sample in enumerate(samples, capture["firstFrame"]):
        scene = sample["scene"]
        if sample["run"] != trace.run_id or scene not in by_scene:
            raise ValueError(f"Foreign launch or scene at frame {expected}")
        if (sample["frame"] != expected or type(sample["ms"]) not in (int, float)
                or not math.isfinite(sample["ms"]) or sample["ms"] <= 0
                or not isinstance(sample["paused"], bool)):
            raise ValueError(f"Missing or invalid frame {expected}")
        if scene == trace.scenes[0] and by_scene[trace.scenes[1]]:
            raise ValueError("Reordered scenes in M4 frame capture")
        by_scene[scene].append(sample)

    passed = [r for r in checkpoints if r.get("status") == "passed"]
    hits = [r["contact"] for r in passed if r["checkpoint"] in CONTACTS]
    if len(hits) != 4 or hits != trace.contacts:
        raise ValueError("Contact checkpoints differ from the current player log")
    previous = -1
    for row in passed:
        state = row["route"]
        index = row["pass"] - 1 + (row["checkpoint"] == "reset")
        if (state["run"] != trace.run_id or state["scene"] != trace.scenes[index]
                or state["frame"] <= previous or state["frame"] < trace.first_frames[state["scene"]]):
            raise ValueError(f"Stale M4 checkpoint {row['checkpoint']}")
        previous = state["frame"]

    passes = []
    for number, scene in enumerate(trace.scenes[:2], 1):
        rows = [r for r in passed if r["pass"] == number]
        contacts = [r["contact"] for r in rows if r["checkpoint"] in CONTACTS]
        passes.append(pass_report(number, scene, by_scene[scene], rows, trace.first_frames[scene], contacts))
    return {"source_sha": trace.source_sha, "run": trace.run_id, "environment": environment,
            "host_os": host_os, "player": settings, "startup_ms": round(capture["startupMs"], 3),
            "before_ms": BEFORE_MS, "after_ms": AFTER_MS,
            "passes": passes}
