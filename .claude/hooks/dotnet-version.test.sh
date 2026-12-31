#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

check_versions() {
  python3 -I - "$1" <<'PYTHON'
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1])
tests = (root / "ReversiWpf.Tests/ReversiWpf.Tests.csproj").read_text()
wrapper = (root / "scripts/dotnet.sh").read_text()
wpf = (root / "tools/WpfBuildCheck/WpfBuildCheck.csproj").read_text()
app = (root / "ReversiWpf/ReversiWpf.csproj").read_text()

def require(pattern, source, label):
    match = re.search(pattern, source, re.MULTILINE)
    if not match:
        raise SystemExit(f"FAIL: cannot read {label}")
    return match.group(1)

versions = [
    require(r"<TargetFramework>net([0-9]+\.[0-9]+)</TargetFramework>", tests, "test TargetFramework"),
    require(r"image=\$\{REVERSIWPF_DOTNET_IMAGE:-mcr\.microsoft\.com/dotnet/sdk:([0-9]+\.[0-9]+)\}", wrapper, "default SDK image"),
    require(r"grep -Eq '\^([0-9]+\\\.[0-9]+)\\\.'", wrapper, "host SDK check").replace(r"\.", "."),
]
if len(set(versions)) != 1:
    raise SystemExit("FAIL: .NET major.minor versions disagree: " + ", ".join(versions))
wpf_version = require(r"<TargetFramework>net([0-9]+)", wpf, "WPF build TargetFramework")
app_version = require(r"<TargetFrameworkVersion>v([0-9]+\.[0-9]+\.[0-9]+)</TargetFrameworkVersion>", app, "application TargetFrameworkVersion")
if wpf_version != app_version.replace(".", ""):
    raise SystemExit(f"FAIL: WPF target versions disagree: net{wpf_version} and v{app_version}")
PYTHON
}

check_versions "$ROOT"
mkdir -p "$TMP/ReversiWpf.Tests" "$TMP/tools/WpfBuildCheck" "$TMP/ReversiWpf" "$TMP/scripts"
cp "$ROOT/ReversiWpf.Tests/ReversiWpf.Tests.csproj" "$TMP/ReversiWpf.Tests/"
cp "$ROOT/tools/WpfBuildCheck/WpfBuildCheck.csproj" "$TMP/tools/WpfBuildCheck/"
cp "$ROOT/ReversiWpf/ReversiWpf.csproj" "$TMP/ReversiWpf/"
cp "$ROOT/scripts/dotnet.sh" "$TMP/scripts/"
sed -i 's/net10\.0/net9.0/' "$TMP/ReversiWpf.Tests/ReversiWpf.Tests.csproj"
if check_versions "$TMP" >/dev/null 2>&1; then
  echo 'FAIL: inconsistent .NET SDK/test version was accepted'
  exit 1
fi
cp "$ROOT/ReversiWpf.Tests/ReversiWpf.Tests.csproj" "$TMP/ReversiWpf.Tests/"
sed -i 's/net461/net462/' "$TMP/tools/WpfBuildCheck/WpfBuildCheck.csproj"
if check_versions "$TMP" >/dev/null 2>&1; then
  echo 'FAIL: inconsistent WPF target version was accepted'
  exit 1
fi
echo 'dotnet versions: ok'
