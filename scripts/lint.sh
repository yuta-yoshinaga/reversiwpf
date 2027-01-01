#!/usr/bin/env bash
# Compile the WPF application and both test projects with warnings as errors, side by side.
set -uo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
out=$(mktemp) || exit 1
update_out=$(mktemp) || { rm -f "$out"; exit 1; }
trap 'rm -f "$out" "$update_out"' EXIT
# On an empty cache, two first starts at once crash while they write the same SDK and
# NuGet settings, so let one short command write them before the parallel builds.
"$root/scripts/dotnet.sh" nuget list source >"$out" 2>&1 || { status=$?; cat "$out"; exit "$status"; }
build() { "$root/scripts/dotnet.sh" build "$1" --no-incremental -warnaserror; }
build "$root/ReversiWpf/ReversiWpf.csproj" >"$out" 2>&1 &
app=$!
build "$root/tools/UpdateTest/UpdateTest.csproj" >"$update_out" 2>&1 &
update=$!
build "$root/ReversiWpf.Tests/ReversiWpf.Tests.csproj"
tests_status=$?
wait "$app"
app_status=$?
wait "$update"
update_status=$?
cat "$out"
cat "$update_out"
if ((app_status)); then exit "$app_status"; fi
if ((update_status)); then exit "$update_status"; fi
exit "$tests_status"
