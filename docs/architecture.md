# Architecture

## Purpose and boundaries

Hexagonal Architecture separates the application core from the mechanisms used to invoke it and persist its state. Ports describe interactions required or offered by the core. Adapters translate HTTP, database, or external service protocols into those interactions. Dependencies point toward the core so business rules can be exercised without a web server or database.

Phase 1 created these boundaries. Phase 2 populates Domain with Room and Booking aggregate roots, BookingStatus, and an immutable TimeRange value object. Phase 3 adds explicit commands/queries and handlers in Application, together with the outbound repository ports required by those use cases. Phase 4 implements SQLite adapters with separate persistence entities and explicit mapping. Phase 5 exposes the six use cases through feature-based Minimal API route groups. Domain restoration validates timeless invariants without reapplying new-booking clock rules.

## Project responsibilities

| Project | Responsibility | Allowed direct project references |
| --- | --- | --- |
| Booking.Domain | Room and Booking aggregates, TimeRange, invariants, and lifecycle behavior | None |
| Booking.Application | Six explicit command/query handlers, repository ports, results, and DTOs | Domain |
| Booking.Infrastructure | EF Core/SQLite entities, mapping, adapters, atomic writes, migrations, and DI | Application, Domain |
| Booking.Api | Minimal API endpoints, HTTP mapping, configuration, DI composition root | Application, Infrastructure |
| Booking.UnitTests | Domain and application behavior without host or real persistence | Domain, Application |
| Booking.IntegrationTests | Real API host and adapter integration | API, Infrastructure |

Domain must not depend on ASP.NET Core, EF Core, DI containers, database drivers, or infrastructure packages. Application must not depend on API or Infrastructure. API must not bypass use cases to access persistence. The API's Infrastructure reference exists for composition, not to put business behavior in endpoints. Avoid circular dependencies and unnecessary shared projects.

## Ports and adapters

- **Inbound ports:** explicit command/query records and the public HandleAsync methods on concrete application handlers. No generic handler interface, dispatcher, or mediator is needed; HTTP endpoint modules inject these handlers directly.
- **Inbound adapter:** Minimal API endpoint handlers translate HTTP input into use-case requests, pass cancellation tokens, and map outcomes into HTTP responses.
- **Outbound ports:** Application owns IRoomRepository and IBookingRepository next to their respective features. Their operations cover only implemented lookups, additions, booking updates, filtered history, and a targeted confirmed-overlap check. There is no generic repository framework.
- **Outbound adapters:** Infrastructure implements those ports using EF Core/SQLite or external services. Persistence configuration stays outside the core.
- **Composition root:** API registers concrete adapters against core-owned interfaces with built-in .NET dependency injection. No service locator inside business logic.

## Dependency diagram

Arrows below represent compile-time project references, not runtime call direction. Persistence is implemented in Infrastructure and business HTTP endpoint wiring is implemented in API.

```mermaid
flowchart TD
    HTTP[HTTP clients] -. runtime requests .-> API[Booking.Api: inbound adapter and composition root]
    API --> APP[Booking.Application: use cases and ports]
    API --> INFRA[Booking.Infrastructure: outbound adapters]
    APP --> DOMAIN[Booking.Domain: business rules]
    INFRA --> APP
    INFRA --> DOMAIN
    INFRA -. persistence .-> DB[(SQLite via EF Core)]
    UNIT[Booking.UnitTests] --> APP
    UNIT --> DOMAIN
    INTEGRATION[Booking.IntegrationTests] --> API
```

## Expected request execution flow

For business endpoints:

1. A Minimal API handler receives and binds the HTTP request.
2. The handler invokes the appropriate application command or query use case.
3. The use case coordinates domain behavior and calls outbound ports as needed.
4. Infrastructure adapters perform persistence or external operations and return results through the port contract.
5. The use case returns an application result; the HTTP adapter maps it to a response or ProblemDetails.

Commands change state; queries return data without mutation. No MediatR, message bus, or separate read database is required. Domain encapsulation must enforce business invariants; HTTP validation alone is insufficient.

The current `/health` endpoint uses built-in health checks and runs independently of the business flow. With no registered dependency checks, it reports only that the process can respond.

## Domain boundaries

Room and Booking are independent aggregate roots with generated Guid identities. Booking stores only RoomId, with no Room navigation or aggregate-owned booking collection. Private constructors and explicit factories protect creation; lifecycle methods control activation and cancellation. TimeRange is a sealed record with get-only UTC boundaries and value equality. Booking owns duration and no-past-start validation, using an explicit current-time argument. Domain uses standard argument exceptions for invalid factory inputs without HTTP or persistence concerns.

A confirmed booking blocks a requested interval only when its half-open range overlaps; a cancelled booking never blocks it. This local predicate does not establish room availability or protect against other bookings. Application handlers now check room existence, active status, and confirmed overlaps through application-owned ports. The preliminary checks are advisory, while the Infrastructure booking add operation now repeats eligibility and overlap checks under an immediate SQLite writer transaction before committing. Deactivating a room does not mutate independent bookings. See the [domain model](domain-model.md) and [ADR-004](decisions/ADR-004-domain-model.md) for exact rules and assumptions.

## Application orchestration

Application is organized by Rooms and Bookings, with command/query subfolders. Commands are CreateRoom, CreateBooking, and CancelBooking. Queries are GetRooms, GetBookingsByRoom, and CheckRoomAvailability. Handlers return Result values containing identifiers or application DTOs; they never expose mutable aggregates through inbound contracts. BookingStatus is reused as a domain enum in BookingDto.

Domain factories continue to throw argument exceptions for invalid inputs. Handlers translate those exceptions only around factory calls into typed Validation results. Missing aggregates, inactive rooms, and booking conflicts have separate error codes. Repository failures, clock failures, cancellation, and programming errors propagate as exceptions; no HTTP status codes appear in Application.

CreateBooking takes the built-in TimeProvider by constructor, samples GetUtcNow once per invocation, and passes that instant into the existing domain factory before any repository call. Repository operations are asynchronous and receive the caller's CancellationToken. CreateRoom/Booking adds and CancelBooking updates await completed persistence operations; no speculative unit-of-work abstraction is introduced. Booking AddAsync now returns a typed BookingCreationOutcome so an authoritative rejection or lock contention after successful preliminary checks maps back to an application result.

Availability uses a targeted existence predicate for Confirmed bookings in the requested room, with strict half-open inequalities. History filtering is also delegated to the repository, while result ordering and DTO mapping happen in Application. Real SQLite adapter tests now validate those contracts independently of the application doubles. The [application guide](application-use-cases.md) documents exact result contracts, filtering, error precedence, and cancellation behavior. [ADR-005](decisions/ADR-005-application-use-cases.md) records port ownership and concurrency limits.

## Persistence and transactions

BookingDbContext maps only RoomRow and BookingRow, never domain entities. Explicit configurations define keys, required fields, CHECK constraints, a restrictive room foreign key, and history/confirmed-overlap indexes. Explicit mapping calls validated Domain Restore factories so historical and cancelled bookings retain identity/state without a current-time check. Queries use detached snapshots; cancellation uses a database UPDATE without tracking a mutable domain object.

UTC boundaries are stored as 64-bit INTEGER .NET UTC ticks. Native integer predicates and ordering execute in SQL without losing the 100-nanosecond precision of DateTimeOffset. Original offsets are intentionally discarded, consistent with Domain normalization.

SqliteBookingRepository.AddAsync owns its transaction: BEGIN IMMEDIATE acquires the SQLite writer before authoritative room/status and overlap reads. A confirmed conflict or ineligible room rolls back without inserting. A successful insert is saved and committed before Created is returned. Cancelled intervals do not block; exact adjacency is allowed. Busy/locked errors during this protected operation return Contended after finite provider waits; unrelated database failures and cancellation propagate. There is no application retry loop, process-local lock, or interval-boundary uniqueness substitute.

The guarantee applies to writes through the repository, including independent connections and processes that use that protected operation. Direct SQL/DbContext booking inserts can bypass overlap protection and are unsupported for production reservations. Phase 4 tests exercise file-backed independent-writer races, persisted outcomes, failure after INSERT/before COMMIT, and retry after a failed cancellation. Repository writes reject ambient transactions and pending tracked changes rather than accidentally flushing unrelated state. See [persistence](persistence.md) and ADRs [006](decisions/ADR-006-persistence-models.md), [007](decisions/ADR-007-sqlite-timestamps.md), and [008](decisions/ADR-008-atomic-booking-writes.md).

## Host configuration

Program delegates composition to AddBookingApi, registers the six scoped handlers, singleton TimeProvider.System, and existing scoped SQLite adapters, then maps Rooms/Bookings route groups. Endpoint functions only translate HTTP contracts/results and forward CancellationToken to the handlers. They never resolve services manually or access DbContext. The host registers ProblemDetails, health checks, and built-in OpenAPI generation. Exception handling and status-code pages always produce application/problem+json errors, including when Accept requests another media type. A single API-owned IProblemDetailsWriter applies the shared code, traceId, and path-only instance fields; see [ADR-010](decisions/ADR-010-consistent-error-contract.md). HTTPS redirection precedes endpoint execution. Development exposes `/openapi/v1.json` and Swagger UI at `/swagger`; other environments do not expose those routes. Host settings come from normal ASP.NET Core configuration providers. Swagger UI is the only additional runtime UI dependency; there is no second OpenAPI generator.

Health does not appear as a business operation in OpenAPI. All six room/booking operations have names, summaries, tags, parameter/body schemas, success statuses, and ProblemDetails metadata. Request JSON uses required fields, strict numbers, and an explicit-offset DateTimeOffset converter; query timestamps use the same validation. DTO enums serialize as names. Central error mapping preserves application codes and sanitizes unexpected technical failures, including in Development. A small outbound StorageContentionException normalizes busy/locked faults from non-creation operations so the API can also return 503 without knowing SQLite types. Protected booking insertion still returns the existing typed Contended outcome. See [ADR-009](decisions/ADR-009-http-adapter.md).

ConnectionStrings:Booking uses standard .NET configuration; the local default is relative to the process working directory, so an absolute path is recommended. Persistence registration does not open/migrate the database. Normal startup never applies migrations; isolated test setup does so explicitly. No authentication or authorization is introduced. Deployment-specific TLS termination, proxy trust, and dependency readiness checks need explicit design before deployment.

## Testing strategy

- Domain unit tests cover invariants, value equality, UTC normalization, inclusive duration limits, half-open overlap boundaries, activation, cancellation, and rejected operations without infrastructure dependencies.
- Application unit tests exercise all six handlers through small repository doubles and a deterministic TimeProvider. They assert expected results, DTO snapshots, query filtering, room/status/conflict decisions, exact repository calls and arguments, token propagation, and exception propagation.
- Integration smoke tests currently verify health, environment-specific documentation, redirection, and error formatting through the real API composition root.
- Persistence integration tests use real migrations and isolated temporary SQLite files, with independent connections/DbContexts for concurrency. They validate schema constraints, SQL predicates/order, mapping, persistence completion, rollback, contention, and cancellation. Do not replace relational behavior with the EF in-memory provider.
- HTTP integration tests use WebApplicationFactory, deterministic time, migrated temporary SQLite files, and real adapters. They cover requests/results, typed and unexpected errors, 503 contention on reads/writes, independent concurrent request scopes/connections, and persisted outcomes.

Domain unit tests use fixed DateTimeOffset inputs with tick-precision boundary assertions. Integration TestServer verifies pipeline behavior; a separate local Kestrel smoke check verifies actual host startup. Lightweight architecture tests verify project reference sets, core assembly dependencies, solution membership, and HTTP adapter boundaries. They are regression guards, not a full C# semantic analyzer. Build, test, formatting, and reference checks are required before marking a phase complete. [Testing](testing.md) records measured coverage and reproducible validation; [deployment](deployment.md) distinguishes local demonstration readiness from production requirements.

## Constraints

Use English for code and documentation. Keep behavior explicit and apply SOLID, KISS, DRY, and YAGNI. Prefer constructor injection and asynchronous I/O with cancellation tokens when those operations are introduced. Avoid generic repository frameworks, speculative abstractions, framework attributes on domain types, and persistence entities leaking into HTTP contracts. Update the relevant documentation and add an ADR when an established boundary or technology decision changes.
