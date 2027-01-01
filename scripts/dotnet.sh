#!/usr/bin/env bash
set -uo pipefail
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)
host_dotnet=$(command -v dotnet 2>/dev/null || true)
# In the repository, this command fails when no installed SDK fits global.json.
if [[ -n $host_dotnet ]] && (cd "$repo" && "$host_dotnet" --version >/dev/null 2>&1); then
  exec "$host_dotnet" "$@"
fi
if [[ -z ${REVERSIWPF_DOTNET_IMAGE:-} ]]; then
  sdk_version=$(sed -n '/"version"/{s/^[[:space:]]*"version"[[:space:]]*:[[:space:]]*"\([^" ]*\)".*/\1/p;q;}' "$repo/global.json")
  if [[ ! $sdk_version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo 'dotnet.sh: global.json must contain an SDK version in X.Y.ZZZ format' >&2
    exit 1
  fi
  image="mcr.microsoft.com/dotnet/sdk:$sdk_version"
else
  image=$REVERSIWPF_DOTNET_IMAGE
fi
if ! command -v docker >/dev/null 2>&1; then
  echo 'dotnet.sh: no SDK that fits global.json, and docker is unavailable' >&2
  exit 127
fi
current=$(pwd -P)
cache_root=${XDG_CACHE_HOME:-${HOME}/.cache}
cache="$cache_root/reversiwpf-dotnet"
if ! mkdir -p "$cache"; then
  echo "dotnet.sh: cannot create NuGet cache: $cache" >&2
  exit 1
fi
uid=$(id -u)
gid=$(id -g)
workdir=$repo
case "$current/" in
  "$repo/"*) workdir=$current ;;
esac
name="reversiwpf-dotnet-$$-${RANDOM:-0}"
cleanup() {
  docker kill "$name" >/dev/null 2>&1 || true
}
interrupted=0
trap 'interrupted=130; cleanup' INT
trap 'interrupted=143; cleanup' TERM
args=(run --rm --init --name "$name" --user "$uid:$gid" -v "$repo:$repo:rw" -v "$cache:/home/dev:rw" -w "$workdir" -e HOME=/home/dev -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 "$image" dotnet)
docker "${args[@]}" "$@" <&0 &
docker_pid=$!
set +e
wait "$docker_pid"
status=$?
set -e
if (( interrupted )); then exit "$interrupted"; fi
exit "$status"
