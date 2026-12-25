"""Build a single offline HTML from a Win64 StandingDuel capture or its CI artifact."""
import argparse
import base64
import csv
import html
import json
from collections import defaultdict
from pathlib import Path


def b64(path):
    return base64.b64encode(path.read_bytes()).decode("ascii")


def comparison(path):
    traces = {"A": {}, "B": {}}
    with path.open(encoding="utf-8-sig") as stream:
        for row in csv.DictReader(stream):
            tick = round(100 * float(row["t_s"]))
            traces[row["orientation"]][tick] = [round(100 * float(row[k]), 4) for k in
                ("open_loop_m", "live_m", "open_wrist_m", "active_wrist_m", "foot_drift_m")]
    for tick in range(30, 67):
        a, b = traces["A"][tick], traces["B"][tick]
        if max(abs(x - y) for x, y in zip(a, b)) > .01 or a[4] > .1:
            raise ValueError(f"Comparison differs with side or planted foot moved at {tick}")
        if tick < 50 and abs(a[0] - a[1]) > .001:
            raise ValueError(f"Paths diverge before contact at {tick}")
    return json.dumps([traces["A"][t] for t in range(30, 67)])


def make(root, out, revision):
    info = (root / "result.txt").read_text(encoding="utf-8-sig")
    events = defaultdict(list)
    log = root / "duel.csv"
    with log.open(encoding="utf-8-sig") as stream:
        for row in csv.DictReader(stream):
            if row["event"] != "Input":
                events[row["trial"]].append(row)
    data = {}
    with (root / "frames.csv").open(encoding="utf-8-sig") as stream:
        index = list(csv.DictReader(stream))
    if len(index) != 37 or len(events) != len(index) or "KV-DUEL PASS" not in info:
        raise ValueError("Incomplete duel run")
    for row in index:
        name = row["trial"]
        if not name.replace("-", "").isalnum() or name in data or name not in events:
            raise ValueError(name)
        resets = [e for e in events[name] if e["event"] == "Reset"]
        if len(resets) != 1 or not resets[0]["reason"].startswith("seed="):
            raise ValueError(f"{name}: missing or ambiguous initial state")
        path = root / "encoded" / (name + ".webm")
        data[name] = dict(video=b64(path), frames=int(row["count"]),
                          events=sorted(events[name], key=lambda e: float(e["time_s"])))
    template = Path(__file__).with_suffix(".html").read_text(encoding="utf8")
    text = template.replace("%%RESULT%%", html.escape(info.splitlines()[-1]))
    text = text.replace("%%ABDATA%%", comparison(root / "compare.csv"))
    text = text.replace("%%ABCSV%%", b64(root / "compare.csv"))
    text = text.replace("%%SOURCE%%", html.escape(revision)).replace("%%CSV%%", b64(log))
    payload = json.dumps(data, separators=(",", ":"), ensure_ascii=False).replace("<", "\\u003c")
    out.write_text(text.replace("%%DATA%%", payload), encoding="utf8")
    print(out, out.stat().st_size)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("revision")
    args = parser.parse_args()
    make(args.folder, args.out, args.revision)
