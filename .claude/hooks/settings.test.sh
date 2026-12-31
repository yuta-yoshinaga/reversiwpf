#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
python3 -I - "$ROOT" "$TMP" <<'PY'
import json,pathlib,subprocess,sys,os
root=pathlib.Path(sys.argv[1]); tmp=pathlib.Path(sys.argv[2]); settings=json.loads((root/'.claude/settings.json').read_text()); hooks=[h for group in settings['hooks']['PreToolUse'] for h in group['hooks']]
assert all(h['timeout']==(180 if 'csharp-build' in h['command'] else 15) for h in hooks)
registered={pathlib.PurePosixPath(h['command'].split('/.claude/hooks/',1)[1].rstrip('\"')).name for h in hooks}
actual={p.name for p in (root/'.claude/hooks').glob('*.sh') if not p.name.endswith('.test.sh')}
assert registered==actual, (registered, actual)
# The hooks run inside a repository, and look for its root.
subprocess.run(['git','init','-q',str(tmp)],check=True)
(tmp/'json.py').write_text("open('POISONED','w').write('x')\nraise RuntimeError('loaded local json')\n")
for h in hooks:
 command=h['command'].replace('${CLAUDE_PROJECT_DIR:-.}', str(root))
 p=subprocess.run(['bash','-c',command],cwd=tmp,input=json.dumps({'tool_input':{'command':'echo hi'}}),text=True,capture_output=True,timeout=15,env={**os.environ,'CLAUDE_PROJECT_DIR':str(root)})
 assert p.returncode==0,(h,p.stdout,p.stderr)
 assert json.loads(p.stdout)=={},(h,p.stdout)
assert not (tmp/'POISONED').exists()
print('settings and isolated-python guards: ok')
PY
