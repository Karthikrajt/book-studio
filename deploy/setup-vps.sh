#!/usr/bin/env bash
# One-time setup of the Book Studio VPS (Ubuntu 24.04 or newer). Safe to run again: each step
# checks what is already there, and existing secrets (database password, deploy key) are kept.
#
#   git clone https://github.com/Karthikrajt/book-studio.git
#   sudo bash book-studio/deploy/setup-vps.sh
#
# Options:
#   --domain NAME    serve the site at this domain name (its DNS A record must point here), and at
#                    www.NAME too when that points here (it sends visitors on to NAME). If the site
#                    was already reached at the server's IP address, that address keeps working.
#   --ip ADDRESS     serve the site at this public IPv4 address (default when there is no --domain:
#                    the address this server uses to reach the internet)
#   --email EMAIL    optional email for your Let's Encrypt account
#
# Without --domain the site is reached at https://<server IP>, with a Let's Encrypt IP-address
# certificate. Those last 6 days and renew automatically twice a day.
#
# What it does: installs the .NET 10 runtime, PostgreSQL, Nginx and certbot; creates the
# "bookstudio" service user and the "deploy" user GitHub Actions signs in as; creates the database;
# installs the two systemd services; opens only SSH, HTTP and HTTPS in the firewall; gets the
# HTTPS certificate; and at the end prints the three values to save as GitHub secrets.
set -euo pipefail

DOMAIN=
IP=
EMAIL=${LETSENCRYPT_EMAIL:-}

while [[ $# -gt 0 ]]; do
    case $1 in
        --email) EMAIL=${2:?--email needs a value}; shift 2 ;;
        --domain) DOMAIN=${2:?--domain needs a value}; shift 2 ;;
        --ip) IP=${2:?--ip needs a value}; shift 2 ;;
        -h|--help) sed -n '2,23p' "$0"; exit 0 ;;
        *) echo "unknown option: $1" >&2; exit 2 ;;
    esac
done

SCRIPT_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
readonly SCRIPT_DIR
readonly APP_USER=bookstudio
readonly DEPLOY_USER=deploy
readonly ENV_FILE=/etc/bookstudio/bookstudio.env
readonly DEPLOY_KEY=/root/bookstudio-deploy-key
readonly CERTBOT_VENV=/opt/certbot

step() { printf '\n==> %s\n' "$*"; }
fail() { printf 'ERROR: %s\n' "$*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || fail "run with sudo"
[[ -z $DOMAIN || -z $IP ]] || fail "give --domain or --ip, not both"
if [[ -n $DOMAIN ]]; then
    [[ $DOMAIN =~ ^[a-z0-9.-]+$ ]] || fail "not a domain name: $DOMAIN"
    SITE=$DOMAIN
else
    if [[ -z $IP ]]; then
        IP=$(ip -4 route get 1.1.1.1 | awk '{for (i = 1; i < NF; i++) if ($i == "src") print $(i + 1)}')
        [[ -n $IP ]] || fail "could not find this server's IP address; give it with --ip"
    fi
    [[ $IP =~ ^([0-9]{1,3}\.){3}[0-9]{1,3}$ ]] || fail "not an IPv4 address: $IP"
    if [[ $IP =~ ^(10\.|127\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.|100\.(6[4-9]|[7-9][0-9]|1[01][0-9]|12[0-7])\.) ]]; then
        fail "$IP is a private address, so Let's Encrypt can't reach it. Give the server's public IPv4 address with --ip (it is in your VPS provider's panel)."
    fi
    SITE=$IP
fi
readonly SITE
# When a domain is added to a server that is already reached at its IP address, that address stays:
# the deploy check, the uptime check, Etsy's return address and installed apps may still use it.
# WWW is www.<domain>, when it points to the same place as the domain.
KEEP_IP=
WWW=
if [[ -n $DOMAIN ]]; then
    for dir in /etc/letsencrypt/live/*/; do
        name=$(basename "$dir")
        if [[ $name =~ ^([0-9]{1,3}\.){3}[0-9]{1,3}$ && -f $dir/fullchain.pem ]]; then KEEP_IP=$name; fi
    done
    domain_ip=$(getent ahostsv4 "$DOMAIN" | awk 'NR == 1 {print $1}' || true)
    www_ip=$(getent ahostsv4 "www.$DOMAIN" | awk 'NR == 1 {print $1}' || true)
    if [[ -n $domain_ip && $domain_ip == "$www_ip" ]]; then WWW=www.$DOMAIN; fi
    if [[ -n $KEEP_IP && $domain_ip != "$KEEP_IP" ]]; then
        fail "$DOMAIN points to ${domain_ip:-nothing yet}, not to this server ($KEEP_IP). Nothing was changed. A new DNS record can take up to 24 hours; run this again later."
    fi
fi
readonly KEEP_IP WWW
for f in bookstudio-deploy.sh systemd/bookstudio-web.service systemd/bookstudio-worker.service nginx/bookstudio.conf; do
    [[ -f $SCRIPT_DIR/$f ]] || fail "missing $SCRIPT_DIR/$f; run this script from a clone of the repository"
done

# shellcheck source=/dev/null
. /etc/os-release
if [[ ${ID:-} != ubuntu ]] || dpkg --compare-versions "${VERSION_ID:-0}" lt 24.04; then
    fail "needs Ubuntu 24.04 or newer (found ${PRETTY_NAME:-unknown}). Ubuntu 24.04 has the .NET 10 runtime in its own packages."
fi

step "Installing packages"
export DEBIAN_FRONTEND=noninteractive
# A fresh server often runs unattended-upgrades first; wait up to 10 minutes for it instead of failing.
apt_wait=(-o DPkg::Lock::Timeout=600)
apt-get "${apt_wait[@]}" update -q
apt-get "${apt_wait[@]}" install -y -q aspnetcore-runtime-10.0 postgresql nginx ufw unattended-upgrades curl openssl python3-venv

# Ubuntu's own certbot is too old for IP-address certificates (they need 5.4 or newer), so certbot is
# installed from PyPI into its own folder, as certbot's documentation describes for pip installs.
step "Installing certbot"
if [[ ! -x $CERTBOT_VENV/bin/certbot ]]; then
    python3 -m venv "$CERTBOT_VENV"
fi
"$CERTBOT_VENV/bin/pip" install -q --upgrade pip
"$CERTBOT_VENV/bin/pip" install -q --upgrade 'certbot>=5.4'
ln -sfn "$CERTBOT_VENV/bin/certbot" /usr/local/bin/certbot
certbot --version
# Renew twice a day at a random minute. certbot only renews certificates that are close to expiring.
cat > /etc/cron.d/certbot-renew <<CRON
SHELL=/bin/sh
PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin
$((RANDOM % 60)) */12 * * * root sleep \$((\$(od -An -N1 -tu1 /dev/urandom) * 10)); certbot renew -q
CRON
chmod 0644 /etc/cron.d/certbot-renew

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
    if [[ $(runuser -u postgres -- psql -tAc "SELECT 1 FROM pg_database WHERE datname = 'bookstudio'") != 1 ]]; then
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
allowed_hosts="$SITE;${KEEP_IP:+$KEEP_IP;}localhost"
if grep -q '^AllowedHosts=' "$ENV_FILE"; then
    sed -i "s/^AllowedHosts=.*/AllowedHosts=$allowed_hosts/" "$ENV_FILE"
else
    echo "AllowedHosts=$allowed_hosts" >> "$ENV_FILE"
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
auth_keys="/home/$DEPLOY_USER/.ssh/authorized_keys"
if [[ ! -f $DEPLOY_KEY ]] && grep -q 'bookstudio-github-deploy' "$auth_keys" 2>/dev/null; then
    echo "GitHub already has a working key; keeping it"
elif [[ ! -f $DEPLOY_KEY ]]; then
    ssh-keygen -q -t ed25519 -N "" -C "bookstudio-github-deploy" -f "$DEPLOY_KEY"
    new_key=true
fi
touch "$auth_keys"
# "restrict" turns off port forwarding, agent forwarding and terminals for this key.
if [[ -f $DEPLOY_KEY.pub ]] && ! grep -qF "$(cut -d' ' -f2 "$DEPLOY_KEY.pub")" "$auth_keys"; then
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

step "Setting up Nginx and HTTPS for $SITE"
install -d -m 0755 /var/www/certbot
rm -f /etc/nginx/sites-enabled/default
cert="/etc/letsencrypt/live/$SITE/fullchain.pem"
conf=/etc/nginx/sites-available/bookstudio
# On some processors (this server's too) Nginx only makes room for short names, and refuses to start with an
# IP address and a domain side by side.
echo 'server_names_hash_bucket_size 64;' > /etc/nginx/conf.d/server-names.conf
if [[ ! -f $cert ]] || { [[ -n $WWW ]] && ! openssl x509 -in "$cert" -noout -checkhost "$WWW" | grep -q 'does match'; }; then
    # Until there is a certificate, serve only the Let's Encrypt challenge over HTTP. A site already
    # running at the IP address answers the challenge for the new name itself, so it is left alone.
    if [[ -z $KEEP_IP ]] || ! grep -qF "live/$KEEP_IP/" "$conf" 2>/dev/null; then
        cat > "$conf" <<CONF
server {
    listen 80 default_server;
    listen [::]:80 default_server;
    server_name $SITE;
    location /.well-known/acme-challenge/ { root /var/www/certbot; }
    location / { return 404; }
}
CONF
        ln -sfn "$conf" /etc/nginx/sites-enabled/bookstudio
        nginx -t -q
        systemctl reload-or-restart nginx
    fi

    if [[ -n $EMAIL ]]; then account=(--email "$EMAIL" --no-eff-email); else account=(--register-unsafely-without-email); fi
    if [[ -n $DOMAIN ]]; then
        server_ip=$(ip -4 route get 1.1.1.1 | awk '{for (i = 1; i < NF; i++) if ($i == "src") print $(i + 1)}')
        dns_ip=$(getent ahostsv4 "$DOMAIN" | awk 'NR == 1 {print $1}' || true)
        echo "this server: ${server_ip:-unknown}; $DOMAIN points to: ${dns_ip:-nothing yet}"
        if ! certbot certonly --webroot -w /var/www/certbot --cert-name "$DOMAIN" --expand \
                -d "$DOMAIN" ${WWW:+-d "$WWW"} \
                "${account[@]}" --agree-tos --non-interactive; then
            fail "could not get the certificate. Check that the DNS A record for $DOMAIN points to this server (${server_ip:-see above}), wait a few minutes, then run this script again."
        fi
    else
        # IP-address certificates are only issued with the 6-day "shortlived" profile.
        if ! certbot certonly --webroot -w /var/www/certbot --ip-address "$IP" --preferred-profile shortlived \
                "${account[@]}" --agree-tos --non-interactive; then
            fail "could not get the certificate for $IP. Check that port 80 is open in your VPS provider's firewall (if it has one) and that $IP is this server's public address, then run this script again."
        fi
    fi
fi
# The Nginx settings for one address: site_conf NAME [parts of bookstudio.conf to leave out...]
site_conf() {
    local name=$1 part leave_out=()
    shift
    for part in "$@"; do leave_out+=(-e "/# BEGIN $part/,/# END $part/d"); done
    sed "${leave_out[@]}" -e "s/SITE_NAME/$name/g" "$SCRIPT_DIR/nginx/bookstudio.conf"
}
no_www=(www)
if [[ -n $WWW ]]; then no_www=(); fi
if [[ -z $DOMAIN ]]; then
    # Browsers send no server name (SNI) for an IP address, so the IP site itself must be the
    # default server: drop the block that refuses requests for other names.
    site_conf "$SITE" other-names www
elif [[ -n $KEEP_IP ]]; then
    # The IP address comes first, which makes it the default server; then the domain.
    site_conf "$KEEP_IP" other-names www
    site_conf "$SITE" shared other-names "${no_www[@]}"
else
    site_conf "$SITE" "${no_www[@]}"
fi > "$conf"
ln -sfn "$conf" /etc/nginx/sites-enabled/bookstudio
# Reload Nginx whenever certbot renews the certificate (the cron job above runs the renewal).
install -d -m 0755 /etc/letsencrypt/renewal-hooks/deploy
printf '#!/bin/sh\nsystemctl reload nginx\n' > /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh
chmod 0755 /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh
nginx -t -q
systemctl reload-or-restart nginx

if [[ -n $IP ]]; then
    server_ip=$IP
else
    server_ip=$(ip -4 route get 1.1.1.1 | awk '{for (i = 1; i < NF; i++) if ($i == "src") print $(i + 1)}')
fi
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
if [[ ! -f $DEPLOY_KEY ]]; then
    echo "(GitHub already has it; nothing to add)"
elif $new_key; then
    cat "$DEPLOY_KEY"
    echo
    echo "Copy the whole key above, including the BEGIN and END lines."
else
    echo "(unchanged; to see it again: sudo cat $DEPLOY_KEY)"
fi
if [[ ${ssh_ports[0]} != 22 ]]; then
    cat <<DONE

SSH listens on port ${ssh_ports[0]}, so also add a repository VARIABLE
(Settings > Secrets and variables > Actions > Variables tab > New repository variable):

VPS_PORT
${ssh_ports[0]}
DONE
fi
cat <<DONE

Once the secrets are saved, run the "Deploy" workflow on GitHub
(Actions > Deploy > Run workflow), or merge a pull request into main.
Then open https://$SITE${KEEP_IP:+ (https://$KEEP_IP keeps working too)}
After the key is in GitHub you can delete the server copy:
  sudo rm $DEPLOY_KEY $DEPLOY_KEY.pub
============================================================
DONE
