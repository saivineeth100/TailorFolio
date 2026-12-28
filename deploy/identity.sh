#!/usr/bin/env bash
# Shared by host setup and worker recovery. Use the maintenance database even
# when the application database does not exist yet.
postgres_tool() (
  cd /
  runuser -u postgres -- "$@"
)

peer_roles() {
  postgres_tool psql -XAtq -v ON_ERROR_STOP=1 -h /var/run/postgresql -p 5432 -d postgres -c '\du' |
    cut -d '|' -f 1
}

ensure_login() {
  local roles
  roles=$(peer_roles) || return 1
  if ! grep -Fxq "$1" <<< "$roles"; then
    postgres_tool createuser -h /var/run/postgresql -p 5432 --no-superuser --no-createdb --no-createrole "$1"
  fi
}

ensure_account() {
  local name=$1
  if ! id "$name" &>/dev/null; then
    local group=(--user-group)
    if getent group "$name" >/dev/null; then group=(--gid "$name"); fi
    useradd --system "${group[@]}" --no-create-home --shell /usr/sbin/nologin "$name"
  fi
  [[ $(id -u "$name") != 0 && $(getent passwd "$name" | cut -d: -f7) == /usr/sbin/nologin ]] || {
    echo "Unexpected service account: $name" >&2
    return 1
  }
  ensure_login "$name"
}
