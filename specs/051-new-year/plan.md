# Plan 051

Server: `NewYearSettings` beside `StoreSettings`, one row in `shop.Settings`, two admin addresses, one more field in `GET /shop`, four more built pages.
Shop: one folder `newyear/`; `App.jsx` only chooses between the blue doors and the New Year. Admin: one page `NewYear.jsx`.

Reused: `ShopSettingsStore`, `ShopLog`, the rights of the roles, `Form`, `Chips` and `Load` of the admin's kit, `isCalm`, the shop's colour tokens and
buttons, the owner's pictures, `scenes/lib.py`.

Risk: a failed deploy goes back to the old code. The extra settings row is then simply not read.
