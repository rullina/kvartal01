#!/usr/bin/env python3
"""Extract a small sample from a real v2 world export for .NET importer tests (U-01b).
Run python3 tools/unity-export/world/slice_fixture.py EXPORT OUTPUT_DIR
The sample passes verify_export.py as a valid v2 export. It keeps real meshes, materials, nodes, bodies for every
shape kind present, all light types, markers and labels. It caps each MultiMesh at 40 instances.
Deterministic selection in export order makes the sample reproducible."""
import hashlib, json, os, shutil, struct, sys

def sha(b): return hashlib.sha256(b).hexdigest()

def main():
    src, out = sys.argv[1], sys.argv[2]
    doc = json.load(open(os.path.join(src, "world.json"), encoding="utf-8"))
    mesh_blob = open(os.path.join(src, doc["partsMesh"][0]["file"]), "rb").read()
    inst_blob = open(os.path.join(src, doc["partsInst"][0]["file"]), "rb").read()
    if len(doc["partsMesh"]) != 1 or len(doc["partsInst"]) != 1:
        sys.exit("expected a single-part export")
    meshes, nodes = doc["meshes"], doc["nodes"]

    # Take the first 3 ordinary nodes, the mesh with the most surfaces and 3 MultiMesh nodes including colour and custom data.
    pick = []
    def verts(i): return sum(s["vertices"] for s in meshes[i]["surfaces"])
    plain = [n for n in nodes if n["kind"] == "mesh" and verts(n["mesh"]) <= 3000]
    pick += plain[:3]
    multi_pool = [n for n in nodes if n["kind"] == "mesh" and verts(n["mesh"]) <= 20000]
    multi_surf = max(multi_pool, key=lambda n: (len(meshes[n["mesh"]]["surfaces"]), -verts(n["mesh"])))
    if multi_surf not in pick: pick.append(multi_surf)
    mms = [n for n in nodes if n["kind"] == "multimesh"]
    mms = [n for n in mms if verts(n["mesh"]) <= 3000]
    for pred in (lambda n: n["count"] > 40, lambda n: n["useColor"], lambda n: n["useCustom"]):
        for n in mms:
            if pred(n) and n not in pick:
                pick.append(n); break
    # Keep one body per combination of body type and shape kinds.
    def body_cost(b):
        return sum(verts(s["mesh"]) for s in b["shapes"] if s["type"] == "trimesh") + sum(len(s.get("points", [])) for s in b["shapes"])
    bodies, seen = [], {}
    for b in doc["bodies"]:
        key = (b["type"], tuple(sorted({s["type"] for s in b["shapes"]})))
        if key not in seen or body_cost(b) < body_cost(seen[key]) and body_cost(b) > 0:
            seen[key] = b
    bodies = [seen[k] for k in seen]
    lights, seen = [], set()
    for l in doc["lights"]:
        if l["type"] not in seen:
            seen.add(l["type"]); lights.append(l)
    markers = [m for m in doc["markers"] if m["scope"] == "district"][:4] + [m for m in doc["markers"] if m["scope"] == "school"][:2]
    labels = doc["labels"][:2]

    # Collect meshes referenced by nodes and body trimeshes.
    need_mesh = []
    def want(i):
        if i not in need_mesh: need_mesh.append(i)
    for n in pick: want(n["mesh"])
    for b in bodies:
        for s in b["shapes"]:
            if s["type"] == "trimesh": want(s["mesh"])
    mesh_map = {old: new for new, old in enumerate(need_mesh)}
    # Keep mesh and node materials plus the first shader, transparent and embedded-texture examples.
    need_mat = []
    def wantm(i):
        if i >= 0 and i not in need_mat: need_mat.append(i)
    for old in need_mesh:
        for m in meshes[old]["mats"]: wantm(m)
    for n in pick:
        for m in n["mats"]: wantm(m)
    for pred in (lambda m: m["type"] == "shader", lambda m: m.get("transparency", 0) != 0,
                 lambda m: "embedded:" in json.dumps(m), lambda m: "gradient:" in json.dumps(m), lambda m: m.get("emissionOn")):
        for m in doc["materials"]:
            if pred(m): wantm(m["id"]); break
    mat_map = {old: new for new, old in enumerate(need_mat)}
    def mm(i): return mat_map.get(i, -1) if i >= 0 else -1

    new_mesh_blob = bytearray(); new_meshes = []
    for old in need_mesh:
        m = meshes[old]; surfaces = []
        for s in m["surfaces"]:
            n = s["vertices"] * doc["vertexStride"] + s["indices"] * 4
            surfaces.append({"vertices": s["vertices"], "indices": s["indices"], "offset": len(new_mesh_blob)})
            new_mesh_blob += mesh_blob[s["offset"]:s["offset"] + n]
        new_meshes.append({"id": mesh_map[old], "part": 0, "surfaces": surfaces, "mats": [mm(x) for x in m["mats"]], "aabb": m["aabb"]})

    new_inst = bytearray(); new_nodes = []
    for n in pick:
        r = dict(n); r["mesh"] = mesh_map[n["mesh"]]; r["mats"] = [mm(x) for x in n["mats"]]
        if n["kind"] == "multimesh":
            cnt = min(n["count"], 40)
            r["count"] = cnt; r["instPart"] = 0; r["instOffset"] = len(new_inst)
            new_inst += inst_blob[n["instOffset"]:n["instOffset"] + cnt * doc["instFloats"] * 4]
        new_nodes.append(r)
    new_bodies = []
    for b in bodies:
        r = json.loads(json.dumps(b))
        for s in r["shapes"]:
            if s["type"] == "trimesh": s["mesh"] = mesh_map[s["mesh"]]
        new_bodies.append(r)
    new_mats = []
    for old in need_mat:
        r = json.loads(json.dumps(doc["materials"][old])); r["id"] = mat_map[old]; new_mats.append(r)
    used_text = json.dumps(new_mats)
    assets = [a for a in doc["assets"] if a["path"] in used_text]
    embedded = {k: v for k, v in doc["embedded"].items() if k in used_text}

    os.makedirs(os.path.join(out, "tex"), exist_ok=True)
    for k in embedded: shutil.copy(os.path.join(src, k), os.path.join(out, k))
    open(os.path.join(out, "mesh_000.bin"), "wb").write(new_mesh_blob)
    open(os.path.join(out, "inst_000.bin"), "wb").write(new_inst)
    res = dict(doc)
    res.update({"scope": "fixture", "meshes": new_meshes, "nodes": new_nodes, "bodies": new_bodies, "materials": new_mats,
                "lights": lights, "markers": markers, "labels": labels, "assets": assets, "embedded": embedded,
                "partsMesh": [{"file": "mesh_000.bin", "bytes": len(new_mesh_blob), "sha256": sha(bytes(new_mesh_blob))}],
                "partsInst": [{"file": "inst_000.bin", "bytes": len(new_inst), "sha256": sha(bytes(new_inst))}],
                "effects": doc["effects"][:2], "environments": doc["environments"][:1]})
    json.dump(res, open(os.path.join(out, "world.json"), "w", encoding="utf-8"), sort_keys=True, ensure_ascii=False, separators=(",", ":"))
    print("sample: meshes %d, materials %d, nodes %d, bodies %d, lights %d, mesh.bin %d B, inst.bin %d B" % (
        len(new_meshes), len(new_mats), len(new_nodes), len(new_bodies), len(lights), len(new_mesh_blob), len(new_inst)))

main()
