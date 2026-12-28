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

- [ ] Add compatible EF Core 10 and SQLite packages.
- [ ] Implement DbContext, mappings, and migrations outside Domain.
- [ ] Implement application-owned persistence ports.
- [ ] Define transactional and concurrent booking conflict behavior.
- [ ] Test persistence against isolated SQLite databases.

## Phase 5 — HTTP API & Integration

- [ ] Map room and booking use cases to Minimal API endpoints.
- [ ] Define request validation and consistent business-error ProblemDetails mapping.
- [ ] Register use cases and adapters in the API composition root.
- [ ] Document request and response contracts in OpenAPI.
- [ ] Add end-to-end HTTP integration tests for success, errors, and booking conflicts.

## Phase 6 — Hardening & Documentation

- [ ] Review configuration, error disclosure, logging, and cancellation behavior.
- [ ] Review transaction integrity and concurrency guarantees.
- [ ] Complete MVP examples, setup instructions, and ADR updates.
- [ ] Validate all MVP behavior and publish portfolio usage guidance.
- [ ] Define deployment requirements and known limitations.

## Future enhancements outside the MVP

- [ ] GitHub Actions restore/build/test pipeline.
- [ ] Authentication and authorization, with an explicit threat model.
- [ ] Deployment and optional Docker configuration.
- [ ] Pagination, filtering, and richer availability queries.
- [ ] Notifications and external calendar adapters.
- [ ] Observability and database-aware readiness checks.
- [ ] Alternative persistence adapters where justified.
- [ ] A separate frontend application.
