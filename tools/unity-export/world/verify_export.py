#!/usr/bin/env python3
"""Проверка выгрузки мира v2 без Godot и Unity (U-01).
Использование: python3 tools/unity-export/world/verify_export.py ПАПКА [КОРЕНЬ_РЕПО]
Проверяет: версию, размеры и sha256 частей (< 50 МиБ), границы мешей и индексов, ссылки на материалы,
границы инстансов, существование ассетов из `assets` в репозитории. Код возврата 0 — всё в порядке."""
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
    if stride != 48 or ifl != 20: err("неожиданный stride/instFloats")
    blobs = {}
    for kind in ("partsMesh", "partsInst"):
        for i, p in enumerate(doc[kind]):
            path = os.path.join(out, p["file"])
            data = open(path, "rb").read()
            if len(data) != p["bytes"]: err("%s: размер %d != %d" % (p["file"], len(data), p["bytes"]))
            if len(data) >= LIMIT: err("%s: больше 50 МиБ" % p["file"])
            if hashlib.sha256(data).hexdigest() != p["sha256"]: err("%s: sha256" % p["file"])
            blobs[(kind, i)] = data
    nmat = len(doc["materials"])
    tris = 0
    for m in doc["meshes"]:
        data = blobs[("partsMesh", m["part"])]
        if len(m["mats"]) != len(m["surfaces"]): err("mesh %d: mats/surfaces" % m["id"])
        for mid in m["mats"]:
            if int(mid) >= nmat: err("mesh %d: материал %s" % (m["id"], mid))
        for s in m["surfaces"]:
            v, n, off = s["vertices"], s["indices"], s["offset"]
            end = off + v * stride + n * 4
            if end > len(data): err("mesh %d: выход за часть" % m["id"]); continue
            if n % 3: err("mesh %d: индексов не кратно 3" % m["id"])
            ib = struct.unpack_from("<%dI" % n, data, off + v * stride)
            if n and max(ib) >= v: err("mesh %d: индекс >= вершин" % m["id"])
            tris += n // 3
    nmesh = len(doc["meshes"])
    for n in doc["nodes"]:
        if not 0 <= n["mesh"] < nmesh: err("node %s: mesh" % n["path"])
        for mid in n["mats"]:
            if mid >= nmat: err("node %s: mat" % n["path"])
        if n["kind"] == "multimesh":
            data = blobs[("partsInst", n["instPart"])]
            if n["instOffset"] + n["count"] * ifl * 4 > len(data): err("node %s: инстансы за частью" % n["path"])
    for a in doc["assets"]:
        rel = a["path"].replace("res://", "")
        if not os.path.exists(os.path.join(repo, rel)): err("нет ассета " + a["path"])
    for rel in doc["embedded"]:
        if not os.path.exists(os.path.join(out, rel)): err("нет встроенной " + rel)
    print("meshes=%d tris=%d materials=%d nodes=%d bodies=%d lights=%d markers=%d parts mesh/inst=%d/%d unsupported=%s" % (
        nmesh, tris, nmat, len(doc["nodes"]), len(doc["bodies"]), len(doc["lights"]), len(doc["markers"]),
        len(doc["partsMesh"]), len(doc["partsInst"]), doc["unsupported"]))
    for p in doc["partsMesh"] + doc["partsInst"]: print("  %s %.2f МиБ" % (p["file"], p["bytes"] / 1048576))
    if errors:
        print("ОШИБКИ:"); [print(" ", e) for e in errors]; sys.exit(1)
    print("OK")
main()
