#!/usr/bin/env bash
# scripts/package-app.sh <app-dir> <version> <out-dir> makes the zip to attach to a release.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
fail(){ echo "FAIL $*"; exit 1; }
app(){ rm -rf "$TMP/app"; mkdir "$TMP/app"; printf 'MZexe' >"$TMP/app/ReversiWpf.exe"; printf '<c/>' >"$TMP/app/ReversiWpf.exe.config"; }
package(){ rm -rf "$TMP/out"; bash "$ROOT/scripts/package-app.sh" "$TMP/app" "$1" "$TMP/out" >"$TMP/log" 2>&1; }
refused(){ if package "$2"; then fail "accepted $1"; fi; [[ -s $TMP/log ]] || fail "no message for $1"; [[ -z $(ls -A "$TMP/out" 2>/dev/null) ]] || fail "left output for $1"; }

app; package 1.2.3 || { cat "$TMP/log"; fail 'refused a good app'; }
zip=ReversiWpf-1.2.3.zip
[[ $(ls "$TMP/out" | sort | tr '\n' ' ') == "$zip $zip.sha256 " ]] || fail "files: $(ls "$TMP/out")"
(cd "$TMP/out" && sha256sum -c --quiet "$zip.sha256") || fail 'checksum'
python3 -I - "$TMP/out/$zip" "$ROOT/LICENSE" <<'P' || fail 'zip content'
import sys, zipfile
z = zipfile.ZipFile(sys.argv[1])
d = 'ReversiWpf-1.2.3/'
assert sorted(z.namelist()) == [d + 'LICENSE', d + 'ReversiWpf.exe', d + 'ReversiWpf.exe.config'], z.namelist()
assert z.read(d + 'ReversiWpf.exe') == b'MZexe'
assert z.read(d + 'LICENSE') == open(sys.argv[2], 'rb').read()
P

app; rm "$TMP/app/ReversiWpf.exe"; refused 'a missing exe' 1.2.3
app; rm "$TMP/app/ReversiWpf.exe.config"; refused 'a missing config' 1.2.3
app; : >"$TMP/app/ReversiWpf.exe"; refused 'an empty exe' 1.2.3
app; printf 'text' >"$TMP/app/ReversiWpf.exe"; refused 'an exe without the MZ mark' 1.2.3
app; : >"$TMP/app/System.Resources.Extensions.dll"; refused 'an extra DLL' 1.2.3
app; : >"$TMP/app/ReversiWpf.pdb"; refused 'debug symbols' 1.2.3
app; refused 'an empty version' ''
app; refused 'a path as the version' ../1.2.3
app; refused 'a version with a prefix' v1.2.3

# The release must build, test and package before it creates the tag: a rerun after the tag exists makes no release.
python3 -I - "$ROOT" <<'P' || fail 'workflows'
import pathlib, re, sys
root = pathlib.Path(sys.argv[1])
release = (root/'.github/workflows/release-tag.yml').read_text()
ci = (root/'.github/workflows/ci.yml').read_text()
action = (root/'.github/actions/windows-app/action.yml').read_text()
installer_test = (root/'scripts/test-installer.ps1').read_text()
iss = (root/'installer/reversiwpf.iss').read_text()
def in_order(text, names):
    order = [text.index(x) for x in names]
    assert order == sorted(order), names
in_order(release, ('github-tag-action@', './.github/actions/windows-app', 'download-artifact@', 'package-app.sh', 'release-action@'))
in_order(action, ('build-app.ps1', 'smoke-app.ps1', 'build-installer.ps1', 'test-installer.ps1', 'name: installer'))
assert './.github/actions/windows-app' in ci, 'pull requests must build and test the installer too'
assert 'continue-on-error' not in action + release
assert re.search(r'dry_run: true', release), 'the tag action must only compute the version'
assert re.search(r'artifactErrorsFailBuild: true', release)
assert re.search(r'immutableCreate: true', release), 'a release must not be public before its files are attached'
assert re.search(r'commit: \$\{\{ github\.sha \}\}', release)
assert release.count('contents: write') == 1
assert re.search(r'needs: version\n', release) and re.search(r'needs: \[version, build\]', release)
run = re.search(r'(?ms)^function Run\b.*?^}', installer_test)
assert run and "'/NOCLOSEAPPLICATIONS'" in run.group(), 'installer test Run must disable closing applications'
update_args = re.search(r'(?m)^\$updateArgs\s*=\s*@\(([^\n]*)\)', installer_test)
assert update_args and "'/NOCLOSEAPPLICATIONS'" in update_args.group(1), 'update installer test must disable closing applications'
# Inno Setup defaults CloseApplications to yes; keep the distributable installer on that default.
assert not re.search(r'(?im)^\s*CloseApplications\s*=\s*no\s*$', iss), 'installer must keep CloseApplications=yes'
P

# Installed copies are found by these values, so they must never change.
iss="$ROOT/installer/reversiwpf.iss"
for line in 'AppId={{A0F5E99B-E37E-40BE-9D77-1D897347D430}' 'AppName=ReversiWpf' 'DefaultDirName={autopf}\ReversiWpf' 'PrivilegesRequired=lowest'; do
  grep -Fxq "$line" "$iss" || fail "installer: $line"
done
if LC_ALL=C grep -nP '[^\x00-\x7F]' "$iss"; then fail 'installer: Inno Setup reads other characters in the code page of the machine'; fi
echo 'ok package-app'
