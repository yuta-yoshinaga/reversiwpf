#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

check_project_files() {
  python3 -I - "$1" <<'PYTHON'
import pathlib
import subprocess
import sys
import xml.etree.ElementTree as ET

root = pathlib.Path(sys.argv[1])
project = root / "ReversiWpf/ReversiWpf.csproj"
try:
    xml = ET.parse(project).getroot()
except (OSError, ET.ParseError) as exc:
    raise SystemExit(f"FAIL: cannot read project: {exc}")
registered = set()
for node in xml.iter():
    if node.tag.rsplit("}", 1)[-1] not in {"Compile", "Page", "ApplicationDefinition"}:
        continue
    include = node.attrib.get("Include", "").replace("/", "\\")
    if include:
        registered.add(include)
result = subprocess.run(
    ["git", "-C", str(root), "ls-files", "-co", "--exclude-standard", "--", "ReversiWpf"],
    check=True, capture_output=True, text=True,
)
actual = {
    line.removeprefix("ReversiWpf/").replace("/", "\\")
    for line in result.stdout.splitlines()
    if pathlib.PurePosixPath(line).suffix.lower() in {".cs", ".xaml"}
}
missing = sorted(actual - registered)
extra = sorted(registered - actual)
if missing or extra:
    if missing:
        print("FAIL: project files missing from csproj: " + ", ".join(missing))
    if extra:
        print("FAIL: csproj entries without project files: " + ", ".join(extra))
    raise SystemExit(1)
PYTHON
}

check_project_files "$ROOT"
mkdir -p "$TMP/ReversiWpf/Model"
git -C "$TMP" init -q
cat >"$TMP/ReversiWpf/ReversiWpf.csproj" <<'XML'
<Project><ItemGroup><Compile Include="Model\A.cs" /><Page Include="Main.xaml" /><ApplicationDefinition Include="App.xaml" /></ItemGroup></Project>
XML
printf 'class A {}\n' >"$TMP/ReversiWpf/Model/A.cs"
printf '<Window />\n' >"$TMP/ReversiWpf/Main.xaml"
printf '<Application />\n' >"$TMP/ReversiWpf/App.xaml"
git -C "$TMP" add .
check_project_files "$TMP" || { echo 'FAIL: a matching project was refused'; exit 1; }

expect_refused() {
  if check_project_files "$TMP" >"$TMP/out" 2>&1; then echo "FAIL: accepted, expected: $1"; exit 1; fi
  grep -Fxq "$1" "$TMP/out" || { echo "FAIL: wrong reason, expected: $1"; cat "$TMP/out"; exit 1; }
}
printf 'class B {}\n' >"$TMP/ReversiWpf/Model/B.cs"
expect_refused 'FAIL: project files missing from csproj: Model\B.cs'
rm "$TMP/ReversiWpf/Model/B.cs"
sed -i 's#</ItemGroup>#<Compile Include="Ghost.cs" /></ItemGroup>#' "$TMP/ReversiWpf/ReversiWpf.csproj"
expect_refused 'FAIL: csproj entries without project files: Ghost.cs'
echo 'project files: ok'
