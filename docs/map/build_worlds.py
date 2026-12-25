"""Validate the world catalog and load immutable snapshots for the offline Atlas."""
import json
import math
import re
from datetime import date
from pathlib import PurePosixPath
from urllib.parse import unquote, urlsplit

ID = re.compile(r'[A-Za-z0-9][A-Za-z0-9_.-]*\Z')
REPO = re.compile(r'[A-Za-z0-9-]+/[A-Za-z0-9_.-]+\Z')
COMMIT = re.compile(r'(?:[a-f0-9]{40}|[a-f0-9]{64})\Z')
COLOR = re.compile(r'#[0-9a-f]{3,8}\Z', re.I)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read_json(path):
    try:
        return json.loads(path.read_text(encoding='utf8'))
    except (OSError, ValueError) as error:
        raise ValueError(f'{path.name}: {error}') from error


def finite(value):
    return type(value) in (int, float) and -math.inf < value < math.inf


def indexed(records, label):
    require(isinstance(records, list), f'{label}: expected a list')
    index = {}
    for item in records:
        require(isinstance(item, dict), f'{label}: expected an object')
        key = item.get('id')
        require(isinstance(key, str) and ID.fullmatch(key), f'{label}: invalid id {key!r}')
        require(key not in index, f'{label}: duplicate id {key!r}')
        index[key] = item
    return index


def check_position(item, label, required):
    x, y = item.get('x'), item.get('y')
    if required or x is not None or y is not None:
        require(finite(x) and finite(y), f'{label}: expected finite x and y')


def check_date(value, label, required=False):
    if value in (None, '') and not required:
        return None
    try:
        parsed = date.fromisoformat(value)
        require(parsed.isoformat() == value, f'{label}: expected a date in YYYY-MM-DD format')
    except (ValueError, TypeError) as error:
        raise ValueError(f'{label}: expected a date in YYYY-MM-DD format') from error
    return parsed


def source_in_repo(url, repo):
    if not isinstance(url, str) or any(ord(c) <= 32 or c == '\\' for c in url):
        return False
    try:
        parsed = urlsplit(url)
    except ValueError:
        return False
    prefix = '/' + repo.lower()
    path = unquote(parsed.path)
    return (parsed.scheme == 'https' and parsed.netloc.lower() == 'github.com'
            and (path.lower() == prefix or path.lower().startswith(prefix + '/'))
            and not any(part in ('.', '..') for part in path.split('/'))
            and not any(ord(c) < 32 or c == '\\' for c in path))


def validate_decision(data, repo, nodes):
    def links(items):
        require(isinstance(items, list) and items and all(
            isinstance(pair, list) and len(pair) == 2 and pair[0] and source_in_repo(pair[1], repo)
            for pair in items), 'decision: label each source link and use the project repository')

    require(isinstance(data, dict) and data.get('date') and data.get('decision'),
            'decision: provide the review date and owner decision')
    if 'asofDate' in data:
        check_date(data.get('asofDate'), 'decision.asofDate')
    links(data.get('sources'))
    links([data.get('audit')])
    if 'marks' in data:
        links([data['marks']])
    for candidate in data['candidates']:
        require(candidate.get('result') and candidate.get('check'), 'candidate: provide result and check')
        links(candidate.get('sources'))
    for trial in data.get('trials', []):
        links(trial['sources'])
    if 'lab' in data:
        lab = data['lab']
        require(isinstance(lab, dict), 'lab: expected a dictionary')
        links(lab.get('sources'))
        require([t.get('id') for t in data['trials']] == ['pistol', 'duel', 'niva', 'fall'],
                'lab: expected trials in order (pistol, duel, niva, fall)')
        require(len(lab['metrics']) == len(data['candidates']) == 2 and lab['scale'] > 0 and lab['scenes'] > 0,
                'lab: expected two metrics, two candidates, positive scale and scene count')
        for row in lab['metrics']:
            require(0 <= row['before'] <= lab['scale'] and 0 <= row['after'] <= lab['scale']
                    and 0 <= row['inside'] <= lab['scenes'], 'lab: measurements out of range')
    for key, step in data.get('plan', {}).items():
        require(step['node'] in nodes and all(ref in data['plan'] for ref in step['links']),
                f'{key}: check step and task links')
        if step.get('updated') is not None:
            check_date(step.get('updated'), f'{key}.updated')
    for title, _, _, paragraphs in data.get('topics', []):
        for _, _, refs in paragraphs:
            require(refs and all(key in nodes for key in refs), f'{title}: check section nodes')
    for task in data['tasks']:
        require(task.get('result') and task.get('next'), 'task: provide the result and next step')
        links(task.get('sources'))
        if task.get('status') == 'В работе':
            require(task.get('job') and type(task.get('comment')) is int and any(
                url.endswith(f"/issues/203#issuecomment-{task['comment']}") for _, url in task['sources']),
                'In-progress tasks need a confirming journal entry')
    for _, _, _, sources in data['history']:
        links(sources)


def validate_work(plan, nodes, families):
    work = plan.get('work')
    require(isinstance(work, dict), 'developmentPlan: expected a work dictionary')
    for key, item in work.items():
        node = nodes.get(key)
        require(node and not (node.get('demo') or node.get('resource') or families[node['fam']].get('demo'))
                and isinstance(item, dict), f'{key}: expected an Atlas task')
        require(set(item) <= {'action', 'needs', 'areas', 'scene', 'readOnly', 'result', 'assigned', 'team', 'wait', 'livePR'},
                f'{key}: unknown work field')
        if 'livePR' in item:
            require(type(item['livePR']) is int and item['livePR'] > 0, f'{key}: invalid PR number')
        for field in ('action', 'scene', 'result', 'team', 'wait'):
            if field == 'action' or field in item:
                require(isinstance(item.get(field), str) and item[field].strip(), f'{key}: invalid {field}')
        for field in ('assigned', 'readOnly'):
            require(isinstance(item.get(field, False), bool), f'{key}: invalid {field}')
        for field in ('needs', 'areas'):
            values = item.get(field, [])
            require(isinstance(values, list) and all(isinstance(v, str) and v.strip() for v in values)
                    and len(values) == len(set(values)), f'{key}: invalid {field}')
        require(all(dep in work for dep in item.get('needs', [])), f'{key}: unknown prerequisite')
    require(plan.get('acceptance') in work and work[plan['acceptance']].get('needs'),
            'developmentPlan: missing acceptance requirements')

    placed = set()
    for branch in plan.get('branches', []):
        require(isinstance(branch, dict) and branch.get('title') and isinstance(branch.get('tasks'), list)
                and 1 <= len(branch['tasks']) <= 3, 'Invalid development branch')
        for key in [*branch['tasks'], branch.get('source'), branch.get('target')]:
            if key is not None:
                require(key in work and key not in placed, f'{key}: invalid diagram placement')
                placed.add(key)
    from graphlib import TopologicalSorter, CycleError
    try:
        TopologicalSorter({key: item.get('needs', []) for key, item in work.items()}).prepare()
    except CycleError as error:
        raise ValueError(f'Dependency cycle: {error.args[1]}') from error


def validate_map(data, repo, *, archived=False, frozen=False):
    require(isinstance(data, dict), 'expected a map data object')
    statuses = data.get('statuses')
    require(isinstance(statuses, dict), 'missing statuses')
    for key, status in statuses.items():
        require(ID.fullmatch(key) and isinstance(status, dict)
                and isinstance(status.get('label'), str)
                and isinstance(status.get('color'), str) and COLOR.fullmatch(status['color']),
                f'{key!r}: status requires a text label and color')
    families = indexed(data.get('families'), 'families')
    nodes = indexed(data.get('nodes'), 'nodes')
    require(families and nodes, 'map requires families and nodes')
    used = set()
    for key, node in nodes.items():
        status = node.get('st')
        require(isinstance(status, str) and status in statuses, f'{key}: unknown status {status!r}')
        require(isinstance(node.get('t'), str) and node['t'].strip(), f'{key}: missing title')
        fam = node.get('fam')
        require(isinstance(fam, str) and fam in families, f'{key}: unknown family {fam!r}')
        used.add(fam)
        check_position(node, key, frozen)
        for coordinate in ('a', 'r'):
            value = node.get(coordinate)
            if value is not None:
                require(finite(value) and (coordinate != 'r' or value >= 0), f'{key}: invalid {coordinate}')
        deps = node.get('from', [])
        require(isinstance(deps, list), f'{key}: from must be a list')
        for dep in deps:
            require(isinstance(dep, str) and dep in nodes and dep != key, f'{key}: invalid from link {dep!r}')
        for crit in node.get('crit', []):
            ref = None
            if isinstance(crit, list) and len(crit) > 2:
                ref = crit[2]
            elif isinstance(crit, dict):
                ref = crit.get('node')
            require(ref is None or isinstance(ref, str) and ref in nodes, f'{key}: invalid criterion reference {ref!r}')
        for source in node.get('pr', []):
            require(isinstance(source, list) and len(source) == 2 and isinstance(source[0], str)
                    and source_in_repo(source[1], repo), f'{key}: link must point to https://github.com/{repo}')
    for key, fam in families.items():
        require(key in used, f'{key}: family has no nodes')
        require(isinstance(fam.get('name'), str) and fam['name'].strip(), f'{key}: missing family name')
        check_position(fam, key, frozen)
    route = data.get('route', [])
    require(isinstance(route, list), 'route must be a list')
    seen = set()
    for key in route:
        require(isinstance(key, str) and key in nodes and key not in seen, f'route: invalid node {key!r}')
        seen.add(key)
    for left, right in zip(route, route[1:]):
        require(left in nodes[right].get('from', []), f'route: missing link {left} → {right}')
    plan = data.get('developmentPlan')
    if isinstance(plan, dict) and "work" in plan:
        validate_work(plan, nodes, families)
        if 'decision' in plan:
            validate_decision(plan['decision'], repo, nodes)
    elif plan is not None:  # Legacy snapshots.
        require(isinstance(plan, dict) and set(plan) == {'base', 'parallel', 'gates'}
                and isinstance(plan['base'], list) and isinstance(plan['parallel'], list)
                and bool(plan['parallel']) and isinstance(plan['gates'], dict),
                'developmentPlan: expected base, nonempty parallel and gates')
        seen.clear()
        for key in [*plan['base'], *plan['parallel'], *plan['gates']]:
            require(isinstance(key, str) and key in nodes and key not in seen,
                    f'developmentPlan: invalid node {key!r}')
            node = nodes[key]
            require(not (node.get('demo') or node.get('resource') or families[node['fam']].get('demo')),
                    f'developmentPlan: {key!r} is not a plan task')
            seen.add(key)
        for key, dependencies in plan['gates'].items():
            require(isinstance(dependencies, list) and bool(dependencies)
                    and all(isinstance(dep, str) and dep in plan['parallel'] for dep in dependencies)
                    and len(set(dependencies)) == len(dependencies),
                    f'developmentPlan: {key!r} must depend on distinct tasks in parallel')
    require(archived or any(n['st'] == 'next' for n in nodes.values()), 'no node has status next')
    return nodes


def validate(data, repo='rullina/kvartal01', *, archived=False):
    try:
        validate_map(data, repo, archived=archived)
    except (ValueError, TypeError) as error:
        return [str(error)]
    return []


def check_transitions(transitions, worlds, nodes):
    require(isinstance(transitions, list), 'transitions must be a list')
    outgoing = {key: [] for key in worlds}
    incoming = dict.fromkeys(worlds, 0)
    for link in transitions:
        require(isinstance(link, dict), 'transition must be an object')
        start, end = link.get('fromWorld'), link.get('toWorld')
        require(all(isinstance(key, str) and key in worlds for key in (start, end)), 'transition references a missing world')
        require(start != end, f'{start}: transition to the same world')
        require(link.get('kind') in ('continuation', 'branch'), f'{start} → {end}: unknown transition kind')
        require(end not in outgoing[start], f'{start} → {end}: duplicate transition')
        for world, field in ((start, 'fromNode'), (end, 'toNode')):
            node_id = link.get(field)
            require(node_id is None or isinstance(node_id, str) and node_id in nodes[world],
                    f'{world}: invalid transition node {node_id!r}')
        require(isinstance(link.get('note', ''), str), 'transition note must be a string')
        check_date(link.get('date'), f'{start} → {end}.date')
        outgoing[start].append(end)
        incoming[end] += 1
    roots = [world for world in worlds if not incoming[world]]
    while roots:
        for end in outgoing[roots.pop()]:
            incoming[end] -= 1
            if not incoming[end]:
                roots.append(end)
    require(not any(incoming.values()), 'world transition cycle')


def load_worlds(directory, current_data):
    catalog = read_json(directory / 'worlds.json')
    require(isinstance(catalog, dict) and type(catalog.get('schemaVersion')) is int
            and catalog['schemaVersion'] == 1, 'worlds.json: expected schemaVersion 1')
    worlds = indexed(catalog.get('worlds'), 'worlds')
    start = catalog.get('currentWorldId')
    require(isinstance(start, str) and start in worlds, 'currentWorldId: current world missing')
    snapshots = directory / 'worlds'
    require(not snapshots.is_symlink(), 'worlds must be a directory under docs/map, not a symlink')
    nodes, result = {}, []
    for key, entry in worlds.items():
        title, repo, state, ref = (entry.get(field) for field in ('title', 'repo', 'state', 'data'))
        require(isinstance(title, str) and title.strip(), f'{key}: missing title')
        require(isinstance(repo, str) and REPO.fullmatch(repo) and repo.split('/')[1] not in ('.', '..'),
                f'{key}: expected repo in owner/repo format')
        require(state in ('active', 'archived'), f'{key}: invalid world state')
        require(isinstance(entry.get('summary', ''), str), f'{key}: summary must be a string')
        check_position(entry, key, required=True)
        started = check_date(entry.get('startedAt'), f'{key}.startedAt')
        ended = check_date(entry.get('endedAt'), f'{key}.endedAt')
        require(not started or not ended or started <= ended, f'{key}: endedAt precedes startedAt')
        if key == start:
            require(ref == 'current' and state == 'active', f'{key}: current world requires state active and data current')
            nodes[key] = validate_map(current_data, repo)
            result.append(entry)
            continue
        require(isinstance(ref, str) and '\\' not in ref, f'{key}: expected a snapshot path')
        rel = PurePosixPath(ref)
        require(not rel.is_absolute() and '..' not in rel.parts and rel.suffix == '.json', f'{key}: expected a JSON path inside worlds')
        file = (snapshots / rel).resolve()
        require(file.is_relative_to(snapshots.resolve()), f'{key}: expected a JSON path inside worlds')
        snapshot = read_json(file)
        require(isinstance(snapshot, dict), f'{key}: expected a snapshot object')
        captured, commit = snapshot.get('capturedAt'), snapshot.get('sourceCommit')
        check_date(captured, f'{key}.capturedAt', required=True)
        require(isinstance(commit, str) and COMMIT.fullmatch(commit), f'{key}: invalid sourceCommit')
        nodes[key] = validate_map(snapshot.get('data'), repo, archived=state == 'archived', frozen=True)
        result.append({**entry, 'data': snapshot['data'], 'capturedAt': captured, 'sourceCommit': commit})
    transitions = catalog.get('transitions')
    check_transitions(transitions, worlds, nodes)
    return {**catalog, 'worlds': result}
