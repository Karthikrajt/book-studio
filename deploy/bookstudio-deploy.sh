#!/usr/bin/env bash
# Installs one release on the VPS. setup-vps.sh copies this file to /usr/local/bin/bookstudio-deploy,
# and the "deploy" user may run it (and nothing else) with sudo.
#
#   sudo /usr/local/bin/bookstudio-deploy <git-commit-sha>
#
# GitHub Actions first uploads the release as /home/deploy/incoming/<sha>.tar.gz
# (holding the folders web/ and worker/). This script unpacks it into /opt/bookstudio/releases/<sha>,
# points /opt/bookstudio/current at it, restarts both services and checks /health.
# If the check fails it switches back to the previous release.
set -euo pipefail

readonly APP_ROOT=/opt/bookstudio
readonly RELEASES="$APP_ROOT/releases"
readonly CURRENT="$APP_ROOT/current"
readonly INCOMING=/home/deploy/incoming
readonly APP_USER=bookstudio
readonly SERVICES=(bookstudio-web bookstudio-worker)
readonly HEALTH_URL=http://127.0.0.1:5000/health
readonly KEEP_RELEASES=5

log() { printf '[deploy] %s\n' "$*"; }
fail() { printf '[deploy] ERROR: %s\n' "$*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || fail "run with sudo"
[[ $# -eq 1 ]] || fail "usage: bookstudio-deploy <git-commit-sha>"

sha=$1
# Only a git commit id is accepted, so the argument can't point anywhere else on disk.
[[ $sha =~ ^[0-9a-f]{7,40}$ ]] || fail "not a commit id: $sha"

tarball="$INCOMING/$sha.tar.gz"
[[ -f $tarball && ! -L $tarball ]] || fail "release file not found: $tarball"

release="$RELEASES/$sha"

# Unpack as the unprivileged app user, so a bad archive can't write outside the new folder,
# then hand the files to root so the running app can't change its own code.
# Root opens the archive and passes it on standard input, as the app user can't read it.
rm -rf "$release.new"
install -d -o "$APP_USER" -g "$APP_USER" -m 0755 "$release.new"
runuser -u "$APP_USER" -- tar -xzf - -C "$release.new" --no-same-owner < "$tarball"
chown -R -h root:root "$release.new"
chmod -R go-w "$release.new"

[[ -f $release.new/web/BookStudio.Web.dll ]] || fail "web/BookStudio.Web.dll missing from the release"
[[ -f $release.new/worker/BookStudio.Worker.dll ]] || fail "worker/BookStudio.Worker.dll missing from the release"

previous=""
if [[ -L $CURRENT ]]; then
    previous=$(readlink -f "$CURRENT")
fi
if [[ $previous == "$release" ]]; then
    # Re-deploying the commit that is already running: its folder is replaced in place,
    # so there is no older release to roll back to.
    previous=""
fi

rm -rf "$release"
mv "$release.new" "$release"

switch_to() {
    ln -sfn "$1" "$CURRENT.tmp"
    mv -T "$CURRENT.tmp" "$CURRENT"
    systemctl restart "${SERVICES[@]}"
}

healthy() {
    local body
    for _ in $(seq 1 30); do
        body=$(curl -fsS --max-time 2 -H 'Host: localhost' -H 'X-Forwarded-Proto: https' "$HEALTH_URL" 2>/dev/null || true)
        if [[ $body == ok ]] && systemctl is-active --quiet bookstudio-worker; then
            return 0
        fi
        sleep 1
    done
    return 1
}

log "switching to $sha"
switch_to "$release"

if ! healthy; then
    log "health check failed; recent web log:"
    journalctl -u bookstudio-web -n 30 --no-pager || true
    log "recent worker log:"
    journalctl -u bookstudio-worker -n 30 --no-pager || true
    if [[ -n $previous && -d $previous ]]; then
        log "rolling back to $(basename "$previous")"
        switch_to "$previous"
        if healthy; then
            log "rolled back; the previous release is running"
        else
            log "the previous release is not healthy either"
        fi
    fi
    fail "release $sha did not start"
fi

log "release $sha is live"
rm -f "$tarball"

# Keep the newest few releases (for rollback) and delete the rest.
live=$(readlink -f "$CURRENT")
mapfile -t old < <(find "$RELEASES" -mindepth 1 -maxdepth 1 -type d -printf '%T@ %p\n' \
    | sort -rn | cut -d' ' -f2- | tail -n +$((KEEP_RELEASES + 1)))
for dir in "${old[@]}"; do
    [[ $dir == "$live" ]] && continue
    rm -rf "$dir"
done
