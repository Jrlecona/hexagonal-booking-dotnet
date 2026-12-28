# ADR-007: Lossless UTC ticks for SQLite interval queries

- Status: Accepted
- Date: 2026-12-28

## Context

The domain uses DateTimeOffset normalized to UTC and tick-precision half-open intervals. SQLite EF comparisons/order for DateTimeOffset are limited, while lexicographic offset text or reduced-precision Unix units could yield incorrect interval behavior.

## Decision

Store StartUtcTicks/EndUtcTicks as INTEGER long values representing .NET UTC ticks. Map with DateTimeOffset.UtcTicks and reconstruct with zero offset. Query, order, and index native integers server-side. Enforce representable bounds, ordered endpoints, and inclusive booking duration with CHECK constraints. Use a room/start history index and a partial confirmed room/start/end index.

## Consequences

The exact UTC instant and 100-nanosecond precision round-trip without custom database functions or client-side filtering. Original offsets are intentionally discarded, matching Domain normalization. These integers are .NET ticks, not Unix timestamps; external tooling must honor that epoch/unit. Future alternate providers must map the same domain semantics deliberately.

## References

[EF Core SQLite query limitations](https://learn.microsoft.com/en-us/ef/core/providers/sqlite/limitations#query-limitations).
