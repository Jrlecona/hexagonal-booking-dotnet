# ADR-010: JSON ProblemDetails independent of Accept negotiation

- Status: Accepted
- Date: 2026-12-29

## Context

The Phase 6 audit reproduced a contract gap: with Accept: text/plain or application/xml, the default ProblemDetails writer could decline errors. Routing errors fell back to plain text, while some binding/technical errors lost shared extensions. Clients could not consistently correlate failures using code and traceId.

## Decision

Register a small API-owned IProblemDetailsWriter before AddProblemDetails. It accepts every ProblemDetails context and writes application/problem+json using the request cancellation token. It fills missing status/title/type and invokes the existing shared customization for code, traceId, and path-only instance. Preserve existing safe messages and HTTP mappings. Error responses deliberately ignore Accept; success representations are unchanged.

Log unexpected exceptions with structured method, path, and trace identifier. Do not add request bodies, query strings, or connection strings to application logs. Keep exception details server-side; deployment must restrict and protect those logs.

## Consequences

Routing, binding, business, contention, and technical errors share a documented JSON contract under JSON and non-JSON Accept headers. The API does not offer XML/plain-text errors or return a secondary 406 in place of the original failure. This small transport-specific policy stays outside Application and Domain and needs no new runtime dependency. Integration tests cover 400/404/405/409/415/500/503 using real persistence, including sanitized failures and preserved Allow headers.

## Alternatives

Retaining default negotiation would preserve framework defaults but leave the advertised error contract conditional. Implementing multiple writers or an output negotiation framework adds no value to this JSON-only API. Replacing the central result mapping would duplicate existing behavior.

## References

[ASP.NET Core custom ProblemDetails writers](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling?view=aspnetcore-10.0#custom-iproblemdetailswriter), [ADR-009](ADR-009-http-adapter.md).
