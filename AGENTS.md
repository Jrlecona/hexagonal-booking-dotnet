# Agent development instructions

## Project and required reading

HexagonalBooking is a learning-focused meeting room booking API and portfolio example of Hexagonal Architecture and DDD fundamentals. Stack: .NET 10 LTS, C#, Minimal APIs, built-in DI, OpenAPI/Swagger UI, xUnit; EF Core 10 and SQLite provide persistence.

Before any repository-changing task:

1. Read this file and `README.md`.
2. Read `docs/architecture.md` and `docs/roadmap.md`.
3. Read relevant ADRs in `docs/decisions/` and any more specific directory instructions.
4. Inspect existing implementation, tests, SDK, and Git status before editing.

Preserve unrelated files and user changes. Work only within the requested phase and scope.

## Architecture rules

- Domain: no other project references; no ASP.NET Core, EF Core, DI container, database, or infrastructure packages.
- Application references Domain only; owns explicit use cases and required outbound ports.
- Infrastructure references Application and Domain; implements outbound adapters.
- API references Application and Infrastructure; owns HTTP mapping and DI composition.
- UnitTests references Domain and Application. IntegrationTests references API and additional adapters only when needed.
- No circular dependencies, business logic in HTTP handlers, or direct persistence access from endpoints.
- Enforce invariants inside encapsulated domain types when introduced.
- Separate commands and queries without MediatR. Avoid generic repositories, speculative abstractions, and service locators.

## Code conventions

Use English for code, documentation, comments, and names. Follow `.editorconfig` and shared `Directory.Build.props`. Keep nullable reference types and implicit usings enabled. Use PascalCase for types/public members, camelCase for parameters/locals, `_camelCase` for private fields, and `I` prefixes for interfaces. Prefer file-scoped namespaces, descriptive names, small explicit implementations, constructor injection, and asynchronous I/O with cancellation tokens. Apply SOLID, KISS, DRY, and YAGNI.

## Tests and validation

Add behavior-focused tests with each feature or fix. Domain and application tests must run without infrastructure; use narrow port test doubles. Use `WebApplicationFactory` for HTTP integration tests and isolated SQLite databases for persistence tests. Do not use placeholder passing tests or EF's in-memory provider to assert relational behavior. Preserve core unit tests, dependency-rule tests, and real-adapter integration coverage.

Run from the repository root:

```sh
dotnet restore HexagonalBooking.slnx
dotnet build HexagonalBooking.slnx --no-restore
dotnet test HexagonalBooking.slnx --no-build
dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore
```

Verify affected runtime behavior and inspect project references for boundary changes. Never mark an unrun or failed check as successful. Explain environmental blockers and remaining verification.

## Documentation and dependencies

Update README, architecture, and roadmap when behavior or setup changes. Check roadmap tasks only after implementation and validation. Add or supersede an ADR when changing architectural decisions. Pin stable package versions, retain only necessary dependencies, keep Microsoft packages on compatible framework lines, and validate updates. Do not introduce EF Core packages until the persistence phase needs them. Keep shared build settings centralized; update `global.json` deliberately.

## Security and configuration

Never commit secrets, credentials, production connection strings, local databases, or generated artifacts. Use environment variables or local .NET user secrets for sensitive configuration. Keep OpenAPI and Swagger UI restricted to Development. Preserve HTTPS redirection and ProblemDetails without exposing sensitive exception details. Design authentication/authorization and proxy trust explicitly when requested; do not silently introduce them. Do not deploy or send external messages without explicit user authorization. Git actions follow the authorization rules below.

## Git workflow

- Follow GitHub Flow using `main` as the stable default branch.
- Keep `main` compilable, tested, and free of unfinished functionality.
- Use short-lived feature branches for roadmap phases and independent tasks.
- Start new branches from the latest version of `main`.
- Use pull requests to integrate completed and validated changes into `main`.
- Prefer squash merging to maintain a clean and meaningful commit history.
- Delete completed feature branches after their pull requests have been merged.
- Do not introduce a separate `develop` branch or GitFlow strategy.

These workflow steps remain subject to the explicit authorization requirements in Commit and pull request conventions.

## Branch naming conventions

Use lowercase, descriptive, kebab-case branch names with the following prefixes:

- `feature/`: New functionality or roadmap phases.
- `fix/`: Bug fixes.
- `refactor/`: Internal improvements without behavior changes.
- `docs/`: Documentation changes.
- `test/`: Testing improvements.
- `chore/`: Maintenance, tooling, or configuration changes.

Roadmap phase branches:

- `feature/phase-1-foundation`
- `feature/phase-2-domain-modeling`
- `feature/phase-3-application`
- `feature/phase-4-persistence`
- `feature/phase-5-api`
- `feature/phase-6-hardening`

Phase 1 establishes the initial `main` baseline.

## Git pre-task verification

Before starting any repository-changing task:

1. Inspect the current branch using `git branch --show-current`.
2. Inspect the working tree using `git status --short`.
3. Verify that the current branch matches the requested task or roadmap phase.
4. Identify unrelated uncommitted changes and preserve them.
5. If the current branch is `main` or does not match the requested task, stop before editing and recommend the appropriate branch.
6. If a new branch is required, provide the necessary Git commands or request explicit authorization to create it.

Never silently switch branches, discard changes, or overwrite existing work.

## Commit and pull request conventions

Follow Conventional Commits when suggesting commit messages:

- `feat:`
- `fix:`
- `refactor:`
- `docs:`
- `test:`
- `chore:`

Keep commits focused and descriptive.

When completing a task, include:

- Current branch.
- Suggested commit message.
- Suggested pull request title.
- Summary of changes, files affected, and architectural decisions.
- Validation results, including build, test, and runtime checks where relevant.
- Assumptions, known limitations, or unresolved issues.
- Recommended next steps.

Do not automatically create or switch branches, commit, push, create pull requests, merge, delete branches, rebase, or rewrite Git history without explicit user authorization.

## Definition of Done and implementation report

A change is complete when requested behavior is implemented within scope, architecture rules hold, relevant tests pass, formatting is consistent, documentation and roadmap reflect actual results, and no unrelated changes or secrets are present. Follow the reporting and authorization requirements in Commit and pull request conventions. Leave changes ready for review.
