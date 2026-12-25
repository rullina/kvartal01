#!/usr/bin/env python3
"""List GLB/glTF files, KHR extensions and Unity import recommendations for glTFast.

Read only the JSON section without Pillow or Godot. Report used and required extensions, materials that use them,
counts of meshes, skins, animations and textures, and embedded images.

  python3 tools/unity-assets/glb_report.py [--out DIR] [--strict]

Write DIR/glb.md and DIR/glb.json. With --strict, exit 1 if a required extension lacks a support note.
glTFast support notes come from documentation. Unity was unavailable in the cloud for verification.
U-30, U-40 and U-50 still need to test real models.
"""
import argparse
import json
import os
import struct

from common import REPO, mb, out_dir, rel, walk, write_json, write_text

NOTES = {
    "KHR_materials_specular": (
        "Dielectric highlights (specularFactor/Color) have little effect. If this glTFast version ignores "
        "the extension, base color and roughness still work. Check on the model."
    ),
    "KHR_materials_transmission": (
        "Glass/transparency without alpha (UAZ). Enable Opaque Texture in URP or Refraction in HDRP. "
        "If the result looks wrong, manually assign a Transparent material to the glass."
    ),
    "KHR_materials_pbrSpecularGlossiness": (
        "Legacy extension (pkm, fp_pistol). Re-export as metallic-roughness "
        "with Blender glTF 2.0 or verify support in your glTFast version "
        "to avoid losing color and smoothness."
    ),
}


def read_gltf(path):
    """Return glTF JSON, binary chunk sizes for .glb and embedded images."""
    full = os.path.join(REPO, path)
    with open(full, "rb") as f:
        head = f.read(12)
        if head[:4] == b"glTF":
            clen, ctype = struct.unpack("<II", f.read(8))
            if ctype != 0x4E4F534A:
                raise ValueError("first chunk is not JSON")
            return json.loads(f.read(clen)), True
    return json.load(open(full, encoding="utf-8")), False


def describe(path):
    j, binary = read_gltf(path)
    used = j.get("extensionsUsed", [])
    required = j.get("extensionsRequired", [])
    per_mat = {}
    for m in j.get("materials", []):
        for ext in m.get("extensions", {}):
            per_mat.setdefault(ext, []).append(m.get("name", "?"))
    images = j.get("images", [])
    embedded = sum(1 for i in images if "bufferView" in i)
    return {
        "path": path,
        "size": os.path.getsize(os.path.join(REPO, path)),
        "binary": binary,
        "generator": j.get("asset", {}).get("generator", ""),
        "extensionsUsed": used,
        "extensionsRequired": required,
        "materials_by_extension": per_mat,
        "counts": {
            "meshes": len(j.get("meshes", [])),
            "materials": len(j.get("materials", [])),
            "textures": len(j.get("textures", [])),
            "images": len(images),
            "embedded_images": embedded,
            "skins": len(j.get("skins", [])),
            "animations": len(j.get("animations", [])),
            "animation_names": [a.get("name", "") for a in j.get("animations", [])],
        },
    }


def render(items):
    exts = {}
    for it in items:
        for e in it["extensionsUsed"]:
            exts.setdefault(e, []).append(it["path"])
    L = ["# GLB/glTF extensions and contents", "",
         "Generated for rullina/kvartal01 by `tools/unity-assets/glb_report.py` (U-02). glTFast support remains unverified in Unity.", "",
         "Files: %d, using extensions: %d." % (len(items), sum(1 for i in items if i["extensionsUsed"])), "",
         "## Extensions", ""]
    if not exts:
        L.append("None.")
    for e in sorted(exts):
        L.append("### `%s` (%d files)" % (e, len(exts[e])))
        L.append("")
        L.append(NOTES.get(e, "No support note. Check manually."))
        L.append("")
        L += ["- `%s`" % p for p in exts[e]]
        L.append("")
    req = [(i["path"], e) for i in items for e in i["extensionsRequired"]]
    if req:
        L += ["## Required extensions", "",
              "Test these models in Unity first. Loaders reject the entire file if they lack a required extension.", ""]
        L += ["- `%s`: `%s`" % r for r in req]
        L.append("")
    L += ["## Files", "",
          "| File | MB | Extensions | required | Meshes | Materials | Skins | Animations | Embedded images |",
          "|---|---|---|---|---|---|---|---|---|"]
    for it in items:
        c = it["counts"]
        L.append("| `%s` | %s | %s | %s | %d | %d | %d | %d | %d |" % (
            it["path"], mb(it["size"]),
            ", ".join(e.replace("KHR_materials_", "") for e in it["extensionsUsed"]) or "—",
            ", ".join(it["extensionsRequired"]) or "—",
            c["meshes"], c["materials"], c["skins"], c["animations"], c["embedded_images"]))
    anim = [i for i in items if i["counts"]["animations"]]
    L += ["", "## Embedded GLB animations (clips in Unity)", ""]
    for it in anim:
        L.append("- `%s`: %s" % (it["path"], ", ".join(it["counts"]["animation_names"])))
    if not anim:
        L.append("None.")
    L.append("")
    return "\n".join(L)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out")
    ap.add_argument("--strict", action="store_true")
    args = ap.parse_args()
    items = []
    errors = []
    for path, _ in walk():
        if os.path.splitext(path)[1].lower() in (".glb", ".gltf"):
            try:
                items.append(describe(path))
            except Exception as e:
                errors.append("%s: %s" % (path, e))
    out = out_dir(args.out)
    write_json(os.path.join(out, "glb.json"), {"files": items, "errors": errors})
    write_text(os.path.join(out, "glb.md"), render(items) + ("\n## Read errors\n\n" + "\n".join("- " + e for e in errors) + "\n" if errors else ""))
    unknown_required = [(i["path"], e) for i in items for e in i["extensionsRequired"] if e not in NOTES]
    print("files: %d, read errors: %d, required extensions without notes: %d, output: %s" % (len(items), len(errors), len(unknown_required), out))
    return 1 if (errors or (args.strict and unknown_required)) else 0


if __name__ == "__main__":
    raise SystemExit(main())
