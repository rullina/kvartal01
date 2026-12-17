#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Пересобирает карту: подставляет данные из data.py в kvartal01-map.html.

  python3 docs/map/build.py           пересобрать HTML
  python3 docs/map/build.py --check   проверить данные и что HTML не отстал от data.py (для CI и перед коммитом)

Код отрисовки живёт в самом HTML; data.py задаёт только данные.
"""
import json, re, sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import data  # noqa: E402

HTML = os.path.join(HERE, 'kvartal01-map.html')
BLOCK = re.compile(r'(<script type="application/json" id="map-data">)(.*?)(</script>)', re.S)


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


def main():
    check = '--check' in sys.argv
    errs = validate(data.DATA)
    html = open(HTML, encoding='utf8').read()
    m = BLOCK.search(html)
    if not m:
        errs.append('в HTML нет блока map-data')
    if errs:
        print('\n'.join('ОШИБКА: ' + e for e in errs))
        return 1
    new = render(data.DATA)
    if check:
        if json.loads(m.group(2).replace('<\\/', '</')) != data.DATA:
            print('ОШИБКА: kvartal01-map.html отстал от data.py. Запустите: python3 docs/map/build.py')
            return 1
        print('карта в порядке: %d узлов, %d семейств' % (len(data.DATA['nodes']), len(data.DATA['families'])))
        return 0
    html = html[:m.start(2)] + new + html[m.end(2):]
    open(HTML, 'w', encoding='utf8').write(html)
    from collections import Counter
    print('собрано: %d узлов' % len(data.DATA['nodes']), dict(Counter(n['st'] for n in data.DATA['nodes'])))
    return 0


if __name__ == '__main__':
    sys.exit(main())
