#!/usr/bin/env bash
set -euo pipefail
: "${SERVER_IP:?Missing SERVER_IP secret}" "${SSH_KEY:?Missing SSH_KEY secret}"
: "${SSH_HOST_FINGERPRINT:?Missing trusted RSA host fingerprint}" "${SSH_USER:?Missing SSH_USER secret or variable}"
port=${SSH_PORT:-222}
[[ $port =~ ^[1-9][0-9]{0,4}$ && $port -le 65535 ]] || { echo 'Invalid SSH port.' >&2; exit 1; }
umask 077
keys=$(mktemp -d)
trap 'rm -rf "$keys"' EXIT
printf '%s\n' "$SSH_KEY" | tr -d '\r' > "$keys/deploy"
unset SSH_KEY
# Only trust the single RSA key that matches the fingerprint verified on the server console.
if ! ssh-keyscan -T 15 -p "$port" -t rsa "$SERVER_IP" 2>/dev/null |
  awk '$2 == "ssh-rsa" && NF == 3 { print "tailorfolio", $2, $3 }' > "$keys/known_hosts" ||
  [[ $(wc -l < "$keys/known_hosts") != 1 ]]; then
  echo 'Expected one RSA host key from the deployment server.' >&2
  exit 1
fi
fingerprint=$(ssh-keygen -lf "$keys/known_hosts" -E sha256 | awk '{ print $2 }')
if [[ $fingerprint != "$SSH_HOST_FINGERPRINT" ]]; then
  echo 'Server fingerprint mismatch. Check the RSA key through the trusted server console.' >&2
  exit 1
fi

agree=false
if [[ ${LETSENCRYPT_AGREE_TOS:-false} == true ]]; then agree=true; fi
remote=$(cat <<'REMOTE'
set -eu
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cd "$work"
echo 'Connected to the verified host. Unpacking TailorFolio.'
tar -xzf -
if [ "$(id -u)" = 0 ]; then
  bash deploy/release.sh "$agree"
else
  sudo -n bash deploy/release.sh "$agree"
fi
REMOTE
)
tar -czf - api site deploy renderer |
  ssh -T -i "$keys/deploy" -p "$port" -l "$SSH_USER" \
    -o BatchMode=yes -o IdentitiesOnly=yes -o ConnectTimeout=15 \
    -o StrictHostKeyChecking=yes -o HostKeyAlias=tailorfolio -o HostKeyAlgorithms=rsa-sha2-512,rsa-sha2-256 \
    -o UserKnownHostsFile="$keys/known_hosts" \
    -- "$SERVER_IP" "agree=$agree; $remote"
