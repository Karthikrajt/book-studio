# Backups

## What runs

Every night at 2:00 AM India time (20:30 UTC) the worker runs `pg_dump` and writes a compressed dump to
`/var/bookstudio/backups/bookstudio-YYYYMMDD-HHMM.dump`. The newest 14 are kept (`Backup__Keep`).
If a dump fails, a warning shows on the Today screen.

You can also start one now: open `https://<server IP>/jobs`, **Recurring jobs**, tick `nightly-backup`, **Trigger now**.

The dump holds the whole database: books, pages, approvals, costs, sign-in accounts and the job queue.
The drawings and PDFs live in `/var/bookstudio/files`, which is not in the dump. Turn on your VPS provider's
weekly snapshot for those (the plan's "VPS weekly backup"). Copying the dumps to a cloud folder is a
later step, once a cloud folder is chosen.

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
