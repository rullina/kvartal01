"""Repository root, file traversal and output helpers for tools/unity-assets."""
import json
import os
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ROOTS = ("assets", "audio")
LIMIT_BYTES = 50 * 1024 * 1024  # AGENTS.md limits each file to 50 MB.
SERVICE_EXT = {".import", ".uid"}  # Exclude Godot metadata from the Unity port.


def rel(path):
    return os.path.relpath(path, REPO).replace(os.sep, "/")


def walk(roots=ROOTS, include_service=False):
    """Yield (relative path, size) for files under roots in stable order."""
    for root in roots:
        base = os.path.join(REPO, root)
        for dirpath, dirnames, filenames in os.walk(base):
            dirnames.sort()
            for name in sorted(filenames):
                ext = os.path.splitext(name)[1].lower()
                if ext in SERVICE_EXT and not include_service:
                    continue
                full = os.path.join(dirpath, name)
                yield rel(full), os.path.getsize(full)


def out_dir(arg):
    path = os.path.abspath(arg or os.path.join(os.path.dirname(__file__), "out"))
    os.makedirs(path, exist_ok=True)
    return path


def write_json(path, data):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=1, sort_keys=True)
        f.write("\n")


def write_text(path, text):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def mb(n):
    return "%.1f" % (n / 1048576.0)


def fail(msg):
    print(msg, file=sys.stderr)
    sys.exit(2)
