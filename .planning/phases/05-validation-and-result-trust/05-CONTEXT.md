# Phase 5: Validation and Result Trust - Context

**Gathered:** 2026-03-11
**Status:** Ready for planning

<domain>
## Phase Boundary

Phase 5 makes solver outcomes trustworthy by classifying run credibility, attaching provenance and evidence to results, and adding benchmark-backed validation checks. It does not add a new public sweep workflow; sweep-style comparisons here belong to the validation bench only.

</domain>

<decisions>
## Implementation Decisions

### Terminal status semantics
- `Converged` should require both residual improvement and force stabilization.
- `Diverged` should cover invalid or non-finite state and sustained runaway growth, not just NaN-only failure.
- `Stalled` should mean the run stays finite but materially plateaus before the iteration cap.
- `IterationLimitReached` should remain distinct from `Stalled`; hitting the cap is not itself proof of plateau.

### Trust and provenance payload
- Trusted runtime results should keep the main result surface compact and attach a dedicated trust/provenance evidence block rather than flattening everything onto the top-level result.
- The trust/provenance block should preserve a full run fingerprint: medium, speed, angle of attack, turbulence model, reference-area conventions, and the key mesh/solver assumptions needed to interpret the result later.
- Trusted results should expose the full per-iteration residual history already recorded by the solver.
- Force-stabilization evidence should include both full per-iteration force history and a stabilization summary.
- Heavy comparison artifacts should stay outside the runtime result surface; Phase 5 validation runs should generate those separately.

### Benchmark and confidence policy
- Benchmark comparison should prefer wind-tunnel data when available, then fall back to XFoil where tunnel data is missing, with internal regression fixtures still underneath both.
- The initial trusted corpus should include multi-element cases from the start, not only single-element airfoils.
- Benchmark drift outside tolerance should both fail validation checks and downgrade the affected trust signal.
- The validation bench should produce paired polar plots plus numerical error metrics and per-point status summaries.

### Claude's Discretion
- Exact threshold formulas, hysteresis windows, and minimum-iteration gates for the terminal-status classifier.
- Exact shape of the trust/provenance evidence block as long as it preserves the decisions above.
- Exact plotting library and report layout for the validation bench outputs.

</decisions>

<specifics>
## Specific Ideas

- The validation bench should run full AoA sweeps for multiple profiles and speeds, comparing this solver against XFoil.
- The preferred validation output is a series of plots with paired polars from this solver and XFoil, plus numerical error metrics.
- Where suitable wind-tunnel data exists, it should be included as the higher-priority reference.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `TurbulentSolveState` and `SteadySolveState`: already carry iteration history, warnings, restart state, and residual-related metrics that Phase 5 can classify.
- `SingleRunResult`: already carries coefficients, reference area, grouped `Cp`, warnings, and model metadata, making it the natural host for a new trust/provenance block.
- Manifest-driven regression fixtures in `tests/CustomFoilSolver.Numerics.Tests/Fixtures`: already establish the project pattern for semantic, deterministic validation lanes.
- Conventions notes in `docs/turbulence-model-conventions.md` and `docs/single-run-output-conventions.md`: already freeze the semantics that trusted results should echo.

### Established Patterns
- Machine-readable diagnostics and stable codes are preferred over message-only semantics.
- Raw numerics state and host-facing result objects are separate surfaces; higher-level wrappers are added without removing lower-level access.
- Regression behavior is locked with manifests and semantic assertions rather than raw snapshots.

### Integration Points
- Terminal status classification can be added at the turbulence-solver/result boundary on top of the existing iteration and force evidence.
- Provenance and trust metadata can extend the current `SingleRunResult` surface without replacing it.
- Benchmark-backed trust checks fit naturally into numerics test fixtures and dedicated validation artifacts built on the current single-run and sweep-capable internals.

</code_context>

<deferred>
## Deferred Ideas

- User-facing sweep orchestration and public polar workflows remain Phase 7 even though Phase 5 validation will use sweep-style comparisons internally.

</deferred>

---

*Phase: 05-validation-and-result-trust*
*Context gathered: 2026-03-11*
