# Book Studio

A private web app that turns an idea into a sale-ready children's book, with the owner's approval at three gates before anything is published. See `CLAUDE.md` for the full design, rules and stack.

## Projects

| Project | What it is |
| --- | --- |
| `src/BookStudio.Core` | Domain types, rules (book status moves, spending, store caps) and the AI interfaces |
| `src/BookStudio.Infrastructure` | Database and migrations, AI clients and the spending gateway, prompts, the colouring-book generator, PDF layout, images, publishing, settings, backup, and the job code |
| `src/BookStudio.Web` | Blazor web app: phone layout with a bottom bar, desktop layout with a sidebar |
| `src/BookStudio.Worker` | Runs the background jobs (Hangfire): generating, listings, publishing, backups, summaries |
| `tests/BookStudio.Tests` | xUnit tests with fake AI and a throw-away PostgreSQL database |

## Build and run

Needs the .NET 10 SDK and PostgreSQL.

```bash
export ConnectionStrings__Default="Host=localhost;Database=bookstudio;Username=bookstudio;Password=..."
export TEST_DATABASE="Host=localhost;Username=postgres;Password=..."   # a user who may create databases
dotnet build BookStudio.slnx
dotnet test BookStudio.slnx
dotnet run --project src/BookStudio.Web      # creates the tables; first visit /account/setup with the code in src/BookStudio.Web/App_Data/setup-code.txt
dotnet run --project src/BookStudio.Worker   # runs the background jobs
```

Without AI keys the app uses stand-in AI (placeholder drawings, no cost). See [`docs/AI-AND-STORES.md`](docs/AI-AND-STORES.md).

Every pull request runs the build and tests on GitHub Actions (`.github/workflows/ci.yml`).

## Deploy

Every merge to `main` deploys to the VPS, reached at `https://<server IP>/studio` (`.github/workflows/deploy.yml`). The one-time VPS setup and how deploys work are in [`docs/DEPLOY.md`](docs/DEPLOY.md).

## Plans

New work follows [`docs/IMPLEMENTATION-ROADMAP.md`](docs/IMPLEMENTATION-ROADMAP.md), one approved phase at a time, using Spec Kit (`specs/`, rules in `.specify/memory/constitution.md`).
