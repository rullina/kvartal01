"""Stage Hivemind v4.0 URP emitters and BulletHit textures for the combat arena."""
import gzip
import hashlib
import io
from pathlib import Path
import sys
import tempfile
import tarfile

from stage_vbf import replace

SHA256 = "59669967ad8a02e937fccb3fdb29ff7b70bd26924672aed66f8ce56363d33a7b"
ROOT = "Assets/HIVEMIND/RealisticBloodVFX/URP/"
FILES = [
    "RealisticBlood/Particle Systems/PS_SplatterDirectional_01.prefab",
    "RealisticBlood/Particle Systems/PS_SplatterDirectional_02.prefab",
    "Commons/Textures/Shapes/T_CellSpot_01.PNG",
    "RealisticBlood/Textures/T_SmokeBurst_01.PNG",
    *("RealisticBlood/Textures/Splatters/T_BloodSplatter_" + name + ".PNG"
      for name in ("Directional_04", "Directional_05", "Directional_S_01", "Smooth_02")),
]


def unpack(stream):
    # gzip handles Unity's extended header. Never extract vendor paths to disk.
    records = {}
    with gzip.GzipFile(fileobj=stream) as data, tarfile.open(fileobj=data, mode="r|") as package:
        for item in package:
            if item.isfile() and "/" in item.name:
                guid, key = item.name.split("/")[-2:]
                if key in ("asset", "asset.meta", "pathname"):
                    records.setdefault(guid, {})[key] = package.extractfile(item).read()
    return {r["pathname"].decode("utf-8-sig").splitlines()[0]: r for r in records.values()}


def prepare(entry):
    # Drop the demo decal callback and its dependencies. Runtime supplies the URP material.
    body, script = entry["asset"].split(b"--- !u!114 &")
    assert b"decalPrefabs:" in script
    entry["asset"] = body
    replace(entry, b"  - component: {fileID: " + script.splitlines()[0] + b"}\n", b"")
    replace(entry, b"{fileID: 2100000, guid: 4f77368b471771348bda16c319be40f0, type: 2}", b"{fileID: 0}")
    replace(entry, b"looping: 1", b"looping: 0")
    replace(entry, b"playOnAwake: 1", b"playOnAwake: 0")
    replace(entry, b"CollisionModule:\n    enabled: 1", b"CollisionModule:\n    enabled: 0")
    if b"guid:" in entry["asset"]:
        raise ValueError("Unexpected external prefab dependency")


def stage(archive, project):
    dest = project / "Assets/HivemindArena"
    if dest.exists() or dest.with_suffix(".meta").exists():
        raise FileExistsError("HivemindArena already exists. Use a clean checkout.")
    with archive.open("rb") as stream:
        if hashlib.file_digest(stream, "sha256").hexdigest() != SHA256:
            raise ValueError("Expected Realistic Blood VFX v4.0")
        stream.seek(0)
        # Outer package appends a second line to pathname records.
        nested = unpack(stream)[ROOT + "RealisticBloodVFXURP.unitypackage"]["asset"]
    records = unpack(io.BytesIO(nested))
    with tempfile.TemporaryDirectory(dir=project) as tmp:
        root = Path(tmp) / "HivemindArena"
        resources = root / "Resources/DemoCompareHivemind"
        resources.mkdir(parents=True)
        for name in FILES:
            entry = records[ROOT + name]
            if name.endswith(".prefab"):
                prepare(entry)
            path = resources / Path(name).name
            path.write_bytes(entry["asset"])
            Path(str(path) + ".meta").write_bytes(entry["asset.meta"])
        for folder in (root, resources.parent, resources):
            guid = hashlib.sha256(folder.relative_to(tmp).as_posix().encode()).hexdigest()[:32]
            folder.with_suffix(".meta").write_text(
                f"fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n")
        root.rename(dest)
        root.with_suffix(".meta").rename(dest.with_suffix(".meta"))
    print("Staged", len(FILES), "Hivemind assets for DemoCompare")


if __name__ == "__main__":
    stage(Path(sys.argv[1]), Path(__file__).resolve().parents[2] / "unity/Kvartal01")
