# Deployment requirements and limitations

This repository is a local demonstration and architectural reference. It has no authentication or authorization: anyone who can reach it can create rooms/bookings, read their data, or cancel known bookings. **Do not expose it publicly as a production reservation service.** This guide records required future work; it does not implement a deployment, Docker, CI/CD, or cloud setup.

## Security before exposure

Define authentication, resource-level authorization, administrative responsibilities, and any tenancy boundaries with an explicit threat model. Define request/rate/body limits and abuse protection appropriate to the host. Collection/history queries are currently unpaginated; room names have no product-defined maximum. These are acceptable local MVP limitations, not production resource-exhaustion controls.

Use a supported, serviced .NET 10 runtime and compatible packages; repeat direct/transitive advisory audits and monitor security updates. Protect configuration outside source control through environment variables or an appropriate secret store. The default AllowedHosts=* is for local use; configure expected hostnames for the deployment. Restrict file and backup access even though a SQLite file path itself is not a password.

Terminate TLS deliberately. HTTPS redirection is enabled, but trusted proxy/forwarded-header handling, HSTS, certificates, and host routing require deployment-specific design. Configure only trusted proxies/networks before accepting forwarded headers; incorrect scheme handling can cause redirect loops or trust attacker-supplied metadata. Development profiles/certificates are not production settings. OpenAPI and Swagger are restricted to Development; do not run a public host with that environment.

## Storage and migrations

Use an absolute ConnectionStrings:Booking path (environment key ConnectionStrings__Booking) on a supported local persistent filesystem. The parent directory must exist and the service identity needs appropriate directory/file permissions. Do not place this SQLite database on an unverified network filesystem or assume multiple replicas have shared state. Separate database files are separate reservation systems.

Apply reviewed migrations explicitly with the pinned EF tool and the same target path as the host. Startup intentionally does not migrate or create business tables. Coordinate schema maintenance with writers, test migrations on a copy, and plan downtime/rollback as appropriate. Do not use EnsureCreated. Never delete migration locks or edit migration history without diagnosing the actual database state.

Define backups, retention, encryption/access controls, restoration drills, and recovery objectives. Copying a live SQLite file without a SQLite-consistent backup procedure can lose or corrupt state; account for journal/WAL files. No backup/restore automation is supplied.

## Reservation integrity and capacity

The supported booking repository reserves the SQLite writer with BEGIN IMMEDIATE before checking active-room eligibility and confirmed half-open overlaps, then inserts and commits in that operation. Independent callers using that path cannot both commit conflicting confirmed reservations. Arbitrary SQL/DbContext writes can bypass the overlap rule; access must be restricted. There is no database overlap trigger.

SQLite serializes writes database-wide. Two-second command/internal transaction waits and no extra retry loop bound individual provider contention attempts; they are not a whole-request deadline. Native synchronous waits can delay cancellation. Distinct StorageContention/503 means temporary lock pressure, not BookingConflict/409. No Retry-After promise or guaranteed retry completion is provided. Availability is advisory and can change immediately.

Plan realistic load/capacity tests, request deadlines, and any future provider migration based on actual requirements. No distributed transaction, cross-file reservation, high-availability, or network-filesystem guarantee is claimed. Responses lost after commit are ambiguous; durable idempotency keys are not implemented. Cancellation is idempotent, but booking creation is not an exactly-once protocol.

## Operations and diagnostics

/health is **process liveness**, independent of storage. A host with missing/unmigrated/unavailable business tables may still return Healthy. Design separate database-aware readiness before using health for traffic admission; do not quietly change its present meaning.

Unexpected exceptions are logged server-side with structured method, path, and traceId; responses remain sanitized even in Development. Application error logs do not add bodies or query strings, but server-side exception objects and framework/provider logs can contain implementation paths or other sensitive details. Restrict access, retention, export, and redaction; never enable EF sensitive-data logging in public operation. Trace identifiers correlate failures without exposing stacks to clients. Define monitoring, alerting, and incident response without assuming this demo includes them.

Validate clean setup, migrations/model consistency, safe error responses, contention, and real HTTP concurrency before each release. See [testing](testing.md) and [persistence](persistence.md). This phase creates documentation and review-ready changes only; it does not deploy, tag, or publish a release.

## Observed local runtime limitation

On the validation macOS ARM64 host with .NET/ASP.NET Core 10.0.15, curl HTTP/2 requests returned the expected responses but could trigger TLS connection-close logging errors in SslStream/Http2FrameWriter.WriteGoAwayAsync (Bad address). An HTTP/1.1 control workflow completed without those encryption errors. This matches [reported upstream symptoms](https://github.com/dotnet/aspnetcore/issues/56222); root-cause analysis/fixing the runtime is outside this application change. Logs are not suppressed and server protocol settings are unchanged. Revalidate target-platform TLS and runtime servicing before production; successful response checks do not certify transport diagnostics are clean.
