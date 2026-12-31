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
# The item type decides what the build does with a file, so a wrong type is an error too.
suffixes = {"Compile": ".cs", "Page": ".xaml", "ApplicationDefinition": ".xaml", "EmbeddedResource": ".resx"}
registered = set()
for node in xml.iter():
    tag = node.tag.rsplit("}", 1)[-1]
    if tag not in suffixes:
        continue
    include = node.attrib.get("Include", "").replace("/", "\\")
    if include:
        registered.add((suffixes[tag], include))
result = subprocess.run(
    ["git", "-C", str(root), "ls-files", "-co", "--exclude-standard", "--", "ReversiWpf"],
    check=True, capture_output=True, text=True,
)
actual = set()
for line in result.stdout.splitlines():
    suffix = pathlib.PurePosixPath(line).suffix.lower()
    if suffix in suffixes.values():
        actual.add((suffix, line.removeprefix("ReversiWpf/").replace("/", "\\")))
missing = sorted(path for _, path in actual - registered)
extra = sorted(path for _, path in registered - actual)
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
<Project><ItemGroup><Compile Include="Model\A.cs" /><Page Include="Main.xaml" /><ApplicationDefinition Include="App.xaml" /><EmbeddedResource Include="Text.resx" /></ItemGroup></Project>
XML
printf 'class A {}\n' >"$TMP/ReversiWpf/Model/A.cs"
printf '<Window />\n' >"$TMP/ReversiWpf/Main.xaml"
printf '<Application />\n' >"$TMP/ReversiWpf/App.xaml"
printf '<root />\n' >"$TMP/ReversiWpf/Text.resx"
cp "$TMP/ReversiWpf/ReversiWpf.csproj" "$TMP/baseline.csproj"
git -C "$TMP" add .
check_project_files "$TMP" || { echo 'FAIL: a matching project was refused'; exit 1; }

expect_refused() {
  if check_project_files "$TMP" >"$TMP/out" 2>&1; then echo "FAIL: accepted, expected: $1"; exit 1; fi
  grep -Fxq "$1" "$TMP/out" || { echo "FAIL: wrong reason, expected: $1"; cat "$TMP/out"; exit 1; }
}
printf 'class B {}\n' >"$TMP/ReversiWpf/Model/B.cs"
expect_refused 'FAIL: project files missing from csproj: Model\B.cs'
rm "$TMP/ReversiWpf/Model/B.cs"
printf '<root />\n' >"$TMP/ReversiWpf/Model/B.resx"
expect_refused 'FAIL: project files missing from csproj: Model\B.resx'
rm "$TMP/ReversiWpf/Model/B.resx"
sed -i 's#<EmbeddedResource Include="Text.resx" />#<Compile Include="Text.resx" />#' "$TMP/ReversiWpf/ReversiWpf.csproj"
expect_refused 'FAIL: project files missing from csproj: Text.resx'
expect_refused 'FAIL: csproj entries without project files: Text.resx'
cp "$TMP/baseline.csproj" "$TMP/ReversiWpf/ReversiWpf.csproj"
sed -i 's#</ItemGroup>#<Compile Include="Ghost.cs" /></ItemGroup>#' "$TMP/ReversiWpf/ReversiWpf.csproj"
expect_refused 'FAIL: csproj entries without project files: Ghost.cs'
echo 'project files: ok'
