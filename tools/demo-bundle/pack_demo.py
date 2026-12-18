#!/usr/bin/env python3
"""Bundle two pinned standalone Unity Windows players, without extracting or running them."""
import argparse
from contextlib import ExitStack
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import sys
import tempfile
import unicodedata
import zipfile


SOURCES = (
    dict(folder="Courtyard", exe="Courtyard.exe", artifact_id="17190269036", run_id="50214891248",
         bytes=56416454, repository="rullina/kvartal01",
         artifact_url="https://github.com/rullina/kvartal01/actions/runs/50214891248/artifacts/17190269036",
         source_sha="f8348228254f807c1be8c6aa93f1c867bae4c8fa",
         sha256="bf2ada2f6ab5d0d303dc69806f6ef0bbfdb2b7cbd007d0a8298160a8f3b316f3"),
    dict(folder="Niva", exe="NivaPilot.exe", artifact_id="17246345181", run_id="50337507153",
         bytes=84881071, repository="rullina/kvartal01",
         artifact_url="https://github.com/rullina/kvartal01/actions/runs/50337507153/artifacts/17246345181",
         source_sha="1603141438e313a6d1c62eb23465a8b1366bf470",
         sha256="e264ee7c99b6147a623042efdf5dde7073eb82255ef2ebd94e240e83100e2f55"),
)
BLOCK = 1024 * 1024
RESERVED = {"CON", "PRN", "AUX", "NUL", "CLOCK$", "CONIN$", "CONOUT$"} | {
    prefix + str(i) for prefix in ("COM", "LPT") for i in range(10)
}


def validate_name(name):
    """Treat member names as relative Windows paths with forward slashes only."""
    stripped = name[:-1] if name.endswith("/") else name
    for part in stripped.split("/"):
        norm = unicodedata.normalize("NFKC", part)
        if (not norm or norm in (".", "..") or norm.endswith((".", " "))
                or re.search(r'[<>:"/\\|?*\x00-\x1f\x7f]', norm)
                or norm.split(".")[0].rstrip(" ").upper() in RESERVED
                or re.search(r"~\d+(?:\.|$)", norm)
                or len(part.encode("utf-16-le")) // 2 > 255):
            raise ValueError(f"unsafe Windows ZIP path: {name!r}")
    return stripped


def validate_info(info):
    name = validate_name(info.orig_filename)
    mode = stat.S_IFMT(info.external_attr >> 16)
    if (info.flag_bits & 1 or info.external_attr & 0x400 or
            mode not in (0, stat.S_IFREG, stat.S_IFDIR) or
            mode and (mode == stat.S_IFDIR) != info.is_dir() or
            info.is_dir() and info.file_size):
        raise ValueError(f"unsupported member type: {name!r}")
    return name


def validate_members(infos, source):
    if len(infos) > 50000 or sum(i.file_size for i in infos) > 4 * 1024**3:
        raise ValueError("archive exceeds file count or size limit")
    paths, explicit, records = {}, set(), []
    for info in infos:
        name = validate_info(info)
        parts = name.split("/")
        for n in range(1, len(parts) + 1):
            partial = "/".join(parts[:n])
            key = unicodedata.normalize("NFKC", partial).casefold()
            value = (partial, n < len(parts) or info.is_dir())
            if key in paths and paths[key] != value:
                raise ValueError(f"case or file/directory collision: {partial}")
            paths[key] = value
        if key in explicit:
            raise ValueError(f"duplicate archive entry: {name}")
        explicit.add(key)
        records.append((name, info))
    exe = source["exe"]
    roots = [n for n, i in records if not i.is_dir() and n.split("/")[-1] == exe]
    if len(roots) != 1:
        raise ValueError(f"expected exactly one {exe}")
    prefix = roots[0][:-len(exe)]
    members = []
    for name, info in records:
        if info.is_dir() and prefix.startswith(name + "/"):
            continue  # explicit wrapper ancestors; wrapper itself is replaced by folder
        if not name.startswith(prefix):
            raise ValueError(f"member outside standalone player tree: {name}")
        members.append((name[len(prefix):], info))
    files = {name: info.file_size for name, info in members if not info.is_dir()}
    data = exe[:-4] + "_Data/"
    if not (files.get(exe) and files.get("UnityPlayer.dll")
            and any(n.startswith(data) and size > 0 for n, size in files.items())):
        raise ValueError(f"incomplete Unity player: {exe}, DLL or Data files missing")
    return sorted(members, key=lambda x: x[0])


def zip_info(name, directory=False):
    info = zipfile.ZipInfo(name + "/" if directory else name, (1980, 1, 1, 0, 0, 0))
    info.create_system = 3
    info.external_attr = ((stat.S_IFDIR | 0o755) << 16 | 0x10 if directory
                          else (stat.S_IFREG | 0o644) << 16)
    info.compress_type = zipfile.ZIP_STORED if directory else zipfile.ZIP_DEFLATED
    return info


def stream_digest(reader, writer=None):
    total = 0
    digest = hashlib.sha256()
    for block in iter(lambda: reader.read(BLOCK), b""):
        digest.update(block)
        total += len(block)
        if writer is not None:
            writer.write(block)
    return total, digest.hexdigest()


def pack_bundle(courtyard, niva, output, sources=SOURCES, templates=None):
    output = Path(output)
    templates = Path(templates) if templates else Path(__file__).parent
    template_paths = [templates / n for n in ("Start-Demo.cmd", "README.md")]
    paths = [Path(courtyard), Path(niva)]
    for p in paths + template_paths:
        if p.resolve() == output.resolve() or output.exists() and p.samefile(output):
            raise ValueError("output must not replace an input")
    if len(sources) != 2 or [(s["folder"], s["exe"]) for s in sources] != [
            ("Courtyard", "Courtyard.exe"), ("Niva", "NivaPilot.exe")]:
        raise ValueError("expected separate Courtyard and Niva source specifications")
    manifest = {"schema": 1, "sources": [], "files": []}
    tmp_path = None
    try:
        with ExitStack() as stack:
            players = []
            for p, source in zip(paths, sources):
                raw = stack.enter_context(p.open("rb"))
                size, checksum = stream_digest(raw)
                if checksum != source["sha256"] or source.get("bytes", size) != size:
                    raise ValueError(f"{source['folder']}: input SHA-256 or size mismatch")
                raw.seek(0)
                archive = stack.enter_context(zipfile.ZipFile(raw))
                entries = validate_members(archive.infolist(), source)
                players.append((source["folder"], archive, entries))
                manifest["sources"].append(dict(source, bytes=size))
            texts = [(p.name, p.read_bytes()) for p in template_paths]
            with tempfile.NamedTemporaryFile(dir=output.parent, delete=False) as tmp:
                tmp_path = Path(tmp.name)
            with zipfile.ZipFile(tmp_path, "w") as out:
                for folder, archive, entries in players:
                    for rel, member in entries:
                        name = folder + "/" + rel
                        if member.is_dir():
                            out.writestr(zip_info(name, True), b"")
                            continue
                        with archive.open(member) as reader, out.open(zip_info(name), "w") as dest:
                            size, checksum = stream_digest(reader, dest)
                        if size != member.file_size:
                            raise ValueError(f"incomplete file: {rel}")
                        manifest["files"].append(dict(path=name, bytes=size, sha256=checksum))
                for name, data in texts:
                    out.writestr(zip_info(name), data)
                    manifest["files"].append(dict(path=name, bytes=len(data),
                                                  sha256=hashlib.sha256(data).hexdigest()))
                manifest["files"].sort(key=lambda row: row["path"])
                out.writestr(zip_info("manifest.json"), (json.dumps(manifest, indent=2,
                              sort_keys=True, ensure_ascii=False) + "\n").encode("utf-8"))
        os.replace(tmp_path, output)
        tmp_path = None
    finally:
        if tmp_path is not None:
            tmp_path.unlink(missing_ok=True)
    return manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--courtyard", type=Path, required=True, help="pinned Courtyard artifact ZIP")
    parser.add_argument("--niva", type=Path, required=True, help="pinned NivaPilot artifact ZIP")
    parser.add_argument("--output", type=Path, required=True, help="destination ZIP")
    args = parser.parse_args()
    try:
        manifest = pack_bundle(args.courtyard, args.niva, args.output)
    except (OSError, ValueError, RuntimeError, zipfile.BadZipFile) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1
    print(f"OK: {args.output} ({len(manifest['files'])} files plus manifest; no EXE executed)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
