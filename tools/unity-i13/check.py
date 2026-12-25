"""Verify complete Win64 traces. Usage: python3 check.py Runs/pairs.csv"""
import csv
import math
import sys
from pathlib import Path

expected = dict(clean='head', step='none', guard='arm', counter='arm',
                torso='torso', arm='arm', leg='leg', series='torso',
                miss='none', wall='none', direct80='car', edge80='car',
                direct30='car', pass_='none')
expected['pass'] = expected.pop('pass_')
rows = list(csv.DictReader(Path(sys.argv[1]).open(encoding='utf-8-sig')))
assert len(rows) == 84
for i, r in enumerate(rows):
    name = r['case']
    pair = int(r['pair'])
    context = (r['engine'], name, pair, r['trace'])
    assert name == list(expected)[i // 6] and pair == (i // 2) % 3 + 1, context
    assert r['mode'] == ('LEAD' if i % 2 else 'Standalone'), context
    assert int(r['seed']) == 1300 + pair and abs(float(r['step']) - 1/60) < 1e-6, context
    assert math.isfinite(float(r['hip_max_m'])), context
    n = int(r['hits'])
    assert r['trace'].count('hit@') == n, context
    if expected[name] == 'none':
        assert n == int(r['damage']) == 0 and int(r['contact']) == -1, context
        assert r['reason'] == ('obstacle' if name == 'wall' else 'miss'), context
        assert r['reaction_s'] == 'NA' and r['fall'] == 'False', context
        continue
    assert int(r['contact']) >= int(r['action']) >= 0, context
    if expected[name] == 'car':
        assert n == 1 and abs(float(r['kph']) - (30 if name == 'direct30' else 80)) < 2, context
        assert 'hip_inside_car' not in r['flags'], context
        continue
    assert r['zone'] == expected[name], context
    assert n == {'series':3, 'counter':2}.get(name, 1), context
    if name in ('guard', 'counter'):
        assert r['guard'] == 'True', context
    if name in ('arm', 'leg', 'torso', 'series'):
        assert int(r['damage']) == 25*n and 'shots='+str(n)+' mag=8' in r['trace'], context
    else:
        assert int(r['damage']) == (0 if name == 'guard' else 12), context
print('I13 PASS • 14 cases × 3 pairs × 2 engines')
