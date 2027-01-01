# Spec 081: safety, privacy and quality check of the kids' app (K11)

State: **Approved by the owner on 2027-01-01** ("Do all the phase. do not wait for me"), and on 2027-01-02 to be built here and merged when the tests pass.

## What and why

Before strangers' children use the app, somebody looks for what could harm them: data that leaves the phone, a way into another family's pictures, a button too small, words cut off. Whatever a machine can look at is checked at every change from now on, so that it stays true.

## Rules

- Without an account the app sends only what it needs to fetch books, and plain sums. A test goes through every screen and reads every request.
- Every address of the server asks for an account's key, except those written down by name.
- The finished app asks for no permission outside a written list, holds no key, and stays under 60 MB. GitHub looks into it at each build.
- Every screen works with double-size letters in Tamil, on a small phone and lying down, has buttons of at least 48 points with a name for the screen reader, and words that stand out.
- The privacy pages (English and Tamil) say what is really kept and what Google gets from an ad.

## Left out

A lawyer's look (D7), a cheap real phone and a Tamil reader: only the owner can arrange them. They are in the [report](report.md).

## Vision check

ON COURSE. It serves V8 and the safety rules for children's content; no AI, no cost.
