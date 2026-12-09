# Contributing

1. Read [docs/SECURITY.md](docs/SECURITY.md) and [docs/standards/CODING_STANDARDS.md](docs/standards/CODING_STANDARDS.md).
2. Set up your machine: [docs/LOCAL_DEVELOPMENT.md](docs/LOCAL_DEVELOPMENT.md).
3. Branch from `main` (`feature/EVT-123-short-name`) and use Conventional Commits.
4. Before pushing:
   ```bash
   dotnet build EventManagement.slnx && dotnet test EventManagement.slnx
   cd src/web && npm run lint && npm run test:ci && npm run build
   ```
5. Open a PR and complete the template checklist. One approval plus green CI, then squash-merge.

Architecture changes (new library, new service, changed auth flow, new persistence pattern) need an
ADR in [docs/adr](docs/adr) (copy an existing one and number it sequentially).
