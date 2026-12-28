# ADR-006: Separate persistence models and validated aggregate rehydration

- Status: Accepted
- Date: 2026-12-28

## Context

Persistence must preserve encapsulated aggregate behavior while reading existing historical/cancelled bookings. Calling new-booking creation rules on every database read would incorrectly reject historical state or generate replacement identities. EF concerns must remain outside the core.

## Decision

Map separate RoomRow and BookingRow classes through explicit configurations in BookingDbContext. Use an explicit PersistenceMapper and framework-independent Domain Restore factories that preserve identities/state and enforce timeless invariants. Keep the current-time check only in new Booking.Create. Reads are detached domain snapshots, not tracked aggregates. Cancellation performs a targeted SQL status update and writes complete before returning successfully. Reject ambient transactions/pending tracked changes at repository write boundaries.

## Consequences

Domain and Application retain zero EF/provider dependencies and no ORM attributes. Mapping is visible and testable, with modest duplication between state models. Restore methods are explicit public boundaries and must continue validating stored state. Corrupt/unsupported rows fail loudly rather than being silently accepted. Detached reads prevent failed persistence from poisoning later cancellation decisions. Schema changes require configurations, mappings, migrations, and round-trip tests to evolve together.
