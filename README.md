# HexagonalBooking

A learning-focused meeting room booking API and portfolio reference implementation of Hexagonal Architecture, Domain-Driven Design fundamentals, Dependency Inversion, SOLID, and explicit CQRS-style use cases.

## Current status

Phases 1–2 provide the validated API foundation and encapsulated domain model. Phase 3 adds explicit room and booking commands/queries, application-owned repository ports, DTOs, typed business results, deterministic TimeProvider orchestration, and application tests. Only `/health` is exposed by the API. Production repository adapters, transactional persistence, and business HTTP endpoints belong to later phases; this is not yet a usable booking service.

## Learning objectives

- Keep business rules independent of HTTP, databases, and framework concerns.
- Model business invariants with encapsulated domain objects.
- Express commands and queries as explicit application use cases.
- Connect inbound and outbound adapters through ports owned by the core.
- Verify business behavior with unit tests and adapter behavior with integration tests.
- Apply SOLID, KISS, DRY, and YAGNI without speculative abstractions.

## Technology stack

| Concern | Choice | Status |
| --- | --- | --- |
| Runtime and language | .NET 10 LTS and C# | Configured |
| HTTP host | ASP.NET Core Minimal APIs and built-in DI | Configured |
| API documentation | Built-in OpenAPI and Swashbuckle Swagger UI | Development only |
| Persistence | EF Core 10 and SQLite | Planned for Phase 4 |
| Tests | xUnit and Microsoft.AspNetCore.Mvc.Testing | Configured |
| Automation | GitHub Actions | Future phase |

## Architecture

The application core consists of Domain and Application. HTTP is an inbound adapter; Infrastructure will provide outbound adapters. API is the composition root and will register application services and infrastructure implementations with built-in DI as they are introduced.

Direct project references point inward: Application → Domain; Infrastructure → Application and Domain; API → Application and Infrastructure. Domain has no project or framework package references. Application now owns the six implemented use-case handlers and the room/booking repository interfaces they require. Infrastructure remains empty until the persistence phase; handlers are not yet wired into the HTTP host.

## Solution structure

```text
HexagonalBooking.slnx
Directory.Build.props
.editorconfig
.gitignore
global.json
AGENTS.md
README.md
src/
  Booking.Api/
  Booking.Application/
  Booking.Domain/
  Booking.Infrastructure/
tests/
  Booking.UnitTests/
  Booking.IntegrationTests/
docs/
  architecture.md
  application-use-cases.md
  domain-model.md
  roadmap.md
  decisions/
    ADR-001-hexagonal-architecture.md
    ADR-002-technology-stack.md
    ADR-003-explicit-cqrs.md
    ADR-004-domain-model.md
    ADR-005-application-use-cases.md
```

## Prerequisites

- .NET SDK 10.0.404 or a newer patch in its 10.0.4xx feature band, as defined by `global.json`.
- NuGet connectivity for the initial restore.
- A trusted ASP.NET Core development certificate for the HTTPS profile.
- An editor with .NET 10 support; no database server is required through Phase 3.

## Build and run locally

Run from the repository root:

```sh
dotnet restore HexagonalBooking.slnx
dotnet build HexagonalBooking.slnx --no-restore
dotnet dev-certs https --trust
dotnet run --project src/Booking.Api --launch-profile https
```

The HTTPS profile listens on `https://localhost:7080` and `http://localhost:5080`. HTTP requests redirect to HTTPS. Both launch profiles set the environment to Development.

- Health: `https://localhost:7080/health` returns HTTP 200 and plain text `Healthy`.
- OpenAPI document: `https://localhost:7080/openapi/v1.json`.
- Swagger UI: `https://localhost:7080/swagger`.

```sh
curl https://localhost:7080/health
curl https://localhost:7080/openapi/v1.json
```

For an HTTP-only local smoke check, use `dotnet run --project src/Booking.Api --launch-profile http` and `http://localhost:5080/health`. With no HTTPS port configured, the middleware logs a warning and cannot redirect. Use the HTTPS profile for normal development. Environment variables that configure an HTTPS port can change this behavior.

OpenAPI and Swagger UI are unavailable outside Development. Health is process liveness only: no database or downstream dependency checks are registered. The OpenAPI document has no business operations yet; the framework health endpoint is not an application API contract.

## Tests and formatting

```sh
dotnet test HexagonalBooking.slnx --no-build
dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore
```

Integration tests host the actual API through `WebApplicationFactory`, verifying health in Development and Production, development documentation, production documentation exclusion, HTTPS redirection, and ProblemDetails for unknown routes. TestServer uses in-process requests and requires no trusted certificate or database.

Booking.UnitTests covers room validation and activation, booking creation and cancellation, TimeRange equality and UTC normalization, inclusive duration limits, and half-open overlap boundaries. Application tests additionally cover all six use cases, expected failures, targeted overlap checks, DTO snapshots, repository interactions, cancellation propagation, and unexpected adapter failures. They use narrow test-only repository doubles and a deterministic TimeProvider without new packages. Core tests use no system clock, host, or database. See the [domain model](docs/domain-model.md) for business rules and the [roadmap](docs/roadmap.md) for completed validation and remaining work.

## Further reading

Read the [architecture guide](docs/architecture.md), [domain model](docs/domain-model.md), [application use cases](docs/application-use-cases.md), [roadmap](docs/roadmap.md), and [architecture decisions](docs/decisions/ADR-001-hexagonal-architecture.md). [AGENTS.md](AGENTS.md) defines the development rules and Definition of Done.
