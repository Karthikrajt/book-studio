# Deploying Book Studio

The app runs on one VPS at `https://studio.zouba.in`. Every merge to `main` is built, tested and deployed by GitHub Actions (`.github/workflows/deploy.yml`). Everything below can be done from a phone.

## One-time setup

### 1. DNS record

Where `zouba.in`'s DNS is managed (Hostinger: **Domains → zouba.in → DNS / Nameservers**), add:

| Type | Name | Points to | TTL |
| --- | --- | --- | --- |
| A | `studio` | the VPS's IPv4 address (Hostinger: **VPS → Overview**) | default |

If the VPS has an IPv6 address you can also add an `AAAA` record for `studio`. It can take a few minutes to start working.

### 2. Run the setup script on the VPS

The VPS needs **Ubuntu 24.04 or newer**. Open a terminal on it (Hostinger: **VPS → Browser terminal**, signed in as root) and run:

```bash
git clone https://github.com/Karthikrajt/book-studio.git
sudo bash book-studio/deploy/setup-vps.sh --email YOUR-EMAIL
```

Use the email you want Let's Encrypt's certificate expiry notices sent to. The script takes a few minutes. It is safe to run again: if the certificate step fails because the DNS record isn't ready yet, wait a few minutes and run the same command again.

At the end it prints three values: **VPS_HOST**, **VPS_HOST_KEY** and **VPS_SSH_KEY**.

### 3. Save the GitHub secrets

On GitHub: **repository → Settings → Secrets and variables → Actions → New repository secret**. Add each of the three values printed by the script, with the same names. For `VPS_SSH_KEY`, copy the whole key, including the `-----BEGIN` and `-----END` lines.

Then delete the server's copy of the key:

```bash
sudo rm /root/bookstudio-deploy-key /root/bookstudio-deploy-key.pub
```

### 4. First deploy

On GitHub: **Actions → Deploy → Run workflow** (on `main`). When it is green, open `https://studio.zouba.in`. `https://studio.zouba.in/version` shows which commit is running.

## What is where on the VPS

| Path | What |
| --- | --- |
| `/opt/bookstudio/releases/<commit>` | The last 5 releases (`web/` and `worker/`), owned by root |
| `/opt/bookstudio/current` | Link to the running release |
| `/etc/bookstudio/bookstudio.env` | Server settings and secrets (database connection string). Never committed |
| `/var/bookstudio/files` | Book files (images, PDFs) |
| `/var/bookstudio/keys` | Sign-in cookie keys, so deploys don't sign you out |
| `/etc/nginx/sites-available/bookstudio` | Nginx site (from `deploy/nginx/bookstudio.conf`) |

Services: `bookstudio-web` (listens on `127.0.0.1:5000`, behind Nginx) and `bookstudio-worker`. Both run as the `bookstudio` user. GitHub Actions signs in as the `deploy` user, which may only run `/usr/local/bin/bookstudio-deploy`.

## How a deploy works

1. GitHub Actions builds, tests and publishes the web app and the worker, and packs them into one archive.
2. It copies the archive to the VPS over SSH (the server's host key is pinned by `VPS_HOST_KEY`).
3. `bookstudio-deploy` unpacks it into a new release folder, switches `current` to it and restarts both services.
4. It checks `/health` and that the worker is running. If either fails, it switches back to the previous release and the workflow fails.
5. The workflow checks `https://studio.zouba.in/health` from outside.

Until the three secrets are saved, the Deploy workflow builds and tests but skips the deploy, with a warning.

## Useful commands on the VPS

```bash
systemctl status bookstudio-web bookstudio-worker   # are they running?
journalctl -u bookstudio-web -n 100                 # recent web log
journalctl -u bookstudio-worker -n 100              # recent worker log
ls -t /opt/bookstudio/releases                      # releases, newest first
certbot certificates                                # certificate expiry date
```

To roll back by hand, point the link at an older release and restart:

```bash
sudo ln -sfn /opt/bookstudio/releases/<older-commit> /opt/bookstudio/current
sudo systemctl restart bookstudio-web bookstudio-worker
```

The certificate renews automatically (certbot's timer), and Nginx reloads after a renewal. Ubuntu security updates install automatically.
