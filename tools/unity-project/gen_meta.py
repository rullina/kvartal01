#!/usr/bin/env python3
"""Создаёт недостающие .meta для файлов Unity-проекта с постоянными GUID.

Зачем: без .meta Unity выдумает случайные GUID при первом открытии, и любые ссылки между ассетами
(сцены, префабы, Input Actions) рвутся при каждой новой выгрузке. GUID здесь = md5 от пути файла
относительно корня репозитория, поэтому одинаков на всех машинах и при повторном запуске.

Что НЕ делает: не трогает существующие .meta; не создаёт .meta для типов, настройки импорта которых
Unity подбирает сам (png, glb, wav и т. д.): их Unity создаст сам, и коммитит их тот, кто импортирует ассет.

Запуск из корня репозитория:
    python3 tools/unity-project/gen_meta.py          # создать недостающие
    python3 tools/unity-project/gen_meta.py --check  # только проверить, код 1 если чего-то не хватает
    python3 tools/unity-project/gen_meta.py --prune  # заодно удалить .meta, у которых нет файла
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
# Корень пакета `file:` метафайла не имеет: Unity его не просит.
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

# InputActionImporter.cs.meta из com.unity.inputsystem 1.14.2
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
        print("удалено .meta без файла:", len(orphans))
    if check:
        for o in orphans:
            print("лишний .meta:", o)
        for m in missing:
            print("нет .meta:", m)
        return 1 if (missing or orphans) else 0
    print("создано .meta:", len(made))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
