#!/usr/bin/env python3
"""Repack `*_albedo_rough.png` texture channels for Unity.

Godot stores colour in RGB and roughness in alpha (rough = ar.a in assets/env/ground.gdshader).
Unity expects smoothness = 1 - roughness.

  urp   -> <name>_albedo_smooth.png with RGB colour and A = 255 - roughness.
           Set URP/Lit Smoothness Source = Albedo Alpha. Import with sRGB on and Alpha Is Transparency off.
  hdrp  -> <name>_albedo.png (RGB only) and <name>_mask.png (HDRP Mask Map).
           R = metallic, G = occlusion (255), B = detail mask (0), A = smoothness. Import the mask with sRGB off.

Leave `*_normal.jpg` unchanged. Godot and Unity both use OpenGL normals (Y up, `normal_map_invert_y=false`
in all 373 .import files). Just set Texture Type = Normal map.

  python3 tools/unity-assets/channels.py [--target urp|hdrp|both] [--out DIR] [--metallic metal=1.0 ...]

Keep regenerated DIR/textures/ files out of Git. DIR defaults to tools/unity-assets/out.
Godot sets metallic in material code, so it defaults to 0 here. Use --metallic to override it for HDRP.
"""
import argparse
import hashlib
import json
import os

from common import REPO, out_dir, rel, write_json

import numpy as np
from PIL import Image

SRC = os.path.join(REPO, "assets", "env", "tex")
SUFFIX = "_albedo_rough.png"


def sources():
    return sorted(f for f in os.listdir(SRC) if f.endswith(SUFFIX))


def load_rgba(path):
    im = Image.open(path)
    if im.mode != "RGBA":
        raise ValueError("%s: ожидался RGBA, а режим %s" % (rel(path), im.mode))
    a = np.asarray(im, dtype=np.uint8)
    if a.ndim != 3 or a.shape[2] != 4:
        raise ValueError("%s: ожидалось 4 канала" % rel(path))
    return a


def save(arr, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(arr).save(path)  # Skip optimize for speed without changing the image content.


def sha(path):
    return hashlib.sha256(open(path, "rb").read()).hexdigest()[:16]


def convert(name, arr, target, metallic, out):
    rgb, rough = arr[..., :3], arr[..., 3]
    smooth = (255 - rough).astype(np.uint8)
    made = []
    if target in ("urp", "both"):
        p = os.path.join(out, "textures", "urp", name + "_albedo_smooth.png")
        save(np.dstack([rgb, smooth]), p)
        made.append(p)
    if target in ("hdrp", "both"):
        p1 = os.path.join(out, "textures", "hdrp", name + "_albedo.png")
        save(np.ascontiguousarray(rgb), p1)
        mask = np.zeros(arr.shape, dtype=np.uint8)
        mask[..., 0] = int(round(255 * metallic))
        mask[..., 1] = 255
        mask[..., 3] = smooth
        p2 = os.path.join(out, "textures", "hdrp", name + "_mask.png")
        save(mask, p2)
        made += [p1, p2]
    return made


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--target", choices=["urp", "hdrp", "both"], default="both")
    ap.add_argument("--out")
    ap.add_argument("--metallic", action="append", default=[], metavar="ИМЯ=0..1")
    args = ap.parse_args()
    metal = {}
    for item in args.metallic:
        k, _, v = item.partition("=")
        metal[k] = min(1.0, max(0.0, float(v)))
    out = out_dir(args.out)
    manifest = {}
    for f in sources():
        name = f[: -len(SUFFIX)]
        arr = load_rgba(os.path.join(SRC, f))
        files = convert(name, arr, args.target, metal.get(name, 0.0), out)
        manifest[name] = {
            "source": "assets/env/tex/" + f,
            "size": [int(arr.shape[1]), int(arr.shape[0])],
            "rough_min_max": [int(arr[..., 3].min()), int(arr[..., 3].max())],
            "metallic": metal.get(name, 0.0),
            "files": {os.path.relpath(p, out).replace(os.sep, "/"): sha(p) for p in files},
        }
    write_json(os.path.join(out, "textures", "manifest.json"), manifest)
    print("текстур: %d, цель: %s, результат: %s" % (len(manifest), args.target, os.path.join(out, "textures")))


if __name__ == "__main__":
    main()
