#!/usr/bin/env python3
"""E2: inventory two E1 native runs. Never assigns a gameplay or visual verdict."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import stat
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET


def sha256(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def inventory(tape, arsa, opened):
    """The complete E1 verify MUST have succeeded on these same private files."""
    tape_xml = ET.parse(tape).getroot()
    if tape_xml.tag != "tape" or tape_xml.get("schema") != "democompare.input/1":
        raise ValueError("Unsupported tape version")
    digest = sha256(tape)
    cmds = tape_xml.findall("command")
    keys = [(int(x.attrib["tick"]), x.attrib["commandId"]) for x in cmds]
    if not keys or len(keys) != len(set(keys)):
        raise ValueError("Empty or ambiguous command list")
    runs, series = {}, {}
    for expected, path in (("arsa", arsa), ("open", opened)):
        doc = ET.parse(path).getroot()
        if (doc.tag, doc.get("schema"), doc.get("backendClass"),
            doc.get("backend"), doc.get("inputSha256")) != (
            "run", "democompare.run/1", "native", expected, digest
        ):
            raise ValueError(f"Expected a native {expected} run on the exact same E1 tape")
        meta = {k: doc.attrib[k] for k in ("backendVersion", "runId")}
        observations = doc.findall("observation")
        by_key = {(int(x.attrib["tick"]), x.attrib["commandId"]): x for x in observations}
        if len(by_key) != len(observations) or set(by_key) != set(keys):
            raise ValueError(f"{expected}: missing, duplicate, or foreign observation")
        runs[expected] = {**meta, "fileSha256": sha256(path),
                          "statusCounts": dict(Counter(x.attrib["status"] for x in observations))}
        series[expected] = by_key
    if runs["arsa"]["runId"] == runs["open"]["runId"]:
        raise ValueError("Independent runs must have distinct run IDs")
    rows = []
    for cmd, key in zip(cmds, keys):
        row = {"tick": int(key[0]), "commandId": key[1], "kind": cmd.attrib["kind"]}
        for backend in runs:
            x = series[backend][key]
            row[backend] = {"status": x.attrib["status"], "reasonCode": x.get("reasonCode", ""),
                            "eventId": x.get("eventId") or None,
                            "hasNativeResponse": bool((x.findtext("response") or "").strip()),
                            "hasSnapshot": bool((x.findtext("snapshot") or "").strip())}
        rows.append(row)
    return {"schema": "democompare.e2-inventory/1", "inputSha256": digest,
            "profile": tape_xml.attrib["profile"], "seed": tape_xml.attrib["seed"],
            "tickHz": tape_xml.attrib["tickHz"], "commandSchema": tape_xml.attrib["commandSchema"],
            "firstCommandTick": keys[0][0], "firstCommandCamera": cmds[0].find("camera").attrib, "runs": runs, "rows": rows,
            "verdict": "NOT_ASSESSED"}


def snapshot(src, dest, limit):
    # The same E1 v1 limits apply *before* making a local copy.
    info = src.stat()
    if not stat.S_ISREG(info.st_mode) or not 0 < info.st_size <= limit:
        raise ValueError(f"Invalid E1 file or size: {src.name}")
    with src.open("rb") as stream:
        data = stream.read(limit + 1)
    if len(data) != info.st_size or len(data) > limit:
        raise ValueError(f"File changed during snapshot: {src.name}")
    dest.write_bytes(data)


def report(paths, project):
    # Snapshot once; check and parse the same bytes even if recording continues.
    with tempfile.TemporaryDirectory(prefix="e2-pair-") as tmp:
        copies = []
        for src, stem in zip(paths, ("tape", "arsa", "open")):
            dest = Path(tmp) / (stem + ".xml")
            snapshot(src, dest, 32 * 1024 * 1024)
            snapshot(Path(str(src) + ".sha256"), Path(str(dest) + ".sha256"), 66)
            copies.append(dest)
        # Do not parse an arbitrary file with E2 before the E1 reader checks its
        # format, limits, checksums, refusal semantics and association to the tape.
        proc = subprocess.run(["dotnet", "run", "--project", str(project), "--",
                               "verify", *map(str, copies)], stdout=sys.stderr)
        if proc.returncode:
            raise ValueError(f"E1 verify failed ({proc.returncode}); no inventory")
        return inventory(*copies)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("tape", "arsa_run", "open_run"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--replay-project", type=Path,
                        default=Path(__file__).resolve().parents[1] / "replay")
    args = parser.parse_args(argv)
    try:
        result = report((args.tape, args.arsa_run, args.open_run), args.replay_project)
    except (ValueError, OSError, KeyError, ET.ParseError) as exc:
        print(f"E2: {exc}", file=sys.stderr)
        return 2
    print(json.dumps(result, ensure_ascii=True, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
