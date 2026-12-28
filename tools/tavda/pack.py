"""Export a read-only Map commit to an offline Kvartal district. Python 3.12 + NumPy."""
from __future__ import annotations

import argparse
import collections
import hashlib
import io
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import zipfile

import numpy as np


PIN = "308c627be6149702612258d82ec5e3fb83acad2b"
BASE = "1b298e6a95f1ab893800a23f08ecf8329a29c399"
VERSION = "6000.3.30f1"
URP = "17.3.0"
ASSETS = "Assets/StreamingAssets/"
LAND = ("grass_ground_diff_1k.jpg", "asphalt_02_diff_2k.jpg", "stony_dirt_path_diff_1k.jpg",
        "sandy_gravel_diff_1k.jpg", "rough_concrete_diff_1k.jpg")
OMIT = {"q01_floor_1.bytes", "q01_floor_2.bytes"}
NONSOLID = {"yard", "terrain_grass", "stadium_grass", "stadium_track_clay", "paving_asphalt", "sidewalk_grey",
            "gravel_road", "sand_road", "unpaved_estimate", "road_shoulder", "court_net", "road_worn", "glass_s1",
            "q07_canopy", "q07_leaves", "q07_reed", "q07_moss", "q08_leaf", "q08_hedge", "q08_olive"}
DECOR = {"q08_patches", "q08_garden", "q23_soil", "q23_trees", "q23_yard"}


def require(rule, reason):
    if not rule:
        raise ValueError(reason)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def encode(doc, pretty=False):
    return (json.dumps(doc, sort_keys=True, ensure_ascii=False, allow_nan=False,
                       indent=2 if pretty else None, separators=None if pretty else (",", ":")) + "\n").encode()


def label(text):
    raw = text.encode()
    require(0 < len(raw) < 512, "Bad label")
    return struct.pack("<H", len(raw)) + raw


class Source:
    """Read commit objects directly. Never read checked-out geometry or fetch another revision."""
    def __init__(self, path, pin):
        require(re.fullmatch("[a-f0-9]{40}", pin), "Provide a full Map commit")
        self.pin = pin
        args = ["git", "--no-replace-objects", "-C", str(path)]
        env = dict(os.environ, GIT_NO_LAZY_FETCH="1", GIT_OPTIONAL_LOCKS="0")
        data = subprocess.check_output(args + ["ls-tree", "-rz", pin], env=env)
        self.tree = {}
        for line in data.split(b"\0"):
            if not line:
                continue
            head, name = line.split(b"\t", 1)
            mode, kind, oid = head.split()
            if kind == b"blob" and mode in (b"100644", b"100755"):
                self.tree[name.decode()] = oid.decode()
        self.git = subprocess.Popen(args + ["cat-file", "--batch"], env=env, stdin=subprocess.PIPE,
                                    stdout=subprocess.PIPE)
        self.files = {}

    def read(self, name):
        require(name in self.tree, "Missing pinned file " + name)
        oid = self.tree[name]
        self.git.stdin.write(oid.encode() + b"\n")
        self.git.stdin.flush()
        head = self.git.stdout.readline().decode().split()
        require(len(head) == 3 and head[0] == oid and head[1] == "blob", "Unavailable object " + name)
        n = int(head[2])
        require(0 < n <= 100_000_000, "Source size outside release bounds")
        data = self.git.stdout.read(n)
        require(len(data) == n and self.git.stdout.read(1) == b"\n", "Truncated " + name)
        self.files[name] = {"path": name, "blob": oid, "bytes": n, "sha256": sha(data)}
        return data

    def close(self):
        self.git.stdin.close()
        self.git.stdout.close()
        require(self.git.wait() == 0, "git cat-file failed")


def solid(module, key):
    # Gameplay contact is independent of the survey renderer. Keep trunks and the shed.
    if module == "q23_yard" and key == "q23_shed":
        return True
    if key in {"q3_lime", "q3_leaf", "q3_gold", "q3_sage", "q04_deep", "q04_foliage",
               "q04_gold", "q6_gold", "q6_leaf"}:
        return False
    if module in ("q05_garden", "q05_sites") and key in (
            "q05_earth", "q05_herb", "q05_track", "q05_silver", "q05_leaves", "q05_tips"):
        return False
    if module.endswith("_ground") or module in DECOR or key in NONSOLID:
        return False
    if key.startswith("paint_q14_"):
        return key[10:] in ("Plinth", "Siding", "GateFrame", "Panel", "Paling", "Blue")
    return not key.startswith(("yard_", "print_", "bloom_", "foliage_", "bush_", "paint_", "trim_window"))


def frame(name, feature, origin, yaw, vertices, parts):
    require(len(origin) == 3 and np.isfinite([*origin, yaw]).all(), "Bad origin")
    count = len(vertices)
    require(3 <= count <= 2_000_000 and 0 < len(parts) <= 1024 and vertices.shape == (count, 8)
            and np.isfinite(vertices).all(), "Invalid geometry in " + name)
    result = [label(name), struct.pack("<q4fii", feature, *origin, yaw, count, len(parts)),
              np.ascontiguousarray(vertices, dtype="<f4")]
    for key, rgb, collision, indices in parts:
        require(3 <= len(indices) <= 6_000_000 and len(indices) % 3 == 0
                and indices.min() >= 0 and indices.max() < count, "Bad index in " + name)
        result.extend((label(key), struct.pack("<3B?i", *rgb, collision, len(indices)),
                       np.ascontiguousarray(indices, dtype="<i4")))
    return b"".join(result)


def quarter(data, item):
    name = item["cache"][:-6]
    key, version, count, groups = struct.unpack_from("<4siii", data)
    require((key, version) == (b"Q01M", 1) and 3 <= count <= 1_000_000 and 0 < groups <= 512,
            "Unknown Q01M header " + name)
    require(count == item["vertices"], "Vertex count drift " + name)
    v = np.frombuffer(data, "<f4", count * 6, 16).reshape(count, 6)
    origin = item["origin_world"]
    # Native caches are in Unity coordinates. Only OBJ needs a reflection.
    vertices = np.empty((count, 8), dtype="<f4")
    vertices[:, :6] = v
    pos = v[:, :3] + np.asarray(origin, dtype="<f4")
    dominant = np.argmax(np.abs(v[:, 3:6]), axis=1)
    vertices[:, 6] = np.where(dominant == 0, pos[:, 2], pos[:, 0])
    vertices[:, 7] = np.where(dominant == 1, pos[:, 2], pos[:, 1])
    offset = 16 + 24 * count
    parts = []
    for _ in range(groups):
        size = data[offset]
        offset += 1
        if size > 127:
            size = (size & 127) + 128 * data[offset]
            offset += 1
        require(0 < size < 512, "Unsupported material in " + name)
        key = data[offset:offset+size].decode()
        offset += size
        rgb = data[offset:offset+3]
        n, = struct.unpack_from("<i", data, offset + 3)
        require(3 <= n <= 3_000_000, "Bad Q01M group")
        offset += 7
        indices = np.frombuffer(data, "<i4", n, offset)
        offset += 4 * n
        parts.append((key, rgb, solid(name, key), indices))
    require(offset == len(data) and sum(len(p[3]) for p in parts) == 3 * item["triangles"],
            "Length or triangle mismatch in " + name)
    return frame(name, 0, origin, 0, vertices, parts)


def property_mesh(data, site, materials):
    feature = site["feature"]
    magic, groups = struct.unpack_from("<4si", data)
    require(magic == b"Q2P1" and 1 <= groups <= 10000, "Invalid Kirova property")
    offset, total, triangles = 8, 0, 0
    vertices = []
    merged = collections.defaultdict(list)
    for _ in range(groups):
        for _ in range(3):
            end = data.index(b"\0", offset)
            require(end - offset <= 256, "Invalid lot label")
            key = data[offset:end].decode()
            offset = end + 1
        require(re.fullmatch("[a-zA-Z0-9_]+", key), "Invalid surface")
        materials.add(key)
        collider, nv, ni = struct.unpack_from("<?ii", data, offset)
        require(3 <= nv <= 2_000_000 and 3 <= ni <= 6_000_000 and ni % 3 == 0, "Invalid Q2P1 sizes")
        offset += 9
        vertices.append(np.frombuffer(data, "<f4", nv*8, offset).reshape(nv, 8))
        offset += nv * 32
        indices = np.frombuffer(data, "<i4", ni, offset)
        require(indices.min() >= 0 and indices.max() < nv, "Lot index out of range")
        offset += ni * 4
        merged[(key, collider)].append(indices + total)
        total += nv
        triangles += ni // 3
    require(triangles == site["triangles"] and offset == len(data), "Property count mismatch")
    sections = [("lot_" + key, (255, 255, 255), physical, np.concatenate(ix))
                for (key, physical), ix in sorted(merged.items())]
    return frame("Kirova_" + str(feature), feature, site["origin_world"], site["yaw_y_deg"],
                 np.concatenate(vertices), sections)


def packet(items):
    return b"".join([struct.pack("<4si", b"KVT2", len(items)), *items])


def build(src, dest):
    def save(file, data):
        if dest:
            (dest / file).write_bytes(data)
        return {"file": file, "sha": sha(data), "size": len(data)}

    require(src.read("ProjectSettings/ProjectVersion.txt").splitlines()[0].decode().strip()
            == "m_EditorVersion: " + VERSION, "Unity migration needs review")
    require(json.loads(src.read("Packages/manifest.json"))["dependencies"]["com.unity.render-pipelines.universal"]
            == URP, "URP migration needs review")
    def read(path):
        return src.read(ASSETS + path)

    district = json.loads(read("quarters/district.json"))
    cells, ids, modules, properties = [], set(), set(), set()
    ground = []
    vertex = np.array(district["walk_vertices"], dtype="<f4")
    indices = np.array(district["walk_triangles"], dtype="<i4")
    require(vertex.ndim == 2 and vertex.shape[1] == 3 and 3 <= len(vertex) <= 65000
            and np.isfinite(vertex).all() and len(indices) % 3 == 0 and min(indices) >= 0
            and max(indices) < len(vertex), "Invalid welded walk surface")
    floor = save("floor.kvt", struct.pack("<4sii3f", b"KVF1", len(vertex), len(indices),
                 *district["origin_world"]) + vertex.tobytes() + indices.tobytes())
    textures = []
    sites = []
    for cid in district["cells"]:
        require(re.fullmatch("Q[0-9]{2}", cid) and cid not in ids, "Invalid cell " + cid)
        ids.add(cid)
        prefix = cid.lower() + "_"
        c = json.loads(read("quarters/" + prefix + "override.json"))
        require(c["quarter_id"] == cid and c["mesh_version"] == 1, "Unsupported cell " + cid)
        houses = c["house_ids"]
        require(len(set(houses)) == len(houses) and not properties.intersection(houses), "Duplicate property")
        properties.update(houses)
        b = c["bounds"]
        bounds = [b[k] for k in ("min_x", "min_z", "max_x", "max_z")]
        require(bounds[2] > bounds[0] and bounds[3] > bounds[1], "Invalid bounds")
        parts, records = [], []
        inputs = [("quarters/", item) for item in c["modules"]]
        if cid == "Q02":
            # Replace the entire proxy street and its colliders with the pinned row exactly once.
            row = json.loads(read("Kirova/sites.json"))
            inputs = [(folder, m) for folder, m in inputs if m["cache"] == "q02_ground.bytes"]
            inputs.extend(("Kirova/", item) for item in row["modules"])
            sites = row["sites"]
            require(len(sites) == len(houses) and set(houses) == {s["feature"] for s in sites}, "Lot coverage")
        for folder, item in inputs:
            file = item["cache"]
            if file in OMIT:
                continue
            require(re.fullmatch(prefix + "[a-zA-Z0-9_]+[.]bytes", file) and file not in modules,
                    "Unsafe or repeated module " + file)
            modules.add(file)
            part = quarter(read(folder + file), item)
            if file == prefix + "ground.bytes":
                ground.append(part)
                if cid == "Q01":
                    require(item["origin_world"] == district["origin_world"], "Floor registration")
            else:
                parts.append(part)
            records.append({k: item[k] for k in ("cache", "origin_world", "triangles", "vertices")})
        require(prefix + "ground.bytes" in modules, "Ground missing")
        cells.append({"id": cid, "bounds": bounds, "properties": houses, "modules": records,
                      "data": save(cid + ".kvt", packet(parts)),
                      "preview": bool(c.get("preview_only") or c.get("study_only")),
                      "studyOnly": bool(c.get("study_only"))})
    require({"Q01", "Q02"} <= ids, "School route absent")
    require(len(ground) == len(cells), "Ground coverage")
    terrain = save("district.kvt", packet(ground))
    materials = set()
    with zipfile.ZipFile(io.BytesIO(read("Kirova/row.bytes"))) as z:
        require(len(z.infolist()) == len(sites), "Wrong row count")
        lots = []
        for s in sites:
            entry = z.getinfo(str(s["feature"]))
            require(0 < entry.file_size <= 64_000_000, "Invalid lot size")
            data = save("K" + str(s["feature"]) + ".kvt", packet([property_mesh(z.read(entry), s, materials)]))
            lots.append({k:s[k] for k in ("feature", "yaw_y_deg", "label", "origin_world", "triangles")} |
                        {"data": data})
    row_inputs = json.loads(src.read("docs/Q02/row-inputs.json"))
    for key in sorted(materials):
        name = key + "_base.png"
        raw = read("Kirova/" + name)
        require(row_inputs["files"][name] == sha(raw) and
                "procedural" in row_inputs["materials"][key]["rights"].lower(), "Unreviewed lot material " + name)
        textures.append(save(name, raw))
    rights = json.loads(src.read("docs/District16/materials.json"))
    diffuse = {f["path"]:f["sha256"] for a in rights["assets"].values() for f in a["files"]}
    for name in LAND:
        raw = read("textures/" + name)
        require(rights["license"] == "CC0 1.0" and diffuse[ASSETS + "textures/" + name] == sha(raw),
                "Unreviewed land material " + name)
        textures.append(save(name, raw))
    notice = save("TERRAIN_ATTRIBUTION.md", src.read("docs/District18/TERRAIN_ATTRIBUTION.md"))
    source_note = src.read("docs/Q02/T06_SOURCE_CHECK.md").decode("utf-8-sig")
    credits = [line.strip() for line in source_note.splitlines()
               if line.startswith("Produced using Copernicus WorldDEM-30")]
    require(len(credits) == 1 and "Airbus Defence and Space" in credits[0],
            "Review WorldDEM-30 credit before exporting")
    manifest = {"format": 2, "gameBase": BASE, "map": src.pin, "unity": VERSION, "urp": URP,
                "coordinates": "Local Unity metres. X east, Y up, Z south. H=44+Y. Apply each origin once. Native winding.",
                "variant": "Q01 exterior, mixed-date Kirova Q2P1 row, base quarters elsewhere. No detached interiors or historical swaps.",
                "attribution": ("Map data © OpenStreetMap contributors, ODbL 1.0. "
                                "https://www.openstreetmap.org/copyright\n" + credits[0]),
                "rights": "Personal local game only. Original Q02 procedural textures, five Poly Haven CC0 diffuse textures and credited terrain. No external publication.",
                "anchors": {"school":291268462, "entrance":1754460608, "gate":2047562343,
                            "footway":163764145, "street":93323493, "kirova":245779802},
                "dates": {"schoolReference":"2024-09-20", "kirova":"Mixed references. No single capture date.",
                          "interiors":"Excluded", "historicalSwaps":"Excluded"},
                "notice": notice, "terrain": terrain, "floor": floor, "textures": textures, "cells": cells, "lots": lots,
                "sources": sorted(src.files.values(), key=lambda x:x["path"])}
    return manifest


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("source", type=Path)
    ap.add_argument("--output", type=Path, help="New, private sibling of the game executable")
    ap.add_argument("--candidate", help="Report a proposed commit without installing it")
    ap.add_argument("--proposal", type=Path, help="New review-only JSON file for a full candidate diff")
    ap.add_argument("--lock", type=Path, default=Path(__file__).with_name("release.json"))
    args = ap.parse_args()
    require(not (args.candidate and args.output), "Never install an unreviewed candidate")
    require(not args.proposal or args.candidate, "--proposal requires --candidate")
    require(not args.proposal or (args.proposal.suffix == ".json" and not args.proposal.exists()
            and args.proposal.name.lower() not in ("index.json", "release.json")), "Use a new review file")
    require(not args.output or not args.output.exists(), "Export to a fresh path. Keep the previous release.")
    if args.output:
        args.output.mkdir(parents=True)
    src = Source(args.source, args.candidate or PIN)
    try:
        manifest = build(src, args.output)
    finally:
        src.close()
    data = encode(manifest)
    stamp = sha(data)
    print(f"map={src.pin} cells={len(manifest['cells'])} sites={sum(len(c['properties']) for c in manifest['cells'])} "
          f"sources={len(src.files)} indexSha256={stamp}")
    if args.candidate:
        if args.proposal:
            with args.proposal.open("xb") as handle:
                handle.write(encode(manifest, True))
        previous = json.loads(args.lock.read_bytes()) if args.lock.exists() else {}
        old = {f["path"]:f["sha256"] for f in previous.get("sources", [])}
        new = {f["path"]:f["sha256"] for f in manifest["sources"]}
        print(encode({"prior": previous.get("map"), "candidate": src.pin,
                      "changed": sorted(k for k in old.keys() | new.keys() if old.get(k) != new.get(k))}).decode())
        sys.stdout.buffer.flush()
        return
    require(encode(json.loads(args.lock.read_bytes())) == data, "Pin mismatch. Review the diff before staging.")
    if args.output:
        # This is the commit marker. Incomplete exports have no valid index.
        with (args.output / "index.json").open("xb") as handle:
            handle.write(data)


if __name__ == "__main__":
    main()
