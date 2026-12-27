"""Read-only verifier for Tavda pack.py format 2. Python 3.12, standard library."""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import re
import stat
import struct
import subprocess
import sys

# Anchor the reviewed input pair even when the operator supplies the wrong lock.
BASE = "1b298e6a95f1ab893800a23f08ecf8329a29c399"
PIN = "308c627be6149702612258d82ec5e3fb83acad2b"
INDEX = "dd15d57d1f8ddc0027a349c22b0fbb27bbbf8e02d8aed3763bd6497b584d30af"
ASSETS = "Assets/StreamingAssets/"
NOTICE = "docs/District18/TERRAIN_ATTRIBUTION.md"
LAND = {"grass_ground_diff_1k.jpg", "asphalt_02_diff_2k.jpg", "stony_dirt_path_diff_1k.jpg",
        "sandy_gravel_diff_1k.jpg", "rough_concrete_diff_1k.jpg"}
META = "format gameBase map unity urp coordinates variant attribution rights"
LIMIT = 16 * 1024 * 1024


def require(ok, message):
    if not ok:
        raise ValueError(message)


def encode(value):
    return (json.dumps(value, sort_keys=True, ensure_ascii=False, allow_nan=False,
                       separators=(",", ":")) + "\n").encode()


def unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, f"duplicate JSON key {key!r}")
        result[key] = value
    return result


def fields(item, names):
    require(isinstance(item, dict) and set(item) == set(names.split()), f"expected fields {names}")


def array(items):
    require(isinstance(items, list), "expected array")
    return items


def matches(text, pattern):
    require(isinstance(text, str) and re.fullmatch(pattern, text), f"invalid value {text!r}")


def count(value, limit=2**63 - 1, minimum=1):
    require(type(value) is int and minimum <= value <= limit, f"invalid integer {value!r}")


def vector(values, length):
    require(len(array(values)) == length and
            all(type(v) in (float, int) and math.isfinite(v) for v in values), "invalid vector")


def claim(table, key, value):
    require(key not in table, f"duplicate owner for {key!r}")
    table[key] = value


def consistency(*locks):
    """One blob has one digest and length, including across different paths or pins."""
    blobs, digests, sizes, packets = {}, {}, {}, {}
    for lock in locks:
        for path, source in lock.sources.items():
            oid, sha, size = source["blob"], source["sha256"], source["bytes"]
            require(blobs.setdefault(oid, sha) == sha and digests.setdefault(sha, oid) == oid
                    and sizes.setdefault(sha, size) == size, f"conflicting source hashes or size for {path}")
        for name, data in lock.payloads.items():
            require(sizes.setdefault(data["sha"], data["size"]) == data["size"],
                    f"conflicting payload size for {name}")
        for name, signature in lock.signatures():
            sha = lock.payloads[name]["sha"]
            require(packets.setdefault(sha, signature) == signature, f"stale geometry hash for {name}")


class Lock:
    def __init__(self, path):
        with path.open("rb") as handle:
            raw = handle.read(LIMIT + 1)
        require(len(raw) <= LIMIT, "oversized lock")
        doc = json.loads(raw.decode("utf-8"), object_pairs_hook=unique_pairs)
        fields(doc, META + " notice terrain floor textures cells lots sources anchors dates")
        self.index = encode(doc)
        self.sha = hashlib.sha256(self.index).hexdigest()
        self.meta = {k: doc[k] for k in META.split()}
        count(doc["format"], 2, 2)
        for key in ("map", "gameBase"):
            matches(doc[key], "[a-f0-9]{40}")
        for key in META.split()[3:]:
            require(isinstance(doc[key], str) and doc[key].strip(), f"missing {key}")
        fields(doc["anchors"], "entrance footway gate kirova school street")
        for feature in doc["anchors"].values():
            count(feature)
        fields(doc["dates"], "historicalSwaps interiors kirova schoolReference")
        require(all(isinstance(v, str) and v.strip() for v in doc["dates"].values()), "invalid date status")
        self.meta.update(anchors=doc["anchors"], dates=doc["dates"])
        self.pin = doc["map"]
        self.sources, self.payloads, self.cells, self.modules, self.lots = {}, {}, {}, {}, {}
        self.expected = {"ProjectSettings/ProjectVersion.txt", "Packages/manifest.json", NOTICE,
                         "docs/District16/materials.json", "docs/Q02/row-inputs.json", "docs/Q02/T06_SOURCE_CHECK.md",
                         ASSETS + "quarters/district.json", ASSETS + "Kirova/sites.json", ASSETS + "Kirova/row.bytes"}
        for item in array(doc["sources"]):
            fields(item, "path blob bytes sha256")
            matches(item["path"], r"[A-Za-z0-9_./-]+")
            matches(item["blob"], "[0-9a-f]{40}")
            matches(item["sha256"], "[0-9a-f]{64}")
            count(item["bytes"], 100_000_000)
            claim(self.sources, item["path"], item)
        self.payload(doc["floor"], "floor.kvt")
        self.payload(doc["terrain"], "district.kvt")
        self.payload(doc["notice"], "TERRAIN_ATTRIBUTION.md", NOTICE)
        for texture in array(doc["textures"]):
            fields(texture, "file sha size")
            name = texture["file"]
            matches(name, r"[A-Za-z0-9_]+\.(jpg|png)")
            if name in LAND:
                source = ASSETS + "textures/" + name
            else:
                matches(name, r"[A-Za-z0-9_]+_base\.png")
                source = ASSETS + "Kirova/" + name
            self.payload(texture, name, source)
        require(LAND <= self.payloads.keys(), "missing terrain textures")
        owners = {}
        for cell in array(doc["cells"]):
            fields(cell, "id bounds properties modules data preview studyOnly")
            cid, bounds = cell["id"], cell["bounds"]
            matches(cid, "Q[0-9]{2}")
            vector(bounds, 4)
            require(bounds[0] < bounds[2] and bounds[1] < bounds[3], f"invalid bounds for {cid}")
            require(type(cell["preview"]) is bool and type(cell["studyOnly"]) is bool, f"invalid preview for {cid}")
            for feature in array(cell["properties"]):
                count(feature)
                claim(owners, feature, cid)
            names = self.cell_modules(cid, array(cell["modules"]))
            claim(self.cells, cid, dict(bounds=bounds, properties=cell["properties"],
                                        preview=cell["preview"], studyOnly=cell["studyOnly"], modules=names))
            self.payload(cell["data"], cid + ".kvt")
        require({"Q01", "Q02"} <= self.cells.keys(), "missing school route")
        for lot in array(doc["lots"]):
            fields(lot, "feature yaw_y_deg label origin_world triangles data")
            feature = lot["feature"]
            count(feature)
            vector(lot["origin_world"], 3)
            vector([lot["yaw_y_deg"]], 1)
            count(lot["triangles"])
            require(isinstance(lot["label"], str), "invalid lot label")
            claim(self.lots, str(feature), {k: v for k, v in lot.items() if k != "data"})
            self.payload(lot["data"], f"K{feature}.kvt")
        require(set(map(int, self.lots)) == set(self.cells["Q02"]["properties"]), "Q02 lot coverage mismatch")
        mismatch = self.expected ^ self.sources.keys()
        require(not mismatch, f"unsafe, missing or unexpected source paths {sorted(mismatch)!r}")
        require(list(self.sources) == sorted(self.sources), "unsorted source list")
        for table in (self.sources, self.payloads):
            require(len(set(map(str.casefold, table))) == len(table), "case-insensitive path collision")
        consistency(self)
        if self.pin == PIN:
            require(doc["gameBase"] == BASE and self.sha == INDEX, "stale or altered HQ lock")

    def cell_modules(self, cid, records):
        prefix = cid.lower() + "_"
        self.expected.add(ASSETS + "quarters/" + prefix + "override.json")
        ground = prefix + "ground.bytes"
        names = []
        for record in records:
            fields(record, "cache origin_world triangles vertices")
            cache = record["cache"]
            matches(cache, prefix + r"[a-zA-Z0-9_]+\.bytes")
            require(cache not in ("q01_floor_1.bytes", "q01_floor_2.bytes"), "excluded floor")
            vector(record["origin_world"], 3)
            count(record["triangles"])
            count(record["vertices"], 1_000_000, 3)
            claim(self.modules, cache, dict(cell=cid, **record))
            names.append(cache)
            folder = "Kirova/" if cid == "Q02" and cache != ground else "quarters/"
            self.expected.add(ASSETS + folder + cache)
        require(ground in names, f"missing ground for {cid}")
        return names

    def payload(self, item, name, copy_from=None):
        fields(item, "file sha size")
        require(item["file"] == name, f"expected payload {name}")
        matches(item["sha"], "[a-f0-9]{64}")
        count(item["size"])
        claim(self.payloads, name, item)
        if copy_from:
            self.expected.add(copy_from)
            source = self.sources.get(copy_from)
            require(source and (item["sha"], item["size"]) == (source["sha256"], source["bytes"]),
                    f"missing or stale copy of {copy_from}")

    def signatures(self):
        """Equal KVT hashes imply equal embedded identities, counts and float32 transforms."""
        ground = []
        for cid, cell in self.cells.items():
            parts = []
            for name in cell["modules"]:
                record = self.modules[name]
                target = ground if name == cid.lower() + "_ground.bytes" else parts
                target.append((name, record["vertices"], record["triangles"],
                               struct.pack("<3f", *record["origin_world"])))
            yield cid + ".kvt", parts
        yield "district.kvt", ground
        for key, lot in self.lots.items():
            yield f"K{key}.kvt", (key, lot["triangles"], struct.pack("<4f", *lot["origin_world"], lot["yaw_y_deg"]))

    def report(self):
        return dict(map=self.pin, gameBase=self.meta["gameBase"], indexSha256=self.sha,
                    sources=len(self.sources), cells=len(self.cells), modules=len(self.modules),
                    lots=len(self.lots), properties=sum(len(c["properties"]) for c in self.cells.values()),
                    payloads=len(self.payloads), payloadBytes=sum(p["size"] for p in self.payloads.values()))



def check_object(path, directory=False):
    info = path.lstat()
    require(not getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
            and (stat.S_ISDIR(info.st_mode) if directory else stat.S_ISREG(info.st_mode)),
            f"unexpected object or link {path}")
    if not directory:
        require(info.st_nlink == 1, f"hard-linked payload {path}")
    return info


def verify_root(lock, root):
    root = root.absolute()
    require(".." not in root.parts, "use a runtime path without parent segments")
    for directory in [*reversed(root.parents), root]:
        check_object(directory, True)
    expected = set(lock.payloads) | {"index.json"}
    actual = {entry.name for entry in root.iterdir()}
    require(actual == expected, f"runtime file mismatch in {root}: {sorted(expected ^ actual)!r}")
    index = root / "index.json"
    require(check_object(index).st_size == len(lock.index) and index.read_bytes() == lock.index,
            f"stale or noncanonical index {index}")
    for name, data in lock.payloads.items():
        path = root / name
        require(check_object(path).st_size == data["size"], f"wrong size for {path}")
        with path.open("rb") as handle:
            require(hashlib.file_digest(handle, "sha256").hexdigest() == data["sha"], f"wrong SHA-256 for {path}")


def verify_sources(lock, repo):
    """Read only the declared commit paths. A sparse checkout needs local Git objects."""
    git = ["git", "--no-replace-objects", "--literal-pathspecs", "-C", str(repo)]
    env = dict(os.environ, GIT_OPTIONAL_LOCKS="0", GIT_NO_LAZY_FETCH="1", GIT_ALLOW_PROTOCOL="",
               GIT_TERMINAL_PROMPT="0")
    def read(*args):
        return subprocess.check_output(git + list(args), env=env)

    require(read("cat-file", "-t", lock.pin).strip() == b"commit", "Map pin is not a commit")
    tree = {}
    for entry in read("ls-tree", "-z", "--full-tree", lock.pin, "--", *lock.sources).split(b"\0"):
        if entry:
            header, path = entry.split(b"\t", 1)
            mode, kind, oid = header.split()
            require(mode in (b"100644", b"100755") and kind == b"blob", "expected regular Git blob")
            claim(tree, path.decode(), oid.decode())
    require(tree.keys() == lock.sources.keys(), "missing committed source")
    with subprocess.Popen(git + ["cat-file", "--batch"], env=env, stdin=subprocess.PIPE,
                          stdout=subprocess.PIPE) as batch:
        try:
            for path, record in lock.sources.items():
                oid, size = record["blob"], record["bytes"]
                require(tree[path] == oid, f"wrong blob for {path}")
                batch.stdin.write(oid.encode() + b"\n")
                batch.stdin.flush()
                require(batch.stdout.readline() == f"{oid} blob {size}\n".encode(),
                        f"unavailable or wrong size for {path}")
                digest = hashlib.sha256()
                remaining = size
                while remaining:
                    block = batch.stdout.read(min(remaining, 1024 * 1024))
                    require(block, f"truncated source {path}")
                    digest.update(block)
                    remaining -= len(block)
                require(batch.stdout.read(1) == b"\n" and digest.hexdigest() == record["sha256"],
                        f"wrong source SHA-256 for {path}")
        finally:
            batch.stdin.close()
            batch.stdout.close()
    require(batch.returncode == 0, "git cat-file failed")


def compare(old, new):
    consistency(old, new)
    require(old.pin != new.pin or old.sha == new.sha, "different locks for the same Map pin")
    changes = []
    def difference(section, key, before, after):
        if encode(before) != encode(after):
            changes.append(dict(section=section, key=key, before=before, after=after))

    for section in ("meta", "sources", "cells", "modules", "lots", "payloads"):
        a, b = getattr(old, section), getattr(new, section)
        for key in sorted(a.keys() | b.keys()):
            difference("metadata" if section == "meta" else section, key, a.get(key), b.get(key))
        if section in ("cells", "lots", "payloads") and a.keys() == b.keys():
            difference("order", section, list(a), list(b))
    return dict(before=old.report(), after=new.report(), changes=changes)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="action", required=True)
    check = commands.add_parser("check", help="validate one lock and optionally its exact runtime directory")
    check.add_argument("lock", type=Path)
    check.add_argument("root", type=Path, nargs="?")
    diff = commands.add_parser("diff", help="compare trusted locks in upgrade order")
    rollback = commands.add_parser("rollback", help="validate both directories and report current to previous changes")
    for command in (diff, rollback):
        command.add_argument("previous_lock", type=Path)
        if command is rollback:
            command.add_argument("previous_root", type=Path)
        command.add_argument("current_lock", type=Path)
        if command is rollback:
            command.add_argument("current_root", type=Path)
    for command in (check, diff, rollback):
        command.add_argument("--source", type=Path, help="also verify each Map commit and all source bytes offline")
    args = parser.parse_args()
    if args.action == "check":
        lock = Lock(args.lock)
        locks = [lock]
        if args.root:
            verify_root(lock, args.root)
        report = lock.report()
        runtime = bool(args.root)
    else:
        previous, current = Lock(args.previous_lock), Lock(args.current_lock)
        locks = [previous, current]
        runtime = args.action == "rollback"
        if runtime:
            require(previous.pin != current.pin, "no distinct rollback target")
            verify_root(previous, args.previous_root)
            verify_root(current, args.current_root)
            report = compare(current, previous)
            report.update(targetMap=previous.pin, targetIndexSha256=previous.sha)
        else:
            report = compare(previous, current)
    if args.source:
        for lock in locks:
            verify_sources(lock, args.source)
    report.update(action=args.action, runtimeVerified=runtime, sourceBytesVerified=bool(args.source))
    print(json.dumps(report, sort_keys=True, allow_nan=False))


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError, OverflowError, RecursionError, struct.error, subprocess.SubprocessError) as error:
        print(f"verification failed: {error}", file=sys.stderr)
        sys.exit(1)
