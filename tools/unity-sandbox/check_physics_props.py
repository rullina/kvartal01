#!/usr/bin/env python3
"""Static fixture checks. Does not launch Unity or claim PhysX acceptance."""
import json
import math
import re
from pathlib import Path

root = Path(__file__).resolve().parents[2]
assets = root / "unity/Kvartal01/Assets/Kvartal"
folder = assets / "SandboxPhysics"
index = {}
for path in assets.rglob("*.meta"):
    match = re.search(r"^guid: (\w+)$", path.read_text(errors="replace"), re.M)
    if match:
        index.setdefault(match[1], []).append(path)
for path in folder.rglob("*"):
    if path.name.endswith(".meta"):
        continue
    assert Path(str(path)+".meta").is_file(), path
    if path.suffix not in {".prefab", ".unity", ".mat"}:
        continue
    for id_, guid in re.findall(r"fileID: (-?\d+), guid: ([a-f0-9]{32})", path.read_text()):
        if guid in ("933532a4fcc9baf4fa0491de14d08ed7", "0000000000000000e000000000000000"):
            continue  # URP package shader and built-in resources.
        assert len(index.get(guid, [])) == 1, (path, guid, index.get(guid))
        target = index[guid][0]
        if target.name.endswith((".cs.meta", ".json.meta", ".mat.meta")):
            expected = {".cs.meta": "11500000", ".json.meta": "4900000", ".mat.meta": "2100000"}
            assert id_ == next(v for k,v in expected.items() if target.name.endswith(k)), (path, id_, target)
        if target.name.endswith(".prefab.meta"):
            assert f"&{id_}\n" in target.with_suffix("").read_text(), (path, id_)
for model in (folder / "Models").glob("*.json"):
    data = json.loads(model.read_text())
    vertices, normals, triangles = (data[key] for key in ("vertices", "normals", "triangles"))
    assert len(vertices) == len(normals) and len(vertices) > 10
    assert len(triangles) % 3 == 0 and min(triangles) == 0 and max(triangles) < len(vertices)
    assert all(math.isfinite(v[k]) for v in vertices+normals for k in "xyz")
    size = [max(v[k] for v in vertices)-min(v[k] for v in vertices) for k in "xyz"]
    assert abs(min(v["y"] for v in vertices)) < 1e-5
    prefab = folder / "Prefabs" / f"Sandbox{model.stem}.prefab"
    collider = re.search(r"boxSize: \{x: ([\d.]+), y: ([\d.]+), z: ([\d.]+)\}", prefab.read_text())
    assert all(abs(a-float(b)) < 1e-4 for a,b in zip(size,collider.groups()))
    print(f"{model.stem}: {len(triangles)//3} triangles, bounds {size}")
data = json.loads((assets / "School/Fracture/Data/glass.json").read_text())
assert data["particle_cleanup_s"] > 0
assert any(s["id"] == "shattered" for group in data["stage_sets"] for s in group["stages"])
window = (folder/"Prefabs/SandboxWindow.prefab").read_text()
assert 0 < int(re.search(r"debrisLimit: (\d+)",window)[1]) <= 32
print("PASS: asset references, model geometry, collider bounds, Fracture config, debris cap.")
