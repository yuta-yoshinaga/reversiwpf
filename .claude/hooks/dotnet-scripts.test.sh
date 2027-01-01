#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
mkdir -p "$TMP/repo/scripts" "$TMP/bin"; cp "$ROOT/global.json" "$TMP/repo/global.json"; cp "$ROOT/scripts/dotnet.sh" "$ROOT/scripts/test.sh" "$ROOT/scripts/lint.sh" "$TMP/repo/scripts/"
cat >"$TMP/bin/dotnet" <<'D'
#!/usr/bin/env bash
if [[ ${1:-} == --list-sdks ]]; then printf '%s\n' "${SDK_LIST:-10.0.405 [/fake]}"; exit 0; fi
printf '%s\n' "$*" >>"$LOG"
if [[ ${1:-} == --version ]]; then [[ ${SDK_LIST:-10.0.405} == 10.0.* ]] || exit 1; echo '10.0.405'; exit 0; fi
r=; while (($#)); do if [[ $1 == --results-directory ]]; then r=$2; shift 2; else shift; fi; done
[[ -n $r ]] || exit "${RC:-0}"
mkdir -p "$r"; case ${MODE:-ok} in none) exit 0;; zero) n=0;p=0;; failed) n=2;p=1;; *) n=2;p=2;; esac
echo "<TestRun><ResultSummary><Counters total=\"$n\" executed=\"$n\" passed=\"$p\" failed=\"$((n-p))\"/></ResultSummary></TestRun>" >"$r/x.trx"
[[ ${MODE:-ok} != nocov ]] && echo '<coverage/>' >"$r/coverage.cobertura.xml"
exit "${RC:-0}"
D
cat >"$TMP/bin/docker" <<'D'
#!/usr/bin/env bash
if [[ $1 == kill ]]; then echo "$*" >>"$LOG"; exit 0; fi
printf '%s\n' "$*" >>"$LOG"
sleep 30
D
chmod +x "$TMP/bin/"*; export PATH="$TMP/bin:$PATH" LOG="$TMP/log" XDG_CACHE_HOME="$TMP/cache"
# Waits until the docker stub has started, so the signal cannot arrive before the wrapper is ready.
await_docker(){ for _ in {1..200}; do if grep -q '^run ' "$LOG"; then return; fi; sleep .05; done; echo 'FAIL docker did not start'; cat "$LOG"; cat "$TMP/out"; exit 1; }
runfail(){ if "$@" >"$TMP/out" 2>&1; then echo "FAIL accepted $*"; exit 1; fi; }
runfail env MODE=none bash "$TMP/repo/scripts/test.sh"
runfail env MODE=zero bash "$TMP/repo/scripts/test.sh"
runfail env MODE=failed bash "$TMP/repo/scripts/test.sh"
: >"$LOG"; env MODE=ok TEST_RESULTS_DIR="$TMP/result" bash "$TMP/repo/scripts/test.sh" --filter FullyQualifiedName~X >"$TMP/out"
grep -q '^tests: 2 passed$' "$TMP/out"; grep -q -- '--filter FullyQualifiedName~X' "$LOG"
# The settings of the SDK are written by one command before the two parallel builds.
: >"$LOG"; bash "$TMP/repo/scripts/lint.sh" >"$TMP/out" 2>&1
prep=$(grep -n '^nuget list source$' "$LOG" | cut -d: -f1); first_build=$(grep -n '^build ' "$LOG" | head -1 | cut -d: -f1); [[ -n $prep && $prep -lt $first_build && $(grep -c '^build ' "$LOG") == 3 ]] || { echo 'FAIL lint does not prepare the SDK before three builds'; cat "$LOG"; exit 1; }
: >"$LOG"; rc=0; env RC=7 bash "$TMP/repo/scripts/lint.sh" >"$TMP/out" 2>&1 || rc=$?
[[ $rc == 7 ]] || { echo "FAIL lint returned $rc instead of 7"; exit 1; }
! grep -q '^build ' "$LOG" || { echo 'FAIL lint builds after the preparation failed'; exit 1; }
SDK_LIST='10.0.405 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" --version >"$TMP/out"
grep -q '^--version$' "$LOG" || { echo 'FAIL host dotnet not selected for 10.0 SDK'; exit 1; }
: >"$LOG"
SDK_LIST='3.1.426 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" & sdk_pid=$!
await_docker; kill -TERM "$sdk_pid" 2>/dev/null || :; wait "$sdk_pid" 2>/dev/null || :
grep -q '^kill reversiwpf-dotnet-' "$LOG" || { echo 'FAIL docker not selected for 3.1-only SDK'; exit 1; }
sdk_version=$(python3 -c 'import json; print(json.load(open("'"$TMP/repo/global.json"'"))["sdk"]["version"])')
grep -q "mcr.microsoft.com/dotnet/sdk:$sdk_version" "$LOG" || { echo 'FAIL default Docker SDK image is not 10.0'; exit 1; }
: >"$LOG"
SDK_LIST='9.10.0 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" & sdk_pid=$!
await_docker; kill -TERM "$sdk_pid" 2>/dev/null || :; wait "$sdk_pid" 2>/dev/null || :
grep -q '^kill reversiwpf-dotnet-' "$LOG" || { echo 'FAIL docker selected for non-leading 10.0 SDK'; exit 1; }
mkdir -p "$TMP/no-docker"
ln -s "$TMP/bin/dotnet" "$TMP/no-docker/dotnet"
ln -s /bin/bash "$TMP/no-docker/bash"
ln -s /usr/bin/grep "$TMP/no-docker/grep"
ln -s /usr/bin/dirname "$TMP/no-docker/dirname"
ln -s /usr/bin/sed "$TMP/no-docker/sed"
rc=0; PATH="$TMP/no-docker" SDK_LIST='3.1.426 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" 2>&1 || rc=$?
[[ $rc == 127 ]] && grep -q 'no SDK that fits global.json, and docker is unavailable' "$TMP/out" || { echo 'FAIL missing docker did not explain SDK fallback'; cat "$TMP/out"; exit 1; }
# Without any dotnet. The machine may have a real one, so the search path holds only the needed tools.
mkdir -p "$TMP/no-dotnet"; ln -s "$TMP/bin/docker" "$TMP/no-dotnet/docker"
for tool in bash dirname grep id mkdir sed sleep; do ln -s "$(command -v "$tool")" "$TMP/no-dotnet/$tool"; done
: >"$LOG"
PATH="$TMP/no-dotnet" XDG_CACHE_HOME="$TMP/cache" bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" & pid=$!; await_docker; kill -TERM "$pid"
for _ in {1..40}; do kill -0 "$pid" 2>/dev/null || break; sleep .1; done
if kill -0 "$pid" 2>/dev/null; then echo 'FAIL wrapper did not exit promptly'; kill -KILL "$pid"; exit 1; fi
wait "$pid" || :; grep -q '^kill reversiwpf-dotnet-' "$LOG" || { echo 'FAIL docker kill missing'; exit 1; }
echo 'dotnet scripts: ok'
