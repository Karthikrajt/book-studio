# Online shop: guide for the owner and the team

The admin portal is at **your address + `/admin`**. On a phone, the bar at the bottom has **Home, Orders,
Products, Customers and Setup**; the buttons at the top of a page lead to its neighbours. On a computer the same menu stands at the left. **Setup** opens one
page with all settings in four groups: Your shop, Connections and email, Team and sign-in, and This device. Everyone
sees only the pages their role allows.

## Getting in

- **The owner, the first time:** Book Studio → **Settings → Online shop → Open the shop's admin**. No new password.
- **After that:** `/admin` with your email and password, after you set one behind the person icon. Switch on the **authenticator** there too.
- **The team:** **Team → Invite someone**. They get an email with a link to choose a password. Email must be connected first.

- **As an app on your phone or computer:** **Setup → Install as an app**. It gets a blue icon and opens in its own window. It still needs the
  internet. Signed out, the owner can press **Owner: come in through Book Studio** instead of typing a password.

- **Notifications on your phone:** press the bell, then **Turn on for this device**. New orders, payments, returns and low stock then reach you
  while the app is closed. Signing out turns it off. Lost a phone? Use **Turn off everywhere**.

| Role | May |
| --- | --- |
| Super Admin | Everything |
| Admin | Everything except the team and the connections to other companies |
| Inventory Manager | Products, stock, warehouses, suppliers, purchase orders |
| Order Manager | Orders, payments, refunds, parcels |
| Content Manager | Books, products, texts, reviews, coupons |
| Customer Support | See orders and customers, answer enquiries, reviews |

You can make your own roles in **Roles**. Nobody can give away more than they may do, and one Super Admin always stays.

## Opening the shop

**Home** lists what is still missing; tap a step to do it. In this order:

1. **Store details**: legal name, address, email, phone, web address. GSTIN only if you are registered; without it no tax is shown or taken.
2. **GST and taxes**: ask your accountant for the HSN code and rate of each kind of thing.
3. **Policies and home page**: read each draft, correct it and save it. Saving means *you* approve the text.
4. **Delivery and returns**: your charge for one order, free delivery from which amount, days to ask for a return, PIN codes you don't serve.
5. **Connections**: Razorpay and email ([how](ECOMMERCE_EXTERNAL_INTEGRATION_SETUP.md)).
6. **Products**: put the first ones on sale. From that moment the samples are gone.
7. Make one test order yourself. Then **Store details → Open the shop**.

## Dropdowns and places

- **Every dropdown can be searched:** tap it, type a few letters, choose.
- **Setup → States, cities and places** is the list behind every address in the admin. It starts with about 3,400 towns. Tap a state to add, change
  or delete a town, or to give a town its **areas with PIN codes**; choosing an area then fills in the PIN code. A town that isn't in the list can
  still be typed.
- **Stop delivery** beside a state: customers there can't order parcels, only PDFs. The states themselves are the government's GST list.

## WhatsApp button

Type your number in **Setup → Store details → WhatsApp number for customers** and save. Every page of the shop then has a WhatsApp button that opens
a chat with you, with a first message about the product or order the customer is looking at. Empty the field to remove the button.

## Selling a book from Book Studio

A book shows in **Books from Book Studio** within 15 minutes after you approved it at Gate 3 (**Look for new books** does it at once).

1. **Approve** makes a draft product with the PDF, cover, previews, description and the AI statement. **Reject** keeps it out.
2. Type the price. Add another kind, such as "Paperback A4", if you also sell it printed.
3. **Put on sale**.

A new version in Book Studio doesn't change the shop by itself: you get a notice and approve again. If a book is turned down or put away in Book
Studio, the shop takes it off sale. Earlier buyers keep their file and their order.

## Selling anything else

**Products → New product.** One product can have several kinds, each with its own price, SKU, packed weight and size. **Smart pricing** works out a
price from what a piece costs you and what other shops ask; nothing changes until you press the button. A **set** is made of other products and
takes their stock. **Copy** starts a new product from an old one.

Only write what is true: safe ages, materials and the BIS mark of toys are your responsibility.

## Stock

- **Stock → Change**: add new pieces you made, count, correct, mark damaged, move between warehouses. Every change stays in **Stock history**.
- **Free to sell** = in the warehouse, less what is kept for orders.
- **Suppliers and purchase orders** are hidden, because everything counts as your own. If you buy from others, tick **Store details → We also buy
  from suppliers**. Then **Purchase orders** let you order from a supplier, book in what arrived (also in parts), note what you paid.
- Each morning you hear what is low.

## An order from start to end

An order's page says where the order is and shows the next step as a blue button. Anything unusual, such as a parcel that couldn't be delivered, is
behind **Something else happened**.

1. **Waiting for payment**: things are kept for 30 minutes, then given back by themselves.
2. **Confirmed**: Razorpay has the money. The customer gets an email and the invoice. A PDF order is finished here.
3. Open the order → **New parcel**. By hand: choose the courier's name, post it, type the number. With Shiprocket or Delhivery: see prices, get the label, order the pickup.
4. **Packed**, then **Shipped** when the parcel leaves. With a connected courier the rest follows by itself; by hand, press **It was sent**,
   and later **It was delivered**.
5. **Delivered**. The customer can write a review and ask for a return.

**Cancel** gives back the stock and all the money. **Send money back** gives back a part or all. Refunds go the way the customer paid, and the shop
never gives back more than it got.

**Returns**: **Agree** or **Say no** with a reason. When it is back, **The goods are back**: say how many are good (they go on the shelf) and how many
are damaged. Then send the money back.

**Customers**: press a name to see that person's page. **Close the account** is there.

## Gift packs and questions

Everything customers send is in **Enquiries**. Answer by email, or press **Make an offer**: your lines, your prices, the delivery and how long it is
valid. The customer gets a link to pay, and it becomes a normal order.

**The help page** shows one tile for each group of questions, a search, and the ways to reach you. Change the questions in **Setup → Policies and home
page → Questions and answers**. **Use our 33 questions** puts the ready list in the place of yours; nothing changes in the shop until you press Save.

**Extra charges of a gift pack** (theme, name, photo, pouch, gift wrap, surprise) are in **Setup → Delivery and returns**.

## Coupons and promotions

**Coupons** are codes customers type. **Promotions** work by themselves. Both can be a percentage, an amount or free delivery, for everything or for
some categories, with a start, an end, a smallest order and a limit. One order gets one discount: the best one.

## New Year

**Setup → New Year.** The countdown and, from midnight in India, the celebration on the shop's first screen. It begins and ends by itself.

- **Keep the shop closed**: visitors see only the countdown and, from midnight, the New Year wish, whatever address they open. You see the whole shop as long as you are signed in here. **On the day you launch, take this tick out and save.** Nothing else opens the shop, no date and no other switch.
- **Show the New Year in the shop** switches all of it off at once. **Preview mode** hides it from visitors while you try things out.
- Dates, time zone, words, who celebrates, fireworks, confetti, movement, and whether phones or computers show it.
- The preview beside the form is the real shop with what you just chose, before you save. "Last ten seconds" plays the change at midnight.
- Selling goes on as always, and this portal never shows any of it.

## Papers and numbers

Invoices are numbered without gaps for each Indian tax year, and a refund makes a credit note. They can't be changed. **Reports** has sales by day
and product, fast and slow sellers, stock and its value, GST, refunds, coupons and purchases, each with **Download for Excel (CSV)**.

> The invoice layout and the tax sums follow the usual GST rules, but no accountant has checked them yet. Show yours one invoice before you open.

## When something is wrong

| | |
| --- | --- |
| A customer paid but the order still waits | It repairs itself within 10 minutes. Or **Payments → Compare with Razorpay now** |
| Emails don't go out | **Emails sent** shows why. They wait until email works |
| Something in red | **Health check** says which part, in words |
| Someone left the team | **Team → Remove**. They are out at once |
| You want to stop selling now | **Store details → Close the shop**. Orders already made go on |
