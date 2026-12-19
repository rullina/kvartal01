#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Собирает офлайн-Атлас с Замыслом и справку для GitHub.

  python3 docs/map/build.py           пересобрать HTML
  python3 docs/map/build.py --check   проверить, что HTML и справка актуальны

Код отрисовки живёт в самом HTML; data.py задаёт только данные.
"""
import json, re, sys, os
from pathlib import Path
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import data  # noqa: E402
from build_ideas import catalogue, markdown, validate as validate_design  # noqa: E402

HTML = Path(HERE) / 'kvartal01-map.html'
IDEAS = HTML.with_name('ideas.json')
BLOCK = re.compile(r'(<script type="application/json" id="map-data">)(.*?)(</script>)', re.S)
DESIGN = re.compile(r'(<template id="design-template">)(.*?)(</template>)', re.S)
LEGACY = '''<!doctype html>
<html lang="ru"><meta charset="utf-8"><title>Замысел · Квартал 01</title>
<meta http-equiv="refresh" content="0;url=kvartal01-map.html#zamysel">
<a href="kvartal01-map.html#zamysel">Открыть Замысел</a>
</html>
'''


def validate(D):
    errs = []
    st = D['statuses']
    fams = {f['id'] for f in D['families']}
    ids = [n['id'] for n in D['nodes']]
    if len(ids) != len(set(ids)):
        errs.append('повторяются id: ' + ', '.join(sorted({i for i in ids if ids.count(i) > 1})))
    idset = set(ids)
    for n in D['nodes']:
        if n['st'] not in st:
            errs.append('%s: неизвестный статус %r' % (n['id'], n['st']))
        if n['fam'] not in fams:
            errs.append('%s: неизвестное семейство %r' % (n['id'], n['fam']))
        for f in n.get('from', []):
            if f not in idset:
                errs.append('%s: from -> нет узла %r' % (n['id'], f))
        for c in n.get('crit', []):
            if len(c) > 2 and c[2] not in idset:
                errs.append('%s: crit -> нет узла %r' % (n['id'], c[2]))
        for p in n.get('pr', []):
            if not p[1].startswith('https://github.com/rullina/kvartal01/'):
                errs.append('%s: ссылка не на репозиторий: %s' % (n['id'], p[1]))
    for f in D['families']:
        if not any(n['fam'] == f['id'] for n in D['nodes']):
            errs.append('семейство %s без узлов' % f['id'])
    if not any(n['st'] == 'next' for n in D['nodes']):
        errs.append('нет узла со статусом next')
    return errs


def render(D):
    return json.dumps(D, ensure_ascii=False).replace('</', '<\\/')


def outputs():
    errs = validate(data.DATA)
    page = HTML.read_text(encoding='utf8')
    for pattern, name in ((BLOCK, 'map-data'), (DESIGN, 'design-template')):
        if len(pattern.findall(page)) != 1:
            errs.append(f'в HTML нужен один блок {name}')
    if errs:
        raise SystemExit('\n'.join('ОШИБКА: ' + e for e in errs))
    design = json.loads(IDEAS.read_text(encoding='utf8'))
    validate_design(design)
    page = BLOCK.sub(lambda m: m[1] + render(data.DATA) + m[3], page)
    page = DESIGN.sub(lambda m: m[1] + catalogue(design) + m[3], page)
    return {HTML: page, HTML.with_name('ideas.md'): markdown(design),
            HTML.with_name('ideas.html'): LEGACY}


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
