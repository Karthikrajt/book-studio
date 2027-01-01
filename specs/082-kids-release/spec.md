# Spec 082: the kids' app ready for the Play Store (K12)

State: **Approved by the owner on 2027-01-01** ("Do all the phase. do not wait for me"), and on 2027-01-02 to be built here and merged when the tests pass. **Nothing is uploaded to a store.** That needs the owner's accounts and a separate yes.

## What and why

Everything that can be prepared without the owner's accounts, so that the way into the store is a list of steps.

## Rules

- A signed app is only built when the owner starts it, on `main`. Pull requests never see the key.
- Without the key, apps stay test apps that the store refuses.
- Real ads come only into a build for which the owner said so; otherwise Google's test ads.
- Every quarter of an hour the uptime check also asks the kids' app's server.
- The store's texts promise only what the app does today.

## Left out

Uploading, testers, the release in steps and watching it (K12-01, K12-02): they begin with the owner's Play account.

## Vision check

ON COURSE. It serves V8; no AI, no cost. The store's fee and accounts are the owner's choice.
