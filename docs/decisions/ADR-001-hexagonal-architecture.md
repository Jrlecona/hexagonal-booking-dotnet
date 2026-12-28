# ADR-001: Adoption of Hexagonal Architecture

- Status: Accepted
- Date: 2026-12-28

## Context

HexagonalBooking is a learning and portfolio project that must make dependency inversion visible and keep booking rules independent of HTTP and persistence. A small project can easily accumulate business logic in endpoints or database services unless boundaries are explicit.

## Decision

Use Domain and Application as the core, API as the inbound HTTP adapter and composition root, and Infrastructure for outbound adapters. Application owns outbound ports when required by use cases. Domain has no project or infrastructure framework dependencies. Follow the project-reference matrix in the architecture guide. Introduce concrete use cases and narrowly scoped ports only when behavior requires them.

## Consequences

Business behavior can be tested without web or database dependencies, and adapters can evolve independently. The solution has more projects and explicit mapping boundaries than a single-project API. Discipline is required to prevent the API's composition reference to Infrastructure from becoming a shortcut around use cases. Phase 1 leaves unused layers empty instead of inventing abstractions.
