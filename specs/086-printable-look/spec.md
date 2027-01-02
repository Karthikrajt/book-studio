# Spec 086: The printable PDF, after the owner's tiger sample

**Asked for by the owner on 2027-01-02**, with two files: the printable A4 that the app made of "Bengal Tiger Colouring Adventure",
and the same book the way it should be.

## What was different

| | The app | The sample |
| --- | --- | --- |
| Cover | logo, ages badge and author printed over the picture | the whole picture in a white margin; on its foot the logo on the left, the author in the middle and the plum age badge on the right (the owner's choice after seeing them below the picture) |
| Second page | welcome, name box, one small line of licence | also how to print, a note for grown-ups and a full licence, in black |
| Page heading | "Colour the Bengal Tiger Hill!" | "Tiger on a Big Rock" |
| Drawing page | coloured frame and fact box, standing left of the middle | black only, no frame, in the middle |
| Foot of a page | the title and a number | the brand, the website and the page number |
| End | stops after the last drawing | a certificate, and a goodbye page with a promise, a QR code and the sources of the facts |

## What it does now

1. The printable (A4 and US Letter) of every book has the sample's cover, welcome page, foot, certificate and
   goodbye page. Colouring books also have its drawing page. A cover without painted words keeps its own design.
2. The AI writes the book's own words with the page list, in the same call: award, promise, goodbye and so on (`PrintableWords`). Without them the
   general words from Settings are printed.
3. At Gate 2 the owner changes them in the cover editor. That makes a new version and a `HumanEdit`.
4. **Sources of facts are only typed by the owner.** An AI could invent one, so the app never asks it for any.
5. Books for adults get no certificate, promise or hug.
6. Saved settings that still have the old starting heading or licence get the new ones; the owner's own wording stays.

7. **Picture stories, story collections and comics** (asked for by the owner later the same day: "will be applicable for all the other
   books?") get the same cover, welcome page, foot, certificate and goodbye page. Their pages stay in full colour. Their award and goodbye
   words are general ones until the owner changes them in the cover editor; no story prompt was changed. These pages are in English, also in Tamil books.

The KDP paperback keeps its design. It gets the new headings, and its drawings now stand in the middle too.
Files that are already laid out stay as they are until the owner saves the book's cover or a page at Gate 2.

## Vision check

ON COURSE: better books to sell (the printable is the Etsy and Gumroad product), with less handwork: the owner made the sample by hand.
No extra AI call; the page list answer is a little longer.
