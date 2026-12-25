#!/usr/bin/env python3
"""Report on assets/ and audio/ files for the Unity migration.

List sizes by directory and format, files over 50 MB (AGENTS.md), formats Unity cannot read
(.res, .gdshader, .tres), textures with non-power-of-two dimensions or dimensions over 4096,
WAV sample rates and channels, and missing files referenced by .gltf.

  python3 tools/unity-assets/report.py [--out DIR] [--strict]

Write DIR/report.md and DIR/report.json. DIR defaults to tools/unity-assets/out/.
With --strict, exit 1 for any file over 50 MB or any reference to a missing file.
"""
import argparse
import collections
import json
import os
import wave

from common import LIMIT_BYTES, REPO, mb, out_dir, walk, write_json, write_text

try:
    from PIL import Image
except ImportError:  # Skip texture dimensions without Pillow.
    Image = None

# Extension -> (kind, Unity import method)
KINDS = {
    ".glb": ("model", "glTFast (ScriptedImporter), see glb_report.py"),
    ".gltf": ("model", "glTFast with adjacent .bin and textures"),
    ".fbx": ("model", "ModelImporter, Humanoid (Rocketbox), see rocketbox.py"),
    ".png": ("texture", "TextureImporter"),
    ".jpg": ("texture", "TextureImporter"),
    ".jpeg": ("texture", "TextureImporter"),
    ".tga": ("texture", "TextureImporter"),
    ".hdr": ("hdri", "TextureImporter (Cube/Panorama) or HDRI Sky"),
    ".wav": ("audio", "AudioImporter"),
    ".mp3": ("audio", "AudioImporter"),
    ".ogg": ("audio", "AudioImporter"),
    ".bin": ("buffer", "part of .gltf, imported with it"),
    ".res": ("godot-only", "Godot binary resource, export clips with godot/export_clips.gd"),
    ".tres": ("godot-only", "Godot navigation mesh, rebuild in Unity instead of importing"),
    ".gdshader": ("godot-only", "Godot shader, rewrite manually in Shader Graph/HLSL"),
    ".gdshaderinc": ("godot-only", "Godot shader, rewrite manually in Shader Graph/HLSL"),
}
# These non-texture files need no manual Unity import. Classify other unrecognized formats as unknown.


def texture_info(path):
    if Image is None:
        return {}
    try:
        with Image.open(os.path.join(REPO, path)) as im:
            w, h = im.size
            return {"w": w, "h": h, "mode": im.mode}
    except Exception as e:  # Report corrupt files too.
        return {"error": str(e)[:80]}


def wav_info(path):
    try:
        with wave.open(os.path.join(REPO, path), "rb") as w:
            return {"rate": w.getframerate(), "ch": w.getnchannels(), "bits": w.getsampwidth() * 8}
    except Exception as e:  # Flag float WAVs and similar formats even when Unity can read them.
        return {"note": "wave read failed: " + str(e)[:60]}


def pow2(n):
    return n > 0 and n & (n - 1) == 0


def gltf_missing(path):
    """Find files referenced by .gltf but missing on disk."""
    full = os.path.join(REPO, path)
    try:
        data = json.load(open(full, encoding="utf-8"))
    except Exception as e:
        return ["parse failed: " + str(e)[:60]]
    base = os.path.dirname(full)
    uris = [b.get("uri") for b in data.get("buffers", [])] + [i.get("uri") for i in data.get("images", [])]
    return [u for u in uris if u and not u.startswith("data:") and not os.path.exists(os.path.join(base, u))]


def build():
    files = []
    for path, size in walk():
        ext = os.path.splitext(path)[1].lower()
        kind, how = KINDS.get(ext, ("unknown", "unrecognized"))
        f = {"path": path, "size": size, "ext": ext, "kind": kind, "unity": how, "notes": []}
        if size > LIMIT_BYTES:
            f["notes"].append("over 50 MB")
        if kind in ("texture", "hdri") and ext != ".hdr":
            info = texture_info(path)
            f.update(info)
            if "w" in info:
                if not (pow2(info["w"]) and pow2(info["h"])):
                    f["notes"].append("non-power-of-two (%dx%d), no compression or mipmaps by default" % (info["w"], info["h"]))
                if max(info["w"], info["h"]) > 4096:
                    f["notes"].append("over 4096, adjust Max Size")
            if "error" in info:
                f["notes"].append("failed to open: " + info["error"])
        if ext == ".wav":
            info = wav_info(path)
            f.update(info)
            if "note" in info:
                f["notes"].append(info["note"])
        if ext == ".gltf":
            miss = gltf_missing(path)
            if miss:
                f["notes"].append("missing files: " + ", ".join(miss))
        if kind == "unknown":
            f["notes"].append("unknown format")
        if kind == "godot-only":
            f["notes"].append("Unity cannot import directly")
        files.append(f)
    return files


def summarize(files):
    by_dir = collections.OrderedDict()
    by_kind = collections.OrderedDict()
    for f in files:
        top = "/".join(f["path"].split("/")[:2])
        d = by_dir.setdefault(top, {"files": 0, "bytes": 0})
        d["files"] += 1
        d["bytes"] += f["size"]
        k = by_kind.setdefault(f["kind"], {"files": 0, "bytes": 0})
        k["files"] += 1
        k["bytes"] += f["size"]
    return by_dir, by_kind


def render(files, by_dir, by_kind):
    big = [f for f in files if f["size"] > LIMIT_BYTES]
    godot_only = [f for f in files if f["kind"] == "godot-only"]
    unknown = [f for f in files if f["kind"] == "unknown"]
    noted = [f for f in files if f["notes"] and f["kind"] not in ("godot-only", "unknown") and f["size"] <= LIMIT_BYTES]
    top = sorted(files, key=lambda f: -f["size"])[:10]
    total = sum(f["size"] for f in files)
    L = ["# Unity asset report", "",
         "Generated for rullina/kvartal01 by `tools/unity-assets/report.py` (U-02). Counts exclude `.import` and `.uid` files.", "",
         "Files: %d, %s MB. Over 50 MB: %d." % (len(files), mb(total), len(big)), "",
         "## By folder", "", "| Folder | Files | MB |", "|---|---|---|"]
    for k, v in sorted(by_dir.items()):
        L.append("| `%s` | %d | %s |" % (k, v["files"], mb(v["bytes"])))
    L += ["", "## By type", "", "| Type | Files | MB |", "|---|---|---|"]
    for k, v in sorted(by_kind.items()):
        L.append("| %s | %d | %s |" % (k, v["files"], mb(v["bytes"])))
    L += ["", "## Largest files", "", "| File | MB |", "|---|---|"]
    for f in top:
        L.append("| `%s` | %s |" % (f["path"], mb(f["size"])))
    L += ["", "## Files over 50 MB", ""]
    L += ["- `%s` (%s MB)" % (f["path"], mb(f["size"])) for f in big] or ["None."]
    L += ["", "## Files Unity cannot import directly", ""]
    L += ["- `%s`: %s" % (f["path"], f["unity"]) for f in godot_only] or ["None."]
    L += ["", "## Unknown formats", ""]
    L += ["- `%s`" % f["path"] for f in unknown] or ["None."]
    L += ["", "## File notes", ""]
    L += ["- `%s`: %s" % (f["path"], "; ".join(f["notes"])) for f in noted] or ["None."]
    L.append("")
    return "\n".join(L)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out", help="output directory (default tools/unity-assets/out)")
    ap.add_argument("--strict", action="store_true", help="exit 1 for any file over 50 MB or reference to a missing file")
    args = ap.parse_args()
    files = build()
    by_dir, by_kind = summarize(files)
    out = out_dir(args.out)
    write_json(os.path.join(out, "report.json"), {"by_dir": by_dir, "by_kind": by_kind, "files": files})
    write_text(os.path.join(out, "report.md"), render(files, by_dir, by_kind))
    bad = [f for f in files if f["size"] > LIMIT_BYTES or any(n.startswith("missing files") for n in f["notes"])]
    print("files: %d, over 50 MB or broken links: %d, report: %s" % (len(files), len(bad), out))
    return 1 if (args.strict and bad) else 0


if __name__ == "__main__":
    raise SystemExit(main())
