#!/usr/bin/env python3
"""Build the Atlas page, the roadmap and the Design catalog.

  python3 docs/map/build.py           Rebuild generated files
  python3 docs/map/build.py --check   Fail if a generated file is stale or the data is invalid

atlas.json is the only source for kvartal01-map.html and docs/ROADMAP.md.
ideas.json is the only source for ideas.html and ideas.md.
"""
import base64
import json
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))
from build_ideas import catalogue, markdown, validate as validate_design  # noqa: E402

PHASE_STATES = {'done', 'active', 'next', 'later'}
SYSTEM_STATES = {'game': 'Playable', 'demo': 'Partly playable', 'code': 'Code only', 'missing': 'Missing'}

# Phase pictures, the map centre and game frames, embedded so the page stays one file.
MEDIA = {
    'root': 'art-district.webp', 'base': 'art-base.svg',
    **{name: f'scene-{name}.webp' for name in ('one', 'fight', 'cars', 'district', 'break', 'story')},
    'courtyard': 'courtyard.jpg', 'school': 'school-wall.jpg', 'combat': 'combat-room.jpg',
}
MIME = {'.jpg': 'image/jpeg', '.webp': 'image/webp', '.svg': 'image/svg+xml'}


def require(condition, message):
    if not condition:
        raise SystemExit(f'ERROR: atlas.json: {message}')


def validate(data, root=ROOT):
    anchors = json.loads((HERE / 'media' / 'anchors.json').read_text(encoding='utf8'))
    phases = {p['id']: p for p in data['phases']}
    require(len(phases) == len(data['phases']), 'duplicate phase id')
    require(data['current'] in phases, 'current names no phase')
    tasks = {}
    for phase in data['phases']:
        require(phase['status'] in PHASE_STATES, f'{phase["id"]}: unknown status')
        require(phase.get('picture') in MEDIA, f'{phase["id"]}: unknown picture')
        calls = phase.get('callouts')
        if calls:
            spots = anchors.get(phase['picture'], {})
            require(all(c.get('anchor') in spots for c in calls), f'{phase["id"]}: callout without a known anchor')
            grouped = sorted(key for c in calls for key in c['tasks'])
            require(grouped == sorted(t['id'] for t in phase['tasks']), f'{phase["id"]}: callouts must list each task once')
        for task in phase['tasks']:
            require(task['id'].startswith(phase['id'] + '.'), f'{task["id"]}: id must start with {phase["id"]}.')
            require(task['id'] not in tasks, f'{task["id"]}: duplicate')
            require(task.get('state', 'later') in PHASE_STATES, f'{task["id"]}: unknown state')
            require(all(task.get(k) for k in ('name', 'done', 'model')), f'{task["id"]}: name, done and model')
            fork = task.get('fork')
            require(not fork or (fork.get('question') and len(fork.get('options', [])) > 1), f'{task["id"]}: fork needs a question and two options')
            tasks[task['id']] = task

    def walk(key, path):
        require(key not in path, f'dependency cycle at {key}')
        for need in tasks[key].get('needs', []):
            require(need in tasks, f'{key}: unknown dependency {need}')
            walk(need, path + [key])

    for key in tasks:
        walk(key, [])
    release = data['release']
    require(re.fullmatch('[0-9a-f]{40}', release['revision']), 'expected a full Windows build revision')
    require(type(release['run']) is int and release['run'] > 0, 'invalid Windows build run')
    require(release['proof'] and release['steps'], 'missing evidence or next steps')
    for step in release['steps']:
        require(step['task'] in tasks and step['title'] and step['text'], 'invalid next step')
    ids = [s['id'] for s in data['systems']]
    require(len(ids) == len(set(ids)), 'duplicate system id')
    for system in data['systems']:
        require(system['state'] in SYSTEM_STATES, f'{system["id"]}: unknown state')
        require(system['phase'] in phases, f'{system["id"]}: unknown phase')
        for path in system['code']:
            require((root / path).exists(), f'{system["id"]}: missing path {path}')


def page(data):
    template = (HERE / 'atlas-template.html').read_text(encoding='utf8')
    require(template.count('{{DATA}}') == 1, 'template needs one {{DATA}}')
    media = {name: f'data:{MIME[Path(file).suffix]};base64,' + base64.b64encode((HERE / 'media' / file).read_bytes()).decode()
             for name, file in MEDIA.items()}
    anchors = json.loads((HERE / 'media' / 'anchors.json').read_text(encoding='utf8'))
    icons = {}
    for task in (t for p in data['phases'] for t in p['tasks']):
        file = HERE / 'media' / 'icons' / f'{task["id"]}.webp'
        require(file.is_file(), f'{task["id"]}: no small model, run icons.py {task["id"]}')
        icons[task['id']] = f'data:{MIME[".webp"]};base64,' + base64.b64encode(file.read_bytes()).decode()
    payload = json.dumps({**data, 'media': media, 'anchors': anchors, 'icons': icons}, ensure_ascii=False, allow_nan=False).replace('<', '\\u003c')
    return template.replace('{{DATA}}', payload)


def roadmap(data):
    release = data['release']
    current = next(p for p in data['phases'] if p['id'] == data['current'])
    done = sum(t.get('state') == 'done' for t in current['tasks'])
    lines = [
        '# Kvartal 01 roadmap', '',
        '<!-- Generated by docs/map/build.py from docs/map/atlas.json. Edit the data, not this file. -->', '',
        f'Updated {data["updated"]}, read against main `{data["base"]}`. '
        '[Atlas](map/kvartal01-map.html) · [Ideas](map/ideas.md)', '',
        f'**Goal.** {data["goal"]}', '', f'**Today.** {data["today"]}', '',
        f'## {current["id"]} progress · {done} of {len(current["tasks"])} tasks complete', '',
        f'[Windows build {release["revision"][:7]}](https://github.com/rullina/kvartal01/actions/runs/{release["run"]})'
        f' · {release["proof"]}', '',
    ]
    lines += [f'{i}. **{s["task"]} · {s["title"]}** — {s["text"]}' for i, s in enumerate(release['steps'], 1)]
    lines += ['', '## Foundation', '']
    lines += [f'- **{f["rule"]}.** {f["text"]}' for f in data['foundation']]
    lines += ['', '"You" means the owner.', '', '## Needed from the owner', '']
    lines += [f'- {a["text"]} {a["why"]}' for a in data['asks']]
    for phase in data['phases']:
        label = 'Current phase' if phase['id'] == data['current'] else phase['status']
        lines += ['', f'## {phase["id"]} · {phase["name"]} ({label})', '', phase['goal'], '',
                  f'**Exit:** {phase["exit"]}', '', '| Task | Done when | After | Model |', '|---|---|---|---|']
        for task in phase['tasks']:
            state = f' ({task["state"]})' if task.get('state') else ''
            lines.append(f'| {task["id"]} {task["name"]}{state} | {task["done"]} | '
                         f'{", ".join(task.get("needs", []))} | {task["model"]} |')
    lines += ['', f'## {data["handoff"]["title"]}', '']
    lines += [f'- {item}' for item in data['handoff']['items']]
    lines += ['', '## Systems', '', '| System | State | Today | Problems | Phase |', '|---|---|---|---|---|']
    for s in data['systems']:
        lines.append(f'| {s["name"]} | {SYSTEM_STATES[s["state"]]} | {s["today"]} | '
                     f'{" ".join(s["problems"])} | {s["phase"]} |')
    lines += [
        '', '## Previous plan', '',
        'Sandbox milestones M0–M4 (19 December 2026) are folded into P1. M4, two Win64 runs accepted on the owner’s PC, '
        'was never accepted. Old text and node IDs: '
        f'[roadmap at {data["base"]}](https://github.com/rullina/kvartal01/blob/{data["base"]}/docs/ROADMAP.md) · '
        '[archived Atlas](map/archive/atlas-2026-12-22.html).', '',
    ]
    return '\n'.join(lines)


def outputs():
    data = json.loads((HERE / 'atlas.json').read_text(encoding='utf8'))
    validate(data)
    design = json.loads((HERE / 'ideas.json').read_text(encoding='utf8'))
    validate_design(design)
    standalone = """<!doctype html>
<html lang="en"><meta charset="utf-8"><title>Design · Kvartal 01</title>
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
    return {HERE / 'kvartal01-map.html': page(data), HERE.parent / 'ROADMAP.md': roadmap(data),
            HERE / 'ideas.md': markdown(design), HERE / 'ideas.html': standalone}


def main(check=False):
    for file, content in outputs().items():
        if check:
            if not file.exists() or file.read_text(encoding='utf8') != content:
                raise SystemExit(f'{file.name} is out of date. Run python3 docs/map/build.py')
        else:
            file.write_text(content, encoding='utf8')
    print('Atlas, roadmap and Design', 'verified.' if check else 'built.')
    return 0


if __name__ == '__main__':
    sys.exit(main('--check' in sys.argv))
