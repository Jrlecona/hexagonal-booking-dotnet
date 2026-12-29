# Application use cases

Phase 3 implements explicit inbound application ports. Phase 4 connects outbound ports to SQLite adapters; Phase 5 adds the HTTP adapter without moving orchestration into endpoints. Handlers are concrete classes with a public asynchronous HandleAsync method. Request contracts are immutable command/query records, organized under Rooms and Bookings. [ADR-005](decisions/ADR-005-application-use-cases.md) records these decisions.

## Inbound contracts

Every handler accepts its matching request and an optional CancellationToken. All return Task<Result<T>>. The table names T; all result types belong to Application or are built-in identifiers/collections.

| Feature | Request | Successful value | Behavior |
| --- | --- | --- | --- |
| Rooms/CreateRoom | CreateRoomCommand(Name, Capacity) | Guid | Domain-validated active room, persisted once |
| Bookings/CreateBooking | CreateBookingCommand(RoomId, Start, End) | Guid | Domain validation, existing active room, confirmed-overlap check, then persist |
| Bookings/CancelBooking | CancelBookingCommand(BookingId) | BookingDto | Cancel once; repeated cancellation succeeds without another update |
| Rooms/GetRooms | GetRoomsQuery() | IReadOnlyList<RoomDto> | All rooms, including inactive rooms; empty list is success |
| Bookings/GetBookingsByRoom | GetBookingsByRoomQuery(RoomId, Start?, End?) | IReadOnlyList<BookingDto> | Existing room's history, optionally filtered by overlap |
| Rooms/CheckRoomAvailability | CheckRoomAvailabilityQuery(RoomId, Start, End) | RoomAvailabilityDto | Existing active room's occupancy for a valid interval |

RoomDto contains Id, Name, Capacity, and IsActive. BookingDto contains Id, RoomId, Start, End, and BookingStatus. RoomAvailabilityDto contains RoomId, normalized Start/End, and IsAvailable. DTOs are value snapshots, so subsequent aggregate mutations do not change previous query results. No inbound result exposes a domain entity.

GetRooms sorts by Name using ordinal comparison, then Id. Booking history sorts by UTC Start, then Id. Results are not paginated in this phase.

## Creation and cancellation

CreateRoom delegates all name/capacity validation to Room.Create. CreateBooking samples the injected built-in TimeProvider.GetUtcNow once per invocation, creates a normalized TimeRange, and calls Booking.Create with that current instant. Existing domain rules therefore enforce non-empty RoomId, start at or after now, ordered endpoints, and an inclusive duration of 30 minutes through 4 hours. Time is evaluated at invocation, not repeatedly during I/O; no storage commit-time guarantee is implied.

Invalid command values fail before repository I/O. For valid values, CreateBooking retrieves the room, rejects a missing or inactive room, and calls HasOverlappingConfirmedBookingAsync before AddAsync. It never loads booking history to test availability. A preliminary conflict returns BookingConflict without attempting a write. Phase 4 AddAsync repeats authoritative room/status and overlap checks atomically with insertion. Its typed outcome is mapped to BookingConflict, RoomNotFound, RoomInactive, or StorageContention; only Created produces success. A passing preliminary check never overrides a write rejection.

CancelBooking validates its identifier and loads only the booking. It does not require an active or existing room, and the domain has no cancellation deadline. A Confirmed booking is cancelled and UpdateAsync is awaited. An already Cancelled booking returns its DTO without another write. Missing bookings return BookingNotFound. This preserves domain idempotency without assuming that repeated requests are concurrent-safe.

## Interval and history semantics

All comparisons use absolute DateTimeOffset instants; TimeRange normalizes boundaries to UTC. Intervals are half-open: `[Start, End)`. An overlap exists exactly when `existing.Start < requested.End && requested.Start < existing.End`. Exact adjacency is permitted; partial overlaps and containment count as overlaps.

Availability is an occupancy query, not a promise that CreateBooking will accept a request. It requires a non-empty RoomId and a strictly increasing interval, checks room existence and active status, and returns IsAvailable false for a confirmed overlap. Missing/inactive rooms produce typed failures, rather than conflating them with a booking conflict. Historical intervals and positive durations outside booking duration limits are allowed for queries; only creation enforces future-start and 30-minute/4-hour rules. Availability ignores cancelled bookings and bookings for other rooms.

GetBookingsByRoom accepts either both Start and End or neither. A partial filter or End at/before Start returns Validation. Neither boundary means all history. Both mean include any booking that overlaps `[Start, End)`, not just bookings starting inside it or fully contained by it. Adjacent intervals are excluded. Filtering happens through the repository port so a later adapter can apply it in storage. History includes Confirmed and Cancelled bookings and is readable for inactive rooms. It rejects a missing room and returns an empty list for an existing room with no matching bookings. Historical ranges and any positive range length are valid.

## Outbound ports and persistence boundaries

Application owns IRoomRepository and IBookingRepository next to the features that consume them. Domain owns neither interface and has no dependency on storage. Infrastructure implements these ports with EF Core/SQLite in Phase 4.

| Port | Required operation | Contract |
| --- | --- | --- |
| IRoomRepository | GetByIdAsync | Aggregate or null for the requested identifier |
| IRoomRepository | GetAllAsync | All rooms, including inactive rooms |
| IRoomRepository | AddAsync | Persist one new room before returning successfully |
| IBookingRepository | GetByIdAsync | Aggregate or null for the requested identifier |
| IBookingRepository | AddAsync | Return BookingCreationOutcome: atomically recheck eligibility/overlap and commit before Created; otherwise Conflict, RoomNotFound, RoomInactive, or Contended |
| IBookingRepository | UpdateAsync | Persist the loaded booking's changed state before returning successfully |
| IBookingRepository | HasOverlappingConfirmedBookingAsync | Targeted existence check restricted to RoomId, Confirmed status, and strict half-open overlap |
| IBookingRepository | GetByRoomAsync | Only the requested room, all statuses, with optional half-open overlap filter |

Every operation requires a CancellationToken. Read methods return aggregates for internal orchestration and mapping; handlers expose DTOs. Adapters must honor the exact UTC, room, status, and interval predicates. Add/Update encapsulate the write/save boundary, so this phase needs no generic repository, SaveChanges port, or unit-of-work framework. An adapter must not return a successful write while changes remain merely queued in memory. SqliteBookingRepository owns the immediate transaction; repository writes require no ambient transaction or pending tracked changes. UpdateAsync supports cancellation only and persists no other booking mutations.

## Results, failures, and cancellation

Result<T> is a small success-or-failure type with a read-only IsSuccess flag, an optional ApplicationError, and a Value available only on success. Factories reject null values/errors. Reading Value on failure throws InvalidOperationException, which is a caller programming error. There are no implicit conversions, result dispatchers, or HTTP status codes.

| ErrorCode | Meaning |
| --- | --- |
| Validation | Invalid command/query values, including domain factory argument validation |
| RoomNotFound | A valid room identifier has no matching room |
| RoomInactive | Creation or availability requires an active room |
| BookingNotFound | A valid booking identifier has no matching booking |
| BookingConflict | Preliminary or authoritative write check found an overlapping confirmed booking |
| StorageContention | The protected write could not acquire/complete SQLite access within configured finite waits |

Domain continues to throw argument exceptions. Handlers convert those exceptions only around the relevant factory invocation into Validation results, preserving the domain validation message without serializing stack traces. Identifier and optional-filter shape errors are validated in Application. Error precedence is input validation, room lookup/status, then overlap; CancelBooking uses identifier validation before its booking lookup. No HTTP error mapping is introduced into Application; the API adapter owns it.

During protected booking insertion, known SQLite busy/locked conditions become a typed Contended outcome, mapped to StorageContention. Other repository operations now normalize known busy/locked faults into the provider-independent StorageContentionException, allowing the HTTP adapter to map them to 503. Other unexpected repository/clock exceptions propagate; cancellation remains OperationCanceledException rather than a business error. Null request objects are programmer errors and throw ArgumentNullException. Handlers reject already-cancelled tokens before doing work and pass the same token to every repository operation. CreateBooking checks cancellation again before its write, and CancelBooking checks before mutating a confirmed booking. Adapters must observe tokens during I/O. A cancellation or failed write is not a successful result and does not imply transactional rollback of already completed I/O; the SQLite adapter uses detached snapshots and transaction rollback to avoid poisoning subsequent reads after failed writes. Cancellation during a synchronous SQLite lock wait may be observed only after its finite provider timeout.

## Concurrency limits

The overlap check and subsequent insertion are separate application operations. Two concurrent requests may both observe availability before either writes. An active-room check can likewise become stale. These checks improve normal business feedback but do not enforce storage-level invariants. Phase 4 now performs authoritative checks and insertion under the same immediate SQLite writer transaction, tested with independent connections. A stale preliminary check is safe because the protected write rechecks. See the [persistence guide](persistence.md). Test doubles are not proof of database correctness or locking behavior.

Phase 4 adds the production SQLite adapters, EF packages, configuration extension, and migrations in Infrastructure. Phase 5 registers the handlers/adapters in the API composition root and exposes all six use cases through HTTP. No authentication or frontend functionality is introduced. HTTP status/schema concerns remain exclusively in API; see the [API guide](api-usage.md).

## Test strategy

Application tests use small test-only repository doubles with call/argument/token recording and a deterministic TimeProvider subclass. They exercise each handler directly, including validation short-circuits, no-write failure paths, ordered DTO snapshots, range filtering, confirmed/cancelled and adjacent/overlapping bookings, idempotency, cancellation before work and before writes, and unexpected read/write/clock failures. Existing domain and API integration suites remain unchanged. Real SQLite integration tests independently validate the outbound contracts, storage constraints, rollback, and concurrency protection. Additional application tests cover authoritative write outcomes and delayed write completion/failure.
