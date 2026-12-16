#!/usr/bin/env python3
"""Собирает комментарий к PR из снимков «до» (main) и «после» (ветка).

  python3 tools/shots_report.py --base DIR --head DIR --out DIR --repo OWNER/NAME --pr N --sha SHA
         [--branch ci-shots] [--run-url URL] [--artifact-url URL]

В DIR лежат <id>.png и metrics.json, их делает tools/shots.sh. В --out кладёт JPEG-копии
(для публикации в ветку ci-shots), gallery.md (полноразмерная галерея) и comment.md (текст комментария).
Нужен ImageMagick (convert, compare)."""
import argparse
import json
import os
import subprocess
import sys

MARK = "<!-- kvartal-shots -->"
CHANGED = 0.5      # доля изменившихся пикселей (%), с которой снимок считается изменённым; в CI повторный прогон даёт 0,0 %
MS_WARN = 15.0     # рост времени кадра, % (на программном рендере шумит, это только подсказка)
LOAD_WARN = 10.0   # рост вызовов отрисовки / треугольников, %


def load(d):
    p = os.path.join(d, "metrics.json") if d else ""
    if not p or not os.path.isfile(p):
        return None
    with open(p, encoding="utf-8") as f:
        return json.load(f)


def diff_percent(a, b):
    """Процент пикселей, отличающихся больше чем на 5 %."""
    r = subprocess.run(["compare", "-metric", "AE", "-fuzz", "5%", a, b, "null:"], capture_output=True, text=True)
    try:
        n = float(r.stderr.strip().split()[0])
    except (ValueError, IndexError):
        return 100.0
    size = subprocess.run(["identify", "-format", "%[fx:w*h]", a], capture_output=True, text=True).stdout
    return 100.0 * n / float(size)


def jpg(src, dst):
    subprocess.run(["convert", src, "-quality", "84", "-sampling-factor", "4:2:0", "-strip", dst], check=True)


def delta(a, b):
    if a is None or b is None or a == 0:
        return None
    return 100.0 * (b - a) / a


def cell(a, b, fmt="{:.0f}", warn=None):
    """«до → после (+x %)»; если «до» нет, только «после»."""
    if b is None:
        return "—"
    if a is None:
        return fmt.format(b)
    d = delta(a, b)
    s = "%s → %s" % (fmt.format(a), fmt.format(b))
    if d is not None and abs(d) >= 1.0:
        s += " (%+.0f%%)" % d
        if warn is not None and d >= warn:
            s += " ⚠️"
    return s


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base")
    ap.add_argument("--head", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--repo", required=True)
    ap.add_argument("--pr", required=True)
    ap.add_argument("--sha", required=True)
    ap.add_argument("--branch", default="ci-shots")
    ap.add_argument("--run-url", default="")
    ap.add_argument("--artifact-url", default="")
    a = ap.parse_args()

    head = load(a.head)
    base = load(a.base)
    if head is None:
        print("нет metrics.json в --head", file=sys.stderr)
        return 1
    bmap = {p["id"]: p for p in (base or {}).get("points", [])}
    os.makedirs(a.out, exist_ok=True)
    short = a.sha[:7]
    url = "https://github.com/%s/raw/%s/pr-%s/%s" % (a.repo, a.branch, a.pr, short)
    page = "https://github.com/%s/blob/%s/pr-%s/%s/gallery.md" % (a.repo, a.branch, a.pr, short)

    rows, changed, same, new = [], [], [], []
    gallery = ["# Снимки PR #%s, коммит %s\n" % (a.pr, short)]
    for p in head["points"]:
        pid = p["id"]
        hp = os.path.join(a.head, pid + ".png")
        if not os.path.isfile(hp):
            continue
        jpg(hp, os.path.join(a.out, pid + ".jpg"))
        b = bmap.get(pid)
        bp = os.path.join(a.base, pid + ".png") if b else ""
        pct = None
        if b and os.path.isfile(bp):
            jpg(bp, os.path.join(a.out, pid + "_base.jpg"))
            pct = diff_percent(bp, hp)
        else:
            b = None
        gallery.append("## %s (`%s`, %s)\n" % (p["title"], pid, p["src"]))
        if b:
            gallery.append("До (main):\n\n![до](%s_base.jpg)\n\nПосле:\n\n![после](%s.jpg)\n" % (pid, pid))
        else:
            gallery.append("![после](%s.jpg)\n" % pid)
        if b is None:
            new.append(p)
        elif pct is not None and pct >= CHANGED:
            changed.append((p, pct))
        else:
            same.append((p, pct))
        rows.append((p, b))
    with open(os.path.join(a.out, "gallery.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(gallery))

    L = [MARK, "## Снимки и замеры\n"]
    L.append("Коммит `%s`. «До» — main, с которым PR сливается, «после» — результат слияния. Кадр 1024×576, ночь k=0 и утро k=1, как указано в названии точки." % short)
    if base is None:
        L.append("\n> Снимков main для сравнения нет (сборка main не отработала), показано только «после».")
    L.append("")

    def block(p, pct, b):
        t = "**%s** · `%s`" % (p["title"], p["id"])
        if pct is not None:
            t += " · изменено %.1f%% кадра" % pct
        s = [t, ""]
        if b:
            s.append('<img src="%s/%s_base.jpg" width="49%%"> <img src="%s/%s.jpg" width="49%%">' % (url, p["id"], url, p["id"]))
            s.append("\n<sub>слева до, справа после</sub>\n")
        else:
            s.append('<img src="%s/%s.jpg" width="60%%">\n' % (url, p["id"]))
        return "\n".join(s)

    if changed:
        L.append("### Что изменилось в кадре (%d из %d)\n" % (len(changed), len(head["points"])))
        for p, pct in changed:
            L.append(block(p, pct, bmap.get(p["id"])))
    elif base is not None:
        L.append("### В кадрах ничего не изменилось\n\nНи в одной из %d точек разница не дошла до %.1f%% кадра." % (len(head["points"]), CHANGED))
    if new:
        L.append("### Новые точки (для них пока нет «до»)\n")
        for p in new:
            L.append(block(p, None, None))
    if same:
        L.append("<details><summary>Без изменений (%d)</summary>\n" % len(same))
        for p, pct in same:
            L.append(block(p, pct, bmap.get(p["id"])))
        L.append("</details>\n")

    L.append("### Нагрузка в точках\n")
    ratios = sorted(p["ms"] / b["ms"] for p, b in rows if b and b["ms"] and p["ms"])
    speed = ratios[len(ratios) // 2] if ratios else 1.0   # «до» и «после» снимали разные раннеры: убираем общий сдвиг скорости
    L.append("| Точка | Кадр после, мс (FPS)* | Вызовы отрисовки | Треугольники | Видеопамять, МБ | Память, МБ |")
    L.append("|---|---|---|---|---|---|")
    for p, b in rows:
        fps = 1000.0 / p["ms"] if p["ms"] else 0
        ms = "%.0f" % p["ms"]
        if b and b["ms"] and p["ms"]:
            rel = 100.0 * (p["ms"] / b["ms"] / speed - 1.0)
            if abs(rel) >= 10.0:
                ms += " (%+.0f%%%s)" % (rel, " ⚠️" if rel >= MS_WARN else "")
        L.append("| %s | %s (%.1f) | %s | %s | %s | %s |" % (
            p["title"], ms, fps,
            cell(b["draws"] if b else None, p["draws"], "{:,.0f}", LOAD_WARN),
            cell(b["prims"] if b else None, p["prims"], "{:,.0f}", LOAD_WARN),
            cell(b["vram_mb"] if b else None, p["vram_mb"], "{:.0f}", LOAD_WARN),
            cell(b["mem_mb"] if b else None, p["mem_mb"], "{:.0f}", LOAD_WARN)))
    L.append("")
    L.append("\\* Рендер без видеокарты (%s, процессор в облаке). Абсолютные мс и FPS ничего не говорят о реальной машине, "
             "и «до» с «после» снимали разные машины, поэтому изменение мс показано относительно медианы по всем точкам (поправка ×%.2f) и только если оно больше 10%%. "
             "Смотри на вызовы, треугольники и память, а мс считай подсказкой. "
             "⚠️ — рост больше %.0f%% по мс или %.0f%% по нагрузке на отрисовку." % (head.get("adapter", "?"), speed, MS_WARN, LOAD_WARN))
    L.append("")
    links = ["[галерея в полный размер](%s)" % page]
    if a.artifact_url:
        links.append("[PNG и metrics.json](%s)" % a.artifact_url)
    if a.run_url:
        links.append("[запуск](%s)" % a.run_url)
    L.append("Ещё: " + " · ".join(links))
    L.append("\n<sub>Не проверено: Windows, реальная видеокарта, звук. Как добавить свою точку: раздел «Снимки» в AGENTS.md.</sub>")
    with open(os.path.join(a.out, "comment.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(L) + "\n")
    print("changed=%d same=%d new=%d" % (len(changed), len(same), len(new)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
