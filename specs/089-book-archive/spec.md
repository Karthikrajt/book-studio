# Spec 089: Delete a book into the archive

**Asked for by the owner on 2027-01-02**: "I should delete the book.. in acrive soft delete in studio".

## What it does

1. "Delete this book" stands at the end of every book's page, and under "Change it" at Gate 1. It asks first and says what will happen.
2. A deleted book leaves Today, Ideas and the shelf. It stands under Books > Archive with its status, pages, files, costs and sales.
3. "Bring it back" on its page puts it back as it was. Nothing is ever removed for good.

## Rules

- A deleted book doesn't change status (`Book.MoveTo` refuses), its jobs do nothing and `AiGateway` refuses every paid call for it.
  A picture being drawn at that moment is still paid for. Work that was going on waits for "Try the current step again".
- Its waiting publishing slots are free for other books. Back from the archive it gets the first free slots within the weekly limits.
  A release that goes live by itself then waits on hold until the owner presses Release.
- A listing the app itself put on sale (Etsy, Gumroad) must be taken off sale first. What the owner put into a store by hand stays there; the page says so.
- The shop takes the book off sale and the kids' app takes it out on their next round. Bringing it back doesn't put it on sale again by itself.
- A deleted book can't be updated (spec 088). Deleted before its update ran, it gets the free part when it is back; paid parts must be ticked again.
- Money keeps counting its costs and sales.

Cost: no AI calls.

## Vision check

Vision check: ON COURSE
Serves: V2 (the owner checks): the shelf shows only the books the owner wants, and the three gates stay as they are.
