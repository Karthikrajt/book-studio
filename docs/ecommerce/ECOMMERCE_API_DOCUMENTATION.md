# Online shop: API

All addresses start with `/api/v1` and speak JSON. A full machine-readable description, with every field, is at `/api/v1/openapi.json`; it opens
for anyone signed in to the admin portal.

## Rules for every call

- **Signing in** sets a cookie the page's scripts can't read. Customers have `shop.auth` (30 days), the team has `shop.admin` (10 hours without use).
  One never opens the other's side, and neither opens Book Studio.
- **Changing anything** needs the header `X-Requested-With: shop`. Another website can't make a visitor's browser send it. Only webhooks go without.
- **A guest's order** opens with `?t=` and the key from the checkout or the email. The order number alone opens nothing.
- **Lists** take `page`, `size` (at most 100) and `q`, and answer `{ items, total, page, size }`.
- **Errors** follow RFC 9457: `detail` is a sentence for people, `field` names the form field.

| Code | Meaning |
| --- | --- |
| 400 | The shop's rules don't allow it, or something is missing. `detail` says what |
| 401 | Not signed in |
| 403 | Signed in, but the role doesn't allow it |
| 404 | Not there, or not on sale any more |
| 409 | Something else still uses it, or it exists already |
| 429 | Too many tries. Sign-in, checkout and enquiries: 12 a minute from one address. Other changes: 60 |
| 502 | Another company (Razorpay, a courier, Google, the mail service) refused or didn't answer |

## The shop

| | Address | What it does | 
| --- | --- | --- |
| GET | `/api/v1/shop` | Name, policies, questions, categories, states and what is switched on. `onlyCountdown`: the shop is closed and this visitor sees only the New Year page; products, checkout, questions and new accounts then answer 403 to all but the team |
| GET | `/api/v1/products` | Products on sale. Query: `q category age language from to sort page size` |
| GET | `/api/v1/products/{slug}` | One product with its reviews |
| GET | `/api/v1/images/{name}` | A product picture |
| POST | `/api/v1/enquiries` | Send a gift pack, a question or a request |
| POST | `/api/v1/auth/register` | New customer account |
| POST | `/api/v1/auth/login` | Sign in |
| POST | `/api/v1/auth/logout` | Sign out |
| POST | `/api/v1/auth/forgot` | Email a link for a new password. Never says whether the account exists |
| POST | `/api/v1/auth/reset` | Choose a new password with the emailed link |
| POST | `/api/v1/auth/verify` | Confirm the email address |
| GET | `/api/v1/auth/me` | Who is signed in, or `null` |
| GET | `/api/v1/auth/google/start` | Go to Google. `for=admin` or `for=mailbox` for the team |
| GET | `/api/v1/auth/google/callback` | Back from Google |
| PUT | `/api/v1/account/profile` | Change name and phone |
| POST | `/api/v1/account/password` | Change or set the password |
| POST | `/api/v1/account/verify` | Send the confirmation email again |
| POST | `/api/v1/account/google/unlink` | Unlink Google |
| POST | `/api/v1/account/delete` | Delete the account; orders stay without it |
| GET | `/api/v1/account/addresses` | Own addresses |
| POST | `/api/v1/account/addresses` | Own addresses |
| PUT | `/api/v1/account/addresses/{id}` | Own addresses |
| DELETE | `/api/v1/account/addresses/{id}` | Own addresses |
| GET | `/api/v1/account/wishlist` | Own wishlist |
| PUT | `/api/v1/account/wishlist/{productId}` | Own wishlist |
| DELETE | `/api/v1/account/wishlist/{productId}` | Own wishlist |
| GET | `/api/v1/account/cart` | Own saved cart |
| PUT | `/api/v1/account/cart` | Own saved cart |
| GET | `/api/v1/account/orders` | Own orders |
| POST | `/api/v1/account/reviews/{productId}` | Write a review of a delivered product |
| POST | `/api/v1/checkout/quote` | Prices of a cart, worked out by the server |
| POST | `/api/v1/checkout` | Place the order and start the payment. `requestKey` makes a double tap one order |
| GET | `/api/v1/orders/{number}` | One order |
| POST | `/api/v1/orders/track` | Find an order or request by number and phone or email |
| POST | `/api/v1/orders/{number}/pay` | Try the payment again |
| POST | `/api/v1/orders/{number}/verify` | After the payment window: the server checks the signature and asks Razorpay |
| POST | `/api/v1/orders/{number}/cancel` | Cancel, until it is packed; the money goes back |
| POST | `/api/v1/orders/{number}/return` | Ask for a return |
| GET | `/api/v1/orders/{number}/invoice` | Invoice as PDF |
| GET | `/api/v1/orders/{number}/files/{item}` | Download a bought PDF |
| POST | `/api/v1/payments/webhooks/razorpay` | Razorpay's messages. Header `X-Razorpay-Signature` |
| POST | `/api/v1/shipping/webhooks/parcel` and `…/express` | Shiprocket's and Delhivery's messages. Header `x-api-key` |

### Placing an order

```http
POST /api/v1/checkout
X-Requested-With: shop

{
  "items": [{ "variantId": "…", "quantity": 2 }],
  "email": "buyer@example.com",
  "address": { "name": "…", "phone": "9876543210", "line1": "…", "city": "Chennai", "stateCode": "33", "pin": "600004" },
  "coupon": "PICNIC10",
  "requestKey": "a new random text of 20 to 100 letters for each order"
}
```

There is no price in it: the server works out every price again. The answer has the order's `number`, its `token` and `pay` (`keyId`,
`providerOrderId`, `amountInPaise`), which opens Razorpay's window. What the window answers goes to `…/verify`.

## Signing in to the admin portal

| | Address | What it does | 
| --- | --- | --- |
| POST | `/api/v1/admin/auth/login` | Email and password |
| POST | `/api/v1/admin/auth/code` | The six digits of the authenticator app |
| POST | `/api/v1/admin/auth/logout` | Sign out |
| POST | `/api/v1/admin/auth/forgot` | Email a link for a new password |
| POST | `/api/v1/admin/auth/reset` | Choose a password with the emailed link |
| GET | `/api/v1/admin/auth/options` | Whether Google sign-in is switched on |

`/login` answers `codeNeeded: true` when the person uses an authenticator app; `/code` then takes its six digits.

## The admin portal

"Signed in" means any team member. Everything else answers 403 without the permission. A test asks every one of these addresses without the
right to use it.

| | Address | Permission | 
| --- | --- | --- |
| GET | `/api/v1/admin/me` | signed in |
| POST | `/api/v1/admin/own/password` | signed in |
| POST | `/api/v1/admin/own/code/start` | signed in |
| POST | `/api/v1/admin/own/code/confirm` | signed in |
| POST | `/api/v1/admin/own/code/off` | signed in |
| GET | `/api/v1/admin/dashboard` | `dashboard.view` |
| GET | `/api/v1/admin/notices` | signed in |
| POST | `/api/v1/admin/notices/read` | signed in |
| POST | `/api/v1/admin/push/look` | signed in, own devices only |
| POST | `/api/v1/admin/push/on` | signed in, own devices only |
| POST | `/api/v1/admin/push/off` | signed in, own devices only |
| POST | `/api/v1/admin/push/test` | signed in, own devices only |
| GET | `/api/v1/admin/reports` | `reports.view` |
| GET | `/api/v1/admin/reports/{kind}` | `reports.view` |
| GET | `/api/v1/admin/reports/{kind}/csv` | `reports.view` |
| GET | `/api/v1/admin/audit` | `audit.view` |
| GET | `/api/v1/admin/orders` | `orders.view` |
| GET | `/api/v1/admin/orders/{id}` | `orders.view` |
| POST | `/api/v1/admin/orders/{id}/move` | `orders.edit` |
| POST | `/api/v1/admin/orders/{id}/cancel` | `orders.edit` |
| GET | `/api/v1/admin/orders/{id}/papers/{paper}` | `orders.view` |
| GET | `/api/v1/admin/returns` | `orders.view` |
| POST | `/api/v1/admin/returns/{id}/answer` | `orders.edit` |
| POST | `/api/v1/admin/returns/{id}/receive` | `orders.edit` |
| GET | `/api/v1/admin/invoices` | `orders.view` |
| GET | `/api/v1/admin/payments` | `payments.view` |
| POST | `/api/v1/admin/payments/check` | `payments.view` |
| GET | `/api/v1/admin/refunds` | `payments.view` |
| POST | `/api/v1/admin/orders/{id}/refund` | `payments.refund` |
| GET | `/api/v1/admin/shipments` | `orders.view` |
| GET | `/api/v1/admin/shipments/ways` | `orders.view` |
| POST | `/api/v1/admin/shipments/rates/{orderId}` | `shipping.edit` |
| POST | `/api/v1/admin/shipments/for/{orderId}` | `shipping.edit` |
| POST | `/api/v1/admin/shipments/{id}` | `shipping.edit` |
| POST | `/api/v1/admin/shipments/{id}/awb` | `shipping.edit` |
| POST | `/api/v1/admin/shipments/{id}/pickup` | `shipping.edit` |
| POST | `/api/v1/admin/shipments/{id}/say` | `shipping.edit` |
| GET | `/api/v1/admin/customers` | `customers.view` |
| POST | `/api/v1/admin/customers/{id}/block` | `customers.edit` |
| POST | `/api/v1/admin/customers/{id}/unblock` | `customers.edit` |
| GET | `/api/v1/admin/enquiries` | `customers.view` |
| POST | `/api/v1/admin/enquiries/{id}` | `customers.edit` |
| POST | `/api/v1/admin/enquiries/{id}/offer` | `orders.edit` |
| GET | `/api/v1/admin/reviews` | `reviews.edit` |
| POST | `/api/v1/admin/reviews/{id}` | `reviews.edit` |
| GET | `/api/v1/admin/staff` | `users.edit` |
| POST | `/api/v1/admin/staff` | `users.edit` |
| PUT | `/api/v1/admin/staff/{id}` | `users.edit` |
| POST | `/api/v1/admin/staff/{id}/invite` | `users.edit` |
| DELETE | `/api/v1/admin/staff/{id}` | `users.edit` |
| POST | `/api/v1/admin/roles` | `users.edit` |
| PUT | `/api/v1/admin/roles/{id}` | `users.edit` |
| DELETE | `/api/v1/admin/roles/{id}` | `users.edit` |
| GET | `/api/v1/admin/settings` | signed in |
| PUT | `/api/v1/admin/settings` | `settings.edit` |
| PUT | `/api/v1/admin/settings/content` | `content.edit` |
| GET, PUT | `/api/v1/admin/new-year` | `marketing.edit` |
| GET | `/api/v1/admin/emails` | `content.edit` |
| POST | `/api/v1/admin/emails/{id}/retry` | `content.edit` |
| GET | `/api/v1/admin/emails/templates` | `content.edit` |
| POST | `/api/v1/admin/emails/templates/{key}/preview` | `content.edit` |
| PUT | `/api/v1/admin/emails/templates/{key}` | `content.edit` |
| DELETE | `/api/v1/admin/emails/templates/{key}` | `content.edit` |
| GET | `/api/v1/admin/integrations` | `integrations.edit` |
| PUT | `/api/v1/admin/integrations/{key}` | `integrations.edit` |
| POST | `/api/v1/admin/integrations/{key}/test` | `integrations.edit` |
| GET | `/api/v1/admin/integrations/webhooks` | `integrations.edit` |
| POST | `/api/v1/admin/integrations/webhooks/{id}/retry` | `integrations.edit` |
| GET | `/api/v1/admin/integrations/health` | `integrations.edit` |
| GET | `/api/v1/admin/books` | `books.review` |
| POST | `/api/v1/admin/books/sync` | `books.review` |
| POST | `/api/v1/admin/books/{id}/approve` | `books.review` |
| POST | `/api/v1/admin/books/{id}/reject` | `books.review` |
| GET | `/api/v1/admin/products` | `catalog.edit` |
| GET | `/api/v1/admin/products/variants` | signed in |
| GET | `/api/v1/admin/products/{id}` | `catalog.edit` |
| POST | `/api/v1/admin/products` | `catalog.edit` |
| PUT | `/api/v1/admin/products/{id}` | `catalog.edit` |
| POST | `/api/v1/admin/products/status` | `catalog.edit` |
| POST | `/api/v1/admin/products/{id}/copy` | `catalog.edit` |
| POST | `/api/v1/admin/products/images` | `catalog.edit` |
| POST | `/api/v1/admin/products/variants/{id}/file` | `catalog.edit` |
| GET | `/api/v1/admin/categories` | signed in |
| POST | `/api/v1/admin/categories` | `catalog.edit` |
| PUT | `/api/v1/admin/categories/{id}` | `catalog.edit` |
| DELETE | `/api/v1/admin/categories/{id}` | `catalog.edit` |
| GET | `/api/v1/admin/taxes` | signed in |
| POST | `/api/v1/admin/taxes` | `tax.edit` |
| PUT | `/api/v1/admin/taxes/{id}` | `tax.edit` |
| DELETE | `/api/v1/admin/taxes/{id}` | `tax.edit` |
| GET | `/api/v1/admin/stock` | `inventory.edit` |
| GET | `/api/v1/admin/stock/moves` | `inventory.edit` |
| POST | `/api/v1/admin/stock` | `inventory.edit` |
| POST | `/api/v1/admin/stock/place` | `inventory.edit` |
| GET | `/api/v1/admin/warehouses` | signed in |
| POST | `/api/v1/admin/warehouses` | `inventory.edit` |
| PUT | `/api/v1/admin/warehouses/{id}` | `inventory.edit` |
| GET | `/api/v1/admin/towns` | `settings.edit` |
| GET | `/api/v1/admin/towns/names` | any team member |
| GET | `/api/v1/admin/towns/states` | `settings.edit` |
| POST | `/api/v1/admin/towns` | `settings.edit` |
| PUT | `/api/v1/admin/towns/{id}` | `settings.edit` |
| DELETE | `/api/v1/admin/towns/{id}` | `settings.edit` |
| GET | `/api/v1/admin/suppliers` | `purchasing.edit` |
| POST | `/api/v1/admin/suppliers` | `purchasing.edit` |
| PUT | `/api/v1/admin/suppliers/{id}` | `purchasing.edit` |
| GET | `/api/v1/admin/purchases` | `purchasing.edit` |
| GET | `/api/v1/admin/purchases/{id}` | `purchasing.edit` |
| POST | `/api/v1/admin/purchases` | `purchasing.edit` |
| POST | `/api/v1/admin/purchases/{id}/order` | `purchasing.edit` |
| POST | `/api/v1/admin/purchases/{id}/cancel` | `purchasing.edit` |
| POST | `/api/v1/admin/purchases/{id}/receive` | `purchasing.edit` |
| POST | `/api/v1/admin/purchases/{id}/pay` | `purchasing.edit` |
| GET | `/api/v1/admin/coupons` | `marketing.edit` |
| POST | `/api/v1/admin/coupons` | `marketing.edit` |
| PUT | `/api/v1/admin/coupons/{id}` | `marketing.edit` |
| DELETE | `/api/v1/admin/coupons/{id}` | `marketing.edit` |
