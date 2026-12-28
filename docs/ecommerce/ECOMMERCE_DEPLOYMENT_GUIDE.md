# Online shop: going live

The shop travels with Book Studio: one merge to `main` tests, builds and installs both. The first start adds the shop's tables. Nothing has to be
run on the server. General server setup is in [`docs/DEPLOY.md`](../DEPLOY.md).

## The first time

1. **Merge the pull request.** Wait for the green *Deploy* on GitHub (about 15 minutes). It checks the shop, the admin portal, the API and Book Studio.
2. **Get in.** Sign in to Book Studio, **Settings → Online shop → Open the shop's admin**. You are now the shop's Super Admin.
3. **Set up a way back in**: the person icon at the top, set a password and switch on the authenticator.
4. The landing page still shows the samples, and nobody can order. That stays so until you put a real product on sale.
5. Follow the [admin guide](ECOMMERCE_ADMIN_USER_GUIDE.md#opening-the-shop) for products, policies and opening, and the
   [external setup](ECOMMERCE_EXTERNAL_INTEGRATION_SETUP.md) for payments and email.

> The day you put the first real product on sale, the samples disappear everywhere. Have a few products ready and put them on sale together.

## Three places to run it

| | Where | Data | Keys |
| --- | --- | --- | --- |
| Development | Your computer: `dotnet run --project src/BookStudio.Web` and `src/BookStudio.Worker`; the page with `npm run dev` in `ecommerce/web` | Local PostgreSQL | None, or test keys |
| Trial (UAT) | The live server **before opening**, with Razorpay in test mode and the shop closed or opened for an hour. Or a second small server made with the same script | Real settings, test orders | Test keys |
| Live | The server | Real | Live keys |

There is no separate trial server today; it would cost another monthly rent. Test orders are marked "test mode" in **Payments**.

## Settings

`deploy/shop.env.example` lists every server setting. Most people enter them in the portal instead. The database, files and encryption keys are
the ones Book Studio already uses.

## Using a domain

1. Buy a domain and add an `A` record to the server's IP address. Wait until it answers.
2. On the server, as root: `bash book-studio/deploy/setup-vps.sh --domain YOUR-DOMAIN` (safe to run again; it gets the certificate, and the IP address keeps working). For `dhiruvs.in` see [`docs/DEPLOY.md`](../DEPLOY.md#the-domain-dhiruvsin).
3. On GitHub: Settings → Variables → `SITE_URL` = `https://YOUR-DOMAIN`.
4. In the shop: **Store details → Web address of the shop**. Then update the webhook addresses at Razorpay and the couriers and the redirect address at Google.
5. Etsy's callback address in Book Studio changes too (see [`AI-AND-STORES.md`](../AI-AND-STORES.md)).

## Watching it

| Address or page | Says |
| --- | --- |
| `/health` | The web app runs |
| `/health/ready` | The database answers and the worker checked in within two minutes. Use this one for an uptime monitor |
| `/version` | Which commit runs |
| Admin → **Health check** | Database, files, worker, waiting emails, each company, and messages that failed |
| `/studio/jobs` | All jobs; the shop's start with `shop-` |
| `journalctl -u bookstudio-web -u bookstudio-worker` | Logs on the server. No keys, passwords or card data are ever written there |

| Job | When |
| --- | --- |
| `shop-emails` | every minute |
| `shop-expired-orders` (frees stock of unpaid orders) | every 5 minutes |
| `shop-payments` (compares with Razorpay, sends waiting refunds) | every 10 minutes |
| `shop-webhooks` (messages that failed) | every 10 minutes |
| `shop-books` (finished books from Book Studio) | every 15 minutes |
| `shop-parcels` (asks couriers for news) | every hour |
| `shop-morning` (low stock, the team's report, clearing old personal data) | 7:15 AM India |

## Backup and getting back

Book Studio's nightly dump holds the whole database, so **the shop's orders, stock and accounts are in it**, and the weekly zip has product
pictures, PDFs and the encryption keys. Steps to restore: [`docs/BACKUP.md`](../BACKUP.md).

- **Once there are real orders, copy the backups off the server every day.** A lost disk would otherwise lose orders and invoices you must keep by law. This copy isn't automatic yet: it needs a cloud account from you.
- After a restore, orders since the dump are missing here but not at Razorpay. Compare **Payments** with Razorpay's dashboard for that day.
- Without the encryption keys everything works except the saved connections: type those again.

## Going back

A deploy that doesn't start goes back to the previous version by itself. To go back later, revert the pull request on GitHub and merge. The
shop's tables stay and harm nothing. To stop selling at once, press **Store details → Close the shop**: orders already made go on as usual.
