# ADR-005: Explicit application ports, typed results, and advisory availability checks

- Status: Accepted
- Date: 2026-12-28

## Context

Phase 3 must orchestrate existing domain behavior across independent Room and Booking aggregates without coupling the core to HTTP, EF Core, or a database. Queries need stable read contracts, predictable expected failures, and efficient overlap checks. Domain factories already reject invalid arguments through standard exceptions, and concurrency protection belongs to the persistence phase.

## Decision

- Organize Application by Rooms and Bookings with per-use-case folders. Expose immutable command/query records and concrete asynchronous HandleAsync handlers as inbound ports. Do not add handler interfaces, generic dispatch, or MediatR without a concrete need.
- Own IRoomRepository and IBookingRepository in Application. Define only operations consumed by the six implemented use cases. Infrastructure will implement them later; Domain remains unchanged. Add/Update represent completed persistence writes, avoiding a speculative unit-of-work abstraction.
- Use a targeted HasOverlappingConfirmedBookingAsync(RoomId, TimeRange, CancellationToken) operation instead of loading all bookings. Its contract requires Confirmed status, matching RoomId, and strict half-open overlap. History uses a separate room query with an optional overlap filter and includes all statuses.
- Return application DTO snapshots for queries and cancellation, and identifiers for creation. GetRooms includes inactive rooms. GetBookingsByRoom allows inactive-room history and either a complete bounded range or no filter. Availability reports occupancy for any ordered interval, including historical intervals; booking eligibility rules remain creation-specific.
- Use a small Result<T> and typed ApplicationError/ErrorCode values for expected validation, missing aggregates, inactive rooms, and booking conflicts. Catch domain ArgumentException only around domain factory calls. Leave domain factories exception-based. Propagate cancellation, programmer errors, clock failures, and unexpected adapter failures; map no HTTP status codes here.
- Inject the built-in TimeProvider into CreateBooking and sample it once per invocation. Pass the caller's CancellationToken through all asynchronous port operations. Use a local TimeProvider subclass and narrow repository doubles in tests, without new packages.
- Preserve idempotent cancellation: an already Cancelled booking succeeds without another update. No room lookup or cancellation deadline is imposed.
- Treat read-then-create conflict checks as advisory under concurrency. Do not claim atomic booking protection from these handlers. Phase 4 must design transactional persistence, concurrent conflict enforcement, and actual adapter contract tests before reservation integrity can be guaranteed.

## Consequences

Application behavior can be tested independently, core dependency direction is preserved, and expected business failures have transport-neutral codes. Query consumers see value snapshots, while targeted ports can translate to efficient storage predicates. Small handlers contain explicit orchestration and registration will remain at the future composition root.

Domain exceptions and application results coexist at a deliberate boundary. DTO mapping and explicit handlers add modest code but avoid dispatch infrastructure. Repository write operations must honor their completion semantics. Application unit tests using test doubles cannot establish production filtering, persistence, rollback, or concurrency correctness. No production adapter or business HTTP route is installed in this phase. See the [application guide](../application-use-cases.md) for exact filtering, error precedence, and cancellation semantics.

## Phase 4 implementation

Infrastructure now implements the SQLite ports, migrations, separate persistence entities, and atomic booking creation. Domain gains validated Restore factories without framework dependencies. The refined booking write contract distinguishes authoritative conflicts, room eligibility failures, and bounded storage contention. See ADRs [006](ADR-006-persistence-models.md), [007](ADR-007-sqlite-timestamps.md), and [008](ADR-008-atomic-booking-writes.md) for the persistence and transaction decisions. Earlier phase descriptions above remain historical context.

## Phase 5 implementation

The HTTP adapter now exposes the six use cases and maps typed application errors/outcomes centrally. The protected booking transaction remains unchanged. Other SQLite operations translate only busy/locked faults into Application-owned StorageContentionException so HTTP can return 503 consistently without provider coupling. Other failures and cancellation still propagate. [ADR-009](ADR-009-http-adapter.md) records HTTP contracts, error mapping, and explicit initialization policy.
