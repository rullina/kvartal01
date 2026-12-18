"""Construct the public courtyard Unity project from a reviewed subset of a Git tree."""
import argparse
import json
from pathlib import Path, PurePosixPath
import re
import subprocess


SOURCE = "unity/Kvartal01/"
DEMO = "Assets/Kvartal/VisualDemo/"
BOOTSTRAP = "Assets/Kvartal/Bench/Editor/ProjectBootstrap.cs"
VERSION = "ProjectSettings/ProjectVersion.txt"
SCRIPTS = (
    DEMO + "CourtyardView.cs",
    DEMO + "Editor/DemoBuild.cs",
    DEMO + "Kvartal.VisualDemo.asmdef",
)
DEPENDENCIES = {
    "com.unity.inputsystem": "1.14.2",
    "com.unity.render-pipelines.universal": "17.3.0",
    "com.unity.modules.imageconversion": "1.0.0",
    "com.unity.modules.imgui": "1.0.0",
    "com.unity.modules.screencapture": "1.0.0",
}
ALLOWLIST = Path(__file__).with_name("assets.txt")


def stage(repo: Path, commit: str, out: Path) -> None:
    if not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise ValueError("Pass the full checked-out commit SHA")
    if out.exists() or out.is_symlink():
        raise ValueError("Use a fresh staging directory")

    def git(*args):
        return subprocess.check_output(["git", "-C", str(repo), *args])

    files = {}
    for line in ALLOWLIST.read_text(encoding="utf-8").splitlines():
        digest, path = line.split("  ", 1)
        if (not re.fullmatch(r"[0-9a-f]{40}", digest) or not path.startswith(DEMO)
                or ".." in PurePosixPath(path).parts or path in files
                or not re.search(r"\.(?:unity|obj|mat|png|jpg|hdr|meta)$", path)):
            raise ValueError(f"Invalid reviewed asset: {path}")
        ref = f"{commit}:{SOURCE}{path}"
        if git("rev-parse", ref).decode().strip() != digest:
            raise ValueError(f"Asset changed; verify its provenance before updating assets.txt: {path}")
        files[path] = git("cat-file", "blob", digest)
    if DEMO + "Courtyard.unity" not in files or DEMO + "Courtyard.unity.meta" not in files:
        raise ValueError("The reviewed courtyard scene and its metadata are required")

    for path in (*SCRIPTS, *(p + ".meta" for p in SCRIPTS), VERSION):
        files[path] = git("show", f"{commit}:{SOURCE}{path}")
    # No Bench scenarios or assemblies: only the existing editor pipeline setup.
    boot = git("show", f"{commit}:{SOURCE}{BOOTSTRAP}")
    call = b"if (benchScenes) BenchSceneBuilder.BuildAll(pipeline);"
    if boot.count(call) != 1:
        raise ValueError("Review changed ProjectBootstrap before publishing")
    files[DEMO + "Editor/ProjectBootstrap.cs"] = boot.replace(
        call, b'if (benchScenes) throw new InvalidOperationException("Only the courtyard is supported.");')
    # The original runtime asmdef and GUIDs preserve the scene bindings.
    # Scope the original editor assembly to the demo and its local bootstrap.
    editor_def = DEMO + "Editor/Kvartal.VisualDemo.Editor.asmdef"
    editor = json.loads(git("show", f"{commit}:{SOURCE}{editor_def}"))
    editor["references"].remove("Kvartal.Bench.Editor")
    files[editor_def] = (json.dumps(editor, indent=2) + "\n").encode()
    files["Packages/manifest.json"] = (json.dumps({"dependencies": DEPENDENCIES}, indent=2) + "\n").encode()
    files["COURTYARD-CREDITS.md"] = git("show", f"{commit}:credits/visual-demo.md")
    files["COURTYARD-SOURCE.txt"] = (commit + "\n").encode()
    for path, data in files.items():
        if path.endswith((".asmdef", ".json")):
            json.loads(data)
        if data.startswith(b"version https://git-lfs.github.com/spec/"):
            raise ValueError(f"Staging would copy an LFS pointer: {path}")
    for path, data in files.items():
        dest = out / path
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(data)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--repo", default=Path.cwd(), type=Path)
    cli.add_argument("--commit", required=True)
    cli.add_argument("--out", required=True, type=Path)
    args = cli.parse_args()
    stage(args.repo, args.commit, args.out)
