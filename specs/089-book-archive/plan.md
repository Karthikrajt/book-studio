# Plan 089

- Reuses `Book`, `BookWorkflow`, `Publisher`, `ConfirmButton` and the filters on the shelf. New: `DeleteBook.razor`.
- Database: two empty columns on `Books`, `ArchivedAt` and `ArchivedBy` (migration `BookArchive`). No status is added, so a book keeps the one it had.
- No hidden filter on all queries: the jobs, Money and the shop must still find the book, so each list asks for `ArchivedAt == null` itself.
