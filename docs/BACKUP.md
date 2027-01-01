# Backups

## What runs

Every night at 2:00 AM India time (20:30 UTC) the worker runs `pg_dump` and writes a compressed dump to
`/var/bookstudio/backups/bookstudio-YYYYMMDD-HHMM.dump`. The newest 14 are kept (`Backup__Keep`).
If a dump fails, a warning shows on the Today screen.

You can also start one now: open `https://<server IP>/studio/jobs`, **Recurring jobs**, tick `nightly-backup`, **Trigger now**.

The dump holds the whole database: books, pages, approvals, costs, sign-in accounts and the job queue.

Every Sunday at 3:00 AM India time (Saturday 21:30 UTC) the worker also zips the book files
(`/var/bookstudio/files`: drawings, PDFs, logo) and the data-protection keys (`/var/bookstudio/keys`: without
them the AI key saved in Settings can't be read after a restore) into
`/var/bookstudio/backups/bookstudio-files-YYYYMMDD-HHMM.zip`. The newest 2 are kept (`Backup__KeepFiles`).
The pictures children keep in an account of the kids' app go into their own file beside it, `bookstudio-artwork-YYYYMMDD-HHMM.zip`
(unzip it over the other one). Only 2 are kept, so a deleted account is gone from all copies after two weeks. Delete copies of it elsewhere within 30 days.
If it fails, a warning shows on the Today screen. Start one now with `weekly-files-backup` in **Recurring jobs**.

## Copy the backups off the server

Backups on the same disk don't survive a lost server. Once a week, from your own computer:

```bash
ssh -p <SSH port> <you>@<server IP> 'sudo ls -t /var/bookstudio/backups | head -3'
ssh -p <SSH port> <you>@<server IP> 'sudo cat /var/bookstudio/backups/<newest .dump>' > bookstudio.dump
ssh -p <SSH port> <you>@<server IP> 'sudo cat /var/bookstudio/backups/<newest files .zip>' > bookstudio-files.zip
```

Keep the provider's weekly VPS snapshot on as a second copy. An automatic copy to a cloud folder is still open
(it needs a cloud account and its key).

To restore the files: stop both services, unzip `files/` into `/var/bookstudio/files` and `keys/` into
`/var/bookstudio/keys`, then `chown -R bookstudio:bookstudio /var/bookstudio/files /var/bookstudio/keys` and start them.

## Restore (tested)

On the VPS, as root:

```bash
systemctl stop bookstudio-web bookstudio-worker
ls -t /var/bookstudio/backups | head            # pick a dump
runuser -u postgres -- dropdb bookstudio
runuser -u postgres -- createdb --owner=bookstudio bookstudio
runuser -u postgres -- pg_restore --no-owner --role=bookstudio -d bookstudio /var/bookstudio/backups/<file>.dump
systemctl start bookstudio-web bookstudio-worker
```

To check a dump without touching the live data, restore it into a scratch database instead:

```bash
runuser -u postgres -- createdb --owner=bookstudio bookstudio_check
runuser -u postgres -- pg_restore --no-owner --role=bookstudio -d bookstudio_check /var/bookstudio/backups/<file>.dump
runuser -u postgres -- psql -d bookstudio_check -c 'select count(*) from "Books";'
runuser -u postgres -- dropdb bookstudio_check
```

This was tested while building task 14: a dump taken by the job restored into a fresh database with every book,
page, account and job intact.
