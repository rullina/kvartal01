#!/usr/bin/env python3
"""Пересборка текстур `*_albedo_rough.png` в каналы Unity.

В Godot у таких текстур в RGB цвет, в альфе шероховатость (assets/env/ground.gdshader: rough = ar.a).
Unity ждёт гладкость: smoothness = 1 - roughness.

  urp   -> <имя>_albedo_smooth.png : RGB цвет, A = 255 - шероховатость.
           В материале URP/Lit: Smoothness Source = Albedo Alpha. Импорт: sRGB вкл., Alpha Is Transparency выкл.
  hdrp  -> <имя>_albedo.png (RGB, без альфы) и <имя>_mask.png (Mask Map HDRP):
           R = металличность, G = окклюзия (255), B = маска детали (0), A = гладкость. Импорт: sRGB выкл.

Нормали (`*_normal.jpg`) не трогаем: Godot хранит их в формате OpenGL (Y вверх, `normal_map_invert_y=false`
во всех 373 .import), Unity ждёт то же. Нужно лишь выставить Texture Type = Normal map.

  python3 tools/unity-assets/channels.py [--target urp|hdrp|both] [--out DIR] [--metallic metal=1.0 ...]

Результат в DIR/textures/ (по умолчанию tools/unity-assets/out), в Git не кладём: файлы пересоздаются.
Металличность в Godot задаётся кодом материала, а не текстурой, поэтому по умолчанию 0; --metallic меняет её для HDRP.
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
    Image.fromarray(arr).save(path)  # без optimize: быстро, содержимое то же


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
