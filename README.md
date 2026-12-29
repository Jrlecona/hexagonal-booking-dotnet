# HexagonalBooking

A learning-focused meeting room booking API and portfolio reference implementation of Hexagonal Architecture, Domain-Driven Design fundamentals, Dependency Inversion, SOLID, and explicit CQRS-style use cases.

## Current status

Phases 1–5 provide the domain model, explicit application use cases, transactional SQLite persistence, and six Minimal API endpoints for rooms, bookings, cancellation, history, and availability. The HTTP adapter validates explicit timestamp offsets, returns typed ProblemDetails errors, and documents its contracts in development OpenAPI/Swagger. Phase 6 hardening remains pending; authentication and deployment are outside the current scope.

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
| Persistence | EF Core 10 and SQLite | Implemented; isolated relational tests |
| Tests | xUnit and Microsoft.AspNetCore.Mvc.Testing | Configured |
| Automation | GitHub Actions | Future phase |

## Architecture

The application core consists of Domain and Application. HTTP is an inbound adapter; Infrastructure provides SQLite outbound adapters. API is the composition root and registers the six handlers, TimeProvider, scoped repositories, and scoped DbContext with built-in DI.

Direct project references point inward: Application → Domain; Infrastructure → Application and Domain; API → Application and Infrastructure. Domain has no project or framework package references. Application now owns the six implemented use-case handlers and the room/booking repository interfaces they require. Infrastructure implements those ports with separate EF persistence models. HTTP endpoint modules call the handlers directly and never access DbContext or persistence entities.

## Solution structure

```text
HexagonalBooking.slnx
Directory.Build.props
.editorconfig
.gitignore
global.json
dotnet-tools.json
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
  api-usage.md
  domain-model.md
  persistence.md
  roadmap.md
  decisions/
    ADR-001-hexagonal-architecture.md
    ADR-002-technology-stack.md
    ADR-003-explicit-cqrs.md
    ADR-004-domain-model.md
    ADR-005-application-use-cases.md
    ADR-006-persistence-models.md
    ADR-007-sqlite-timestamps.md
    ADR-008-atomic-booking-writes.md
    ADR-009-http-adapter.md
```

## Prerequisites

- .NET SDK 10.0.404 or a newer patch in its 10.0.4xx feature band, as defined by `global.json`.
- NuGet connectivity for the initial restore.
- A trusted ASP.NET Core development certificate for the HTTPS profile.
- An editor with .NET 10 support; no database server is required; SQLite uses a local file.

## Build and run locally

Run from the repository root:

```sh
dotnet restore HexagonalBooking.slnx
dotnet build HexagonalBooking.slnx --no-restore
dotnet tool restore
export ConnectionStrings__Booking="Data Source=$PWD/booking.db"
dotnet ef database update --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure --connection "$ConnectionStrings__Booking"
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

OpenAPI and Swagger UI are unavailable outside Development. Health remains process liveness only and does not require a migrated database. OpenAPI documents all six business operations, success/error schemas, and required timestamp parameters.

## Local persistence and migrations

Restore the repository-local EF tool and apply the migration from the repository root:

```sh
dotnet tool restore
dotnet ef database update --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure
dotnet ef migrations has-pending-model-changes --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure
```

The API reads standard .NET configuration at `ConnectionStrings:Booking`, including the `ConnectionStrings__Booking` environment variable. Its default `Data Source=booking.db` is relative to the process working directory, which can differ between dotnet run and migration tooling. The design-time factory independently reads `BOOKING_CONNECTION_STRING` or defaults to that relative file. Prefer the absolute connection string and explicit `--connection` shown above so both processes target the same database. Database files are ignored by Git. Do not replace migrations with EnsureCreated.

`AddBookingInfrastructure(connectionString)` registers scoped adapters and BookingDbContext, enables foreign keys, and configures finite two-second provider waits per operation. The API now invokes registration at startup, but never applies migrations automatically. Only isolated integration-test setup applies migrations automatically. See the [persistence guide](docs/persistence.md) for schema, mapping, atomic-write guarantees, and limitations.

## HTTP endpoints

| Method | Route | Success |
| --- | --- | --- |
| POST | /api/rooms | 201 with identifier |
| GET | /api/rooms | 200 with rooms |
| POST | /api/bookings | 201 with identifier |
| POST | /api/bookings/{id}/cancel | 204, including repeated cancellation |
| GET | /api/rooms/{id}/bookings | 200 with optionally filtered history |
| GET | /api/rooms/{id}/availability | 200 with isAvailable, including false |

Creation responses do not invent resource Location URLs. See the [API guide](docs/api-usage.md) for reproducible examples, timestamp rules, filtering semantics, and error codes.

## Tests and formatting

```sh
dotnet test HexagonalBooking.slnx --no-build
dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore
```

Integration tests host the actual API through `WebApplicationFactory`, verifying health in Development and Production, development documentation, production documentation exclusion, HTTPS redirection, and ProblemDetails for unknown routes. TestServer uses in-process requests and requires no trusted certificate or database.

Booking.UnitTests covers room validation and activation, booking creation and cancellation, TimeRange equality and UTC normalization, inclusive duration limits, and half-open overlap boundaries. Application tests additionally cover all six use cases, expected failures, targeted overlap checks, DTO snapshots, repository interactions, cancellation propagation, and unexpected adapter failures. They use narrow test-only repository doubles and a deterministic TimeProvider without new packages. Core tests use no system clock, host, or database. HTTP integration tests host the real API over migrated temporary SQLite files with deterministic time and real scoped adapters. They exercise all six operations, validation, safe errors, contention, OpenAPI, and overlapping/adjacent concurrent requests with persisted-state verification. Persistence integration tests run real migrations against temporary file-backed SQLite databases and verify constraints, UTC tick round trips, SQL predicates, cancellation/rollback, and races using independent connections and contexts. See the [domain model](docs/domain-model.md) for business rules and the [roadmap](docs/roadmap.md) for completed validation and remaining work.

## Further reading

Read the [architecture guide](docs/architecture.md), [domain model](docs/domain-model.md), [application use cases](docs/application-use-cases.md), [API usage](docs/api-usage.md), [persistence guide](docs/persistence.md), [roadmap](docs/roadmap.md), and [architecture decisions](docs/decisions/ADR-001-hexagonal-architecture.md). [AGENTS.md](AGENTS.md) defines the development rules and Definition of Done.
