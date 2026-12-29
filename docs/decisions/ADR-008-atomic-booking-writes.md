# ADR-008: Atomic booking creation with an immediate SQLite writer transaction

- Status: Accepted
- Date: 2026-12-28

## Context

Phase 3's separate availability query and insert could race. Boundary uniqueness and process-local locks cannot prevent arbitrary overlapping intervals across independent connections/processes. A rejected protected write must be distinguishable from lock contention and unexpected database failure.

## Decision

Refine the existing Application-owned booking AddAsync return type to BookingCreationOutcome: Created, Conflict, RoomNotFound, RoomInactive, or Contended. Keep the existing preliminary checks for feedback; CreateBooking maps the authoritative outcome into its existing Result contract, adding StorageContention as a distinct error code. Introduce no generic repository or Unit of Work.

The SQLite adapter starts a Serializable non-deferred transaction (BEGIN IMMEDIATE) before authoritative reads. Within that transaction it rechecks room existence/activity and confirmed half-open overlap, inserts, saves, and commits before returning Created. Early returns and pre-commit failures/cancellation roll back. Cancellation updates only terminal status through SQL; there is no supported reconfirmation/rescheduling write that bypasses creation protection.

Configure two-second finite provider command/transaction waits and no additional retry loop. Classify only SQLite BUSY/LOCKED codes as Contended during protected creation; constraint/technical failures and cancellation propagate separately. Observe cancellation before work, after lock acquisition, before commit, and before reporting contention. Provider lock waits are synchronous and may delay cancellation until their bound.

Use real temporary-file SQLite tests with independent connections/DbContexts and synchronized attempt starts. Verify committed state, overlap rejection, successful adjacent/non-overlapping writes, rollback after INSERT, bounded held-writer contention, and cancelled waiting operations.

## Consequences

Protected repository writes cannot both commit overlapping confirmed intervals for one room. SQLite's writer serialization is database-wide, so throughput is intentionally limited and contention remains an explicit outcome. Cancelled bookings do not block, and strict inequalities allow adjacency. Application queries/prechecks remain snapshots; the authoritative operation cannot rely on them.

This guarantee requires the protected repository operation and supported connection configuration. Arbitrary direct SQL/DbContext inserts bypass the rule; no trigger is installed. Repository operations own their boundaries and do not compose inside an external transaction. The per-command timeout is not a whole-request deadline, and ambiguous failures after commit do not imply exactly-once processing. More elaborate deployment/throughput/idempotency needs require a later decision.

## References

[Microsoft.Data.Sqlite transactions](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/transactions), [busy/locked handling and timeouts](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/database-errors), and [SQLite asynchronous limitations](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async).

## Phase 5 implementation

The HTTP adapter now exposes the six use cases and maps typed application errors/outcomes centrally. The protected booking transaction remains unchanged. Other SQLite operations translate only busy/locked faults into Application-owned StorageContentionException so HTTP can return 503 consistently without provider coupling. Other failures and cancellation still propagate. [ADR-009](ADR-009-http-adapter.md) records HTTP contracts, error mapping, and explicit initialization policy.
