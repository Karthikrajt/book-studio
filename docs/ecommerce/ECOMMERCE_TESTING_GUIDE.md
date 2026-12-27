# Online shop: testing

No test calls Razorpay, a courier, Google or a mail service. Stand-ins answer like them. GitHub runs everything below for each pull request.

| What | Command | Needs |
| --- | --- | --- |
| Rules, stock, payments, parcels, sign-in, API | `dotnet test --filter "FullyQualifiedName~Tests.Shop"` | PostgreSQL on this computer, or `TEST_DATABASE` |
| All of Book Studio too | `dotnet test` | the same |
| The shop's pages with samples, eight screen sizes | `npm test` in `ecommerce/web` | `npm ci`, `npm run build` |
| The whole shop in a browser: pages, server, database, worker | `npm run test:full` in `ecommerce/web` | .NET, PostgreSQL (`SHOP_TEST_PG`), `npm run build` |

Each test run makes its own database and throws it away.

## What the tests hold

- **Signing in**: register, wrong passwords and lock, reset link once, authenticator, blocked and removed people, roles, the owner's way in from Book Studio. Google: forged statements, foreign state, no second account, never an admin.
- **Every admin address** refuses strangers and people without the permission.
- **Payments**: wrong signature, wrong amount, paid twice, paid too late, bank holds the money, webhook twice or late, refund without an answer.
- **Stock**: 8 buyers at once for the last piece, sets that share parts, moves between warehouses, the database's own limits.
- **Prices**: discounts, best promotion, tax inside the price, CGST + SGST or IGST, rounding.
- **Parcels**: every step, late and repeated news, undelivered, both couriers' answers from their documents.
- **Books**: only after three approvals, one product per book, off sale when turned down, orders stay.
- **Pages**: no button without a name, big enough to press, nothing wider than the screen, no accessibility faults (axe), no errors in the console.

## Two journeys through the whole shop

`full/full.spec.js` does what people do, in a real browser:

1. The owner sets up the shop, adds a product with stock, a tax rate and a code, and opens it. A customer registers, uses the code, closes the
   payment window once, pays, the parcel is made and delivered, the customer writes a review and returns it, one piece comes back damaged, the money goes
   back, and the stock is right at the end.
2. A guest on a phone buys a PDF, pays and downloads it.

It then opens every admin page on a computer and on a phone.

## By hand, on your phone, after going live

1. Open the main address: the landing page looks as before and says "Sample products. Ordering is not open yet."
2. Book Studio → Settings → **Open the shop's admin**. Look around the menu.
3. `/admin` in a private window asks for a password.
4. After Razorpay's test keys are in: the test order from the [setup guide](ECOMMERCE_EXTERNAL_INTEGRATION_SETUP.md).

## Not tested yet

Real Razorpay, Shiprocket, Delhivery, Google and mail accounts. iPhones (Safari): the tests use Chromium only. Many visitors at once.
