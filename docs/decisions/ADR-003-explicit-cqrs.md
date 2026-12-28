# ADR-003: CQRS-style use cases without MediatR

- Status: Accepted
- Date: 2026-12-28

## Context

Booking operations have different read and write responsibilities. The learning objective is to make orchestration, dependencies, and business rules understandable without adding dispatching machinery before it solves a concrete problem.

## Decision

Separate commands that change state from queries that read state. Implement explicit application use-case classes or methods and inject them directly into inbound adapters using built-in DI. Introduce request/result contracts and narrow outbound ports when required. Do not add MediatR, a message bus, generic handlers, or separate read/write databases in the foundation phase.

## Consequences

Control flow is visible and use cases remain easy to test. Some explicit registration and invocation code is expected. Cross-cutting concerns can use normal composition or decorators if justified later. Any future mediator or messaging dependency requires a new architectural decision describing the concrete benefit. Phase 1 contains no command/query handlers.
