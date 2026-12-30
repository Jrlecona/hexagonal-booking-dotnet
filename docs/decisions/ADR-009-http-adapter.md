# ADR-009: Thin HTTP adapters, centralized ProblemDetails, and explicit database initialization

- Status: Accepted
- Date: 2026-12-29

## Context

Phase 5 must expose existing use cases without relocating business rules into endpoints or leaking domain/persistence objects. Transport validation must distinguish malformed input from business failures, timestamp parsing must not assume the server's local timezone, and database initialization must remain an intentional operation.

## Decision

- Use feature-based Rooms and Bookings route groups with six named Minimal API endpoints. Register six scoped handlers, scoped repositories/DbContext, and singleton TimeProvider.System in API composition. Inject handlers directly; forward request cancellation without service location or database access in endpoints.
- Use API-specific creation requests with required JSON fields and strict numbers. Require an ISO 8601 profile with full seconds, optional 1–7 fractional digits, and explicit Z or +/-HH:mm offsets in body/query timestamps. Parse invariantly and normalize to UTC. Reuse application DTOs for query responses, with enum names rather than numeric status values.
- Return 201 with an identifier body for creation, without invented Location routes. Return 204 for successful/repeated cancellation. Availability false remains a 200 query result. Preserve all domain, application, interval, filtering, and idempotency semantics.
- Map Validation to 400; room/booking absence to 404; inactive rooms/booking conflicts to 409; StorageContention to 503. Use an API-only UnexpectedError code for sanitized technical 500 responses and HttpError for generic routing errors. Preserve BadHttpRequestException statuses and explicitly mark 415 media-type failures as Validation. Include request trace identifiers. Enable ThrowOnBadRequest so binding failures pass through the central exception handler instead of producing empty responses. Use standard ProblemDetails support and safe messages even in Development.
- Make one small outbound fault refinement: known SQLite BUSY/LOCKED exceptions from non-creation operations become Application-owned StorageContentionException. The existing protected creation outcome stays unchanged. This lets the HTTP adapter consistently map temporary contention without importing SQLite/EF exception types. Cancellation and all other technical failures retain their behavior. Real held-lock tests cover room creation, cancellation, and reads in addition to atomic booking creation.
- Read ConnectionStrings:Booking through standard .NET configuration. Prefer an absolute path, passing the same connection string explicitly to migration tooling. Registering infrastructure never opens or migrates a database. Apply migrations automatically only in isolated test setup; normal users initialize explicitly with the pinned EF tool.
- Preserve /health liveness, HTTPS redirection, and Development-only OpenAPI/Swagger. Document all six operations, contracts, expected statuses, error codes, and timestamp requirements. Introduce no auth, API versioning framework, new packages, or business-layer dispatch infrastructure.

## Consequences

HTTP concerns remain in API and core dependencies still point inward. Clients receive stable success/error contracts and UTC semantics without local-time guessing or precision truncation. Explicit migrations prevent hidden schema writes at startup; an unmigrated database can still serve health but business access fails safely with 500 until initialized. Creation responses have no per-resource GET route to reference, so clients use the existing collection/history queries.

The outbound contention refinement is deliberately narrow and tested against real SQLite; it does not change isolation, transaction ownership, lock timeouts, or reservation integrity. Native waits can still delay cancellation, and queries remain snapshots. The API is unauthenticated and Phase 6 hardening is pending. HTTP tests replace only time/configuration and use real adapters with independent scopes/connections for concurrent requests.

## References

[ASP.NET Core API error handling and binding failures](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0), [OpenAPI customization](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/customize-openapi?view=aspnetcore-10.0).

## Phase 6 follow-up

Hardening found that the default ProblemDetails writer could fall back to plain text or omit extensions for non-JSON Accept headers. [ADR-010](ADR-010-consistent-error-contract.md) establishes an unconditional JSON error policy and regression coverage without changing success contracts or business status mappings. Phase 6 completes the MVP audit; production security and deployment remain separate work. The original Phase 5 context above is historical.
