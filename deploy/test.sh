#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
for file in *.sh; do bash -n "$file"; done
source ./release.sh
base=$(mktemp -d)
trap 'rm -rf "$base"' EXIT
mkdir "$base"/{first,second,broken}
systemctl() {
  case "$1" in
    restart|stop) [[ "${*:2}" == 'tailorfolio.service' ]] || exit 1 ;;
    is-active) return 0 ;;
    *) exit 1 ;;
  esac
}
sleep() { :; }
check_origin() { [[ $(readlink "$base/current") != "$base/broken" ]]; }

if activate "$base/broken"; then exit 1; fi
[[ ! -L $base/current ]]
activate "$base/first"
activate "$base/second"
if activate "$base/broken"; then exit 1; fi
[[ $(readlink "$base/current") == "$base/second" ]]
echo 'Verified first install, upgrade and rollback without touching host services.'
