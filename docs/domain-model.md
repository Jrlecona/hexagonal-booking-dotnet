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

Time-dependent creation uses the supplied currentTime, never DateTime.Now, DateTime.UtcNow, or a system clock. CreateBooking now obtains a current instant through the injected TimeProvider and passes it explicitly; no clock abstraction or clock reads were added to Domain. DateTimeOffset comparisons use absolute instants, including when currentTime has a nonzero offset. Generated aggregate identities remain unique identifiers rather than deterministic test values.

Factories and interval methods reject invalid arguments with standard ArgumentException-derived exceptions. These exceptions do not imply HTTP status codes; transport mapping belongs to later adapters. No custom exception hierarchy or clock abstraction is needed for this phase.

## Cross-aggregate orchestration and deferred concurrency protection

A syntactically valid RoomId does not establish that a room exists or is active. Creating a Booking does not read a room or existing bookings and does not reserve storage. Phase 3 application handlers now orchestrate room existence, active-room eligibility, availability, and cross-aggregate conflict checks through application-owned repository ports. The targeted overlap operation explicitly excludes Cancelled bookings. Phase 4 SQLite adapters now implement that contract, including a protected authoritative recheck before insertion. See the [application guide](application-use-cases.md) for query and error semantics.

Phase 4 now implements transactional persistence and concurrent booking protection through the SQLite repository. A read-then-create availability check alone can race when two requests observe the same free interval. The SQLite adapter repeats the room and overlap reads under an immediate writer transaction and maps conflict/contention outcomes separately. The domain predicate and preliminary application checks alone still provide no concurrent booking guarantee. See the [persistence guide](persistence.md) for the scope of the adapter guarantee.

Deactivating a room does not cancel its existing bookings. Any policy to coordinate those independent aggregates requires a later explicit use case. Room time zones, opening hours, attendee counts, recurring bookings, and globally unique room names are outside the current rules.

## Validated rehydration

Room.Restore and Booking.Restore preserve stored Guid identities and lifecycle state. They enforce timeless invariants (non-empty identities, room name/capacity, valid interval/duration, and defined status) without generating replacement identities. Booking.Restore deliberately takes no current time: an existing historical booking does not become invalid merely because it is read later. New Booking.Create still applies its past-start rule and delegates common validation to Restore. Neither factory depends on EF or persistence attributes.
