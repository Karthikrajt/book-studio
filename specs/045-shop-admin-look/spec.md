# Spec 045: a new look for the shop's admin portal

**Asked by the owner on 2026-12-28:** "redesign admin completely". Approval: that message, for building; going live needs the owner's yes.

## What was wrong

On a phone every page began with a column of filters, every row was a list of labels, 30 pages stood in one hidden menu, and the start page was
mostly zeros. It looked like office software and not like the shop.

## What it must do

1. Look like the shop: its colours, Fredoka and Nunito, toy-block buttons, the awning and the owner's own pictures. Nothing invented.
2. Phone first: five rooms in a bar at the bottom (Home, Orders, Products, Customers, Setup), the neighbours of a page as buttons at its top,
   forms that come up from below, the save button always in reach. From 1024 px a menu at the left.
3. Home answers three questions: is the shop open, and what is missing before it can; what is waiting now (only what is more than zero); what
   was sold.
4. Lists: search first, a few choices as buttons, each row a slip with its title, state and buttons. On a computer they stay tables.
5. An order shows how far it is.
6. Plain names for pages. Addresses, permissions and the server stay as they are.

## Checks

`npm run test:full` opens every page on a phone and a computer: nothing too wide, no accessibility mistake (axe), no error; and it buys, sends,
returns and refunds through the new pages.

## Vision check

DRIFTING, like phase 44: it serves the shop (not yet part of `docs/VISION.md`) and polishes something that already worked. The owner asked for it.
