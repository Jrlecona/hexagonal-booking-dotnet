# HexagonalBooking

A meeting room booking API that demonstrates Hexagonal Architecture, DDD fundamentals, and explicit CQRS-style use cases in .NET 10. It addresses a small business problem with a real integrity requirement: two clients must not reserve the same room for overlapping times.

The six-phase MVP is implemented. It is a local learning and portfolio reference, with real SQLite persistence and concurrency tests. It is **not ready for public production use**: there is no authentication or authorization, and deployment controls remain separate work.

## Features and stack

- Create active rooms with validated names and capacities; list rooms.
- Create confirmed bookings for 30 minutes through four hours, with explicit-offset timestamps normalized to UTC.
- Query availability and optionally date-filtered history; adjacent intervals are allowed, cancelled bookings do not block.
- Cancel bookings idempotently; preserve historical and cancelled records.
- Protect booking creation with an authoritative database transaction across independent connections.
- Return consistent, sanitized JSON ProblemDetails; expose Swagger/OpenAPI only in Development.

.NET 10 LTS, C#, ASP.NET Core Minimal APIs, built-in DI/TimeProvider/OpenAPI, EF Core 10, SQLite, Swashbuckle Swagger UI, xUnit, and Coverlet. Package versions are pinned; Domain and Application have no package/framework references. No MediatR, generic repository, dispatcher, or custom Unit of Work is needed.

## Architecture

HTTP is an inbound adapter. Application owns the six explicit handlers and the outbound ports they need. Infrastructure implements those ports using separate persistence models. API composes scoped handlers, repositories, and DbContext; TimeProvider is singleton. Domain owns encapsulated invariants and lifecycle behavior.

Solid arrows represent compile-time project references; dotted arrows represent external interactions.

```mermaid
flowchart LR
    CLIENT[HTTP client] -.-> API[API: endpoints and composition]
    API --> APP[Application: use cases and ports]
    API --> INFRA[Infrastructure: SQLite adapters]
    APP --> DOMAIN[Domain: aggregates and value objects]
    INFRA --> APP
    INFRA --> DOMAIN
    INFRA -.-> DB[(SQLite)]
```

Endpoint modules translate contracts/results and forward cancellation; they never access DbContext. Automated dependency tests protect reference directions, framework-free core assemblies, and HTTP boundaries. See [architecture](docs/architecture.md) for the complete matrix and [AGENTS.md](AGENTS.md) for development rules.

## Booking execution and concurrency

```mermaid
sequenceDiagram
    participant Client
    participant API
    participant App as CreateBooking handler
    participant Domain
    participant Repo as SQLite repository
    participant DB as SQLite
    Client->>API: POST /api/bookings
    API->>App: Command and request cancellation token
    App->>Domain: Validate interval using injected current time
    App->>Repo: Preliminary room and confirmed-overlap reads
    Note over App,Repo: Early feedback; these checks are advisory
    App->>Repo: AddAsync(booking)
    Repo->>DB: BEGIN IMMEDIATE (reserve writer)
    Repo->>DB: Recheck active room and confirmed overlaps
    alt Eligible, no overlap
        Repo->>DB: INSERT then COMMIT
        Repo-->>App: Created
        App-->>API: Success identifier
        API-->>Client: 201
    else Conflict or ineligible
        Repo->>DB: ROLLBACK on transaction disposal
        Repo-->>App: Typed rejection
        App-->>API: Expected failure
        API-->>Client: 404 or 409 ProblemDetails
    end
    Note over Repo,DB: Bounded lock contention is distinct: 503, not BookingConflict
```

`BEGIN IMMEDIATE` runs **before** authoritative reads and insert/commit in the same operation. Independent protected writers cannot both commit overlapping confirmed intervals for one room. The overlap predicate is `existing.Start < requested.End && requested.Start < existing.End`; exact adjacency is legal. Cancelled rows do not block.

The preliminary reads intentionally remain for early feedback; removing the transactional recheck would introduce a race. SQLite serializes all writers, so throughput is limited. Two-second provider waits are per operation, not a request deadline, and native waits can delay cancellation. Availability is a snapshot. Direct SQL/DbContext inserts bypass the protection; write responses can be ambiguous after commit. See [persistence](docs/persistence.md) and [ADR-008](docs/decisions/ADR-008-atomic-booking-writes.md).

## Database model

```mermaid
erDiagram
    Rooms ||--o{ Bookings : "RoomId (restrict deletion)"
    Rooms {
        TEXT Id PK "Guid"
        TEXT Name "required, nonblank"
        INTEGER Capacity "positive"
        INTEGER IsActive "0 or 1"
    }
    Bookings {
        TEXT Id PK "Guid"
        TEXT RoomId FK "required"
        INTEGER StartUtcTicks "UTC .NET ticks"
        INTEGER EndUtcTicks "UTC .NET ticks"
        INTEGER Status "0 Confirmed, 1 Cancelled"
    }
```

Separate rows map explicitly to/from encapsulated aggregates. Restore factories validate timeless invariants without rejecting historical bookings. INTEGER UTC ticks retain DateTimeOffset's 100-nanosecond precision and permit native SQL comparisons/order. CHECK constraints enforce state, bounds, and duration. History uses `(RoomId, StartUtcTicks)`; confirmed overlap has a partial `(RoomId, StartUtcTicks, EndUtcTicks)` index with `Status=0`. EF also maintains migration metadata tables.

## Run locally

Prerequisites: SDK **10.0.404** (or newer patch in the pinned 10.0.4xx feature band), NuGet connectivity, and an HTTPS development certificate. No database server is required. Commands below use bash/zsh from the repository root; on Windows set the equivalent environment variable in your shell.

```sh
dotnet restore HexagonalBooking.slnx
dotnet build HexagonalBooking.slnx --no-restore
dotnet tool restore
export ConnectionStrings__Booking="Data Source=$PWD/booking.db"
dotnet ef database update --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure --connection "$ConnectionStrings__Booking"
dotnet ef migrations has-pending-model-changes --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure
dotnet dev-certs https --trust
dotnet run --project src/Booking.Api --launch-profile https
```

The launch profile sets Development and listens on `https://localhost:7080` and `http://localhost:5080`. HTTP redirects to HTTPS. Trusting a development certificate changes local trust; run that step yourself where appropriate.

```sh
curl https://localhost:7080/health
curl https://localhost:7080/openapi/v1.json
curl https://localhost:7080/api/rooms -H 'Content-Type: application/json' \
  -d '{"name":"Board Room","capacity":8}'
```

Open [Swagger UI](https://localhost:7080/swagger) while running locally. Swagger and OpenAPI return 404 outside Development. `/health` means process liveness only; it does not check database readiness.

The API reads `ConnectionStrings:Booking` (environment key `ConnectionStrings__Booking`). Its relative default can resolve differently from migration tooling. Use the **same absolute database path** for both. `BOOKING_CONNECTION_STRING` is a separate design-time factory variable. The database parent directory must exist. Normal startup never migrates; do not use EnsureCreated or commit local databases/journals. See [configuration and migrations](docs/persistence.md) and [deployment requirements](docs/deployment.md). The [testing guide](docs/testing.md#clean-source-migrations-and-runtime) records an unresolved macOS HTTP/2 TLS connection-close logging issue; HTTP/1.1 control checks passed without that diagnostic.

## HTTP contracts

| Method | Route | Success |
| --- | --- | --- |
| POST | /api/rooms | 201 with id |
| GET | /api/rooms | 200 with rooms |
| POST | /api/bookings | 201 with id |
| POST | /api/bookings/{id}/cancel | 204, including repeats |
| GET | /api/rooms/{id}/bookings | 200; optional paired start/end overlap filter |
| GET | /api/rooms/{id}/availability | 200 with isAvailable; requires start/end |

Use ISO 8601 timestamps with full seconds, optional 1–7 fractional digits, and explicit `Z` or `+/-HH:mm`. Offset-free values are rejected. Creation evaluates the injected current time once. Queries may inspect historical intervals. Creation responses omit Location because there is no single-resource GET route.

All error paths return `application/problem+json`, regardless of Accept, with status, code, traceId, and path-only instance. Validation is 400, missing resources 404, inactive room/conflict 409, unsupported creation media type 415, bounded storage contention 503, and sanitized unexpected failure 500. Occupied availability is a successful false result. Technical details stay in restricted server logs.

The [API guide](docs/api-usage.md) provides a complete future-dated curl workflow and all filtering/error semantics. [Booking.Api.http](src/Booking.Api/Booking.Api.http) offers IDE requests with replaceable identifiers/times.

## Test and audit

```sh
dotnet restore HexagonalBooking.slnx
dotnet build HexagonalBooking.slnx --no-restore
dotnet test HexagonalBooking.slnx --no-build
dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore
dotnet list HexagonalBooking.slnx package --vulnerable --include-transitive
```

Domain/application tests use deterministic time and narrow repository doubles. Persistence and HTTP tests use real migrations and isolated file-backed SQLite, with independent contexts/connections and fresh-state verification for concurrency. Lightweight architecture tests need the source tree. No EF in-memory provider substitutes for relational tests.

Phase 6 measured validation, line/branch coverage by project, reproduction commands, exclusions, and remaining gaps are recorded in [testing](docs/testing.md). The [roadmap](docs/roadmap.md) preserves each phase's validation history. Coverage measures executed code, not proof of correctness or production security.

## Decisions and trade-offs

| Decision | Reason and cost |
| --- | --- |
| [Hexagonal boundaries](docs/decisions/ADR-001-hexagonal-architecture.md) | Framework-independent core; explicit projects and mappings add ceremony |
| [.NET / SQLite](docs/decisions/ADR-002-technology-stack.md) | Small local setup; single-writer limitations constrain throughput |
| [Explicit CQRS](docs/decisions/ADR-003-explicit-cqrs.md), [application ports/results](docs/decisions/ADR-005-application-use-cases.md) | Visible control flow and typed expected failures; explicit registrations and mappings |
| [Independent aggregates](docs/decisions/ADR-004-domain-model.md) | Encapsulation and deterministic UTC rules; global integrity needs orchestration/storage |
| [Separate persistence models](docs/decisions/ADR-006-persistence-models.md) | Keeps EF out of Domain; mapping/state duplication is deliberate |
| [UTC ticks](docs/decisions/ADR-007-sqlite-timestamps.md) | Lossless server-side ordering; external tooling must understand the .NET epoch |
| [Immediate transactions](docs/decisions/ADR-008-atomic-booking-writes.md) | Cross-connection overlap safety; serialized writes and bounded contention |
| [HTTP adapter](docs/decisions/ADR-009-http-adapter.md), [JSON errors](docs/decisions/ADR-010-consistent-error-contract.md) | Stable safe contracts; JSON errors deliberately ignore Accept |

No additional abstractions or query optimizations were justified by the audit. Targeted SQL EXISTS/filtering and detached snapshots already keep the important paths explicit. Sorting in Application preserves its documented ordering even if an adapter's collation differs.

## MVP and production boundaries

The MVP includes domain modeling, six use cases, relational persistence, HTTP integration, architecture guards, hardening, and technical documentation. It does not include authentication, authorization, tenancy, pagination, rate limiting, durable idempotency keys, backup automation, operational readiness, deployment automation, frontend, Docker, or CI/CD. Do not expose this unauthenticated demo to untrusted users.

[Deployment guidance](docs/deployment.md) describes required security/operations work without pretending it is implemented. [Proposed v1.0.0 notes](docs/release-v1.0.0.md) describe the review-ready release scope; no tag or release is created. [Future roadmap items](docs/roadmap.md#future-enhancements-outside-the-mvp) remain outside this change.

Further technical guides: [domain](docs/domain-model.md), [application](docs/application-use-cases.md), [architecture](docs/architecture.md), [persistence](docs/persistence.md), [API usage](docs/api-usage.md), [testing](docs/testing.md).
