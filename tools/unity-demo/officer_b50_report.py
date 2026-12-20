"""Export the -kvB50 -kvB50Full recordings as an offline comparison."""
import argparse
import base64
import json
import subprocess
import tempfile
from pathlib import Path

from officer_b50 import CASES, START, check, measure, read_csv

PAIRS = (("d2-open", "active-open"), ("d2-block", "active-block"),
         ("active-open", "active-block"), ("active-block", "active-offset"))


def encode(folder, pair, view, clip):
    cmd = ["ffmpeg", "-nostdin", "-loglevel", "error", "-y"]
    for case in pair:
        trial = "B50" if case.endswith("open") else "B50-block"
        directory = folder / case / "frames" / trial / view
        cmd.extend(["-framerate", "60", "-i", str(directory / "%04d.jpg")])
    # One video clock for both halves, also when seeking a single tick.
    subprocess.run([*cmd, "-filter_complex", "[0:v][1:v]hstack=inputs=2,format=yuv420p",
                    "-an", "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-g", "30",
                    "-threads", "3", "-movflags", "+faststart", str(clip)], check=True)


def trace(path):
    frames = read_csv(path / "frames.csv")
    events = read_csv(path / "events.csv")
    contacts = [e for e in events if e["kind"] == "contact" and e["detail"] == "block"]
    samples = []
    for previous, f in zip([frames[0]] + frames, frames):
        r = measure(previous, f)
        samples.append([r["mode"], round(r["pitch_deg"], 2), round(r["delta_pitch_deg"], 2),
                        round(r["left_grip_error_cm"], 2), round(r["right_grip_error_cm"], 2),
                        round(r["pelvis_height_m"] * 100, 1),
                        round(r["left_before_ik_cm"], 2) if r["left_before_ik_cm"] is not None else None])
    rise = next(i for i, frame in enumerate(frames) if frame["mode"] == "rising")
    depth = max(float(f[side + "_depth_m"]) for f in frames[rise:] for side in ("left", "right"))
    return dict(samples=samples, depthMm=depth * 1000, contact=int(contacts[0]["tick"]) if contacts else None,
                part=contacts[0]["part"] if contacts else "",
                shots=[int(e["tick"]) for e in events if e["kind"] == "shot"])


def export(folder, output):
    check(folder)
    settings = json.loads((folder / CASES[0] / "settings.json").read_text(encoding="utf-8-sig"))
    if not settings.get("fullB50") or not settings["captureFps"]:
        raise ValueError("The report needs -kvB50 -kvB50Full with video")
    data = dict(start=START, pairs=PAIRS, source=settings["source"], resolution=settings["resolution"],
                unity=settings["unity"], takes={key: trace(folder / key) for key in CASES},
                summary=(folder / "summary.csv").read_text(encoding="utf-8-sig"))
    template = Path(__file__).with_suffix(".html").read_text(encoding="utf-8")
    before, after = template.replace("__DATA__", json.dumps(data, ensure_ascii=False,
                                                           allow_nan=False).replace("<", "\\u003c")).split("__MOVIES__")
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp, output.open("w", encoding="utf-8") as html:
        html.write(before)
        for i, pair in enumerate(PAIRS):
            for view in ("side", "player"):
                clip = Path(tmp) / "pair.mp4"
                encode(folder, pair, view, clip)
                html.write(f'<script type="application/octet-stream" id="clip-{i}-{view}">')
                html.write(base64.b64encode(clip.read_bytes()).decode("ascii"))
                html.write("</script>\n")
        html.write(after)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    export(args.folder, args.output)
