#!/usr/bin/env python3
"""Verify the neutral 05-E profile marker in one freshly captured Win64 Player log.

This checks the loader's reported AudioClips, not playback or audibility.
"""
import argparse
import re
from pathlib import Path

CLIPS = frozenset((
    "idle.wav", "asphalt.wav", "gravel.wav", "pads.wav", "step_grass0.wav", "step_gravel0.wav",
))
MARKER = re.compile(r"(?:^|\s)05E_WIN64_PLAYER loaded=\[([^\[\]]*)\] fallback=\[([^\[\]]*)\]\s*$")


def verify(lines, expected_fallback):
    records = []
    for line in lines:
        if "05E_WIN64_PLAYER" not in line:
            continue
        match = MARKER.search(line)
        if not match:
            raise ValueError("malformed 05E_WIN64_PLAYER marker")
        records.append(match.groups())
        if len(records) > 1:
            raise ValueError("more than one marker; use a new log for one Player process")
    if not records:
        raise ValueError("no 05E_WIN64_PLAYER marker; loading not established")

    def names(field):
        if not field.strip():
            return set()
        items = [v.strip() for v in field.split(",")]
        if len(items) != len(set(items)):
            raise ValueError("duplicate filename in marker")
        return set(items)

    loaded, fallback = map(names, records[0])
    if loaded & fallback or loaded | fallback != CLIPS:
        raise ValueError("loaded and fallback must partition the six expected filenames")
    if fallback != set(expected_fallback):
        raise ValueError("unexpected fallback: " + (", ".join(sorted(fallback)) or "none"))
    return loaded, fallback


def self_test():
    full = "05E_WIN64_PLAYER loaded=[" + ",".join(sorted(CLIPS)) + "] fallback=[]\n"
    missing = "pads.wav"
    part = (
        "05E_WIN64_PLAYER loaded=[" + ",".join(sorted(CLIPS - {missing}))
        + "] fallback=[pads.wav]\n"
    )
    assert verify(["unrelated Player output\n", full], ()) == (CLIPS, set())
    assert verify([part], (missing,)) == (CLIPS - {missing}, {missing})
    invalid = (
        ([], ()),
        ([full, full], ()),
        ([full.replace("pads.wav", "pads.wav,pads.wav")], ()),
        ([full.replace("fallback=[]", "fallback=[pads.wav]")], ()),
        ([full.replace("pads.wav", "unexpected.wav")], ()),
        ([full.replace("pads.wav,", "")], ()),
        ([part], ()),
        (["05E_WIN64_PLAYER loaded=[broken\n"], ()),
    )
    for lines, expected in invalid:
        try:
            verify(lines, expected)
        except ValueError:
            continue
        raise AssertionError("invalid fixture accepted: " + repr(lines))
    print(f"PASS {len(invalid) + 2} log checker fixtures (synthetic log text, no Player run).")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("log", nargs="?", type=Path, help="fresh Player.log captured from one Win64 process")
    cli.add_argument("--expect-fallback", action="append", choices=sorted(CLIPS), default=[])
    cli.add_argument("--self-test", action="store_true")
    opts = cli.parse_args()
    if opts.self_test:
        self_test()
        return
    if opts.log is None:
        cli.error("provide a fresh Player log or --self-test")
    try:
        with opts.log.open(encoding="utf-8-sig", errors="replace") as stream:
            loaded, fallback = verify(stream, opts.expect_fallback)
    except (OSError, ValueError) as error:
        cli.exit(1, f"FAIL: {error}\n")
    print("PASS 05E Win64 profile: loaded=[" + ", ".join(sorted(loaded)) +
          "] fallback=[" + ", ".join(sorted(fallback)) + "]; audibility not checked.")


if __name__ == "__main__":
    main()
