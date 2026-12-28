# Spec 048: searchable dropdowns and a master list of places

**Asked by the owner on 2026-12-28:** "all the dropdown searchable dropdown.. create master page for state,city and other location.." Read as
the shop's admin. Going live needs the owner's yes.

## What it must do

1. Every dropdown in the shop's admin opens a list and can be searched by typing, with a finger, a mouse or the keyboard alone, and also inside
   a dialog. The few-choice buttons above lists stay buttons.
2. Setup has a page "States, cities and places". States are the 36 of the GST list and can't be added or renamed, because their codes decide the
   tax. Towns can be added, changed and deleted. A town can have areas with PIN codes.
3. Every address in the admin (store, warehouses, offers) takes state, town and PIN code from this list. Any other town can still be typed.
4. Delivery can be stopped for a whole state. The server refuses parcels there; PDFs can still be bought.
5. The list starts with Indian towns of 1,000 people or more from GeoNames (CC BY 4.0). It is filled once; what the owner deletes stays away.

Not in it: the customers' own address form keeps its fields, because the owner's words were about the admin.

## Checks

Server tests for the towns, their permissions and the refused state; `npm run test:full` uses the dropdowns, the places page and an area's PIN code,
and opens every page on a phone and a computer.

## Vision check

DRIFTING, like phases 44 and 45: it serves the shop, which is not yet in `docs/VISION.md`. The owner asked for it.
