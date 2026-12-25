"""Stage the licensed character models and the ARSA bridge from DemoCompare-Win64-Kit.zip.

Usage: python tools/demo-compare/stage_kit.py <path to DemoCompare-Win64-Kit.zip>
The staged files stay outside Git (see .gitignore).
"""
import hashlib
import sys
import zipfile
from pathlib import Path

KIT_SHA256 = "e262d542e34aa106687a0572123fe2532ff51a3d7c341846936fb1b892d42e3a"
MODELS = "unity/Kvartal01/Assets/Kvartal/DemoCompare/ActorView/Resources/DemoCompareModels"
BRIDGE = "unity/Kvartal01/Assets/Plugins/x86_64/kv_dc_arsa.dll"


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    kit = Path(sys.argv[1])
    digest = hashlib.sha256(kit.read_bytes()).hexdigest()
    if digest != KIT_SHA256:
        print(f"Unexpected kit SHA-256: {digest}")
        return 1
    root = Path(__file__).resolve().parents[2]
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


if __name__ == "__main__":
    sys.exit(main())
