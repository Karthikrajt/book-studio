# Plan 076

| Part | Files |
| --- | --- |
| Map of a page | `Infrastructure/Kids/AreaMap.cs`, called by `ReleaseBuilder`; `drawing` in a page of `/books/{id}` |
| Studio | number of areas and the warning on a book's page in "Kids app" |
| Steps and picture | `mobile/lib/draw/steps.dart`, `areas.dart`, `painting.dart` |
| Paper, tools, screens | `paper.dart`, `tools.dart`, `canvas_screen.dart`, `pages_screen.dart`, `own_pictures.dart` |
| Kept pictures | `artworks.dart`, table `artworks` on the phone, files `artworks/{id}.steps`, `.before`, `.png` |

## Choices

- **Lines are a grey picture laid over with "multiply"**, smaller than one with transparency: white lets the colour through, black stays black.
- **One layer of colours in the order of the steps**, not separate layers for fills and lines: a fill covers what was drawn in its area, and the rubber rubs out both, as a child expects.
- **A fill remembers its place, not the number of its area**, so a picture stays right when a book gets a new copy. The picture also remembers which drawing it was made on.
- Every 25 steps the picture is drawn once into a picture of its own; three of those are kept. Undo draws from the nearest one.
- Saving writes a new file completely, keeps the one before, and only then swaps them.

## New package in the app

`gal` (BSD) puts a picture among the phone's photos. Android 10 and older ask for a permission, newer ones don't.

## Going back

No database change on the server. The phone gets one new table.
