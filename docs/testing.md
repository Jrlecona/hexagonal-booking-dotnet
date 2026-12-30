# Testing and validation

## Strategy

- Unit tests exercise Domain invariants/value equality and all six Application handlers without infrastructure. Fixed DateTimeOffset inputs and a narrow TimeProvider subclass keep behavior deterministic. Repository doubles assert consumed port contracts and cancellation propagation.
- Architecture tests inspect exact project references, package/framework-free core projects, core assembly dependencies, solution membership, and API source boundaries. These lightweight guards need the source tree and complement code review; their source checks are not a complete C# semantic analyzer.
- Persistence tests apply actual EF migrations to independent temporary file-backed SQLite databases. They verify constraints, historical/cancelled rehydration, tick-precision UTC mapping, server-side predicates, detached reads, cancellation, rollback, transaction ownership, and rejected writes with pending changes.
- HTTP tests use WebApplicationFactory, real scoped adapters/DbContexts, migrated temporary files, and deterministic time. They cover all six contracts, malformed/invalid inputs, timezone requirements, safe errors, contention, idempotency, and OpenAPI/environment behavior. No production repository is replaced by a fake.
- Database and HTTP concurrency tests synchronize independent writers and verify committed state through fresh contexts. Overlapping confirmed bookings cannot both succeed; adjacent/non-overlapping bookings can. Real held database locks distinguish bounded contention from conflicts. A test barrier coordinates attempt timing; database transactions provide the protection.

Each fixture owns and disposes its database and connections. Test setup overrides connection configuration before minimal-host composition. Do not substitute EF's in-memory provider for relational or concurrency behavior.

## Required checks

From the repository root:

```sh
dotnet restore HexagonalBooking.slnx
dotnet build HexagonalBooking.slnx --no-restore
dotnet test HexagonalBooking.slnx --no-build
dotnet format HexagonalBooking.slnx --verify-no-changes --no-restore
git diff --check
dotnet list HexagonalBooking.slnx package --vulnerable --include-transitive
```

For persistence-only or HTTP-only focused validation:

```sh
dotnet test tests/Booking.IntegrationTests --no-build --filter 'FullyQualifiedName~Persistence'
dotnet test tests/Booking.IntegrationTests --no-build --filter 'FullyQualifiedName~Http'
```

## Line and branch coverage

Both test projects use test-only Coverlet collector 10.1.1 and Microsoft.NET.Test.Sdk 18.5.1 with VSTest. These packages do not become production dependencies. See [Coverlet collector](https://www.nuget.org/packages/coverlet.collector/10.1.1) and [.NET coverage guidance](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-code-coverage).

Use a **new results directory for each run**; do not mix old reports/builds. Example:

```sh
dotnet build HexagonalBooking.slnx --no-restore
dotnet test HexagonalBooking.slnx --no-build --collect:'XPlat Code Coverage' --settings coverage.runsettings --results-directory artifacts/coverage-phase6
python3 tools/coverage_summary.py artifacts/coverage-phase6
```

Python 3 is optional reporting tooling, not a .NET application dependency. JSON and Cobertura files are emitted per test project. The helper unions line and branch hit identities across those reports; it does not average percentages or count production assemblies twice. Use reports from the same source/build. Do not run overlapping coverage/build processes against instrumented assemblies.

[coverage.runsettings](../coverage.runsettings) includes all four production assemblies and auto-properties, excludes test assemblies, generated EF migration/snapshot files, and obj-generated source. Coverage is of instrumentable source points reported by the tool, not every compiler-generated instruction. CLI-only design-time factory execution is validated separately and is not counted as test coverage. Raw reports/build output/databases are ignored and not committed. There is no artificial percentage gate.

Measured on 2026-12-29, SDK 10.0.404 / runtime 10.0.15, macOS ARM64, Debug build:

| Project | Lines covered / total | Line % | Branches covered / total | Branch % |
| --- | ---: | ---: | ---: | ---: |
| Booking.Domain | 81 / 81 | 100.00 | 22 / 22 | 100.00 |
| Booking.Application | 170 / 170 | 100.00 | 36 / 36 | 100.00 |
| Booking.Infrastructure | 188 / 203 | 92.61 | 28 / 30 | 93.33 |
| Booking.Api | 226 / 227 | 99.56 | 76 / 87 | 87.36 |

The 305 tests comprise 181 unit and 124 integration cases, zero failed/skipped. All 284 Phase 5 cases remain, with 11 architecture cases, three multi-path Accept-header error contract cases, and seven persistence write-boundary cases added. Tests were added for observable safety/contract behavior, not to force percentages upward.

Remaining gaps include design-time factory lines exercised by the separate CLI smoke check, uncommon protected-write contention catch paths, defensive unsupported error-code handling, and some HTTP parser/serialization/OpenAPI branches. Full measured core coverage does not prove all possible inputs or concurrent schedules. The concurrency suite is repeatable evidence for the selected SQLite strategy, not a formal proof, load test, or multi-host deployment certification.

## Clean source, migrations, and runtime

Phase 6 setup validation uses a clean source snapshot of the proposed working tree (tracked and nonignored new source files, excluding .git/bin/obj/databases), because the changes are intentionally uncommitted. It verifies source reproducibility on the installed SDK/NuGet cache; it is not a fresh-machine/offline dependency-installation claim. No Git checkout or commit is manufactured for validation.

From that clean tree, run restore, tool restore, build, tests, and formatting checks. Then target a new absolute database path using the [README setup commands](../README.md#run-locally). Apply migrations and run `dotnet ef migrations has-pending-model-changes --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure`. Never run schema checks against user data merely to test setup.

Start actual Kestrel in Development with that database. Verify health, OpenAPI's six operations, Swagger UI, HTTPS redirection, room creation/listing, booking/history/availability, overlap rejection, exact adjacency, repeated cancellation, filtered cancelled history, and restored availability. Verify persisted rows, foreign keys, and database integrity independently. The [API guide](api-usage.md) supplies reproducible requests. Integration tests also verify documentation is hidden in Production and startup does not migrate storage.

In this Phase 6 run, normal curl certificate validation succeeded; both default HTTP/2 and an explicit HTTP/1.1 complete workflow passed. A separate HTTP/1.1 run produced no TLS encryption failures in the host log. HTTP/2 connection closure did log SslStream encryption errors (inner Win32Exception 14, Bad address), reproducible even with a 200 /health request. This matches the symptoms reported in [upstream ASP.NET Core issue #56222](https://github.com/dotnet/aspnetcore/issues/56222); no runtime fix is claimed or protocol setting changed here. Treat it as an unresolved platform/runtime diagnostic limitation and revalidate on the intended deployment platform.

The first clean-snapshot invocation selected an older system SDK; explicitly selecting the installed dotnetup SDK 10.0.404 resolved setup without changing global.json. Approved execution outside the sandbox was used for hosting and .NET validation.

Local certificate trust can be unavailable: record whether the smoke client bypassed validation; never describe that as a verified trusted TLS deployment. Do not change system trust to make an automated check pass. Host binding and package restore may require approved execution outside the filesystem/network sandbox; record genuine blockers and unrun checks.

## Audit limits

The NuGet audit at this validation found no known vulnerable direct/transitive packages in the configured nuget.org feed. That is a point-in-time advisory result, not certification of runtime/OS security or absence of undisclosed vulnerabilities. Repeat it and review SDK/runtime servicing before deployment. Repository scans and manual review found no committed secrets, generated databases, or unnecessary runtime dependencies in the proposed change set. See [deployment](deployment.md) for security controls that remain unimplemented.
