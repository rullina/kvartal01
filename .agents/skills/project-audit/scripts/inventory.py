"""Bounded, read-only document inventory. Python 3.9+. Does not follow links."""
from pathlib import Path
import argparse
from collections import defaultdict, Counter
import hashlib
import json
import os
import posixpath
import re
import stat
import subprocess
from urllib.parse import unquote, urlsplit

PRUNE = {".git", ".svn", ".hg", "node_modules", ".venv", "venv", "__pycache__",
         ".cache", ".next", "vendor", "dist", "build", "target", "obj", "bin"}
NAMES = {"agents.md", "agents.override.md", "claude.md", "gemini.md", "skill.md",
         "copilot-instructions.md", "project.md", "readme.md", "contributing.md",
         ".cursorrules", "handoff.md", "start-here.md"}
LIMIT = 512 * 1024

def list_paths(root):
    try:
        result = subprocess.run(
            ["git", "-C", str(root), "ls-files", "--cached", "--others",
             "--exclude-standard", "-z", "--", "."], stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL, timeout=20, check=True)
        return "git", sorted(set(os.fsdecode(p) for p in result.stdout.split(b"\0") if p)), []
    except (OSError, subprocess.SubprocessError):
        files, errors = [], []
        for folder, dirs, names in os.walk(root, onerror=lambda _: errors.append("unreadable")):
            base = Path(folder)
            dirs[:] = [n for n in dirs if n.lower() not in PRUNE and not linked(base/n)]
            files.extend((base/name).relative_to(root).as_posix() for name in names)
        return "filesystem", sorted(files), errors

def linked(p):
    try:
        s = p.lstat()
        return stat.S_ISLNK(s.st_mode) or bool(getattr(s, "st_file_attributes", 0) & 1024)
    except OSError:
        return True

def inspect(root, limit):
    source, paths, errors = list_paths(root)
    known = set(paths)
    for item in paths:
        folder = posixpath.dirname(item)
        while folder and folder not in known:
            known.add(folder)
            folder = posixpath.dirname(folder)
    unresolved = []
    docs, copies, kinds, skills = [], defaultdict(list), Counter(), defaultdict(list)
    excluded, skipped = 0, 0
    for raw in paths:
        rel = Path(raw)
        if rel.is_absolute() or ".." in rel.parts or any(x.lower() in PRUNE for x in rel.parts):
            excluded += 1
            continue
        name = rel.name.lower()
        if name not in NAMES and rel.suffix.lower() not in {".md", ".mdx", ".rst", ".mdc"}:
            continue
        p = root/rel
        if any(linked(root/Path(*rel.parts[:i])) for i in range(1, len(rel.parts)+1)):
            skipped += 1
            continue
        try:
            if not p.is_file():
                skipped += 1
                continue
            size = p.stat().st_size
            kind = name if name in NAMES else "other"
            docs.append((size, raw, kind))
            kinds[kind] += 1
            if not 0 < size <= LIMIT:
                continue
            body = p.read_bytes()
            copies[hashlib.sha256(body).hexdigest()].append(raw)
            if kind != "other":
                # Only ordinary inline local links. Never follow a link or print its target.
                in_block = False
                for number, line in enumerate(body.decode("utf-8-sig", errors="replace").splitlines(), 1):
                    if line.lstrip().startswith((chr(96)*3, "~~~")):
                        in_block = not in_block
                        continue
                    if in_block:
                        continue
                    for target in re.findall(r"\]\(([^()\s]+)\)", line):
                        try:
                            url = urlsplit(target)
                        except ValueError:
                            continue
                        if url.scheme or url.netloc or not url.path or url.path.startswith("/"):
                            continue
                        dest = posixpath.normpath(posixpath.join(posixpath.dirname(raw), unquote(url.path)))
                        if dest != "." and dest not in known:
                            unresolved.append([raw, number])
            if name == "skill.md":
                lines = body.decode("utf-8-sig", errors="replace").splitlines()
                if not lines or lines[0].strip() != "---":
                    continue
                for line in lines[1:]:
                    if line.strip() == "---":
                        break
                    if line.startswith("name:"):
                        key = line[5:].strip().strip("'\"")
                        if key:
                            skills[key].append(raw)
                        break
        except OSError:
            skipped += 1
    def groups(d):
        matches = [v for v in d.values() if len(v)>1]
        return {"count": len(matches), "examples": [g[:4] for g in matches[:limit]]}
    return {"source": source, "paths": len(paths), "excluded": excluded,
            "unreadable_or_links": skipped+len(errors), "docs_by_name":dict(kinds),
            "largest_entry_candidates_bytes": [[n, s] for s,n,k in sorted(docs, reverse=True)
                                                if k != "other"][:limit],
            "root_docs_bytes": {n:s for s,n,k in docs if "/" not in n and k in NAMES},
            "hash_limit_bytes": LIMIT, "identical_documents":groups(copies),
            "local_links_to_verify": {"count":len(unresolved), "examples":unresolved[:limit]},
            "same_skill_name_candidates":groups(skills)}

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, nargs="?", default=Path.cwd())
    parser.add_argument("--limit", type=int, default=10, choices=range(1,51))
    args = parser.parse_args()
    if not args.root.is_dir():
        parser.error("Expected a project directory")
    print(json.dumps(inspect(args.root.resolve(),args.limit), ensure_ascii=False, indent=2))

if __name__ == "__main__":
    main()
