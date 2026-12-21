#!/usr/bin/env bash
set -euo pipefail
: "${SERVER_IP:?Missing SERVER_IP secret}" "${SSH_KEY:?Missing SSH_KEY secret}"
: "${SSH_HOST_KEY:?Missing SSH_HOST_KEY secret or variable}" "${SSH_USER:?Missing SSH_USER secret or variable}"
umask 077
keys=$(mktemp -d)
trap 'rm -rf "$keys"' EXIT
printf '%s\n' "$SSH_KEY" | tr -d '\r' > "$keys/deploy"
unset SSH_KEY
printf 'tailorfolio %s\n' "$SSH_HOST_KEY" > "$keys/known_hosts"

# Only the explicit dispatch input enables host setup and the initial schema.
mode=release
if [[ ${SETUP:-false} == true ]]; then mode=setup; fi
remote=$(cat <<'REMOTE'
set -eu
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cd "$work"
tar -xzf -
if [ "$(id -u)" = 0 ]; then
  bash deploy/release.sh "$mode"
else
  sudo -n bash deploy/release.sh "$mode"
fi
REMOTE
)
tar -czf - api site deploy catalog.sql |
  ssh -T -i "$keys/deploy" -p 222 -l "$SSH_USER" \
    -o BatchMode=yes -o IdentitiesOnly=yes -o ConnectTimeout=15 \
    -o StrictHostKeyChecking=yes -o HostKeyAlias=tailorfolio \
    -o UserKnownHostsFile="$keys/known_hosts" \
    -- "$SERVER_IP" "mode=$mode; $remote"
