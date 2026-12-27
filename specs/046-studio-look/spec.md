# Spec 046: Book Studio in the same look as the shop's admin portal

**Asked by the owner on 2026-12-28:** "Same theme can be redesign for the studio also... But show color different go that better understand",
and then "One it completed merge it.. I will check at morning". Approval: those two messages, for building and for going live.

**Our reading of "color different":** the same style, with other main colours, so that one look tells the owner whether they are in the shop
or in the studio.

## What it must do

1. The admin portal's style: Fredoka and Nunito, white paper cards without lines, buttons like toy blocks, round filter buttons, a
   crayon line under each title, a menu of coloured tiles, a full-width bar at the bottom of the phone.
2. Its own colours: plum wall, lavender page, violet buttons and mint for the chosen menu entry. The shop's admin keeps navy, sky, blue and
   yellow. On phones the word "Studio" stands beside the logo.
3. Each part of the studio has one colour, in the menu and on its pages: Today mint, Ideas orange, Books violet, Calendar pink, Money green,
   Settings blue.
4. Today starts with a picture: a row of colour pencils over a drawing table with Dishu and Ruva, as the admin's Home has its shop front.
   The three numbers become tiles.
5. Ideas: its four pages (Waiting, Daily, Planner, Characters) are buttons at the top on phones and entries in the sidebar on computers.
   New suggestions show as tiles when there are some.
6. Settings: 14 tiles instead of one very long page. A tile opens one part. All parts stay loaded, so typed words are kept when moving
   between them. Links such as `settings#etsy` from another page still work; inside the studio `settings?part=etsy` is used.
7. No change to books, gates, spending, stores or the database.

## Checks

Every main screen at 360, 390 and 1280 px, and the main ones at 820 px: nothing wider than the screen, and no WCAG A or AA mistake found by
axe. Each Settings tile opens its own part, and saving works.

## Vision check

DRIFTING, like phases 44 and 45: it breaks no limit and makes the studio quicker to read on a phone, but it polishes screens that already
worked instead of building the next part of the vision (V3, videos). The owner asked for it.
