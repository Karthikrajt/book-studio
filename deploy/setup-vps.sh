#!/usr/bin/env bash
# One-time setup of the Book Studio VPS (Ubuntu 24.04 or newer). Safe to run again: each step
# checks what is already there, and existing secrets (database password, deploy key) are kept.
#
#   git clone https://github.com/Karthikrajt/book-studio.git
#   sudo bash book-studio/deploy/setup-vps.sh --email you@example.com
#
# Options:
#   --email EMAIL    email for Let's Encrypt expiry notices (asked for if left out)
#   --domain NAME    site name (default: studio.zouba.in)
#
# What it does: installs the .NET 10 runtime, PostgreSQL, Nginx and certbot; creates the
# "bookstudio" service user and the "deploy" user GitHub Actions signs in as; creates the database;
# installs the two systemd services; opens only SSH, HTTP and HTTPS in the firewall; gets the
# HTTPS certificate; and at the end prints the three values to save as GitHub secrets.
set -euo pipefail

DOMAIN=studio.zouba.in
EMAIL=${LETSENCRYPT_EMAIL:-}

while [[ $# -gt 0 ]]; do
    case $1 in
        --email) EMAIL=${2:?--email needs a value}; shift 2 ;;
        --domain) DOMAIN=${2:?--domain needs a value}; shift 2 ;;
        -h|--help) sed -n '2,17p' "$0"; exit 0 ;;
        *) echo "unknown option: $1" >&2; exit 2 ;;
    esac
done

SCRIPT_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
readonly SCRIPT_DIR
readonly APP_USER=bookstudio
readonly DEPLOY_USER=deploy
readonly ENV_FILE=/etc/bookstudio/bookstudio.env
readonly DEPLOY_KEY=/root/bookstudio-deploy-key

step() { printf '\n==> %s\n' "$*"; }
fail() { printf 'ERROR: %s\n' "$*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || fail "run with sudo"
[[ $DOMAIN =~ ^[a-z0-9.-]+$ ]] || fail "not a domain name: $DOMAIN"
for f in bookstudio-deploy.sh systemd/bookstudio-web.service systemd/bookstudio-worker.service nginx/bookstudio.conf; do
    [[ -f $SCRIPT_DIR/$f ]] || fail "missing $SCRIPT_DIR/$f; run this script from a clone of the repository"
done

# shellcheck source=/dev/null
. /etc/os-release
if [[ ${ID:-} != ubuntu ]] || dpkg --compare-versions "${VERSION_ID:-0}" lt 24.04; then
    fail "needs Ubuntu 24.04 or newer (found ${PRETTY_NAME:-unknown}). Ubuntu 24.04 has the .NET 10 runtime in its own packages."
fi

if [[ -z $EMAIL ]]; then
    if [[ -t 0 ]]; then
        read -rp "Email for Let's Encrypt expiry notices: " EMAIL
    fi
    [[ -n $EMAIL ]] || fail "give an email with --email"
fi

step "Installing packages"
export DEBIAN_FRONTEND=noninteractive
apt-get update -q
apt-get install -y -q aspnetcore-runtime-10.0 postgresql nginx certbot ufw unattended-upgrades curl openssl

step "Turning on automatic security updates"
cat > /etc/apt/apt.conf.d/20auto-upgrades <<'CONF'
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
CONF

step "Creating users and folders"
if ! id "$APP_USER" &>/dev/null; then
    useradd --system --home-dir /var/bookstudio --shell /usr/sbin/nologin "$APP_USER"
fi
if ! id "$DEPLOY_USER" &>/dev/null; then
    useradd --create-home --shell /bin/bash "$DEPLOY_USER"
fi
install -d -o root -g root -m 0755 /opt/bookstudio /opt/bookstudio/releases
install -d -o "$APP_USER" -g "$APP_USER" -m 0750 /var/bookstudio /var/bookstudio/files
install -d -o "$APP_USER" -g "$APP_USER" -m 0700 /var/bookstudio/keys
install -d -o root -g "$APP_USER" -m 0750 /etc/bookstudio
install -d -o "$DEPLOY_USER" -g "$DEPLOY_USER" -m 0700 "/home/$DEPLOY_USER/incoming" "/home/$DEPLOY_USER/.ssh"

step "Creating the database"
systemctl enable --now postgresql
if [[ -f $ENV_FILE ]] && grep -q '^ConnectionStrings__Default=' "$ENV_FILE"; then
    echo "database settings already in $ENV_FILE; keeping them"
else
    db_password=$(openssl rand -hex 24)
    runuser -u postgres -- psql -v ON_ERROR_STOP=1 -q <<SQL
DO \$\$
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'bookstudio') THEN
        CREATE ROLE bookstudio LOGIN PASSWORD '$db_password';
    ELSE
        ALTER ROLE bookstudio WITH LOGIN PASSWORD '$db_password';
    END IF;
END
\$\$;
SQL
    if ! runuser -u postgres -- psql -tAc "SELECT 1 FROM pg_database WHERE datname = 'bookstudio'" | grep -q 1; then
        runuser -u postgres -- createdb --owner=bookstudio bookstudio
    fi
    umask 027
    {
        echo "# Book Studio settings for this server. Secrets live here only; never commit this file."
        echo "ConnectionStrings__Default=Host=localhost;Database=bookstudio;Username=bookstudio;Password=$db_password"
    } > "$ENV_FILE"
    umask 022
fi
# Hosts the app answers to: the site, and localhost for the deploy health check.
if grep -q '^AllowedHosts=' "$ENV_FILE"; then
    sed -i "s/^AllowedHosts=.*/AllowedHosts=$DOMAIN;localhost/" "$ENV_FILE"
else
    echo "AllowedHosts=$DOMAIN;localhost" >> "$ENV_FILE"
fi
chown root:"$APP_USER" "$ENV_FILE"
chmod 0640 "$ENV_FILE"

step "Installing the deploy command and the services"
install -o root -g root -m 0755 "$SCRIPT_DIR/bookstudio-deploy.sh" /usr/local/bin/bookstudio-deploy
sudoers_tmp=$(mktemp)
echo "$DEPLOY_USER ALL=(root) NOPASSWD: /usr/local/bin/bookstudio-deploy" > "$sudoers_tmp"
visudo -cf "$sudoers_tmp" >/dev/null
install -o root -g root -m 0440 "$sudoers_tmp" /etc/sudoers.d/bookstudio-deploy
rm -f "$sudoers_tmp"
install -o root -g root -m 0644 "$SCRIPT_DIR/systemd/bookstudio-web.service" /etc/systemd/system/
install -o root -g root -m 0644 "$SCRIPT_DIR/systemd/bookstudio-worker.service" /etc/systemd/system/
systemctl daemon-reload
systemctl enable bookstudio-web bookstudio-worker
if [[ -e /opt/bookstudio/current ]]; then
    systemctl restart bookstudio-web bookstudio-worker
else
    echo "no release yet; the first GitHub deploy starts the services"
fi

step "Creating the GitHub deploy key"
new_key=false
if [[ ! -f $DEPLOY_KEY ]]; then
    ssh-keygen -q -t ed25519 -N "" -C "bookstudio-github-deploy" -f "$DEPLOY_KEY"
    new_key=true
fi
auth_keys="/home/$DEPLOY_USER/.ssh/authorized_keys"
touch "$auth_keys"
# "restrict" turns off port forwarding, agent forwarding and terminals for this key.
if ! grep -qF "$(cut -d' ' -f2 "$DEPLOY_KEY.pub")" "$auth_keys"; then
    echo "restrict $(cat "$DEPLOY_KEY.pub")" >> "$auth_keys"
fi
chown "$DEPLOY_USER:$DEPLOY_USER" "$auth_keys"
chmod 0600 "$auth_keys"

step "Setting up the firewall"
# Allow whatever port(s) SSH actually listens on, so this can't lock you out.
mapfile -t ssh_ports < <(sshd -T 2>/dev/null | awk '$1 == "port" {print $2}')
[[ ${#ssh_ports[@]} -gt 0 ]] || ssh_ports=(22)
for port in "${ssh_ports[@]}"; do
    ufw allow "$port/tcp" comment 'SSH' >/dev/null
done
ufw allow 80/tcp comment 'HTTP' >/dev/null
ufw allow 443/tcp comment 'HTTPS' >/dev/null
ufw --force enable >/dev/null
ufw status

step "Setting up Nginx and HTTPS for $DOMAIN"
install -d -m 0755 /var/www/certbot
rm -f /etc/nginx/sites-enabled/default
cert="/etc/letsencrypt/live/$DOMAIN/fullchain.pem"
if [[ ! -f $cert ]]; then
    # Until there is a certificate, serve only the Let's Encrypt challenge over HTTP.
    cat > /etc/nginx/sites-available/bookstudio <<CONF
server {
    listen 80 default_server;
    listen [::]:80 default_server;
    server_name $DOMAIN;
    location /.well-known/acme-challenge/ { root /var/www/certbot; }
    location / { return 404; }
}
CONF
    ln -sfn /etc/nginx/sites-available/bookstudio /etc/nginx/sites-enabled/bookstudio
    nginx -t -q
    systemctl reload-or-restart nginx

    server_ip=$(ip -4 route get 1.1.1.1 | awk '{for (i = 1; i < NF; i++) if ($i == "src") print $(i + 1)}')
    dns_ip=$(getent ahostsv4 "$DOMAIN" | awk 'NR == 1 {print $1}' || true)
    echo "this server: ${server_ip:-unknown}; $DOMAIN points to: ${dns_ip:-nothing yet}"
    if ! certbot certonly --webroot -w /var/www/certbot -d "$DOMAIN" \
            --email "$EMAIL" --agree-tos --no-eff-email --non-interactive; then
        fail "could not get the certificate. Check that the DNS A record for $DOMAIN points to this server (${server_ip:-see above}), wait a few minutes, then run this script again."
    fi
fi
sed "s/studio\.zouba\.in/$DOMAIN/g" "$SCRIPT_DIR/nginx/bookstudio.conf" > /etc/nginx/sites-available/bookstudio
ln -sfn /etc/nginx/sites-available/bookstudio /etc/nginx/sites-enabled/bookstudio
# Reload Nginx whenever certbot renews the certificate (certbot's own timer runs the renewal).
install -d -m 0755 /etc/letsencrypt/renewal-hooks/deploy
printf '#!/bin/sh\nsystemctl reload nginx\n' > /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh
chmod 0755 /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh
nginx -t -q
systemctl reload-or-restart nginx

server_ip=$(ip -4 route get 1.1.1.1 | awk '{for (i = 1; i < NF; i++) if ($i == "src") print $(i + 1)}')
host_key=$(cut -d' ' -f1,2 /etc/ssh/ssh_host_ed25519_key.pub)

cat <<DONE

============================================================
Setup finished. Add these as GitHub repository secrets
(Settings > Secrets and variables > Actions > New repository secret):

VPS_HOST
$server_ip

VPS_HOST_KEY
$host_key

VPS_SSH_KEY
DONE
if $new_key; then
    cat "$DEPLOY_KEY"
    echo
    echo "Copy the whole key above, including the BEGIN and END lines."
else
    echo "(unchanged; to see it again: sudo cat $DEPLOY_KEY)"
fi
cat <<DONE

Once the secrets are saved, run the "Deploy" workflow on GitHub
(Actions > Deploy > Run workflow), or merge a pull request into main.
Then open https://$DOMAIN
After the key is in GitHub you can delete the server copy:
  sudo rm $DEPLOY_KEY $DEPLOY_KEY.pub
============================================================
DONE
