"""Assemble one local, licensed Windows Player. Python 3.12. No network or asset exports."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import struct

from verify_release import Lock, require, verify_root

DATA = Path("Kvartal01_Data")
TAVDA_SCENE = "Assets/Kvartal/Vehicles/NivaPilot/Generated/Tavda.unity"
LIB = DATA / "Managed"
NATIVE = DATA / "Plugins/x86_64"
BRIDGES = {"Kvartal.DemoCompare." + s + ".dll" for s in ("ActorView", "Contracts", "BackendArsa", "BackendOpen")}
FIXED = {
    NATIVE / "kv_dc_arsa.dll": "a79e60f87fd26af3d77044955d0d0da6c936e5d1d9d9e9a79cf4f5b47fcb5d78",
    NATIVE / "delirium_physics.dll": "3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15",
    Path("Fixtures/sample"): "c69638d915245efb4eded6a3ea28f6556b146ba566624e588621cfe7474f2f7a",
}
CREDITS = ("Notices/ARSA-LICENSE.txt", "Notices/ARSA-NOTICE.txt", "Notices/D1-CREDITS.txt",
           "Notices/DemoCompare-models.md", "Notices/Physics-provenance.md",
           "Open-Delirium-notices/CREDITS.md", "Open-Delirium-notices/LICENSE")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def scene(player, revision):
    text = (player / "build.txt").read_text("utf-8-sig").strip()
    require(re.fullmatch("[a-f0-9]{40}", revision) and
            text == f"Win64 Succeeded — {TAVDA_SCENE} sha={revision}", "wrong scene or source")
    # Unity 6000.3.30f1 Win64 serializes a little-endian scene count, byte length and path.
    # Verify the actual player as well as the editor receipt. Do not ship a second course.
    data = player / DATA
    levels = {p.name for p in data.iterdir() if re.fullmatch(r"level[0-9]+", p.name)}
    require(levels == {"level0"} and (data / "level0").is_file() and (data / "level0").stat().st_size,
            "expected one nonempty level0")
    path = TAVDA_SCENE.encode("utf8")
    settings = data / "globalgamemanagers"
    require(settings.is_file(), "missing scene table")
    raw = settings.read_bytes()
    require(raw.count(struct.pack("<II", 1, len(path)) + path) == 1 and
            re.findall(rb"(?:Assets|Packages)/[^\x00]{1,1024}?\.unity(?=\x00|$)", raw) == [path],
            "expected Tavda as the sole player scene")
    require((player / "Kvartal01.exe").is_file() and (player / "local-game-art.md").is_file(),
            "use BuildOneMapWithLocalArt")
    require({f.name for f in (player / LIB).glob("Kvartal.DemoCompare.*.dll")} == BRIDGES,
            "unexpected comparison code")
    names = set(json.loads((player / DATA / "ScriptingAssemblies.json").read_bytes())["names"])
    require(BRIDGES | {"Kvartal.Game.dll", "Kvartal.DemoPistol.dll"} <= names, "missing assembly registration")
    require("KV-TAVDA ONLY".encode("utf-16-le") in (player / LIB / "Kvartal.Game.dll").read_bytes(),
            "missing KVARTAL_ONE_MAP")
    return text


def assemble(player, district, stand, out, revision):
    lock = Lock(Path(__file__).with_name("release.json"))
    verify_root(lock, district / "Tavda")
    require(not out.exists() and not any(out.is_relative_to(p) for p in (player, district, stand)),
            "select a fresh output directory outside all three inputs")
    require(not any((player / p).exists() for p in ("Tavda", "School", "Tavda.cmd", "one-map.json")),
            "use a fresh Player build")
    text = scene(player, revision)
    for name, expected in FIXED.items():
        require(digest(stand / name) == expected, "unexpected file " + str(name))
    sidecars = {Path(name): stand / name for name in CREDITS}
    sidecars.update({name: stand / name for name in FIXED})
    sidecars[Path("tavda.md")] = district / "tavda.md"
    for path in sidecars.values():
        require(path.is_file() and path.stat().st_size > 0, "missing input " + str(path))
    shutil.copytree(player, out, ignore=shutil.ignore_patterns("*_DoNotShip", "*_DoNotShip_*"))
    shutil.copytree(district / "Tavda", out / "Tavda")
    for name, source in sidecars.items():
        dest = out / name
        if dest.exists():
            require(digest(dest) == digest(source), "conflicting sidecar " + str(name))
        else:
            dest.parent.mkdir(exist_ok=True, parents=True)
            shutil.copy2(source, dest)
        require(digest(dest) == digest(source), "copy mismatch " + str(name))
    verify_root(lock, out / "Tavda")
    require(scene(out, revision) == text, "Player copy mismatch")
    receipt = dict(scene=text, revision=revision, uncommitted=False, unity=lock.meta["unity"],
                   method="Kvartal.Game.Editor.GameBuild.BuildOneMapWithLocalArt", district=lock.report(),
                   assemblies={p.name: digest(p) for p in sorted((out / LIB).glob("Kvartal.*.dll"))},
                   pinned={k.as_posix(): v for k, v in FIXED.items()})
    (out / "one-map.json").write_text(json.dumps(receipt, indent=2, ensure_ascii=False), encoding="utf-8")
    (out / "one-map.txt").write_text(revision + "\n", encoding="ascii")
    print(text, lock.report(), out)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for key in ("player", "district", "stand", "out"):
        cli.add_argument(key, type=Path)
    cli.add_argument("revision")
    a = cli.parse_args()
    assemble(a.player.resolve(strict=True), a.district.resolve(strict=True), a.stand.resolve(strict=True),
             a.out.resolve(), a.revision)
