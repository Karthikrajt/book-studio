# Plan: Half-price pictures

- **Reused**: `AiGateway` (limits, Cost rows), the generators' "draw what is missing" loops, `BookJobs.Generate`, alerts.
- **Core**: `IImageModel` gets `OvernightPriceShare`, `OrderAsync`, `CheckOrderAsync` and `CollectAsync`, with defaults for services without
  the offer. `PictureOrder` is one ordered picture. `PictureWaitingException` says "ordered, not ready": it is not an error.
- **Infrastructure**: `OpenAiClient` makes one batch for each picture, so each page is followed and paid for on its own.
  `AiGateway.ImageAsync(mayWait: true)` orders, collects, or falls back to the normal price. An order is closed in the same save
  that puts its picture on the page. `PictureOrders` asks for all open orders and starts `Generate` again when a book has none left.
- **Worker**: `half-price-pictures`, every 10 minutes. Asking is free.
- **Web**: the choice at Gate 1.
- **Database**: `AddHalfPricePictures`: `Books.HalfPricePictures` (false) and table `PictureOrders`. Additive, safe for the previous release.

## Constitution check

I (extends, no new package), II (gates unchanged), III (guard and Cost row before every order; estimate in the spec), IV (behind
`IImageModel`, fakes in tests): pass. No exception needed.
