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

START = re.compile(r"^KV-PLAYABLE START mode=(?:normal|smoke) scene=CourtyardNiva sha=(\S+)\s*$")
SHA = re.compile(r"[a-fA-F0-9]{40}")


def verify(lines, expected_fallback, expected_sha=None):
    if expected_sha is not None and not SHA.fullmatch(expected_sha):
        raise ValueError("expected revision must contain 40 hexadecimal characters")
    records = []
    starts = []
    for line in lines:
        if expected_sha is not None:
            start = START.fullmatch(line)
            if start:
                starts.append(start.group(1))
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
    if expected_sha is not None:
        if len(starts) != 1 or starts[0].lower() != expected_sha.lower():
            raise ValueError("expected one CourtyardNiva START with the specified revision in the same log")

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
    prefixed_full = "KV-AUDIO " + full
    prefixed_part = "KV-AUDIO " + part
    prefixed_none = "KV-AUDIO 05E_WIN64_PLAYER loaded=[] fallback=[" + ",".join(sorted(CLIPS)) + "]\n"
    revision = "1" * 40
    start_line = f"KV-PLAYABLE START mode=smoke scene=CourtyardNiva sha={revision}\n"
    valid = (
        (["unrelated Player output\n", full], (), None, CLIPS, set()),
        ([part], (missing,), None, CLIPS - {missing}, {missing}),
        ([prefixed_full], (), None, CLIPS, set()),
        ([prefixed_part], (missing,), None, CLIPS - {missing}, {missing}),
        ([prefixed_none], CLIPS, None, set(), CLIPS),
        ([prefixed_full, start_line], (), revision, CLIPS, set()),
    )
    for lines, expected, sha, expected_loaded, expected_missing in valid:
        assert verify(lines, expected, sha) == (expected_loaded, expected_missing)

    invalid = (
        ([], (), None),
        ([full, full], (), None),
        ([prefixed_full, prefixed_full], (), None),
        ([full, prefixed_full], (), None),
        ([full.replace("pads.wav", "pads.wav,pads.wav")], (), None),
        ([full.replace("fallback=[]", "fallback=[pads.wav]")], (), None),
        ([full.replace("pads.wav", "unexpected.wav")], (), None),
        ([full.replace("pads.wav,", "")], (), None),
        ([part], (), None),
        (["05E_WIN64_PLAYER loaded=[broken\n"], (), None),
        ([prefixed_full], (), revision),
        ([prefixed_full, start_line], (), "2" * 40),
        ([prefixed_full, start_line, start_line], (), revision),
        ([prefixed_full, start_line], (), "local"),
    )
    for lines, expected, sha in invalid:
        try:
            verify(lines, expected, sha)
        except ValueError:
            continue
        raise AssertionError("invalid fixture accepted: " + repr(lines))
    print(f"PASS {len(invalid) + len(valid)} log checker fixtures (synthetic log text, no Player run).")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("log", nargs="?", type=Path, help="fresh Player.log captured from one Win64 process")
    cli.add_argument("--expect-fallback", action="append", choices=sorted(CLIPS), default=[])
    cli.add_argument("--expect-sha", help="exact 40-character revision from the CourtyardNiva START line")
    cli.add_argument("--self-test", action="store_true")
    opts = cli.parse_args()
    if opts.self_test:
        self_test()
        return
    if opts.log is None:
        cli.error("provide a fresh Player log or --self-test")
    try:
        with opts.log.open(encoding="utf-8-sig", errors="replace") as stream:
            loaded, fallback = verify(stream, opts.expect_fallback, opts.expect_sha)
    except (OSError, ValueError) as error:
        cli.exit(1, f"FAIL: {error}\n")
    print("PASS 05E Win64 profile: loaded=[" + ", ".join(sorted(loaded)) +
          "] fallback=[" + ", ".join(sorted(fallback)) + "]; audibility not checked.")


if __name__ == "__main__":
    main()
