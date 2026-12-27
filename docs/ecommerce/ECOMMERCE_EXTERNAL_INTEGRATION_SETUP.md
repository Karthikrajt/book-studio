# Online shop: connecting other companies

Everything is entered in the admin portal: **Setup → Integration settings**. Keys are encrypted on the server and never shown again; the page
shows only the last four letters. **Connected** appears only after a real test or a real answer. The addresses to copy (webhook, redirect) are
on the same page.

> **Not one of these has been tried with a real account yet.** Do them in test mode first, one at a time.

## Before anything: a web address with a name

Google refuses bare IP addresses, and customers trust a name more. Buy a domain, point its `A` record at the server, then follow
[the deployment guide](ECOMMERCE_DEPLOYMENT_GUIDE.md#using-a-domain). Type it in **Store settings → Web address of the shop**.

## 1. Razorpay (payments): needed to sell

1. Open an account at <https://dashboard.razorpay.com>. For live payments Razorpay checks your business papers (KYC); it can take days.
2. Switch the dashboard to **Test mode**. **Account & Settings → API keys → Generate**. Copy the Key ID (`rzp_test_…`) and the secret; the secret shows once.
3. In the shop: **Razorpay payments → Set it up**, test mode, paste both, and make up a long **webhook secret**.
4. In Razorpay: **Webhooks → Add**. Paste the webhook address from the shop's page and the same secret. Tick `payment.authorized`,
   `payment.captured`, `payment.failed`, `order.paid`, `refund.created`, `refund.processed` and `refund.failed`.
5. Press **Test the connection**, then make a test order with Razorpay's [test cards and UPI](https://razorpay.com/docs/payments/payments/test-card-details/).
   The order must turn to *Confirmed* and **Integration health** must show the message as *Processed*.
6. Refund that order. Then repeat steps 2 to 5 in **live mode** with the live keys and one small real payment.

Razorpay wants to see policies (terms, privacy, delivery, refunds, contact) on the site before it says yes.

## 2. Email: needed for order news and password links

**Gmail** (free; Google limits how many a day):

1. Do the Google steps in part 3 first, with the **Gmail API** switched on and the scope `gmail.send` added.
2. In the shop: **Email → Connect Gmail**, sign in as the sending address and allow it. The shop may only *send*; it can't read the mailbox and never sees the password.
3. While the Google app is "in testing", Google ends this permission after 7 days. Publish the app to keep it. `gmail.send` is a sensitive scope, so Google may want to check the app.

**Or any mail service** with SMTP (Brevo, Zoho, Amazon SES…): **Email → Set it up**, way of sending `smtp`, server, port 587, user name and key.
Set the SPF and DKIM records the service gives you, or emails land in spam.

Then **Test the connection**: it sends a real email to you. Emails written before that wait and go out by themselves; links older than a day don't.

## 3. Google sign-in: optional

1. <https://console.cloud.google.com> → new project → **OAuth consent screen**: external, the shop's name, your email, the domain.
2. **Credentials → Create → OAuth client ID → Web application**. Paste the **redirect address** from the shop's page.
3. Paste the client ID and secret in **Google sign-in**, then **Test the connection**.

Customers can then sign in with Google. A Google account alone **never** opens the admin portal: the person must be invited in **User management** first.

## 4. Parcels: optional, parcels can always be made by hand

**By hand** works today: post the parcel yourself and type the number. Customers get the tracking link.

**Shiprocket**

1. Open an account at <https://app.shiprocket.in>, finish KYC and add a pickup address. Its **name** goes in the shop: **Warehouses → Pickup name at Shiprocket**.
2. **Settings → API → Create an API user** with a *different* email address from your own. Paste that email and password in the shop.
3. **Settings → API → Webhooks**: paste the address from the shop's page and a token you make up; type the same token in the shop.
4. Shiprocket has no test mode: the first parcel is real and costs money. Try one to yourself.

**Delhivery**

1. Delhivery gives API access to business accounts: ask your contact for a **token** (test first), your **client name** and a registered warehouse.
2. Paste token and client name in the shop. Type the warehouse's registered name in **Warehouses → Pickup name at Delhivery**.
3. Ask Delhivery to send tracking news to the webhook address, with your token in the header `x-api-key`. Without it the shop asks for news every hour.

To show couriers' real prices at the checkout, choose the company in **Shipping charges**. If it doesn't answer, the shop's own charge is used.

## Settings from the server instead of the portal

Any value can come from an environment variable, for example `Shop__razorpay__KeyId`. See `deploy/shop.env.example`. What is saved in the portal wins.

## When something is wrong

**Integration health** shows the last good answer, the last error in words, and every message from Razorpay and the couriers with **Try again**.

| It says | Do this |
| --- | --- |
| Not tested | Press **Test the connection** |
| This is a live key / a test key | The key and the mode don't belong together |
| Google doesn't know the callback address | Copy the redirect address again, letter by letter, into Google Cloud |
| Gmail isn't connected yet | Press **Connect Gmail** again; the permission has ended |
| No messages from Razorpay | Check address and secret on Razorpay's webhook page. Payments still arrive: the shop asks every 10 minutes |
