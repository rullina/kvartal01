"""Stage the licensed Unity assets used by the local FPS viewmodel scene."""

import argparse
import gzip
import hashlib
import re
import shutil
import tarfile
import tempfile
import zipfile
from pathlib import Path, PurePosixPath

PRO = "Assets/KINEMATION/FPSAnimationPack/"
KNIFE = "Assets/Knife_FPS_Animations/Art/"
LOCAL = "FpsViewmodelLabLocal"
PRO_ZIP = "FPS.Animation.Pro.1.3.0.zip"
KNIFE_PACKAGE = "knife_fps_animations.unitypackage"
HASHES = {
    PRO_ZIP: "cf8623807189c65e56e32b45bf4a62b2c51430c46003efabf691c74dd135ecb1",
    "pro.unitypackage": "cfa883ae27256e502c7f7fc609092e036464dd5d44d0c66c27ea475a9df85c66",
    KNIFE_PACKAGE: "0713fdcd0cbcaeef4f39485ac57915b032b3c112c6e566b23c259699590ddd22",
}

PRO_FILES = {"Character/SK_Arms_Mono.fbx", "SFX/X18/S_X18_01_Sounds.WAV"}
for family, clip_name, model, empty in (
    ("M1911", "M1911", "M1911.FBX", "M1911"),
    ("AK", "AKX", "AK-200.FBX", "AKX200"),
):
    base = f"Animations/{family}"
    PRO_FILES.add(f"{base}/Weapon/{model}")
    for action in ("Idle", "Reload_Tac", "Reload_Empty"):
        PRO_FILES.add(f"{base}/Character/A_FP_{clip_name}_{action}.anim")
        weapon_prefix = empty if action == "Reload_Empty" else clip_name
        PRO_FILES.add(f"{base}/Weapon/A_W_{weapon_prefix}_{action}.FBX")
    PRO_FILES.add(f"{base}/Weapon/A_W_{clip_name}_Fire.anim")

PRO_FILES.update({
    "SFX/M1911/S_M1911_Reload_Tac.wav",
    "SFX/M1911/S_M1911_Reload_Empty.wav",
    "SFX/AK/S_AKX200_Shot_0.WAV",
    "SFX/AK/S_AKX200_Reload_Tac_Full.WAV",
    "SFX/AK/S_AKX200_Reload_Empty_Full.WAV",
})
KNIFE_FILES = {
    "Weapon/Textures/2k/T_ViperFANG_2k_BaseColor.png",
    "Weapon/Textures/2k/T_ViperFANG_2k_Normal.png",
    "Weapon/Textures/2k/T_ViperFANG_2k_OcclusionRoughnessMetallic.png",
}
for action in ("idle", "draw"):
    KNIFE_FILES.add(f"Character/Animations/AS_Hands_{action}.fbx")
    KNIFE_FILES.add(f"Weapon/Animations/AS_Knife_{action}.fbx")
for swing in range(4):
    KNIFE_FILES.add(f"Character/Animations/AS_Hands_swing_{swing}.fbx")
    KNIFE_FILES.add(f"Weapon/Audio/SW_Swing_{swing}.WAV")

GUID = re.compile(r"[a-f0-9]{32}")
REFERENCE = re.compile(rb"guid:\s*([a-f0-9]{32})")
MATERIAL_DIRS = (
    "Character/Materials_URP/",
    "Animations/AK/Weapon/Materials_URP/",
    "Animations/M1911/Weapon/Materials_URP/",
)
TEXTURE_TYPES = {".png", ".tga", ".psd", ".jpg", ".jpeg", ".tif", ".tiff", ".exr"}


def verify(file, name):
    with file.open("rb") as stream:
        if hashlib.file_digest(stream, "sha256").hexdigest() != HASHES[name]:
            raise ValueError(f"SHA-256 mismatch: {file}")


def members(package, names):
    with gzip.open(package, "rb") as stream, tarfile.open(fileobj=stream, mode="r|") as archive:
        for member in archive:
            path = PurePosixPath(member.name)
            if len(path.parts) == 2 and GUID.fullmatch(path.parts[0]) and path.name in names:
                if not member.isfile():
                    raise ValueError(f"Expected a regular file: {member.name}")
                yield path.parts[0], path.name, archive.extractfile(member)


def stage(package, prefix, required, output):
    index = {}
    for guid, _, stream in members(package, {"pathname"}):
        original = stream.read(4096).decode().splitlines()[0].strip()
        if not original.startswith(prefix):
            continue
        relative = original.removeprefix(prefix)
        if not relative or any(part in ("", ".", "..") for part in relative.split("/")) or any(
            char in relative for char in ("\\", ":")
        ):
            raise ValueError(f"Unexpected asset path: {original}")
        index[guid] = relative

    missing = required - set(index.values())
    if missing:
        raise ValueError(f"Missing assets in {package.name}: {', '.join(sorted(missing))}")

    selected = {
        guid for guid, path in index.items()
        if path in required or (
            prefix == PRO and path.startswith(MATERIAL_DIRS) and path.endswith(".mat")
        )
    }
    copied = set()
    while selected:
        references = set()
        extracted = set()
        for guid, kind, stream in members(package, {"asset", "asset.meta"}):
            if guid not in selected:
                continue
            target = output / (index[guid] + (".meta" if kind == "asset.meta" else ""))
            target.parent.mkdir(parents=True, exist_ok=True)
            with target.open("xb") as file:
                shutil.copyfileobj(stream, file)
            extracted.add((guid, kind))
            if kind == "asset.meta" or target.suffix == ".mat":
                references.update(match.decode() for match in REFERENCE.findall(target.read_bytes()))

        if len(extracted) != len(selected) * 2:
            raise ValueError(f"Missing asset or meta in {package.name}: {selected - {g for g, _ in extracted}}")
        copied.update(selected)
        selected = {
            guid for guid in references - copied
            if guid in index and Path(index[guid]).suffix.lower() in TEXTURE_TYPES
        }

    return len(copied)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("packages", type=Path, help="directory with the two files from the licensed release")
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[2] / "unity/Kvartal01")
    args = parser.parse_args()
    project = args.project.resolve()
    destination = project / "Assets" / LOCAL
    if not (project / "ProjectSettings/ProjectVersion.txt").is_file():
        parser.error(f"Not a Unity project: {project}")
    if destination.exists():
        parser.error(f"Local assets already staged: {destination}")

    try:
        for name in (PRO_ZIP, KNIFE_PACKAGE):
            verify(args.packages / name, name)
        with tempfile.TemporaryDirectory(prefix="fps-viewmodel-", dir=project) as temporary:
            staging = Path(temporary)
            pro = staging / "pro.unitypackage"
            with zipfile.ZipFile(args.packages / PRO_ZIP) as archive:
                entry, = [name for name in archive.namelist() if name.endswith(".unitypackage")]
                with archive.open(entry) as source, pro.open("wb") as target:
                    shutil.copyfileobj(source, target)
            verify(pro, pro.name)

            prepared = staging / LOCAL
            count = stage(pro, PRO, PRO_FILES, prepared / "Pro")
            count += stage(args.packages / KNIFE_PACKAGE, KNIFE, KNIFE_FILES, prepared / "Knife")
            prepared.rename(destination)
    except (OSError, ValueError, tarfile.TarError, zipfile.BadZipFile) as error:
        parser.exit(1, f"{error}\n")

    print(f"Staged {count} assets with Unity metadata in {destination}")


if __name__ == "__main__":
    main()
