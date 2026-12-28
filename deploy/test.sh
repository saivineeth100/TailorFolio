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

source ./runtime.sh
fixture_runtime() {
  printf '#!/bin/sh\necho "Microsoft.NETCore.App %s [test]"\necho "Microsoft.AspNetCore.App %s [test]"\n' "$2" "$2" > "$1"
  chmod +x "$1"
}
fixture_runtime "$base/system" 11.0.2
install_runtime "$base" "$base/system"
[[ $(readlink "$base/dotnet") == "$base/system" ]]
fixture_runtime "$base/system" 11.0.0-preview.1
mkdir "$base/aspnetcore-11.0.1"
fixture_runtime "$base/aspnetcore-11.0.1/dotnet" 11.0.1
install_runtime "$base" "$base/system"
[[ $(readlink "$base/dotnet") == "$base/aspnetcore-11.0.1/dotnet" ]]
has_runtime "$base/dotnet"
echo 'Verified stable system runtime selection and private runtime reuse.'
# Normal releases reconcile only an enabled worker with a matching identity.
(
  source ./worker.sh
  systemctl() {
    case "$1" in
      is-enabled|is-active) [[ -f $base/enabled ]] ;;
      show)
        case "$4" in
          User) echo "${worker_user:-tailorfolio_worker}" ;;
          Result) echo "${result:-success}" ;;
          ExecMainExitTimestampMonotonic) echo 100 ;;
          *) exit 1 ;;
        esac ;;
      cat) return 1 ;;
      daemon-reload|start) : ;;
      enable) touch "$base/enabled" ;;
      *) exit 1 ;;
    esac
  }
  runuser() {
    if [[ $2 == postgres ]]; then
      if [[ $* == *-Atq* ]]; then
        echo "${collision:-}"
      elif [[ $4 == createuser ]]; then
        echo login >>actions
      else
        cmp - deploy/worker.sql || exit 1
        echo access >>actions
        [[ ${access_error:-false} == false ]]
      fi
    else
      [[ $2 == tailorfolio_worker && ${!#} == --check-worker ]]
    fi
  }
  id() { [[ -f $base/created ]]; }
  getent() { return 2; }
  useradd() { touch "$base/created"; }
  install() { test -f "$base/created"; }
  mkdir -p "$base/deploy"
  cp worker.sql "$base/deploy/"
  cd "$base"
  check_worker false >report
  grep -q '::warning::' report
  [[ ! -f created && ! -f actions ]]
  if collision='tailorfolio_worker||{}' install_worker; then exit 1; fi
  if collision='public|worker_finished|view|postgres' install_worker; then exit 1; fi
  [[ ! -f created && ! -f actions ]]
  check_worker true
  test -f enabled
  check_worker false >report
  grep -q 'last batch and database views verified' report
  # Repeated pushes never recreate the login or enable a disabled worker.
  worker_user=unrelated check_worker false >report
  grep -q '::warning::' report
  mv enabled disabled
  check_worker false >report
  mv disabled enabled
  diff -u <(printf '%s\n' login access access) actions
  if access_error=true check_worker false >report; then exit 1; fi
  if result=failed check_worker false >report 2>&1; then exit 1; fi
  grep -q 'did not become ready' report
)

# Test the SSH trust decision without contacting the production server.
mkdir -p "$base"/{api,site,deploy}
cp send.sh "$base/deploy/"
cd "$base"
ssh-keygen -q -t rsa -b 2048 -N '' -f host
export SSH_HOST_FINGERPRINT SERVER_IP=127.0.0.1 SSH_USER=example SSH_KEY=fixture
SSH_HOST_FINGERPRINT=$(ssh-keygen -E sha256 -lf host.pub | awk '{print $2}')
ssh-keyscan() { awk '{ print "fixture", $1, $2 }' host.pub; }
ssh() {
  [[ $* == *StrictHostKeyChecking=yes* ]] || exit 1
  cat >/dev/null
  [[ $* == *"mode=release; worker=${EXPECTED_WORKER:-false};"* ]] || exit 1
  touch connected
}
export -f ssh-keyscan ssh
bash deploy/send.sh
test -f connected
unlink connected
INSTALL_WORKER=true EXPECTED_WORKER=true bash deploy/send.sh
test -f connected
unlink connected
if SSH_HOST_FINGERPRINT=wrong bash deploy/send.sh 2>failure.log; then exit 1; fi
grep -q 'fingerprint mismatch' failure.log
test ! -f connected
echo 'Verified a mismatched host key stops the release before login.'
