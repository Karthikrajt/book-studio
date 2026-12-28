# Spec 047: Book Studio and the shop's admin as two apps

**Asked by the owner on 2026-12-28:** "I should able to instal and use it locally". Asked what that means, the owner chose "Studio and shop
admin as two apps", and not a full copy on their own computer. It goes live only after the owner's yes.

## What it must do

1. Book Studio can be installed from the browser on Android, on a computer (Chrome or Edge) and on an iPhone's Home Screen. It opens in its own
   window without the address bar, with a purple icon marked "Studio".
2. The shop's admin can be installed beside it as a second app, with a blue icon marked "Admin".
3. A button does it: Book Studio under Settings, Install as an app; the shop's admin under Setup, Install as an app. Where the browser can't be
   asked from a button, the page says which menu entry to use.
4. The shop's admin has a way in through Book Studio on its sign-in page. The owner's shop account was made by that door and may have no password.
5. Both still need the internet. Books, orders and pictures stay on the server.
6. The shop's own pages don't change and can't be installed.

## How

- One web app manifest per app. Both are on one address, so each has its own `id` and `scope` (`/studio/` and `/admin/`); that is what keeps
  them two apps. No new package.
- No service worker: browsers no longer need one to install an app, and a stored copy of the pages could show old books or prices.
- The logo is used as it is, on a plum or navy ground, never redrawn. The `maskable` icons keep everything inside the circle that phones cut out.

## Checks

`InstalledAppTests` (two different apps, right places, icons there and in the right size), and the whole-shop browser test (the server sends the
manifest and its icons). By hand: Chrome's own list of reasons against installing is empty for both.

## Vision check

DRIFTING, like phases 44 to 46: it breaks no limit and makes the daily check of books and orders quicker on the phone, but it builds no new part
of the vision. The owner asked for it.
