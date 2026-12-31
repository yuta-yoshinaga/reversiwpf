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
(tmp/'nested').mkdir(); (tmp/'.claude').mkdir(); (tmp/'.claude/hooks').symlink_to(root/'.claude/hooks',target_is_directory=True)
(tmp/'nested/json.py').write_text((tmp/'json.py').read_text())
without={k:v for k,v in os.environ.items() if k!='CLAUDE_PROJECT_DIR'}
# The commands must find the hooks from a nested directory too, without the project variable.
for h in hooks:
 for cwd,env in ((tmp,{**without,'CLAUDE_PROJECT_DIR':str(root)}),(tmp/'nested',without)):
  p=subprocess.run(['bash','-c',h['command']],cwd=cwd,input=json.dumps({'tool_input':{'command':'echo hi'}}),text=True,capture_output=True,timeout=15,env=env)
  assert p.returncode==0,(h,cwd,p.stdout,p.stderr)
  assert json.loads(p.stdout)=={},(h,cwd,p.stdout)
assert not (tmp/'nested/POISONED').exists()
assert not (tmp/'POISONED').exists()
print('settings and isolated-python guards: ok')
PY
