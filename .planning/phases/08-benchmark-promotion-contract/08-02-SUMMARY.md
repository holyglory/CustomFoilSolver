---
phase: 08-benchmark-promotion-contract
plan: 02
subsystem: api
tags: [benchmarks, facade, execution, review]
requires:
  - phase: 08-benchmark-promotion-contract
    provides: source-owned benchmark catalog and gate-policy metadata
provides:
  - public benchmark execution entrypoint on the shipped facade
  - typed case-level and point-level benchmark review DTOs
  - exact-condition benchmark execution through the real geometry-to-solver pipeline
affects: [phase-08-plan-03, phase-09]
tech-stack:
  added: []
  patterns: [facade-backed benchmark runner, typed metric review payload]
key-files:
  created:
    - src/CustomFoilSolver/Benchmarks/BenchmarkCaseRunResult.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkPointReview.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs
  modified:
    - src/CustomFoilSolver/Services/ICustomFoilSolver.cs
    - src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs
    - docs/library-api-conventions.md
key-decisions:
  - "Benchmark execution prepares geometry and mesh once per case but still reuses the real preflight and turbulence solve path for each declared alpha."
  - "Benchmark review keeps comparison coefficients for stalled runs by capturing the prepared solve state inside the existing facade, not by inventing a separate solver mode."
patterns-established:
  - "Benchmark runner pattern: run shipped cases by catalog case ID through the main facade."
  - "Point review pattern: keep expected status, actual status, comparison outputs, and metric tolerances in one typed payload."
requirements-completed: [BENC-01, BENC-03]
duration: 2m
completed: 2026-03-12
---

# Phase 8 Plan 02: Benchmark Execution Summary

**Public benchmark execution on the shipped facade with typed point reviews, exact shipped conditions, and honest stalled-run comparison outputs**

## Performance

- **Duration:** 2m
- **Started:** 2026-03-12T23:15:57+02:00
- **Completed:** 2026-03-12T23:16:48+02:00
- **Tasks:** 2
- **Files modified:** 7

## Accomplishments

- Added `ICustomFoilSolver.RunBenchmarkCaseAsync(...)` so callers can execute a shipped benchmark case directly by catalog `caseId`.
- Added typed benchmark run and point-review DTOs that preserve exact benchmark conditions, gate policy, runtime detail, comparison outputs, and per-metric tolerance review.
- Covered single-element and multi-element benchmark execution through host-level integration tests and documented the additive benchmark API surface.

## Task Commits

1. **Add the benchmark runner and typed review result surface** - `895eef4` (`feat`)
2. **Add integration tests for exact-condition execution and typed review semantics** - `5a6baae` (`test`)

## Files Created/Modified

- `src/CustomFoilSolver/Benchmarks/BenchmarkCaseRunResult.cs` - Added the case-level benchmark review envelope.
- `src/CustomFoilSolver/Benchmarks/BenchmarkPointReview.cs` - Added observed-status and per-metric review contracts.
- `src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs` - Added catalog-backed benchmark execution on top of the shipped facade.
- `src/CustomFoilSolver/Services/ICustomFoilSolver.cs` - Added the async benchmark execution entrypoint.
- `src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs` - Added the benchmark runner bridge and prepared-solve capture needed for stalled-run coefficient review.
- `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs` - Added integration coverage for single-element and multi-element benchmark cases.
- `docs/library-api-conventions.md` - Documented the new benchmark execution entrypoint and typed review surface.

## Decisions Made

- Reused the existing facade setup path instead of inventing a benchmark-only orchestration layer.
- Added an internal prepared-solve capture seam so benchmark review can retain comparison coefficients even when runtime status is `Stalled`.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

- The normal host single-case surface intentionally drops aerodynamic outputs for non-converged runs, so benchmark review needed an internal capture seam to preserve honest coefficient comparisons for stalled public-reference lanes.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The benchmark result model is ready for artifact projection without recomputing gate semantics.
- Wave 3 can now harden docs and artifact synchronization around one typed benchmark review payload.

---
*Phase: 08-benchmark-promotion-contract*
*Completed: 2026-03-12*
