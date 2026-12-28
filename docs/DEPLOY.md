# Deploying Book Studio

The app runs on one VPS and is reached at `https://dhiruvs.in/studio` or `https://<server IP>/studio` (the main address shows the gift shop). Every merge to `main` is built, tested and deployed by GitHub Actions (`.github/workflows/deploy.yml`). Everything below can be done from a phone.

HTTPS uses a Let's Encrypt certificate for the IP address. These last only 6 days, so the server renews it automatically twice a day.

## The domain dhiruvs.in

Bought at Square Brothers on 2026-12-28. Its DNS records `@` and `www` are `A` records to the server's IP address (client area → **Domains → dhiruvs.in → DNS records**; the nameservers are `mdns1` to `mdns4.squarebrothers.net`).

To add it to the server, run this there once as root, when the DNS records have spread:

```bash
rm -rf /tmp/bs
git clone https://github.com/Karthikrajt/book-studio /tmp/bs
sudo bash /tmp/bs/deploy/setup-vps.sh --domain dhiruvs.in
```

It gets the certificate for `dhiruvs.in` and `www.dhiruvs.in` (`www` sends visitors on to `dhiruvs.in`). The IP address keeps working, so deploys, the uptime check, Etsy's return address and installed apps don't break. If the name doesn't reach the server yet, the script says so and changes nothing. Book Studio restarts once.

Afterwards:

- In the shop's admin, set **Store details → Web address of the shop** to `https://dhiruvs.in`.
- On GitHub, set the repository variable `SITE_URL` to `https://dhiruvs.in`, so the deploy and uptime checks test the domain.
- Sign in again at the new address: browsers keep sign-ins per address.
- If you connect Etsy again from the new address, first add `https://dhiruvs.in/etsy/callback` to the Etsy app.

## One-time setup

### 1. Check the VPS

The VPS needs **Ubuntu 24.04 or newer**, and ports 80 and 443 open. If your VPS provider has its own firewall in its panel, allow TCP 22, 80 and 443 there. The script sets up the server's own firewall.

### 2. Run the setup script on the VPS

Open a terminal on it (your provider's web console or SSH, signed in as root) and run:

```bash
git clone https://github.com/Karthikrajt/book-studio.git
sudo bash book-studio/deploy/setup-vps.sh
```

The script finds the server's public IP address itself. If it says the address is private, run it again with `--ip YOUR-PUBLIC-IP` (shown in the provider's panel). It takes a few minutes and is safe to run again.

At the end it prints three values: **VPS_HOST**, **VPS_HOST_KEY** and **VPS_SSH_KEY**. If SSH listens on a port other than 22, it also prints **VPS_PORT**, which goes in as a repository *variable* (the Variables tab), not a secret.

### 3. Save the GitHub secrets

On GitHub: **repository → Settings → Secrets and variables → Actions → New repository secret**. Add each of the three values printed by the script, with the same names. For `VPS_SSH_KEY`, copy the whole key, including the `-----BEGIN` and `-----END` lines.

Then delete the server's copy of the key:

```bash
sudo rm /root/bookstudio-deploy-key /root/bookstudio-deploy-key.pub
```

### 4. First deploy

On GitHub: **Actions → Deploy → Run workflow** (on `main`). When it is green, open `https://<server IP>/studio`. `https://<server IP>/version` shows which commit is running.

### 5. Create your account (once)

The first time the app starts with an empty database it writes a one-time set-up code to the server. On the VPS run:

```bash
sudo cat /var/bookstudio/setup-code.txt
```

Then open `https://<server IP>/studio/account/setup`, type the code, your name, email and a password (10+ characters). Next the app asks you to set up an authenticator app (Google Authenticator or Microsoft Authenticator): tap the link on the phone, or scan the QR code from a computer, and type the 6-digit code. Save the 10 recovery codes it shows; each lets you sign in once if you lose your phone. The set-up code is deleted once the account exists.

To add a second person, go to **Settings → People who can sign in**. They sign in with the email and password you set and then set up their own authenticator. The app allows 2 people; set `Auth__MaxUsers` in `/etc/bookstudio/bookstudio.env` to change that.

### 6. Real AI and Etsy (later)

The app runs with stand-in AI until keys are added. See `docs/AI-AND-STORES.md`.

## What is where on the VPS

| Path | What |
| --- | --- |
| `/opt/bookstudio/releases/<commit>` | The last 5 releases (`web/` and `worker/`), owned by root |
| `/opt/bookstudio/current` | Link to the running release |
| `/etc/bookstudio/bookstudio.env` | Server settings and secrets (database connection string). Never committed |
| `/var/bookstudio/files` | Book files (images, PDFs) |
| `/var/bookstudio/keys` | Sign-in cookie keys, so deploys don't sign you out |
| `/var/bookstudio/backups` | Nightly database dumps (see `docs/BACKUP.md`) |
| `/var/bookstudio/setup-code.txt` | One-time code for the first account; deleted once it exists |
| `/etc/nginx/sites-available/bookstudio` | Nginx site (from `deploy/nginx/bookstudio.conf`) |

Services: `bookstudio-web` (listens on `127.0.0.1:5000`, behind Nginx) and `bookstudio-worker`. Both run as the `bookstudio` user. GitHub Actions signs in as the `deploy` user, which may only run `/usr/local/bin/bookstudio-deploy`.

## How a deploy works

1. GitHub Actions builds, tests and publishes the web app and the worker, and packs them into one archive.
2. It copies the archive to the VPS over SSH (the server's host key is pinned by `VPS_HOST_KEY`).
3. `bookstudio-deploy` unpacks it into a new release folder, switches `current` to it and restarts both services.
4. It checks `/health` and that the worker is running. If either fails, it switches back to the previous release and the workflow fails.
5. The workflow checks `https://<VPS_HOST>/health` from outside (or the `SITE_URL` repository variable, if set).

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

The certificate renews automatically (`/etc/cron.d/certbot-renew`, twice a day), and Nginx reloads after a renewal. Ubuntu security updates install automatically.
