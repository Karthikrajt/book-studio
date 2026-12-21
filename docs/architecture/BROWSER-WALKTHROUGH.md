# Browser walk-through (21 December 2026)

The app was run locally (web and worker, PostgreSQL 16, stand-in AI) and driven with Playwright in headless
Chromium. Sign-in used the real first-account set-up, authenticator code and recovery codes.

## What was checked

- **Every screen** at phone (390 px), tablet (820 px) and desktop (1280 px): Today, Ideas, New book, Books,
  Calendar, Money, Settings (including the new Etsy shop panel), the jobs dashboard and the "page not found" screen.
- **All four book types, through all three gates**, each started from the New book wizard on the phone:
  - Colouring book (10 drawings): Gate 1 → drawing → Gate 2 grid, page editor, cover designer → Gate 3 listing →
    scheduled → KDP upload pack and calendar.
  - How to draw book (10 pages): same path.
  - Picture story: Gate 1 story → picture chart approved → pages drawn → Gates 2 and 3 → KDP pack.
  - Story collection (3 stories): Gate 1 → chart → each story's words, then pictures, approved in turn → Gates 2
    and 3 → KDP pack.
- For every book, at all three widths: book page, Gate 1, Gate 2, page 1, cover, Gate 3 and KDP pack.
- On each screen: browser console errors, page errors, server (5xx) answers, the error banner, and sideways scroll
  (`scrollWidth` wider than the window).

## Result

No console errors, no server errors, no error banners and no sideways scroll on any screen. One visual fix: the Etsy
keys form showed the browser's default box around its fields; it now uses the plain form style.

## Not covered

- Real AI and real Etsy (the container can't reach them); these are covered by tests with fakes.
- A real phone's touch keyboard and Safari.
