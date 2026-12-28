# ADR-004: Independent aggregates and deterministic UTC booking intervals

- Status: Accepted
- Date: 2026-12-28

## Context

Phase 2 needs encapsulated room and booking behavior that can be tested without a host or database. Time comparisons, boundary inclusivity, aggregate relationships, and cancellation semantics must be explicit before application orchestration or persistence is introduced.

## Decision

- Model Room and Booking as independent sealed aggregate roots with generated Guid identifiers, private constructors, explicit Create factories, and read-only state except through lifecycle methods. Booking references a room by RoomId only. No aggregate base class or marker interface is introduced without a concrete need.
- Require nonblank trimmed room names and positive capacity. Rooms start active; activation and deactivation are idempotent.
- Represent TimeRange as a sealed record with a private constructor and get-only Start/End. Normalize DateTimeOffset boundaries to UTC, require End after Start, and use value equality. Avoid a struct's default invalid value and public init setters that could bypass the factory via record with expressions.
- Use half-open intervals for overlap detection, permitting exact adjacency. Keep TimeRange general; Booking enforces the inclusive 30-minute to 4-hour duration bounds.
- Require Booking.Create to receive currentTime explicitly. Start equal to currentTime is valid; any earlier instant is rejected. No direct system clock access or speculative clock service belongs in Domain.
- Bookings start Confirmed. Cancel is idempotent and terminal; there is no reconfirmation or cancellation deadline. A booking blocks a requested interval only while Confirmed and overlapping.
- Use standard argument exceptions for invalid domain factory inputs. Introduce no HTTP mapping, result framework, or exception hierarchy in this phase.
- Defer room existence, active-room eligibility, global availability, and cross-aggregate conflict orchestration to application use cases. Defer transactional concurrent booking protection to persistence. Room deactivation does not implicitly cancel bookings.

## Consequences

Local invariants and lifecycle transitions are enforceable without external dependencies, and fixed time inputs make boundary tests repeatable. UTC equality avoids offset-dependent comparison errors. Factories cannot guarantee global uniqueness of room names or prevent conflicting bookings across aggregates; later use cases and storage must enforce those policies atomically. A successful Booking.Create is not a persisted reservation. Future persistence mappings must preserve encapsulation and UTC precision without adding framework attributes to Domain. Cancellation policies or mutation operations beyond these rules require explicit requirements and tests.

## Phase 3 implementation

Application now orchestrates the room and overlap checks deferred by this decision, without changing the domain model or its exception-based factory validation. CreateBooking supplies time using the built-in TimeProvider. Transactional concurrent booking protection remains deferred to Phase 4, as detailed in [ADR-005](ADR-005-application-use-cases.md).

## Phase 4 implementation

Infrastructure now implements the SQLite ports, migrations, separate persistence entities, and atomic booking creation. Domain gains validated Restore factories without framework dependencies. The refined booking write contract distinguishes authoritative conflicts, room eligibility failures, and bounded storage contention. See ADRs [006](ADR-006-persistence-models.md), [007](ADR-007-sqlite-timestamps.md), and [008](ADR-008-atomic-booking-writes.md) for the persistence and transaction decisions. Earlier phase descriptions above remain historical context.
