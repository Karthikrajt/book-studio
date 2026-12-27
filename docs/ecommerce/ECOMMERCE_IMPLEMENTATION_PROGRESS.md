# Online shop: progress

28 December 2026. All 14 phases are built. **Live**: only after the owner merges the pull request. **Selling**: only after the owner's list below.

| # | Phase | State |
| --- | --- | --- |
| 1 | Looking at what was there | Done |
| 2 | Architecture and database | Done: 50 tables in their own schema |
| 3 | Signing in, roles | Done. Google waits for a domain and a Google client |
| 4 | Books from Book Studio | Done |
| 5 | Catalogue | Done |
| 6 | Stock, warehouses, suppliers | Done |
| 7 | Shopping pages | Done. The landing page's look is unchanged |
| 8 | Checkout and Razorpay | Done with a stand-in. **Real test pending** |
| 9 | Shiprocket and Delhivery | Done from their documents. **Real test pending**. By hand works today |
| 10 | Orders, returns, invoices | Done. Invoice layout to be checked by an accountant |
| 11 | Dashboard and reports | Done |
| 12 | Emails and notices | Done. **Real sending pending** |
| 13 | Security and tests | Done, see [checklist](ECOMMERCE_SECURITY_CHECKLIST.md) |
| 14 | Going live | Ready; the owner decides |

## What the owner has to give

**To open the shop**

1. Razorpay account: test keys first, then live keys and the webhook.
2. An email address to send from: Gmail or a mail service.
3. Legal name, address, phone and email of the business; GSTIN if there is one.
4. From the accountant: HSN code and GST rate for each kind of product, and for delivery.
5. Delivery charge, free delivery from which amount, days for returns.
6. The policy texts: read and approve the drafts.
7. Real products: price, photos, packed weight and size, safe age; the BIS mark for toys.

**Better with**

8. A domain name (a must for Google sign-in).
9. Google client, Shiprocket or Delhivery account.
10. A place outside the server for backups.

## Not built, on purpose or not yet

- Cash on delivery: nobody asked for it, and it needs its own rules for refused parcels.
- SMS and WhatsApp messages: they cost money per message and need registration in India (DLT).
- Recovery codes for a lost authenticator.
- Exchange of a product: today a return and a new order.
- Automatic copy of backups to another place.
- Selling outside India, other currencies.
