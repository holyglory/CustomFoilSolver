# Phase 7: Polar Sweeps and Robust Batch Execution - Context

**Gathered:** 2026-03-12
**Status:** Ready for planning

<domain>
## Phase Boundary

Deliver reliable angle-of-attack sweeps and host-friendly polar construction on top of the existing single-case API. This phase covers preserving completed points, explicit point statuses, warm-start and execution-order policy, and derived polar assembly. Full per-point solution snapshot export is out of scope here.

</domain>

<decisions>
## Implementation Decisions

### Batch failure policy
- Sweep execution continues after point-level case rejection, non-converged runtime status, or retry-exhausted point failure.
- Geometry rejection, mesh rejection, caller cancellation, and internal faults remain sweep-level hard stops.
- Every requested angle must stay represented in the ordered sweep result with per-angle status and diagnostics, even when the point does not converge.
- Retry behavior must be explicit caller policy rather than hidden automatic recovery.

### Warm-start and execution order
- The sweep request should expose an explicit execution-order or sort control, enabled by default.
- Runtime reuse should warm-start each new point from the most recent converged point only; failed points never seed later solves.
- If one point fails, later points should continue from the last converged state instead of resetting the entire batch cold by default.
- Returned point collections should stay in the original requested angle order, even when execution order differs internally.
- Per-point metadata should expose enough execution-order or warm-start provenance to keep path dependence visible to the host.

### Polar result contract
- Finished sweeps should return one mixed-result envelope rather than Phase 6's simple Completed or Aborted split; hard aborts remain reserved for setup failure, cancellation, or internal faults.
- The host-facing sweep result should keep richer in-memory per-point detail than Phase 6, but not full mesh or field snapshots.
- The returned polar should include interpolated values for failed angles plus an explicit convergence mask so hosts can distinguish truly converged points from interpolated ones.
- Default interpolation should use a shape-preserving spline.
- The ordered per-angle result list remains the source of truth, with derived polar data layered on top of it.

### Claude's Discretion
- Exact API names for batch-status enums, retry-mode enums, and execution-order metadata fields.
- Exact structure for convergence-mask exposure, as long as converged versus interpolated points stay explicit.
- Exact provenance payload for warm-start source and execution-order metadata.

</decisions>

<specifics>
## Specific Ideas

- The user wants optional automatic angle sorting on the sweep request, enabled by default.
- The user wants final point results returned in the original requested order even if execution order differs internally.
- The user wants the final polar to interpolate failed angles and expose a `bool[]`-style convergence indicator that marks which angles truly converged.
- The user wants more per-point in-memory detail than the current thin Phase 6 surface, but not by expanding this phase into full-field snapshot export.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `CustomFoilSolverFacade.RunPolarAsync(...)`: already reuses accepted geometry, mesh, and compact topology once, then runs the per-angle loop.
- `PolarSweepRequest` and `PolarSweepRunResult`: existing host-facing sweep contracts that Phase 7 can evolve instead of replacing.
- `PreparedRunArtifacts`: already freezes the safe setup-reuse boundary for geometry, mesh, and topology.
- `SolverProgress`: already carries shared milestone stages plus sweep-point metadata.
- `SingleCaseSolveResult` and `SingleRunOutcome`: existing typed per-point result building blocks for richer sweep point entries.

### Established Patterns
- Host APIs use typed request and result surfaces instead of command-line or case-directory orchestration.
- Domain failures are returned as typed results; cancellation remains `CancellationToken` plus `OperationCanceledException`.
- Advanced solver evidence is optional detail layered under host-friendly result contracts rather than the primary API surface.

### Integration Points
- `src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs`
- `src/CustomFoilSolver/Contracts/PolarSweepRequest.cs`
- `src/CustomFoilSolver/Contracts/PolarSweepRunResult.cs`
- `src/CustomFoilSolver/Progress/SolverProgress.cs`
- `docs/library-api-conventions.md`
- `tests/CustomFoilSolver.Tests/PolarSweepAsyncTests.cs`
- `tests/CustomFoilSolver.Tests/Progress/SolverProgressTests.cs`

</code_context>

<deferred>
## Deferred Ideas

- Optional ability to save the full solved solution for every sweep point, including mesh plus solved cells or fields. That is a later-phase result or export capability, not part of Phase 7 scope.

</deferred>

---

*Phase: 07-polar-sweeps-and-robust-batch-execution*
*Context gathered: 2026-03-12*
