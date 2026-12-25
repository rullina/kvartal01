"""Build the private offline I-13 viewer from one Win64 Runs directory."""

import argparse
import base64
import csv
import io
import json
import math
import re
from collections import defaultdict
from pathlib import Path
from tempfile import NamedTemporaryFile


CASES = {
    "clean": ("Поединок", "Чистый прямой"),
    "step": ("Поединок", "Шаг назад"),
    "guard": ("Поединок", "Блок"),
    "counter": ("Поединок", "Блок и ответ"),
    "free": ("Поединок", "Свободный обмен"),
    "torso": ("ПМ", "Корпус"),
    "arm": ("ПМ", "Рука"),
    "leg": ("ПМ", "Нога"),
    "series": ("ПМ", "Серия выстрелов"),
    "miss": ("ПМ", "Промах"),
    "wall": ("ПМ", "Преграда"),
    "direct80": ("Нива", "Прямой наезд · 80 км/ч"),
    "edge80": ("Нива", "Косой наезд · 80 км/ч"),
    "direct30": ("Нива", "Прямой наезд · 30 км/ч"),
    "pass": ("Нива", "Проезд рядом"),
}
FEATURED = ("clean", "counter", "free", "series", "miss", "direct80", "edge80", "direct30", "pass")
ENGINES = {"ARSA": "A", "Open Delirium++": "B"}
ANGLES = ("side", "oblique")
VARIANTS = ("baseline", "split", "moving")
CSV_NAMES = ("pairs", "exchange", "cars", "segments")


def read_csv(path):
    if not path.is_file():
        return "", []
    with path.open(encoding="utf-8", newline="") as stream:
        raw = stream.read()
    rows = list(csv.DictReader(io.StringIO(raw.removeprefix("\ufeff"), newline="")))
    if any(None in row or None in row.values() for row in rows):
        raise ValueError(f"{path}: неверное количество столбцов")
    return raw, rows


def check_log(path, raw):
    if not raw or not path.is_file():
        return None
    pattern = re.compile(r"(?:^|\s)I13 ((?:ARSA|Open Delirium\+\+),.*)$")
    with path.open(encoding="utf-8-sig", errors="replace") as stream:
        matches = (pattern.search(line.rstrip("\r\n")) for line in stream)
        logged = list(csv.reader(match[1] for match in matches if match))
    expected = list(csv.reader(io.StringIO(raw)))[1:]
    if logged != expected:
        raise ValueError(f"{path}: строки I13 ({len(logged)}) расходятся с CSV ({len(expected)})")
    return len(logged)


def frame_image(file):
    if not file.is_file():
        return None
    data = file.read_bytes()
    if not data.startswith(b"\xff\xd8\xff") or not data.endswith(b"\xff\xd9"):
        return None
    return "data:image/jpeg;base64," + base64.b64encode(data).decode("ascii")


def lane_data(runs, source, row, revision):
    case, pair, seed = row["case"], int(row["pair"]), int(row["seed"])
    engine = ENGINES[row["engine"]]
    action, contact = int(row["action"]), int(row["contact"])
    rate = float(row["step"])
    if not math.isfinite(rate) or rate <= 0 or min(action, contact) < -1:
        raise ValueError(f"{case}/{pair}/{engine}: неверный шаг или событие")

    folder = runs / "film" / source / case / f"p{pair}-s{seed}" / engine
    _, samples = read_csv(folder / "capture.csv")
    end = None
    frames = {}
    revision_verified = bool(samples)
    for sample in samples:
        seen_revision = sample["revision"]
        if seen_revision and seen_revision.lower() != revision:
            raise ValueError(f"{folder}: ревизия кадров {seen_revision} вместо {revision}")
        revision_verified = revision_verified and bool(seen_revision)
        frame = int(sample["frame"])
        step = int(sample["step"])
        if frame <= 0 or step != frame - 1 or step in frames or sample["last"] not in ("0", "1"):
            raise ValueError(f"{folder}: неверный манифест на кадре {frame}")
        if sample["last"] == "1":
            if end is not None:
                raise ValueError(f"{folder}: несколько конечных кадров")
            end = step
        frames[step] = {}
        for angle in ANGLES:
            name = sample[angle]
            if not name:
                continue
            if name != f"{angle}-{frame:04d}.jpg":
                raise ValueError(f"{folder}: имя {name} не соответствует кадру")
            image = frame_image(folder / name)
            if image is not None:
                frames[step][angle] = image

    expected_end = None
    if source == "exchange":
        expected_end = 239
    elif CASES[case][0] != "Нива":
        expected_end = 269
    elif contact >= 0:
        expected_end = contact + 239
    if end is not None and (end != max(frames) or (expected_end is not None and end != expected_end)):
        raise ValueError(f"{folder}: конечный кадр расходится со сценарием")
    limit = end if end is not None else expected_end
    limit = 1499 if limit is None else limit
    if max(frames, default=-1) > limit or max(action, contact) > limit:
        raise ValueError(f"{folder}: событие или кадр за концом сцены")

    expected = set(range(4, limit + 1, 5))
    if source == "pairs":
        expected.update(step for step in (0, action, contact, limit) if step >= 0)
    expected.update(frames)

    return {
        "data": row, "action": action, "contact": contact, "rate": rate,
        "end": limit, "exactEnd": end is not None or expected_end is not None,
        "revisionVerified": revision_verified, "endRecorded": end is not None,
        "frames": frames, "scheduled": sorted(expected),
        "counts": {angle: sum(angle in images for images in frames.values()) for angle in ANGLES},
    }


def pairs_data(runs, sources, revision):
    groups = {}
    for source in ("pairs", "exchange"):
        for row in sources[source][1]:
            case, seed, pair = row["case"], int(row["seed"]), int(row["pair"])
            if case not in CASES or (case == "free") != (source == "exchange") or seed < 0 or pair < 1:
                raise ValueError(f"{source}: неверный дубль {case}/{pair}/{seed}")
            scene, title = CASES[case]
            key = (case, pair, seed)
            group = groups.setdefault(key, {
                "case": case, "pair": pair, "seed": seed, "scene": scene, "title": title,
                "input": "Лента свободного обмена" if source == "exchange" else "Общий сценарный ввод",
                "lanes": {},
            })
            engine = ENGINES[row["engine"]]
            if engine in group["lanes"]:
                raise ValueError(f"{key}: повтор дорожки {engine}")
            lane = lane_data(runs, source, row, revision)
            if any(abs(other["rate"] - lane["rate"]) > 1e-9 for other in group["lanes"].values()):
                raise ValueError(f"{key}: шаги A и B различаются")
            group["lanes"][engine] = lane
    ordered = {case: i for i, case in enumerate(CASES)}
    featured = {case: i for i, case in enumerate(FEATURED)}
    return sorted(groups.values(), key=lambda g: (
        g["pair"] != 1, featured.get(g["case"], len(FEATURED)), ordered[g["case"]], g["pair"], g["seed"]))


def study_data(sources):
    samples = defaultdict(list)
    cars = sources["cars"][1]
    keys = {(row["case"], row["engine"], row["variant"]) for row in cars}
    if len(keys) != len(cars):
        raise ValueError("cars.csv: повтор автомобильного опыта")
    for row in sources["segments"][1]:
        if row["hip_changed"] not in ("True", "False"):
            raise ValueError("segments.csv: неверный флаг hip_changed")
        key = row["case"], row["engine"], row["variant"]
        if key not in keys:
            raise ValueError(f"segments.csv: нет соответствующего опыта {key}")
        if row["engine"] == "ARSA" or row["sub"] == row["steps"]:
            samples[key].append(row)

    results = defaultdict(list)
    for row in cars:
        case, engine, variant = row["case"], row["engine"], row["variant"]
        if case not in CASES or CASES[case][0] != "Нива" or variant not in VARIANTS:
            raise ValueError(f"cars.csv: неизвестный опыт {case}/{variant}")
        rows = samples[case, engine, variant]
        study = {k: row[k] for k in ("engine", "variant", "seed", "depth_m", "contact", "slot", "native")}

        # Independent maxima. Positions in early LEAD substeps were carried over.
        for field in ("display_m", "raw_m"):
            peak = max(rows, key=lambda s: float(s[field]), default=None)
            study[field] = None if peak is None else {key: peak[key] for key in
                (field, "frame", "sub", "slot", "part", "box")}
        results[case].append(study)
    return dict(results)


def assert_complete(pairs, csvs, logs):
    counts = {name: len(rows) for name, (_, rows) in csvs.items()}
    for name, expected in (("pairs", 84), ("exchange", 2), ("cars", 24)):
        if counts[name] != expected or logs[name] != expected:
            raise ValueError(f"{name}: нужны {expected} строк и совпадающий журнал")
    if not counts["segments"]:
        raise ValueError("segments.csv: нет проб")
    for case in FEATURED:
        group = next((g for g in pairs if g["case"] == case and g["pair"] == 1 and g["seed"] == 1301), None)
        if group is None or set(group["lanes"]) != {"A", "B"}:
            raise ValueError(f"{case}: нет обеих дорожек seed 1301")
        for engine, lane in group["lanes"].items():
            counts = lane["counts"]
            planned = len(lane["scheduled"])
            if not lane["revisionVerified"] or not lane["endRecorded"] or any(n != planned for n in counts.values()):
                raise ValueError(f"{case}/{engine}: ревизия, конец или снимки не подтверждены ({counts}, план {planned})")


def build(runs, output, revision, source, require_complete=False):
    revision = revision.lower()
    if not re.fullmatch(r"[a-f0-9]{40}", revision):
        raise ValueError("Укажите полный SHA коммита сборки (40 символов)")
    csvs = {name: read_csv(runs / (name + ".csv")) for name in CSV_NAMES}
    logs = {name: check_log(runs / (name + ".log"), csvs[name][0])
            for name in ("pairs", "exchange", "cars")}
    pairs = pairs_data(runs, csvs, revision)
    if not pairs:
        raise ValueError("Нужен хотя бы один непустой pairs.csv или exchange.csv")
    study = study_data(csvs)
    if require_complete:
        assert_complete(pairs, csvs, logs)
    payload = {
        "revision": revision, "source": source, "pairs": pairs, "study": study, "logs": logs,
        "csvs": {name: raw for name, (raw, _) in csvs.items() if raw},
    }
    # Prevent the embedded JSON from closing its script element.
    encoded = json.dumps(payload, ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c")
    template = Path(__file__).with_name("viewer.html").read_text(encoding="utf-8")
    with NamedTemporaryFile(mode="w", encoding="utf-8", dir=output.parent, delete=False) as staging:
        staged_path = Path(staging.name)
        try:
            staging.write(template.replace("<!-- REPORT_DATA -->", encoded, 1))
            staging.close()
            staged_path.replace(output)
        finally:
            staged_path.unlink(missing_ok=True)
    return pairs, logs


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--revision", required=True, help="Full commit SHA of the exact player build")
    parser.add_argument("--source", default="Отдельный прогон Win64", help="Visible provenance note")
    parser.add_argument("--require-complete", action="store_true", help="Require logs and all planned frames")
    args = parser.parse_args()
    try:
        pairs, logs = build(args.runs, args.output, args.revision, args.source, args.require_complete)
    except (OSError, ValueError, KeyError) as error:
        parser.exit(1, f"Отчёт: {error}\n")
    print(f"{args.output} • дублей {len(pairs)} • строки, сверенные с логами: {logs}")


if __name__ == "__main__":
    main()
