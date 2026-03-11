---
phase: 05-validation-and-result-trust
plan: 03
subsystem: solver
tags: [turbulence, divergence, runtime-contract, validation, xunit]
requires:
  - phase: 04-turbulence-solvers-and-single-case-outputs
    provides: Turbulent single-run execution, force integration, and host-facing single-run result extraction
  - phase: 05-validation-and-result-trust
    provides: Terminal-status evidence and provenance envelope from 05-01
provides:
  - Live invalid-state detection inside the turbulence solve loop before DTO materialization
  - Explicit diverged runtime outcomes with preserved evidence and provenance but no fabricated outputs
  - Contract tests that lock truthful output exposure for converged versus non-converged outcomes
affects: [05-04 benchmark gates, phase-06 api contracts, runtime verification]
tech-stack:
  added: []
  patterns: [runtime invalid-state guards before record construction, converged-only output leaf contract]
key-files:
  created: [.planning/phases/05-validation-and-result-trust/05-03-SUMMARY.md, .planning/phases/05-validation-and-result-trust/deferred-items.md]
  modified: [src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs, src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs, src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs, src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs, docs/single-run-output-conventions.md, tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs, tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentTerminationClassifierTests.cs, tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs]
key-decisions:
  - "Invalid live solver state is classified through TurbulentTerminationClassifier before iteration or force DTOs are constructed."
  - "SingleRunOutcome exposes SingleRunResult only for Converged status and rejects outputs for every other terminal state."
patterns-established:
  - "Guard runtime state before constructing validated records when solver evidence can become non-finite."
  - "Keep diverged outcomes truthful by preserving evidence and provenance while withholding aerodynamic outputs."
requirements-completed: [SOLV-03]
duration: 14 min
completed: 2026-03-11
---

# Phase 5 Plan 03: Live Invalid-State Divergence Summary

**Live turbulence-loop invalid-state detection now returns explicit diverged outcomes with preserved evidence/provenance and a converged-only aerodynamic output contract**

## Performance

- **Duration:** 14 min
- **Started:** 2026-03-11T16:18:59Z
- **Completed:** 2026-03-11T16:33:27Z
- **Tasks:** 2
- **Files modified:** 8

## Accomplishments
- Routed non-finite live flow, turbulence, residual, boundary-flux, and force states through the real `Diverged` path instead of letting DTO validation throw first.
- Locked the host-facing runtime contract so only `Converged` outcomes can carry aerodynamic outputs while diverged runs still retain evidence and provenance.
- Added regression coverage for classifier behavior, restart/live-path invalid-state handling, and truthful `SingleRunOutcome` invariants.

## Task Commits

Each task was committed atomically:

1. **Task 1: Wire invalid-state detection into the live turbulence loop before DTO construction** - `f51cb4f` (test), `78f863c` (feat)
2. **Task 2: Lock diverged-outcome behavior in the runtime contract and conventions** - `c684050` (test), `80bd5fe` (feat)

## Files Created/Modified
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs` - Detects invalid runtime state before sample/force record construction and classifies it as diverged.
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs` - Accepts invalid-state signals even when no new finite iteration sample can be materialized.
- `src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs` - Adds non-throwing force integration so invalid force evidence can map to divergence.
- `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs` - Enforces converged-only output exposure in the host runtime contract.
- `docs/single-run-output-conventions.md` - Documents the live invalid-state divergence boundary and truthful output rules.
- `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs` - Covers restart/live-path invalid-state divergence behavior.
- `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentTerminationClassifierTests.cs` - Covers explicit invalid-state classifier behavior.
- `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs` - Locks truthful output exposure for converged versus non-converged statuses.
- `.planning/phases/05-validation-and-result-trust/deferred-items.md` - Records the unrelated benchmark-lane verification issue encountered during full-suite runs.

## Decisions Made
- Classified invalid live solver states through the existing termination classifier instead of introducing a parallel divergence path, so runtime evidence stays consistent with other terminal statuses.
- Enforced the runtime truth contract at `SingleRunOutcome` construction time rather than relying only on solver call sites, so hosts cannot accidentally publish fabricated coefficients.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

- Full-suite `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj` remains noisy outside 05-03 scope because `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs` fails/hangs and leaves stale `testhost` processes. The 05-03-focused solver and outcome-contract suites passed.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- `SOLV-03` is now satisfied by the live runtime path, so Phase 05-04 can focus on replacing placeholder benchmark references and turning the validation lane into a trustworthy drift gate.
- Benchmark-host instability remains deferred in `.planning/phases/05-validation-and-result-trust/deferred-items.md` and should be handled alongside 05-04 validation work.

## Self-Check

PASSED

- Found `.planning/phases/05-validation-and-result-trust/05-03-SUMMARY.md`
- Found commits `f51cb4f`, `78f863c`, `c684050`, and `80bd5fe`

---
*Phase: 05-validation-and-result-trust*
*Completed: 2026-03-11*
