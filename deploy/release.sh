#!/usr/bin/env bash
# Invoked as root in an unpacked, verified GitHub Actions release.
set -Eeuo pipefail
trap 'echo "TailorFolio release failed at line $LINENO." >&2' ERR
umask 022
base=/opt/tailorfolio
domain=tailorfolio.saivineeth.com

switch_to() {
  ln -sfn "$1" "$base/.next"
  mv -Tf "$base/.next" "$base/current"
}

check_origin() {
  local request=(curl -q -sS --max-time 5 --noproxy '*' --resolve "$domain:443:127.0.0.1")
  local url="https://$domain"
  local route
  for route in / /admin/ /admin/editor/ /admin/users/; do
    "${request[@]}" -f "$url$route" | cmp -s - site/index.html || return 1
  done
  local body=("${request[@]}" -f)
  request+=(-o /dev/null -w '%{http_code}')
  # Without an issuer the API deliberately keeps discovery unavailable on both paths.
  local metadata="$url/.well-known/oauth-protected-resource/mcp" status
  status=$("${request[@]}" "$metadata") || return 1
  [[ $status == 200 || $status == 503 ]] || return 1
  [[ $("${request[@]}" "$metadata/") == "$status" ]] || return 1
  if [[ $status == 200 ]]; then
    local issuer
    issuer=$("${body[@]}" "$metadata" | python3 -c 'import json,sys; print(json.load(sys.stdin)["authorization_servers"][0])') || return 1
    if [[ $issuer == "$url/" ]]; then
      [[ $("${request[@]}" "$url/.well-known/oauth-authorization-server") == 200 ]] || return 1
      [[ $("${request[@]}" "$url/oauth/jwks") == 200 ]] || return 1
    fi
  fi
  [[ $("${request[@]}" "$url/health/live") == 204 ]] &&
    [[ $("${request[@]}" "$url/v1/access/editor") == 401 ]] &&
    [[ $("${request[@]}" "$url/v1/access/admin") == 401 ]] &&
    [[ $("${request[@]}" "$url/v1/designs?kind=component") == 401 ]] &&
    [[ $("${request[@]}" -X POST "$url/mcp") == 401 ]] &&
    [[ $("${request[@]}" -X POST "$url/mcp/") == 401 ]]
}

activate() {
  local release=$1 previous
  previous=$(readlink "$base/current" || true)
  switch_to "$release"
  if systemctl restart tailorfolio.service; then
    for attempt in {1..30}; do
      if systemctl is-active --quiet tailorfolio.service && check_origin; then
        echo 'Public and private routes, public liveness and API/MCP authentication checks passed.'
        return 0
      fi
      sleep 1
    done
  fi

  echo 'Health check failed. Reverting TailorFolio.' >&2
  if [[ -n $previous ]]; then
    switch_to "$previous"
    systemctl restart tailorfolio.service
  else
    systemctl stop tailorfolio.service
    unlink "$base/current"
  fi
  return 1
}

apply_grants() {
  "$@" -v ON_ERROR_STOP=1 --single-transaction -f - < deploy/api-access.sql
}

main() {
  exec 9>/run/lock/tailorfolio-deploy.lock
  flock -n 9
  grep -Fq '<base href="/"' site/index.html
  test -s site/pdfjs/pdf.worker.min.mjs
  test -x renderer/node
  [[ $(uname -m) == x86_64 ]] || { echo 'The bundled Chromium renderer requires Linux x64.' >&2; exit 1; }
  for assembly in Api Mcp Public; do test -s "api/TailorFolio.$assembly.dll"; done
  bash deploy/setup.sh "${1:-false}"
  # The upload directory can be root-only. Stage a readable, root-owned release
  # before running the same EF startup path without a web server or API credentials.
  local release
  release=$(mktemp -d "$base/releases/release-XXXXXXXX")
  cp -R api site renderer deploy/demo-{api,measurement}.conf "$release/"
  chmod -R u=rwX,go=rX "$release"
  # Render before migrations and activation. The upload path can be inaccessible to the service user.
  (cd "$release" && runuser -u tailorfolio_api -- env -i PATH=/usr/bin:/bin \
    bash -s -- "$base/dotnet" "$release/renderer") < deploy/check-renderer.sh
  echo 'Applying pending EF Core migrations.'
  (cd "$release/api" && runuser -u postgres -- env -i HOME=/var/lib/postgresql \
    'ConnectionStrings__TailorFolio=Host=/var/run/postgresql;Port=5432;Database=tailorfolio;Username=postgres' \
    "$base/dotnet" TailorFolio.Api.dll --migrate-only)
  apply_grants runuser -u postgres -- psql -Xq -h /var/run/postgresql -p 5432 -d tailorfolio
  if ! runuser -u tailorfolio_api -- psql -X -h /var/run/postgresql -p 5432 -d tailorfolio \
    -v ON_ERROR_STOP=1 -q < deploy/api-access.sql; then
    echo "Profile, matching, grant or draft schema unavailable. Check migration history, grants and row security." >&2
    return 1
  fi
  echo "Profile, matching, client grant and draft tables, API grants and forced row security verified."
  activate "$release"
  bash deploy/worker.sh
  # Keep two prior releases for operator rollback. Never prune the current target.
  find "$base/releases" -mindepth 1 -maxdepth 1 -type d -name 'release-*' \
    ! -samefile "$release" -printf '%T@ %p\n' | sort -rn | tail -n +3 |
    while read -r _ old; do rm -rf -- "$old"; done
}

if [[ ${BASH_SOURCE[0]} == "$0" ]]; then main "$@"; fi
