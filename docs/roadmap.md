# Development roadmap

Only implemented and validated work is checked. Phases 1–6 define the MVP; enhancements below are separate.

## Phase 1 — Foundation & Architecture

- [x] Create the six-project .NET 10 solution and validate reference directions.
- [x] Configure shared nullable, implicit using, formatting, SDK, and ignore settings.
- [x] Configure Minimal APIs, built-in DI, ProblemDetails, and HTTPS redirection.
- [x] Provide process liveness at `/health` without business endpoints.
- [x] Expose OpenAPI and Swagger UI only in Development.
- [x] Add and run integration smoke tests; remove sample functionality.
- [x] Document architecture, roadmap, initial ADRs, and agent development rules.
- [x] Restore, build, test, and verify actual API startup and health/documentation routes.

Validated on 2026-12-28 with SDK 10.0.404 and runtime 10.0.15:

- Solution membership and all six projects' direct reference sets match the architecture rules; Domain has no package/framework references.
- `dotnet restore HexagonalBooking.slnx` succeeded.
- `dotnet build HexagonalBooking.slnx --no-restore` succeeded with zero warnings and errors.
- `dotnet test HexagonalBooking.slnx --no-build` passed all seven integration cases. The empty unit-test project reports no tests, as expected before Phase 2.
- `dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore` passed.
- Actual Kestrel startup succeeded using the HTTPS launch profile. `/health`, `/openapi/v1.json`, `/swagger/index.html`, and `/swagger/index.js` returned HTTP 200 over HTTPS. HTTP `/health` returned 307 with the expected HTTPS location.
- The local development certificate exists but is not trusted. The local HTTPS smoke client skipped certificate verification; normal local usage requires `dotnet dev-certs https --trust`. No certificate trust settings were changed.
- The sandbox blocked real network hosting/access; the Kestrel smoke checks succeeded with approved execution outside the sandbox. Integration tests ran successfully in-process.
- The smoke host was stopped after validation. No commit or push was performed.

## Phase 2 — Domain Modeling

- [x] Define room and booking concepts, aggregate boundaries, and identifiers.
- [x] Define time interval rules and booking lifecycle with explicit invariants.
- [x] Implement encapsulated entities and value objects.
- [x] Unit test valid and invalid domain behavior, including time boundaries.
- [x] Document business assumptions and concurrency requirements.

Validated on 2026-12-28 with SDK 10.0.404:

- Implemented independent Room and Booking aggregates with Guid identities, private constructors, explicit factories, and controlled lifecycle transitions; BookingStatus contains Confirmed and Cancelled.
- Implemented immutable TimeRange values with UTC normalization, boundary-based equality, and half-open overlap detection. Booking creation accepts currentTime explicitly and enforces start and inclusive duration rules.
- `dotnet restore HexagonalBooking.slnx` succeeded.
- `dotnet build HexagonalBooking.slnx --no-restore` succeeded with zero warnings and errors.
- `dotnet test HexagonalBooking.slnx --no-build` passed 58 domain tests and all seven existing API integration tests (65 total, none failed or skipped).
- `dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore` and `git diff --check` passed.
- Verified all six project reference sets, absence of Domain package/framework references and direct wall-clock reads, and resolution of local documentation links.
- Phase 1 API, integration tests, Application, Infrastructure, and build/package configuration remain unchanged. No new business endpoints or dependencies were introduced.
- Documented assumptions and deferred application/persistence responsibilities in [the domain guide](domain-model.md), [architecture](architecture.md), and [ADR-004](decisions/ADR-004-domain-model.md). Room existence, active-room eligibility, cross-aggregate availability/conflicts, and concurrent reservation protection remain for Phases 3–4.
- No commit or push was performed.

## Phase 3 — Application Use Cases

- [x] Define explicit room and booking command/query contracts.
- [x] Implement use cases without MediatR.
- [x] Introduce only the outbound ports required by those use cases.
- [x] Define failure results and cancellation behavior.
- [x] Unit test orchestration, rejected operations, and port interactions.

Validated on 2026-12-28 with SDK 10.0.404:

- Implemented CreateRoom, CreateBooking, CancelBooking, GetRooms, GetBookingsByRoom, and CheckRoomAvailability with explicit command/query records and concrete asynchronous handlers.
- Added only the consumed application-owned room/booking repository operations, including targeted confirmed-overlap detection and filtered booking history. No production adapter or new dependency was introduced.
- Added DTO snapshots, typed business results/errors, built-in TimeProvider orchestration, and CancellationToken propagation. Documented query interval/filter semantics and expected error precedence.
- `dotnet restore HexagonalBooking.slnx` succeeded.
- `dotnet build HexagonalBooking.slnx --no-restore` succeeded with zero warnings and errors.
- `dotnet test HexagonalBooking.slnx --no-build` passed 92 application tests, all 58 existing domain tests, and all seven API integration tests (157 total, none failed or skipped).
- `dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore` and `git diff --check` passed.
- Verified all six reference sets, no framework/package references in Domain or Application, no direct wall-clock reads in Application, and valid local documentation links.
- Existing Domain, API, Infrastructure, domain/integration tests, project files, and shared build configuration remain unchanged. Business HTTP endpoints and production handler registration remain for later phases.
- Sandboxed restore/build processes stalled; they were stopped, and all required validation commands completed successfully with approved execution outside the sandbox.
- Updated architecture, README, and domain guidance; documented contracts and deferred concurrency enforcement in the [application guide](application-use-cases.md) and [ADR-005](decisions/ADR-005-application-use-cases.md).
- Application availability checks are advisory under concurrency. Transactional reservation protection, actual adapter contract tests, and database behavior remain for Phase 4. No Phase 4 implementation, commit, push, or merge was performed.

## Phase 4 — Infrastructure & Persistence

- [x] Add compatible EF Core 10 and SQLite packages.
- [x] Implement DbContext, mappings, and migrations outside Domain.
- [x] Implement application-owned persistence ports.
- [x] Define transactional and concurrent booking conflict behavior.
- [x] Test persistence against isolated SQLite databases.

Validated on 2026-12-28 with SDK 10.0.404 and EF Core/dotnet-ef 10.0.15:

- Implemented separate RoomRow/BookingRow persistence entities, explicit EF configurations, validated Domain Restore factories, and explicit mapping. Historical/cancelled bookings retain identity and UTC tick precision without reapplying new-booking time rules.
- Implemented BookingDbContext, room/booking adapters, scoped infrastructure DI registration, a design-time factory, pinned local EF tooling, and the initial migration/model snapshot.
- Added keys, required fields, restrictive room foreign keys, state/time/duration CHECK constraints, a room-history index, and a partial confirmed-overlap index. UTC DateTimeOffset boundaries persist as lossless INTEGER UTC ticks for native SQL comparison/order.
- Refined booking AddAsync to return BookingCreationOutcome. The authoritative room/status/overlap check and insert/commit share an immediate SQLite write transaction. CreateBooking distinguishes real conflict, changed room eligibility, and bounded contention; unexpected technical failures/cancellation still propagate.
- `dotnet restore HexagonalBooking.slnx` succeeded.
- `dotnet build HexagonalBooking.slnx --no-restore` succeeded with zero warnings/errors.
- `dotnet test HexagonalBooking.slnx --no-build` passed 170 unit tests and 54 integration tests (224 total, none failed/skipped). All 157 original test cases are preserved, with 20 new unit cases and 47 new SQLite integration cases.
- `dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore` and `git diff --check` passed.
- Applied the migration with dotnet-ef to a clean temporary file-backed database; no pending model changes were reported. Integration tests also apply real migrations to every isolated database.
- SQLite tests verify mapping, historical/cancelled state, exact timestamp round trips, SQL overlap/history filtering, schema constraints/FKs/indexes, cancellation persistence/idempotency, pre-cancelled port operations, failed-update recovery, rollback after INSERT before COMMIT, and duplicate-key failure classification.
- Independent-connection/DbContext races verify only one overlapping confirmed booking commits and both non-overlapping/adjacent bookings commit. A held immediate writer verifies finite contention handling and cancellation after bounded provider waits. Fresh contexts verify persisted outcomes.
- Domain and Application retain no framework/package dependencies; the API source and its seven smoke tests remain unchanged. No business endpoints, automatic runtime migrations, authentication, deployment, Docker, or CI/CD were added.
- Documented schema/configuration/tool commands and guarantee limits in [persistence](persistence.md), and decisions in ADRs [006](decisions/ADR-006-persistence-models.md), [007](decisions/ADR-007-sqlite-timestamps.md), and [008](decisions/ADR-008-atomic-booking-writes.md).
- Supported reservation writes must use the protected repository path. Direct SQL/DbContext inserts bypass overlap protection. SQLite remains single-writer; finite native waits may delay cancellation, and failures after commit can be ambiguous.
- No commit, push, merge, or Phase 5 implementation was performed.

## Phase 5 — HTTP API & Integration

- [x] Map room and booking use cases to Minimal API endpoints.
- [x] Define request validation and consistent business-error ProblemDetails mapping.
- [x] Register use cases and adapters in the API composition root.
- [x] Document request and response contracts in OpenAPI.
- [x] Add end-to-end HTTP integration tests for success, errors, and booking conflicts.

Validated on 2026-12-29 with SDK 10.0.404:

- Exposed CreateRoom, GetRooms, CreateBooking, CancelBooking, GetBookingsByRoom, and CheckRoomAvailability through feature-based Minimal API route groups. Endpoint functions map HTTP contracts/results and pass CancellationToken to existing handlers without service location or database access.
- Registered the six scoped handlers, singleton TimeProvider.System, and existing scoped infrastructure adapters/DbContext. ConnectionStrings:Booking uses standard .NET configuration; normal startup never runs migrations. Health, HTTPS redirection, and development-only Swagger/OpenAPI remain intact.
- Added required API request contracts, strict JSON numbers, shared explicit-offset timestamp parsing/conversion, readable status enums, 201 identifier responses without invented Location URLs, and empty 204 idempotent cancellation responses.
- Centralized business error mapping to 400/404/409/503 ProblemDetails, binding/media-type validation to 400/415, and sanitized 500 errors with trace identifiers. Unavailable occupancy queries remain successful 200 responses.
- Made one small justified outbound correction: non-creation SQLite busy/locked faults now become Application-owned StorageContentionException for consistent HTTP 503 mapping. Protected creation still returns its existing typed outcome. Domain, existing use cases/results, transaction/overlap rules, schema, migrations, and package references remain unchanged.
- Documented all six OpenAPI operations with names, summaries, tags, parameters, bodies, success/error schemas, required availability bounds, enum names, and problem code/trace extensions.
- `dotnet restore HexagonalBooking.slnx` succeeded.
- `dotnet build HexagonalBooking.slnx --no-restore` succeeded with zero warnings/errors.
- `dotnet test HexagonalBooking.slnx --no-build` passed 170 unit and 114 integration tests (284 total, none failed/skipped), preserving all 224 original cases and adding 60 HTTP cases.
- `dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore` and `git diff --check` passed.
- HTTP tests use migrated temporary file-backed SQLite databases, deterministic time, and real adapters. They cover the complete workflow, validation, missing/inactive resources, date filtering, status/UTC serialization, safe errors, held-lock contention, and independent concurrent scopes/contexts/connections with persisted-state verification. Startup tests verify no automatic database creation/migration, including Development-safe technical errors.
- Applied migrations explicitly to an isolated local SQLite file and started real Kestrel on HTTPS 7095/HTTP 5095. Verified health, all six OpenAPI operations, Swagger UI, room/booking creation/listing, unavailable availability, overlap rejection, adjacent creation, repeated cancellation, cancelled history filtering, restored availability, timestamp rejection, HTTP 307, persisted state, database integrity, and foreign keys.
- The live HTTPS smoke client skipped local certificate verification without changing system certificate trust. No other environmental blocker remains; the smoke host was stopped and temporary smoke data removed after validation.
- Updated README, architecture, application/persistence guides, IDE HTTP examples, and relevant ADR follow-ups; added the [API usage guide](api-usage.md) and [ADR-009](decisions/ADR-009-http-adapter.md).
- No authentication, frontend, Docker, CI/CD, versioning framework, new dependency, commit, push, merge, or Phase 6 implementation was introduced.

## Phase 6 — Hardening & Documentation

- [x] Review configuration, error disclosure, logging, and cancellation behavior.
- [x] Review transaction integrity and concurrency guarantees.
- [x] Complete MVP examples, setup instructions, and ADR updates.
- [x] Validate all MVP behavior and provide portfolio usage guidance.
- [x] Define deployment requirements and known limitations.

Validated on 2026-12-29 with SDK 10.0.404 / runtime 10.0.15, macOS ARM64:

- Audited all six project reference sets, complete production code, application-owned ports/results, DI lifetimes, tests, configuration, guides, and ADRs. Core boundaries, six use cases, public success contracts, transaction ownership, cancellation, and explicit migrations remain intact. No broad refactor, runtime dependency, schema change, or product feature was justified.
- **Medium, corrected:** non-JSON Accept headers could produce plain-text routing errors or omit ProblemDetails extensions. Added one API-owned JSON writer, preserving safe messages/status mappings, and regression tests across routing, binding, business, contention, and technical failures. [ADR-010](decisions/ADR-010-consistent-error-contract.md) records the deliberate JSON-only error policy; ADR-009 retains its historical context.
- Added structured method/path/traceId context to unexpected-exception logs without adding request bodies/query strings. Server logs still require access control and redaction policies.
- **Low, corrected:** architecture rules had no automated guard and coverage was unmeasured. Added 11 lightweight architecture cases and test-only Coverlet tooling with reproducible line/branch aggregation. Added seven persistence write-boundary cases for caller transactions, pending changes, and invalid/missing cancellation updates; no trivial coverage-only cases were added.
- `dotnet restore HexagonalBooking.slnx` succeeded.
- `dotnet build HexagonalBooking.slnx --no-restore` succeeded with zero warnings/errors.
- `dotnet test HexagonalBooking.slnx --no-build` passed **305 tests: 181 unit and 124 integration**, zero failed/skipped, preserving all 284 Phase 5 cases.
- `dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore` and `git diff --check` passed.
- Coverlet line/branch coverage: Domain 100%/100%, Application 100%/100%, Infrastructure 92.61%/93.33%, API 99.56%/87.36%. Generated migrations/obj and tests are excluded; production auto-properties are included. Counts, reproduction commands, and remaining gaps are in [testing](testing.md). CLI-only factory execution is validated separately, not claimed as covered by tests.
- Repeated direct/transitive NuGet advisory audit against nuget.org reported no known vulnerable packages. Reviewed all tracked/nonignored candidate files for unrelated changes, credentials, generated databases/artifacts, and unnecessary dependencies; none found. This is not runtime/OS security certification. Test SDK/collector updates are test-only; production packages are unchanged.
- Created a clean source snapshot of the proposed uncommitted change set, excluding Git/build outputs/databases. Restore, local tool restore, build, all 305 tests, and format verification succeeded there. This validates source setup on the installed SDK/cache, not an unseen fresh machine. Its first invocation selected an older system SDK; selecting the installed 10.0.404 dotnetup SDK resolved that without changing global.json.
- Applied the initial migration to a new temporary file-backed database and verified no pending model changes. Existing relational tests revalidated independent overlapping/non-overlapping writers, persisted state, finite contention, and rollback. EXPLAIN QUERY PLAN used the confirmed covering index for overlap and room/start index for history; the final identifier sort can use a temporary B-tree. No speculative index/query change was made.
- Actual Kestrel on HTTPS 7096/HTTP 5096 passed normal certificate validation, health, HTTP 307, Swagger UI/assets, six OpenAPI operations, complete booking/cancellation/history/availability workflow, non-JSON Accept errors, overlap/adjacency, independent HTTP writer races, and held-lock 503. Independent SQLite inspection confirmed expected rows, no confirmed overlaps, database integrity, and foreign keys. An HTTP/1.1 control repeated the complete workflow successfully.
- **Medium, unresolved platform/runtime concern:** HTTP/2 clients received expected responses but connection closure logged SslStream/Http2FrameWriter encryption errors (Bad address), reproducible on a simple 200 health request. HTTP/1.1 controls had no encryption errors. Symptoms match [upstream issue #56222](https://github.com/dotnet/aspnetcore/issues/56222); no runtime fix, suppressed logging, or server protocol restriction is claimed. Revalidate on the intended deployment platform. See [runtime evidence](testing.md#clean-source-migrations-and-runtime).
- Reworked README with architecture/booking-flow/schema diagrams, practical setup, decisions/trade-offs, and completed scope. Added [testing](testing.md), [deployment requirements](deployment.md), and [proposed v1.0.0 notes](release-v1.0.0.md). Checked local documentation paths and command accuracy. Updated stale AGENTS overview/test descriptions while preserving its development and Git rules.
- MVP is ready for local demonstration and code review with the documented runtime caveat. Public production use remains blocked by absent authentication/authorization and deployment/operational requirements. Availability is a snapshot; SQLite is single-writer; direct writes bypass overlap protection; post-commit ambiguity and delayed native-wait cancellation remain documented.
- Approved execution outside the sandbox was used for .NET/hosting checks. Temporary hosts were stopped. The user-authorized rebase onto merged main completed before implementation; no commit, push, merge, tag, release, deployment, or post-MVP work was performed.

## Future enhancements outside the MVP

- [ ] GitHub Actions restore/build/test pipeline.
- [ ] Authentication and authorization, with an explicit threat model.
- [ ] Deployment and optional Docker configuration.
- [ ] Pagination, filtering, and richer availability queries.
- [ ] Notifications and external calendar adapters.
- [ ] Observability and database-aware readiness checks.
- [ ] Alternative persistence adapters where justified.
- [ ] A separate frontend application.
