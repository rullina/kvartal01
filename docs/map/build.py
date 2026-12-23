#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Собирает офлайн-Атлас, отдельный каталог и справку для GitHub.

  python3 docs/map/build.py           пересобрать HTML
  python3 docs/map/build.py --check   проверить, что HTML и справка актуальны

Код отрисовки живёт в самом HTML; data.py задаёт только данные.
"""
import json, re, sys, os
from base64 import b64encode
from pathlib import Path
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import data  # noqa: E402
from build_ideas import catalogue, markdown, validate as validate_design  # noqa: E402
from build_worlds import load_worlds, validate  # noqa: E402, F401

HTML = Path(HERE) / 'kvartal01-map.html'
BLOCK = re.compile(r'(<script type="application/json" id="map-data">)(.*?)(</script>)', re.S)
WORLDS = re.compile(r'(<script type="application/json" id="atlas-worlds">)(.*?)(</script>)', re.S)
ROUTE = re.compile(r'(<script type="application/json" id="route-art">)(.*?)(</script>)', re.S)
MASCOTS = re.compile(r'(<script type="application/json" id="live-mascots">)(.*?)(</script>)', re.S)



def standalone(design):
    return """<!doctype html>
<html lang="ru"><meta charset="utf-8"><title>Замысел · Квартал 01</title>
<style>body{background:#0d1421;margin:0}</style>
<body><main id="design-view"></main>
<template id="design-template">""" + catalogue(design) + r"""</template>
<script>
const root=document.getElementById('design-view').attachShadow({mode:'open'});
root.append(document.getElementById('design-template').content.cloneNode(true));
const source=root.getElementById('design-script');
const script=document.createElement('script');
script.textContent=source.textContent;
source.replaceWith(script);
function openPriority(){
 const priority=/^#zamysel\/(P[0-3])$/.exec(location.hash);
 root.host.dispatchEvent(new CustomEvent('design-open',{detail:priority?.[1]||''}));
}
addEventListener('hashchange',openPriority);
openPriority();
</script></body></html>
"""


def render(D):
    return json.dumps(D, ensure_ascii=False, allow_nan=False).replace('<', '\\u003c')


def outputs():
    try:
        worlds = load_worlds(Path(HERE), data.DATA)
    except (TypeError, ValueError) as error:
        raise SystemExit(f'ОШИБКА: {error}') from error
    errs = []
    page = HTML.read_text(encoding='utf8')
    for pattern, name in ((BLOCK, 'map-data'), (WORLDS, 'atlas-worlds'), (MASCOTS, 'live-mascots'),
                          (ROUTE, 'route-art')):
        if len(pattern.findall(page)) != 1:
            errs.append(f'в HTML нужен один блок {name}')
    if errs:
        raise SystemExit('\n'.join('ОШИБКА: ' + e for e in errs))
    for start, end, source in (
        ('<style id="studio-css">', '</style>', 'scene.css'),
        ('<!-- studio-start -->', '<!-- studio-end -->', 'scene.html'),
        ('<script id="studio-code">', '</script>', 'scene.js'),
        ('<script type="application/json" id="studio-stills">', '</script>', 'stills.json'),
        ('<script type="application/json" id="studio-models">', '</script>', 'models.json'),
    ):
        if page.count(start) != 1:
            raise SystemExit(f'Нужен один блок {start}')
        left, rest = page.split(start)
        _, right = rest.split(end, 1)
        contents = (HTML.parent / 'studio' / source).read_text(encoding='utf8')
        page = left + start + '\n' + contents + end + right
    design = json.loads(HTML.with_name('ideas.json').read_text(encoding='utf8'))
    validate_design(design)
    page = BLOCK.sub(lambda m: m[1] + render(data.DATA) + m[3], page)
    page = WORLDS.sub(lambda m: m[1] + render(worlds) + m[3], page)
    art = {
        name: 'data:image/webp;base64,' + b64encode(HTML.with_name('route-' + name + '.webp').read_bytes()).decode('ascii')
        for name in ('yard', 'phys', 'feel')
    }
    for font in ('manrope', 'oswald'):
        path = HTML.with_name(font + '.woff2')
        art[font] = 'data:font/woff2;base64,' + b64encode(path.read_bytes()).decode('ascii')
        art[font + '-license'] = HTML.with_name(font + '-LICENSE.txt').read_text(encoding='utf8')
    page = ROUTE.sub(lambda m: m[1] + render(art) + m[3], page)
    mascots = {
        'names': json.loads(HTML.with_name('live-mascots.json').read_text(encoding='utf8')),
        'image': 'data:image/webp;base64,' + b64encode(HTML.with_name('live-mascots.webp').read_bytes()).decode('ascii'),
    }
    page = MASCOTS.sub(lambda m: m[1] + render(mascots) + m[3], page)
    return {HTML: page, HTML.with_name('ideas.md'): markdown(design),
            HTML.with_name('ideas.html'): standalone(design)}


def main(check=False):
    for file, content in outputs().items():
        if check:
            if not file.exists() or file.read_text(encoding='utf8') != content:
                raise SystemExit(f'{file.name} устарел. Запустите python3 docs/map/build.py')
        else:
            file.write_text(content, encoding='utf8')
    print('Атлас и Замысел в порядке:' if check else 'Атлас и Замысел собраны:',
          len(data.DATA['nodes']), 'узлов')
    return 0


if __name__ == '__main__':
    sys.exit(main('--check' in sys.argv))
