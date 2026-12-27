# Online shop: architecture

Written before and while building, December 2026. It answers the twelve questions of the owner's brief (A to L).

## A. What was there

One repository, one server, one PostgreSQL database, two programs: the **web app** (`BookStudio.Web`, .NET 10, Blazor) and the **worker**
(`BookStudio.Worker`, Hangfire). Core holds the rules, Infrastructure the database, files, PDF, AI and store clients. Nginx sends everything to
the web app, which shows the shop's plain files at the main address and Book Studio under `/studio` (`SiteAddress.cs`). GitHub Actions builds,
tests and deploys each merge to `main`.

## B. Book Studio

A book moves from idea to live through three approvals (`BookStatusRules`). Its files and cover are kept per version and never overwritten. The
shop reuses the finished PDF, the cover, the previews, the approved description and the AI statement. It writes nothing in Book Studio.

## C. The gift shop

A React page (`ecommerce/web`) with the approved landing page, product pages, cart, gift pack builder and policy drafts. Everything ran in the
visitor's browser: samples, a pretend payment and an "owner" page without a password. **Kept**: the landing page, look, texts and rules. **Taken
out**: the pretend payment and the open owner pages.

## D. Signing in

Book Studio has its own accounts (at most two, with an authenticator code). Customers must never share them, so the shop has separate accounts,
separate cookies and separate roles. The only bridge is one-way: Book Studio's admin can open the shop's admin portal from Settings.

## E. Database

Book Studio's tables had nothing for products, stock, orders or payments. See [the database design](ECOMMERCE_DATABASE_DESIGN.md).

## F. What was missing

Everything that needs a server: real products and prices, accounts, stock, orders, payments, parcels, tax, emails, an admin portal, tests for all of it.

## G. How it is built now

```mermaid
flowchart LR
  B[Customer's browser<br/>React shop] -->|/api/v1| W
  A[Team's browser<br/>/admin] -->|/api/v1/admin| W
  O[Owner<br/>/studio] -->|/studio/shop-admin| W
  W[Web app<br/>BookStudio.Web] --> D[(PostgreSQL<br/>schema shop)]
  W -->|reads only| S[(Book Studio's tables)]
  K[Worker<br/>queue shop] --> D
  K -->|reads only| S
  W <--> R[Razorpay]
  W --> C[Shiprocket, Delhivery]
  K --> C
  K --> M[Gmail or SMTP]
  W --> G[Google sign-in]
  R -->|webhook| W
  C -->|webhook| W
```

| Part | Where | What is in it |
| --- | --- | --- |
| Rules | `src/BookStudio.Core/Shop` | Order and parcel steps, prices, coupons, tax, permissions. No outside dependencies |
| Work | `src/BookStudio.Infrastructure/Shop` | Checkout, stock, payments, parcels, invoices, emails, reports, connections, jobs |
| API and sign-in | `src/BookStudio.Web/Shop` | `/api/v1`, cookies, Google, product addresses for search engines |
| Shop pages | `ecommerce/web/src` | The customers' pages |
| Admin portal | `ecommerce/web/src/admin` | A second page of the same build, at `/admin`. Customers never load it |

**Why inside Book Studio's programs** and not a separate service: the server has 2 processors and 4 GB. A third program, a second database and
a second deploy would cost memory and work without giving one person anything. The shop's code is in its own folders and its own schema, so it can
be moved out later.

**Two new packages**, both Microsoft's (MIT): one checks Google's signed statements, one describes the API. Tests use Microsoft's web test host.

### Choices worth knowing

- **Paid only when Razorpay says so to our server.** The browser's word is checked by signature, then by asking Razorpay. Webhooks and a job every
  10 minutes end in the same method, which does its work once.
- **Stock is kept at checkout, not in the cart**, for 30 minutes (can be changed). Late money for a run-out order is used if the things are still
  there, and sent back if not.
- **Emails are written to the database** with the order and sent by the worker, so a broken mail service never stops an order.
- **Unknown facts stay off the page.** Until a product is on sale the samples show, marked as samples, and nobody can order.
- **The shop has its own queue and thread**, so a book that takes hours to draw never delays an order's email.

## H. Proposed database, and I. API

Built as proposed: [database](ECOMMERCE_DATABASE_DESIGN.md), [API](ECOMMERCE_API_DOCUMENTATION.md).

## J. Other companies

| For | Company | Behind | State |
| --- | --- | --- | --- |
| Payments | Razorpay | `IPaymentGateway` | Built, tested with a stand-in. **Not yet tried with a real account** |
| Parcels | Shiprocket, Delhivery, or by hand | `IShippingProvider` | Built from their documents, tested with stand-ins. **Not yet tried with real accounts** |
| Sign-in | Google (OpenID Connect, code flow with PKCE) | `GoogleSignIn` | Built, tested with a stand-in. Needs a domain name |
| Email | Gmail (permission to send only) or any SMTP service | `MailSender` | Built. **Not yet tried with a real mailbox** |

How to connect them: [external setup](ECOMMERCE_EXTERNAL_INTEGRATION_SETUP.md).

## K. Phases and files

| Phase | Main files |
| --- | --- |
| 1 Analysis, 2 architecture and database | this folder; `Core/Shop/*`, `ShopDbContext.cs`, `Shop/Migrations` |
| 3 Signing in | `ShopAccess.cs`, `ShopAccounts.cs`, `GoogleSignIn.cs`, `StudioDoor.cs`, `pages/Account.jsx`, `admin/People.jsx` |
| 4 Books from Book Studio | `BookSync.cs`, `admin/Goods.jsx` |
| 5 Catalogue | `CatalogService.cs`, `ShopImages.cs`, `AdminGoodsApi.cs`, `admin/Goods.jsx`, `pages/Catalogue.jsx` |
| 6 Stock | `StockService.cs`, `Purchasing.cs`, `admin/Stock.jsx` |
| 7 Shopping, 8 checkout and payment | `CheckoutService.cs`, `PaymentService.cs`, `RazorpayGateway.cs`, `pages/Orders.jsx` |
| 9 Parcels | `ShippingService.cs`, `Shiprocket.cs`, `Delhivery.cs`, `admin/Sales.jsx` |
| 10 Orders | `OrderService.cs`, `InvoiceService.cs`, `admin/Sales.jsx` |
| 11 Dashboard | `ShopReports.cs`, `admin/Dashboard.jsx` |
| 12 Emails | `Mailer.cs`, `admin/Setup.jsx` |
| 13 Security and tests | `tests/BookStudio.Tests/Shop`, `ecommerce/web/full`, `ecommerce/web/tests` |
| 14 Going live | `deploy.yml`, `shop.yml`, `deploy/shop.env.example`, [deployment](ECOMMERCE_DEPLOYMENT_GUIDE.md) |

State of each: [progress](ECOMMERCE_IMPLEMENTATION_PROGRESS.md).

## L. Risks

| Risk | What is done, and what is left |
| --- | --- |
| Shop and studio share one address | Separate cookies, a strict content policy on the shop's pages. **A domain for the shop is still the right step** before many customers come |
| One small server | Its own queue, limits per address, light pages. Watch memory after opening |
| Couriers' real answers differ from their documents | Clear errors, a parcel can always be made by hand. Try one real parcel first |
| Wrong tax | No rate is built in. The owner's accountant gives each one |
| Money and stock disagree | Locks, database checks, a job that compares with Razorpay, tests with 8 buyers for the last piece |
| Toys for children under 14 need the BIS mark in India | Can't be checked by the app. The owner makes sure before putting a toy on sale |
