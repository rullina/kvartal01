#!/usr/bin/env python3
"""Create missing Unity .meta files with stable GUIDs.

Without .meta files Unity assigns random GUIDs on first open, breaking references between assets
(scenes, prefabs, Input Actions) on each fresh checkout. Use the MD5 of each repository-relative path
to keep the GUID stable across machines and runs.

Leave existing .meta files unchanged. Skip types for which Unity selects import settings (png, glb, wav, etc.).
Unity creates those .meta files. Whoever imports the asset commits them.

Run from the repository root
    python3 tools/unity-project/gen_meta.py          # Create missing files.
    python3 tools/unity-project/gen_meta.py --check  # Check only. Exit 1 for missing or orphaned files.
    python3 tools/unity-project/gen_meta.py --prune  # Also remove orphaned .meta files.
"""
import hashlib
import os
import sys

ROOTS = [
    "unity/Kvartal01/Assets",
    "unity/Kvartal.Story",
    "unity/Kvartal.Doors",
    "unity/Kvartal.SoundDsp",
]
# Unity does not require a .meta file for a `file:` package root.
PACKAGE_ROOTS = {"unity/Kvartal.Story", "unity/Kvartal.Doors", "unity/Kvartal.SoundDsp"}
SKIP_DIRS = {"bin", "obj", "TestResults", ".dotnet-obj"}

TAIL = "  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
HEAD = "fileFormatVersion: 2\nguid: {guid}\n"

FOLDER = HEAD + "folderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n" + TAIL
MONO = (HEAD + "MonoImporter:\n  externalObjects: {{}}\n  serializedVersion: 2\n  defaultReferences: []\n"
        "  executionOrder: 0\n  icon: {{instanceID: 0}}\n" + TAIL)
ASMDEF = HEAD + "AssemblyDefinitionImporter:\n  externalObjects: {{}}\n" + TAIL
ASMREF = HEAD + "AssemblyDefinitionReferenceImporter:\n  externalObjects: {{}}\n" + TAIL
TEXT = HEAD + "TextScriptImporter:\n  externalObjects: {{}}\n" + TAIL
DEFAULT = HEAD + "DefaultImporter:\n  externalObjects: {{}}\n" + TAIL
NATIVE = HEAD + "NativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: {main}\n" + TAIL
SHADER = (HEAD + "ShaderImporter:\n  externalObjects: {{}}\n  defaultTextures: []\n  nonModifiableTextures: []\n"
          "  preprocessorOverride: 0\n" + TAIL)
SHADER_INC = HEAD + "ShaderIncludeImporter:\n  externalObjects: {{}}\n" + TAIL
PKG = HEAD + "PackageManifestImporter:\n  externalObjects: {{}}\n" + TAIL

# InputActionImporter.cs.meta from com.unity.inputsystem 1.14.2
INPUT_ACTIONS = HEAD + """ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 2
  userData:
  assetBundleName:
  assetBundleVariant:
  script: {{fileID: 11500000, guid: 8404be70184654265930450def6a9037, type: 3}}
  generateWrapperCode: 0
  wrapperCodePath:
  wrapperClassName:
  wrapperCodeNamespace:
"""

BY_EXT = {
    ".inputactions": INPUT_ACTIONS,
    ".cs": MONO,
    ".asmdef": ASMDEF,
    ".asmref": ASMREF,
    ".json": TEXT, ".txt": TEXT, ".md": TEXT, ".xml": TEXT, ".csv": TEXT, ".yaml": TEXT, ".yml": TEXT,
    ".csproj": DEFAULT, ".props": DEFAULT,
    ".shader": SHADER, ".hlsl": SHADER_INC, ".cginc": SHADER_INC, ".compute": DEFAULT,
}
SCENE = HEAD + "DefaultImporter:\n  externalObjects: {{}}\n" + TAIL


def guid_for(rel):
    return hashlib.md5(("kvartal01:" + rel).encode("utf-8")).hexdigest()


def meta_text(rel, path):
    name = os.path.basename(path)
    ext = os.path.splitext(name)[1].lower()
    g = guid_for(rel)
    if os.path.isdir(path):
        return FOLDER.format(guid=g)
    if name == "package.json":
        return PKG.format(guid=g)
    if ext == ".unity":
        return SCENE.format(guid=g)
    if ext in (".asset", ".mat"):
        return NATIVE.format(guid=g, main="11400000" if ext == ".asset" else "2100000")
    tpl = BY_EXT.get(ext)
    return tpl.format(guid=g) if tpl else None


def walk(root_abs, root_rel):
    for dirpath, dirnames, filenames in os.walk(root_abs):
        dirnames[:] = sorted(d for d in dirnames if d not in SKIP_DIRS and not d.startswith(".") and not d.endswith("~"))
        rel_dir = os.path.relpath(dirpath, ".").replace(os.sep, "/")
        if rel_dir not in PACKAGE_ROOTS and rel_dir != "unity/Kvartal01/Assets":
            yield rel_dir, dirpath
        for f in sorted(filenames):
            if f.endswith(".meta") or f.startswith(".") or f.endswith("~"):
                continue
            yield rel_dir + "/" + f, os.path.join(dirpath, f)


def main(argv):
    check = "--check" in argv
    prune = "--prune" in argv
    made, missing, orphans = [], [], []
    for root in ROOTS:
        if not os.path.isdir(root):
            continue
        for rel, path in walk(root, root):
            meta = path + ".meta"
            if os.path.exists(meta):
                continue
            text = meta_text(rel, path)
            if text is None:
                continue
            missing.append(rel)
            if not check:
                with open(meta, "w", encoding="utf-8", newline="\n") as fh:
                    fh.write(text)
                made.append(rel)
    if prune or check:
        for root in ROOTS:
            for dirpath, dirnames, filenames in os.walk(root):
                dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS and not d.startswith(".") and not d.endswith("~")]
                for name in filenames + list(dirnames):
                    if name.endswith(".meta") and not os.path.exists(os.path.join(dirpath, name[:-5])):
                        orphans.append(os.path.join(dirpath, name))
    if prune and not check:
        for o in orphans:
            os.remove(o)
        print("orphaned .meta files removed:", len(orphans))
    if check:
        for o in orphans:
            print("extra .meta:", o)
        for m in missing:
            print("missing .meta:", m)
        return 1 if (missing or orphans) else 0
    print("created .meta files:", len(made))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
