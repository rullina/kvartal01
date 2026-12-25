#!/usr/bin/env python3
"""Validate a v2 world export without Godot or Unity (U-01).
Run python3 tools/unity-export/world/verify_export.py DIRECTORY [REPO_ROOT]
Check version, part sizes (< 50 MiB) and SHA-256 hashes, mesh and index bounds, material references,
instance bounds and the presence of files listed in `assets` in the repository. Exit 0 on success."""
import hashlib, json, os, struct, sys

LIMIT = 50 * 1024 * 1024
def main():
    out = sys.argv[1]
    repo = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), "..", "..", "..")
    doc = json.load(open(os.path.join(out, "world.json"), encoding="utf-8"))
    errors = []
    def err(m):
        if len(errors) < 30: errors.append(m)
    if doc.get("version") != 2: err("version != 2")
    stride, ifl = doc["vertexStride"], doc["instFloats"]
    if stride != 48 or ifl != 20: err("unexpected stride/instFloats")
    blobs = {}
    for kind in ("partsMesh", "partsInst"):
        for i, p in enumerate(doc[kind]):
            path = os.path.join(out, p["file"])
            data = open(path, "rb").read()
            if len(data) != p["bytes"]: err("%s: size %d != %d" % (p["file"], len(data), p["bytes"]))
            if len(data) >= LIMIT: err("%s: exceeds 50 MiB" % p["file"])
            if hashlib.sha256(data).hexdigest() != p["sha256"]: err("%s: sha256" % p["file"])
            blobs[(kind, i)] = data
    nmat = len(doc["materials"])
    tris = 0
    for m in doc["meshes"]:
        data = blobs[("partsMesh", m["part"])]
        if len(m["mats"]) != len(m["surfaces"]): err("mesh %d: mats/surfaces" % m["id"])
        for mid in m["mats"]:
            if int(mid) >= nmat: err("mesh %d: material %s" % (m["id"], mid))
        for s in m["surfaces"]:
            v, n, off = s["vertices"], s["indices"], s["offset"]
            end = off + v * stride + n * 4
            if end > len(data): err("mesh %d: outside part" % m["id"]); continue
            if n % 3: err("mesh %d: index count not divisible by 3" % m["id"])
            ib = struct.unpack_from("<%dI" % n, data, off + v * stride)
            if n and max(ib) >= v: err("mesh %d: index >= vertex count" % m["id"])
            tris += n // 3
    nmesh = len(doc["meshes"])
    for n in doc["nodes"]:
        if not 0 <= n["mesh"] < nmesh: err("node %s: mesh" % n["path"])
        for mid in n["mats"]:
            if mid >= nmat: err("node %s: mat" % n["path"])
        if n["kind"] == "multimesh":
            data = blobs[("partsInst", n["instPart"])]
            if n["instOffset"] + n["count"] * ifl * 4 > len(data): err("node %s: instances outside part" % n["path"])
    for a in doc["assets"]:
        rel = a["path"].replace("res://", "")
        if not os.path.exists(os.path.join(repo, rel)): err("missing asset " + a["path"])
    for rel in doc["embedded"]:
        if not os.path.exists(os.path.join(out, rel)): err("missing embedded file " + rel)
    print("meshes=%d tris=%d materials=%d nodes=%d bodies=%d lights=%d markers=%d parts mesh/inst=%d/%d unsupported=%s" % (
        nmesh, tris, nmat, len(doc["nodes"]), len(doc["bodies"]), len(doc["lights"]), len(doc["markers"]),
        len(doc["partsMesh"]), len(doc["partsInst"]), doc["unsupported"]))
    for p in doc["partsMesh"] + doc["partsInst"]: print("  %s %.2f MiB" % (p["file"], p["bytes"] / 1048576))
    if errors:
        print("ERRORS:"); [print(" ", e) for e in errors]; sys.exit(1)
    print("OK")
main()
