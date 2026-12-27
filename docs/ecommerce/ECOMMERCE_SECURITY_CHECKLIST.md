# Online shop: security checklist

✅ built and tested by a program · 🔷 built, checked by reading the code · ⬜ open. "Tested" means with stand-ins, not with the real companies.

## Signing in

- ✅ Customers, team and Book Studio have separate accounts and cookies; one opens nothing of the others.
- ✅ Passwords: at least 10 characters, stored only as a salted hash. Five wrong tries lock the account for 15 minutes.
- ✅ The answer to a wrong sign-in or a forgotten password never says whether the account exists. (Registering does say so, as in most shops.)
- ✅ Emailed links work once, for one day, and a new password signs every other device out.
- ✅ A blocked person, a removed team member and a taken role count from the next click.
- ✅ Authenticator codes for the team; **Authentication settings** can make them a must. ⬜ *Recommended before real orders: switch that on.*
- ✅ Google: done by the server with a one-time code, PKCE, state and nonce. Signature, issuer, audience and time are checked. What the browser says about who someone is counts for nothing.
- ✅ A Google account never becomes an admin by itself, and is never joined to an account because the email is the same.
- ✅ An old customer account with a new team member's address loses its old password and links first.
- ⬜ Recovery codes for a lost phone. Today another Super Admin removes and invites the person again; the owner can always come in from Book Studio.

## Who may do what

- ✅ The server checks a permission at every admin address. A test asks **every one** of them as a stranger and as a team member without rights.
- ✅ Nobody gives away more than they may do; one Super Admin always stays.
- ✅ A customer sees only their own orders, addresses and wishes. A guest's order needs the secret key from the email.
- ✅ Important changes are in the audit log with who, when and from where.

## Money

- ✅ Prices, discounts, delivery and tax are worked out by the server. The browser sends none.
- ✅ Paid only after the signature fits **and** Razorpay confirms amount, currency and order.
- ✅ Webhooks: signature over the exact bytes, each message once, repeated and out-of-order messages change nothing.
- ✅ Refunds: never more than was paid, never twice, also when Razorpay doesn't answer.
- ✅ The last piece can't be sold twice, also with 8 buyers at the same moment.
- 🔷 Card details are typed only in Razorpay's own window. The shop never sees or stores them.

## Secrets and personal data

- ✅ Keys are encrypted, shown only as their last four letters, and never sent to the browser (a test reads every admin list for them).
- 🔷 Keys, passwords, tokens and customers' details are not logged; the calls to other companies have no request log.
- 🔷 No secret in the repository, which is public. `deploy/shop.env.example` has placeholders only.
- 🔷 Gmail: permission to send only, no password, no access to the mailbox.
- ✅ Private links are wiped from the saved email after sending. Messages and emails lose their content after 90 days.
- 🔷 Customers can delete their account. Orders stay, because tax law asks for them.
- ⬜ The privacy policy is a draft until the owner approves it. India's DPDP Act: ask a lawyer when the shop grows.
- ⬜ Backups on the server are not encrypted and not copied elsewhere by themselves.

## The website

- ✅ Another website can't make a visitor's browser change anything (own header on every change, `SameSite` cookies).
- ✅ Strict content policy: only the shop's own scripts and Razorpay's window. No framing by other sites.
- ✅ Names and texts are made safe in pages, emails, search results and Excel files (no formulas).
- ✅ Pictures are read and drawn again before they are kept; PDFs are checked; both have size limits.
- ✅ Sign-in, checkout and enquiries: 12 tries a minute from one address.
- 🔷 Errors shown to people hold no inner details, only a number for the log.
- 🔷 HTTPS only, sent on by Nginx.
- ⬜ The shop and Book Studio share one address. Book Studio keeps its own cookies and its own second factor, but a **separate domain** is the clean way.
- ⬜ No outside expert has tried to break in.

## Before opening: the owner

1. Switch on **Authentication settings → everyone needs a code**, and your own authenticator.
2. Give each team member their own account with the smallest role that fits.
3. Use live keys only after the test order worked.
4. Copy the backups off the server.
