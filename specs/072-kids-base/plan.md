# Plan 072

Design: [C](../../docs/kids-app/C-TECHNICAL-ARCHITECTURE.md) 1 to 3 and 5, [D](../../docs/kids-app/D-DATABASE-DESIGN.md), [E](../../docs/kids-app/E-API-SPECIFICATION.md), [F](../../docs/kids-app/F-UI-UX-SPECIFICATION.md).

| Pull request | What | Files |
| --- | --- | --- |
| 1 | Schema `kids` with `Settings`, `GET /api/mobile/v1/config`, its own pipeline and limits | `Core/Kids`, `Infrastructure/Kids`, `Web/Kids`; small changes in `ShopAccess.cs`, `Program.cs`, `DependencyInjection.cs` |
| 2 | Sessions and Gmail on the server | `Web/Kids/KidsAuth.cs`, `Infrastructure/Kids`; `GoogleSignIn.cs` |
| 3 | App project, look, words, Android build | `mobile/`, `.github/workflows/mobile.yml` |
| 4 | Phone storage, outbox, settings, home and empty, offline and update screens | `mobile/lib` |
| 5 | Grown-ups, sign-in, delete account, privacy text | `mobile/lib`, one web page |

The queue for kids' jobs comes with the first job, in K3, not now.

## Database

New schema `kids`, its own history table. `Settings` in 1, `Accounts` and `Sessions` in 2. Nothing existing changes, so the previous release still runs after it.

## Reused

`ShopUser` accounts, `GoogleSignIn` checks, the error form of `ShopAccess.Problem`, `ShopJson`, the test site `ShopSite`.

## Constitution check

- I: extends the server; the new project `mobile/` is the approved app. II: no gate is touched; no book is served yet. III, IV: no AI.
- V: no account for children, no following, no typed names. VII: no secret in the app; the signing key only in GitHub secrets.
- New packages: only in the app (listed in the pull request that adds them, with licences). None on the server.

## Going back

Revert the pull request. The schema may stay; nothing else reads it.
