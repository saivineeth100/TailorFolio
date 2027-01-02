#!/usr/bin/env bash
# Reconcile the native Debian or Ubuntu installation before every release.
set -Eeuo pipefail
trap 'echo "TailorFolio setup failed at line $LINENO." >&2' ERR
source deploy/identity.sh
domain=tailorfolio.saivineeth.com
base=/opt/tailorfolio
unit=/etc/systemd/system/tailorfolio.service
enabled=/etc/nginx/sites-enabled/zz-tailorfolio
cert=/etc/letsencrypt/live/$domain

if [[ -L $enabled || -L $unit || -L $base || -L $base/releases ]]; then
  echo 'Refusing to follow an existing site, unit or installation symlink.' >&2
  exit 1
fi

packages=()
# The bundled Node binary links libatomic.so.1, which minimal Debian hosts can lack.
for library in libatomic1 libnss3 libexpat1 libfontconfig1 poppler-utils; do
  if [[ $(dpkg-query -W -f='${db:Status-Status}' "$library" 2>/dev/null) != installed ]]; then
    packages+=("$library")
  fi
done
for tool in nginx curl python3 certbot openssl; do
  command -v "$tool" >/dev/null || packages+=("$tool")
done
if ! command -v pg_isready >/dev/null || ! command -v pg_lsclusters >/dev/null ||
    ! compgen -G '/usr/lib/postgresql/*/bin/postgres' >/dev/null; then
  packages+=(postgresql)
fi
if [[ ! -s /etc/ssl/certs/ca-certificates.crt ]]; then packages+=(ca-certificates); fi
if (( ${#packages[@]} )); then
  apt-get update
  DEBIAN_FRONTEND=noninteractive NEEDRESTART_MODE=l apt-get install -y --no-remove --no-upgrade "${packages[@]}"
fi

# If this site's certificate disappeared, let Nginx start with HTTP for ACME.
if [[ -f $base/.managed && -f $enabled && ( ! -s $cert/fullchain.pem || ! -s $cert/privkey.pem ) ]]; then
  install -m 644 deploy/tailorfolio-http.conf "$enabled"
fi
systemctl enable --now nginx postgresql
if ! pg_isready -h /var/run/postgresql -p 5432 -q; then
  clusters=$(pg_lsclusters --no-header)
  if [[ -z $clusters ]]; then
    version=$(find /usr/lib/postgresql -name postgres -path '*/bin/postgres' | cut -d/ -f5 | sort -V | tail -1)
    [[ $version =~ ^[0-9]+$ ]] || { echo 'PostgreSQL server binaries unavailable.' >&2; exit 1; }
    pg_createcluster "$version" main --start
  else
    read -r version cluster <<< "$(awk '$3 == 5432 {print $1, $2}' <<< "$clusters")"
    [[ -n $version && -n $cluster ]] || { echo 'Expected a local cluster on port 5432.' >&2; exit 1; }
    pg_ctlcluster "$version" "$cluster" start
  fi
fi
pg_isready -h /var/run/postgresql -p 5432 -q
config=$(nginx -T)
grep -Fq 'include /etc/nginx/sites-enabled/*;' <<< "$config" || {
  echo 'Expected the Debian sites-enabled include. Check nginx.conf.' >&2
  exit 1
}
if [[ ! -f $base/.managed ]]; then
  for path in "$base" "$unit" "$enabled" /var/lib/tailorfolio /var/lib/tailorfolio-acme /var/lib/tailorfolio-pdf; do
    if [[ -e $path || -L $path ]]; then echo "Already exists: $path" >&2; exit 1; fi
  done
  if grep -Fiq "$domain" <<< "$config"; then echo "Already configured: $domain" >&2; exit 1; fi
  if id tailorfolio_api &>/dev/null; then echo 'Existing account: tailorfolio_api' >&2; exit 1; fi
  if systemctl cat tailorfolio.service &>/dev/null; then echo 'Unit already exists.' >&2; exit 1; fi
  python3 - <<'PYTHON'
import socket
with socket.socket() as sock:
    sock.bind(("127.0.0.1", 15101))
PYTHON
  install -d -m 755 "$base"
  touch "$base/.managed"
fi

install -d -m 755 "$base/releases" /var/lib/tailorfolio-acme
bash deploy/runtime.sh "$base"
if [[ ! -f $base/.database && ! -f $base/.ready && ! -L $base/current ]]; then
  # Reserve the names before creating either identity so interruptions can be retried.
  databases=$(postgres_tool psql -X -h /var/run/postgresql -p 5432 -lAt -F '|')
  roles=$(peer_roles)
  if grep -q '^tailorfolio|' <<< "$databases" || grep -Fxq tailorfolio_api <<< "$roles"; then
    echo 'Refusing to reuse an unmanaged database or login.' >&2
    exit 1
  fi
  touch "$base/.database"
fi
ensure_account tailorfolio_api
install -m 644 deploy/tailorfolio.service "$unit"
systemctl daemon-reload
systemctl enable tailorfolio.service

# Stage only this site's config. Restore the previous file if validation or reload fails.
enable_site() {
  local backup="$base/nginx.previous"
  if [[ -f $enabled ]]; then cp "$enabled" "$backup"; fi
  cat "$@" > "$base/nginx.next"
  if cmp -s "$base/nginx.next" "$enabled"; then
    rm -f "$backup" "$base/nginx.next"
    return 0
  fi
  install -m 644 "$base/nginx.next" "$enabled"
  if ! nginx -t || ! systemctl reload nginx; then
    if [[ -f $backup ]]; then mv -f "$backup" "$enabled"; else unlink "$enabled"; fi
    return 1
  fi
  rm -f "$backup"
}

if [[ ! -s $cert/privkey.pem ]] || ! openssl x509 -in "$cert/fullchain.pem" -checkend 86400 -noout 2>/dev/null; then
  registration=()
  if [[ ${1:-false} == true ]]; then
    registration=(--agree-tos --register-unsafely-without-email)
  elif ! certbot show_account >/dev/null 2>&1; then
    echo "A new Let's Encrypt account needs approval. Set LETSENCRYPT_AGREE_TOS=true after reviewing the terms." >&2
    exit 1
  fi
  enable_site deploy/tailorfolio-http.conf
  certbot certonly --non-interactive "${registration[@]}" --webroot -w /var/lib/tailorfolio-acme \
    --cert-name "$domain" -d "$domain" --deploy-hook 'nginx -t && systemctl reload nginx'
fi
enable_site deploy/tailorfolio-{http,https}.conf
