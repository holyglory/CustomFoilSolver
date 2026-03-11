---
phase: 04-turbulence-solvers-and-single-case-outputs
plan: 01
subsystem: numerics
tags: [turbulence, k-omega, wall-distance, rans, contracts]
requires:
  - phase: 03-core-flow-setup-and-low-mach-numerics
    provides: warm-startable steady low-Mach flow state, control-volume topology, and machine-readable case warnings
provides:
  - explicit turbulence run contracts with documented initialization defaults
  - control-volume wall-distance infrastructure and body-aware face provenance
  - wall-resolved standard k-omega solve state with warning-bearing restart support
affects: [phase-04-02, phase-04-03, phase-05-validation-and-result-trust]
tech-stack:
  added: []
  patterns: [warm-start steady-plus-turbulence solve path, deterministic wall-distance from compact topology]
key-files:
  created:
    - src/CustomFoilSolver.Cases/Contracts/TurbulenceRunContracts.cs
    - src/CustomFoilSolver.Numerics/Turbulence/WallDistanceField.cs
    - src/CustomFoilSolver.Numerics/Turbulence/StandardKOmegaModel.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs
    - docs/turbulence-model-conventions.md
  modified:
    - src/CustomFoilSolver.Cases/Diagnostics/CaseValidationDiagnostics.cs
    - src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs
    - tests/CustomFoilSolver.Numerics.Tests/TestSupport/NumericsTestCaseFactory.cs
key-decisions:
  - "Turbulent runs warm-start from SteadyFlowSolver instead of duplicating Phase 3 freestream and restart logic."
  - "ControlVolumeMesh now preserves face endpoints and body references so wall distance and later surface outputs share one compact topology source."
patterns-established:
  - "Pattern: caller-facing turbulence contracts resolve documented defaults but never hide model selection."
  - "Pattern: turbulence layers add fields and warnings without replacing the raw solve-state surface."
requirements-completed:
  - SOLV-01
duration: 29 min
completed: 2026-03-11
---

# Phase 4 Plan 01: Standard k-omega Infrastructure Summary

**Explicit turbulence run contracts, wall-distance topology support, and a standard k-omega raw solve surface layered onto the Phase 3 warm-start path**

## Performance

- **Duration:** 29 min
- **Started:** 2026-03-10T23:38:00Z
- **Completed:** 2026-03-11T00:07:31Z
- **Tasks:** 2
- **Files modified:** 14

## Accomplishments
- Added explicit `TurbulentRunRequest` and `TurbulenceInitializationPolicy` contracts so callers choose the turbulence model directly and get documented default initialization only when they omit it.
- Extended the compact numerics topology with face-endpoint and body-reference data, then built deterministic wall-distance support over wall zones.
- Added the first standard `k-omega` raw solve surface with typed turbulence fields, restart support, warning propagation, and conventions documentation.

## Task Commits

Each task was committed atomically:

1. **Task 1: Add explicit turbulence-run contracts and shared wall-distance infrastructure** - `5c84a30` (`feat`)
2. **Task 2: Implement wall-resolved standard k-omega on the shared steady RANS surface** - `0c2ea38` (`feat`)

Plan metadata is recorded in the closing docs commit for `04-01`.

## Files Created/Modified

- `src/CustomFoilSolver.Cases/Contracts/TurbulenceRunContracts.cs` - explicit turbulence model and initialization contracts
- `src/CustomFoilSolver.Cases/Diagnostics/CaseValidationDiagnostics.cs` - `SOLV_WALL_RESOLUTION_WARNING`
- `src/CustomFoilSolver.Numerics/Fields/TurbulenceFieldState.cs` - turbulence SoA field storage and residual buffers
- `src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs` - face endpoint/body reference preservation for wall-aware numerics
- `src/CustomFoilSolver.Numerics/Turbulence/WallDistanceField.cs` - nearest-wall distance and body ownership lookup
- `src/CustomFoilSolver.Numerics/Turbulence/StandardKOmegaModel.cs` - standard `k-omega` initialization and advance logic
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs` - typed raw turbulent state, history, and restart handle
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs` - shared turbulent solve entry point built on the Phase 3 warm-start path
- `docs/turbulence-model-conventions.md` - Phase 4 turbulence contract and warning semantics
- `tests/CustomFoilSolver.Cases.Tests/Contracts/TurbulenceRunContractTests.cs` - contract coverage for explicit model selection and default initialization
- `tests/CustomFoilSolver.Numerics.Tests/TestSupport/NumericsTestCaseFactory.cs` - reusable geometry/mesh/case harness for turbulence tests
- `tests/CustomFoilSolver.Numerics.Tests/Turbulence/WallDistanceFieldTests.cs` - wall-distance regression coverage
- `tests/CustomFoilSolver.Numerics.Tests/Turbulence/StandardKOmegaModelTests.cs` - standard `k-omega` positivity and residual coverage
- `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs` - raw turbulent solve surface and warning coverage

## Decisions Made

- Warm-start the turbulence solver from the verified steady Phase 3 path rather than cloning the baseline flow setup in a second solver implementation.
- Preserve face endpoints in `ControlVolumeMesh` because wall distance cannot be computed robustly from face normals and centers alone.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 2 - Missing Critical] Extended compact topology with face endpoints and body references**
- **Found during:** Task 1 (Add explicit turbulence-run contracts and shared wall-distance infrastructure)
- **Issue:** The existing compact topology stored face centers and normals only, which was insufficient for deterministic wall-distance evaluation and later surface-output provenance.
- **Fix:** Added face start/end coordinates and ordered body references to `ControlVolumeMesh`.
- **Files modified:** `src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs`
- **Verification:** `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj -v minimal`
- **Committed in:** `5c84a30`

**2. [Rule 2 - Missing Critical] Added a shared numerics fixture builder for turbulence tests**
- **Found during:** Task 1 (Add explicit turbulence-run contracts and shared wall-distance infrastructure)
- **Issue:** Wave 1 and later Phase 4 tests needed the same geometry-import and mesh-generation harness; duplicating that logic across test files would make later solver and output regressions harder to maintain.
- **Fix:** Added `NumericsTestCaseFactory` to centralize accepted geometry import, meshing, and simulation-case creation for turbulence/output tests.
- **Files modified:** `tests/CustomFoilSolver.Numerics.Tests/TestSupport/NumericsTestCaseFactory.cs`
- **Verification:** `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj -v minimal`
- **Committed in:** `5c84a30`

---

**Total deviations:** 2 auto-fixed (2 missing critical)
**Impact on plan:** Both additions were required to keep Phase 4 wall-aware numerics and later output work on one shared topology/test harness. No scope creep beyond solver-ready infrastructure.

## Issues Encountered

- Parallel `dotnet test` runs hit a shared build-output file lock in `CustomFoilSolver.Geometry`. Switching verification to sequential test runs resolved it cleanly.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- `04-02` can add `SST k-omega` on the shared `TurbulentFlowSolver` surface without changing the caller-facing run contract.
- Raw turbulent state, warnings, and restart handles are in place for later output extraction and Phase 5 trust work.

---
*Phase: 04-turbulence-solvers-and-single-case-outputs*
*Completed: 2026-03-11*
