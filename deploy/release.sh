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
  "${request[@]}" -f "$url/" | cmp -s - site/index.html || return 1
  "${request[@]}" -f "$url/admin/editor/" | cmp -s - site/admin/index.html || return 1
  "${request[@]}" -f "$url/admin/" | cmp -s - site/admin/index.html || return 1
  request+=(-o /dev/null -w '%{http_code}')
  [[ $("${request[@]}" "$url/health/live") == 204 ]] &&
    [[ $("${request[@]}" "$url/v1/access/editor") == 401 ]] &&
    [[ $("${request[@]}" "$url/v1/access/admin") == 401 ]] &&
    [[ $("${request[@]}" "$url/v1/designs?kind=component") == 401 ]] &&
    [[ $("${request[@]}" -X POST "$url/mcp") == 401 ]]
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

apply_migrations() {
  echo 'Applying pending EF Core migrations and API grants.'
  "$@" -v ON_ERROR_STOP=1 --single-transaction -f - < deploy/migrate.sql
}

main() {
  exec 9>/run/lock/tailorfolio-deploy.lock
  flock -n 9
  grep -Fq '<base href="/"' site/index.html
  grep -Fq '<base href="/admin/"' site/admin/index.html
  cmp -s site/admin/editor/index.html site/admin/index.html
  for assembly in Api Mcp Public; do test -s "api/TailorFolio.$assembly.dll"; done
  if [[ $1 == setup ]]; then
    bash deploy/setup.sh
  elif [[ ! -f $base/.ready ]]; then
    echo 'Run Verify TailorFolio on main with first-time setup enabled.' >&2
    exit 1
  fi
  source deploy/runtime.sh
  if ! has_runtime "$base/dotnet"; then
    echo 'ASP.NET Core 11 is missing. Run the setup workflow on main.' >&2
    exit 1
  fi
  apply_migrations runuser -u postgres -- psql -Xq -h /var/run/postgresql -p 5432 -d tailorfolio
  echo 'Checking the TailorFolio catalog.'
  runuser -u tailorfolio_api -- psql -X -h /var/run/postgresql -p 5432 -d tailorfolio -Atc \
    "SELECT 1 FROM built_in_components WHERE \"Id\" = 'heading' AND \"Version\" = 1" | grep -qx 1
  runuser -u tailorfolio_api -- psql -X -h /var/run/postgresql -p 5432 -d tailorfolio -Atc \
    "SELECT 1 FROM \"AspNetRoles\" WHERE \"Id\" = 'User'" | grep -qx 1
  if ! runuser -u tailorfolio_api -- psql -X -h /var/run/postgresql -p 5432 -d tailorfolio \
    -v ON_ERROR_STOP=1 -q < deploy/readiness.sql; then
    echo "Profile, matching, grant or draft schema unavailable. Check migration history, grants and row security." >&2
    return 1
  fi
  echo "Profile, matching, client grant and draft tables, API grants and forced row security verified."
  if [[ $1 == setup ]]; then touch "$base/.ready"; fi
  local release
  release=$(mktemp -d "$base/releases/release-XXXXXXXX")
  cp -R api site "$release/"
  chmod -R u=rwX,go=rX "$release"
  activate "$release"
  bash deploy/worker.sh "${2:-false}"
  # Keep two prior releases for operator rollback. Never prune the current target.
  find "$base/releases" -mindepth 1 -maxdepth 1 -type d -name 'release-*' \
    ! -samefile "$release" -printf '%T@ %p\n' | sort -rn | tail -n +3 |
    while read -r _ old; do rm -rf -- "$old"; done
}

if [[ ${BASH_SOURCE[0]} == "$0" ]]; then main "$@"; fi
