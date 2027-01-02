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
# Exercise the actual release gate before replacing it for the rollback tests.
(
  cd "$base"
  mkdir site
  echo index > site/index.html
  curl() {
    case "${!#}" in
      */.well-known/oauth-protected-resource/mcp)
        if [[ " $* " == *" -f "* ]]; then
          printf '{"authorization_servers":["https://%s/"]}' "$domain"
        else
          echo "$metadata_status"
        fi ;;
      */.well-known/oauth-authorization-server|*/oauth/jwks) echo "$issuer_status" ;;
      */.well-known/oauth-protected-resource/mcp/) echo "$alias_status" ;;
      */mcp/) echo "$post_status" ;;
      */mcp|*/v1/*) echo 401 ;;
      */health/live) echo 204 ;;
      *) cat site/index.html ;;
    esac
  }
  issuer_status=200
  post_status=401
  for metadata_status in 200 503; do
    alias_status=$metadata_status
    check_origin
    if [[ $metadata_status == 200 ]]; then
      issuer_status=404
      if check_origin; then exit 1; fi
      issuer_status=200
    fi
    alias_status=404
    if check_origin; then exit 1; fi
  done
  alias_status=$metadata_status
  post_status=302
  if check_origin; then exit 1; fi
)
echo 'Verified both MCP paths and metadata aliases with and without an issuer.'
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
# Exercise the host scripts with isolated files and simulated OS services.
(
  fixture=$base/machine
  mkdir -p "$fixture"/{units,sites,cert}
  cp -R . "$fixture/deploy"
  cd "$fixture"
  # Redirect absolute deployment paths into the fixture, including inside functions.
  sed -i -e "s|/opt/tailorfolio|$fixture/base|g" -e "s|/etc/systemd/system|$fixture/units|g" \
    -e "s|/etc/nginx/sites-enabled/zz-tailorfolio|$fixture/sites/site|g" \
    -e "s|/var/lib/tailorfolio|$fixture/data|g" -e 's|^cert=.*|cert=$fixture/cert|' deploy/setup.sh
  printf 'touch "$1/dotnet"\n' >deploy/runtime.sh
  export fixture
  apt-get() { echo "$*" >>"$fixture/packages"; }
  # Simulate Debian without Node's runtime library, even when CI already has it.
  dpkg-query() {
    if [[ ${!#} == libatomic1 && ! -f $fixture/atomic-installed ]]; then return 1; fi
    printf installed
  }
  nginx() { echo 'include /etc/nginx/sites-enabled/*;'; }
  pg_isready() { return 0; }
  pg_lsclusters() { :; }
  openssl() { test -s "$fixture/cert/fullchain.pem"; }
  certbot() {
    [[ $1 == certonly && $* == *--agree-tos* ]] || return 1
    echo cert >"$fixture/cert/fullchain.pem"
    echo key >"$fixture/cert/privkey.pem"
    echo issued >>"$fixture/actions"
  }
  systemctl() {
    case "$1" in
      is-enabled|is-active) [[ -f $fixture/enabled ]] ;;
      show)
        case "$4" in
          User) echo tailorfolio_worker ;;
          Result) echo success ;;
          ExecMainExitTimestampMonotonic) echo 100 ;;
          *) exit 1 ;;
        esac ;;
      cat) return 1 ;;
      daemon-reload|start|reload) : ;;
      enable) if [[ $* == *worker.timer* ]]; then touch "$fixture/enabled"; fi ;;
      *) exit 1 ;;
    esac
  }
  runuser() {
    if [[ $2 == tailorfolio_worker ]]; then
      [[ ${!#} == --check-worker ]]
    elif [[ $4 == createuser ]]; then
      echo "${!#}" >>"$fixture/roles"
      echo "${!#}" >>"$fixture/actions"
    elif [[ $* == *'-c \du'* ]]; then
      cat "$fixture/roles"
    elif [[ $* == *-lAt* ]]; then
      echo 'postgres|postgres'
    else
      cmp - "$fixture/deploy/worker.sql"
      echo access >>"$fixture/actions"
    fi
  }
  id() { [[ -f $fixture/${!#} ]] || return 1; echo 998; }
  getent() { [[ $1 == passwd ]] || return 2; echo "$2:x:998:998::/home/$2:/usr/sbin/nologin"; }
  useradd() { touch "$fixture/${!#}"; }
  export -f apt-get dpkg-query nginx pg_isready pg_lsclusters openssl certbot systemctl runuser id getent useradd
  touch roles
  bash deploy/setup.sh true
  grep -Eq "^install .*\blibatomic1\b" packages
  touch atomic-installed
  test -f base/dotnet
  test -s units/tailorfolio.service
  test -s sites/site
  # Stale markers must not hide a missing login, account, service or runtime.
  : > roles
  unlink tailorfolio_api
  unlink units/tailorfolio.service
  unlink base/dotnet
  bash deploy/setup.sh
  bash deploy/setup.sh
  [[ $(grep -wc libatomic1 packages) == 1 ]]
  test -f tailorfolio_api
  test -s units/tailorfolio.service
  test -f base/dotnet
  source deploy/identity.sh
  source deploy/worker.sh
  base=$fixture/base
  units=$fixture/units
  state=$fixture/data-worker
  echo tailorfolio_worker >>roles
  if reconcile_worker; then exit 1; fi
  test ! -f "$base/.worker"
  sed -i '/^tailorfolio_worker$/d' roles
  check_worker
  test -f enabled
  sed -i '/^tailorfolio_worker$/d' roles
  unlink tailorfolio_worker
  unlink units/tailorfolio-worker.service
  check_worker
  check_worker
  test -s units/tailorfolio-worker.service
  grep -Fxq 'EnvironmentFile=-/opt/tailorfolio/current/demo-api.conf' units/tailorfolio.service
  grep -Fxq 'StateDirectory=tailorfolio tailorfolio-pdf' units/tailorfolio.service
  for unit in units/tailorfolio{,-worker}.service; do
    grep -Fxq 'EnvironmentFile=-/opt/tailorfolio/current/demo-measurement.conf' "$unit"
  done
  diff -u <(printf '%s\n' tailorfolio_api issued tailorfolio_api tailorfolio_worker access tailorfolio_worker access access) actions
  echo 'Verified fresh setup, repeated deployment and missing API and worker recovery.'
)

# Test the SSH trust decision without contacting the production server.
mkdir -p "$base"/{api,site,deploy,renderer}
cp send.sh "$base/deploy/"
cd "$base"
ssh-keygen -q -t rsa -b 2048 -N '' -f host
export SSH_HOST_FINGERPRINT SERVER_IP=127.0.0.1 SSH_USER=example SSH_KEY=fixture
SSH_HOST_FINGERPRINT=$(ssh-keygen -E sha256 -lf host.pub | awk '{print $2}')
ssh-keyscan() { awk '{ print "fixture", $1, $2 }' host.pub; }
ssh() {
  [[ $* == *StrictHostKeyChecking=yes* ]] || exit 1
  tar -tzf - | grep -Fx 'renderer/' >/dev/null
  [[ $* == *"agree=${EXPECTED_AGREE:-false};"* ]] || exit 1
  [[ $* == *"-p ${SSH_PORT:-222} "* ]] || exit 1
  touch connected
}
export -f ssh-keyscan ssh
bash deploy/send.sh
test -f connected
unlink connected
SSH_PORT=22 LETSENCRYPT_AGREE_TOS=true EXPECTED_AGREE=true bash deploy/send.sh
test -f connected
unlink connected
if SSH_PORT=65536 bash deploy/send.sh 2>failure.log; then exit 1; fi
grep -q 'Invalid SSH port' failure.log
if SSH_HOST_FINGERPRINT=wrong bash deploy/send.sh 2>failure.log; then exit 1; fi
grep -q 'fingerprint mismatch' failure.log
test ! -f connected
echo 'Verified a mismatched host key stops the release before login.'
