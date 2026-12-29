#!/usr/bin/env bash
# Called after web activation under the deployment lock.
set -euo pipefail

worker_enabled() {
  systemctl is-enabled --quiet tailorfolio-worker.timer &&
    systemctl is-active --quiet tailorfolio-worker.timer
}

worker_ready() {
  worker_enabled &&
    [[ $(systemctl show tailorfolio-worker.service -p Result --value) == success ]] &&
    [[ $(systemctl show tailorfolio-worker.service -p ExecMainExitTimestampMonotonic --value) =~ ^[1-9][0-9]*$ ]] &&
    runuser -u tailorfolio_worker -- env -i -C /opt/tailorfolio/current/api \
      'ConnectionStrings__Worker=Host=/var/run/postgresql;Database=tailorfolio;Username=tailorfolio_worker' \
      /opt/tailorfolio/dotnet TailorFolio.Api.dll --check-worker
}

worker_admin() {
  runuser -u postgres -- psql -X -h /var/run/postgresql -p 5432 -d tailorfolio \
    -v ON_ERROR_STOP=1 "$@"
}

reconcile_worker() {
  local unit occupied
  local marker=$base/.worker
  for unit in tailorfolio-worker.{service,timer}; do
    if [[ -L $units/$unit ]]; then echo "Unexpected symlink: $unit" >&2; return 1; fi
    if [[ ! -f $marker && -f $units/$unit ]] && ! cmp -s "deploy/$unit" "$units/$unit"; then
      echo "Unmanaged worker unit: $unit" >&2
      return 1
    fi
  done
  # Releases predating the marker installed these same units. Without either
  # unit, refuse to claim unrelated identities, views or private state.
  if [[ ! -f $marker && ! -f $units/tailorfolio-worker.service && ! -f $units/tailorfolio-worker.timer ]]; then
    occupied=$(worker_admin -Atq -F '|' -c '\du' -c '\d' |
      awk -F '|' '$1 == "tailorfolio_worker" || ($1 == "public" && ($2 == "worker_schedule" || $2 == "worker_finished" || $2 == "worker_measurement_links"))') || return 1
    if [[ -n $occupied || -e $state || -L $state ]] || id tailorfolio_worker &>/dev/null ||
        getent group tailorfolio_worker >/dev/null; then
      echo 'Unmanaged worker identity, state or views.' >&2
      return 1
    fi
  fi
  touch "$marker"
  ensure_account tailorfolio_worker
  worker_admin < deploy/worker.sql
  install -m 644 deploy/tailorfolio-worker.{service,timer} "$units/"
  systemctl daemon-reload
  [[ $(systemctl show tailorfolio-worker.service -p User --value) == tailorfolio_worker ]] || {
    echo 'Unexpected worker service identity.' >&2
    return 1
  }
  if ! worker_enabled; then
    systemctl start tailorfolio-worker.service
    systemctl enable --now tailorfolio-worker.timer
  fi
}

check_worker() {
  local attempt
  reconcile_worker
  # Let the timer retry a batch that failed while the database was absent.
  for attempt in {1..90}; do
    if worker_ready; then
      echo 'Worker timer, last batch and database views verified.'
      return 0
    fi
    sleep 1
  done
  echo "Worker did not become ready. Check service logs and database access." >&2
  return 1
}

if [[ ${BASH_SOURCE[0]} == "$0" ]]; then
  source deploy/identity.sh
  base=/opt/tailorfolio
  units=/etc/systemd/system
  state=/var/lib/tailorfolio-worker
  check_worker
fi
