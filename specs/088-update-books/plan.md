# Plan 088

- Reused: `BookVersion.CopyAsNext`, both `LayoutAsync`, `PaintCoverAsync`, `ApproveDraftAsync`, `ApproveListingAsync`, `Publisher`'s rescheduling.
- Core: `BookLook` (raise `Current` with every look that finished books should get), `BookStatusRules.CanUpdate`, `Book.OpenForUpdate`, `Book.TakeBackUpdate`, `Book.UpdatingFrom`.
- Infrastructure: `BookUpdater` (plan, start, run, take back), job `UpdateBook`, prompt `book.printable-words`, `Publisher.SettleUpdateAsync` and `MoveMissedSlotsAsync`.
- Web: `BookUpdateCard` on the book's page and at Gate 2; the filter "Older look" under Books.
- Database: `Books.UpdatingFrom` (null) and `BookVersions.LookRevision` (0), both additive.
- Constitution: II (gates again, moves defined in `BookStatusRules`), III (`AiGateway`, price first), old versions never overwritten. An update taken back removes only its own, never approved copy.
- Going back: revert the pull request; the columns can stay. First finish or take back open updates.
