---
phase: 07-polar-sweeps-and-robust-batch-execution
plan: 01
subsystem: api
tags: [sweep, warm-start, batch, retry]
requires:
  - phase: 06-net-library-api-and-async-integration
    provides: host facade, async entrypoints, typed single-case results
provides:
  - retained-point sweep request and result contracts
  - explicit execution-order, warm-start, and retry policy controls
  - numerics-backed changed-angle warm-start seam for sweep reuse
affects: [phase-07-plan-02, milestone-closeout]
tech-stack:
  added: []
  patterns: [request-order-stable sweep results, last-converged-only warm starts]
key-files:
  created: []
  modified:
    - src/CustomFoilSolver/Contracts/PolarSweepRequest.cs
    - src/CustomFoilSolver/Contracts/PolarSweepRunResult.cs
    - src/CustomFoilSolver/Progress/SolverProgress.cs
    - src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs
key-decisions:
  - "Sweep results stay in request order even when execution order is sorted for warm starts."
  - "Changed-angle warm starts reuse fields and turbulence state, but each point gets a fresh history and force ledger."
patterns-established:
  - "Retained-point sweep pattern: batch failures stay local to a point unless setup or cancellation fails."
  - "Warm-start provenance pattern: point records and progress both expose execution order and seed source metadata."
requirements-completed: [SWEP-01, SWEP-03]
duration: 1h 35m
completed: 2026-03-12
---

# Phase 7 Plan 01: Retained Sweep Backbone Summary

**Request-order-stable polar sweeps with explicit ordering, retry, and last-converged warm-start reuse**

## Performance

- **Duration:** 1h 35m
- **Started:** 2026-03-12T14:20:00Z
- **Completed:** 2026-03-12T16:05:00Z
- **Tasks:** 2
- **Files modified:** 10

## Accomplishments

- Replaced the old abort-only sweep DTOs with explicit batch policy inputs and retained per-angle point records.
- Reworked the host sweep runner so geometry and mesh setup happen once while per-angle failures remain local to each point.
- Added a numerics-owned changed-angle warm-start seam that reuses only the most recent converged point and never carries prior iteration history into the new point.

## Task Commits

1. **Combined implementation for retained-point execution, warm-start reuse, and contract updates** - `9e59ca1` (`feat`)

## Files Created/Modified

- `src/CustomFoilSolver/Contracts/PolarSweepRequest.cs` - Added explicit execution-order, warm-start, and retry controls.
- `src/CustomFoilSolver/Contracts/PolarSweepRunResult.cs` - Introduced the mixed-result sweep envelope and execution provenance records.
- `src/CustomFoilSolver/Progress/SolverProgress.cs` - Extended sweep progress with execution-order and attempt metadata.
- `src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs` - Implemented retained-point batch execution and warm-start policy enforcement.
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs` - Added changed-angle warm-start entrypoint on the numerics side.
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs` - Exposed restart-handle metadata needed for sweep provenance.
- `tests/CustomFoilSolver.Tests/PolarSweepAsyncTests.cs` - Locked continued execution, point retention, retry, and request-order return behavior.
- `tests/CustomFoilSolver.Tests/Progress/SolverProgressTests.cs` - Locked request-order and execution-order progress semantics.
- `tests/CustomFoilSolver.Tests/ResultContractTests.cs` - Locked the new sweep contract surface.
- `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs` - Locked changed-angle warm-start behavior.

## Decisions Made

- Sweep points are finalized in original request order even when execution order is sorted for throughput.
- Only the most recent converged point may seed the next solve; failed points never become seeds.
- Warm-start retries are cold reruns, not chained retries from already questionable seeded states.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

- Parallel `dotnet test` runs fought over shared build outputs on Windows, so the verification lane was rerun serially.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The retained-point sweep backbone is ready for derived polar assembly and selective cold-replay checks.
- No blocker remains for `07-02`.

---
*Phase: 07-polar-sweeps-and-robust-batch-execution*
*Completed: 2026-03-12*
