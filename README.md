# Book Studio

A private web app that turns an idea into a sale-ready children's book, with the owner's approval at three gates before anything is published. See `CLAUDE.md` for the full design, rules and stack.

## Projects

| Project | What it is |
| --- | --- |
| `src/BookStudio.Core` | Domain types and rules, such as the allowed book status moves |
| `src/BookStudio.Infrastructure` | Database, AI clients, files and stores (added in later tasks) |
| `src/BookStudio.Web` | Blazor web app: phone layout with a bottom bar, desktop layout with a sidebar |
| `src/BookStudio.Worker` | Background jobs (placeholder for now) |
| `tests/BookStudio.Tests` | xUnit tests |

## Build and run

Needs the .NET 10 SDK.

```bash
dotnet build BookStudio.slnx
dotnet test BookStudio.slnx
dotnet run --project src/BookStudio.Web      # open the URL it prints; /health returns "ok"
dotnet run --project src/BookStudio.Worker   # logs "worker started"
```

Every pull request runs the build and tests on GitHub Actions (`.github/workflows/ci.yml`).

## Deploy

Every merge to `main` deploys to the VPS, reached at `https://<server IP>` (`.github/workflows/deploy.yml`). The one-time VPS setup and how deploys work are in [`docs/DEPLOY.md`](docs/DEPLOY.md).
