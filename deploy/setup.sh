#!/usr/bin/env bash
# Run only for an explicit first installation on Debian or Ubuntu.
set -Eeuo pipefail
trap 'echo "TailorFolio setup failed at line $LINENO." >&2' ERR
domain=tailorfolio.saivineeth.com
base=/opt/tailorfolio
unit=/etc/systemd/system/tailorfolio.service
enabled=/etc/nginx/sites-enabled/zz-tailorfolio
cert=/etc/letsencrypt/live/$domain

systemctl is-active --quiet nginx
config=$(nginx -T)
grep -Fq 'include /etc/nginx/sites-enabled/*;' <<< "$config" || {
  echo 'Expected the Debian sites-enabled include. Check nginx.conf.' >&2
  exit 1
}
if [[ -L $enabled || -L $unit || -L $base ]]; then
  echo 'Refusing to follow an existing site, unit or installation symlink.' >&2
  exit 1
fi
if [[ ! -f $base/.managed ]]; then
  for path in "$base" "$unit" "$enabled" /var/lib/tailorfolio /var/lib/tailorfolio-acme; do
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
  install -d -m 755 "$base/releases" /var/lib/tailorfolio-acme
  touch "$base/.managed"
fi

bash deploy/runtime.sh "$base"
echo 'Checking PostgreSQL and Certbot.'
packages=()
if ! command -v pg_isready >/dev/null || ! pg_isready -h /var/run/postgresql -p 5432 -q; then
  if id postgres &>/dev/null || [[ -d /etc/postgresql ]]; then
    echo 'Existing PostgreSQL installation needs review.' >&2
    exit 1
  fi
  packages+=(postgresql)
fi
command -v certbot >/dev/null || packages+=(certbot)
if (( ${#packages[@]} )); then
  apt-get update
  DEBIAN_FRONTEND=noninteractive NEEDRESTART_MODE=l apt-get install -y --no-remove --no-upgrade "${packages[@]}"
fi
# Use local peer authentication. Never edit pg_hba.conf or restart an existing cluster.
pg_isready -h /var/run/postgresql -p 5432 -q
psql_admin=(runuser -u postgres -- psql -X -h /var/run/postgresql -p 5432 -v ON_ERROR_STOP=1)
if [[ ! -f $base/.database ]]; then
  occupied=$("${psql_admin[@]}" -d postgres -Atc "SELECT 1 FROM pg_database WHERE datname = 'tailorfolio'
    UNION SELECT 1 FROM pg_roles WHERE rolname = 'tailorfolio_api'")
  if [[ -n $occupied ]]; then echo 'Refusing to reuse an existing database or role.' >&2; exit 1; fi
  "${psql_admin[@]}" -d postgres <<'SQL'
CREATE DATABASE tailorfolio;
REVOKE ALL ON DATABASE tailorfolio FROM PUBLIC;
CREATE ROLE tailorfolio_api LOGIN;
GRANT CONNECT ON DATABASE tailorfolio TO tailorfolio_api;
SQL
  touch "$base/.database"
fi
"${psql_admin[@]}" -d tailorfolio < catalog.sql
"${psql_admin[@]}" -d tailorfolio < deploy/accounts.sql
"${psql_admin[@]}" -d tailorfolio <<'SQL'
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO tailorfolio_api;
GRANT SELECT ON built_in_components TO tailorfolio_api;
GRANT SELECT ON "AspNetRoles" TO tailorfolio_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON "AspNetUsers", "AspNetUserRoles", "Sessions" TO tailorfolio_api;
GRANT SELECT, INSERT ON "Workspaces" TO tailorfolio_api;
GRANT INSERT ON "RoleChanges" TO tailorfolio_api;
GRANT SELECT, INSERT, UPDATE ON "Defaults" TO tailorfolio_api;
GRANT SELECT, INSERT ON "Receipts" TO tailorfolio_api;
GRANT SELECT, INSERT ON "ProfileRecords", "ProfileVersions", "ProfileFields" TO tailorfolio_api;
GRANT SELECT, INSERT ON "JobVersions", "EvidenceVersions", "VocabularyVersions", "TagTerms", "TagLinks" TO tailorfolio_api;
GRANT INSERT ON "Events", "Audits" TO tailorfolio_api;
SQL
id tailorfolio_api &>/dev/null || useradd --system --no-create-home --shell /usr/sbin/nologin tailorfolio_api
install -m 644 deploy/tailorfolio.service "$unit"
systemctl daemon-reload
systemctl enable tailorfolio.service

# Stage only this site's config. Restore the previous file if validation or reload fails.
enable_site() {
  local backup="$base/nginx.previous"
  if [[ -f $enabled ]]; then cp "$enabled" "$backup"; fi
  cat "$@" > "$base/nginx.next"
  install -m 644 "$base/nginx.next" "$enabled"
  if ! nginx -t || ! systemctl reload nginx; then
    if [[ -f $backup ]]; then mv -f "$backup" "$enabled"; else unlink "$enabled"; fi
    return 1
  fi
  rm -f "$backup"
}

if [[ ! -s $cert/fullchain.pem ]]; then
  enable_site deploy/tailorfolio-http.conf
  certbot certonly --non-interactive --webroot -w /var/lib/tailorfolio-acme \
    --cert-name "$domain" -d "$domain" --deploy-hook 'nginx -t && systemctl reload nginx'
fi
enable_site deploy/tailorfolio-{http,https}.conf
touch "$base/.ready"
