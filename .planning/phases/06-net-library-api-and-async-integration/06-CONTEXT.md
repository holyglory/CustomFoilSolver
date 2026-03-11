# Phase 6: .NET Library API and Async Integration - Context

**Gathered:** 2026-03-11
**Status:** Ready for planning

<domain>
## Phase Boundary

Phase 6 exposes the trusted solver as a host-ready .NET library API with async execution, cancellation, and typed in-memory results. It should wrap the existing geometry, meshing, case, and numerics pipeline cleanly for host code without adding new solver physics or pulling detailed sweep robustness policy forward from Phase 7.

</domain>

<decisions>
## Implementation Decisions

### Host API surface
- The primary host surface should be a reusable facade-style solver service, not direct orchestration over geometry, meshing, and numerics internals.
- That facade should be the home for both single-case and future sweep-oriented async entrypoints so host code does not stitch together multiple low-level services.
- Exact service/interface naming is open as long as the facade remains the primary entrypoint pattern.

### Request and result shape
- The primary async API should accept a high-level host request shape rather than forcing callers to build `SimulationCase` or `TurbulentRunRequest` directly.
- Advanced overloads or advanced entrypoints may preserve access to prepared internal contracts later, but the main host path should stay high-level.
- The primary result should be host-friendly and typed, while still preserving optional access to richer diagnostics, provenance, and advanced details from the current numerics surface.
- Phase 6 should not make raw `SingleRunOutcome` the only public host result surface.

### Validation and failure contract
- Domain validation failures such as invalid geometry, failed meshing acceptance, or rejected case preflight should come back as typed rejected results rather than ordinary runtime exceptions.
- Exceptions should be reserved for programmer misuse, broken invariants, or internal faults that do not represent a normal domain outcome.
- Stalled, diverged, and iteration-limit solves should return typed results with explicit status and diagnostics instead of throwing.

### Cancellation and progress
- The primary async API should use standard .NET cancellation semantics: cooperative cancellation through `CancellationToken`, surfacing `OperationCanceledException` on cancellation.
- Phase 6 should not fabricate a normal typed canceled result for the primary host path.
- Progress reporting should default to milestone-level updates rather than per-iteration streaming.
- Milestone progress should cover the major pipeline stages clearly enough for a host application to show user-facing status without binding directly to solver iteration internals.

### Claude's Discretion
- Exact request/response type names and whether the facade is an interface plus implementation or a concrete service first.
- Exact shape of the optional advanced-detail attachment on host-facing results.
- Exact progress payload type and transport (`IProgress<T>`, callback adapter, or equivalent) as long as it preserves milestone-level semantics.

</decisions>

<specifics>
## Specific Ideas

- The library should feel native inside a .NET 10 host application: async calls, cancellation tokens, and typed in-memory results with no external case directories or CLI process management.
- The main host path should stay simple, but advanced callers should not lose access to the trustworthy diagnostics and provenance work already built in earlier phases.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `SimulationCase` and `SimulationCasePreflightResult` in `src/CustomFoilSolver.Cases/Contracts/SimulationCaseContracts.cs`: already model typed accepted versus rejected case setup with structured diagnostics.
- `TurbulentRunRequest` in `src/CustomFoilSolver.Cases/Contracts/TurbulenceRunContracts.cs`: already captures turbulence-model selection and initialization policy for lower-level solver execution.
- `TurbulentFlowSolver` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs`: already provides the trusted synchronous single-run execution core that Phase 6 can wrap in async host APIs.
- `SingleRunOutcome` in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs`: already carries explicit status, evidence, provenance, warnings, and converged-only aerodynamic outputs for advanced-detail reuse.

### Established Patterns
- Structured typed diagnostics are preferred over message-only or exception-only domain failures.
- Higher-level host wrappers are added on top of lower-level internals instead of removing lower-level access entirely.
- The current trustworthy solver surface is synchronous and single-run oriented, so Phase 6 is primarily an API adaptation layer rather than a numerics rewrite.

### Integration Points
- The Phase 6 facade can wrap the existing pipeline from geometry import through meshing, case preflight, and turbulence solve without changing the underlying solver contracts first.
- Async execution and cancellation will sit at the host API boundary around currently synchronous internals.
- Milestone progress can map naturally onto pipeline stages such as import, mesh generation, case validation, solve execution, and result assembly rather than exposing raw iteration loops by default.

</code_context>

<deferred>
## Deferred Ideas

- Per-iteration progress streaming for hosts that want live solver-history updates.
- A typed canceled-result surface with partial diagnostics instead of standard .NET cancellation exceptions.
- Detailed sweep robustness, partial-failure preservation, and warm-start policy remain Phase 7 responsibilities even though Phase 6 will prepare the host-facing async boundary for sweep calls.
- Using low-level pipeline services as the primary host API surface is deferred; they may remain as advanced/internal layers behind the facade.

</deferred>

---

*Phase: 06-net-library-api-and-async-integration*
*Context gathered: 2026-03-11*
