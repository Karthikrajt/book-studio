# Spec 049: notifications on the owner's phone and computer

**Asked by the owner on 2026-12-28:** "Push nofiication needed." Asked about more alerts such as low stock: "yes..". Our reading: the owner's two
installed apps (spec 047), not messages to the shop's customers. Going live needs the owner's yes.

## What it must do

1. Book Studio tells the owner about every new update on Today: a book ready for a gate, a book that stopped, a problem, the summaries.
2. The shop's admin tells the team about every new entry of its Notifications page: new orders, payments, refunds, returns, parcels, enquiries,
   reviews and low stock.
3. It works while the app is closed. Pressing a notification opens the page it is about.
4. Each device is switched on by its owner, with a test button: in Book Studio under Settings, Notifications; in the admin on the Notifications
   page. "Turn off everywhere" is for a lost phone.
5. Books are made at night, so Book Studio's news between 10 PM and 7 AM (India) waits until 7 AM. The shop's news always comes at once. More than
   three at a time become one notification.
6. Signing out of the shop's admin turns that device off, because its messages show customers' names. A blocked team member hears nothing more.

## How

- The standard "web push" of the browsers, free of charge. The message is encrypted on our server for one device (RFC 8291), so Google, Apple,
  Mozilla or Microsoft, who carry it, can't read it. Written with .NET's own cryptography; no new package.
- The server makes its own signing key once and keeps it encrypted in the settings table, like the AI key. Nobody types or sees it.
- The worker looks for new alerts and notices every 15 seconds (`PushLoop`, `PushNews`). Making a book or taking an order never waits for a phone.
- The server only calls the push companies of the known browsers, never another address a browser hands in.
- `push.js` in each app shows the message. It keeps no copy of any page.

## Checks

`PushTests` (the standard's own example, one message once, the night, a blocked person, devices that are gone, wrong addresses) and the
rights test of the admin's API. By hand: both apps show a pushed message in Chrome. A real phone can only be tried when it is live.

## Vision check

DRIFTING, like phases 44 to 48, but useful for it: a stopped book or a waiting gate is seen at once, which was a weak point on the progress page. It
breaks no limit and skips no gate. The owner asked for it.
