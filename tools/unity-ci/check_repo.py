#!/usr/bin/env python3
"""Проверки репозитория и план Unity-CI (задача U-91). Нужен только Python 3 и git.

  check_repo.py guard [--root .] [--strict-meta]   файлы больше 50 МБ, запрещённое в Git, .meta у Unity-проектов
  check_repo.py plan  [--root .] [--changed-file F] [--github-output F] [--main-only]
                                                   какие Unity-проекты есть и что с ними делать в CI

Unity-проект — любой каталог, где в Git лежит ProjectSettings/ProjectVersion.txt (папки с `~` и скрытые не считаются).
Без Unity-проектов `plan` выдаёт пустой список, и Unity-задачи в CI пропускаются.
"""
import argparse
import json
import os
import re
import subprocess
import sys

MAX_BYTES = 50 * 1024 * 1024  # правило AGENTS.md: максимум 50 МБ на файл
WARN_BYTES = 25 * 1024 * 1024

# Всегда запрещено в Git (см. .gitignore и AGENTS.md)
FORBIDDEN_TOP = (".godot/", "builds/")
FORBIDDEN_EXT = (".exe", ".pck", ".tpz")  # zip у нас тоже запрещён, но см. ZIP_ALLOW
ZIP_ALLOW = ()  # пути с разрешённым zip (пока пусто)
# Каталоги, которые Unity и dotnet создают сами: в Git им не место (внутри unity/ и Unity-проектов)
GENERATED_DIRS = {"Library", "Temp", "Logs", "UserSettings", "obj", "bin", "Build", "Builds", "MemoryCaptures"}
GENERATED_EXT = (".csproj", ".sln", ".slnx")  # только в Unity-проектах: Unity пересоздаёт их сам

# Пути, изменение которых требует проверок Unity (для PR)
RELEVANT = re.compile(r"^(unity/|tools/unity|\.github/workflows/unity\.yml)")


def tracked_files(root):
    out = subprocess.run(["git", "ls-files", "-z"], cwd=root, check=True, capture_output=True).stdout
    return [p for p in out.decode("utf-8", "surrogateescape").split("\0") if p]


def visible(path):
    """Файл виден Unity: нет скрытых сегментов и сегментов с `~`."""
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
    # Включённые сцены сборки: «- enabled: 1» и следом «path: Assets/…unity»
    scenes = re.findall(r"enabled:\s*1\s*\n\s*path:\s*(\S+\.unity)", settings)
    has_tests = False
    for p in files:
        if p.startswith(prefix) and p.endswith(".asmdef") and visible(p):
            if "UnityEngine.TestRunner" in read(root, p):
                has_tests = True
                break
    slug = re.sub(r"[^A-Za-z0-9._-]+", "-", proj.strip("./")).strip("-").lower() or "root"
    # Тег pre-release: основной проект без суффикса, остальные с именем (unity-<имя>-main-latest)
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
            errors.append((p, "файл %.1f МБ, больше 50 МБ (AGENTS.md: сырьё и большие файлы храним вне Git)" % (size / 1048576)))
        elif size > WARN_BYTES:
            warnings.append((p, "файл %.1f МБ, больше 25 МБ: нужен ли он в Git?" % (size / 1048576)))
        low = p.lower()
        if p.startswith(FORBIDDEN_TOP):
            errors.append((p, "запрещённый каталог в Git (.godot/ и builds/ не коммитим)"))
        elif low.endswith(FORBIDDEN_EXT):
            errors.append((p, "exe, pck и tpz не коммитим: сборки идут в GitHub Releases"))
        elif low.endswith(".zip") and not any(p.startswith(a) for a in ZIP_ALLOW):
            errors.append((p, "zip не коммитим: сборки идут в GitHub Releases"))
        segs = p.split("/")
        in_unity_tree = segs[0] == "unity" or any(under(p, pr) for pr in projects if pr != ".")
        if in_unity_tree and any(s in GENERATED_DIRS for s in segs[:-1]):
            # Tests~/…/bin и obj — это тоже мусор dotnet; Library/Temp и т. п. — мусор Unity
            errors.append((p, "создаётся Unity или dotnet при сборке, в Git не нужен"))
        elif low.endswith(GENERATED_EXT) and any(under(p, pr) for pr in projects) and "Tests~" not in p:
            errors.append((p, "проект .csproj/.sln создаёт Unity сам, в Git не нужен"))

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
                    meta_msgs.append((p, "нет .meta: Unity создаст новый GUID, ссылки разойдутся (коммить .meta вместе с ассетом)"))
        for p in files:
            if p.startswith(assets) and visible(p) and p.endswith(".meta"):
                asset = p[: -len(".meta")]
                if asset not in fileset and asset not in dirs_with_files:
                    meta_msgs.append((p, ".meta без ассета: удали его вместе с ассетом"))
    (errors if strict_meta else warnings).extend(meta_msgs)

    for p, msg in warnings:
        print("::warning file=%s::%s" % (p, msg))
    for p, msg in errors:
        print("::error file=%s::%s" % (p, msg))
    print("Проверено файлов: %d, Unity-проектов: %d (%s)" % (len(files), len(projects), ", ".join(projects) or "нет"))
    print("Ошибок: %d, предупреждений: %d" % (len(errors), len(warnings)))
    return 1 if errors else 0


def plan(root, changed_file=None, github_output=None, main_only=False):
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
            print("::error::Нет основного проекта или включённых сцен для сборки Win64")
            return 1
    # Основной проект получает лицензию первым.
    include = sorted(include, key=lambda p: p["path"] != "unity/Kvartal01")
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
    g.add_argument("--strict-meta", action="store_true", help="отсутствие .meta считать ошибкой, а не предупреждением")
    p = sub.add_parser("plan")
    p.add_argument("--root", default=".")
    p.add_argument("--changed-file", help="файл со списком изменённых путей PR (по строке); без него проверять всё")
    p.add_argument("--github-output")
    p.add_argument("--main-only", action="store_true", help="собрать только основной проект Win64")
    a = ap.parse_args(argv)
    if a.cmd == "guard":
        return guard(a.root, a.strict_meta)
    return plan(a.root, a.changed_file, a.github_output, a.main_only)


if __name__ == "__main__":
    sys.exit(main())
