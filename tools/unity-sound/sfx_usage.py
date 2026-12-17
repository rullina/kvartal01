#!/usr/bin/env python3
"""U-70: сколько раз и откуда вызывается каждый метод автозагрузки Sfx в scripts/ и tests/.

  python3 tools/unity-sound/sfx_usage.py > unity/Kvartal01/Assets/Kvartal/Sound/Data/sfx_usage.json

Тест Tests~/Sound сверяет, что контракт ISfx покрывает каждый найденный вызов.
Считаются только обращения вида `Sfx.имя` (как метод или как поле).
"""
import collections
import json
import os
import re

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PAT = re.compile(r"\bSfx\.([A-Za-z_][A-Za-z0-9_]*)")
calls = collections.Counter()
files = collections.defaultdict(set)
for root in ("scripts", "tests"):
    for dirpath, dirnames, filenames in os.walk(os.path.join(REPO, root)):
        dirnames.sort()
        for name in sorted(filenames):
            if not name.endswith(".gd"):
                continue
            path = os.path.join(dirpath, name)
            rel = os.path.relpath(path, REPO).replace(os.sep, "/")
            with open(path, encoding="utf-8") as f:
                for line in f:
                    code = line.split("#", 1)[0]  # комментарии не считаем
                    for m in PAT.finditer(code):
                        calls[m.group(1)] += 1
                        files[m.group(1)].add(rel)
out = {
    "note": "Обращения Sfx.* в scripts/ и tests/ (без комментариев). Создано tools/unity-sound/sfx_usage.py.",
    "total_calls": sum(calls.values()),
    "files": len(set().union(*files.values())) if files else 0,
    "methods": [{"name": k, "calls": calls[k], "files": len(files[k])} for k in sorted(calls)],
}
print(json.dumps(out, ensure_ascii=False, indent=1, sort_keys=True))
