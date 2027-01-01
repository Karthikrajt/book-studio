# F. Screens and look

State: **proposed**. The picture shows the direction; it is for the owner to approve or change before Phase 2.

![First look](first-look.png)

## The idea: a box of crayons

The app's menu is a crayon box. Five crayons, one for each part. The chosen one stands up. Each colour then fills the screens of its part, so the place is clear
without reading. Everything around it is quiet: flat colour, white paper, the brand's children. No shine, no shadows under everything, no rows of equal cards.

| | Colour | On it | Used for |
| --- | --- | --- | --- |
| Ink | `#173B2C` dark green | white | All text and lines. Not black, and not the studio's plum or the shop's navy |
| Tomato | `#D93A43` | white | Stories |
| Orange | `#F58A07` | ink (white would be too weak) | Colouring |
| Blue | `#2C6FD6` | white | Listening |
| Green | `#28834B` | white | Games |
| Pink | `#C7377F` | white | My creative world |
| Yellow | `#FFD23F` | ink | The crayon box, stars, the word being read. Never for a main button |
| Paper | `#FFFFFF` | ink | Where there is something to read |

Light grounds: sky `#CFEFFA`, peach `#FFE7C7`, mint `#BFE8C4`, rose `#FBD9E8`, and night `#16326B` for listening.

**Letters**: Fredoka for titles and buttons, Nunito for reading, Noto Sans Tamil for Tamil: the same free fonts as the printed books. Story text 26, title 28, button 17 to 20, smallest 14. Text grows with the phone's setting up to double size.

**Pictures**: only the brand's children (Dishu, Ruva, their friends, Grandpa and Grandma) and the books' own pictures. Books for other characters keep their own.

## Rules for every screen

1. One big thing to do. It is where the thumb is.
2. Anything to touch is at least 56 px, 12 px apart. Small ones only in Grown-ups (48 px).
3. Icon, colour **and** word together; a long press says the word aloud.
4. Nothing flashes. Movement answers a touch, or happens once on arrival. With "less movement" on, pages fade instead of turning.
5. Never a dead end: an empty place shows a child of the brand and one button.
6. Words in the app are short, kind and true. No "Oops!". No hurry, no streaks, no "come back tomorrow".
7. Sounds are short, can be switched off, and follow the phone's silent switch.

## Way through the app

```mermaid
flowchart TD
  ST[Start] --> HO[Home]
  HO --> S[Stories] --> SB[Book] --> RD[Reader] --> EN[The end: colour it, play it, hear it]
  HO --> C[Colouring] --> CB[Book's pages] --> CA[Canvas]
  HO --> L[Listen] --> PL[Player]
  HO --> G[Play] --> GA[Game] --> DO[Well done]
  HO --> M[My creative world] --> GL[Gallery] --> CA
  M --> DR[Draw] --> CA
  M --> BA[Badges]
  EN --> CA
  EN --> GA
  EN --> PL
  HO -->|small lock| GU[Grown-ups]
```

The crayon box is on the six main screens and hidden inside the reader, canvas, player and games. The phone's back key always goes one step back and saves first.

## Screens

| # | Screen | On it, from top | Empty or broken |
| --- | --- | --- | --- |
| 1 | **Start** | The logo on sky, under 2 seconds. No sound | Without a network it opens what is on the phone |
| 2 | **Home** | Logo, stars, lock. The children in a scene. Carry on (the last book, picture or story heard). New this week. Popular colouring. Listen. Play. Recent artwork. Rows without content are left out | First day: "Pick your first story", three covers |
| 3 | **Stories** | Search, ages and categories as picture buttons, "Carry on", "Favourites", then covers two in a row | "Nothing with these. Show all" |
| 4 | **Book** | Cover, name, ages, languages, heart. Read, Listen, Colour, Play (only those that exist). Download. "How it was made" (AI statement) | Not there any more: says so, back to Stories |
| 5 | **Reader** | Picture, words on white paper below, page back, place in the book, page on. Close and Listen on top. Text size and language behind a letter button | Picture missing: the words stay readable, "Try again" |
| 6 | **The end** | "The end", a star, three big ways on | – |
| 7 | **Colouring** | Books as covers, "Carry on" with own small pictures, themes | As 3 |
| 8 | **Canvas** | Back, undo, redo, Done. Page. Five tools. Colours. Size appears over the chosen tool on a second tap | "Your picture is safe on this phone" when saving online fails |
| 9 | **Listen** | Night ground, covers, "For bedtime", lengths | As 3 |
| 10 | **Player** | Who tells it, page picture, place, back, pause, on. Voice, language, speed, music, sleep timer | No network and not downloaded: "Download it first", downloaded ones offered |
| 11 | **Play** | Games by kind with a picture, stars won | As 3 |
| 12 | **Game** | What to do in one sentence, read aloud. The game. A hint from a child of the brand | – |
| 13 | **Well done** | Stars, "Again", "Next" | – |
| 14 | **My creative world** | Newest pictures on a string, Draw something new, badges, then My stories and My collections | "Your first picture will hang here" |
| 15 | **Gallery** | All pictures, unfinished marked with a crayon, favourites, bin | – |
| 16 | **Draw** | Ground, templates, stickers and stamps in the canvas | – |
| 17 | **Badges** | Won ones in colour; the next one says what is left ("2 puzzles to go") | – |
| 18 | **Grown-ups** | Behind a small sum. Gmail sign-in, other phones, downloads and space, language, sound, privacy, about, delete account | – |
| 19 | **Sign in** | Year of birth, what is saved and why, Google's own button | Cancelled, no network, blocked, shop password: each with its own sentence |
| 20 | **Update needed** | One sentence, button to the store; downloaded things still open | – |

The brief's "login screen" is number 19. By the owner's decision D1 it isn't at the door but in Grown-ups.

## Page layouts in a story

| Layout | On a phone held upright |
| --- | --- |
| Text and picture | Picture above, words on white paper below |
| Picture only | Picture fills the screen; a tap shows the buttons |
| Text with voice | Few words, large, the sentence being read on yellow |
| Interactive | As the first; spots answer a touch. After 4 quiet seconds one spot glows once |
| Animated | One thing on the page moves gently |
| With a game | The page, then a green button "Play this" |
| With a colouring page | The page, then an orange button "Colour this" |
| Comic (exists in Book Studio) | One panel after another, or the whole page |

## Ads

| Place | Ad |
| --- | --- |
| Below the covers in Stories and Colouring | One banner, on its own ground, marked "Ad", at least 24 px from anything to touch |
| Home | Not at first. Maybe below the last row after a month of experience |
| Reader, The end, canvas, player, games, Well done, My creative world, Grown-ups, Start | **Never** |

## Sizes

Phones from 360 px wide. From 600 px: covers three or four in a row, reader with picture and words side by side, tools at the side of the canvas. Turning the phone works in reader, canvas and games. Checked at 360, 412, 800 and 1280 px.

## Access

- Every picture button has a spoken name; a page's picture is described by the page's subject from Book Studio.
- Colour is never the only sign: the chosen tool is dark and named, a chosen colour has a ring, the chosen crayon stands up.
- Games have a tap way beside dragging: tap the piece, tap the place.
- White on tomato, blue, green and pink, and ink on orange and yellow, must each measure 4.5 to 1 or better (table in the tests).
- The canvas can't be fully used with a screen reader. Fill with named areas is looked at after the first release.

## Words

| Where | English | Tamil (to be checked by the owner) |
| --- | --- | --- |
| Parts | Stories, Colour, Listen, Play, Mine | கதைகள், வண்ணம், கேள், விளையாடு, என்னுடையவை |
| Carry on | Carry on reading | தொடர்ந்து படி |
| Delete | Put this picture in the bin? | இந்தப் படத்தைக் குப்பையில் போடவா? |
| No account | Everything is saved on this phone only | எல்லாம் இந்த ஃபோனில் மட்டும் சேமிக்கப்படும் |

## In the studio

The "Kids app" part uses the studio's own look (`docs/DESIGN-SYSTEM.md`), with a seventh part colour to be chosen. Screens: [G](G-ADMIN-WORKFLOW.md).
