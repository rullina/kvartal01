"""Compare I-13 duel traces from two separate Win64 Runs directories."""

import argparse
import csv
import re
from pathlib import Path

CASES = {"clean": ("head", 1, 12), "step": ("none", 0, 0),
         "guard": ("arm", 1, 0), "counter": ("arm", 2, 12)}
ENGINES = ("Standalone", "LEAD")
SEEDS = range(1301, 1304)


def load_runs(path, cases, seeds):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = [row for row in csv.DictReader(stream) if row["case"] in cases]
    keys = [(row["case"], row["mode"], int(row["seed"])) for row in rows]
    expected = {(case, engine, seed) for case in cases for engine in ENGINES for seed in seeds}
    if len(keys) != len(expected) or set(keys) != expected:
        raise ValueError(f"{path}: missing or duplicate case, engine and seed combinations")
    return dict(zip(keys, rows))


def events(row, label):
    return [(int(frame), payload) for frame, payload in
            re.findall(rf"\b{label}@(\d+)(?:=([^ ]+))?", row["trace"])]


def verify(row):
    swings = events(row, "swing")
    hits = events(row, "hit")
    blocks = events(row, "block")
    attacks = events(row, "attack")
    replies = sorted(events(row, "reply") + events(row, "parry"))

    def require(condition, message):
        if not condition:
            raise ValueError(f"{row['mode']} {row['case']} {row['seed']}: {message}")

    def match_starts(contacts, starts, ticks):
        matched = []
        for step, _ in contacts:
            eligible = [(start, payload) for start, payload in starts if 1 <= step - start <= ticks]
            require(len(eligible) == 1, f"contact at {step} has no unique attack start")
            matched.append(eligible[0])
        require(len(set(matched)) == len(contacts), "multiple contacts for one attack")
        return matched

    require([int(serial) for _, serial in swings] == list(range(1, len(swings) + 1)),
            "invalid player attack serials")
    require(all(re.fullmatch(r"16#\d+", part) for _, part in attacks), "invalid NPC hand mapping")
    require(int(row["action"]) == (swings[0][0] if swings else -1), "wrong first player attack")
    require(int(row["answer"]) == (attacks[0][0] if attacks else -1), "wrong first NPC attack")
    require(len(hits) == int(row["hits"]), "wrong player contact count")
    require(len(replies) == int(row["received"]), "wrong NPC contact count")
    matched = match_starts(hits, swings, 10)
    match_starts(replies, attacks, 12)
    require(len(set(blocks)) == len(blocks), "duplicate block")
    blocked_hits = [(frame, serial) for (frame, _), (_, serial) in zip(hits, matched)]
    require(all(block in blocked_hits for block in blocks), "block has no matching player hit")
    require((row["guard"] == "True") == bool(blocks), "wrong guard flag")
    require(int(row["damage"]) == 12 * (len(hits) - len(blocks)), "wrong player score")

    if row["case"] in CASES:
        outcome = (row["zone"], len(hits), int(row["damage"]))
        require(outcome == CASES[row["case"]], "unexpected paired outcome")
        if row["case"] in ("guard", "counter"):
            require(blocks == [blocked_hits[0]], "first contact must be the only block")
    if hits:
        frame, part = hits[0]
        require((str(frame), part) == (row["contact"], row["slot"] + "#" + row["native"]),
                "first hit disagrees with summary")
    else:
        require((row["contact"], row["slot"], row["native"]) == ("-1", "-1", "-1"),
                "miss has a recorded contact")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    args = parser.parse_args()

    print("case | engine | seed | hits/points before → after | trace before → after")
    for filename, cases, seeds in (("pairs.csv", CASES, SEEDS), ("exchange.csv", ("free",), [1301])):
        before = load_runs(args.before / filename, cases, seeds)
        after = load_runs(args.after / filename, cases, seeds)
        for key, row in after.items():
            verify(row)
            base = before[key]
            print(*key, f"{base['hits']}/{base['damage']} → {row['hits']}/{row['damage']}",
                  f"{base['trace'].strip() or '—'} → {row['trace'].strip() or '—'}", sep=" | ")


if __name__ == "__main__":
    main()
