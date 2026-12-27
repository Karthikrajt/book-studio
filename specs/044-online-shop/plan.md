# Implementation Plan: The real online shop

The full plan is the architecture document: [`docs/ecommerce/ECOMMERCE_ARCHITECTURE.md`](../../docs/ecommerce/ECOMMERCE_ARCHITECTURE.md) (what was there,
what is new, files per phase, risks), with the [database](../../docs/ecommerce/ECOMMERCE_DATABASE_DESIGN.md) and the [API](../../docs/ecommerce/ECOMMERCE_API_DOCUMENTATION.md).

**Reused**: the web app, the worker, PostgreSQL, `IFileStore`, data protection, ASP.NET Identity, Hangfire, QuestPDF, StbImageSharp, QRCoder, the
React shop, the deploy, the backups.

**New packages**: `Microsoft.AspNetCore.OpenApi` (describes the API) and `Microsoft.IdentityModel.Protocols.OpenIdConnect` (checks Google's signed
statements); in tests `Microsoft.AspNetCore.Mvc.Testing`. All Microsoft, MIT.

## Constitution check

- **I Improve, never rebuild**: four projects as before. The demo's pretend payment and open owner pages are replaced by real ones, as the owner asked.
- **II Three gates**: untouched. The shop asks `HasPassedAllGates()` again before it sells a book.
- **III Spending**: no AI calls.
- **V Safe and disclosed**: a book's AI statement is shown on its product page.
- **VI Configuration**: tax, charges, texts and limits are settings.
- **VII Secrets**: the rule named only the AI key, Etsy and Gumroad. **It is widened to the shop's connections** (constitution 1.7.0, `CLAUDE.md` rule 6). Merging approves this.
- **Migrations**: one, only new tables in a new schema. The previous release keeps working.
- **Small pull requests**: an exception. The owner asked for all phases at once without stopping.
