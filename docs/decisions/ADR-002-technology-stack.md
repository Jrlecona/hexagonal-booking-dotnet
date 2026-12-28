# ADR-002: Selection of .NET 10, EF Core, and SQLite

- Status: Accepted
- Date: 2026-12-28

## Context

The project needs a supported .NET platform, a lightweight HTTP host, relational persistence suitable for local learning, and a repeatable test setup without operating a database server.

## Decision

Target .NET 10 LTS and use ASP.NET Core Minimal APIs with built-in dependency injection. Select EF Core 10 and SQLite for the persistence phase. Keep all EF mappings, DbContext, migrations, and provider dependencies in Infrastructure. Pin the SDK to 10.0.404 with patch roll-forward within the feature band; update the pin deliberately as SDK maintenance requires.

Use built-in OpenAPI generation and the standalone Swashbuckle Swagger UI package for development documentation. Use xUnit with the .NET test SDK and Microsoft.AspNetCore.Mvc.Testing for integration tests. Pin stable package versions and align Microsoft ASP.NET Core packages with the .NET 10 runtime line. EF Core and SQLite packages are deliberately deferred until Phase 4.

## Consequences

Local development and future relational integration tests require no external database service. SQLite has provider-specific concurrency and schema limitations that must shape persistence tests and booking conflict handling. A future database change will require adapter and migration review. The SDK pin makes builds repeatable but requires the specified feature band. Dependency updates need restore, build, and behavioral validation.

## Phase 4 implementation

Infrastructure now implements the SQLite ports, migrations, separate persistence entities, and atomic booking creation. Domain gains validated Restore factories without framework dependencies. The refined booking write contract distinguishes authoritative conflicts, room eligibility failures, and bounded storage contention. See ADRs [006](ADR-006-persistence-models.md), [007](ADR-007-sqlite-timestamps.md), and [008](ADR-008-atomic-booking-writes.md) for the persistence and transaction decisions. Earlier phase descriptions above remain historical context.
