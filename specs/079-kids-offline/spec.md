# Spec 079: the kids' app without a network (K9)

State: **Approved by the owner on 2027-01-01** ("Do all the phase. do not wait for me"), and on 2027-01-02 to be built here and merged when the tests pass.

## What and why

Trains, villages, flights, and phones whose data has run out. A book somebody wants on the phone opens there whole, and what a child does without a network reaches the account later.

## For children and parents

- On the page of a book: **"Keep on the phone (12 MB)"**. Then the page says how far it is, and at last "On the phone".
- A kept book has its pictures, its recorded voices, its music, its pages to colour and its games.
- Without a network, Home begins with the row **"On this phone"**.

## For grown-ups (behind the sum)

- **Books on this phone**: each with its size and how far it is, and a bin.
- How much room books may take: 500 MB, 1 GB (at first), 2 GB or 4 GB.
- Download only over Wi-Fi: on at first, because mobile data costs money.
- Take all books off the phone.

## Rules

- A download goes on by itself after anything: no network, a restart, a phone switched off. It goes on with the next file; no file comes twice.
- Every file is checked against its fingerprint. A damaged one is fetched again.
- When the room is used up, the book nobody opened for the longest time goes first. What was opened in the last hour stays.
- **What a child drew never goes**, nor the drawing below its colours, whatever a grown-up clears.
- A book the owner takes out of the app leaves the phones too, within a day of being online.
- After a failure the app waits one minute, then two, then four, up to an hour. When the network comes back it tries at once.

## Left out

- **Work while the app is closed.** Downloads and syncing go on as long as the app runs, and continue when it is opened again. Android would allow a job in the background; it needs one more package and a permission text in the store, for little: a book comes in a minute or two.
- A storage service for the server's files (D6). Needed when many families keep pictures, not for the first tests.

## Vision check

ON COURSE. It serves V8 (the kids' app), uses no AI and costs nothing for each child beyond the server's traffic.
