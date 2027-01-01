#!/usr/bin/env bash
# The version of .NET stands in global.json. The projects must target the same one, and no script may name another.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
PROJECTS=(ReversiWpf/ReversiWpf.csproj ReversiWpf.Tests/ReversiWpf.Tests.csproj tools/UpdateTest/UpdateTest.csproj)

check_versions() {
  python3 -I - "$1" "${PROJECTS[@]}" <<'PYTHON'
import json, pathlib, re, sys
root = pathlib.Path(sys.argv[1])
sdk = json.loads((root / 'global.json').read_text())['sdk']['version']
if not re.fullmatch(r'\d+\.0\.\d{3}', sdk):
    raise SystemExit(f'FAIL: global.json must name one full SDK version: {sdk}')
wanted = sdk.rsplit('.', 1)[0]
for name in sys.argv[2:]:
    found = re.findall(r'<TargetFramework>net([0-9.]+)(?:-windows)?</TargetFramework>', (root / name).read_text())
    if found != [wanted]:
        raise SystemExit(f'FAIL: {name} targets {found}, but global.json names SDK {sdk}')
if re.search(r'sdk:\d|\b\d+\\?\.0\b', (root / 'scripts/dotnet.sh').read_text()):
    raise SystemExit('FAIL: scripts/dotnet.sh must read the version from global.json')
PYTHON
}
fresh() {
  rm -rf "$TMP/repo"
  for file in global.json scripts/dotnet.sh "${PROJECTS[@]}"; do mkdir -p "$TMP/repo/$(dirname "$file")"; cp "$ROOT/$file" "$TMP/repo/$file"; done
}
refused() { if check_versions "$TMP/repo" >/dev/null 2>&1; then echo "FAIL: accepted $1"; exit 1; fi; }

check_versions "$ROOT"
fresh; check_versions "$TMP/repo"
for project in "${PROJECTS[@]}"; do
  fresh; sed -i 's/<TargetFramework>net[0-9]*\.0/<TargetFramework>net9.0/' "$TMP/repo/$project"; refused "another .NET version in $project"
done
fresh; sed -i 's/"version": "[0-9.]*"/"version": "12.0.100"/' "$TMP/repo/global.json"; refused 'an SDK that is newer than the projects'
fresh; echo 'image=mcr.microsoft.com/dotnet/sdk:10.0' >>"$TMP/repo/scripts/dotnet.sh"; refused 'a version in dotnet.sh'
echo 'dotnet versions: ok'
