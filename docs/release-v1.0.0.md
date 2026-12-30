# Proposed v1.0.0 release summary

**Proposal only:** no Git tag or published release is created by Phase 6. Review and merge the change set before an explicitly authorized release action.

HexagonalBooking completes its six-phase local MVP: a .NET 10 meeting room booking API with a framework-independent core, explicit use cases, SQLite persistence, and tested concurrent booking integrity.

## Included

- Room and Booking independent aggregates, immutable UTC TimeRange, explicit factories/restoration, deterministic time, and idempotent cancellation.
- Six explicit CQRS-style handlers with application-owned outbound ports, DTO snapshots, and typed expected failures.
- Separate EF persistence models, constraints/indexes, lossless UTC tick mapping, explicit migrations, and immediate-transaction booking creation.
- Six HTTP operations, strict explicit-offset input, centralized JSON ProblemDetails regardless of Accept, bounded contention/503, Development-only Swagger/OpenAPI, and process liveness.
- Architecture regression guards, real SQLite/HTTP concurrency and rollback coverage, measured line/branch coverage, clean setup verification, and technical guides with architecture/flow/schema diagrams.

## Validation evidence

305 tests pass (181 unit, 124 integration), preserving all 284 previous tests. Build/format, dependency audits, clean database migration/model checks, and runtime workflow results are recorded in [the roadmap](roadmap.md) and [testing guide](testing.md). Domain/Application measured coverage is 100% of reported lines/branches; Infrastructure and API retain documented gaps. No known vulnerable direct/transitive NuGet packages were reported at the validation date.

## Limitations

This is a local portfolio/reference release, not a production-ready public reservation service. No authentication/authorization, pagination, durable creation idempotency keys, deployment automation, backup/restore automation, readiness monitoring, Docker, CI/CD, or frontend is included. SQLite is single-writer; protection requires the supported repository operation and local database configuration. Local validation also reproduced macOS HTTP/2 TLS connection-close error logs despite successful responses; HTTP/1.1 controls were clean. See [deployment requirements](deployment.md) before any wider exposure.

Future enhancements remain separate [roadmap work](roadmap.md#future-enhancements-outside-the-mvp). No post-MVP feature is started in this change.
