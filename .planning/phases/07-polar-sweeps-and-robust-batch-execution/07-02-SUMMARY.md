---
phase: 07-polar-sweeps-and-robust-batch-execution
plan: 02
subsystem: api
tags: [polar, interpolation, path-dependence, replay]
requires:
  - phase: 07-polar-sweeps-and-robust-batch-execution
    provides: retained-point sweep execution backbone and warm-start provenance
provides:
  - derived polar surface layered above retained point truth
  - bounded interpolation with spline and linear fallback
  - selective cold-replay path-dependence diagnostics
affects: [phase-verification, milestone-closeout]
tech-stack:
  added: []
  patterns: [derived-polar-above-point-truth, selective-cold-replay diagnostics]
key-files:
  created:
    - src/CustomFoilSolver/Polar/PolarAssembler.cs
    - src/CustomFoilSolver/Polar/ShapePreservingSpline.cs
  modified:
    - src/CustomFoilSolver/Contracts/PolarSweepRunResult.cs
    - src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs
    - docs/library-api-conventions.md
    - tests/CustomFoilSolver.Tests/PolarSweepAsyncTests.cs
    - tests/CustomFoilSolver.Tests/ResultContractTests.cs
key-decisions:
  - "Derived polar values are convenience data layered above retained point truth, not replacements for failed points."
  - "Cold replay coverage is selective and reviewable instead of replaying the whole sweep blindly."
patterns-established:
  - "Interpolation policy pattern: spline with 3+ anchors, linear with 2, and no extrapolation."
  - "Path-dependence pattern: replay the first warm-started converged point, the last converged point, and any converged point after a failure."
requirements-completed: [SWEP-02, SWEP-03]
duration: 1h 20m
completed: 2026-03-12
---

# Phase 7 Plan 02: Derived Polar and Replay Summary

**Derived polar assembly with bounded interpolation and explicit cold-replay path-dependence checks**

## Performance

- **Duration:** 1h 20m
- **Started:** 2026-03-12T16:05:00Z
- **Completed:** 2026-03-12T17:25:00Z
- **Tasks:** 2
- **Files modified:** 8

## Accomplishments

- Added a host-facing derived polar that stays aligned with the requested angles while preserving original point status truth underneath.
- Implemented the project-local shape-preserving spline and the bounded sparse-anchor fallback rules.
- Added selective cold-replay checks so warm-start throughput gains remain visible through explicit path-dependence diagnostics.

## Task Commits

1. **Combined implementation for derived polar assembly and replay diagnostics** - `9e59ca1` (`feat`)

## Files Created/Modified

- `src/CustomFoilSolver/Polar/ShapePreservingSpline.cs` - Added bounded shape-preserving interpolation for 3+ converged anchors.
- `src/CustomFoilSolver/Polar/PolarAssembler.cs` - Built the derived polar above the retained point record source of truth.
- `src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs` - Added final polar assembly and selective cold-replay diagnostics.
- `src/CustomFoilSolver/Contracts/PolarSweepRunResult.cs` - Extended the sweep envelope with derived polar and path-dependence DTOs.
- `tests/CustomFoilSolver.Tests/PolarSweepAsyncTests.cs` - Locked mixed-status retention, interpolation flags, and replay warnings.
- `tests/CustomFoilSolver.Tests/ResultContractTests.cs` - Locked interpolation fallback behavior.
- `docs/library-api-conventions.md` - Froze the final Phase 7 sweep, interpolation, and replay semantics.

## Decisions Made

- Failed sweep points remain failed in `Points` even when `Polar` can interpolate a convenience value.
- No extrapolation is allowed outside the converged envelope.
- Path-dependence checks warn on status mismatch or coefficient drift beyond `0.005` in `Cx`/`Cy`.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

- None after the retained-point backbone stabilized.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Phase 7 is functionally complete and ready for final verification and milestone closeout.
- No unresolved blocker remains inside the roadmap.

---
*Phase: 07-polar-sweeps-and-robust-batch-execution*
*Completed: 2026-03-12*
