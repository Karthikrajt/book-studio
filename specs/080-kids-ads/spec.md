# Spec 080: ads in the kids' app (K10)

State: **Approved by the owner on 2027-01-01** ("Do all the phase. do not wait for me"), and on 2027-01-02 to be built here and merged when the tests pass. Ads stay **off** until the owner turns them on.

## What and why

Books in the app are free. Small ads may pay for the server, in two places where a grown-up is as likely to look as a child.

## Rules

- One banner (320 x 50) below the last book of **Stories** and of **Colour**. Nowhere else, ever: not on Home, in a book, a picture, a game, Listen, Mine or at the start of the app. The server can only choose among these two, and the app knows no others.
- Every request asks for child treatment, rating G, and ads that aren't chosen by what somebody did before.
- The phone's advertising number is never read: the permission is taken out of the app.
- The word "Ad" stands above it, and at least 32 points lie between it and the nearest book.
- No ad, no network or switched off: no gap and no wait.
- At least two minutes between two ads (the owner can change it, 60 seconds at the least).
- Google's ad program doesn't start before the first place that may show an ad. With ads off it never starts.

## For the owner

Studio → Books → Kids app → App settings: on or off, which of the two places, the time between, and the publisher number of AdMob, from which the page `/app-ads.txt` is made.

## Left out

Real ads (K10-02): they need the owner's AdMob account and app name, and a look at the law for children in India (D7). Until then the app holds Google's test numbers, which earn nothing. Full-screen ads, ads with sound and ads for rewards are not planned.

## Vision check

ON COURSE. It serves V8 and the goal that the app pays for itself, uses no AI and costs nothing.
