#!/usr/bin/env bash
# Renovate runs outside this repository, so check here that its patterns still find the versions they must update.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
python3 -I - "$ROOT" <<'PY'
import json, re, subprocess, sys
from pathlib import Path

# What the custom managers must find: "datasource name" and the files.
TRACKED = {'github-releases doxygen/doxygen': ['.github/workflows/api-docs.yml']}
# Versions that a file may write only once.
ONCE = ['github-releases doxygen/doxygen']
# (datasource, name, update type, manager) and how its pull request must arrive.
RULES = {('github-releases', 'doxygen/doxygen', 'minor', 'custom.regex'): {'group': 'doxygen', 'note': 'DOXYGEN_SHA256'}}

root = Path(sys.argv[1])
config = json.loads((root / 'renovate.json').read_text())
files = subprocess.run(['git', '-C', str(root), 'ls-files', '-co', '--exclude-standard'], capture_output=True, text=True, check=True).stdout.splitlines()
found = {}
for manager in config.get('customManagers', []):
    assert manager['customType'] == 'regex'
    # Without the slashes, Renovate reads a pattern as a glob.
    assert all(p[0] == p[-1] == '/' for p in manager['managerFilePatterns']), manager['managerFilePatterns']
    for name in files:
        if not (root / name).is_file() or not any(re.search(p[1:-1], name) for p in manager['managerFilePatterns']):
            continue
        text = (root / name).read_text(encoding='utf-8-sig')
        for pattern in manager['matchStrings']:
            for match in re.finditer(pattern.replace('(?<', '(?P<'), text):
                found.setdefault(manager['datasourceTemplate'] + ' ' + manager['depNameTemplate'], []).append((name, match['currentValue']))
assert {dep: sorted(name for name, _ in places) for dep, places in found.items()} == {dep: sorted(names) for dep, names in TRACKED.items()}, found
for dep, places in found.items():
    assert len({value for _, value in places}) == 1, (dep, places)
# A new version changes one value in each file, so no second spelling may be left behind.
for dep in ONCE:
    for name, value in found[dep]:
        assert (root / name).read_text().count(value.removeprefix('Release_')) == 1 and value.removeprefix('Release_').replace('_', '.') not in (root / name).read_text().replace(value, ''), f'{name} writes {value} twice'

# Renovate refuses the whole file for this, and then updates nothing.
assert not [r for r in config['packageRules'] if 'matchUpdateTypes' in r and 'allowedVersions' in r]


def outcome(datasource, dep, kind, manager):
    """Applies the rules in their order, as Renovate does: a later rule wins."""
    result = {'automerge': config.get('automerge', False), 'enabled': True}
    facts = {'matchDatasources': datasource, 'matchDepNames': dep, 'matchPackageNames': dep, 'matchUpdateTypes': kind, 'matchManagers': manager}
    for rule in config['packageRules']:
        conditions = [key for key in rule if key.startswith('match')]
        if all(key in facts and facts[key] in rule[key] for key in conditions):
            result.update(rule)
    return result


for (datasource, dep, kind, manager), wanted in RULES.items():
    result = outcome(datasource, dep, kind, manager)
    assert result['enabled'] and not result['automerge'], (dep, 'a person merges this')
    assert result.get('groupSlug') == wanted['group'], (dep, result.get('groupSlug'))
    if 'note' in wanted:
        assert wanted['note'] in ' '.join(result.get('prBodyNotes', [])), (dep, 'the pull request must say what is left to do')
    if 'allowed' in wanted:
        allowed = re.compile(result['allowedVersions'].strip('/'))
        good, bad = wanted['allowed']
        assert [v for v in good if not allowed.search(v)] == [] and [v for v in bad if allowed.search(v)] == [], (dep, 'only long-term versions')
PY
echo 'renovate: ok'
