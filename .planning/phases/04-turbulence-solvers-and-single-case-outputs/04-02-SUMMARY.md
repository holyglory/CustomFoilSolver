---
phase: 04-turbulence-solvers-and-single-case-outputs
plan: 02
subsystem: numerics
tags: [turbulence, sst, model-selection, rans]
requires:
  - phase: 04-turbulence-solvers-and-single-case-outputs
    provides: explicit turbulence run contracts, wall-distance support, and the standard k-omega raw solve surface
provides:
  - SST k-omega transport behavior on the shared turbulence infrastructure
  - explicit shared model-selection plumbing for standard and SST k-omega
  - manifest-driven regression coverage for model id, warnings, and initialization parity
affects: [phase-04-03, phase-05-validation-and-result-trust]
tech-stack:
  added: []
  patterns: [shared turbulence-model selection over one raw solve surface, manifest-driven model-selection regression]
key-files:
  created:
    - src/CustomFoilSolver.Numerics/Turbulence/SstKOmegaModel.cs
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Turbulence/model-selection-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/Turbulence/SstKOmegaModelTests.cs
  modified:
    - src/CustomFoilSolver.Numerics/Turbulence/StandardKOmegaModel.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs
    - docs/turbulence-model-conventions.md
    - tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs
    - tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj
key-decisions:
  - "Standard k-omega and SST k-omega stay behind one explicit TurbulenceModelKind switch on TurbulentFlowSolver; the library does not infer a default model."
  - "Model-selection regressions freeze ModelId echo behavior and warning parity through a manifest instead of duplicating near-identical per-model tests."
patterns-established:
  - "Pattern: turbulence-model variants extend the shared wall-distance and raw-state infrastructure instead of forking the solver entry point."
  - "Pattern: manifest-driven regression fixtures are the source of truth for shared turbulence-surface parity."
requirements-completed:
  - SOLV-02
duration: 15 min
completed: 2026-03-11
---

# Phase 4 Plan 02: SST k-omega and Model Selection Summary

**SST k-omega landed on the shared turbulence infrastructure, and both required Phase 4 turbulence models now execute through one explicit raw solve surface**

## Performance

- **Duration:** 15 min
- **Started:** 2026-03-11T00:07:31Z
- **Completed:** 2026-03-11T00:22:39Z
- **Tasks:** 2
- **Files modified:** 8

## Accomplishments
- Added `SstKOmegaModel` as the documented SST variant on top of the shared turbulence fields, wall-distance support, and warm-start flow path built in `04-01`.
- Finalized `TurbulentFlowSolver` model selection so `StandardKOmega` and `SstKOmega` both run through one explicit solve surface and return the same raw state shape.
- Froze model-selection behavior with a manifest-driven regression suite that locks `ModelId`, warning parity, and documented-default initialization behavior across both branches.

## Task Commits

Implementation for both plan tasks landed together because the SST branch and shared model-selection regression fixtures touch the same solver/test surface:

1. **Task 1 + Task 2: Add SST k-omega and finalize explicit shared model selection** - `a1b8685` (`feat`)

Plan metadata is recorded in the closing docs commit for `04-02`.

## Files Created/Modified

- `src/CustomFoilSolver.Numerics/Turbulence/SstKOmegaModel.cs` - SST k-omega transport behavior and eddy-viscosity limiting on the shared turbulence infrastructure
- `src/CustomFoilSolver.Numerics/Turbulence/StandardKOmegaModel.cs` - protected hooks reused by the SST variant
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs` - explicit `StandardKOmega`/`SstKOmega` selection on one raw solve surface
- `docs/turbulence-model-conventions.md` - locked model ids and shared turbulence-surface conventions
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Turbulence/model-selection-manifest.json` - shared model-selection parity fixtures
- `tests/CustomFoilSolver.Numerics.Tests/Turbulence/SstKOmegaModelTests.cs` - SST identity and limiter coverage
- `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs` - manifest-driven shared solve-surface regression coverage
- `tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj` - fixture copy rules for the model-selection manifest

## Decisions Made

- Keep Phase 4 turbulence-model branching entirely inside `TurbulentFlowSolver.CreateModel(...)` so callers always go through one explicit entry point.
- Treat model ids as part of the locked contract and assert them in regression fixtures instead of leaving them as documentation-only strings.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Unexpected] Locked the actual single-element warning surface in the regression manifest**
- **Found during:** Task 2 (Finalize explicit model-selection plumbing and uniform solve-surface behavior)
- **Issue:** The shared single-element fixture produced `SOLV_WALL_RESOLUTION_WARNING`, while the new model-selection manifest incorrectly expected no warnings.
- **Fix:** Updated `model-selection-manifest.json` so the regression corpus matches the verified Phase 4 warning contract for that fixture.
- **Files modified:** `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Turbulence/model-selection-manifest.json`
- **Verification:** `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj -v minimal`
- **Committed in:** `a1b8685`

---

**Total deviations:** 1 auto-fixed (1 unexpected)
**Impact on plan:** No scope change. The adjustment only aligned the regression oracle with the verified wall-warning behavior already produced by the shared turbulence surface.

## Issues Encountered

- Parallel `dotnet test` runs still hit the shared build-output file lock seen in `04-01`. Sequential test execution remains the stable verification path.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- `04-03` can build aerodynamic output extraction and the host-facing single-run result contract on top of one verified turbulence-model selection surface.
- The raw solve state now already carries stable model metadata, warnings, and restart/history behavior for both required turbulence models.

---
*Phase: 04-turbulence-solvers-and-single-case-outputs*
*Completed: 2026-03-11*
