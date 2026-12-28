# Agent development instructions

## Project and required reading

HexagonalBooking is a learning-focused meeting room booking API and portfolio example of Hexagonal Architecture and DDD fundamentals. Stack: .NET 10 LTS, C#, Minimal APIs, built-in DI, OpenAPI/Swagger UI, xUnit; EF Core 10 and SQLite are planned for persistence.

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

Add behavior-focused tests with each feature or fix. Domain and application tests must run without infrastructure; use narrow port test doubles. Use `WebApplicationFactory` for HTTP integration tests and isolated SQLite databases for future persistence tests. Do not use placeholder passing tests or EF's in-memory provider to assert relational behavior. The unit-test project remains empty until testable core behavior exists.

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

Never commit secrets, credentials, production connection strings, local databases, or generated artifacts. Use environment variables or local .NET user secrets for sensitive configuration. Keep OpenAPI and Swagger UI restricted to Development. Preserve HTTPS redirection and ProblemDetails without exposing sensitive exception details. Design authentication/authorization and proxy trust explicitly when requested; do not silently introduce them. No automatic commits, pushes, deployment, or external messages.

## Definition of Done and implementation report

A change is complete when requested behavior is implemented within scope, architecture rules hold, relevant tests pass, formatting is consistent, documentation and roadmap reflect actual results, and no unrelated changes or secrets are present. Report the change summary, files affected, architectural decisions, build/test/runtime results, assumptions or unresolved issues, and recommended next steps. Leave changes ready for review; do not commit or push unless explicitly requested.
