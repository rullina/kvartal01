#!/usr/bin/env python3
"""Repository checks and Unity CI plan (U-91). Requires only Python 3 and Git.

  check_repo.py guard [--root .] [--strict-meta]   Check files over 50 MB, forbidden Git paths and Unity metadata.
  check_repo.py plan  [--root .] [--changed-file F] [--github-output F] [--main-only] [--split]
                                                   List Unity projects and plan CI actions.

Unity projects have a tracked ProjectSettings/ProjectVersion.txt. Exclude hidden directories and those with `~`.
With no Unity projects, `plan` returns an empty list and CI skips Unity jobs.
"""
import argparse
import json
import os
import re
import subprocess
import sys

MAX_BYTES = 50 * 1024 * 1024  # AGENTS.md limits files to 50 MB.
WARN_BYTES = 25 * 1024 * 1024

# Keep Unity and dotnet output out of Git under unity/ and in Unity projects.
GENERATED_DIRS = {"Library", "Temp", "Logs", "UserSettings", "obj", "bin", "Build", "Builds", "MemoryCaptures"}
GENERATED_EXT = (".csproj", ".sln", ".slnx")  # Unity regenerates these files in Unity projects only.

# PR changes in these paths require Unity checks.
RELEVANT = re.compile(r"^(unity/|tools/unity|\.github/workflows/unity\.yml)")


def tracked_files(root):
    out = subprocess.run(["git", "ls-files", "-z"], cwd=root, check=True, capture_output=True).stdout
    return [p for p in out.decode("utf-8", "surrogateescape").split("\0") if p]


def visible(path):
    """Unity ignores hidden path components and those with `~`."""
    return not any(seg.startswith(".") or seg.endswith("~") for seg in path.split("/"))


def find_projects(files):
    roots = []
    for p in files:
        if p.endswith("ProjectSettings/ProjectVersion.txt") and visible(p):
            roots.append(p[: -len("/ProjectSettings/ProjectVersion.txt")] if "/" in p[: -len("ProjectVersion.txt")] else ".")
    return sorted(set(roots))


def read(root, rel):
    try:
        with open(os.path.join(root, rel), encoding="utf-8", errors="replace") as f:
            return f.read()
    except OSError:
        return ""


def project_info(root, files, proj):
    prefix = "" if proj == "." else proj + "/"
    ver_text = read(root, prefix + "ProjectSettings/ProjectVersion.txt")
    m = re.search(r"m_EditorVersion:\s*(\S+)", ver_text)
    version = m.group(1) if m else ""
    settings = read(root, prefix + "ProjectSettings/EditorBuildSettings.asset")
    # Enabled build scenes have “- enabled: 1” followed by “path: Assets/…unity”.
    scenes = re.findall(r"enabled:\s*1\s*\n\s*path:\s*(\S+\.unity)", settings)
    has_tests = False
    for p in files:
        if p.startswith(prefix) and p.endswith(".asmdef") and visible(p):
            if "UnityEngine.TestRunner" in read(root, p):
                has_tests = True
                break
    slug = re.sub(r"[^A-Za-z0-9._-]+", "-", proj.strip("./")).strip("-").lower() or "root"
    # Prerelease tags omit the main project name and include others (unity-<name>-main-latest).
    tag_prefix = "unity" if proj == "unity/Kvartal01" else "unity-" + slug
    return {
        "path": proj,
        "slug": slug,
        "tag_prefix": tag_prefix,
        "version": version,
        "scenes": scenes,
        "build": bool(scenes),
        "tests": has_tests,
    }


def under(path, proj):
    return proj == "." or path.startswith(proj + "/")


def guard(root, strict_meta=False):
    files = tracked_files(root)
    projects = find_projects(files)
    errors, warnings = [], []

    for p in files:
        full = os.path.join(root, p)
        if os.path.islink(full) or not os.path.exists(full):
            continue
        size = os.path.getsize(full)
        if size > MAX_BYTES:
            errors.append((p, "file %.1f MB, over 50 MB (AGENTS.md file size limit)" % (size / 1048576)))
        elif size > WARN_BYTES:
            warnings.append((p, "file %.1f MB, over 25 MB. Does it belong in Git?" % (size / 1048576)))
        low = p.lower()
        if p.startswith(".godot/"):
            errors.append((p, "keep the Godot import cache out of Git"))
        segs = p.split("/")
        in_unity_tree = segs[0] == "unity" or any(under(p, pr) for pr in projects if pr != ".")
        if in_unity_tree and any(s in GENERATED_DIRS for s in segs[:-1]):
            # Exclude dotnet output in Tests~/…/bin and obj, plus Unity Library/Temp and similar directories.
            errors.append((p, "keep Unity and dotnet build output out of Git"))
        elif low.endswith(GENERATED_EXT) and any(under(p, pr) for pr in projects) and "Tests~" not in p:
            errors.append((p, "Unity generates .csproj/.sln files. Keep them out of Git."))

    meta_msgs = []
    fileset = set(files)
    for proj in projects:
        prefix = "" if proj == "." else proj + "/"
        assets = prefix + "Assets/"
        dirs_with_files = set()
        for p in files:
            if p.startswith(assets) and visible(p) and not p.endswith(".meta"):
                parts = p.split("/")
                for i in range(len(parts) - 1, len(assets.split("/")) - 1, -1):
                    dirs_with_files.add("/".join(parts[:i]))
                if p + ".meta" not in fileset:
                    meta_msgs.append((p, "missing .meta: commit it with the asset or Unity will generate a new GUID and break references"))
        for p in files:
            if p.startswith(assets) and visible(p) and p.endswith(".meta"):
                asset = p[: -len(".meta")]
                if asset not in fileset and asset not in dirs_with_files:
                    meta_msgs.append((p, "orphaned .meta: delete it with the asset"))
    (errors if strict_meta else warnings).extend(meta_msgs)

    for p, msg in warnings:
        print("::warning file=%s::%s" % (p, msg))
    for p, msg in errors:
        print("::error file=%s::%s" % (p, msg))
    print("Files checked: %d, Unity projects: %d (%s)" % (len(files), len(projects), ", ".join(projects) or "none"))
    print("Errors: %d, warnings: %d" % (len(errors), len(warnings)))
    return 1 if errors else 0


def plan(root, changed_file=None, github_output=None, main_only=False, split=False):
    files = tracked_files(root)
    infos = [project_info(root, files, pr) for pr in find_projects(files)]
    relevant = True
    if changed_file:
        with open(changed_file, encoding="utf-8") as f:
            changed = [ln.strip() for ln in f if ln.strip()]
        relevant = any(RELEVANT.match(c) for c in changed)
    include = infos if relevant else []
    if main_only:
        include = [p for p in include if p["path"] == "unity/Kvartal01"]
        if not include or not include[0]["build"]:
            print("::error::Missing main project or enabled scenes for Win64 build")
            return 1
    # The main project gets the license first.
    include = sorted(include, key=lambda p: p["path"] != "unity/Kvartal01")
    if split:
        # Parallel jobs for the main project: EditMode tests, the player with its checks, the M4 runs.
        include = [dict(p, part=part) if part else p
                   for p in include
                   for part in (("tests", "player", "m4")
                                if p["path"] == "unity/Kvartal01" and p["build"] and p["tests"] else (None,))]
    data = {"include": include}
    print(json.dumps({"relevant": relevant, "projects": infos}, ensure_ascii=False, indent=2))
    if github_output:
        with open(github_output, "a", encoding="utf-8") as f:
            f.write("matrix=%s\n" % json.dumps(data, ensure_ascii=False))
            f.write("count=%d\n" % len(include))
            f.write("found=%d\n" % len(infos))
            f.write("relevant=%s\n" % str(relevant).lower())
    return 0


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    g = sub.add_parser("guard")
    g.add_argument("--root", default=".")
    g.add_argument("--strict-meta", action="store_true", help="treat missing .meta files as errors instead of warnings")
    p = sub.add_parser("plan")
    p.add_argument("--root", default=".")
    p.add_argument("--changed-file", help="PR changed paths, one per line. Check all paths if omitted")
    p.add_argument("--github-output")
    p.add_argument("--main-only", action="store_true", help="build only the main project for Win64")
    p.add_argument("--split", action="store_true", help="split the main project into parallel tests/player/m4 jobs")
    a = ap.parse_args(argv)
    if a.cmd == "guard":
        return guard(a.root, a.strict_meta)
    return plan(a.root, a.changed_file, a.github_output, a.main_only, a.split)


if __name__ == "__main__":
    sys.exit(main())
