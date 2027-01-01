# Reliability: AI retries, cost reservation, job locks (Phase 1)

How the app keeps a book moving when the AI service has a bad moment, and how it keeps spending inside the limits.

## AI retries (`OpenAiClient.SendAsync`)

- Short-lived errors are tried again: 429 (busy, but not `insufficient_quota`), 408, 500, 502, 503, 504, a time-out
  or a lost connection. Settings: `Ai:OpenAi:Retries` (3), `RetryDelaysSeconds` (2, 8, 30), `MaxRetryWaitSeconds`
  (60). The service's `Retry-After` is honoured up to the maximum.
- `AiServiceException.Transient` says which kind an error is. Refusals stop the book at once, as before.
- A book still failing after the retries stops with "Stopped: The AI service was busy or unreachable after 4 tries…
  try again later". The fake models never retry.

## Cost reservation (`AiGateway.CallAsync`)

1. Under a PostgreSQL advisory lock (`AiGateway.SpendLockKey`, held only for the check), read this month's and this
   book's spending, run `SpendRules.Check`, and insert a `Cost` row with the estimate and the purpose ending in
   `" (reserved)"`.
2. Make the call outside the lock.
3. Success: the row gets the model, tokens, images and actual cost, and its plain purpose. Failure: the row is
   removed. A crash in between leaves the reserved estimate in place, so the cost is never lost.

No schema change: the reservation is an ordinary `Cost` row.

## Per-book job locks (`BookJobLock`)

- `BookJobs.PrepareIdea`, `Generate`, `RedoPages`, `DrawCoverOption` and `BuildListing` each take a PostgreSQL
  session advisory lock for their book (key space `0x426F6F6B`, key from the book id) on their own connection.
- Jobs for different books run side by side (the worker runs 2 at a time). A second job for the same book waits
  (10 minutes for short steps, 1 hour for drawing), then throws `TimeoutException` and Hangfire retries it.
- This replaces Hangfire's `[DisableConcurrentExecution]`, which locked each method for all books.

## Logging

Each book job runs inside a log scope with `BookId` and `Job`; the worker's console log (journald) prints scopes.
Secrets are never logged.

## The kids' app (`mobile/lib/data/syncer.dart`, `specs/079-kids-offline`)

- The phone keeps everything first and tells the server later. `Again` tries after 1, 2, 4 … 60 minutes, at once when the
  network is back, and every half hour while the app is open and all is well.
- Every request can be sent twice without harm: reading, hearts, games and badges are joined by rule (`SyncApi`), and a picture
  is only replaced by one that goes on from the newest version (`ArtworkRules.MaySave`). Otherwise both are kept.
- Files are written beside the old one and then renamed, so a phone switched off at any moment has the old or the new one whole.
