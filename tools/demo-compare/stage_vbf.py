"""Stage only Blood1 with its URP patch from the pinned ZIP or local inner package."""
import argparse
import hashlib
import io
from pathlib import Path
import tarfile
import tempfile
import zipfile

SHA256 = "186b6ea1a5a00be18c72a797f66f6e7beee278e53e426e7a7473ea1db66bdefa"
# Pin the preserved local .unitypackage separately from the ZIP.
PACKAGE_SHA256 = "1175271d133135271439f27a377ca136314dfabaf2dae69080fcd8d1f61a8f26"
PREFIX = "Assets/KriptoFX/VolumetricBloodFX/"
PATCH = "URP and HDRP Patches/URP.unitypackage"
PREFAB = "Prefabs/Blood1.prefab"
FILES = {
    PREFAB, "Shaders/BFX_Blood.shader", "Shaders/BFX_NativeDecal.shadergraph",
    "BloodResources/AttachedBlood/DecalLookup.png", "BloodResources/blood7/decal_norm.png",
    *("BloodResources/Blood1/" + f for f in (
        "blood_mesh.fbx", "blood_norm.exr", "blood_pos.exr", "Blood.mat",
        "Decal_mask.png", "Decal_norm.png", "Decal.mat")),
    *("Scripts/BFX_" + f + ".cs" for f in (
        "BloodSettings", "DecalSettings", "ManualAnimationUpdate", "ShaderProperies"))
}


def unpack(stream):
    # Never extract a tar path. Only consume attributes of GUID records in memory.
    records = {}
    with tarfile.open(fileobj=stream, mode="r|gz") as package:
        for item in package:
            if not item.isfile():
                continue
            guid, key = item.name.strip("/").split("/")[-2:]
            if key in ("asset", "pathname", "asset.meta"):
                records.setdefault(guid, {})[key] = package.extractfile(item).read()
    return {r["pathname"].decode("utf-8-sig").strip(): r for r in records.values()}


def replace(record, needle, value):
    data = record["asset"]
    if data.count(needle) != 1:
        raise ValueError("Unexpected vendor layout")
    record["asset"] = data.replace(needle, value)


def blood_records(archive):
    data = archive.read_bytes()
    digest = hashlib.sha256(data).hexdigest()
    if digest == PACKAGE_SHA256:
        records = unpack(io.BytesIO(data))
    elif digest == SHA256:
        with zipfile.ZipFile(io.BytesIO(data)) as z, z.open("Volumetric_Blood_Fluids/Volumetric Blood Fluids.unitypackage") as stream:
            records = unpack(stream)
    else:
        raise ValueError("Unexpected Volumetric Blood Fluids input")
    del data
    patch = unpack(io.BytesIO(records[PREFIX + PATCH]["asset"]))
    records.update(patch)
    prefab = records[PREFIX + PREFAB]
    # The room uses y=0. The school supplies terrain height per hit. Avoid actor raycasts.
    replace(prefab, b"AutomaticGroundHeightDetection: 1",
            b"AutomaticGroundHeightDetection: 0\n  DecalLifeTimeSeconds: 15")
    # Release per-projector material clones and cancel delayed starts when a slot recycles.
    replace(records[PREFIX + "Scripts/BFX_ShaderProperies.cs"], b"private void Awake()",
            b"private void OnDestroy() { if (decalMat) Destroy(decalMat); }\n    private void Awake()")
    replace(records[PREFIX + "Scripts/BFX_DecalSettings.cs"], b"isPositionInitialized = false;",
            b'CancelInvoke(nameof(EnableDecalAnimation));\n        isPositionInitialized = false;')
    # A stale optional texture slot is absent from the URP graph.
    replace(records[PREFIX + "BloodResources/Blood1/Decal.mat"],
            b"{fileID: 2800000, guid: 728424fb0402108489c779a64938802f, type: 3}", b"{fileID: 0}")
    return records


def stage(archive, project):
    dest = project / "Assets/KriptoFX"
    if dest.exists() or dest.with_suffix(".meta").exists():
        raise FileExistsError("KriptoFX already exists. Use a clean checkout.")
    if not (project / "ProjectSettings/ProjectVersion.txt").is_file():
        raise ValueError("Expected Unity project")
    if (project / "Temp/UnityLockfile").exists():
        raise RuntimeError("Close the staged project first")
    records = blood_records(archive)
    with tempfile.TemporaryDirectory(dir=project) as folder:
        root = Path(folder)
        for name in sorted(FILES):
            entry = records[PREFIX + name]
            rel = "Resources/DemoCompareVBF/Blood1.prefab" if name == PREFAB else name
            path = root / "VolumetricBloodFX" / rel
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(entry["asset"])
            Path(str(path) + ".meta").write_bytes(entry["asset.meta"])
        for d in sorted(root.rglob("*")):
            if d.is_dir():
                ref = "Assets/KriptoFX/" + d.relative_to(root).as_posix()
                if ref in records:
                    Path(str(d) + ".meta").write_bytes(records[ref]["asset.meta"])
                else:
                    guid = hashlib.sha256(ref.encode()).hexdigest()[:32]
                    Path(str(d) + ".meta").write_text(
                        f"fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n")
        root.rename(dest)
    dest.with_suffix(".meta").write_bytes(records["Assets/KriptoFX"]["asset.meta"])
    print("Staged", len(FILES), "KriptoFX assets at", dest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[2] / "unity/Kvartal01")
    args = parser.parse_args()
    stage(args.archive, args.project)
