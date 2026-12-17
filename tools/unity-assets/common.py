"""Общее для скриптов tools/unity-assets: корень репозитория, обход файлов, вывод."""
import json
import os
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ROOTS = ("assets", "audio")
LIMIT_BYTES = 50 * 1024 * 1024  # правило AGENTS.md: максимум 50 МБ на файл
SERVICE_EXT = {".import", ".uid"}  # служебные файлы Godot, в Unity не переносятся


def rel(path):
    return os.path.relpath(path, REPO).replace(os.sep, "/")


def walk(roots=ROOTS, include_service=False):
    """Все файлы под roots в стабильном порядке: (относительный путь, размер)."""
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
