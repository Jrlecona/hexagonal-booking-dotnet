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

- [ ] Define room and booking concepts, aggregate boundaries, and identifiers.
- [ ] Define time interval rules and booking lifecycle with explicit invariants.
- [ ] Implement encapsulated entities and value objects.
- [ ] Unit test valid and invalid domain behavior, including time boundaries.
- [ ] Document business assumptions and concurrency requirements.

## Phase 3 — Application Use Cases

- [ ] Define explicit room and booking command/query contracts.
- [ ] Implement use cases without MediatR.
- [ ] Introduce only the outbound ports required by those use cases.
- [ ] Define failure results and cancellation behavior.
- [ ] Unit test orchestration, rejected operations, and port interactions.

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
