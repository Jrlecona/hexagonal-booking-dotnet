# Domain model

Phase 2 implements business state and local invariants in Booking.Domain without framework packages, persistence, application handlers, or business HTTP endpoints. [ADR-004](decisions/ADR-004-domain-model.md) records the modeling decisions.

## Room aggregate

`Room.Create(name, capacity)` generates a non-empty Guid identity. Names cannot be null, empty, or whitespace; accepted names are trimmed. Capacity must be positive. No name uniqueness, maximum length, or capacity ceiling is assumed.

Rooms are active by default. `Activate()` and `Deactivate()` are idempotent and preserve identity, name, and capacity. State is read-only to callers. There are no rename or capacity-change operations yet.

## TimeRange value object

`TimeRange.Create(start, end)` accepts DateTimeOffset timestamps, rejects end at or before start, and normalizes both boundaries to UTC. Start and End are get-only properties. A sealed record provides equality, equality operators, and consistent hash codes based on the boundaries, so equivalent instants expressed with different offsets compare equal. No public constructor, setter, or init accessor can bypass validation.

Duration is elapsed UTC time. TimeRange is a general ordered interval: it does not know the current time or impose booking-specific duration limits. Queries may inspect historical ranges.

`Overlaps(other)` treats intervals as half-open: `[Start, End)`. The predicate is `Start < other.End && other.Start < End`; it is symmetric. Adjacent intervals, such as 12:00–13:00 and 13:00–14:00 UTC, do not overlap. Even a one-tick intersection counts as an overlap. Local clock order is irrelevant when timestamps have different offsets.

## Booking aggregate

`Booking.Create(roomId, timeRange, currentTime)` generates a non-empty Guid identity and requires:

- A non-empty room Guid and a non-null TimeRange.
- Start at or after the supplied current time. Equality is allowed; one tick earlier is rejected.
- Duration from 30 minutes through 4 hours, inclusive, without rounding or truncating timestamps.

Booking stores only the room identifier and the immutable interval, keeping its aggregate boundary separate from Room. New bookings are Confirmed. `Cancel()` transitions to Cancelled, is idempotent, and preserves identity, RoomId, and TimeRange. No reconfirmation, rescheduling, or cancellation deadline is defined. Without a deadline rule, cancellation is allowed regardless of the booked interval.

`BlocksAvailability(requestedRange)` is true only for a Confirmed booking whose range overlaps the requested range. Cancelled bookings always return false for a valid requested range. Callers must select bookings for the relevant room; this method neither reads other aggregates nor proves that a room is available.

## Determinism and invalid input

Time-dependent creation uses the supplied currentTime, never DateTime.Now, DateTime.UtcNow, or a system clock. Future application use cases must obtain a trusted current instant and pass it explicitly. DateTimeOffset comparisons use absolute instants, including when currentTime has a nonzero offset. Generated aggregate identities remain unique identifiers rather than deterministic test values.

Factories and interval methods reject invalid arguments with standard ArgumentException-derived exceptions. These exceptions do not imply HTTP status codes; transport mapping belongs to later adapters. No custom exception hierarchy or clock abstraction is needed for this phase.

## Deferred cross-aggregate and concurrency rules

A syntactically valid RoomId does not establish that a room exists or is active. Creating a Booking does not read a room or existing bookings and does not reserve storage. Application use cases in Phase 3 must orchestrate room existence, active-room eligibility, availability, and cross-aggregate conflict checks through the ports those use cases require. Cancelled bookings must be excluded from blocking availability in both domain evaluation and later persistence queries.

Phase 4 must implement transactional persistence and concurrent booking protection. A read-then-create availability check alone can race when two requests observe the same free interval. The exact SQLite locking/transaction strategy and conflict mapping must be designed and tested there. Phase 2 makes no concurrency guarantee, and its local overlap predicate is not a database constraint.

Deactivating a room does not cancel its existing bookings. Any policy to coordinate those independent aggregates requires a later explicit use case. Room time zones, opening hours, attendee counts, recurring bookings, and globally unique room names are outside the current rules.
