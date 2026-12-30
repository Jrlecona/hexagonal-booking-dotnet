# SQLite persistence

Phase 4 implements Application-owned Room and Booking repository ports in Infrastructure. EF Core and SQLite dependencies remain outside Domain and Application. Phase 5 wires the handlers and adapters into the API while preserving health, HTTPS redirection, and development-only documentation. Normal startup still never migrates a database.

## Configuration and migrations

Run from the repository root with the SDK pinned in global.json:

```sh
dotnet restore HexagonalBooking.slnx
dotnet tool restore
dotnet ef database update --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure
dotnet ef migrations list --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure
dotnet ef migrations has-pending-model-changes --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure
```

The repository-local dotnet-tools.json pins dotnet-ef to 10.0.15, matching the EF Core SQLite/Design packages. The design-time BookingDbContextFactory reads BOOKING_CONNECTION_STRING, defaulting to `Data Source=booking.db`. Relative paths are resolved against the process working directory. The target directory must already exist. For an explicit target:

```sh
dotnet ef database update --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure --connection "Data Source=/absolute/path/booking.db;Foreign Keys=True;Default Timeout=2"
```

To generate a later schema change, use `dotnet ef migrations add DescriptiveName --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure --output-dir Persistence/Migrations`, review the SQL/schema consequences, and test on a clean database. Keep migrations and the snapshot in source control; never commit local .db files or SQLite journals. Use migrations, not EnsureCreated, for these databases. Run migrations as an explicit maintenance step, not automatically in a request or during API startup.

`services.AddBookingInfrastructure(connectionString)` registers scoped BookingDbContext, IRoomRepository/SqliteRoomRepository, and IBookingRepository/SqliteBookingRepository. It enables foreign keys and configures a finite two-second timeout for SQLite internal transaction commands and EF commands, overriding connection-string timeout values. It does not open/migrate a database or register business endpoints. HTTP composition now supplies ConnectionStrings:Booking through standard .NET configuration (environment key ConnectionStrings__Booking). Because API and EF tooling may use different working directories, prefer an absolute database path and pass the same connection string to dotnet-ef --connection; BOOKING_CONNECTION_STRING remains the separate design-time factory setting. A manually constructed DbContext must likewise enable foreign keys and finite command/connection timeouts; do not configure zero (unbounded) timeouts.

## Separate persistence models and rehydration

BookingDbContext maps only RoomRow and BookingRow using explicit IEntityTypeConfiguration implementations. Domain aggregates carry no EF attributes or navigation properties. PersistenceMapper explicitly translates both directions.

Room.Restore preserves Id, Name, Capacity, and activity. Booking.Restore preserves Id, RoomId, TimeRange, and status while validating timeless invariants. It deliberately applies no current-time check: historical confirmed/cancelled rows remain readable. Booking.Create still rejects a new past-start request and creates a Confirmed aggregate. No reflection or public property setters are used to bypass aggregate encapsulation.

Repositories read AsNoTracking and return newly rehydrated domain snapshots. Mutating a returned aggregate alone does not write to storage. Add methods save before reporting success; Booking UpdateAsync supports the implemented cancellation behavior only, updating status in SQL without tracking the domain instance. A failed cancellation therefore cannot leave an in-memory tracked Cancelled aggregate that would make a retry incorrectly skip persistence.

Repository writes reject an existing EF transaction or unrelated pending tracked changes. The protected booking operation owns its transaction boundary, and a room add owns its SaveChanges boundary; no generic Unit of Work or ambient request transaction is introduced. Each scoped DbContext is used by one operation at a time and must not be shared across concurrent tasks.

## Schema

| Table | Columns and constraints |
| --- | --- |
| Rooms | Id TEXT primary key (non-empty Guid); required nonblank Name TEXT; Capacity INTEGER greater than zero; IsActive INTEGER constrained to 0/1 |
| Bookings | Id TEXT primary key (non-empty Guid); required RoomId TEXT foreign key to Rooms with restricted deletion; StartUtcTicks/EndUtcTicks INTEGER; Status INTEGER constrained to Confirmed=0 or Cancelled=1 |
| __EFMigrationsHistory | EF-managed migration history |
| __EFMigrationsLock | EF-managed migration coordination; unrelated to runtime booking protection |

Booking CHECK constraints enforce representable UTC tick bounds, End after Start, and duration from 30 minutes through four hours inclusive. The room name constraint covers ordinary space/tab/newline-only names; Domain validation remains authoritative for the full .NET Unicode whitespace rules. Schema checks do not depend on the wall clock, so historical rows are legal.

The `(RoomId, StartUtcTicks)` index supports room history/date filtering. A partial `(RoomId, StartUtcTicks, EndUtcTicks)` index filtered to Status=0 supports confirmed-overlap lookups. No boundary-only unique index is claimed to prevent arbitrary interval overlap.

## UTC representation and query translation

Boundaries are stored as signed 64-bit INTEGER .NET UTC ticks (100 nanoseconds since 0001-01-01T00:00:00Z). Mapping uses DateTimeOffset.UtcTicks and reconstructs DateTimeOffset with zero offset. This preserves the exact UTC instant and tick precision; the original offset is intentionally not stored because Domain already normalizes it away. These are not Unix seconds/milliseconds or DateTimeOffset binary encodings.

Overlap detection translates into a SQL EXISTS query restricted to RoomId, Confirmed status, `StartUtcTicks < requestedEnd`, and `requestedStart < EndUtcTicks`. History filtering uses the same strict inequalities for all statuses; ordering by start/identity runs in SQL. There is no client-side booking scan and no comparison of SQLite DateTimeOffset text values. Adjacent ranges do not overlap, and cancelled rows never block a new confirmed booking.

## Authoritative booking insertion

The application retains its preliminary room/availability checks for early feedback. AddAsync now returns BookingCreationOutcome and performs the authoritative operation:

1. Open the scoped SQLite connection if necessary and start a Serializable, non-deferred transaction (`BEGIN IMMEDIATE`).
2. Acquire the database writer reservation before reading eligibility or overlap, so another protected writer cannot simultaneously pass the authoritative checks.
3. Re-read the room; return RoomNotFound or RoomInactive if eligibility changed.
4. For a Confirmed booking, execute the targeted confirmed-overlap query inside that same transaction. Return Conflict on overlap. A Cancelled row does not block and need not pass a confirmed-overlap check.
5. Insert and SaveChanges, observe cancellation, then commit. Only then return Created. Early rejection, cancellation before commit, or a technical exception disposes/rolls back the transaction. The adapter detaches its own persistence row and closes only a connection it opened.

SQLite serializes writers across connections/processes against the same database file. After a successful competing commit, the next protected writer sees the committed interval and rejects it; a non-overlapping/adjacent writer can then commit. There are no process-local locks, optimistic concurrency token assumptions, application retry loops, or separate check/insert transactions.

The guarantee applies to reservation writes through SqliteBookingRepository.AddAsync, not arbitrary direct SQL/DbContext inserts. Direct booking writes bypass the overlap rule and are unsupported outside controlled tests/migrations. There is no overlap trigger. Migration/backup operations and file access must be coordinated appropriately. A query result is still a snapshot rather than a reservation.

## Contention, cancellation, and technical failure

The protected add operation classifies only SQLite BUSY/LOCKED (primary codes 5/6) as Contended, which CreateBooking maps to StorageContention. That is distinct from Conflict/BookingConflict. Eligibility outcomes map to the existing room errors. Other exceptions, including key/constraint failures, propagate as technical errors. Phase 5 adds a narrow correction for other repository operations: SQLite BUSY/LOCKED faults become Application-owned StorageContentionException, while all other provider failures retain their existing behavior. API maps that fault to the existing StorageContention code/503. This changes no transaction, overlap, persistence, or domain rule and keeps provider types out of API.

Microsoft.Data.Sqlite retries busy/locked access internally up to its finite configured timeout. No additional retries are added here. The two-second bound is per provider command/transaction attempt, not a hard end-to-end request deadline. SQLite's async APIs perform synchronous database work: a CancellationToken cannot interrupt every native lock wait immediately. The adapter checks cancellation after acquisition and before commit, and on contention before returning a typed outcome; cancellation may therefore be observed after the bounded wait.

Every asynchronous repository operation receives the caller token. Cleanup and rollback run even when it is cancelled. A lost response or failure after an actual commit remains an ambiguous outcome and is not an exactly-once/idempotency-key guarantee. Cancellation after a committed UPDATE cannot undo that commit. Callers can safely re-read/retry the domain's idempotent cancellation; the adapter avoids dirty tracked domain state.

## Verification and limitations

Integration tests migrate isolated temporary file-backed databases and use real SQLite connections. They validate schema constraints/FKs/indexes, historical/cancelled mapping, exact UTC tick round trips, server-side predicates/order, adjacent intervals, cancellation persistence/idempotency, all port cancellation paths, and injected failure/cancellation after INSERT but before COMMIT. Fresh independent contexts verify persisted state. Failed cancellation is retried with the same repository scope to verify tracking recovery.

Concurrency tests synchronize the start of two independent connections/DbContexts, assert only one overlapping confirmed insertion commits, and verify stored rows. Non-overlapping/adjacent attempts both commit. A separately held immediate writer forces a bounded contention outcome and exercises cancellation while waiting. These are database locks, not safety supplied by the test start barrier.

SQLite remains a single-writer database; no throughput, cross-database, network-filesystem, distributed transaction, or disaster-recovery guarantees are implied. Business HTTP routes and runtime host registration are implemented in Phase 5. Authentication and deployment remain outside scope.

## HTTP integration verification

The HTTP suite uses isolated migrated SQLite files and the same infrastructure registration. ConnectionStrings:Booking is overridden before minimal-host composition (UseSetting in WebApplicationFactory); no repository is mocked. Scoped context/connection identities are recorded to verify concurrent requests use separate instances. Contention tests cover protected creation, room creation, cancellation, and reads. The read-contention case selects rollback-journal mode in its isolated test database because WAL intentionally permits reads during a writer transaction; production journal settings are not changed. The API usage guide documents the explicit initialization/run workflow.

## Phase 6 audit

Hardening revalidated the existing transaction and rollback strategy without changing schema, ports, or persistence behavior. Additional write-boundary tests verify that caller-owned transactions and pending tracked changes are preserved and rejected rather than silently flushed, and that cancellation updates reject unsupported state or missing rows. Query-plan inspection on a clean migrated database used IX_Bookings_Confirmed_Range for the confirmed EXISTS predicate and IX_Bookings_RoomId_StartUtcTicks for filtered history; ordering equal-start rows by identifier can require a temporary B-tree. No speculative index or precheck removal was justified. See [testing](testing.md) for measured coverage and [deployment](deployment.md) for operational limitations.
