#!/usr/bin/env python3
"""Compare Godot and Unity frames in one report (U-03).

  python3 tools/unity-parity/compare.py --godot DIR --unity DIR --out DIR [--points points.json]
         [--max-diff 40] [--max-luma 15] [--title "Title"]

Each input DIR contains <id>.png (1024x576) and metrics.json. tools/shots.sh captures Godot frames and
Kvartal.Parity captures Unity frames (tools/unity-parity/README.md). --out receives <id>_pair.jpg (Godot | Unity | difference),
comment.md (PR comment table) and report.json (metrics). Requires ImageMagick (convert, compare, identify).

I propose these thresholds for review on the first real frame pair. The owner decides.
  --max-diff  Maximum percentage of pixels differing by more than 10%. Exceeding it flags a mismatch.
  --max-luma  Maximum absolute change in mean luminance as a percentage of the Godot frame’s mean luminance.
Expect some differences between engines. The metrics flag large discrepancies such as incorrect lighting
or camera angles. A person reviews the images and makes the final judgment."""
import argparse
import json
import os
import subprocess
import sys

MARK = "<!-- kvartal-parity -->"


def load(d):
    p = os.path.join(d, "metrics.json")
    if not os.path.isfile(p):
        return {}, {}
    with open(p, encoding="utf-8") as f:
        doc = json.load(f)
    return {r["id"]: r for r in doc.get("points", [])}, doc


def run(cmd):
    return subprocess.run(cmd, capture_output=True, text=True)


def size_of(path):
    r = run(["identify", "-format", "%w %h", path])
    w, h = r.stdout.split()
    return int(w), int(h)


def luma(path):
    """Mean frame luminance from 0 to 1."""
    r = run(["convert", path, "-colorspace", "Gray", "-format", "%[fx:mean]", "info:"])
    return float(r.stdout.strip())


def diff_percent(a, b, fuzz="10%"):
    """Percentage of pixels that differ by more than fuzz."""
    r = run(["compare", "-metric", "AE", "-fuzz", fuzz, a, b, "null:"])
    try:
        n = float(r.stderr.strip().split()[0])
    except (ValueError, IndexError):
        return 100.0
    w, h = size_of(a)
    return 100.0 * n / (w * h)


def pair_image(a, b, dst):
    """Combine Godot | Unity | difference into one JPEG with each panel 512 px wide."""
    tmp = dst + ".diff.png"
    run(["compare", "-fuzz", "10%", "-highlight-color", "red", "-lowlight-color", "gray20", a, b, tmp])
    run(["convert", a, "-resize", "512x", b, "-resize", "512x", tmp, "-resize", "512x", "+append",
         "-quality", "82", "-strip", dst])
    if os.path.exists(tmp):
        os.remove(tmp)


def metric_cell(g, u, key, fmt="{:.0f}"):
    if g is None or u is None or g.get(key) is None or u.get(key) is None:
        return "—"
    a, b = g[key], u[key]
    s = "%s → %s" % (fmt.format(a), fmt.format(b))
    if a:
        s += " (%+.0f%%)" % (100.0 * (b - a) / a)
    return s


def load_cell(g, u):
    """Combine draw calls, triangles and milliseconds in one cell. Omit missing metrics."""
    parts = []
    for label, key, fmt in (("draws", "draws", "{:.0f}"), ("tris", "prims", "{:.0f}"), ("ms", "ms", "{:.1f}")):
        c = metric_cell(g, u, key, fmt)
        if c != "—":
            parts.append("%s %s" % (label, c))
    return "<br>".join(parts) or "—"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--godot", required=True)
    ap.add_argument("--unity", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--points", default=os.path.join(os.path.dirname(__file__), "points.json"))
    ap.add_argument("--max-diff", type=float, default=40.0)
    ap.add_argument("--max-luma", type=float, default=15.0)
    ap.add_argument("--title", default="Godot ↔ Unity screenshot parity")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)

    gm, gdoc = load(a.godot)
    um, udoc = load(a.unity)
    with open(a.points, encoding="utf-8") as f:
        order = [p["id"] for p in json.load(f)["points"]]
    ids = [i for i in order if os.path.isfile(os.path.join(a.godot, i + ".png")) or os.path.isfile(os.path.join(a.unity, i + ".png"))]

    # Keep status stable for existing readers. Share the English label with Markdown.
    rows, report = [], []
    for i in ids:
        gp, up = os.path.join(a.godot, i + ".png"), os.path.join(a.unity, i + ".png")
        item = {"id": i}
        if not (os.path.isfile(gp) and os.path.isfile(up)):
            item["status"] = "нет пары (%s)" % ("нет Unity-кадра" if os.path.isfile(gp) else "нет Godot-кадра")
            missing = "Unity" if os.path.isfile(gp) else "Godot"
            item["status_en"] = "Missing %s frame" % missing
            report.append(item)
            rows.append("| `%s` | — | — | — | — | %s |" % (i, item["status_en"]))
            continue
        gs, us = size_of(gp), size_of(up)
        if gs != us:
            item["status"] = "размеры разные: %s и %s" % (gs, us)
            item["status_en"] = "Size mismatch (%s vs %s)" % (gs, us)
            report.append(item)
            rows.append("| `%s` | — | — | — | — | %s |" % (i, item["status_en"]))
            continue
        d = diff_percent(gp, up)
        lg, lu = luma(gp), luma(up)
        dl = 100.0 * (lu - lg) / lg if lg > 1e-6 else (0.0 if lu <= 1e-6 else 100.0)
        pair_image(gp, up, os.path.join(a.out, i + "_pair.jpg"))
        ok = d <= a.max_diff and abs(dl) <= a.max_luma
        status = "в пороге" if ok else "расходится"
        item.update({"diff_pct": round(d, 2), "luma_godot": round(lg, 4), "luma_unity": round(lu, 4),
                     "luma_delta_pct": round(dl, 1), "status": status,
                     "status_en": "Within limits" if ok else "Outside limits"})
        report.append(item)
        g, u = gm.get(i), um.get(i)
        rows.append("| `%s` | ![](%s_pair.jpg) | %.1f %% | %.3f → %.3f (%+.0f %%) | %s | %s |" % (
            i, i, d, lg, lu, dl,
            load_cell(g, u), item["status_en"]))
    bad = [r for r in report if r.get("status") not in ("в пороге",)]
    lines = [MARK, "## " + a.title, ""]
    lines.append("Left to right — Godot, Unity, difference. Red marks pixels differing by more than 10 %%. Proposed limits (unapproved) are ≤ %.0f %% changed pixels and ±%.0f %% luminance." % (a.max_diff, a.max_luma))
    lines.append("Godot %s, Unity %s. With no GPU or an unknown GPU, use ms and FPS only for rough comparison. They cannot establish Windows or RTX 3060 performance." % (
        gdoc.get("godot", "—") if gdoc else "—", udoc.get("unity", "—") if udoc else "—"))
    lines += ["", "| Point | Frames | Changed | Luminance (Godot → Unity) | Load (Godot → Unity) | Result |", "|---|---|---|---|---|---|"]
    lines += rows
    lines += ["", "Of %d points, %d exceed limits or lack a matching frame." % (len(report), len(bad))]
    with open(os.path.join(a.out, "comment.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(a.out, "report.json"), "w", encoding="utf-8") as f:
        json.dump(report, f, ensure_ascii=False, indent=1)
    print("compare: %d points, outside limits or unmatched: %d → %s" % (len(report), len(bad), a.out))
    return 0


if __name__ == "__main__":
    sys.exit(main())
