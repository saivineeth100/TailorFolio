#!/usr/bin/env bash
# Installation is a separate operator decision after a compatible web release.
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

install_worker() {
  local unit path occupied
  # Inspect cluster roles and relations before creating the OS identity.
  occupied=$(worker_admin -Atq -F '|' -c '\du' -c '\d' |
    awk -F '|' '$1 == "tailorfolio_worker" || ($1 == "public" && ($2 == "worker_schedule" || $2 == "worker_finished"))')
  if [[ -n $occupied ]] || id tailorfolio_worker &>/dev/null || getent group tailorfolio_worker >/dev/null; then
    echo 'Existing worker identity or views require operator review.' >&2
    return 1
  fi
  for unit in tailorfolio-worker.{service,timer}; do
    if systemctl cat "$unit" &>/dev/null; then echo "Existing unit: $unit" >&2; return 1; fi
  done
  for path in /etc/systemd/system/tailorfolio-worker.{service,timer} /var/lib/tailorfolio-worker; do
    if [[ -e $path || -L $path ]]; then echo "Existing worker path: $path" >&2; return 1; fi
  done
  useradd --system --user-group --no-create-home --shell /usr/sbin/nologin tailorfolio_worker
  runuser -u postgres -- createuser -h /var/run/postgresql -p 5432 \
    --no-superuser --no-createdb --no-createrole tailorfolio_worker
  worker_admin < deploy/worker.sql
  install -m 644 deploy/tailorfolio-worker.{service,timer} /etc/systemd/system/
  systemctl daemon-reload
  systemctl start tailorfolio-worker.service
  systemctl enable --now tailorfolio-worker.timer
}

check_worker() {
  local attempt
  if worker_enabled && id tailorfolio_worker &>/dev/null &&
      [[ $(systemctl show tailorfolio-worker.service -p User --value) == tailorfolio_worker ]]; then
    echo 'Restoring database access for the enabled private worker.'
    worker_admin < deploy/worker.sql || return 1
  elif [[ $1 == true ]]; then
    echo 'Web release active. Installing the private worker.'
    install_worker
  else
    echo '::warning::Worker readiness unconfirmed. Check timer, last batch and database access before enabling queue workloads.'
    return 0
  fi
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

if [[ ${BASH_SOURCE[0]} == "$0" ]]; then check_worker "${1:-false}"; fi
