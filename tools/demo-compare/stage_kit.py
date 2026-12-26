"""Stage the licensed character models and the ARSA bridge from DemoCompare-Win64-Kit.zip.

Usage: python tools/demo-compare/stage_kit.py <path to DemoCompare-Win64-Kit.zip>
       python tools/demo-compare/stage_kit.py --download [--root <checkout>]

Download requires an authenticated GitHub CLI with read access to rullina/assets.
The staged files stay outside Git (see .gitignore).
"""
import argparse
import hashlib
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

KIT_NAME = "DemoCompare-Win64-Kit.zip"
KIT_REPO = "rullina/assets"
KIT_TAGS = ("democompare-model-kit-v1", "temp-democompare-safe-to-delete")
KIT_SHA256 = "e262d542e34aa106687a0572123fe2532ff51a3d7c341846936fb1b892d42e3a"
MODELS = "unity/Kvartal01/Assets/Kvartal/DemoCompare/ActorView/Resources/DemoCompareModels"
BRIDGE = "unity/Kvartal01/Assets/Plugins/x86_64/kv_dc_arsa.dll"


def verify_kit(kit: Path) -> None:
    checksum = hashlib.sha256()
    with kit.open("rb") as archive:
        for block in iter(lambda: archive.read(1024 * 1024), b""):
            checksum.update(block)
    digest = checksum.hexdigest()
    if digest != KIT_SHA256:
        raise ValueError(f"Unexpected kit SHA-256: {digest}")


def stage_kit(kit: Path, root: Path) -> int:
    staged = 0
    with zipfile.ZipFile(kit) as archive:
        for name in archive.namelist():
            relative = name.removeprefix("Project/")
            wanted = relative == BRIDGE or relative == MODELS + ".meta" or relative.startswith(MODELS + "/")
            if not name.startswith("Project/") or not wanted or name.endswith("/") or ".." in relative.split("/"):
                continue
            target = root / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(archive.read(name))
            staged += 1
    print(f"Staged {staged} files.")
    return 0 if staged else 1


def download_and_stage(root: Path) -> int:
    for tag in KIT_TAGS:
        with tempfile.TemporaryDirectory(prefix="democompare-kit-") as directory:
            kit = Path(directory) / KIT_NAME
            try:
                subprocess.run(
                    ["gh", "release", "download", tag, "--repo", KIT_REPO,
                     "--pattern", KIT_NAME, "--dir", directory],
                    check=True,
                )
                verify_kit(kit)
            except (OSError, subprocess.CalledProcessError, ValueError) as error:
                print(f"Kit from {tag} unavailable: {error}", file=sys.stderr)
                continue
            print(f"Verified kit from {tag} (SHA-256 {KIT_SHA256}).")
            return stage_kit(kit, root)
    return 1


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("kit", nargs="?", type=Path, help="path to a local kit ZIP")
    source.add_argument("--download", action="store_true", help="retrieve the kit from GitHub Releases")
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2],
                        help="checkout to stage into (defaults to the stager's checkout)")
    args = parser.parse_args()
    try:
        if args.download:
            return download_and_stage(args.root)
        verify_kit(args.kit)
        return stage_kit(args.kit, args.root)
    except (OSError, ValueError, zipfile.BadZipFile) as error:
        print(error, file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
