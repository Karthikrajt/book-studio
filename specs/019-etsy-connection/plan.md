# Plan: Etsy shop connection and sales import

- **Core**: `Sale.StoreLineId` (Etsy transaction id); `SaleMoney.ToInr` shared by the import and the Money form.
- **Infrastructure**: `EtsyConnection` (typed HttpClient): keys and tokens in setting `Etsy:Connection` (secret and
  refresh token protected with purpose `BookStudio.Etsy.v1`), OAuth begin/complete with PKCE, token refresh with
  rotation, authorised requests. Falls back to the old `Etsy__*` environment values until something is saved.
  `EtsyClient` uses it and returns `StoreDraft(StoreId, Live)` instead of the old `IsLive` flag.
  `EtsySalesImporter` reads `GET shops/{id}/receipts?was_paid=true&min_created=…` (100 per page, 3 days of overlap)
  and adds new lines. `SalesJobs.ImportEtsySales` recurring at 01:00 UTC.
- **Database**: migration `AddSaleStoreLineId` (nullable column, unique filtered index on Store + StoreLineId).
- **Web**: `/etsy/connect` and `/etsy/callback` (full sign-in required); Settings → Etsy shop panel.
- **Constitution check**: gates untouched (drafts only, from Queued slots); secrets encrypted, admin only; store rules
  still configuration; fakes in tests.
